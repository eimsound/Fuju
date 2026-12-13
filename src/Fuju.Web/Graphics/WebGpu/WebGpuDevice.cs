using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Fuju.Graphics;
using Fuju.Interop.WebGpu;
using Fuju.Web.Interop;
using static Fuju.Interop.WebGpu.WebGpuApi;

namespace Fuju.Web.Graphics.WebGpu;

/// <summary>
/// The WebGPU device every window's <see cref="WebGpuRenderer"/> draws with, and the objects that depend only on
/// it: the pipelines, their bind group layouts, the sampler and the shader modules.
/// </summary>
/// <remarks>
/// <para>
/// <b>Acquisition is asynchronous.</b> A browser answers <c>requestAdapter</c> and <c>requestDevice</c> on a later
/// turn of its event loop (wgpu-native answers before returning), and nothing on the browser's main thread can
/// wait for them, so <see cref="CreateAsync"/> returns a task that the platform awaits during start-up. Where
/// <c>navigator.gpu</c> does not exist (an insecure context), emdawnwebgpu answers the adapter request before
/// returning, so both timings are handled. C# does not allow taking the address of a local in an async method,
/// so each request is issued by a synchronous method that returns the task its callback completes.
/// </para>
/// <para>
/// <b>Loss.</b> When the browser loses the device (a GPU reset, a driver update), <see cref="Lost"/> becomes true
/// and <see cref="LostCallback"/> runs; the platform then acquires a new device with <see cref="RecoverAsync"/>
/// and every renderer recreates its objects on it. A device destroyed on purpose (<see cref="Dispose"/>) is not
/// recovered.
/// </para>
/// </remarks>
internal sealed class WebGpuDevice : IDisposable
{
    /// <summary>The 2D texture limit every WebGPU device has without asking for more (the specification's default).</summary>
    public const int MaxTextureDimension2D = 8192;

    private static readonly int[] s_recoveryDelaysMs = [25, 50, 100, 250, 500];

    private static WebGpuDevice? s_current;
    private static TaskCompletionSource<nint>? s_adapterRequest;
    private static TaskCompletionSource<nint>? s_deviceRequest;
    private static string s_lastMessage = "";

    private WGPUInstance _instance;
    private WGPUAdapter _adapter;
    private bool _disposed;

    private WebGpuDevice(WGPUInstance instance)
    {
        _instance = instance;
        _effects = new WebGpuEffectCache { ValidationFailed = () => EffectValidationFailedCallback?.Invoke() };
    }

    /// <summary>The instance surfaces are created on.</summary>
    public WGPUInstance Instance => _instance;

    /// <summary>The adapter, for surface capabilities.</summary>
    public WGPUAdapter Adapter => _adapter;

    /// <summary>The device.</summary>
    public WGPUDevice Device { get; private set; }

    /// <summary>The device's queue.</summary>
    public WGPUQueue Queue { get; private set; }

    /// <summary>The canvas format the browser prefers, which every pipeline renders to.</summary>
    public WGPUTextureFormat Format { get; private set; }

    /// <summary>Group 0 of the scene pipelines: the per-pass uniforms (dynamic offset) and the eight instance arrays.</summary>
    public WGPUBindGroupLayout SceneLayout { get; private set; }

    /// <summary>Group 1 of the monochrome sprite pipeline: the mask texture.</summary>
    public WGPUBindGroupLayout MaskLayout { get; private set; }

    /// <summary>Group 1 of the colour sprite pipeline: the image and the linear sampler.</summary>
    public WGPUBindGroupLayout ImageLayout { get; private set; }

    /// <summary>Group 1 of the composite pipeline: the sampler, the layer texture, the backdrop and the composite uniforms (dynamic offset).</summary>
    public WGPUBindGroupLayout CompositeLayout { get; private set; }

    /// <summary>Group 1 of the path pipeline: the coverage and colour array textures.</summary>
    public WGPUBindGroupLayout PathLayout { get; private set; }

    /// <summary>Group 1 of the paths' blur pipeline: the coverage array texture and the paint uniforms (dynamic offset).</summary>
    public WGPUBindGroupLayout PathBlurLayout { get; private set; }

    /// <summary>Group 1 of the paths' paint pipelines: the paint uniforms (dynamic offset) and the blur array texture.</summary>
    public WGPUBindGroupLayout PathPaintLayout { get; private set; }

    /// <summary>Group 0 of the blur and downsampling pipelines: their uniforms (dynamic offset), the source and the sampler.</summary>
    public WGPUBindGroupLayout BlurLayout { get; private set; }

    /// <summary>Group 0 of the read-back pipeline: the texture being read.</summary>
    public WGPUBindGroupLayout ReadbackLayout { get; private set; }

    /// <summary>Group 0 of the NV12 video conversion pipeline: uniforms, luma, chroma, sampler.</summary>
    public WGPUBindGroupLayout YuvLayout { get; private set; }

    /// <summary>Group 0 of custom effect passes: dynamic <see cref="EffectUniforms"/> buffer.</summary>
    public WGPUBindGroupLayout EffectLayout { get; private set; }

    /// <summary>Groups 1 and 2 of custom effect passes: texture and filtering sampler.</summary>
    public WGPUBindGroupLayout EffectInputLayout { get; private set; }

    /// <summary>Pipeline layout shared by every custom <see cref="EffectShader"/> pipeline.</summary>
    public WGPUPipelineLayout EffectPipelineLayout { get; private set; }

    private readonly WebGpuEffectCache _effects;

    internal string? LastEffectError => _effects.LastError;

    internal bool TryPrepareEffect(EffectShader shader) => _effects.TryPrepare(this, shader);

    internal bool TryGetEffectPipeline(EffectShader shader, bool blend, out WGPURenderPipeline pipeline) =>
        _effects.TryGetPipeline(this, shader, blend, out pipeline);

    /// <summary>Bilinear, clamped to the edge, linear between mipmap levels.</summary>
    public WGPUSampler LinearSampler { get; private set; }

    /// <summary>The quad pipeline.</summary>
    public WGPURenderPipeline QuadPipeline { get; private set; }

    /// <summary>The monochrome sprite pipeline.</summary>
    public WGPURenderPipeline MonoSpritePipeline { get; private set; }

    /// <summary>The shadow pipeline.</summary>
    public WGPURenderPipeline ShadowPipeline { get; private set; }

    /// <summary>The underline pipeline.</summary>
    public WGPURenderPipeline UnderlinePipeline { get; private set; }

    /// <summary>The colour sprite pipeline.</summary>
    public WGPURenderPipeline PolySpritePipeline { get; private set; }

    /// <summary>The layer composite pipeline.</summary>
    public WGPURenderPipeline CompositePipeline { get; private set; }

    /// <summary>The path pipeline: paths drawn in the scene's order, reading the coverage texture.</summary>
    public WGPURenderPipeline PathPipeline { get; private set; }

    /// <summary>The coverage pass's fill of a piece's triangles into the stencil by the non-zero rule, writing no colour.</summary>
    public WGPURenderPipeline PathNonZeroPipeline { get; private set; }

    /// <summary>The coverage pass's fill of a piece's triangles into the stencil by the even-odd rule, writing no colour.</summary>
    public WGPURenderPipeline PathEvenOddPipeline { get; private set; }

    /// <summary>The coverage pass's quad that writes a piece's alpha (the blend constant) where the stencil is not zero.</summary>
    public WGPURenderPipeline PathCoverPipeline { get; private set; }

    /// <summary>The blur pass's quad that blurs a silhouette along its rows, single-sampled and unblended.</summary>
    public WGPURenderPipeline PathBlurPipeline { get; private set; }

    /// <summary>The colour pass's fill of a piece's triangles into the stencil by the non-zero rule, writing no colour.</summary>
    public WGPURenderPipeline PathColorNonZeroPipeline { get; private set; }

    /// <summary>The colour pass's fill of a piece's triangles into the stencil by the even-odd rule, writing no colour.</summary>
    public WGPURenderPipeline PathColorEvenOddPipeline { get; private set; }

    /// <summary>The colour pass's quad that zeroes the stencil where it is not zero, writing no colour.</summary>
    public WGPURenderPipeline PathColorResetPipeline { get; private set; }

    /// <summary>The colour pass's quad of a paint where the stencil is not zero, blended premultiplied, zeroing the stencil there.</summary>
    public WGPURenderPipeline PathPaintPipeline { get; private set; }

    /// <summary>The colour pass's quad of a paint where the stencil is not zero, blended premultiplied, keeping the stencil.</summary>
    public WGPURenderPipeline PathPaintKeepPipeline { get; private set; }

    /// <summary>The colour pass's quad of a shadow, blended premultiplied, without the stencil.</summary>
    public WGPURenderPipeline PathShadowPipeline { get; private set; }

    /// <summary>One pass of the separable Gaussian, into a target of <see cref="Format"/>.</summary>
    public WGPURenderPipeline BlurPipeline { get; private set; }

    /// <summary>Box downsampling and plain copies, into a target of <see cref="Format"/>.</summary>
    public WGPURenderPipeline DownsamplePipeline { get; private set; }

    /// <summary>Box downsampling into rgba8unorm targets: the mipmap levels of images.</summary>
    public WGPURenderPipeline MipmapRgbaPipeline { get; private set; }

    /// <summary>Box downsampling into r8unorm targets: the mipmap levels of masks.</summary>
    public WGPURenderPipeline MipmapAlphaPipeline { get; private set; }

    /// <summary>The read-back pipeline (see <c>readback.wgsl</c>).</summary>
    public WGPURenderPipeline ReadbackPipeline { get; private set; }

    /// <summary>The NV12 YUV-to-RGBA conversion pipeline (<c>yuv.wgsl</c>).</summary>
    public WGPURenderPipeline YuvPipeline { get; private set; }

    /// <summary>A description of the adapter, for diagnostics.</summary>
    public string AdapterDescription { get; private set; } = "";

    /// <summary>Whether the device has been lost and not yet replaced.</summary>
    public bool Lost { get; private set; }

    /// <summary>Called on the UI thread when the browser loses the device; set by the platform.</summary>
    public Action? LostCallback { get; set; }

    /// <summary>Called on the UI thread when asynchronous custom effect validation fails; set by the platform.</summary>
    public Action? EffectValidationFailedCallback { get; set; }

    /// <summary>Uncaptured errors so far; tests require none.</summary>
    public int ErrorCount { get; private set; }

    /// <summary>The last uncaptured error's message.</summary>
    public string LastError { get; private set; } = "";

    /// <summary>
    /// Acquires an adapter and a device. Returns the device, or <see langword="null"/> with the reason when the
    /// browser offers no usable WebGPU (no <c>navigator.gpu</c>, no adapter, a fallback adapter, or a failed
    /// device request).
    /// </summary>
    public static async Task<(WebGpuDevice? Device, string Reason)> CreateAsync()
    {
        WGPUInstance instance = CreateInstance();
        if (instance.IsNull)
            return (null, "wgpuCreateInstance failed");

        var device = new WebGpuDevice(instance);
        string? failure = await device.AcquireAsync().ConfigureAwait(false);
        if (failure is not null)
        {
            device.Dispose();
            return (null, failure);
        }

        return (device, "");
    }

    private static unsafe WGPUInstance CreateInstance() => wgpuCreateInstance(null);

    /// <summary>Acquires a new device after a loss. Returns the reason on failure.</summary>
    public async Task<string?> RecoverAsync()
    {
        ReleaseDeviceObjects();
        string? failure = await AcquireAsync().ConfigureAwait(false);
        if (failure is null || _disposed)
            return failure;

        // After device destruction or a GPU process reset, the browser may still be tearing down the lost
        // adapter and return null from requestAdapter briefly before the replacement adapter is ready.
        foreach (int delay in s_recoveryDelaysMs)
        {
            await Task.Delay(delay).ConfigureAwait(false);
            if (_disposed)
                return failure;
            failure = await AcquireAsync().ConfigureAwait(false);
            if (failure is null)
                return null;
        }

        return failure;
    }

    private async Task<string?> AcquireAsync()
    {
        nint adapter = await RequestAdapter().ConfigureAwait(false);
        if (adapter == 0)
            return "no WebGPU adapter (" + s_lastMessage + ")";
        if (!_adapter.IsNull)
            wgpuAdapterRelease(_adapter);
        _adapter = Unsafe.BitCast<nint, WGPUAdapter>(adapter);
        AdapterDescription = DescribeAdapter(_adapter);

        nint device = await RequestDevice().ConfigureAwait(false);
        if (device == 0)
            return "the WebGPU device request failed (" + s_lastMessage + ")";

        Device = Unsafe.BitCast<nint, WGPUDevice>(device);
        Queue = wgpuDeviceGetQueue(Device);
        Format = PreferredCanvasFormat();
        s_current = this;
        Lost = false;
        CreatePipelines();
        return null;
    }

    private unsafe Task<nint> RequestAdapter()
    {
        s_adapterRequest = new TaskCompletionSource<nint>(TaskCreationOptions.RunContinuationsAsynchronously);
        WGPURequestAdapterOptions options = default;
        options.FeatureLevel = WGPUFeatureLevel.Core;
        WGPURequestAdapterCallbackInfo callback = default;
        callback.Mode = WGPUCallbackMode.AllowSpontaneous;
        callback.Callback = &OnAdapter;
        wgpuInstanceRequestAdapter(_instance, &options, callback);
        return s_adapterRequest.Task;
    }

    private unsafe Task<nint> RequestDevice()
    {
        s_deviceRequest = new TaskCompletionSource<nint>(TaskCreationOptions.RunContinuationsAsynchronously);
        WGPUDeviceDescriptor descriptor = default;
        descriptor.DeviceLostCallbackInfo.Mode = WGPUCallbackMode.AllowSpontaneous;
        descriptor.DeviceLostCallbackInfo.Callback = &OnDeviceLost;
        descriptor.UncapturedErrorCallbackInfo.Callback = &OnUncapturedError;
        WGPURequestDeviceCallbackInfo callback = default;
        callback.Mode = WGPUCallbackMode.AllowSpontaneous;
        callback.Callback = &OnDevice;
        wgpuAdapterRequestDevice(_adapter, &descriptor, callback);
        return s_deviceRequest.Task;
    }

    private static unsafe string DescribeAdapter(WGPUAdapter adapter)
    {
        WGPUAdapterInfo info = default;
        if (wgpuAdapterGetInfo(adapter, &info) != WGPUStatus.Success)
            return "";
        string text = Encoding.UTF8.GetString(info.Vendor.AsSpan()) + " " + Encoding.UTF8.GetString(info.Architecture.AsSpan());
        wgpuAdapterInfoFreeMembers(info);
        return text.Trim();
    }

    private static WGPUTextureFormat PreferredCanvasFormat() =>
        WebGpuBrowser.fuju_web_preferred_canvas_format() == 1 ? WGPUTextureFormat.RGBA8Unorm : WGPUTextureFormat.BGRA8Unorm;

    private unsafe void CreatePipelines()
    {
        WGPUDevice device = Device;

        // Group 0 of the scene: uniforms (binding 0, one slot per pass) and the instance arrays (1 to 8): eight
        // storage buffers per stage, the default limit every WebGPU device has without asking for more.
        WGPUBindGroupLayoutEntry* scene = stackalloc WGPUBindGroupLayoutEntry[9];
        for (int i = 0; i < 9; i++)
        {
            scene[i] = default;
            scene[i].Binding = (uint)i;
            scene[i].Visibility = WGPUShaderStage.Vertex | WGPUShaderStage.Fragment;
            scene[i].Buffer.Type = i == 0 ? WGPUBufferBindingType.Uniform : WGPUBufferBindingType.ReadOnlyStorage;
        }
        scene[0].Buffer.HasDynamicOffset = 1;
        scene[0].Buffer.MinBindingSize = (ulong)sizeof(Shaders.Uniforms);
        SceneLayout = CreateLayout(device, scene, 9);

        WGPUBindGroupLayoutEntry* entries = stackalloc WGPUBindGroupLayoutEntry[5];
        entries[0] = TextureEntry(0, WGPUTextureSampleType.UnfilterableFloat);
        MaskLayout = CreateLayout(device, entries, 1);
        ReadbackLayout = CreateLayout(device, entries, 1);

        entries[0] = TextureEntry(1, WGPUTextureSampleType.Float);
        entries[1] = SamplerEntry(2);
        ImageLayout = CreateLayout(device, entries, 2);

        entries[0] = ArrayTextureEntry(6);
        entries[1] = ArrayTextureEntry(9);
        PathLayout = CreateLayout(device, entries, 2);

        entries[0] = ArrayTextureEntry(6);
        entries[1] = UniformEntry(7, sizeof(PathPaintUniforms));
        PathBlurLayout = CreateLayout(device, entries, 2);

        entries[0] = UniformEntry(7, sizeof(PathPaintUniforms));
        entries[1] = ArrayTextureEntry(8);
        PathPaintLayout = CreateLayout(device, entries, 2);

        entries[0] = SamplerEntry(2);
        entries[1] = TextureEntry(3, WGPUTextureSampleType.UnfilterableFloat);
        entries[2] = TextureEntry(4, WGPUTextureSampleType.Float);
        entries[3] = UniformEntry(5, sizeof(Shaders.CompositeUniforms));
        entries[4] = ArrayTextureEntry(6);
        CompositeLayout = CreateLayout(device, entries, 5);

        entries[0] = UniformEntry(0, sizeof(Shaders.BlurUniforms));
        entries[1] = TextureEntry(1, WGPUTextureSampleType.Float);
        entries[2] = SamplerEntry(2);
        BlurLayout = CreateLayout(device, entries, 3);

        entries[0] = UniformEntry(0, sizeof(Shaders.YuvUniforms));
        entries[1] = TextureEntry(1, WGPUTextureSampleType.Float);
        entries[2] = TextureEntry(2, WGPUTextureSampleType.Float);
        entries[3] = SamplerEntry(3);
        YuvLayout = CreateLayout(device, entries, 4);

        entries[0] = UniformEntry(0, sizeof(EffectUniforms));
        entries[0].Visibility = WGPUShaderStage.Vertex | WGPUShaderStage.Fragment;
        entries[1] = default;
        entries[1].Binding = 1;
        entries[1].Visibility = WGPUShaderStage.Fragment;
        entries[1].Buffer.Type = WGPUBufferBindingType.ReadOnlyStorage;
        EffectLayout = CreateLayout(device, entries, 2);

        entries[0] = TextureEntry(0, WGPUTextureSampleType.Float);
        entries[1] = SamplerEntry(1);
        EffectInputLayout = CreateLayout(device, entries, 2);

        WGPUBindGroupLayout* effectLayouts = stackalloc WGPUBindGroupLayout[3] { EffectLayout, EffectInputLayout, EffectInputLayout };
        EffectPipelineLayout = CreatePipelineLayout(device, effectLayouts, 3);

        WGPUSamplerDescriptor sampler = default;
        sampler.AddressModeU = sampler.AddressModeV = sampler.AddressModeW = WGPUAddressMode.ClampToEdge;
        sampler.MagFilter = sampler.MinFilter = WGPUFilterMode.Linear;
        sampler.MipmapFilter = WGPUMipmapFilterMode.Linear;
        sampler.LodMinClamp = 0;
        sampler.LodMaxClamp = 32;
        sampler.MaxAnisotropy = 1;
        LinearSampler = wgpuDeviceCreateSampler(device, &sampler);

        WGPUShaderModule module = CreateModule(device, Shaders.WebGpuWgsl);
        WGPUBindGroupLayout* layouts = stackalloc WGPUBindGroupLayout[3];
        layouts[0] = SceneLayout;
        WGPUPipelineLayout sceneOnly = CreatePipelineLayout(device, layouts, 1);
        layouts[1] = MaskLayout;
        WGPUPipelineLayout maskLayout = CreatePipelineLayout(device, layouts, 2);
        layouts[1] = ImageLayout;
        WGPUPipelineLayout imageLayout = CreatePipelineLayout(device, layouts, 2);
        layouts[1] = CompositeLayout;
        WGPUPipelineLayout compositeLayout = CreatePipelineLayout(device, layouts, 2);
        layouts[1] = PathLayout;
        WGPUPipelineLayout pathLayout = CreatePipelineLayout(device, layouts, 2);
        layouts[1] = PathBlurLayout;
        WGPUPipelineLayout pathBlurLayout = CreatePipelineLayout(device, layouts, 2);
        layouts[1] = PathPaintLayout;
        layouts[2] = ImageLayout; // The texture of an image paint, the group of a colour sprite's.
        WGPUPipelineLayout pathPaintLayout = CreatePipelineLayout(device, layouts, 3);
        QuadPipeline = CreatePipeline(device, module, sceneOnly, "quad_vertex"u8, "quad_fragment"u8, Format, blend: true, WGPUPrimitiveTopology.TriangleStrip);
        MonoSpritePipeline = CreatePipeline(device, module, maskLayout, "mono_sprite_vertex"u8, "mono_sprite_fragment"u8, Format, blend: true, WGPUPrimitiveTopology.TriangleStrip);
        ShadowPipeline = CreatePipeline(device, module, sceneOnly, "shadow_vertex"u8, "shadow_fragment"u8, Format, blend: true, WGPUPrimitiveTopology.TriangleStrip);
        UnderlinePipeline = CreatePipeline(device, module, sceneOnly, "underline_vertex"u8, "underline_fragment"u8, Format, blend: true, WGPUPrimitiveTopology.TriangleStrip);
        PolySpritePipeline = CreatePipeline(device, module, imageLayout, "poly_sprite_vertex"u8, "poly_sprite_fragment"u8, Format, blend: true, WGPUPrimitiveTopology.TriangleStrip);
        CompositePipeline = CreatePipeline(device, module, compositeLayout, "composite_vertex"u8, "composite_fragment"u8, Format, blend: true, WGPUPrimitiveTopology.TriangleStrip);
        PathPipeline = CreatePipeline(device, module, pathLayout, "path_vertex"u8, "path_fragment"u8, Format, blend: true, WGPUPrimitiveTopology.TriangleStrip);
        CreatePathPipelines(device, module, sceneOnly, pathBlurLayout, pathPaintLayout);
        wgpuPipelineLayoutRelease(sceneOnly);
        wgpuPipelineLayoutRelease(maskLayout);
        wgpuPipelineLayoutRelease(imageLayout);
        wgpuPipelineLayoutRelease(compositeLayout);
        wgpuPipelineLayoutRelease(pathLayout);
        wgpuPipelineLayoutRelease(pathBlurLayout);
        wgpuPipelineLayoutRelease(pathPaintLayout);
        wgpuShaderModuleRelease(module);

        WGPUShaderModule blur = CreateModule(device, Shaders.BlurWgsl);
        WGPUBindGroupLayout blurGroup = BlurLayout;
        WGPUPipelineLayout blurLayout = CreatePipelineLayout(device, &blurGroup, 1);
        BlurPipeline = CreatePipeline(device, blur, blurLayout, "fullscreen_vertex"u8, "blur_fragment"u8, Format, blend: false, WGPUPrimitiveTopology.TriangleStrip);
        DownsamplePipeline = CreatePipeline(device, blur, blurLayout, "fullscreen_vertex"u8, "downsample_fragment"u8, Format, blend: false, WGPUPrimitiveTopology.TriangleStrip);
        MipmapRgbaPipeline = CreatePipeline(device, blur, blurLayout, "fullscreen_vertex"u8, "downsample_fragment"u8, WGPUTextureFormat.RGBA8Unorm, blend: false, WGPUPrimitiveTopology.TriangleStrip);
        MipmapAlphaPipeline = CreatePipeline(device, blur, blurLayout, "fullscreen_vertex"u8, "downsample_fragment"u8, WGPUTextureFormat.R8Unorm, blend: false, WGPUPrimitiveTopology.TriangleStrip);
        wgpuPipelineLayoutRelease(blurLayout);
        wgpuShaderModuleRelease(blur);

        WGPUShaderModule readback = CreateModule(device, Shaders.ReadbackWgsl);
        WGPUBindGroupLayout readbackGroup = ReadbackLayout;
        WGPUPipelineLayout readbackLayout = CreatePipelineLayout(device, &readbackGroup, 1);
        ReadbackPipeline = CreatePipeline(device, readback, readbackLayout, "readback_vertex"u8, "readback_fragment"u8, Format, blend: false, WGPUPrimitiveTopology.TriangleList);
        wgpuPipelineLayoutRelease(readbackLayout);
        wgpuShaderModuleRelease(readback);

        WGPUShaderModule yuv = CreateModule(device, Shaders.YuvWgsl);
        WGPUBindGroupLayout yuvGroup = YuvLayout;
        WGPUPipelineLayout yuvLayout = CreatePipelineLayout(device, &yuvGroup, 1);
        YuvPipeline = CreatePipeline(device, yuv, yuvLayout, "yuv_vertex"u8, "yuv_fragment"u8, WGPUTextureFormat.RGBA8Unorm, blend: false, WGPUPrimitiveTopology.TriangleStrip);
        wgpuPipelineLayoutRelease(yuvLayout);
        wgpuShaderModuleRelease(yuv);
    }

    private static WGPUBindGroupLayoutEntry TextureEntry(uint binding, WGPUTextureSampleType type)
    {
        WGPUBindGroupLayoutEntry entry = default;
        entry.Binding = binding;
        entry.Visibility = WGPUShaderStage.Fragment;
        entry.Texture.SampleType = type;
        entry.Texture.ViewDimension = WGPUTextureViewDimension.D2;
        return entry;
    }

    private static WGPUBindGroupLayoutEntry ArrayTextureEntry(uint binding)
    {
        WGPUBindGroupLayoutEntry entry = TextureEntry(binding, WGPUTextureSampleType.UnfilterableFloat);
        entry.Texture.ViewDimension = WGPUTextureViewDimension.D2Array;
        return entry;
    }

    private static WGPUBindGroupLayoutEntry SamplerEntry(uint binding)
    {
        WGPUBindGroupLayoutEntry entry = default;
        entry.Binding = binding;
        entry.Visibility = WGPUShaderStage.Fragment;
        entry.Sampler.Type = WGPUSamplerBindingType.Filtering;
        return entry;
    }

    private static WGPUBindGroupLayoutEntry UniformEntry(uint binding, int size)
    {
        WGPUBindGroupLayoutEntry entry = default;
        entry.Binding = binding;
        entry.Visibility = WGPUShaderStage.Fragment;
        entry.Buffer.Type = WGPUBufferBindingType.Uniform;
        entry.Buffer.HasDynamicOffset = 1;
        entry.Buffer.MinBindingSize = (ulong)size;
        return entry;
    }

    private static unsafe WGPUBindGroupLayout CreateLayout(WGPUDevice device, WGPUBindGroupLayoutEntry* entries, int count)
    {
        WGPUBindGroupLayoutDescriptor descriptor = default;
        descriptor.EntryCount = (nuint)count;
        descriptor.Entries = entries;
        return wgpuDeviceCreateBindGroupLayout(device, &descriptor);
    }

    private static unsafe WGPUPipelineLayout CreatePipelineLayout(WGPUDevice device, WGPUBindGroupLayout* layouts, int count)
    {
        WGPUPipelineLayoutDescriptor descriptor = default;
        descriptor.BindGroupLayoutCount = (nuint)count;
        descriptor.BindGroupLayouts = layouts;
        return wgpuDeviceCreatePipelineLayout(device, &descriptor);
    }

    private static unsafe WGPUShaderModule CreateModule(WGPUDevice device, ReadOnlySpan<byte> wgsl)
    {
        WGPUShaderSourceWGSL source = default;
        source.Chain.SType = WGPUSType.ShaderSourceWGSL;
        source.Code = WGPUStringView.Literal(wgsl);
        WGPUShaderModuleDescriptor descriptor = default;
        descriptor.NextInChain = &source.Chain;
        return wgpuDeviceCreateShaderModule(device, &descriptor);
    }

    private static unsafe WGPURenderPipeline CreatePipeline(WGPUDevice device, WGPUShaderModule module, WGPUPipelineLayout layout,
        ReadOnlySpan<byte> vertex, ReadOnlySpan<byte> fragment, WGPUTextureFormat format, bool blend, WGPUPrimitiveTopology topology)
    {
        // Premultiplied colour over the target: (One, OneMinusSrcAlpha) for colour and alpha, as on Metal and Direct3D.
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
        fragmentState.Module = module;
        fragmentState.EntryPoint = WGPUStringView.Literal(fragment);
        fragmentState.TargetCount = 1;
        fragmentState.Targets = &target;

        WGPURenderPipelineDescriptor descriptor = default;
        descriptor.Layout = layout;
        descriptor.Vertex.Module = module;
        descriptor.Vertex.EntryPoint = WGPUStringView.Literal(vertex);
        descriptor.Primitive.Topology = topology;
        descriptor.Primitive.FrontFace = WGPUFrontFace.CCW;
        descriptor.Primitive.CullMode = WGPUCullMode.None;
        descriptor.Multisample.Count = 1;
        descriptor.Multisample.Mask = 0xFFFFFFFF;
        descriptor.Fragment = &fragmentState;
        return wgpuDeviceCreateRenderPipeline(device, &descriptor);
    }

    /// <summary>
    /// The pipelines of the paths' passes (see "Paths" in <c>fuju_common.wgsl</c>). The coverage pass draws into an R8
    /// target, the colour pass into an RGBA8 one, both with four samples per pixel and an 8-bit stencil; the blur pass
    /// into a single-sampled R8 target without one.
    /// </summary>
    private unsafe void CreatePathPipelines(WGPUDevice device, WGPUShaderModule module, WGPUPipelineLayout sceneOnly,
        WGPUPipelineLayout blurLayout, WGPUPipelineLayout paintLayout)
    {
        const WGPUTextureFormat r8 = WGPUTextureFormat.R8Unorm, rgba8 = WGPUTextureFormat.RGBA8Unorm;
        const int samples = Shaders.PathSampleCount;
        ReadOnlySpan<byte> points = "path_coverage_vertex"u8, quad = "path_cover_vertex"u8, stencil = "path_stencil_fragment"u8;
        PathNonZeroPipeline = CreatePathPipeline(device, module, sceneOnly, points, stencil, r8, PathBlend.NoWrite, samples,
            WGPUCompareFunction.Always, WGPUStencilOperation.IncrementWrap, WGPUStencilOperation.DecrementWrap);
        PathEvenOddPipeline = CreatePathPipeline(device, module, sceneOnly, points, stencil, r8, PathBlend.NoWrite, samples,
            WGPUCompareFunction.Always, WGPUStencilOperation.Invert, WGPUStencilOperation.Invert);
        PathCoverPipeline = CreatePathPipeline(device, module, sceneOnly, quad, "path_cover_fragment"u8, r8, PathBlend.Constant, samples,
            WGPUCompareFunction.NotEqual, WGPUStencilOperation.Zero, WGPUStencilOperation.Zero);
        PathBlurPipeline = CreatePathPipeline(device, module, blurLayout, quad, "path_blur_fragment"u8, r8, PathBlend.None, 1,
            WGPUCompareFunction.Always, WGPUStencilOperation.Keep, WGPUStencilOperation.Keep);
        PathColorNonZeroPipeline = CreatePathPipeline(device, module, sceneOnly, points, stencil, rgba8, PathBlend.NoWrite, samples,
            WGPUCompareFunction.Always, WGPUStencilOperation.IncrementWrap, WGPUStencilOperation.DecrementWrap);
        PathColorEvenOddPipeline = CreatePathPipeline(device, module, sceneOnly, points, stencil, rgba8, PathBlend.NoWrite, samples,
            WGPUCompareFunction.Always, WGPUStencilOperation.Invert, WGPUStencilOperation.Invert);
        PathColorResetPipeline = CreatePathPipeline(device, module, sceneOnly, quad, stencil, rgba8, PathBlend.NoWrite, samples,
            WGPUCompareFunction.NotEqual, WGPUStencilOperation.Zero, WGPUStencilOperation.Zero);
        PathPaintPipeline = CreatePathPipeline(device, module, paintLayout, quad, "path_paint_fragment"u8, rgba8, PathBlend.Premultiplied, samples,
            WGPUCompareFunction.NotEqual, WGPUStencilOperation.Zero, WGPUStencilOperation.Zero);
        PathPaintKeepPipeline = CreatePathPipeline(device, module, paintLayout, quad, "path_paint_fragment"u8, rgba8, PathBlend.Premultiplied, samples,
            WGPUCompareFunction.NotEqual, WGPUStencilOperation.Keep, WGPUStencilOperation.Keep);
        PathShadowPipeline = CreatePathPipeline(device, module, paintLayout, quad, "path_paint_fragment"u8, rgba8, PathBlend.Premultiplied, samples,
            WGPUCompareFunction.Always, WGPUStencilOperation.Keep, WGPUStencilOperation.Keep);
    }

    /// <summary>How a pipeline of the path passes writes its target.</summary>
    private enum PathBlend
    {
        /// <summary>Replaces it.</summary>
        None,

        /// <summary>Writes no colour: only the stencil changes.</summary>
        NoWrite,

        /// <summary>
        /// The blend constant over what is there, (Constant, OneMinusConstant): one written by the fragment, scaled by a
        /// piece's alpha set as the blend constant, over what the pieces before it wrote.
        /// </summary>
        Constant,

        /// <summary>Premultiplied colour over what is there, (One, OneMinusSrcAlpha).</summary>
        Premultiplied,
    }

    /// <summary>
    /// A pipeline of the path passes, with no culling. With <paramref name="vertex"/> <c>path_coverage_vertex</c> it draws
    /// a piece's triangles from the vertex buffer of points; otherwise a quad over the whole target, which the scissor
    /// keeps to one rectangle. A multisampled pipeline has an 8-bit stencil, compared with <paramref name="compare"/>,
    /// applying <paramref name="front"/> under front faces and <paramref name="back"/> under back faces where it passes;
    /// a single-sampled one has none.
    /// </summary>
    private static unsafe WGPURenderPipeline CreatePathPipeline(WGPUDevice device, WGPUShaderModule module, WGPUPipelineLayout layout,
        ReadOnlySpan<byte> vertex, ReadOnlySpan<byte> fragment, WGPUTextureFormat format, PathBlend blend, int samples,
        WGPUCompareFunction compare, WGPUStencilOperation front, WGPUStencilOperation back)
    {
        WGPUBlendState blendState = default;
        blendState.Color.Operation = WGPUBlendOperation.Add;
        blendState.Color.SrcFactor = blend == PathBlend.Constant ? WGPUBlendFactor.Constant : WGPUBlendFactor.One;
        blendState.Color.DstFactor = blend == PathBlend.Constant ? WGPUBlendFactor.OneMinusConstant : WGPUBlendFactor.OneMinusSrcAlpha;
        blendState.Alpha = blendState.Color;

        WGPUColorTargetState target = default;
        target.Format = format;
        target.Blend = blend is PathBlend.Constant or PathBlend.Premultiplied ? &blendState : null;
        target.WriteMask = blend == PathBlend.NoWrite ? WGPUColorWriteMask.None : WGPUColorWriteMask.All;

        WGPUFragmentState fragmentState = default;
        fragmentState.Module = module;
        fragmentState.EntryPoint = WGPUStringView.Literal(fragment);
        fragmentState.TargetCount = 1;
        fragmentState.Targets = &target;

        WGPUVertexAttribute attribute = default;
        attribute.Format = WGPUVertexFormat.Float32x2;
        attribute.ShaderLocation = 0;
        WGPUVertexBufferLayout points = default;
        points.StepMode = WGPUVertexStepMode.Vertex;
        points.ArrayStride = Shaders.PathVertexStride;
        points.AttributeCount = 1;
        points.Attributes = &attribute;

        WGPUDepthStencilState stencil = default;
        stencil.Format = WGPUTextureFormat.Stencil8;
        stencil.DepthWriteEnabled = WGPUOptionalBool.False;
        stencil.StencilFront.Compare = stencil.StencilBack.Compare = compare;
        stencil.StencilFront.FailOp = stencil.StencilBack.FailOp = WGPUStencilOperation.Keep;
        stencil.StencilFront.DepthFailOp = stencil.StencilBack.DepthFailOp = WGPUStencilOperation.Keep;
        stencil.StencilFront.PassOp = front;
        stencil.StencilBack.PassOp = back;
        stencil.StencilReadMask = 0xFF;
        stencil.StencilWriteMask = 0xFF;

        WGPURenderPipelineDescriptor descriptor = default;
        descriptor.Layout = layout;
        descriptor.Vertex.Module = module;
        descriptor.Vertex.EntryPoint = WGPUStringView.Literal(vertex);
        if (vertex.SequenceEqual("path_coverage_vertex"u8))
        {
            descriptor.Vertex.BufferCount = 1;
            descriptor.Vertex.Buffers = &points;
            descriptor.Primitive.Topology = WGPUPrimitiveTopology.TriangleList;
        }
        else
        {
            descriptor.Primitive.Topology = WGPUPrimitiveTopology.TriangleStrip;
        }
        descriptor.Primitive.FrontFace = WGPUFrontFace.CCW;
        descriptor.Primitive.CullMode = WGPUCullMode.None;
        descriptor.DepthStencil = samples > 1 ? &stencil : null;
        descriptor.Multisample.Count = (uint)samples;
        descriptor.Multisample.Mask = 0xFFFFFFFF;
        descriptor.Fragment = &fragmentState;
        return wgpuDeviceCreateRenderPipeline(device, &descriptor);
    }

    /// <summary>For tests: destroys the device as a GPU reset would and reports it as lost.</summary>
    internal void SimulateLoss()
    {
        if (Device.IsNull || Lost)
            return;
        Lost = true;
        wgpuDeviceDestroy(Device);
        LostCallback?.Invoke();
    }

    private void ReleaseDeviceObjects()
    {
        Release(QuadPipeline);
        Release(MonoSpritePipeline);
        Release(ShadowPipeline);
        Release(UnderlinePipeline);
        Release(PolySpritePipeline);
        Release(CompositePipeline);
        Release(PathPipeline);
        Release(PathNonZeroPipeline);
        Release(PathEvenOddPipeline);
        Release(PathCoverPipeline);
        Release(PathBlurPipeline);
        Release(PathColorNonZeroPipeline);
        Release(PathColorEvenOddPipeline);
        Release(PathColorResetPipeline);
        Release(PathPaintPipeline);
        Release(PathPaintKeepPipeline);
        Release(PathShadowPipeline);
        Release(BlurPipeline);
        Release(DownsamplePipeline);
        Release(MipmapRgbaPipeline);
        Release(MipmapAlphaPipeline);
        Release(ReadbackPipeline);
        Release(YuvPipeline);
        Release(SceneLayout);
        Release(MaskLayout);
        Release(ImageLayout);
        Release(CompositeLayout);
        Release(PathLayout);
        Release(PathBlurLayout);
        Release(PathPaintLayout);
        Release(BlurLayout);
        Release(ReadbackLayout);
        Release(YuvLayout);
        _effects.Clear();
        Release(EffectLayout);
        Release(EffectInputLayout);
        if (!EffectPipelineLayout.IsNull) wgpuPipelineLayoutRelease(EffectPipelineLayout);
        if (!LinearSampler.IsNull) wgpuSamplerRelease(LinearSampler);
        if (!Queue.IsNull) wgpuQueueRelease(Queue);
        if (!Device.IsNull) wgpuDeviceRelease(Device);
        QuadPipeline = MonoSpritePipeline = ShadowPipeline = UnderlinePipeline = PolySpritePipeline = CompositePipeline = default;
        PathPipeline = PathNonZeroPipeline = PathEvenOddPipeline = PathCoverPipeline = default;
        PathBlurPipeline = PathColorNonZeroPipeline = PathColorEvenOddPipeline = PathColorResetPipeline = default;
        PathPaintPipeline = PathPaintKeepPipeline = PathShadowPipeline = default;
        BlurPipeline = DownsamplePipeline = MipmapRgbaPipeline = MipmapAlphaPipeline = ReadbackPipeline = YuvPipeline = default;
        SceneLayout = MaskLayout = ImageLayout = CompositeLayout = PathLayout = PathBlurLayout = PathPaintLayout = default;
        BlurLayout = ReadbackLayout = YuvLayout = EffectLayout = EffectInputLayout = default;
        EffectPipelineLayout = default;
        LinearSampler = default;
        Queue = default;
        Device = default;
    }

    private static void Release(WGPURenderPipeline pipeline)
    {
        if (!pipeline.IsNull)
            wgpuRenderPipelineRelease(pipeline);
    }

    private static void Release(WGPUBindGroupLayout layout)
    {
        if (!layout.IsNull)
            wgpuBindGroupLayoutRelease(layout);
    }

    /// <summary>Destroys the device and releases everything. Not reported as a loss.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        LostCallback = null;
        EffectValidationFailedCallback = null;
        if (s_current == this)
            s_current = null;
        WGPUDevice device = Device;
        if (!device.IsNull && !Lost)
            wgpuDeviceDestroy(device);
        ReleaseDeviceObjects();
        if (!_adapter.IsNull)
            wgpuAdapterRelease(_adapter);
        _adapter = default;
        if (!_instance.IsNull)
            wgpuInstanceRelease(_instance);
        _instance = default;
    }

    // ---- Callbacks from emdawnwebgpu, on the browser's main thread ----

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnAdapter(WGPURequestAdapterStatus status, WGPUAdapter adapter, WGPUCallbackStringView message, void* userdata1, void* userdata2)
    {
        s_lastMessage = Encoding.UTF8.GetString(CallbackString(message));
        s_adapterRequest?.TrySetResult(status == WGPURequestAdapterStatus.Success ? adapter.Handle : 0);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnDevice(WGPURequestDeviceStatus status, WGPUDevice device, WGPUCallbackStringView message, void* userdata1, void* userdata2)
    {
        s_lastMessage = Encoding.UTF8.GetString(CallbackString(message));
        s_deviceRequest?.TrySetResult(status == WGPURequestDeviceStatus.Success ? device.Handle : 0);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnDeviceLost(WGPUDevice* device, WGPUDeviceLostReason reason, WGPUCallbackStringView message, void* userdata1, void* userdata2)
    {
        WebGpuDevice? current = s_current;
        if (current is null || current._disposed || reason == WGPUDeviceLostReason.Destroyed || reason == WGPUDeviceLostReason.CallbackCancelled)
            return;
        try
        {
            Browser.Log(1, "Fuju: the WebGPU device was lost: " + Encoding.UTF8.GetString(CallbackString(message)));
            current.Lost = true;
            current.LostCallback?.Invoke();
        }
        catch (Exception e)
        {
            WebPlatform.ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnUncapturedError(WGPUDevice* device, WGPUErrorType type, WGPUCallbackStringView message, void* userdata1, void* userdata2)
    {
        WebGpuDevice? current = s_current;
        string text = Encoding.UTF8.GetString(CallbackString(message));
        if (current is not null)
        {
            current.ErrorCount++;
            current.LastError = text;
        }
        Browser.Log(2, "Fuju: WebGPU error (type " + ((uint)type).ToString() + "): " + text);
    }
}

/// <summary>The page functions the WebGPU renderer needs besides <c>webgpu.h</c>.</summary>
internal static unsafe class WebGpuBrowser
{
    /// <summary><c>navigator.gpu.getPreferredCanvasFormat()</c>: 1 for rgba8unorm, 2 for bgra8unorm.</summary>
    [DllImport(Libraries.Browser)]
    public static extern int fuju_web_preferred_canvas_format();
}
