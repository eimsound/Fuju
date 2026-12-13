using System.Runtime.InteropServices;
using Fuju.Wgpu.Interop;
using static Fuju.Wgpu.Interop.WebGpu;

namespace Fuju.Wgpu;

/// <summary>The display connection a wgpu instance presents to, for back ends that need it at instance creation.</summary>
/// <remarks>
/// wgpu's GL back end creates its EGL display when the instance is created, from this handle; without one it can only
/// render offscreen (EGL surfaceless). Vulkan does not need it. Platforms without such a connection pass
/// <see cref="None"/>.
/// </remarks>
internal readonly unsafe struct WgpuDisplay
{
    public WgpuDisplay(WGPUNativeDisplayHandleType type, void* display, int screen)
    {
        Type = type;
        Display = display;
        Screen = screen;
    }

    public static WgpuDisplay None => default;

    public WGPUNativeDisplayHandleType Type { get; }

    public void* Display { get; }

    public int Screen { get; }
}

/// <summary>The render pipelines of the renderer; the first seven are indexed like <see cref="Fuju.Graphics.PrimitiveKind"/>.</summary>
internal enum WgpuPipeline
{
    Quad = 0,
    MonoSprite = 1,
    Shadow = 2,
    Underline = 3,
    PolySprite = 4,
    Composite = 5,
    Path = 6,
    Blur = 7,
    Downsample = 8,
    Fill = 9,
    Yuv = 10,

    /// <summary>
    /// The fill of a piece's triangles into the stencil by the non-zero rule, writing no colour: incremented with wrap by
    /// front faces, decremented with wrap by back faces (R8Unorm targets of the coverage pass, RGBA8Unorm targets of the
    /// colour pass).
    /// </summary>
    PathNonZero = 11,

    /// <summary>
    /// The fill by the even-odd rule: the stencil inverted by every triangle (R8Unorm targets of the coverage pass,
    /// RGBA8Unorm targets of the colour pass).
    /// </summary>
    PathEvenOdd = 12,

    /// <summary>The coverage pass's quad that writes a piece's alpha where the stencil is not zero (R8Unorm targets only).</summary>
    PathCover = 13,

    /// <summary>The blur pass's quad that blurs a silhouette along its rows, single-sampled and unblended (R8Unorm targets only).</summary>
    PathBlur = 14,

    /// <summary>The colour pass's quad that zeroes the stencil where it is not zero, writing no colour (RGBA8Unorm targets only).</summary>
    PathReset = 15,

    /// <summary>
    /// The colour pass's quad of a paint where the stencil is not zero, blended premultiplied, zeroing the stencil there
    /// (RGBA8Unorm targets only).
    /// </summary>
    PathPaint = 16,

    /// <summary>The same, keeping the stencil for the paints after it (RGBA8Unorm targets only).</summary>
    PathPaintKeep = 17,

    /// <summary>The colour pass's quad of a shadow, blended premultiplied, without the stencil (RGBA8Unorm targets only).</summary>
    PathShadow = 18,
    Count = 19,
}

/// <summary>Which wgpu back end a context uses.</summary>
internal enum WgpuBackend
{
    Vulkan,
    Gl,
}

/// <summary>
/// The wgpu objects that the renderers of one display connection share: the instance, the adapter, the device and its
/// queue, the shader module, the sampler, the bind group and pipeline layouts and the pipelines per target format.
/// </summary>
/// <remarks>
/// <para>
/// <b>Back end.</b> Vulkan first; if no Vulkan adapter can present to the first surface (or none exists, offscreen),
/// wgpu's GL back end (EGL; GL ES 3, or desktop GL where Mesa offers it).
/// </para>
/// <para>
/// <b>Data access.</b> Shaders read the scene's arrays from storage buffers where the vertex stage can
/// (<c>maxStorageBuffersPerShaderStage</c> of at least 2, a pipeline's own array and the clips: wgpu reports the smaller of the vertex and fragment stage
/// counts on GL), and from RGBA32Uint data textures otherwise (GL ES 3.0). See <c>shaders/wgsl/</c>.
/// </para>
/// <para>
/// <b>Errors.</b> wgpu reports validation errors through the uncaptured-error callback, synchronously, inside the call
/// that caused them. The context keeps the first one, and <see cref="ThrowIfFailed"/> turns it into an exception after
/// each renderer operation. A lost device is reported the same way; <see cref="Recover"/> then makes a new adapter and
/// device on the same instance (a driver reset, a GPU switched), and each renderer on the context moves to it at its next
/// call, recreating its textures empty and reporting the reset (<c>IWindowEvents.OnRendererReset</c>), after which the core
/// writes them again. Only a device that cannot be made again is final.
/// </para>
/// <para>All members are called on the UI thread.</para>
/// </remarks>
internal sealed unsafe class WgpuContext : IDisposable
{
    /// <summary>The pipelines of one target format, indexed by <see cref="WgpuPipeline"/>, each created on first use.</summary>
    private struct PipelineSet
    {
        public WGPUTextureFormat Format;
        public WGPURenderPipeline[] Pipelines;
    }

    /// <summary>The binding of each primitive kind's array in bind group 0, indexed by <see cref="Graphics.PrimitiveKind"/>.</summary>
    internal static ReadOnlySpan<byte> ArrayBindings => [1, 2, 4, 5, 6, 7, 10];

    /// <summary>The binding of the clip table in each kind's bind group 0.</summary>
    internal const uint ClipBinding = 3;

    /// <summary>The binding of <c>CompositeUniforms</c> in the composites' bind group 0.</summary>
    internal const uint CompositeUniformsBinding = 8;

    /// <summary>The binding of <c>BlurUniforms</c> in the bind group 0 of the blur and downsampling passes.</summary>
    internal const uint BlurUniformsBinding = 9;

    /// <summary>
    /// The binding of the coverage texture in the path batches' bind group 1, and of the texture the blur and colour
    /// passes read in theirs.
    /// </summary>
    internal const uint PathCoverageBinding = 3;

    /// <summary>The binding of the colour texture in the path batches' bind group 1.</summary>
    internal const uint PathColorBinding = 4;

    /// <summary>The binding of <c>PathPaintUniforms</c> in the bind group 0 of the paths' passes.</summary>
    internal const uint PathPaintBinding = 11;

    /// <summary>The number of primitive kinds with a pipeline of their own.</summary>
    internal const int KindCount = 7;

    /// <summary>The samples per pixel of the paths' coverage pass.</summary>
    internal const uint PathSampleCount = 4;

    /// <summary>The format of the coverage pass's stencil: 8 bits, which every back end offers (Vulkan without S8 through a combined format).</summary>
    internal const WGPUTextureFormat PathStencilFormat = WGPUTextureFormat.Stencil8;

    private static WgpuContext? s_headless;

    private readonly GCHandle _self;
    private PipelineSet[] _pipelines = new PipelineSet[2];
    private int _pipelineCount;
    private string? _failure;
    private bool _lost;
    private bool _disposed;

    private WgpuContext(WgpuDisplay display, WGPUChainedStruct* surfaceSource, out WGPUSurface surface, WgpuBackend? backend, bool? texelData)
    {
        surface = default;
        _self = GCHandle.Alloc(this, GCHandleType.Weak);
        if (wgpuGetVersion() != ExpectedVersion)
            throw new NotSupportedException("The linked wgpu-native is version 0x" + wgpuGetVersion().ToString("X8") + "; these bindings were written for v29.0.1.1 (0x" + ExpectedVersion.ToString("X8") + ").");
        InstallLogging();

        _forceTexelData = texelData;
        bool vulkan = backend != WgpuBackend.Gl;
        bool gl = backend != WgpuBackend.Vulkan;
        _vulkan = vulkan;
        _gl = gl;

        WGPUInstanceExtras extras = default;
        extras.Chain.SType = WGPUSType.InstanceExtras;
        extras.Backends = (vulkan ? WGPUInstanceBackend.Vulkan : 0) | (gl ? WGPUInstanceBackend.GL : 0);
        extras.DisplayHandle.Type = display.Type;
        extras.DisplayHandle.Display = display.Display;
        extras.DisplayHandle.Screen = display.Screen;
        WGPUInstanceDescriptor instanceDescriptor = default;
        instanceDescriptor.NextInChain = &extras.Chain;
        Instance = wgpuCreateInstance(&instanceDescriptor);
        if (Instance.IsNull)
            throw new NotSupportedException("wgpu could not create an instance.");

        try
        {
            if (surfaceSource != null)
                surface = CreateSurface(surfaceSource);

            if (vulkan)
                Adapter = RequestAdapter(WGPUBackendType.Vulkan, surface);
            if (Adapter.IsNull && gl)
                Adapter = RequestAdapter(WGPUBackendType.OpenGLES, surface);
            if (Adapter.IsNull)
            {
                throw new NotSupportedException("wgpu found no " + (vulkan && gl ? "Vulkan or GL" : vulkan ? "Vulkan" : "GL") +
                    " adapter" + (surface.IsNull ? "" : " that can present to the window") + ".");
            }

            ReadAdapter();
            CreateDevice();
            CreateLayouts();
        }
        catch
        {
            if (!surface.IsNull)
                wgpuSurfaceRelease(surface);
            surface = default;
            Dispose();
            throw;
        }
    }

    /// <summary>
    /// Creates a context for a display connection, with an adapter that can present to the surface described by
    /// <paramref name="surfaceSource"/>, and returns that surface.
    /// </summary>
    internal static WgpuContext ForSurface(WgpuDisplay display, WGPUChainedStruct* surfaceSource, out WGPUSurface surface) =>
        new(display, surfaceSource, out surface, null, null);

    /// <summary>The context for offscreen renderers without a display, created on first use and kept.</summary>
    internal static WgpuContext Headless => s_headless ??= new WgpuContext(WgpuDisplay.None, null, out _, null, null);

    /// <summary>
    /// Creates a context without a display on one back end, for tests; <paramref name="texelData"/> chooses the data
    /// access (null: what the device supports).
    /// </summary>
    internal static WgpuContext CreateHeadless(WgpuBackend backend, bool? texelData = null) =>
        new(WgpuDisplay.None, null, out _, backend, texelData);

    private readonly bool? _forceTexelData;
    private readonly bool _vulkan;
    private readonly bool _gl;

    /// <summary>The number of devices this context moved to after losing one; renderers compare it with theirs.</summary>
    public int Generation { get; private set; }

    /// <summary>
    /// After the device was lost, makes a new adapter and device (and the layouts, sampler and shader on them) on the same
    /// instance; does nothing otherwise. Pipelines are made again as they are asked for. Renderers move on their next call.
    /// </summary>
    /// <exception cref="NotSupportedException">No adapter or device could be made: the loss is final.</exception>
    public void Recover()
    {
        if (!_lost || _disposed)
            return;
        ReleaseDeviceObjects();
        if (_vulkan)
            Adapter = RequestAdapter(WGPUBackendType.Vulkan, default);
        if (Adapter.IsNull && _gl)
            Adapter = RequestAdapter(WGPUBackendType.OpenGLES, default);
        if (Adapter.IsNull)
            throw new NotSupportedException("wgpu found no adapter after the device was lost: " + _failure);
        _lost = false;
        _failure = null;
        ReadAdapter();
        CreateDevice();
        CreateLayouts();
        Generation++;
    }

    /// <summary>Treats the device as lost, as wgpu's device-lost callback does; for tests, which cannot lose a real one.</summary>
    internal void SimulateLoss()
    {
        _lost = true;
        _failure = "the GPU device was lost (simulated)";
    }

    public WGPUInstance Instance { get; }

    public WGPUAdapter Adapter { get; private set; }

    public WGPUDevice Device { get; private set; }

    public WGPUQueue Queue { get; private set; }

    /// <summary>The back end of the adapter.</summary>
    public WgpuBackend Backend { get; private set; }

    /// <summary>wgpu's description of the adapter: its name, back end and driver.</summary>
    public string AdapterDescription { get; private set; } = "";

    /// <summary>Whether the adapter is a software rasteriser (lavapipe, llvmpipe).</summary>
    public bool IsSoftware { get; private set; }

    /// <summary>Whether the shaders read the scene from data textures rather than storage buffers.</summary>
    public bool UsesTexelData { get; private set; }

    /// <summary>The device's largest texture dimension.</summary>
    public int MaxTextureSize { get; private set; }

    /// <summary>
    /// The alignment of dynamic uniform offsets: the device's <c>minUniformBufferOffsetAlignment</c> (256 at most).
    /// </summary>
    public uint UniformAlignment { get; private set; } = 256;

    private readonly WGPUBindGroupLayout[] _kindLayouts = new WGPUBindGroupLayout[KindCount];
    private readonly WGPUPipelineLayout[] _pipelineLayouts = new WGPUPipelineLayout[(int)WgpuPipeline.Count];
    private readonly WgpuEffectCache _effects = new();

    /// <summary>Layout of bind group 0 of a primitive kind: the per-pass uniforms, the kind's array and the clips.</summary>
    public WGPUBindGroupLayout KindLayout(Graphics.PrimitiveKind kind) => _kindLayouts[(int)kind];

    /// <summary>Layout of bind group 0 of the blur and downsampling passes: their <c>BlurUniforms</c>.</summary>
    public WGPUBindGroupLayout BlurLayout { get; private set; }

    /// <summary>Layout of bind groups 1 and 2: one filterable texture and the linear sampler.</summary>
    public WGPUBindGroupLayout TextureLayout { get; private set; }

    /// <summary>Layout of bind group 1 of the composites: the layer's texture, the linear sampler and the path coverage array texture.</summary>
    public WGPUBindGroupLayout CompositeTextureLayout { get; private set; }

    /// <summary>Layout of bind group 1 of the video conversion pass: the luma plane, the sampler and the chroma plane.</summary>
    public WGPUBindGroupLayout VideoLayout { get; private set; }

    /// <summary>
    /// Layout of bind group 1 of the path batches: the coverage texture, an array of R8 layers, and the colour texture,
    /// an array of RGBA8 layers.
    /// </summary>
    public WGPUBindGroupLayout PathCoverageLayout { get; private set; }

    /// <summary>
    /// Layout of bind group 1 of the paths' blur and colour passes: the array texture their fragments read (the coverage
    /// texture, or the blur texture).
    /// </summary>
    public WGPUBindGroupLayout PathSourceLayout { get; private set; }

    /// <summary>
    /// Layout of bind group 0 of the paths' passes: their per-pass values and a draw's <c>PathPaintUniforms</c>, each at
    /// a dynamic offset.
    /// </summary>
    public WGPUBindGroupLayout PathPassLayout { get; private set; }

    /// <summary>Layout of bind group 0 of custom effect passes: <c>EffectUniforms</c> at a dynamic offset.</summary>
    public WGPUBindGroupLayout EffectLayout { get; private set; }

    /// <summary>Pipeline layout shared by custom effect shaders: bind group 0 uniforms plus texture inputs 1 and 2.</summary>
    public WGPUPipelineLayout EffectPipelineLayout { get; private set; }

    /// <summary>The one sampler: bilinear, trilinear between mipmaps, clamped to the edge.</summary>
    public WGPUSampler LinearSampler { get; private set; }

    private WGPUShaderModule Shader { get; set; }

    /// <summary>Creates a surface on this context's instance from a platform's surface source.</summary>
    public WGPUSurface CreateSurface(WGPUChainedStruct* source)
    {
        WGPUSurfaceDescriptor descriptor = default;
        descriptor.NextInChain = source;
        WGPUSurface surface = wgpuInstanceCreateSurface(Instance, &descriptor);
        if (surface.IsNull)
            throw new InvalidOperationException("wgpu could not create a surface for the window.");
        return surface;
    }

    /// <summary>
    /// A pipeline for targets of <paramref name="format"/>, created on first use, so that an application that never
    /// draws a kind pays nothing for it.
    /// </summary>
    public WGPURenderPipeline GetPipeline(WGPUTextureFormat format, WgpuPipeline which)
    {
        int set = -1;
        for (int i = 0; i < _pipelineCount && set < 0; i++)
        {
            if (_pipelines[i].Format == format)
                set = i;
        }
        if (set < 0)
        {
            if (_pipelineCount == _pipelines.Length)
                Array.Resize(ref _pipelines, _pipelines.Length * 2);
            set = _pipelineCount++;
            _pipelines[set] = new PipelineSet { Format = format, Pipelines = new WGPURenderPipeline[(int)WgpuPipeline.Count] };
        }

        ref WGPURenderPipeline pipeline = ref _pipelines[set].Pipelines[(int)which];
        if (pipeline.IsNull)
        {
            pipeline = which switch
            {
                WgpuPipeline.Quad => CreatePipeline(which, "quad_vertex"u8, "quad_fragment"u8, format, blend: true),
                WgpuPipeline.MonoSprite => CreatePipeline(which, "mono_sprite_vertex"u8, "mono_sprite_fragment"u8, format, blend: true),
                WgpuPipeline.Shadow => CreatePipeline(which, "shadow_vertex"u8, "shadow_fragment"u8, format, blend: true),
                WgpuPipeline.Underline => CreatePipeline(which, "underline_vertex"u8, "underline_fragment"u8, format, blend: true),
                WgpuPipeline.PolySprite => CreatePipeline(which, "poly_sprite_vertex"u8, "poly_sprite_fragment"u8, format, blend: true),
                WgpuPipeline.Composite => CreatePipeline(which, "composite_vertex"u8, "composite_fragment"u8, format, blend: true),
                WgpuPipeline.Path => CreatePipeline(which, "path_vertex"u8, "path_fragment"u8, format, blend: true),
                >= WgpuPipeline.PathNonZero => CreatePathPipeline(which, format),
                WgpuPipeline.Blur => CreatePipeline(which, "fullscreen_vertex"u8, "blur_fragment"u8, format, blend: false),
                WgpuPipeline.Fill => CreatePipeline(which, "fullscreen_vertex"u8, "fill_fragment"u8, format, blend: false),
                WgpuPipeline.Yuv => CreatePipeline(which, "fullscreen_vertex"u8, "yuv_fragment"u8, format, blend: false),
                _ => CreatePipeline(which, "fullscreen_vertex"u8, "downsample_fragment"u8, format, blend: false),
            };
            ThrowIfFailed("creating a render pipeline");
        }
        return pipeline;
    }

    /// <summary>Most recent validation message when compiling a custom effect shader failed, for diagnostics.</summary>
    internal string? LastEffectError => _effects.LastError;

    /// <summary>Compiles and validates a custom <see cref="Graphics.EffectShader"/> on this device.</summary>
    internal bool TryPrepareEffect(Graphics.EffectShader shader) => _effects.TryPrepare(this, shader);

    /// <summary>Returns a cached pipeline for <paramref name="shader"/> targeting <paramref name="format"/>.</summary>
    internal bool TryGetEffectPipeline(Graphics.EffectShader shader, WGPUTextureFormat format, bool blend, out WGPURenderPipeline pipeline) =>
        _effects.TryGetPipeline(this, shader, format, blend, out pipeline);

    /// <summary>Throws for an error wgpu reported since the last check, and for a lost device.</summary>
    public void ThrowIfFailed(string what)
    {
        if (_failure is null)
            return;
        string failure = _failure;
        if (!_lost)
            _failure = null;
        throw new InvalidOperationException("wgpu reported an error while " + what + ": " + failure);
    }

    /// <summary>Whether the device has been lost; every later operation throws.</summary>
    public bool IsLost => _lost;

    /// <summary>Releases every object; renderers on this context must have been disposed.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        ReleaseDeviceObjects();
        if (!Instance.IsNull)
            wgpuInstanceRelease(Instance);
        if (s_headless == this)
            s_headless = null;
        _self.Free();
    }

    /// <summary>Releases everything made on the adapter and device, and them.</summary>
    private void ReleaseDeviceObjects()
    {
        _effects.Release();
        for (int i = 0; i < _pipelineCount; i++)
        {
            foreach (WGPURenderPipeline pipeline in _pipelines[i].Pipelines)
            {
                if (!pipeline.IsNull)
                    wgpuRenderPipelineRelease(pipeline);
            }
        }
        _pipelineCount = 0;
        if (!Shader.IsNull)
            wgpuShaderModuleRelease(Shader);
        Shader = default;
        if (!EffectPipelineLayout.IsNull)
            wgpuPipelineLayoutRelease(EffectPipelineLayout);
        EffectPipelineLayout = default;
        for (int i = 0; i < _pipelineLayouts.Length; i++)
        {
            if (!_pipelineLayouts[i].IsNull)
                wgpuPipelineLayoutRelease(_pipelineLayouts[i]);
            _pipelineLayouts[i] = default;
        }
        for (int i = 0; i < _kindLayouts.Length; i++)
        {
            if (!_kindLayouts[i].IsNull)
                wgpuBindGroupLayoutRelease(_kindLayouts[i]);
            _kindLayouts[i] = default;
        }
        if (!EffectLayout.IsNull)
            wgpuBindGroupLayoutRelease(EffectLayout);
        if (!BlurLayout.IsNull)
            wgpuBindGroupLayoutRelease(BlurLayout);
        if (!TextureLayout.IsNull)
            wgpuBindGroupLayoutRelease(TextureLayout);
        if (!CompositeTextureLayout.IsNull)
            wgpuBindGroupLayoutRelease(CompositeTextureLayout);
        if (!VideoLayout.IsNull)
            wgpuBindGroupLayoutRelease(VideoLayout);
        if (!PathCoverageLayout.IsNull)
            wgpuBindGroupLayoutRelease(PathCoverageLayout);
        if (!PathSourceLayout.IsNull)
            wgpuBindGroupLayoutRelease(PathSourceLayout);
        if (!PathPassLayout.IsNull)
            wgpuBindGroupLayoutRelease(PathPassLayout);
        if (!LinearSampler.IsNull)
            wgpuSamplerRelease(LinearSampler);
        if (!Queue.IsNull)
            wgpuQueueRelease(Queue);
        if (!Device.IsNull)
            wgpuDeviceRelease(Device);
        if (!Adapter.IsNull)
            wgpuAdapterRelease(Adapter);
        EffectLayout = default;
        BlurLayout = default;
        TextureLayout = default;
        CompositeTextureLayout = default;
        VideoLayout = default;
        PathCoverageLayout = default;
        PathSourceLayout = default;
        PathPassLayout = default;
        LinearSampler = default;
        Queue = default;
        Device = default;
        Adapter = default;
    }

    private struct RequestResult
    {
        public int Done;
        public uint Status;
        public nint Handle;
    }

    private WGPUAdapter RequestAdapter(WGPUBackendType backend, WGPUSurface surface)
    {
        RequestResult result = default;
        WGPURequestAdapterOptions options = default;
        options.BackendType = backend;
        options.CompatibleSurface = surface;
        WGPURequestAdapterCallbackInfo callback = default;
        callback.Mode = WGPUCallbackMode.AllowSpontaneous;
        callback.Callback = &OnAdapter;
        callback.Userdata1 = &result;
        wgpuInstanceRequestAdapter(Instance, &options, callback);
        while (Volatile.Read(ref result.Done) == 0)
            wgpuInstanceProcessEvents(Instance);
        if (result.Status != (uint)WGPURequestAdapterStatus.Success || result.Handle == 0)
            return default;

        WGPUAdapter adapter = System.Runtime.CompilerServices.Unsafe.BitCast<nint, WGPUAdapter>(result.Handle);
        if (!surface.IsNull)
        {
            // A compatible adapter was asked for; make sure the surface really offers a format we can draw to.
            WGPUSurfaceCapabilities capabilities = default;
            bool usable = wgpuSurfaceGetCapabilities(surface, adapter, &capabilities) == WGPUStatus.Success && capabilities.FormatCount > 0;
            if (usable)
                wgpuSurfaceCapabilitiesFreeMembers(capabilities);
            if (!usable)
            {
                wgpuAdapterRelease(adapter);
                return default;
            }
        }
        return adapter;
    }

    private void ReadAdapter()
    {
        WGPUAdapterInfo info = default;
        if (wgpuAdapterGetInfo(Adapter, &info) == WGPUStatus.Success)
        {
            Backend = info.BackendType == WGPUBackendType.Vulkan ? WgpuBackend.Vulkan : WgpuBackend.Gl;
            IsSoftware = info.AdapterType == WGPUAdapterType.CPU;
            AdapterDescription = info.Device.ToManaged() + " (" + (Backend == WgpuBackend.Vulkan ? "Vulkan" : "GL") + ", " + info.Description.ToManaged() + ")";
            wgpuAdapterInfoFreeMembers(info);
        }
    }

    private void CreateDevice()
    {
        // Ask for exactly what the adapter has: wgpu's defaults exceed what GL ES adapters offer, and the largest
        // texture size is worth having.
        WGPULimits limits = default;
        if (wgpuAdapterGetLimits(Adapter, &limits) != WGPUStatus.Success)
            throw new NotSupportedException("wgpu could not read the adapter's limits.");
        limits.NextInChain = null;

        WGPUDeviceDescriptor descriptor = default;
        descriptor.Label = WGPUStringView.Literal("Fuju"u8);
        descriptor.RequiredLimits = &limits;
        descriptor.DefaultQueue.Label = WGPUStringView.None;
        descriptor.DeviceLostCallbackInfo.Mode = WGPUCallbackMode.AllowSpontaneous;
        descriptor.DeviceLostCallbackInfo.Callback = &OnDeviceLost;
        descriptor.DeviceLostCallbackInfo.Userdata1 = (void*)GCHandle.ToIntPtr(_self);
        descriptor.UncapturedErrorCallbackInfo.Callback = &OnUncapturedError;
        descriptor.UncapturedErrorCallbackInfo.Userdata1 = (void*)GCHandle.ToIntPtr(_self);

        RequestResult result = default;
        WGPURequestDeviceCallbackInfo callback = default;
        callback.Mode = WGPUCallbackMode.AllowSpontaneous;
        callback.Callback = &OnDevice;
        callback.Userdata1 = &result;
        wgpuAdapterRequestDevice(Adapter, &descriptor, callback);
        while (Volatile.Read(ref result.Done) == 0)
            wgpuInstanceProcessEvents(Instance);
        if (result.Status != (uint)WGPURequestDeviceStatus.Success || result.Handle == 0)
            throw new NotSupportedException("wgpu could not create a device on " + AdapterDescription + (_failure is null ? "." : ": " + _failure));
        Device = System.Runtime.CompilerServices.Unsafe.BitCast<nint, WGPUDevice>(result.Handle);
        Queue = wgpuDeviceGetQueue(Device);

        WGPULimits granted = default;
        wgpuDeviceGetLimits(Device, &granted);
        MaxTextureSize = (int)Math.Min(granted.MaxTextureDimension2D, int.MaxValue);
        // Each pipeline reads two arrays: its own and the clip table.
        UsesTexelData = _forceTexelData ?? granted.MaxStorageBuffersPerShaderStage < 2;
        if (granted.MinUniformBufferOffsetAlignment is > 0 and <= 256)
            UniformAlignment = granted.MinUniformBufferOffsetAlignment;
    }

    private void CreateLayouts()
    {
        // Bind group 0 of each primitive kind: the per-pass uniforms (a dynamic offset into the frame's uniform
        // buffer), the kind's array and the clip table, visible to both stages (the fragment stages read the primitive
        // and rounded clips again by index); composites add their CompositeUniforms. Separate layouts keep each
        // pipeline at two arrays, which GL ES devices with few vertex storage blocks can still bind.
        WGPUShaderStage both = WGPUShaderStage.Vertex | WGPUShaderStage.Fragment;
        WGPUBindGroupLayoutEntry* entries = stackalloc WGPUBindGroupLayoutEntry[4];
        for (int kind = 0; kind < KindCount; kind++)
        {
            new Span<WGPUBindGroupLayoutEntry>(entries, 4).Clear();
            entries[0].Binding = 0;
            entries[0].Visibility = both;
            entries[0].Buffer.Type = WGPUBufferBindingType.Uniform;
            entries[0].Buffer.HasDynamicOffset = 1;
            entries[0].Buffer.MinBindingSize = (ulong)sizeof(WgpuRenderer.Uniforms);
            SetArrayLayout(ref entries[1], ArrayBindings[kind], both);
            SetArrayLayout(ref entries[2], ClipBinding, both);
            nuint count = 3;
            if (kind == (int)Graphics.PrimitiveKind.Layer)
            {
                entries[3].Binding = CompositeUniformsBinding;
                entries[3].Visibility = WGPUShaderStage.Fragment;
                entries[3].Buffer.Type = WGPUBufferBindingType.Uniform;
                entries[3].Buffer.HasDynamicOffset = 1;
                entries[3].Buffer.MinBindingSize = (ulong)sizeof(WgpuRenderer.CompositeUniforms);
                count = 4;
            }
            WGPUBindGroupLayoutDescriptor descriptor = default;
            descriptor.EntryCount = count;
            descriptor.Entries = entries;
            _kindLayouts[kind] = wgpuDeviceCreateBindGroupLayout(Device, &descriptor);
        }

        // Bind group 0 of the blur and downsampling passes: their BlurUniforms, at a dynamic offset.
        new Span<WGPUBindGroupLayoutEntry>(entries, 4).Clear();
        entries[0].Binding = BlurUniformsBinding;
        entries[0].Visibility = WGPUShaderStage.Fragment;
        entries[0].Buffer.Type = WGPUBufferBindingType.Uniform;
        entries[0].Buffer.HasDynamicOffset = 1;
        entries[0].Buffer.MinBindingSize = (ulong)sizeof(WgpuRenderer.BlurUniforms);
        WGPUBindGroupLayoutDescriptor blurDescriptor = default;
        blurDescriptor.EntryCount = 1;
        blurDescriptor.Entries = entries;
        BlurLayout = wgpuDeviceCreateBindGroupLayout(Device, &blurDescriptor);

        // Bind group 0 of custom effect passes: their EffectUniforms, at a dynamic offset, and the clip table.
        new Span<WGPUBindGroupLayoutEntry>(entries, 4).Clear();
        entries[0].Binding = 0;
        entries[0].Visibility = both;
        entries[0].Buffer.Type = WGPUBufferBindingType.Uniform;
        entries[0].Buffer.HasDynamicOffset = 1;
        entries[0].Buffer.MinBindingSize = (ulong)sizeof(EffectUniforms);
        WGPUBindGroupLayoutDescriptor effectDescriptor = default;
        // The final pass reads the clip table, to clip by the whole chain of the composite's entries.
        SetArrayLayout(ref entries[1], ClipBinding, WGPUShaderStage.Fragment);
        effectDescriptor.EntryCount = 2;
        effectDescriptor.Entries = entries;
        EffectLayout = wgpuDeviceCreateBindGroupLayout(Device, &effectDescriptor);

        // Bind groups 1 and 2: a filterable texture and the sampler. Masks and layer contents are fetched with
        // textureLoad, which a filterable texture serves as well; colour sprites, backdrops and passes sample.
        new Span<WGPUBindGroupLayoutEntry>(entries, 4).Clear();
        entries[0].Binding = 0;
        entries[0].Visibility = WGPUShaderStage.Fragment;
        entries[0].Texture.SampleType = WGPUTextureSampleType.Float;
        entries[0].Texture.ViewDimension = WGPUTextureViewDimension.D2;
        entries[1].Binding = 1;
        entries[1].Visibility = WGPUShaderStage.Fragment;
        entries[1].Sampler.Type = WGPUSamplerBindingType.Filtering;
        WGPUBindGroupLayoutDescriptor textureDescriptor = default;
        textureDescriptor.EntryCount = 2;
        textureDescriptor.Entries = entries;
        TextureLayout = wgpuDeviceCreateBindGroupLayout(Device, &textureDescriptor);

        // Bind group 1 of the video conversion pass: the texture layout's two entries and the chroma plane (2).
        entries[2].Binding = 2;
        entries[2].Visibility = WGPUShaderStage.Fragment;
        entries[2].Texture.SampleType = WGPUTextureSampleType.Float;
        entries[2].Texture.ViewDimension = WGPUTextureViewDimension.D2;
        WGPUBindGroupLayoutDescriptor videoDescriptor = default;
        videoDescriptor.EntryCount = 3;
        videoDescriptor.Entries = entries;
        VideoLayout = wgpuDeviceCreateBindGroupLayout(Device, &videoDescriptor);

        // Bind group 1 of the blur and colour passes: the array texture they read, fetched with textureLoad. The path
        // batches' adds the colour texture (4).
        new Span<WGPUBindGroupLayoutEntry>(entries, 4).Clear();
        entries[0].Binding = PathCoverageBinding;
        entries[0].Visibility = WGPUShaderStage.Fragment;
        entries[0].Texture.SampleType = WGPUTextureSampleType.Float;
        entries[0].Texture.ViewDimension = WGPUTextureViewDimension.D2Array;
        WGPUBindGroupLayoutDescriptor coverageDescriptor = default;
        coverageDescriptor.EntryCount = 1;
        coverageDescriptor.Entries = entries;
        PathSourceLayout = wgpuDeviceCreateBindGroupLayout(Device, &coverageDescriptor);
        entries[1] = entries[0];
        entries[1].Binding = PathColorBinding;
        coverageDescriptor.EntryCount = 2;
        PathCoverageLayout = wgpuDeviceCreateBindGroupLayout(Device, &coverageDescriptor);

        // Bind group 1 of the composites: the layer's texture (0), the linear sampler (1), and the path coverage array (3).
        new Span<WGPUBindGroupLayoutEntry>(entries, 4).Clear();
        entries[0].Binding = 0;
        entries[0].Visibility = WGPUShaderStage.Fragment;
        entries[0].Texture.SampleType = WGPUTextureSampleType.Float;
        entries[0].Texture.ViewDimension = WGPUTextureViewDimension.D2;
        entries[1].Binding = 1;
        entries[1].Visibility = WGPUShaderStage.Fragment;
        entries[1].Sampler.Type = WGPUSamplerBindingType.Filtering;
        entries[2].Binding = PathCoverageBinding;
        entries[2].Visibility = WGPUShaderStage.Fragment;
        entries[2].Texture.SampleType = WGPUTextureSampleType.Float;
        entries[2].Texture.ViewDimension = WGPUTextureViewDimension.D2Array;
        WGPUBindGroupLayoutDescriptor compositeDescriptor = default;
        compositeDescriptor.EntryCount = 3;
        compositeDescriptor.Entries = entries;
        CompositeTextureLayout = wgpuDeviceCreateBindGroupLayout(Device, &compositeDescriptor);

        // Bind group 0 of the paths' passes: their Uniforms (the targets' size), read by path_coverage_vertex, and a
        // draw's PathPaintUniforms, read by the blur and paint fragments.
        new Span<WGPUBindGroupLayoutEntry>(entries, 4).Clear();
        entries[0].Binding = 0;
        entries[0].Visibility = WGPUShaderStage.Vertex;
        entries[0].Buffer.Type = WGPUBufferBindingType.Uniform;
        entries[0].Buffer.HasDynamicOffset = 1;
        entries[0].Buffer.MinBindingSize = (ulong)sizeof(WgpuRenderer.Uniforms);
        entries[1].Binding = PathPaintBinding;
        entries[1].Visibility = WGPUShaderStage.Fragment;
        entries[1].Buffer.Type = WGPUBufferBindingType.Uniform;
        entries[1].Buffer.HasDynamicOffset = 1;
        entries[1].Buffer.MinBindingSize = (ulong)sizeof(Graphics.PathPaintUniforms);
        WGPUBindGroupLayoutDescriptor passDescriptor = default;
        passDescriptor.EntryCount = 2;
        passDescriptor.Entries = entries;
        PathPassLayout = wgpuDeviceCreateBindGroupLayout(Device, &passDescriptor);

        WGPUSamplerDescriptor sampler = default;
        sampler.AddressModeU = sampler.AddressModeV = sampler.AddressModeW = WGPUAddressMode.ClampToEdge;
        sampler.MagFilter = sampler.MinFilter = WGPUFilterMode.Linear;
        sampler.MipmapFilter = WGPUMipmapFilterMode.Linear;
        sampler.LodMinClamp = 0;
        sampler.LodMaxClamp = 32; // A zeroed descriptor would clamp every sample to level 0.
        sampler.MaxAnisotropy = 1;
        LinearSampler = wgpuDeviceCreateSampler(Device, &sampler);

        WGPUBindGroupLayout* layouts = stackalloc WGPUBindGroupLayout[3];
        for (int which = 0; which < (int)WgpuPipeline.Count; which++)
        {
            nuint count;
            if (which is (int)WgpuPipeline.Blur or (int)WgpuPipeline.Downsample or (int)WgpuPipeline.Fill or (int)WgpuPipeline.Yuv)
            {
                layouts[0] = BlurLayout;
                layouts[1] = which == (int)WgpuPipeline.Yuv ? VideoLayout : TextureLayout;
                count = 2;
            }
            else if (which >= (int)WgpuPipeline.PathNonZero)
            {
                // One bind group 0 for all of them, so that it stays bound across them; the blur and paint quads read a
                // texture too.
                layouts[0] = PathPassLayout;
                layouts[1] = PathSourceLayout;
                layouts[2] = TextureLayout; // The texture of an image paint, the group of a sprite's.
                count = which is (int)WgpuPipeline.PathPaint or (int)WgpuPipeline.PathPaintKeep or (int)WgpuPipeline.PathShadow ? 3u
                    : which == (int)WgpuPipeline.PathBlur ? 2u : 1u;
            }
            else
            {
                layouts[0] = _kindLayouts[which];
                layouts[1] = which switch
                {
                    (int)WgpuPipeline.Path => PathCoverageLayout,
                    (int)WgpuPipeline.Composite => CompositeTextureLayout,
                    _ => TextureLayout,
                };
                layouts[2] = TextureLayout;
                count = which switch
                {
                    (int)WgpuPipeline.MonoSprite or (int)WgpuPipeline.PolySprite or (int)WgpuPipeline.Path => 2,
                    (int)WgpuPipeline.Composite => 3,
                    _ => 1,
                };
            }
            WGPUPipelineLayoutDescriptor descriptor = default;
            descriptor.BindGroupLayoutCount = count;
            descriptor.BindGroupLayouts = layouts;
            _pipelineLayouts[which] = wgpuDeviceCreatePipelineLayout(Device, &descriptor);
        }

        layouts[0] = EffectLayout;
        layouts[1] = TextureLayout;
        layouts[2] = TextureLayout;
        WGPUPipelineLayoutDescriptor effectPipelineDescriptor = default;
        effectPipelineDescriptor.BindGroupLayoutCount = 3;
        effectPipelineDescriptor.BindGroupLayouts = layouts;
        EffectPipelineLayout = wgpuDeviceCreatePipelineLayout(Device, &effectPipelineDescriptor);

        // One module from Fuju.wgsl and the data access file that matches the device.
        ReadOnlySpan<byte> common = ShaderSource.Common;
        ReadOnlySpan<byte> access = UsesTexelData ? ShaderSource.TexelAccess : ShaderSource.StorageAccess;
        nuint length = (nuint)(common.Length + access.Length);
        byte* source = (byte*)NativeMemory.Alloc(length);
        try
        {
            common.CopyTo(new Span<byte>(source, common.Length));
            access.CopyTo(new Span<byte>(source + common.Length, access.Length));
            WGPUShaderSourceWGSL wgsl = default;
            wgsl.Chain.SType = WGPUSType.ShaderSourceWGSL;
            wgsl.Code = new WGPUStringView { Data = source, Length = length };
            WGPUShaderModuleDescriptor moduleDescriptor = default;
            moduleDescriptor.NextInChain = &wgsl.Chain;
            moduleDescriptor.Label = WGPUStringView.Literal("Fuju.wgsl"u8);
            Shader = wgpuDeviceCreateShaderModule(Device, &moduleDescriptor);
        }
        finally
        {
            NativeMemory.Free(source);
        }
        ThrowIfFailed("compiling the shaders");
    }

    private void SetArrayLayout(ref WGPUBindGroupLayoutEntry entry, uint binding, WGPUShaderStage visibility)
    {
        entry.Binding = binding;
        entry.Visibility = visibility;
        if (UsesTexelData)
        {
            entry.Texture.SampleType = WGPUTextureSampleType.Uint;
            entry.Texture.ViewDimension = WGPUTextureViewDimension.D2;
        }
        else
        {
            entry.Buffer.Type = WGPUBufferBindingType.ReadOnlyStorage;
        }
    }

    private WGPURenderPipeline CreatePipeline(WgpuPipeline which, ReadOnlySpan<byte> vertex, ReadOnlySpan<byte> fragment, WGPUTextureFormat format, bool blend)
    {
        // Premultiplied colour over the target: (One, OneMinusSrcAlpha) for colour and alpha. The blur and
        // downsampling passes replace what is there.
        WGPUBlendState blendState = default;
        blendState.Color.Operation = WGPUBlendOperation.Add;
        blendState.Color.SrcFactor = WGPUBlendFactor.One;
        blendState.Color.DstFactor = WGPUBlendFactor.OneMinusSrcAlpha;
        blendState.Alpha = blendState.Color;

        WGPUColorTargetState target = default;
        target.Format = format;
        target.Blend = blend ? &blendState : null;
        target.WriteMask = WGPUColorWriteMask.All;

        WGPUFragmentState fragmentState = default;
        fragmentState.Module = Shader;
        fragmentState.EntryPoint = WGPUStringView.Literal(fragment);
        fragmentState.TargetCount = 1;
        fragmentState.Targets = &target;

        WGPURenderPipelineDescriptor descriptor = default;
        descriptor.Layout = _pipelineLayouts[(int)which];
        descriptor.Vertex.Module = Shader;
        descriptor.Vertex.EntryPoint = WGPUStringView.Literal(vertex);
        descriptor.Primitive.Topology = WGPUPrimitiveTopology.TriangleStrip;
        descriptor.Primitive.FrontFace = WGPUFrontFace.CCW;
        descriptor.Primitive.CullMode = WGPUCullMode.None;
        descriptor.Multisample.Count = 1;
        descriptor.Multisample.Mask = 0xFFFFFFFF;
        descriptor.Fragment = &fragmentState;
        return wgpuDeviceCreateRenderPipeline(Device, &descriptor);
    }

    /// <summary>
    /// A pipeline of the paths' passes (see <see cref="WgpuPipeline"/>), on a target of <paramref name="format"/>: R8Unorm
    /// for the coverage and blur passes, RGBA8Unorm for the colour pass. Every pipeline but the blur's has a
    /// <see cref="PathStencilFormat"/> stencil and <see cref="PathSampleCount"/> samples per pixel, and WebGPU fixes the
    /// stencil operations in the pipeline, so each stencil state is a pipeline of its own. A stencil fill (one per rule)
    /// draws the piece's triangles from vertex buffer 0, without culling, writing no colour. The cover quad passes where
    /// the stencil is not zero, sets it back to zero, and blends the blend constant (the piece's alpha) over what the
    /// pieces before it wrote: alpha + coverage (1 - alpha). The blur quad replaces what is there, single-sampled and
    /// without a stencil. The reset quad zeroes the stencil where it is not zero, writing no colour. The paint and shadow
    /// quads blend premultiplied colour (One, OneMinusSrcAlpha): a paint where the stencil is not zero, zeroing it there or
    /// keeping it, a shadow everywhere, keeping it.
    /// </summary>
    private WGPURenderPipeline CreatePathPipeline(WgpuPipeline which, WGPUTextureFormat format)
    {
        bool fill = which is WgpuPipeline.PathNonZero or WgpuPipeline.PathEvenOdd;
        bool premultiplied = which is WgpuPipeline.PathPaint or WgpuPipeline.PathPaintKeep or WgpuPipeline.PathShadow;
        bool blur = which == WgpuPipeline.PathBlur;
        WGPUBlendState blendState = default;
        blendState.Color.Operation = WGPUBlendOperation.Add;
        blendState.Color.SrcFactor = premultiplied ? WGPUBlendFactor.One : WGPUBlendFactor.Constant;
        blendState.Color.DstFactor = premultiplied ? WGPUBlendFactor.OneMinusSrcAlpha : WGPUBlendFactor.OneMinusConstant;
        blendState.Alpha = blendState.Color;

        WGPUColorTargetState target = default;
        target.Format = format;
        target.Blend = which == WgpuPipeline.PathCover || premultiplied ? &blendState : null;
        target.WriteMask = fill || which == WgpuPipeline.PathReset ? WGPUColorWriteMask.None : WGPUColorWriteMask.All;

        WGPUFragmentState fragmentState = default;
        fragmentState.Module = Shader;
        fragmentState.EntryPoint = WGPUStringView.Literal(which switch
        {
            WgpuPipeline.PathCover => "path_cover_fragment"u8,
            WgpuPipeline.PathBlur => "path_blur_fragment"u8,
            WgpuPipeline.PathPaint or WgpuPipeline.PathPaintKeep or WgpuPipeline.PathShadow => "path_paint_fragment"u8,
            _ => "path_stencil_fragment"u8,
        });
        fragmentState.TargetCount = 1;
        fragmentState.Targets = &target;

        WGPUStencilFaceState front = default, back = default;
        front.FailOp = back.FailOp = WGPUStencilOperation.Keep;
        front.DepthFailOp = back.DepthFailOp = WGPUStencilOperation.Keep;
        switch (which)
        {
            case WgpuPipeline.PathNonZero:
                front.Compare = back.Compare = WGPUCompareFunction.Always;
                front.PassOp = WGPUStencilOperation.IncrementWrap;
                back.PassOp = WGPUStencilOperation.DecrementWrap;
                break;
            case WgpuPipeline.PathEvenOdd:
                front.Compare = back.Compare = WGPUCompareFunction.Always;
                front.PassOp = back.PassOp = WGPUStencilOperation.Invert;
                break;
            case WgpuPipeline.PathPaintKeep:
                front.Compare = back.Compare = WGPUCompareFunction.NotEqual;
                front.PassOp = back.PassOp = WGPUStencilOperation.Keep;
                break;
            case WgpuPipeline.PathShadow:
                front.Compare = back.Compare = WGPUCompareFunction.Always;
                front.PassOp = back.PassOp = WGPUStencilOperation.Keep;
                break;
            default:
                // Against the reference value, which stays zero (a pass starts with it).
                front.Compare = back.Compare = WGPUCompareFunction.NotEqual;
                front.PassOp = back.PassOp = WGPUStencilOperation.Zero;
                break;
        }

        WGPUDepthStencilState depthStencil = default;
        depthStencil.Format = PathStencilFormat;
        depthStencil.DepthWriteEnabled = WGPUOptionalBool.False;
        depthStencil.DepthCompare = WGPUCompareFunction.Always;
        depthStencil.StencilFront = front;
        depthStencil.StencilBack = back;
        depthStencil.StencilReadMask = 0xFF;
        depthStencil.StencilWriteMask = 0xFF;

        // The triangles' points: two floats each, at location 0.
        WGPUVertexAttribute attribute = default;
        attribute.Format = WGPUVertexFormat.Float32x2;
        attribute.ShaderLocation = 0;
        WGPUVertexBufferLayout points = default;
        points.StepMode = WGPUVertexStepMode.Vertex;
        points.ArrayStride = (ulong)sizeof(Point);
        points.AttributeCount = 1;
        points.Attributes = &attribute;

        WGPURenderPipelineDescriptor descriptor = default;
        descriptor.Layout = _pipelineLayouts[(int)which];
        descriptor.Vertex.Module = Shader;
        descriptor.Vertex.EntryPoint = WGPUStringView.Literal(fill ? "path_coverage_vertex"u8 : "path_cover_vertex"u8);
        descriptor.Vertex.BufferCount = fill ? 1u : 0u;
        descriptor.Vertex.Buffers = fill ? &points : null;
        descriptor.Primitive.Topology = fill ? WGPUPrimitiveTopology.TriangleList : WGPUPrimitiveTopology.TriangleStrip;
        descriptor.Primitive.FrontFace = WGPUFrontFace.CCW;
        descriptor.Primitive.CullMode = WGPUCullMode.None;
        descriptor.DepthStencil = blur ? null : &depthStencil;
        descriptor.Multisample.Count = blur ? 1u : PathSampleCount;
        descriptor.Multisample.Mask = 0xFFFFFFFF;
        descriptor.Fragment = &fragmentState;
        return wgpuDeviceCreateRenderPipeline(Device, &descriptor);
    }

    private static bool s_loggingInstalled;

    /// <summary>Routes wgpu's error log to standard error.</summary>
    private static void InstallLogging()
    {
        if (s_loggingInstalled)
            return;
        s_loggingInstalled = true;
        wgpuSetLogCallback(&OnLog, null);
        wgpuSetLogLevel(WGPULogLevel.Error);
    }

    private static WgpuContext? FromUserData(void* userdata) =>
        userdata == null ? null : GCHandle.FromIntPtr((nint)userdata).Target as WgpuContext;

    [UnmanagedCallersOnly]
    private static void OnAdapter(WGPURequestAdapterStatus status, WGPUAdapter adapter, WGPUStringView message, void* userdata1, void* userdata2)
    {
        RequestResult* result = (RequestResult*)userdata1;
        result->Status = (uint)status;
        result->Handle = adapter.Handle;
        Volatile.Write(ref result->Done, 1);
    }

    [UnmanagedCallersOnly]
    private static void OnDevice(WGPURequestDeviceStatus status, WGPUDevice device, WGPUStringView message, void* userdata1, void* userdata2)
    {
        RequestResult* result = (RequestResult*)userdata1;
        result->Status = (uint)status;
        result->Handle = device.Handle;
        Volatile.Write(ref result->Done, 1);
    }

    [UnmanagedCallersOnly]
    private static void OnUncapturedError(WGPUDevice* device, WGPUErrorType type, WGPUStringView message, void* userdata1, void* userdata2)
    {
        try
        {
            WgpuContext? context = FromUserData(userdata1);
            if (context is not null)
                context._failure ??= message.ToManaged();
        }
        catch
        {
            // Nothing may unwind into wgpu.
        }
    }

    [UnmanagedCallersOnly]
    private static void OnDeviceLost(WGPUDevice* device, WGPUDeviceLostReason reason, WGPUStringView message, void* userdata1, void* userdata2)
    {
        try
        {
            // Releasing the device on purpose also reports it as lost (Destroyed or CallbackCancelled).
            if (reason is WGPUDeviceLostReason.Destroyed or WGPUDeviceLostReason.CallbackCancelled)
                return;
            WgpuContext? context = FromUserData(userdata1);
            if (context is null || context._disposed)
                return;
            context._lost = true;
            context._failure = "the GPU device was lost (reason " + ((uint)reason).ToString() + "): " + message.ToManaged();
        }
        catch
        {
            // Nothing may unwind into wgpu.
        }
    }

    [UnmanagedCallersOnly]
    private static void OnLog(WGPULogLevel level, WGPUStringView message, void* userdata) =>
        WgpuLog.Write(level, message);
}

/// <summary>Platform destination for wgpu log messages.</summary>
internal static unsafe partial class WgpuLog
{
    internal static partial void Write(WGPULogLevel level, WGPUStringView message);
}
