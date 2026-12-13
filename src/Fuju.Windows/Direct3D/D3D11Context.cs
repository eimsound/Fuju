using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Direct3D;

/// <summary>
/// The Direct3D 11 objects every renderer in the process shares: the device and its immediate context,
/// the DXGI factory, the shaders, the fixed pipeline states, the per-pass constant buffer and the
/// instance-index buffer. Created on first use and kept for the life of the process.
/// </summary>
/// <remarks>
/// <para>
/// The hardware device runs on the default adapter, the one that drives the primary display. That is
/// where window surfaces are composed, so presenting needs no copy between adapters, and on machines with
/// two GPUs a user interface does not wake the discrete one. The device is created single-threaded: the
/// renderer contract has every call on the UI thread, and the immediate context is not thread-safe in
/// any case.
/// </para>
/// <para>
/// Feature level 11_0 or 11_1 is requested; every GPU that runs Windows 11 has one of them, and so has
/// WARP, the software rasteriser, which <see cref="CreateWarp"/> selects for tests.
/// </para>
/// <para>
/// <b>Device loss.</b> When a renderer finds the device removed or reset (a driver update or crash, a GPU
/// reset, the adapter going away), it calls <see cref="Replace"/>: the first call creates a new context of the
/// same kind, on whatever is now the default adapter, releases this context's objects and, for the shared
/// context, makes the new one <see cref="Shared"/>. Every renderer of the old context moves to the new one the
/// next time it is used (<see cref="Latest"/>), recreating what it owns there. The old device and its immediate
/// context stay alive until the last of its renderers has moved (<see cref="Attach"/>, <see cref="Detach"/>): a
/// renderer that releases a swap chain flushes the old context, which destroys the swap chain at once, so that
/// a new one can be created for the same window. <see cref="SimulateDeviceRemoval"/>
/// makes the renderers of a context behave, at their next device call, as if that call had reported
/// <c>DXGI_ERROR_DEVICE_REMOVED</c>; it is how the tests exercise recovery, since a real removal cannot be
/// caused without resetting the user's GPU.
/// </para>
/// </remarks>
internal sealed unsafe class D3D11Context
{
    /// <summary>Instance indices allocated when the index buffer is first created.</summary>
    private const int MinimumInstanceIndices = 1024;

    private static D3D11Context? s_shared;

    /// <summary>The PCI vendor id of Microsoft's adapters (WARP, the Basic Render Driver).</summary>
    private const uint MicrosoftVendorId = 0x1414;

    private readonly bool _warp;
    private void* _instanceIndices;
    private int _instanceIndexCapacity;
    private D3D11Context? _successor;
    private int _renderers;

    private D3D11Context(bool warp, int generation)
    {
        _warp = warp;
        Generation = generation;
        uint* levels = stackalloc uint[2] { D3D.D3D_FEATURE_LEVEL_11_1, D3D.D3D_FEATURE_LEVEL_11_0 };
        ID3D11Device* device = null;
        ID3D11DeviceContext* context = null;
        uint level = 0;
        int hr = D3D11Exports.D3D11CreateDevice(null, warp ? D3D.D3D_DRIVER_TYPE_WARP : D3D.D3D_DRIVER_TYPE_HARDWARE, 0,
            D3D.D3D11_CREATE_DEVICE_SINGLETHREADED, levels, 2, D3D.D3D11_SDK_VERSION, &device, &level, &context);
        if (hr < 0)
            throw new NotSupportedException("No Direct3D 11 device with feature level 11_0 is available (HRESULT 0x" + ((uint)hr).ToString("X8") + ").");
        Device = device;
        Context = context;
        FeatureLevel = level;

        // The factory that created the device's adapter, which swap chains must come from.
        IDXGIDevice* dxgiDevice = null;
        Guid iidDevice = Iids.IDXGIDevice;
        Com.Check(Com.QueryInterface(device, &iidDevice, (void**)&dxgiDevice), "QueryInterface(IDXGIDevice)");
        IDXGIAdapter1* adapter = null;
        hr = dxgiDevice->GetAdapter(&adapter);
        Com.Release(dxgiDevice);
        Com.Check(hr, "IDXGIDevice::GetAdapter");

        DXGI_ADAPTER_DESC1 desc;
        Com.Check(adapter->GetDesc1(&desc), "IDXGIAdapter1::GetDesc1");
        AdapterName = new string(desc.Description);
        // Microsoft's own adapters are software: WARP, and the Basic Render Driver of a machine without a GPU
        // driver (a virtual machine), which draws with WARP without carrying the software flag.
        IsSoftware = (desc.Flags & D3D.DXGI_ADAPTER_FLAG_SOFTWARE) != 0 || desc.VendorId == MicrosoftVendorId;

        IDXGIFactory2* factory = null;
        Guid iidFactory = Iids.IDXGIFactory2;
        hr = adapter->GetParent(&iidFactory, (void**)&factory);
        Com.Release(adapter);
        Com.Check(hr, "IDXGIAdapter::GetParent(IDXGIFactory2)");
        Factory = factory;

        CreateShaders();
        CreateStates();
    }

    /// <summary>The context shared by every renderer in the process, on the default hardware adapter.</summary>
    internal static D3D11Context Shared => s_shared ??= new D3D11Context(warp: false, generation: 0);

    /// <summary>Creates a context of its own on WARP, the software rasteriser.</summary>
    internal static D3D11Context CreateWarp() => new(warp: true, generation: 0);

    internal ID3D11Device* Device { get; private set; }

    internal ID3D11DeviceContext* Context { get; private set; }

    internal IDXGIFactory2* Factory { get; private set; }

    /// <summary>The feature level the device was created with.</summary>
    internal uint FeatureLevel { get; }

    /// <summary>The adapter's description, for diagnostics.</summary>
    internal string AdapterName { get; }

    /// <summary>Whether the adapter is a software rasteriser: WARP, or the Basic Render Driver.</summary>
    internal bool IsSoftware { get; }

    /// <summary>How many lost devices this context's line has replaced: zero for the first.</summary>
    internal int Generation { get; }

    /// <summary>Whether the device was lost and this context replaced; its renderers move to <see cref="Latest"/>.</summary>
    internal bool IsReplaced => _successor is not null;

    /// <summary>This context, or the one that replaced it after a device loss (and so on).</summary>
    internal D3D11Context Latest
    {
        get
        {
            D3D11Context context = this;
            while (context._successor is not null)
                context = context._successor;
            return context;
        }
    }

    /// <summary>Whether the device is to be treated as removed (<see cref="SimulateDeviceRemoval"/>).</summary>
    internal bool SimulatesRemoval { get; private set; }

    /// <summary>For tests: the next device call of this context's renderers reports a removed device.</summary>
    internal void SimulateDeviceRemoval() => SimulatesRemoval = true;

    /// <summary>
    /// Replaces this context after its device was lost: creates the new context on the first call and returns it
    /// (or the latest one) on every call. This context's own objects are released; its renderers release theirs.
    /// </summary>
    internal D3D11Context Replace()
    {
        if (_successor is not null)
            return Latest;
        D3D11Context next = new(_warp, Generation + 1);
        _successor = next;
        if (s_shared == this)
            s_shared = next;
        ReleaseObjects();
        if (_renderers == 0)
            ReleaseDevice();
        return next;
    }

    /// <summary>Whether the device has been released: the context was replaced and every renderer has left it.</summary>
    internal bool IsReleased => Device == null;

    /// <summary>A renderer starts using this context.</summary>
    internal void Attach() => _renderers++;

    /// <summary>
    /// A renderer stops using this context, having released everything it made on it. The last renderer to leave
    /// a replaced context releases its device.
    /// </summary>
    internal void Detach()
    {
        _renderers--;
        if (_renderers == 0 && IsReplaced)
            ReleaseDevice();
    }

    /// <summary>Unbinds everything and submits pending work, which also destroys swap chains already released.</summary>
    internal void FlushReleased()
    {
        if (Context == null)
            return;
        Context->ClearState();
        Context->Flush();
    }

    internal void* QuadVertexShader { get; private set; }

    internal void* QuadPixelShader { get; private set; }

    internal void* MonoSpriteVertexShader { get; private set; }

    internal void* MonoSpritePixelShader { get; private set; }

    internal void* ShadowVertexShader { get; private set; }

    internal void* ShadowPixelShader { get; private set; }

    internal void* UnderlineVertexShader { get; private set; }

    internal void* UnderlinePixelShader { get; private set; }

    internal void* PolySpriteVertexShader { get; private set; }

    internal void* PolySpritePixelShader { get; private set; }

    internal void* CompositeVertexShader { get; private set; }

    internal void* CompositePixelShader { get; private set; }

    /// <summary>The vertex stage of the blur, downsampling and copy passes: a strip over the whole target.</summary>
    internal void* FullscreenVertexShader { get; private set; }

    internal void* BlurPixelShader { get; private set; }

    internal void* DownsamplePixelShader { get; private set; }

    /// <summary>One colour, from <see cref="FillUniformBuffer"/>: clears a damaged rectangle of a kept frame.</summary>
    internal void* FillPixelShader { get; private set; }

    /// <summary>A video frame's Y'CbCr samples to RGB, from the planes in the image and backdrop slots.</summary>
    internal void* YuvPixelShader { get; private set; }

    /// <summary>The colour of a fill pass (<c>FillUniforms</c> in the shaders), dynamic.</summary>
    internal void* FillUniformBuffer { get; private set; }

    /// <summary>The stages of <see cref="Fuju.Graphics.PrimitiveKind.Path"/> batches.</summary>
    internal void* PathVertexShader { get; private set; }

    internal void* PathPixelShader { get; private set; }

    /// <summary>The coverage pass's fill of a piece's triangles into the stencil (<c>path_coverage_vertex</c>).</summary>
    internal void* PathCoverageVertexShader { get; private set; }

    /// <summary>The input layout of the coverage pass's triangles: one <c>float2</c> per vertex, <c>POSITION</c>.</summary>
    internal void* PathInputLayout { get; private set; }

    internal void* PathStencilPixelShader { get; private set; }

    /// <summary>The coverage pass's quad that writes a piece's alpha where the stencil is not zero.</summary>
    internal void* PathCoverVertexShader { get; private set; }

    internal void* PathCoverPixelShader { get; private set; }

    /// <summary>The blur pass's fragment, over <see cref="PathCoverVertexShader"/>'s quad: a silhouette blurred along its rows.</summary>
    internal void* PathBlurPixelShader { get; private set; }

    /// <summary>The colour pass's fragment of a paint or a shadow, over <see cref="PathCoverVertexShader"/>'s quad.</summary>
    internal void* PathPaintPixelShader { get; private set; }

    /// <summary>The per-draw constant buffer of the coverage pass (<c>PathUniforms</c> in the shaders), dynamic.</summary>
    internal void* PathUniformBuffer { get; private set; }

    /// <summary>
    /// The per-draw constant buffer of the blur and colour passes (<c>PathPaintUniforms</c> in the shaders, holding a
    /// <see cref="Fuju.Graphics.PathPaintUniforms"/>), dynamic.
    /// </summary>
    internal void* PathPaintUniformBuffer { get; private set; }

    /// <summary>Increments the stencil under front-facing triangles and decrements it under back-facing ones: the non-zero rule.</summary>
    internal void* PathNonZeroState { get; private set; }

    /// <summary>Inverts the stencil under every triangle: the even-odd rule (only its lowest bit counts).</summary>
    internal void* PathEvenOddState { get; private set; }

    /// <summary>Passes where the stencil is not zero (reference 0) and zeroes it there.</summary>
    internal void* PathCoverState { get; private set; }

    /// <summary>Passes where the stencil is not zero (reference 0) and keeps it: a paint that is not a piece's last.</summary>
    internal void* PathPaintKeepState { get; private set; }

    /// <summary>Passes everywhere and keeps the stencil: a shadow.</summary>
    internal void* PathShadowState { get; private set; }

    /// <summary>Writes no colour: the stencil fill.</summary>
    internal void* PathStencilBlendState { get; private set; }

    /// <summary>(One, InvSrcColor): a piece's alpha over what the pieces before it wrote.</summary>
    internal void* PathCoverBlendState { get; private set; }

    /// <summary>Solid fill, no culling (both facings count), the scissor rectangle on, multisampled.</summary>
    internal void* PathRasterizerState { get; private set; }

    /// <summary>As <see cref="RasterizerState"/>, with the scissor rectangle on: a pass confined to a damaged rectangle.</summary>
    internal void* ScissorRasterizerState { get; private set; }

    /// <summary>Bilinear (trilinear with mipmaps), clamped to the edge: <c>linear_sampler</c> in the shaders.</summary>
    internal void* LinearSampler { get; private set; }

    /// <summary>The per-composite constant buffer (<c>CompositeUniforms</c> in the shaders), dynamic.</summary>
    internal void* CompositeUniformBuffer { get; private set; }

    /// <summary>The per-pass constant buffer of blurs and downsampling (<c>BlurUniforms</c> in the shaders), dynamic.</summary>
    internal void* BlurUniformBuffer { get; private set; }

    /// <summary>The per-pass constant buffer of custom effect shaders (<c>FujuEffectUniforms</c> in HLSL), dynamic.</summary>
    internal void* EffectUniformBuffer { get; private set; }

    private readonly D3D11EffectCache _effects = new();

    internal string? LastEffectError => _effects.LastError;

    internal bool TryPrepareEffect(EffectShader shader) => _effects.TryPrepare(this, shader);

    internal bool TryGetEffectShaders(EffectShader shader, out void* vertexShader, out void* pixelShader) =>
        _effects.TryGetShaders(this, shader, out vertexShader, out pixelShader);

    /// <summary>
    /// The input layout of the instance-index vertex buffer; every instanced vertex shader has the same input
    /// signature. The fullscreen passes draw without one.
    /// </summary>
    internal void* InputLayout { get; private set; }

    /// <summary>Premultiplied-alpha blending: (One, InvSrcAlpha) for colour and alpha.</summary>
    internal void* BlendState { get; private set; }

    /// <summary>Solid fill, no culling, no scissor, no depth clip.</summary>
    internal void* RasterizerState { get; private set; }

    /// <summary>The per-pass constant buffer (<c>Uniforms</c> in the shaders), dynamic.</summary>
    internal void* UniformBuffer { get; private set; }

    /// <summary>
    /// An immutable per-instance vertex buffer holding 0, 1, 2, ... The input assembler adds a draw's
    /// start instance to the instance number when it fetches from it, which Direct3D 11 does not do for
    /// <c>SV_InstanceID</c>; this is how the shaders learn a primitive's index in the scene's array
    /// without a constant buffer update per batch.
    /// </summary>
    internal void* InstanceIndices => _instanceIndices;

    /// <summary>Makes <see cref="InstanceIndices"/> hold at least <paramref name="count"/> indices.</summary>
    internal void EnsureInstanceIndices(int count)
    {
        if (_instanceIndices != null && _instanceIndexCapacity >= count)
            return;

        int capacity = (int)Math.Max(MinimumInstanceIndices, System.Numerics.BitOperations.RoundUpToPowerOf2((uint)count));
        uint* indices = (uint*)NativeMemory.Alloc((nuint)capacity, sizeof(uint));
        try
        {
            for (int i = 0; i < capacity; i++)
                indices[i] = (uint)i;
            D3D11_BUFFER_DESC desc = new()
            {
                ByteWidth = (uint)capacity * sizeof(uint),
                Usage = D3D.D3D11_USAGE_IMMUTABLE,
                BindFlags = D3D.D3D11_BIND_VERTEX_BUFFER,
            };
            D3D11_SUBRESOURCE_DATA data = new() { SysMem = indices };
            void* buffer = null;
            Com.Check(Device->CreateBuffer(&desc, &data, &buffer), "CreateBuffer(instance indices)");
            Com.Release(ref _instanceIndices);
            _instanceIndices = buffer;
            _instanceIndexCapacity = capacity;
        }
        finally
        {
            NativeMemory.Free(indices);
        }
    }

    /// <summary>
    /// The exception for a lost device that recovery could not get past: it says why the device was lost, and its
    /// <see cref="Exception.HResult"/> is the code the call returned.
    /// </summary>
    internal System.Runtime.InteropServices.COMException DeviceRemoved(int hr, string what)
    {
        int reason = Device == null ? hr : SimulatesRemoval ? D3D.DXGI_ERROR_DEVICE_REMOVED : Device->GetDeviceRemovedReason();
        return new System.Runtime.InteropServices.COMException(what + " failed because the Direct3D device was removed (HRESULT 0x" +
            ((uint)hr).ToString("X8", System.Globalization.CultureInfo.InvariantCulture) + ", reason 0x" +
            ((uint)reason).ToString("X8", System.Globalization.CultureInfo.InvariantCulture) + ").", hr);
    }

    /// <summary>
    /// Releases the pipeline objects this context created, after its device was lost; the device and its immediate
    /// context stay for the renderers that have yet to move. Releasing objects of a removed device is allowed.
    /// </summary>
    private void ReleaseObjects()
    {
        FlushReleased();

        void* p;
        p = QuadVertexShader; Com.Release(ref p); QuadVertexShader = null;
        p = QuadPixelShader; Com.Release(ref p); QuadPixelShader = null;
        p = MonoSpriteVertexShader; Com.Release(ref p); MonoSpriteVertexShader = null;
        p = MonoSpritePixelShader; Com.Release(ref p); MonoSpritePixelShader = null;
        p = ShadowVertexShader; Com.Release(ref p); ShadowVertexShader = null;
        p = ShadowPixelShader; Com.Release(ref p); ShadowPixelShader = null;
        p = UnderlineVertexShader; Com.Release(ref p); UnderlineVertexShader = null;
        p = UnderlinePixelShader; Com.Release(ref p); UnderlinePixelShader = null;
        p = PolySpriteVertexShader; Com.Release(ref p); PolySpriteVertexShader = null;
        p = PolySpritePixelShader; Com.Release(ref p); PolySpritePixelShader = null;
        p = CompositeVertexShader; Com.Release(ref p); CompositeVertexShader = null;
        p = CompositePixelShader; Com.Release(ref p); CompositePixelShader = null;
        p = FullscreenVertexShader; Com.Release(ref p); FullscreenVertexShader = null;
        p = BlurPixelShader; Com.Release(ref p); BlurPixelShader = null;
        p = DownsamplePixelShader; Com.Release(ref p); DownsamplePixelShader = null;
        p = FillPixelShader; Com.Release(ref p); FillPixelShader = null;
        p = YuvPixelShader; Com.Release(ref p); YuvPixelShader = null;
        p = FillUniformBuffer; Com.Release(ref p); FillUniformBuffer = null;
        p = PathVertexShader; Com.Release(ref p); PathVertexShader = null;
        p = PathPixelShader; Com.Release(ref p); PathPixelShader = null;
        p = PathCoverageVertexShader; Com.Release(ref p); PathCoverageVertexShader = null;
        p = PathInputLayout; Com.Release(ref p); PathInputLayout = null;
        p = PathStencilPixelShader; Com.Release(ref p); PathStencilPixelShader = null;
        p = PathCoverVertexShader; Com.Release(ref p); PathCoverVertexShader = null;
        p = PathCoverPixelShader; Com.Release(ref p); PathCoverPixelShader = null;
        p = PathBlurPixelShader; Com.Release(ref p); PathBlurPixelShader = null;
        p = PathPaintPixelShader; Com.Release(ref p); PathPaintPixelShader = null;
        p = PathUniformBuffer; Com.Release(ref p); PathUniformBuffer = null;
        p = PathPaintUniformBuffer; Com.Release(ref p); PathPaintUniformBuffer = null;
        p = PathNonZeroState; Com.Release(ref p); PathNonZeroState = null;
        p = PathEvenOddState; Com.Release(ref p); PathEvenOddState = null;
        p = PathCoverState; Com.Release(ref p); PathCoverState = null;
        p = PathPaintKeepState; Com.Release(ref p); PathPaintKeepState = null;
        p = PathShadowState; Com.Release(ref p); PathShadowState = null;
        p = PathStencilBlendState; Com.Release(ref p); PathStencilBlendState = null;
        p = PathCoverBlendState; Com.Release(ref p); PathCoverBlendState = null;
        p = PathRasterizerState; Com.Release(ref p); PathRasterizerState = null;
        p = ScissorRasterizerState; Com.Release(ref p); ScissorRasterizerState = null;
        p = LinearSampler; Com.Release(ref p); LinearSampler = null;
        p = CompositeUniformBuffer; Com.Release(ref p); CompositeUniformBuffer = null;
        p = BlurUniformBuffer; Com.Release(ref p); BlurUniformBuffer = null;
        p = EffectUniformBuffer; Com.Release(ref p); EffectUniformBuffer = null;
        _effects.Clear();
        p = InputLayout; Com.Release(ref p); InputLayout = null;
        p = BlendState; Com.Release(ref p); BlendState = null;
        p = RasterizerState; Com.Release(ref p); RasterizerState = null;
        p = UniformBuffer; Com.Release(ref p); UniformBuffer = null;
        Com.Release(ref _instanceIndices);
        _instanceIndexCapacity = 0;
        IDXGIFactory2* factory = Factory;
        Com.Release(ref factory);
        Factory = null;
    }

    /// <summary>Releases the device and its immediate context, once no renderer uses them.</summary>
    private void ReleaseDevice()
    {
        FlushReleased();
        ID3D11DeviceContext* context = Context;
        Com.Release(ref context);
        Context = null;
        ID3D11Device* device = Device;
        Com.Release(ref device);
        Device = null;
    }

    private void CreateShaders()
    {
        void* shader;
        ReadOnlySpan<byte> quadVertex = ShaderBytecode.QuadVertex;
        fixed (byte* code = quadVertex)
        fixed (byte* semantic = "INSTANCE\0"u8)
        {
            Com.Check(Device->CreateVertexShader(code, (nuint)quadVertex.Length, null, &shader), "CreateVertexShader(quad_vertex)");
            QuadVertexShader = shader;

            // Per-instance data, one 32-bit index per instance, advancing once per instance.
            D3D11_INPUT_ELEMENT_DESC element = new()
            {
                SemanticName = semantic,
                Format = D3D.DXGI_FORMAT_R32_UINT,
                InputSlotClass = D3D.D3D11_INPUT_PER_INSTANCE_DATA,
                InstanceDataStepRate = 1,
            };
            void* layout;
            Com.Check(Device->CreateInputLayout(&element, 1, code, (nuint)quadVertex.Length, &layout), "CreateInputLayout");
            InputLayout = layout;
        }

        ReadOnlySpan<byte> quadPixel = ShaderBytecode.QuadPixel;
        fixed (byte* code = quadPixel)
            Com.Check(Device->CreatePixelShader(code, (nuint)quadPixel.Length, null, &shader), "CreatePixelShader(quad_fragment)");
        QuadPixelShader = shader;

        ReadOnlySpan<byte> spriteVertex = ShaderBytecode.MonoSpriteVertex;
        fixed (byte* code = spriteVertex)
            Com.Check(Device->CreateVertexShader(code, (nuint)spriteVertex.Length, null, &shader), "CreateVertexShader(mono_sprite_vertex)");
        MonoSpriteVertexShader = shader;

        ReadOnlySpan<byte> spritePixel = ShaderBytecode.MonoSpritePixel;
        fixed (byte* code = spritePixel)
            Com.Check(Device->CreatePixelShader(code, (nuint)spritePixel.Length, null, &shader), "CreatePixelShader(mono_sprite_fragment)");
        MonoSpritePixelShader = shader;

        ShadowVertexShader = CreateVertexShader(ShaderBytecode.ShadowVertex, "CreateVertexShader(shadow_vertex)");
        ShadowPixelShader = CreatePixelShader(ShaderBytecode.ShadowPixel, "CreatePixelShader(shadow_fragment)");
        UnderlineVertexShader = CreateVertexShader(ShaderBytecode.UnderlineVertex, "CreateVertexShader(underline_vertex)");
        UnderlinePixelShader = CreatePixelShader(ShaderBytecode.UnderlinePixel, "CreatePixelShader(underline_fragment)");
        PolySpriteVertexShader = CreateVertexShader(ShaderBytecode.PolySpriteVertex, "CreateVertexShader(poly_sprite_vertex)");
        PolySpritePixelShader = CreatePixelShader(ShaderBytecode.PolySpritePixel, "CreatePixelShader(poly_sprite_fragment)");
        CompositeVertexShader = CreateVertexShader(ShaderBytecode.CompositeVertex, "CreateVertexShader(composite_vertex)");
        CompositePixelShader = CreatePixelShader(ShaderBytecode.CompositePixel, "CreatePixelShader(composite_fragment)");
        FullscreenVertexShader = CreateVertexShader(ShaderBytecode.FullscreenVertex, "CreateVertexShader(fullscreen_vertex)");
        BlurPixelShader = CreatePixelShader(ShaderBytecode.BlurPixel, "CreatePixelShader(blur_fragment)");
        DownsamplePixelShader = CreatePixelShader(ShaderBytecode.DownsamplePixel, "CreatePixelShader(downsample_fragment)");
        FillPixelShader = CreatePixelShader(ShaderBytecode.FillPixel, "CreatePixelShader(fill_fragment)");
        YuvPixelShader = CreatePixelShader(ShaderBytecode.YuvPixel, "CreatePixelShader(yuv_fragment)");
        PathVertexShader = CreateVertexShader(ShaderBytecode.PathVertex, "CreateVertexShader(path_vertex)");
        PathPixelShader = CreatePixelShader(ShaderBytecode.PathPixel, "CreatePixelShader(path_fragment)");
        PathStencilPixelShader = CreatePixelShader(ShaderBytecode.PathStencilPixel, "CreatePixelShader(path_stencil_fragment)");
        PathCoverVertexShader = CreateVertexShader(ShaderBytecode.PathCoverVertex, "CreateVertexShader(path_cover_vertex)");
        PathCoverPixelShader = CreatePixelShader(ShaderBytecode.PathCoverPixel, "CreatePixelShader(path_cover_fragment)");
        PathBlurPixelShader = CreatePixelShader(ShaderBytecode.PathBlurPixel, "CreatePixelShader(path_blur_fragment)");
        PathPaintPixelShader = CreatePixelShader(ShaderBytecode.PathPaintPixel, "CreatePixelShader(path_paint_fragment)");

        ReadOnlySpan<byte> coverageVertex = ShaderBytecode.PathCoverageVertex;
        fixed (byte* code = coverageVertex)
        fixed (byte* semantic = "POSITION\0"u8)
        {
            Com.Check(Device->CreateVertexShader(code, (nuint)coverageVertex.Length, null, &shader), "CreateVertexShader(path_coverage_vertex)");
            PathCoverageVertexShader = shader;

            // Per-vertex data: a point of a triangle, two floats in texels of the coverage target.
            D3D11_INPUT_ELEMENT_DESC element = new()
            {
                SemanticName = semantic,
                Format = D3D.DXGI_FORMAT_R32G32_FLOAT,
                InputSlotClass = D3D.D3D11_INPUT_PER_VERTEX_DATA,
            };
            void* layout;
            Com.Check(Device->CreateInputLayout(&element, 1, code, (nuint)coverageVertex.Length, &layout), "CreateInputLayout(path_coverage_vertex)");
            PathInputLayout = layout;
        }
    }

    private void* CreateVertexShader(ReadOnlySpan<byte> bytecode, string what)
    {
        void* shader;
        fixed (byte* code = bytecode)
            Com.Check(Device->CreateVertexShader(code, (nuint)bytecode.Length, null, &shader), what);
        return shader;
    }

    private void* CreatePixelShader(ReadOnlySpan<byte> bytecode, string what)
    {
        void* shader;
        fixed (byte* code = bytecode)
            Com.Check(Device->CreatePixelShader(code, (nuint)bytecode.Length, null, &shader), what);
        return shader;
    }

    private void* CreateDynamicConstantBuffer(int size, string what)
    {
        D3D11_BUFFER_DESC desc = new()
        {
            ByteWidth = (uint)size,
            Usage = D3D.D3D11_USAGE_DYNAMIC,
            BindFlags = D3D.D3D11_BIND_CONSTANT_BUFFER,
            CPUAccessFlags = D3D.D3D11_CPU_ACCESS_WRITE,
        };
        void* buffer;
        Com.Check(Device->CreateBuffer(&desc, null, &buffer), what);
        return buffer;
    }

    private void CreateStates()
    {
        D3D11_BLEND_DESC blend = default;
        blend.RenderTarget[0] = new D3D11_RENDER_TARGET_BLEND_DESC
        {
            BlendEnable = 1,
            SrcBlend = D3D.D3D11_BLEND_ONE,
            DestBlend = D3D.D3D11_BLEND_INV_SRC_ALPHA,
            BlendOp = D3D.D3D11_BLEND_OP_ADD,
            SrcBlendAlpha = D3D.D3D11_BLEND_ONE,
            DestBlendAlpha = D3D.D3D11_BLEND_INV_SRC_ALPHA,
            BlendOpAlpha = D3D.D3D11_BLEND_OP_ADD,
            RenderTargetWriteMask = D3D.D3D11_COLOR_WRITE_ENABLE_ALL,
        };
        void* state;
        Com.Check(Device->CreateBlendState(&blend, &state), "CreateBlendState");
        BlendState = state;

        // Direct3D culls back faces by default; the quads are drawn without regard to winding.
        D3D11_RASTERIZER_DESC raster = new()
        {
            FillMode = D3D.D3D11_FILL_SOLID,
            CullMode = D3D.D3D11_CULL_NONE,
        };
        Com.Check(Device->CreateRasterizerState(&raster, &state), "CreateRasterizerState");
        RasterizerState = state;
        raster.ScissorEnable = 1;
        Com.Check(Device->CreateRasterizerState(&raster, &state), "CreateRasterizerState(scissor)");
        ScissorRasterizerState = state;
        FillUniformBuffer = CreateDynamicConstantBuffer(16, "CreateBuffer(fill uniforms)");

        UniformBuffer = CreateDynamicConstantBuffer(sizeof(D3D11Renderer.Uniforms), "CreateBuffer(uniforms)");
        CompositeUniformBuffer = CreateDynamicConstantBuffer(sizeof(D3D11Renderer.CompositeUniforms), "CreateBuffer(composite uniforms)");
        BlurUniformBuffer = CreateDynamicConstantBuffer(sizeof(D3D11Renderer.BlurUniforms), "CreateBuffer(blur uniforms)");
        EffectUniformBuffer = CreateDynamicConstantBuffer(sizeof(EffectUniforms), "CreateBuffer(effect uniforms)");

        // Colour sprites, composites' backdrops, blurs and downsampling: bilinear between texels, linear
        // between mipmap levels where a texture has them, clamped to the edge.
        D3D11_SAMPLER_DESC sampler = new()
        {
            Filter = D3D.D3D11_FILTER_MIN_MAG_MIP_LINEAR,
            AddressU = D3D.D3D11_TEXTURE_ADDRESS_CLAMP,
            AddressV = D3D.D3D11_TEXTURE_ADDRESS_CLAMP,
            AddressW = D3D.D3D11_TEXTURE_ADDRESS_CLAMP,
            MaxAnisotropy = 1,
            ComparisonFunc = D3D.D3D11_COMPARISON_NEVER,
            MaxLOD = D3D.D3D11_FLOAT32_MAX,
        };
        Com.Check(Device->CreateSamplerState(&sampler, &state), "CreateSamplerState");
        LinearSampler = state;

        CreatePathStates();
    }

    /// <summary>
    /// The fixed states of the coverage, blur and colour passes of paths (see the "Paths" section of <c>Fuju.hlsl</c>).
    /// The blur pass blends with the default state (none) and the colour pass's paints with <see cref="BlendState"/>.
    /// </summary>
    private void CreatePathStates()
    {
        void* state;
        PathUniformBuffer = CreateDynamicConstantBuffer(sizeof(D3D11Renderer.PathUniforms), "CreateBuffer(path uniforms)");
        PathPaintUniformBuffer = CreateDynamicConstantBuffer(sizeof(Fuju.Graphics.PathPaintUniforms), "CreateBuffer(path paint uniforms)");

        PathNonZeroState = CreateStencilState(D3D.D3D11_COMPARISON_ALWAYS, D3D.D3D11_STENCIL_OP_INCR, D3D.D3D11_STENCIL_OP_DECR, "CreateDepthStencilState(non-zero)");
        PathEvenOddState = CreateStencilState(D3D.D3D11_COMPARISON_ALWAYS, D3D.D3D11_STENCIL_OP_INVERT, D3D.D3D11_STENCIL_OP_INVERT, "CreateDepthStencilState(even-odd)");
        PathCoverState = CreateStencilState(D3D.D3D11_COMPARISON_NOT_EQUAL, D3D.D3D11_STENCIL_OP_ZERO, D3D.D3D11_STENCIL_OP_ZERO, "CreateDepthStencilState(cover)");
        PathPaintKeepState = CreateStencilState(D3D.D3D11_COMPARISON_NOT_EQUAL, D3D.D3D11_STENCIL_OP_KEEP, D3D.D3D11_STENCIL_OP_KEEP, "CreateDepthStencilState(paint)");
        PathShadowState = CreateStencilState(D3D.D3D11_COMPARISON_ALWAYS, D3D.D3D11_STENCIL_OP_KEEP, D3D.D3D11_STENCIL_OP_KEEP, "CreateDepthStencilState(shadow)");

        // No colour written; the factors are the defaults, which Direct3D checks even with blending off.
        D3D11_BLEND_DESC blend = default;
        blend.RenderTarget[0] = new D3D11_RENDER_TARGET_BLEND_DESC
        {
            SrcBlend = D3D.D3D11_BLEND_ONE,
            DestBlend = D3D.D3D11_BLEND_ZERO,
            BlendOp = D3D.D3D11_BLEND_OP_ADD,
            SrcBlendAlpha = D3D.D3D11_BLEND_ONE,
            DestBlendAlpha = D3D.D3D11_BLEND_ZERO,
            BlendOpAlpha = D3D.D3D11_BLEND_OP_ADD,
            RenderTargetWriteMask = 0,
        };
        Com.Check(Device->CreateBlendState(&blend, &state), "CreateBlendState(path stencil)");
        PathStencilBlendState = state;

        // coverage = alpha + coverage · (1 − alpha): the piece over what the pieces before it wrote. The target has only
        // red; alpha blend factors cannot be colour factors, so alpha takes the equal (One, InvSrcAlpha).
        blend.RenderTarget[0] = new D3D11_RENDER_TARGET_BLEND_DESC
        {
            BlendEnable = 1,
            SrcBlend = D3D.D3D11_BLEND_ONE,
            DestBlend = D3D.D3D11_BLEND_INV_SRC_COLOR,
            BlendOp = D3D.D3D11_BLEND_OP_ADD,
            SrcBlendAlpha = D3D.D3D11_BLEND_ONE,
            DestBlendAlpha = D3D.D3D11_BLEND_INV_SRC_ALPHA,
            BlendOpAlpha = D3D.D3D11_BLEND_OP_ADD,
            RenderTargetWriteMask = D3D.D3D11_COLOR_WRITE_ENABLE_ALL,
        };
        Com.Check(Device->CreateBlendState(&blend, &state), "CreateBlendState(path cover)");
        PathCoverBlendState = state;

        D3D11_RASTERIZER_DESC raster = new()
        {
            FillMode = D3D.D3D11_FILL_SOLID,
            CullMode = D3D.D3D11_CULL_NONE,
            ScissorEnable = 1,
            MultisampleEnable = 1,
        };
        Com.Check(Device->CreateRasterizerState(&raster, &state), "CreateRasterizerState(paths)");
        PathRasterizerState = state;
    }

    /// <summary>A stencil-only state: no depth test, the stencil compared with <paramref name="compare"/> and updated by facing.</summary>
    private void* CreateStencilState(uint compare, uint frontPass, uint backPass, string what)
    {
        D3D11_DEPTH_STENCIL_DESC desc = new()
        {
            DepthEnable = 0,
            DepthWriteMask = D3D.D3D11_DEPTH_WRITE_MASK_ZERO,
            DepthFunc = D3D.D3D11_COMPARISON_ALWAYS,
            StencilEnable = 1,
            StencilReadMask = 0xFF,
            StencilWriteMask = 0xFF,
            FrontFace = new D3D11_DEPTH_STENCILOP_DESC
            {
                StencilFailOp = D3D.D3D11_STENCIL_OP_KEEP,
                StencilDepthFailOp = D3D.D3D11_STENCIL_OP_KEEP,
                StencilPassOp = frontPass,
                StencilFunc = compare,
            },
            BackFace = new D3D11_DEPTH_STENCILOP_DESC
            {
                StencilFailOp = D3D.D3D11_STENCIL_OP_KEEP,
                StencilDepthFailOp = D3D.D3D11_STENCIL_OP_KEEP,
                StencilPassOp = backPass,
                StencilFunc = compare,
            },
        };
        void* state;
        Com.Check(Device->CreateDepthStencilState(&desc, &state), what);
        return state;
    }
}
