using System.Numerics;
using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Direct3D;

/// <summary>
/// The Direct3D 11 implementation of <see cref="IRenderer"/>.
/// </summary>
/// <remarks>
/// <para>
/// A renderer either draws into a flip-model swap chain for a window that the platform layer gives it,
/// or, when created with <see cref="CreateOffscreen()"/>, only into offscreen targets through
/// <see cref="RenderToPixels"/>. It produces the same pixels as the Metal renderer: the shaders in
/// <c>shaders/hlsl/Fuju.hlsl</c> are a port of the Metal ones.
/// </para>
/// <para>
/// Each frame copies the scene's instance arrays (quads, monochrome and colour sprites, shadows,
/// underlines, layer composites, paths) and its clip table into structured buffers with
/// <c>UpdateSubresource</c> and issues one instanced draw per batch; of a patched frame it copies only what
/// changed since each buffer was last written (<see cref="Scene.GetChanges"/>). The immediate context copies
/// the bytes, or a texture update's pixels, when called and applies them on the GPU timeline in call order:
/// frames submitted earlier still see the old contents, every later frame sees the new ones, and no frame
/// waits for another. The buffers grow to the next power of two when a scene needs more and are reused
/// otherwise, so after warm-up a frame allocates neither managed memory nor GPU buffers.
/// </para>
/// <para>
/// <b>Layers</b> follow <c>shaders/metal/PORTING.md</c>, as the Metal renderer does: each layer is drawn into
/// a pooled BGRA8 texture (render target and shader resource, sizes rounded up to 64 pixels) covering its
/// rectangle, from the last layer to the first, and composited into its parent by its <c>Layer</c> batch. A
/// backdrop blur ends the pass, downsamples and blurs the region it reads into pooled textures, and resumes the
/// pass without clearing. <see cref="RenderToPixels"/> targets are readable, and so is the kept frame below.
/// Mipmapped textures (<see cref="CreateTexture(PixelSize, TextureFormat, bool)"/>) have their smaller levels
/// generated before the first frame that follows an update.
/// </para>
/// <para>
/// <b>Paths</b> follow <c>shaders/metal/PORTING.md</c> as well: before the frame's passes, a coverage pass per layer of
/// <see cref="PathCoverageLayout"/> fills every piece of every path into a 4x multisampled stencil and resolves it into a
/// layer of an R8 array texture; a blur pass and a colour pass per layer then paint the colour paths into a layer of an
/// RGBA8 array texture; the path batches read both in the scene's order (<c>D3D11Renderer.Paths.cs</c>).
/// </para>
/// <para>
/// <b>Drawing only what changed.</b> A window's swap chain is flip-sequential, so each of its two buffers keeps what was
/// last drawn into it, and its buffers can be read by the shaders. The renderer remembers which frame each buffer holds
/// and, for a frame that comes with its damage (<see cref="Render(Scene, Color, FrameDamage)"/>), draws into the back
/// buffer in place only what changed since then: each rectangle confined by a scissor rectangle and cleared by a fill
/// without blending, in the coordinates of a whole frame, so the pixels are exactly a whole frame's. It presents with
/// <c>Present1</c> and what changed since the frame shown as dirty rectangles, which the compositor may limit itself to.
/// A buffer whose frame is not known (after a resize, a new swap chain or a device loss) is drawn whole; an unchanged frame
/// is not drawn or presented.
/// </para>
/// <para>
/// A window renderer presents with vertical sync. Its swap chain carries a frame-latency waitable object
/// with a maximum latency of one frame; <see cref="Render(Scene, Color)"/> waits on it before drawing, which is the
/// back-pressure that keeps a renderer driven faster than the display from queueing frames.
/// </para>
/// <para>
/// <b>Device loss.</b> When a call finds the device removed or reset, the renderer moves to a new device
/// (<see cref="D3D11Context.Replace"/>) and recreates there everything it owns: the swap chain, the instance
/// buffers, the offscreen target and every texture, under the same <see cref="TextureId"/>s, sizes, formats and
/// mipmaps, but with undefined contents: it keeps no copy of them (which would double the memory images take). It then
/// calls <see cref="ContentsLost"/>, through which its window reports <see cref="Fuju.Platform.IWindowEvents.OnRendererReset"/>, and
/// the core writes again what it draws. A frame whose present failed is dropped (the reset asks for the next);
/// <see cref="RenderToPixels"/> draws once more on the new device, with whatever the textures hold by then. Only a
/// second failure in a row (no usable device at all) is thrown, as a <see cref="System.Runtime.InteropServices.COMException"/>
/// that says why the device was removed. Renderers sharing the lost device move over at their next call.
/// </para>
/// <para>
/// <b>Occlusion.</b> A present that reports <c>DXGI_STATUS_OCCLUDED</c> (nothing of the window can be seen) is
/// remembered in <see cref="PresentWasOccluded"/>; the platform then stops asking for frames and polls
/// <see cref="TestOccluded"/>, which presents nothing.
/// </para>
/// <para>All members must be called on the UI thread.</para>
/// </remarks>
public sealed unsafe partial class D3D11Renderer : IRenderer
{
    /// <summary>Strides of the instance arrays; equal to the C# struct sizes and the shader struct sizes.</summary>
    internal const int QuadStride = 96;
    internal const int MonoSpriteStride = 64;
    internal const int ClipStride = 128;
    internal const int ShadowStride = 112;
    internal const int UnderlineStride = 64;
    internal const int PolySpriteStride = 96;
    internal const int CompositeStride = 80;
    internal const int PathStride = 64;

    // Register numbers; see shaders/hlsl/Fuju.hlsl.
    internal const uint SlotQuads = 0;
    internal const uint SlotSprites = 1;
    internal const uint SlotClips = 2;
    internal const uint SlotMask = 3;
    internal const uint SlotShadows = 4;
    internal const uint SlotUnderlines = 5;
    internal const uint SlotPolySprites = 6;
    internal const uint SlotComposites = 7;
    internal const uint SlotImage = 8;
    internal const uint SlotBackdrop = 9;
    internal const uint SlotPaths = 10;
    internal const uint SlotPathCoverage = 11;
    internal const uint SlotPathColor = 12;
    internal const uint SlotPathBlur = 13;
    internal const uint RegisterUniforms = 0;
    internal const uint RegisterCompositeUniforms = 1;
    internal const uint RegisterBlurUniforms = 2;

    /// <summary>The register of <c>FillUniforms</c> in the shaders.</summary>
    internal const uint RegisterFillUniforms = 3;

    /// <summary>The register of <c>PathUniforms</c> in the shaders.</summary>
    internal const uint RegisterPathUniforms = 4;

    /// <summary>The register of <c>PathPaintUniforms</c> in the shaders.</summary>
    internal const uint RegisterPathPaintUniforms = 5;

    /// <summary>The register of <c>FujuEffectUniforms</c> in custom effect shaders.</summary>
    internal const uint RegisterEffectUniforms = 6;

    /// <summary>The most taps of one blur pass: <c>MAX_BLUR_TAPS</c> in the shaders.</summary>
    internal const int MaxBlurTaps = 32;

    /// <summary>Layer and blur targets are pooled at sizes rounded up to this many pixels.</summary>
    private const int TargetGranularity = 64;

    /// <summary>Layered frames after which a pooled target that was not used is released.</summary>
    private const uint TargetIdleFrames = 120;

    /// <summary>Smallest number of elements allocated for an instance buffer.</summary>
    private const int MinimumElements = 256;

    /// <summary>Back buffers of a window's swap chain: one on screen, one being drawn.</summary>
    private const uint SwapChainBuffers = 2;

    private const uint SwapChainFlags = D3D.DXGI_SWAP_CHAIN_FLAG_FRAME_LATENCY_WAITABLE_OBJECT;

    /// <summary>
    /// The longest <see cref="Render(Scene, Color)"/> waits for the swap chain to accept a frame. It only matters when
    /// the system stops retiring frames (a device problem); the frame is then drawn anyway.
    /// </summary>
    private const uint FrameLatencyTimeoutMilliseconds = 100; // Ours: a bound on waiting for the swap chain, not a design value.

    private D3D11Context _context;
    private readonly nint _window;
    private bool _surfaceReleased;
    private IDXGISwapChain2* _swapChain;
    private nint _frameLatencyWaitable;
    private void* _backBuffer;
    private void* _backBufferView;

    // A shader view of the back buffer, for a backdrop blur at the top level. A flip-sequential swap chain uses its buffers
    // strictly in turn, and Direct3D 11 always shows the application buffer zero (renaming the buffers itself, so that
    // GetCurrentBackBufferIndex does not say which is drawn into): the buffer drawn into at the k-th present since the
    // buffers were made is buffer k modulo their count, and _presentedFrames holds the number of the frame each holds
    // (zero: unknown). And the frame last presented, and the frame RenderKeptToPixels keeps for tests.
    private void* _backBufferShaderView;
    private readonly long[] _presentedFrames = new long[SwapChainBuffers];
    private long _presents;
    private long _lastPresented;
    private KeptFrame _keptOffscreen;

    /// <summary>A frame kept across frames: a readable target of a size, and whether it holds the last frame drawn at it.</summary>
    private struct KeptFrame
    {
        public void* Texture;
        public void* View;
        public void* ShaderView;
        public PixelSize Size;
        public bool Valid;
    }
    private PixelSize _size;

    private InstanceBuffer _quads;
    private InstanceBuffer _sprites;
    private InstanceBuffer _clips;
    private InstanceBuffer _shadows;
    private InstanceBuffer _underlines;
    private InstanceBuffer _polySprites;
    private InstanceBuffer _composites;

    private TextureEntry[] _textures = new TextureEntry[16];
    private int _textureCount = 1; // Entry zero is never used: TextureId zero is invalid.
    private int[] _freeTextureIds = new int[16];
    private int _freeTextureIdCount;

    private int[] _mipmapsToGenerate = new int[16];
    private int _mipmapsToGenerateCount;

    private void* _offscreenTarget;
    private void* _offscreenView;
    private void* _offscreenShaderView;
    private void* _readback;
    private PixelSize _offscreenSize;
    private bool _disposed;

    // Layers and backdrop blurs: pooled render targets, and per frame each layer's rectangle and target.
    private PooledTarget[] _targets = new PooledTarget[8];
    private int _targetCount;
    private uint _frameNumber;
    private PxRect[] _layerRects = new PxRect[4];
    private int[] _layerTargets = new int[4];

    private struct PooledTarget
    {
        public void* Texture;
        public void* RenderTargetView;
        public void* ShaderView;
        public int Width;
        public int Height;
        public uint LastUsed;
        public bool InUse;
    }

    /// <summary>A rectangle of whole device pixels.</summary>
    private readonly struct PxRect(int x, int y, int width, int height)
    {
        public int X { get; } = x;

        public int Y { get; } = y;

        public int Width { get; } = width;

        public int Height { get; } = height;

        public bool IsEmpty => Width <= 0 || Height <= 0;

        /// <summary>The smallest rectangle of whole pixels covering a rectangle, limited to a sane range.</summary>
        public static PxRect Cover(Rect rect)
        {
            if (rect.IsEmpty)
                return default;
            float left = MathF.Max(MathF.Floor(rect.X), -1e7f), top = MathF.Max(MathF.Floor(rect.Y), -1e7f);
            float right = MathF.Min(MathF.Ceiling(rect.Right), 1e7f), bottom = MathF.Min(MathF.Ceiling(rect.Bottom), 1e7f);
            return new PxRect((int)left, (int)top, (int)(right - left), (int)(bottom - top));
        }

        public PxRect Intersect(PxRect other)
        {
            int x0 = Math.Max(X, other.X), y0 = Math.Max(Y, other.Y);
            int x1 = Math.Min(X + Width, other.X + other.Width), y1 = Math.Min(Y + Height, other.Y + other.Height);
            return x1 <= x0 || y1 <= y0 ? default : new PxRect(x0, y0, x1 - x0, y1 - y0);
        }

        public PxRect Inflate(int amount) => new(X - amount, Y - amount, Width + 2 * amount, Height + 2 * amount);
    }

    private struct InstanceBuffer
    {
        public void* Buffer;
        public void* View;
        public int Capacity;
        public long Version; // The Scene.Version whose array it holds; zero for none.
    }

    private struct TextureEntry
    {
        public void* Texture;
        public void* View;
        public int Width;
        public int Height;
        public TextureFormat Format;
        public bool Mipmapped;

        /// <summary>Whether the smaller levels are to be generated before the next frame draws.</summary>
        public bool MipmapsStale;

        /// <summary>Whether the identifier is in use (not free).</summary>
        public bool Live;

        /// <summary>Whether the texture wraps an externally owned shared GPU resource.</summary>
        public bool IsExternal;

        // A video texture (D3D11Renderer.Video.cs): Texture is the RGB picture its planes are turned into.
        public bool IsVideo;
        public bool VideoDirty;
        public VideoPixelFormat VideoFormat;
        public void* TargetView;
        public void* Luma;
        public void* LumaView;
        public void* Chroma;
        public void* ChromaView;
        public float[]? VideoMatrix;

        // An imported NV12 or YUY2 surface, or a synchronised one (D3D11Renderer.Video.cs): Texture is the RGB picture its
        // planes are turned into, or the copy of the surface.
        public OpenedSurfaces? Surfaces;
    }

    /// <summary>Matches <c>cbuffer Uniforms</c> in the shaders.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct Uniforms
    {
        public float ViewportWidth;
        public float ViewportHeight;
        public uint ClipCount;
        public float TextContrast;
        public float OriginX;
        public float OriginY;
        public float Reserved1;
        public float Reserved2;
        public Vector4 TextGamma;
    }

    /// <summary>Matches <c>cbuffer CompositeUniforms</c> in the shaders.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CompositeUniforms
    {
        public float ContentX;
        public float ContentY;
        public float ContentWidth;
        public float ContentHeight;
        public float BackdropX;
        public float BackdropY;
        public float BackdropScale;
        public float Reserved0;
        public float BackdropWidth;
        public float BackdropHeight;
        public float MaskOffsetX;
        public float MaskOffsetY;
        public uint MaskLayer;
        public uint FlipY;
        public float Reserved1;
        public float Reserved2;
    }

    /// <summary>Matches <c>cbuffer BlurUniforms</c> in the shaders.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct BlurUniforms
    {
        public float SourceOffsetX;
        public float SourceOffsetY;
        public float SourceScaleX;
        public float SourceScaleY;
        public float InverseSourceWidth;
        public float InverseSourceHeight;
        public float DirectionX;
        public float DirectionY;
        public uint TapCount;
        public uint Reserved0;
        public uint Reserved1;
        public uint Reserved2;

        /// <summary><see cref="MaxBlurTaps"/> four-float taps: offset, weight and two unused values.</summary>
        public fixed float Taps[MaxBlurTaps * 4];
    }

    private D3D11Renderer(D3D11Context context, nint window, PixelSize size, CompositionPart? composition = null)
    {
        _context = context;
        context.Attach();
        _window = window;
        _composition = composition;
        if (window == 0)
            return;

        _size = size;
        CreateSwapChain();
    }

    /// <summary>Creates the window's swap chain at the current size, on the current device.</summary>
    private void CreateSwapChain()
    {
        D3D11Context context = _context;
        nint window = _window;
        PixelSize size = _size;
        DXGI_SWAP_CHAIN_DESC1 desc = new()
        {
            Width = (uint)Math.Max(1, size.Width),
            Height = (uint)Math.Max(1, size.Height),
            Format = D3D.DXGI_FORMAT_B8G8R8A8_UNORM,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
            // Readable by the shaders too: a backdrop blur reads the frame being drawn.
            BufferUsage = D3D.DXGI_USAGE_RENDER_TARGET_OUTPUT | D3D.DXGI_USAGE_SHADER_INPUT,
            BufferCount = SwapChainBuffers,
            // Content stays anchored at the top-left while the window is larger or smaller than the
            // buffers, as during a live resize, instead of being stretched.
            Scaling = D3D.DXGI_SCALING_NONE,
            // Sequential, not discard: each buffer keeps what was last drawn into it, so a frame is drawn only where it
            // differs from that (see "Drawing only what changed").
            SwapEffect = D3D.DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL,
            AlphaMode = D3D.DXGI_ALPHA_MODE_IGNORE,
            Flags = SwapChainFlags,
        };
        void* swapChain1 = null;
        if (_composition is { } composition)
            composition.CreateSwapChain(this, ref desc, &swapChain1);
        else
            Com.Check(context.Factory->CreateSwapChainForHwnd(context.Device, window, &desc, null, null, &swapChain1), "IDXGIFactory2::CreateSwapChainForHwnd");
        IDXGISwapChain2* swapChain = null;
        Guid iid = Iids.IDXGISwapChain2;
        int hr = Com.QueryInterface(swapChain1, &iid, (void**)&swapChain);
        Com.Release(swapChain1);
        Com.Check(hr, "QueryInterface(IDXGISwapChain2)");
        ForgetBuffers();
        _swapChain = swapChain;
        SwapChainsCreated++;

        Com.Check(swapChain->SetMaximumFrameLatency(1), "IDXGISwapChain2::SetMaximumFrameLatency");
        _frameLatencyWaitable = swapChain->GetFrameLatencyWaitableObject();
        _composition?.Attach(this, swapChain);

        // DXGI must not watch the window's messages: Alt+Enter does not switch to full screen.
        Com.Check(context.Factory->MakeWindowAssociation(window, D3D.DXGI_MWA_NO_WINDOW_CHANGES | D3D.DXGI_MWA_NO_ALT_ENTER), "IDXGIFactory::MakeWindowAssociation");
    }

    /// <summary>
    /// Creates a renderer that presents into a flip-model swap chain for <paramref name="window"/>, with
    /// buffers of <paramref name="size"/> device pixels. The platform layer resizes it with
    /// <see cref="Resize"/>.
    /// </summary>
    internal static D3D11Renderer ForWindow(nint window, PixelSize size)
    {
        if (window == 0)
            throw new ArgumentException("A window handle is required.", nameof(window));
        return new D3D11Renderer(D3D11Context.Shared, window, size);
    }

    /// <summary>
    /// Creates a renderer without a surface on the default hardware adapter. Only
    /// <see cref="RenderToPixels"/> draws anything; <see cref="Render(Scene, Color)"/> throws. Useful for tests and
    /// for rendering images.
    /// </summary>
    public static D3D11Renderer CreateOffscreen() => new(D3D11Context.Shared, 0, default);

    /// <summary>Creates an offscreen renderer on a given context, for tests (for example on WARP).</summary>
    internal static D3D11Renderer CreateOffscreen(D3D11Context context) => new(context, 0, default);

    /// <inheritdoc />
    /// <remarks>The limit of feature level 11: 16384.</remarks>
    public int MaxTextureSize => D3D.D3D11_REQ_TEXTURE2D_U_OR_V_DIMENSION;

    /// <summary>The surface size last passed to <see cref="Resize"/>, in device pixels.</summary>
    internal PixelSize Size => _size;

    /// <summary>The context this renderer draws with.</summary>
    internal D3D11Context Context => _context;

    /// <summary>Whether the last present reported that nothing of the window can be seen (<c>DXGI_STATUS_OCCLUDED</c>).</summary>
    internal bool PresentWasOccluded { get; private set; }

    /// <summary>
    /// The scene and clear colour of the last <see cref="Render(Scene, Color)"/>, for tests, which draw it again with
    /// <see cref="RenderToPixels"/> to check what the window showed. Only valid until the scene's owner changes it.
    /// </summary>
    internal Scene? LastScene { get; private set; }

    /// <inheritdoc cref="LastScene"/>
    internal Color LastClear { get; private set; }

    /// <summary>How many swap chains this renderer has created, for tests: one more after each device loss.</summary>
    internal int SwapChainsCreated { get; private set; }

    /// <summary>How many frames <see cref="Render(Scene, Color)"/> has presented, for tests that count the frames of an animation.</summary>
    internal int FramesPresented { get; private set; }

    /// <summary>How many times this renderer has moved to a new device after a device loss.</summary>
    internal int DeviceRecoveries { get; private set; }

    /// <summary>
    /// Whether the window still cannot be seen: a test present (<c>DXGI_PRESENT_TEST</c>), which shows nothing.
    /// False when there is no swap chain, or when the test fails for any other reason, so that the next frame
    /// is drawn and deals with it.
    /// </summary>
    internal bool TestOccluded()
    {
        if (_disposed || _swapChain == null || _context.IsReplaced)
            return false;
        bool occluded = _swapChain->Present(0, D3D.DXGI_PRESENT_TEST) == D3D.DXGI_STATUS_OCCLUDED;
        PresentWasOccluded = occluded;
        return occluded;
    }

    /// <summary>The swap chain, for tests and measurements; null for an offscreen renderer.</summary>
    internal IDXGISwapChain2* SwapChain => _swapChain;

    /// <summary>The capacity, in elements, of the quad buffer, for tests of growth and reuse.</summary>
    internal int QuadCapacity => _quads.Capacity;

    /// <summary>The quad buffer itself, for tests of reuse.</summary>
    internal nint QuadBuffer => (nint)_quads.Buffer;

    /// <inheritdoc />
    /// <remarks>Resizes the swap chain's buffers. A size with no area is remembered; nothing is drawn while it lasts.</remarks>
    public void Resize(PixelSize size)
    {
        ThrowIfDisposed();
        if (size.Width < 0 || size.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        if (size == _size)
            return;
        _size = size;
        EnsureCurrentDevice();
        if (_swapChain == null || size.Width == 0 || size.Height == 0)
            return;

        // Every reference to a back buffer must be gone before its swap chain can resize.
        Com.Release(ref _backBufferShaderView);
        Com.Release(ref _backBufferView);
        Com.Release(ref _backBuffer);
        ForgetBuffers();
        int hr = _swapChain->ResizeBuffers(0, (uint)size.Width, (uint)size.Height, D3D.DXGI_FORMAT_UNKNOWN, SwapChainFlags);
        try
        {
            CheckDevice(hr, "IDXGISwapChain::ResizeBuffers");
        }
        catch (DeviceLostException)
        {
            RecoverDevice(); // The new swap chain is created at the new size.
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Does nothing while the surface has no area. Waits, before drawing, until the swap chain can take
    /// another frame, and presents with vertical sync.
    /// </remarks>
    public void Render(Scene scene, Color clear) => Present(scene, clear, default);

    /// <inheritdoc />
    /// <remarks>
    /// Draws into the back buffer only where the frame differs from what that buffer holds (the swap chain keeps each
    /// buffer's contents), each rectangle confined by a scissor rectangle, in the coordinates of a whole frame, so that the
    /// pixels are exactly those of one; and presents it with what changed since the last frame presented as its dirty
    /// rectangles, which the compositor may limit itself to. A buffer whose frame is not known is drawn whole, and an
    /// unchanged frame is not drawn or presented.
    /// </remarks>
    public void Render(Scene scene, Color clear, FrameDamage damage) => Present(scene, clear, damage);

    /// <summary>The number of frames drawn only where they changed, for tests.</summary>
    internal int PartialFrames { get; private set; }

    /// <summary>
    /// For tests: after drawing into the back buffer, before presenting it, copy it out to <see cref="LastBackBufferPixels"/>
    /// (RGBA, premultiplied), which waits for the GPU.
    /// </summary>
    internal bool CapturesBackBuffers { get; set; }

    /// <summary>The pixels of the last back buffer drawn, when <see cref="CapturesBackBuffers"/> is set.</summary>
    internal byte[]? LastBackBufferPixels { get; private set; }

    private void Present(Scene scene, Color clear, FrameDamage damage)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ThrowIfDisposed();
        if (_window == 0)
            throw new InvalidOperationException("This renderer has no surface; use RenderToPixels.");
        EnsureCurrentDevice();
        if (TakeMoved())
            return; // A frame drawn from textures that came back empty: dropped.
        if (_swapChain == null || _size.Width <= 0 || _size.Height <= 0)
            return; // The window is gone, or the surface has no area.
        if (damage.Frame != 0 && damage.Frame == _lastPresented)
            return; // The window shows this frame already.

        LastScene = scene;
        LastClear = clear;
        try
        {
            RenderOnce(scene, clear, damage);
        }
        catch (DeviceLostException)
        {
            // The frame is dropped: the textures came back empty, and the reset asks the core for a frame that writes
            // them again. Nothing is drawn on the new device until then.
            RecoverDevice();
            _movedSinceFrame = false;
            return;
        }
    }

    private void RenderOnce(Scene scene, Color clear, FrameDamage damage)
    {
        if (_frameLatencyWaitable != 0)
            Kernel32.WaitForSingleObject(_frameLatencyWaitable, FrameLatencyTimeoutMilliseconds);

        if (_backBufferView == null)
        {
            void* backBuffer = null;
            Guid iid = Iids.ID3D11Texture2D;
            CheckDevice(_swapChain->GetBuffer(0, &iid, &backBuffer), "IDXGISwapChain::GetBuffer");
            void* view = null;
            int created = _context.Device->CreateRenderTargetView(backBuffer, null, &view);
            if (created < 0)
                Com.Release(backBuffer);
            CheckDevice(created, "CreateRenderTargetView(back buffer)");
            void* shaderView = null;
            created = _context.Device->CreateShaderResourceView(backBuffer, null, &shaderView);
            if (created < 0)
            {
                Com.Release(view);
                Com.Release(backBuffer);
            }

            CheckDevice(created, "CreateShaderResourceView(back buffer)");
            _backBuffer = backBuffer;
            _backBufferView = view;
            _backBufferShaderView = shaderView;
        }

        // Buffer zero is always the buffer to draw into; the presents since the buffers were made tell which it is.
        int index = (int)(_presents % SwapChainBuffers);
        long held = _presentedFrames[index];
        if (held > 0 && damage.TryGetSince(held, out ReadOnlySpan<PixelRect> rects))
        {
            if (!rects.IsEmpty)
                DrawScene(_backBuffer, _backBufferView, _backBufferShaderView, _size, scene, clear, rects);
            PartialFrames++;
        }
        else
        {
            DrawScene(_backBuffer, _backBufferView, _backBufferShaderView, _size, scene, clear);
        }

        if (CapturesBackBuffers)
        {
            byte[] pixels = LastBackBufferPixels is { } last && last.Length == _size.Width * _size.Height * 4 ? last : new byte[_size.Width * _size.Height * 4];
            EnsureOffscreenTarget(_size); // For its read-back texture.
            ReadBack(_backBuffer, _size, pixels);
            LastBackBufferPixels = pixels;
        }

        // Occlusion (DXGI_STATUS_OCCLUDED) is a success code: the frame is simply not shown. The dirty rectangles are what
        // changed since the frame the window shows, after the drawing above has used its own rectangles.
        int presented;
        if (_lastPresented > 0 && damage.TryGetSince(_lastPresented, out ReadOnlySpan<PixelRect> dirty) && !dirty.IsEmpty)
        {
            int count = Math.Min(dirty.Length, 64);
            D3D11_RECT* rectangles = stackalloc D3D11_RECT[count];
            for (int i = 0; i < count; i++)
                rectangles[i] = ToRect(dirty[i]);
            DXGI_PRESENT_PARAMETERS parameters = new() { DirtyRectsCount = (uint)count, DirtyRects = rectangles };
            presented = _swapChain->Present1(1, 0, &parameters);
        }
        else
        {
            presented = _swapChain->Present(1, 0);
        }

        FramesPresented++;
        PresentWasOccluded = presented == D3D.DXGI_STATUS_OCCLUDED;
        CheckDevice(presented, "IDXGISwapChain::Present");

        // A present that succeeded (occluded or not, the buffer is queued) moves to the next buffer.
        _presentedFrames[index] = damage.Frame;
        _presents++;
        _lastPresented = damage.Frame;
    }

    /// <summary>Forgets what every buffer holds: a new or resized swap chain's buffers hold nothing known.</summary>
    private void ForgetBuffers()
    {
        Array.Clear(_presentedFrames);
        _presents = 0;
        _lastPresented = 0;
    }

    /// <summary>
    /// Draws a frame into a kept frame: whole, or with <paramref name="damage"/> only those rectangles if it holds the
    /// last frame at this size. Creates the kept frame at the size if needed. Returns whether the frame was partial.
    /// </summary>
    private bool DrawFrame(ref KeptFrame kept, PixelSize size, Scene scene, Color clear, ReadOnlySpan<PixelRect> damage)
    {
        EnsureKept(ref kept, size);
        bool partial = kept.Valid && !damage.IsEmpty;
        kept.Valid = false; // Until the frame is drawn: a device lost on the way leaves it undefined.
        DrawScene(kept.Texture, kept.View, kept.ShaderView, size, scene, clear, partial ? damage : default);
        kept.Valid = true;
        if (partial)
            PartialFrames++;
        return partial;
    }

    private void EnsureKept(ref KeptFrame kept, PixelSize size)
    {
        if (kept.Texture != null && kept.Size == size)
            return;
        ReleaseKept(ref kept);
        D3D11_TEXTURE2D_DESC desc = new()
        {
            Width = (uint)size.Width,
            Height = (uint)size.Height,
            MipLevels = 1,
            ArraySize = 1,
            Format = D3D.DXGI_FORMAT_B8G8R8A8_UNORM,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
            Usage = D3D.D3D11_USAGE_DEFAULT,
            BindFlags = D3D.D3D11_BIND_RENDER_TARGET | D3D.D3D11_BIND_SHADER_RESOURCE,
        };
        void* texture = null;
        CheckDevice(_context.Device->CreateTexture2D(&desc, null, &texture), "CreateTexture2D(kept frame)");
        kept.Texture = texture;
        void* view = null;
        CheckDevice(_context.Device->CreateRenderTargetView(texture, null, &view), "CreateRenderTargetView(kept frame)");
        kept.View = view;
        void* shaderView = null;
        CheckDevice(_context.Device->CreateShaderResourceView(texture, null, &shaderView), "CreateShaderResourceView(kept frame)");
        kept.ShaderView = shaderView;
        kept.Size = size;
        kept.Valid = false;
    }

    private static void ReleaseKept(ref KeptFrame kept)
    {
        Com.Release(ref kept.ShaderView);
        Com.Release(ref kept.View);
        Com.Release(ref kept.Texture);
        kept = default;
    }

    private static D3D11_RECT ToRect(PixelRect rect) => new() { Left = rect.X, Top = rect.Y, Right = rect.X + rect.Width, Bottom = rect.Y + rect.Height };

    /// <summary>
    /// Draws a frame into an offscreen texture kept across calls, as a window's frames are kept: whole, or only inside
    /// <paramref name="damage"/> over the last frame drawn here at this size; then reads it back. For tests that hold a
    /// partial frame to a full one.
    /// </summary>
    internal void RenderKeptToPixels(Scene scene, PixelSize size, Color clear, ReadOnlySpan<PixelRect> damage, Span<byte> rgba)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ThrowIfDisposed();
        if (size.Width <= 0 || size.Height <= 0 || size.Width > MaxTextureSize || size.Height > MaxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(size));
        if (rgba.Length < (long)size.Width * size.Height * 4)
            throw new ArgumentException("The pixel buffer is smaller than width * height * 4 bytes.", nameof(rgba));
        EnsureCurrentDevice();
        try
        {
            RenderKeptOnce(scene, size, clear, damage, rgba);
        }
        catch (DeviceLostException)
        {
            // As RenderToPixels: drawn once more on the new device, whole (the kept frame went with the old one).
            RecoverDevice();
            try
            {
                RenderKeptOnce(scene, size, clear, default, rgba);
            }
            catch (DeviceLostException again)
            {
                throw _context.DeviceRemoved(again.HResult, again.What);
            }
        }
    }

    private void RenderKeptOnce(Scene scene, PixelSize size, Color clear, ReadOnlySpan<PixelRect> damage, Span<byte> rgba)
    {
        EnsureOffscreenTarget(size); // For its read-back texture.
        DrawFrame(ref _keptOffscreen, size, scene, clear, damage);
        ReadBack(_keptOffscreen.Texture, size, rgba);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Uses the same pipelines as <see cref="Render(Scene, Color)"/> on a B8G8R8A8 target, copies it to a staging
    /// texture and converts to RGBA. The values are the target's contents, so alpha is premultiplied.
    /// Waits for the GPU to finish.
    /// </remarks>
    public void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ThrowIfDisposed();
        if (size.Width <= 0 || size.Height <= 0 || size.Width > MaxTextureSize || size.Height > MaxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(size));
        long byteCount = (long)size.Width * size.Height * 4;
        if (rgba.Length < byteCount)
            throw new ArgumentException("The pixel buffer is smaller than width * height * 4 bytes.", nameof(rgba));

        EnsureCurrentDevice();
        try
        {
            RenderToPixelsOnce(scene, size, clear, rgba);
        }
        catch (DeviceLostException)
        {
            RecoverDevice();
            try
            {
                RenderToPixelsOnce(scene, size, clear, rgba);
            }
            catch (DeviceLostException again)
            {
                throw _context.DeviceRemoved(again.HResult, again.What);
            }
        }
    }

    private void RenderToPixelsOnce(Scene scene, PixelSize size, Color clear, Span<byte> rgba)
    {
        EnsureOffscreenTarget(size);
        DrawScene(_offscreenTarget, _offscreenView, TreatsOffscreenTargetAsUnreadable ? null : _offscreenShaderView, size, scene, clear);
        ReadBack(_offscreenTarget, size, rgba);
    }

    /// <summary>Copies a target of <paramref name="size"/> to the read-back texture, maps it and converts it to RGBA.</summary>
    private void ReadBack(void* target, PixelSize size, Span<byte> rgba)
    {
        ID3D11DeviceContext* context = _context.Context;
        context->CopyResource(_readback, target);
        D3D11_MAPPED_SUBRESOURCE mapped;
        CheckDevice(context->Map(_readback, 0, D3D.D3D11_MAP_READ, 0, &mapped), "Map(readback)");
        try
        {
            // BGRA to RGBA: swap the first and third byte of every pixel, row by row (rows are padded).
            int width = size.Width;
            for (int y = 0; y < size.Height; y++)
            {
                uint* source = (uint*)((byte*)mapped.Data + (nuint)y * mapped.RowPitch);
                Span<uint> destination = MemoryMarshal.Cast<byte, uint>(rgba.Slice(y * width * 4, width * 4));
                for (int x = 0; x < destination.Length; x++)
                {
                    uint p = source[x];
                    destination[x] = (p & 0xFF00FF00u) | ((p & 0xFFu) << 16) | ((p >> 16) & 0xFFu);
                }
            }
        }
        finally
        {
            context->Unmap(_readback, 0);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Textures live in GPU memory (<c>D3D11_USAGE_DEFAULT</c>); <see cref="TextureFormat.Alpha8"/> is
    /// <c>R8_UNORM</c>, <see cref="TextureFormat.Rgba8"/> and <see cref="TextureFormat.Rgba8Premultiplied"/>
    /// are <c>R8G8B8A8_UNORM</c>. Their contents are written only through <see cref="UpdateTexture"/>.
    /// </remarks>
    public TextureId CreateTexture(PixelSize size, TextureFormat format) => CreateTexture(size, format, mipmapped: false);

    /// <inheritdoc />
    public bool SupportsMipmaps => true;

    /// <inheritdoc />
    public bool SupportsEffect(EffectShader shader) => !_disposed && _context.TryPrepareEffect(shader);

    /// <inheritdoc />
    public NativeGraphicsDevice NativeDevice
    {
        get
        {
            if (_disposed)
                return default;
            D3D11Context current = _context.IsReplaced ? _context.Latest : _context;
            return current.IsReleased
                ? default
                : new NativeGraphicsDevice(NativeGraphicsApi.Direct3D11, (nint)current.Device, (nint)current.Context);
        }
    }

    /// <inheritdoc />
    public bool SupportsExternalTexture(ExternalTextureKind kind) =>
        kind is ExternalTextureKind.D3D11SharedHandle or ExternalTextureKind.D3D11SharedNtHandle;

    /// <inheritdoc />
    /// <remarks>
    /// A mipmapped texture has the full chain of levels and is also a render target
    /// (<c>D3D11_RESOURCE_MISC_GENERATE_MIPS</c>): the smaller levels are generated on the GPU
    /// (<c>GenerateMips</c>) before the next frame that follows an update draws, once per texture.
    /// </remarks>
    public TextureId CreateTexture(PixelSize size, TextureFormat format, bool mipmapped)
    {
        ThrowIfDisposed();
        if (size.Width <= 0 || size.Height <= 0 || size.Width > MaxTextureSize || size.Height > MaxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(size), "Texture dimensions must be between 1 and MaxTextureSize.");

        if (format is not (TextureFormat.Alpha8 or TextureFormat.Rgba8 or TextureFormat.Rgba8Premultiplied))
            throw new ArgumentOutOfRangeException(nameof(format));

        EnsureCurrentDevice();
        void* texture;
        void* view;
        try
        {
            CreateTextureObjects(size.Width, size.Height, format, mipmapped, out texture, out view);
        }
        catch (DeviceLostException)
        {
            RecoverDevice();
            try
            {
                CreateTextureObjects(size.Width, size.Height, format, mipmapped, out texture, out view);
            }
            catch (DeviceLostException again)
            {
                throw _context.DeviceRemoved(again.HResult, again.What);
            }
        }

        int id;
        if (_freeTextureIdCount > 0)
        {
            id = _freeTextureIds[--_freeTextureIdCount];
        }
        else
        {
            if (_textureCount == _textures.Length)
                Array.Resize(ref _textures, _textures.Length * 2);
            id = _textureCount++;
        }

        int bytesPerPixel = format == TextureFormat.Alpha8 ? 1 : 4;
        _textures[id] = new TextureEntry
        {
            Texture = texture,
            View = view,
            Width = size.Width,
            Height = size.Height,
            Format = format,
            Mipmapped = mipmapped,
            Live = true,
        };
        TextureBytes += (long)size.Width * size.Height * bytesPerPixel;
        return new TextureId((uint)id);
    }

    /// <inheritdoc />
    /// <remarks>
    /// A surface with a <see cref="ExternalTextureDescriptor.Sync"/> is waited for and copied (RGB) or converted (YUV) into
    /// a picture of the renderer's own, which the frames draw; the surface itself is never drawn.
    /// </remarks>
    public TextureId ImportExternalTexture(in ExternalTextureDescriptor descriptor)
    {
        ThrowIfDisposed();
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));
        if (!SupportsExternalTexture(descriptor.Kind))
            throw new NotSupportedException("Unsupported external texture kind for Direct3D 11.");

        EnsureCurrentDevice();
        OpenedSurfaces? surfaces = null;
        bool synchronised = descriptor.Sync.Kind != ExternalTextureSyncKind.None;
        void* texture, view, target = null;
        if (descriptor.IsYuv || synchronised)
            ImportSurfacesRecovering(in descriptor, out surfaces, out texture, out view, out target);
        else
            ImportExternalObjectsRecovering(in descriptor, out texture, out view);

        int id;
        if (_freeTextureIdCount > 0)
        {
            id = _freeTextureIds[--_freeTextureIdCount];
        }
        else
        {
            if (_textureCount == _textures.Length)
                Array.Resize(ref _textures, _textures.Length * 2);
            id = _textureCount++;
        }

        _textures[id] = new TextureEntry
        {
            Texture = texture,
            View = view,
            Width = descriptor.Width,
            Height = descriptor.Height,
            Format = TextureFormat.Rgba8Premultiplied, // What the alpha holds is the sprite's (PolySprite.Alpha).
            Mipmapped = false,
            Live = true,
            IsExternal = true,
            Surfaces = surfaces,
            TargetView = target,
            VideoFormat = descriptor.PixelFormat == ExternalTexturePixelFormat.Yuy2 ? VideoPixelFormat.Yuy2 : VideoPixelFormat.Nv12,
            VideoMatrix = descriptor.IsYuv ? new float[12] : null,
        };
        var textureId = new TextureId((uint)id);
        if (synchronised)
        {
            try
            {
                UpdateSynchronised(textureId, in descriptor);
            }
            catch
            {
                DestroyTexture(textureId);
                throw;
            }
        }
        else if (descriptor.IsYuv)
        {
            MarkVideoDirty(textureId, descriptor.Colorimetry);
        }

        return textureId;
    }

    /// <inheritdoc />
    public void ReplaceExternalTexture(TextureId texture, in ExternalTextureDescriptor descriptor)
    {
        ThrowIfDisposed();
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));
        if (!SupportsExternalTexture(descriptor.Kind))
            throw new NotSupportedException("Unsupported external texture kind for Direct3D 11.");

        ref TextureEntry entry = ref GetTexture(texture);
        if (!entry.IsExternal)
            throw new InvalidOperationException("Only external textures can be replaced via ReplaceExternalTexture.");

        EnsureCurrentDevice();
        if (!_textures[texture.Value].Live)
            return;

        if (descriptor.IsYuv || descriptor.Sync.Kind != ExternalTextureSyncKind.None)
        {
            ReplaceSurfaces(texture, in descriptor);
            return;
        }

        ImportExternalObjectsRecovering(in descriptor, out void* newTexture, out void* newView);

        if (!_textures[texture.Value].Live)
        {
            Com.Release(newView);
            Com.Release(newTexture);
            return;
        }

        entry = ref GetTexture(texture);
        Com.Release(entry.View);
        Com.Release(entry.Texture);
        ReleaseSurfaces(ref entry);
        Com.Release(ref entry.TargetView);
        entry.Texture = newTexture;
        entry.View = newView;
        entry.Width = descriptor.Width;
        entry.Height = descriptor.Height;
        entry.Format = TextureFormat.Rgba8Premultiplied;
        entry.Mipmapped = false;
        entry.MipmapsStale = false;
        entry.Live = true;
        entry.IsExternal = true;
    }

    private void ImportExternalObjectsRecovering(in ExternalTextureDescriptor descriptor, out void* texture, out void* view)
    {
        try
        {
            ImportExternalObjects(in descriptor, out texture, out view);
        }
        catch (DeviceLostException)
        {
            RecoverDevice();
            try
            {
                ImportExternalObjects(in descriptor, out texture, out view);
            }
            catch (DeviceLostException again)
            {
                throw _context.DeviceRemoved(again.HResult, again.What);
            }
        }
    }

    private void ImportExternalObjects(in ExternalTextureDescriptor descriptor, out void* textureObject, out void* viewObject)
    {
        void* texture = OpenSharedTexture(in descriptor);
        void* view = null;
        int hr = _context.Device->CreateShaderResourceView(texture, null, &view);
        if (hr < 0 || _context.SimulatesRemoval)
        {
            Com.Release(texture);
            CheckDevice(hr, "CreateShaderResourceView(external)");
        }

        textureObject = texture;
        viewObject = view;
    }

    /// <summary>Opens the shared texture a descriptor names on the current device.</summary>
    private void* OpenSharedTexture(in ExternalTextureDescriptor descriptor)
    {
        Guid textureIid = Iids.ID3D11Texture2D;
        void* texture = null;
        if (descriptor.Kind == ExternalTextureKind.D3D11SharedHandle)
        {
            CheckDevice(_context.Device->OpenSharedResource(descriptor.Handle, &textureIid, &texture), "OpenSharedResource");
        }
        else
        {
            Guid device1Iid = Iids.ID3D11Device1;
            ID3D11Device1* device1 = null;
            CheckDevice(Com.QueryInterface(_context.Device, &device1Iid, (void**)&device1), "QueryInterface(ID3D11Device1)");
            try
            {
                CheckDevice(device1->OpenSharedResource1(descriptor.Handle, &textureIid, &texture), "OpenSharedResource1");
            }
            finally
            {
                Com.Release(device1);
            }
        }

        return texture;
    }

    /// <summary>Creates a texture and its shader view on the current device.</summary>
    private void CreateTextureObjects(int width, int height, TextureFormat format, bool mipmapped, out void* textureObject, out void* viewObject)
    {
        uint dxgiFormat = format == TextureFormat.Alpha8 ? D3D.DXGI_FORMAT_R8_UNORM : D3D.DXGI_FORMAT_R8G8B8A8_UNORM;
        PixelSize size = new(width, height);
        D3D11_TEXTURE2D_DESC desc = new()
        {
            Width = (uint)size.Width,
            Height = (uint)size.Height,
            MipLevels = mipmapped ? 0u : 1u, // Zero: the full chain.
            ArraySize = 1,
            Format = dxgiFormat,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
            Usage = D3D.D3D11_USAGE_DEFAULT,
            BindFlags = mipmapped ? D3D.D3D11_BIND_SHADER_RESOURCE | D3D.D3D11_BIND_RENDER_TARGET : D3D.D3D11_BIND_SHADER_RESOURCE,
            MiscFlags = mipmapped ? D3D.D3D11_RESOURCE_MISC_GENERATE_MIPS : 0,
        };
        void* texture = null;
        CheckDevice(_context.Device->CreateTexture2D(&desc, null, &texture), "CreateTexture2D");
        void* view = null;
        int hr = _context.Device->CreateShaderResourceView(texture, null, &view);
        if (hr < 0 || _context.SimulatesRemoval)
        {
            Com.Release(texture);
            CheckDevice(hr, "CreateShaderResourceView(texture)");
        }

        textureObject = texture;
        viewObject = view;
    }

    /// <inheritdoc />
    /// <remarks>
    /// The pixels are copied before this method returns. The GPU applies the update after every frame
    /// already submitted by any renderer and before every frame submitted later, in the order updates
    /// were made, so an update can never race with a frame in flight.
    /// </remarks>
    public void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels)
    {
        ThrowIfDisposed();
        ref TextureEntry entry = ref GetTexture(texture);
        if (entry.IsExternal || entry.IsVideo)
            throw new InvalidOperationException("External and video textures cannot be updated via UpdateTexture.");
        if (x < 0 || y < 0 || width < 0 || height < 0 || x + width > entry.Width || y + height > entry.Height)
            throw new ArgumentOutOfRangeException(nameof(width), "The rectangle does not lie inside the texture.");
        if (width == 0 || height == 0)
            return;

        int bytesPerPixel = entry.Format == TextureFormat.Alpha8 ? 1 : 4;
        int rowBytes = width * bytesPerPixel;
        if (pixels.Length < (long)rowBytes * height)
            throw new ArgumentException("The pixel data is smaller than width * height texels.", nameof(pixels));

        if (_context.IsReplaced)
            Move(_context.Latest); // Recreates the texture, empty; this update is its first.
        entry = ref GetTexture(texture);

        D3D11_BOX box = new()
        {
            Left = (uint)x,
            Top = (uint)y,
            Front = 0,
            Right = (uint)(x + width),
            Bottom = (uint)(y + height),
            Back = 1,
        };
        fixed (byte* data = pixels)
            _context.Context->UpdateSubresource(entry.Texture, 0, &box, data, (uint)rowBytes, 0);
        if (entry.Mipmapped)
            MarkMipmapsStale(ref entry, (int)texture.Value);
    }

    /// <summary>Remembers that a mipmapped texture's smaller levels must be generated before the next frame.</summary>
    private void MarkMipmapsStale(ref TextureEntry entry, int id)
    {
        if (entry.MipmapsStale)
            return;
        entry.MipmapsStale = true;
        if (_mipmapsToGenerateCount == _mipmapsToGenerate.Length)
            Array.Resize(ref _mipmapsToGenerate, _mipmapsToGenerate.Length * 2);
        _mipmapsToGenerate[_mipmapsToGenerateCount++] = id;
    }

    /// <summary>Generates the smaller levels of every mipmapped texture updated since the last frame.</summary>
    private void GenerateStaleMipmaps()
    {
        for (int i = 0; i < _mipmapsToGenerateCount; i++)
        {
            int id = _mipmapsToGenerate[i];
            ref TextureEntry entry = ref _textures[id];
            if (!entry.MipmapsStale)
                continue; // Destroyed, or its identifier reused since.
            entry.MipmapsStale = false;
            if (entry.View != null)
                _context.Context->GenerateMips(entry.View);
        }
        _mipmapsToGenerateCount = 0;
    }

    /// <inheritdoc />
    /// <remarks>Direct3D keeps the texture alive until the GPU no longer needs it.</remarks>
    public void DestroyTexture(TextureId texture)
    {
        ThrowIfDisposed();
        ref TextureEntry entry = ref GetTexture(texture);
        Com.Release(entry.View);
        Com.Release(entry.Texture);
        ReleaseVideoObjects(ref entry);
        ReleaseSurfaces(ref entry);
        if (!entry.IsExternal)
            TextureBytes -= (long)entry.Width * entry.Height * (entry.Format == TextureFormat.Alpha8 ? 1 : 4);
        entry = default;

        if (_freeTextureIdCount == _freeTextureIds.Length)
            Array.Resize(ref _freeTextureIds, _freeTextureIds.Length * 2);
        _freeTextureIds[_freeTextureIdCount++] = (int)texture.Value;
    }

    /// <summary>
    /// Releases the swap chain ahead of its window. Called by the platform layer before it destroys the
    /// window; afterwards <see cref="Render(Scene, Color)"/> does nothing, and textures stay usable.
    /// </summary>
    internal void ReleaseSurface()
    {
        _surfaceReleased = true;
        if (_swapChain == null)
            return;
        if (_context.Context != null)
            _context.Context->OMSetRenderTargets(0, null, null);
        Com.Release(ref _backBufferShaderView);
        Com.Release(ref _backBufferView);
        Com.Release(ref _backBuffer);
        if (_frameLatencyWaitable != 0)
        {
            Kernel32.CloseHandle(_frameLatencyWaitable);
            _frameLatencyWaitable = 0;
        }
        Com.Release(ref _swapChain);
        _composition?.Release(this);
        if (_context.Context != null)
            _context.Context->Flush();
    }

    /// <summary>Releases every Direct3D object this renderer owns, including its swap chain.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        // Nothing of this renderer may stay bound to the shared context.
        if (_context.Context != null)
            _context.Context->ClearState();

        ReleaseBuffer(ref _quads);
        ReleaseBuffer(ref _sprites);
        ReleaseBuffer(ref _clips);
        for (int i = 1; i < _textureCount; i++)
        {
            Com.Release(ref _textures[i].View);
            Com.Release(ref _textures[i].Texture);
            ReleaseVideoObjects(ref _textures[i]);
            ReleaseSurfaces(ref _textures[i]);
        }
        _textures = [];

        ReleaseBuffer(ref _shadows);
        ReleaseBuffer(ref _underlines);
        ReleaseBuffer(ref _polySprites);
        ReleaseBuffer(ref _composites);
        ReleasePaths();
        ReleaseTargetPool();
        Com.Release(ref _offscreenShaderView);
        Com.Release(ref _offscreenView);
        Com.Release(ref _offscreenTarget);
        Com.Release(ref _readback);
        ReleaseKept(ref _keptOffscreen);
        ReleaseSurface();
        _context.Detach();
    }

    /// <summary>
    /// Uploads the scene and draws it into <paramref name="target"/>: the passes of its paths first, then one pass without
    /// layers; otherwise every layer into a pooled texture of its own first, from the last to the first, then layer zero
    /// into the target.
    /// A backdrop blur of layer zero samples the target through <paramref name="targetShaderView"/>; when that is
    /// null (a swap chain's back buffer), layer zero is drawn into a pooled texture and copied over.
    /// </summary>
    private void DrawScene(void* target, void* targetView, void* targetShaderView, PixelSize size, Scene scene, Color clear,
        ReadOnlySpan<PixelRect> damage = default)
    {
        ID3D11DeviceContext* context = _context.Context;
        GenerateStaleMipmaps();
        if (_dirtyVideoCount != 0)
            ConvertVideos();
        UploadScene(scene);
        if (!scene.PathFills.IsEmpty || !scene.LayerMasks.IsEmpty)
            DrawPathPasses(scene, size, damage);

        ReadOnlySpan<LayerInfo> layers = scene.Layers;
        var surface = new PxRect(0, 0, size.Width, size.Height);
        float* clearColor = stackalloc float[4] { clear.R * clear.A, clear.G * clear.A, clear.B * clear.A, clear.A };
        if (layers.Length <= 1 && damage.IsEmpty)
        {
            DrawPass(targetView, targetShaderView, surface, size.Width, size.Height, 0, scene.Batches.Length, clearColor, scene);
            context->OMSetRenderTargets(0, null, null); // Unbound so that the target can be copied or its swap chain resized.
            return;
        }

        _frameNumber++;
        if (layers.Length > 1)
            DrawLayers(surface, scene);
        int batchStart = layers.Length > 1 ? layers[0].BatchStart : 0;
        int batchCount = layers.Length > 1 ? layers[0].BatchCount : scene.Batches.Length;

        if (!damage.IsEmpty)
        {
            DrawDamage(targetView, targetShaderView, surface, batchStart, batchCount, clearColor, damage, scene);
        }
        else if (layers[0].HasBackdrop && targetShaderView == null)
        {
            int index = AcquireTarget(size.Width, size.Height);
            PooledTarget root = _targets[index];
            DrawPass(root.RenderTargetView, root.ShaderView, surface, root.Width, root.Height, batchStart, batchCount, clearColor, scene);
            context->OMSetRenderTargets(0, null, null);
            D3D11_BOX box = new() { Right = (uint)size.Width, Bottom = (uint)size.Height, Back = 1 };
            context->CopySubresourceRegion(target, 0, 0, 0, 0, root.Texture, 0, &box);
        }
        else
        {
            DrawPass(targetView, targetShaderView, surface, size.Width, size.Height, batchStart, batchCount, clearColor, scene);
        }

        context->OMSetRenderTargets(0, null, null);
        ReleaseTargets();
    }

    /// <summary>
    /// Draws every layer but layer zero into a pooled texture of its own: each covers its content, within what its
    /// composite can show of it and within the texture of the layer it is composited into; from the last to the first.
    /// </summary>
    private void DrawLayers(PxRect surface, Scene scene)
    {
        ReadOnlySpan<LayerInfo> layers = scene.Layers;
        int count = layers.Length;
        if (_layerRects.Length < count)
        {
            _layerRects = new PxRect[Math.Max(count, _layerRects.Length * 2)];
            _layerTargets = new int[_layerRects.Length];
        }

        ReadOnlySpan<LayerComposite> composites = scene.LayerComposites;
        ReadOnlySpan<ClipRect> clips = scene.Clips;
        _layerRects[0] = surface;
        _layerTargets[0] = -1;
        for (int l = 1; l < count; l++)
        {
            LayerInfo info = layers[l];
            PxRect rect = default;
            if (info.Composite >= 0 && !_layerRects[info.Parent].IsEmpty)
            {
                ref readonly LayerComposite composite = ref composites[info.Composite];
                Rect clipBounds = composite.Clip < (uint)clips.Length ? clips[(int)composite.Clip].Bounds : clips[0].Bounds;
                rect = PxRect.Cover(composite.ContentBounds)
                    .Intersect(PxRect.Cover(composite.Bounds))
                    .Intersect(PxRect.Cover(clipBounds))
                    .Intersect(_layerRects[info.Parent]);
            }

            _layerRects[l] = rect;
            _layerTargets[l] = -1;
        }

        float* transparent = stackalloc float[4] { 0, 0, 0, 0 };
        for (int l = count - 1; l >= 1; l--)
        {
            PxRect rect = _layerRects[l];
            if (rect.IsEmpty)
                continue;
            int index = AcquireTarget(rect.Width, rect.Height);
            _layerTargets[l] = index;
            PooledTarget texture = _targets[index];
            DrawPass(texture.RenderTargetView, texture.ShaderView, rect, texture.Width, texture.Height, layers[l].BatchStart, layers[l].BatchCount, transparent, scene);
        }
    }

    /// <summary>
    /// Draws layer zero only inside the damage, in place, keeping the rest of the target: for each rectangle, the clear
    /// colour filled without blending and every batch, confined by a scissor rectangle. A backdrop blur drawn in a
    /// rectangle reads only inside it (the core puts all a blur reads in the rectangle that draws it).
    /// </summary>
    private void DrawDamage(void* view, void* shaderView, PxRect surface, int batchStart, int batchCount, float* clear,
        ReadOnlySpan<PixelRect> damage, Scene scene)
    {
        for (int i = 0; i < damage.Length; i++)
        {
            PxRect rect = new PxRect(damage[i].X, damage[i].Y, damage[i].Width, damage[i].Height).Intersect(surface);
            if (rect.IsEmpty)
                continue;
            Fill(view, surface, rect, clear);
            if (batchCount > 0)
                DrawPass(view, shaderView, surface, surface.Width, surface.Height, batchStart, batchCount, null, scene, rect);
        }
    }

    /// <summary>Fills a rectangle of a target with a premultiplied colour, without blending.</summary>
    private void Fill(void* view, PxRect surface, PxRect rect, float* color)
    {
        ID3D11DeviceContext* context = _context.Context;
        void** none = stackalloc void*[2] { null, null };
        context->PSSetShaderResources(SlotImage, 2, none);
        context->OMSetRenderTargets(1, &view, null);
        D3D11_VIEWPORT viewport = new() { Width = surface.Width, Height = surface.Height, MaxDepth = 1 };
        context->RSSetViewports(1, &viewport);
        SetScissor(context, rect);

        D3D11_MAPPED_SUBRESOURCE mapped;
        CheckDevice(context->Map(_context.FillUniformBuffer, 0, D3D.D3D11_MAP_WRITE_DISCARD, 0, &mapped), "Map(fill uniforms)");
        Buffer.MemoryCopy(color, mapped.Data, 16, 16);
        context->Unmap(_context.FillUniformBuffer, 0);
        void* buffer = _context.FillUniformBuffer;
        context->PSSetConstantBuffers(RegisterFillUniforms, 1, &buffer);
        context->IASetInputLayout(null);
        context->IASetPrimitiveTopology(D3D.D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP);
        context->VSSetShader(_context.FullscreenVertexShader, null, 0);
        context->PSSetShader(_context.FillPixelShader, null, 0);
        context->OMSetBlendState(null, null, 0xFFFFFFFF);
        context->Draw(4, 0);
    }

    /// <summary>Confines the next draws to a rectangle of the target.</summary>
    private void SetScissor(ID3D11DeviceContext* context, PxRect rect)
    {
        context->RSSetState(_context.ScissorRasterizerState);
        D3D11_RECT scissor = new() { Left = rect.X, Top = rect.Y, Right = rect.X + rect.Width, Bottom = rect.Y + rect.Height };
        context->RSSetScissorRects(1, &scissor);
    }

    /// <summary>
    /// Copies every instance array of the scene into its buffer (of a patched frame, only what changed since the buffer was
    /// last written) and makes enough instance indices.
    /// </summary>
    private void UploadScene(Scene scene)
    {
        if (scene.Batches.Length == 0)
            return;
        Upload(ref _quads, MemoryMarshal.AsBytes(scene.Quads), scene.Quads.Length, QuadStride, scene.GetChanges(_quads.Version, PrimitiveKind.Quad), scene.Version);
        Upload(ref _sprites, MemoryMarshal.AsBytes(scene.MonoSprites), scene.MonoSprites.Length, MonoSpriteStride, scene.GetChanges(_sprites.Version, PrimitiveKind.MonoSprite), scene.Version);
        Upload(ref _shadows, MemoryMarshal.AsBytes(scene.Shadows), scene.Shadows.Length, ShadowStride, scene.GetChanges(_shadows.Version, PrimitiveKind.Shadow), scene.Version);
        Upload(ref _underlines, MemoryMarshal.AsBytes(scene.Underlines), scene.Underlines.Length, UnderlineStride, scene.GetChanges(_underlines.Version, PrimitiveKind.Underline), scene.Version);
        Upload(ref _polySprites, MemoryMarshal.AsBytes(scene.PolySprites), scene.PolySprites.Length, PolySpriteStride, scene.GetChanges(_polySprites.Version, PrimitiveKind.PolySprite), scene.Version);
        Upload(ref _composites, MemoryMarshal.AsBytes(scene.LayerComposites), scene.LayerComposites.Length, CompositeStride, scene.GetChanges(_composites.Version, PrimitiveKind.Layer), scene.Version);
        Upload(ref _clips, MemoryMarshal.AsBytes(scene.Clips), scene.Clips.Length, ClipStride, scene.GetClipChanges(_clips.Version), scene.Version);
        int most = Math.Max(Math.Max(scene.Quads.Length, scene.MonoSprites.Length), Math.Max(scene.Shadows.Length, scene.Underlines.Length));
        most = Math.Max(most, Math.Max(scene.PolySprites.Length, Math.Max(scene.LayerComposites.Length, scene.PathFills.Length)));
        _context.EnsureInstanceIndices(most);
    }

    /// <summary>
    /// Starts drawing into a target that covers <paramref name="rect"/> of the window and is
    /// <paramref name="width"/> by <paramref name="height"/> texels: binds it, clears it when
    /// <paramref name="clear"/> is given, and sets the state every instanced draw shares.
    /// </summary>
    private void BeginPass(void* view, PxRect rect, int width, int height, float* clear, Scene scene, PxRect scissor = default)
    {
        ID3D11DeviceContext* context = _context.Context;

        // Nothing the pass draws into may stay bound as a texture: Direct3D would silently unbind the target.
        void** none = stackalloc void*[2] { null, null };
        context->PSSetShaderResources(SlotImage, 2, none);

        context->OMSetRenderTargets(1, &view, null);
        D3D11_VIEWPORT viewport = new() { Width = width, Height = height, MaxDepth = 1 };
        context->RSSetViewports(1, &viewport);
        if (clear != null)
            context->ClearRenderTargetView(view, clear);

        D3D11_MAPPED_SUBRESOURCE mapped;
        CheckDevice(context->Map(_context.UniformBuffer, 0, D3D.D3D11_MAP_WRITE_DISCARD, 0, &mapped), "Map(uniforms)");
        *(Uniforms*)mapped.Data = new Uniforms
        {
            ViewportWidth = width,
            ViewportHeight = height,
            ClipCount = (uint)scene.Clips.Length,
            TextContrast = scene.GlyphCorrection.Contrast,
            TextGamma = scene.GlyphCorrection.GammaRatios,
            OriginX = rect.X,
            OriginY = rect.Y,
        };
        context->Unmap(_context.UniformBuffer, 0);

        void* instanceIndices = _context.InstanceIndices;
        uint stride = sizeof(uint);
        uint offset = 0;
        context->IASetInputLayout(_context.InputLayout);
        context->IASetVertexBuffers(0, 1, &instanceIndices, &stride, &offset);
        context->IASetPrimitiveTopology(D3D.D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP);
        void** buffers = stackalloc void*[2] { _context.UniformBuffer, _context.CompositeUniformBuffer };
        context->VSSetConstantBuffers(RegisterUniforms, 1, buffers);
        context->PSSetConstantBuffers(RegisterUniforms, 2, buffers);
        void** views = stackalloc void*[8] { _quads.View, _sprites.View, _clips.View, null, _shadows.View, _underlines.View, _polySprites.View, _composites.View };
        context->VSSetShaderResources(SlotQuads, 8, views);
        views[SlotMask] = null;
        context->PSSetShaderResources(SlotQuads, 3, views);
        context->PSSetShaderResources(SlotShadows, 4, views + SlotShadows);
        void* paths = _paths.View;
        context->VSSetShaderResources(SlotPaths, 1, &paths);
        context->PSSetShaderResources(SlotPaths, 1, &paths);
        void* sampler = _context.LinearSampler;
        context->PSSetSamplers(0, 1, &sampler);
        context->OMSetBlendState(_context.BlendState, null, 0xFFFFFFFF);
        if (scissor.IsEmpty)
            context->RSSetState(_context.RasterizerState);
        else
            SetScissor(context, scissor);
    }

    /// <summary>Draws the batches of one layer into a target; see <see cref="BeginPass"/>.</summary>
    private void DrawPass(void* view, void* shaderView, PxRect rect, int width, int height, int batchStart, int batchCount,
        float* clear, Scene scene, PxRect scissor = default)
    {
        ID3D11DeviceContext* context = _context.Context;
        BeginPass(view, rect, width, height, clear, scene, scissor);

        ReadOnlySpan<Batch> batches = scene.Batches;
        PrimitiveKind? kind = null;
        void* boundMask = null;
        void* boundImage = null;
        void* boundCoverage = null;
        void** pathViews = stackalloc void*[2];
        for (int i = batchStart; i < batchStart + batchCount; i++)
        {
            Batch batch = batches[i];
            if (batch.Count <= 0)
                continue;

            void* vertexShader;
            void* pixelShader;
            switch (batch.Kind)
            {
                case PrimitiveKind.Quad:
                    CheckRange(batch, scene.Quads.Length);
                    vertexShader = _context.QuadVertexShader;
                    pixelShader = _context.QuadPixelShader;
                    break;

                case PrimitiveKind.MonoSprite:
                {
                    CheckRange(batch, scene.MonoSprites.Length);
                    void* mask = LookUpTextureView(batch.Texture);
                    if (mask == null)
                        continue; // The texture was destroyed; nothing sensible can be drawn.
                    if (mask != boundMask)
                    {
                        context->PSSetShaderResources(SlotMask, 1, &mask);
                        boundMask = mask;
                    }
                    vertexShader = _context.MonoSpriteVertexShader;
                    pixelShader = _context.MonoSpritePixelShader;
                    break;
                }

                case PrimitiveKind.Shadow:
                    CheckRange(batch, scene.Shadows.Length);
                    vertexShader = _context.ShadowVertexShader;
                    pixelShader = _context.ShadowPixelShader;
                    break;

                case PrimitiveKind.Underline:
                    CheckRange(batch, scene.Underlines.Length);
                    vertexShader = _context.UnderlineVertexShader;
                    pixelShader = _context.UnderlinePixelShader;
                    break;

                case PrimitiveKind.PolySprite:
                {
                    CheckRange(batch, scene.PolySprites.Length);
                    void* image = LookUpTextureView(batch.Texture);
                    if (image == null)
                        continue;
                    if (image != boundImage)
                    {
                        context->PSSetShaderResources(SlotImage, 1, &image);
                        boundImage = image;
                    }
                    vertexShader = _context.PolySpriteVertexShader;
                    pixelShader = _context.PolySpritePixelShader;
                    break;
                }

                case PrimitiveKind.Path:
                {
                    CheckRange(batch, scene.PathFills.Length);
                    void* coverage = _pathCoverageView;
                    if (coverage != boundCoverage)
                    {
                        // The colour texture is bound with it: only path batches read it.
                        pathViews[0] = coverage;
                        pathViews[1] = _pathColorView;
                        context->PSSetShaderResources(SlotPathCoverage, 2, pathViews);
                        boundCoverage = coverage;
                    }
                    vertexShader = _context.PathVertexShader;
                    pixelShader = _context.PathPixelShader;
                    break;
                }

                case PrimitiveKind.Layer:
                    CheckRange(batch, scene.LayerComposites.Length);
                    for (int c = 0; c < batch.Count; c++)
                        DrawComposite(view, shaderView, rect, width, height, batch.Start + c, scene, scissor);
                    kind = null; // The composite rebinds shaders and textures, and may have restarted the pass.
                    boundMask = boundImage = boundCoverage = null;
                    continue;

                default:
                    continue;
            }

            if (kind != batch.Kind)
            {
                context->VSSetShader(vertexShader, null, 0);
                context->PSSetShader(pixelShader, null, 0);
                kind = batch.Kind;
            }
            context->DrawInstanced(4, (uint)batch.Count, 0, (uint)batch.Start);
        }

        void** none = stackalloc void*[2] { null, null };
        context->PSSetShaderResources(SlotMask, 1, none);
        context->PSSetShaderResources(SlotPathCoverage, 2, none);
    }

    /// <summary>
    /// Draws one layer composite into the pass's target. A backdrop blur ends the pass, blurs the region of
    /// the target it reads into a pooled texture, and starts the pass again over what was drawn.
    /// </summary>
    private void DrawComposite(void* view, void* shaderView, PxRect rect, int width, int height, int index, Scene scene,
        PxRect scissor)
    {
        ID3D11DeviceContext* context = _context.Context;
        ref readonly LayerComposite composite = ref scene.LayerComposites[index];
        int source = (int)composite.Source;
        int layerTarget = source > 0 && source < _layerTargets.Length && source < scene.Layers.Length ? _layerTargets[source] : -1;
        PxRect content = layerTarget >= 0 ? _layerRects[source] : default;
        bool hasEffect = composite.Effect != 0 && composite.Effect <= (uint)scene.LayerEffects.Length;
        if (!hasEffect)
        {
            if (content.IsEmpty)
                return;
            CompositeUniforms simple = new()
            {
                ContentX = content.X,
                ContentY = content.Y,
                ContentWidth = content.Width,
                ContentHeight = content.Height,
                BackdropScale = 1,
                BackdropWidth = 1,
                BackdropHeight = 1,
            };
            EmitComposite(index, layerTarget >= 0 ? _targets[layerTarget].ShaderView : null, null, ref simple, scene);
            return;
        }

        ref readonly LayerEffectData effect = ref scene.LayerEffects[(int)composite.Effect - 1];
        ReadOnlySpan<SceneEffectPass> passes = scene.EffectPasses.Slice(effect.PassStart, effect.PassCount);
        ReadOnlySpan<ClipRect> clips = scene.Clips;
        uint clipIndex = composite.Clip < (uint)clips.Length ? composite.Clip : 0;
        ref readonly ClipRect clip = ref clips[(int)clipIndex];

        for (int i = 0; i < passes.Length; i++)
        {
            if (passes[i].Kind == SceneEffectPass.ShaderKind &&
                (passes[i].Shader is not { } shader || !_context.TryPrepareEffect(shader)))
            {
                DrawCompositeFallback(view, shaderView, rect, width, height, index, composite, clip.Bounds, layerTarget, content, scene, scissor);
                return;
            }
        }

        PxRect region = PxRect.Cover(composite.Bounds).Inflate(1)
            .Intersect(rect)
            .Intersect(PxRect.Cover(clip.Bounds));
        if (region.IsEmpty)
            return;

        int lastIdx = passes.Length - 1;
        bool hasDirectBackdropRead = false;
        for (int i = 0; i < passes.Length; i++)
        {
            ref readonly SceneEffectPass ep = ref passes[i];
            if (ep.Kind != SceneEffectPass.BlurKind && (ep.Input0.IsBackdrop || ep.Input1.IsBackdrop))
            {
                hasDirectBackdropRead = true;
                break;
            }
        }

        bool needsOffscreen = passes.Length > 1 ||
            passes[0].Kind == SceneEffectPass.BlurKind ||
            hasDirectBackdropRead;

        int backdropCopy = -1;
        PxRect backdropCopyRect = default;
        if (needsOffscreen)
        {
            context->OMSetRenderTargets(0, null, null);
            if (hasDirectBackdropRead && shaderView != null)
            {
                int copyMargin = (int)MathF.Ceiling(effect.BackdropReach) + 2;
                backdropCopyRect = region.Inflate(copyMargin).Intersect(rect);
                if (!backdropCopyRect.IsEmpty)
                {
                    backdropCopy = AcquireTarget(backdropCopyRect.Width, backdropCopyRect.Height);
                    BlurUniforms copy = new()
                    {
                        SourceOffsetX = backdropCopyRect.X - rect.X,
                        SourceOffsetY = backdropCopyRect.Y - rect.Y,
                        SourceScaleX = 1,
                        SourceScaleY = 1,
                        InverseSourceWidth = 1f / width,
                        InverseSourceHeight = 1f / height,
                        TapCount = 1,
                    };
                    DrawFullscreen(backdropCopy, _context.DownsamplePixelShader, ref copy, shaderView);
                }
            }
        }

        Span<int> passTargets = stackalloc int[EffectPass.MaxPasses + 1];
        Span<int> passOriginX = stackalloc int[EffectPass.MaxPasses + 1];
        Span<int> passOriginY = stackalloc int[EffectPass.MaxPasses + 1];
        Span<int> passScales = stackalloc int[EffectPass.MaxPasses + 1];
        Span<int> passValidW = stackalloc int[EffectPass.MaxPasses + 1];
        Span<int> passValidH = stackalloc int[EffectPass.MaxPasses + 1];
        Span<float> passMode = stackalloc float[EffectPass.MaxPasses + 1];
        passTargets.Fill(-1);

        int intermediateEnd = passes[lastIdx].Kind is SceneEffectPass.CompositeKind or SceneEffectPass.ShaderKind
            ? lastIdx
            : passes.Length;

        for (int pi = 0; pi < intermediateEnd; pi++)
        {
            ref readonly SceneEffectPass p = ref passes[pi];
            if (p.Kind == SceneEffectPass.BlurKind)
            {
                DrawEffectBlurPass(shaderView, rect, width, height, region, composite.Bounds,
                    layerTarget, content, in p, pi, passTargets, passOriginX, passOriginY, passScales,
                    passValidW, passValidH, passMode);
            }
            else if (p.Kind == SceneEffectPass.ShaderKind)
            {
                int divisor = Math.Max((int)p.ScaleDivisor, 1);
                PxRect extent = region.Inflate((int)MathF.Ceiling(p.OutputMargin) + 1);
                int vw = Math.Max(1, (extent.Width + divisor - 1) / divisor);
                int vh = Math.Max(1, (extent.Height + divisor - 1) / divisor);
                int outTarget = AcquireTarget(vw, vh);
                if (!_context.TryGetEffectShaders(p.Shader!, out void* vs, out void* ps))
                    continue;

                var quadRect = new Rect(extent.X, extent.Y, vw * divisor, vh * divisor);
                PooledTarget dst = _targets[outTarget];
                EffectUniforms uniforms = BuildEffectUniforms(
                    in p, in effect, in composite, 0, clips.Length,
                    extent.X, extent.Y, dst.Width, dst.Height, divisor, isFinal: false,
                    quadRect, layerTarget, content, backdropCopy, backdropCopyRect,
                    passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH, passMode, scene,
                    out void* tex0, out void* tex1);

                DrawShaderIntermediate(outTarget, vs, ps, ref uniforms, tex0, tex1);

                passTargets[pi] = outTarget;
                passOriginX[pi] = extent.X;
                passOriginY[pi] = extent.Y;
                passScales[pi] = divisor;
                passValidW[pi] = vw;
                passValidH[pi] = vh;
                passMode[pi] = (!p.Input0.IsBackdrop && !p.Input1.IsBackdrop &&
                                 ((p.Input0.IsContent && !p.Input1.IsBackdrop) ||
                                  (p.Input0.TryGetPass(out int pk) && passMode[pk] > 1.5f && p.Input1.IsNone)))
                    ? EffectUniforms.SourceZeroOutside
                    : EffectUniforms.SourceClamp;
            }
        }

        ref readonly SceneEffectPass finalPass = ref passes[lastIdx];
        if (finalPass.Kind == SceneEffectPass.CompositeKind)
        {
            ResolveCompositeFinal(finalPass, layerTarget, content, backdropCopy, backdropCopyRect, region,
                passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH,
                out int frontTarget, out int backTarget, out CompositeUniforms values);

            if (needsOffscreen)
                BeginPass(view, rect, width, height, null, scene, scissor);

            if (frontTarget < 0 && backTarget < 0)
                return;

            EmitComposite(index, frontTarget >= 0 ? _targets[frontTarget].ShaderView : null,
                backTarget >= 0 ? _targets[backTarget].ShaderView : null, ref values, scene);
            return;
        }

        if (finalPass.Kind == SceneEffectPass.ShaderKind)
        {
            if (!_context.TryGetEffectShaders(finalPass.Shader!, out void* vs, out void* ps))
            {
                if (needsOffscreen)
                    BeginPass(view, rect, width, height, null, scene, scissor);
                return;
            }

            EffectUniforms uniforms = BuildEffectUniforms(
                in finalPass, in effect, in composite, clip.NeedsShape ? clipIndex : 0u, clips.Length,
                rect.X, rect.Y, width, height, pixelScale: 1, isFinal: true,
                new Rect(region.X, region.Y, region.Width, region.Height),
                layerTarget, content, backdropCopy, backdropCopyRect,
                passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH, passMode, scene,
                out void* tex0, out void* tex1);

            if (needsOffscreen)
                BeginPass(view, rect, width, height, null, scene, scissor);

            DrawShaderFinal(vs, ps, ref uniforms, tex0, tex1, finalPass.ReplacesBackdrop);
            return;
        }

        int blurIdx = passTargets[lastIdx];
        CompositeUniforms blurValues = new()
        {
            ContentX = content.X,
            ContentY = content.Y,
            ContentWidth = content.Width,
            ContentHeight = content.Height,
            BackdropX = passOriginX[lastIdx],
            BackdropY = passOriginY[lastIdx],
            BackdropScale = passScales[lastIdx],
            BackdropWidth = blurIdx >= 0 ? _targets[blurIdx].Width : 1,
            BackdropHeight = blurIdx >= 0 ? _targets[blurIdx].Height : 1,
        };
        if (needsOffscreen)
            BeginPass(view, rect, width, height, null, scene, scissor);
        if (blurIdx >= 0 || layerTarget >= 0)
        {
            EmitComposite(index, layerTarget >= 0 ? _targets[layerTarget].ShaderView : null,
                blurIdx >= 0 ? _targets[blurIdx].ShaderView : null, ref blurValues, scene);
        }
    }

    private void EmitComposite(int index, void* frontView, void* backView, ref CompositeUniforms values, Scene scene)
    {
        ref readonly LayerComposite composite = ref scene.LayerComposites[index];
        if ((composite.Flags & LayerComposite.PathMaskFlag) != 0)
        {
            if (!_pathLayout.TryGetMask(scene, composite, out Point maskOffset, out int maskLayer))
                return;
            values.MaskOffsetX = maskOffset.X;
            values.MaskOffsetY = maskOffset.Y;
            values.MaskLayer = (uint)maskLayer;
        }

        ID3D11DeviceContext* context = _context.Context;
        D3D11_MAPPED_SUBRESOURCE mapped;
        CheckDevice(context->Map(_context.CompositeUniformBuffer, 0, D3D.D3D11_MAP_WRITE_DISCARD, 0, &mapped), "Map(composite uniforms)");
        *(CompositeUniforms*)mapped.Data = values;
        context->Unmap(_context.CompositeUniformBuffer, 0);

        void** textures = stackalloc void*[2] { frontView, backView };
        context->PSSetShaderResources(SlotImage, 2, textures);
        void* coverage = _pathCoverageView;
        context->PSSetShaderResources(SlotPathCoverage, 1, &coverage);
        context->VSSetShader(_context.CompositeVertexShader, null, 0);
        context->PSSetShader(_context.CompositePixelShader, null, 0);
        context->DrawInstanced(4, 1, 0, (uint)index);
    }

    private void DrawCompositeFallback(void* view, void* shaderView, PxRect rect, int width, int height,
        int index, in LayerComposite composite, Rect clipBounds, int layerTarget, PxRect content, Scene scene, PxRect scissor)
    {
        CompositeUniforms values = new()
        {
            ContentX = content.X,
            ContentY = content.Y,
            ContentWidth = content.Width,
            ContentHeight = content.Height,
            BackdropScale = 1,
            BackdropWidth = 1,
            BackdropHeight = 1,
        };

        void* blurred = null;
        if (shaderView != null && LayerEffectData.TryGetBackdropBlurSigma(scene, composite.Effect, out float sigma))
        {
            _context.Context->OMSetRenderTargets(0, null, null);
            int blur = DrawBackdrop(shaderView, rect, width, height, composite, clipBounds, sigma, ref values);
            if (blur >= 0)
                blurred = _targets[blur].ShaderView;
            BeginPass(view, rect, width, height, null, scene, scissor);
            if (blurred == null && content.IsEmpty)
                return;
        }
        else if (content.IsEmpty)
        {
            return;
        }

        EmitComposite(index, layerTarget >= 0 ? _targets[layerTarget].ShaderView : null, blurred, ref values, scene);
    }

    private void ResolveCompositeFinal(in SceneEffectPass finalPass,
        int layerTarget, PxRect content, int backdropCopy, PxRect backdropCopyRect, PxRect region,
        ReadOnlySpan<int> passTargets, ReadOnlySpan<int> passOriginX, ReadOnlySpan<int> passOriginY,
        ReadOnlySpan<int> passScales, ReadOnlySpan<int> passValidW, ReadOnlySpan<int> passValidH,
        out int frontTarget, out int backTarget, out CompositeUniforms values)
    {
        values = new CompositeUniforms { BackdropScale = 1, BackdropWidth = 1, BackdropHeight = 1 };
        frontTarget = -1;
        backTarget = -1;

        if (finalPass.Input0.IsContent)
        {
            frontTarget = layerTarget;
            values.ContentX = content.X;
            values.ContentY = content.Y;
            values.ContentWidth = content.Width;
            values.ContentHeight = content.Height;
        }
        else if (finalPass.Input0.IsBackdrop && backdropCopy >= 0)
        {
            frontTarget = backdropCopy;
            values.ContentX = backdropCopyRect.X;
            values.ContentY = backdropCopyRect.Y;
            values.ContentWidth = backdropCopyRect.Width;
            values.ContentHeight = backdropCopyRect.Height;
        }
        else if (finalPass.Input0.TryGetPass(out int fk) && passTargets[fk] >= 0)
        {
            int src = passTargets[fk];
            int s = passScales[fk];
            if (s <= 1)
            {
                frontTarget = src;
                values.ContentX = passOriginX[fk];
                values.ContentY = passOriginY[fk];
                values.ContentWidth = passValidW[fk];
                values.ContentHeight = passValidH[fk];
            }
            else
            {
                int up = AcquireTarget(region.Width, region.Height);
                BlurUniforms upsample = new()
                {
                    SourceOffsetX = (region.X - passOriginX[fk]) / (float)s,
                    SourceOffsetY = (region.Y - passOriginY[fk]) / (float)s,
                    SourceScaleX = 1f / s,
                    SourceScaleY = 1f / s,
                    InverseSourceWidth = 1f / _targets[src].Width,
                    InverseSourceHeight = 1f / _targets[src].Height,
                    TapCount = 1,
                };
                DrawFullscreen(up, _context.DownsamplePixelShader, ref upsample, _targets[src].ShaderView);
                frontTarget = up;
                values.ContentX = region.X;
                values.ContentY = region.Y;
                values.ContentWidth = region.Width;
                values.ContentHeight = region.Height;
            }
        }

        if (finalPass.Input1.IsBackdrop && backdropCopy >= 0)
        {
            backTarget = backdropCopy;
            values.BackdropX = backdropCopyRect.X;
            values.BackdropY = backdropCopyRect.Y;
            values.BackdropScale = 1;
            values.BackdropWidth = _targets[backdropCopy].Width;
            values.BackdropHeight = _targets[backdropCopy].Height;
        }
        else if (finalPass.Input1.IsContent && layerTarget >= 0)
        {
            backTarget = layerTarget;
            values.BackdropX = content.X;
            values.BackdropY = content.Y;
            values.BackdropScale = 1;
            values.BackdropWidth = _targets[layerTarget].Width;
            values.BackdropHeight = _targets[layerTarget].Height;
        }
        else if (finalPass.Input1.TryGetPass(out int bk) && passTargets[bk] >= 0)
        {
            int src = passTargets[bk];
            backTarget = src;
            values.BackdropX = passOriginX[bk];
            values.BackdropY = passOriginY[bk];
            values.BackdropScale = passScales[bk];
            values.BackdropWidth = _targets[src].Width;
            values.BackdropHeight = _targets[src].Height;
        }
    }

    private EffectUniforms BuildEffectUniforms(
        in SceneEffectPass pass, in LayerEffectData effect, in LayerComposite composite,
        uint clipShape, int clipCount,
        float targetOriginX, float targetOriginY, int targetWidth, int targetHeight, int pixelScale, bool isFinal,
        in Rect quadRect, int layerTarget, PxRect content, int backdropCopy, PxRect backdropCopyRect,
        ReadOnlySpan<int> passTargets, ReadOnlySpan<int> passOriginX, ReadOnlySpan<int> passOriginY,
        ReadOnlySpan<int> passScales, ReadOnlySpan<int> passValidW, ReadOnlySpan<int> passValidH,
        ReadOnlySpan<float> passMode, Scene scene,
        out void* tex0, out void* tex1)
    {
        uint flags = isFinal ? EffectUniforms.FlagFinal : 0u;
        if (isFinal && (composite.Flags & LayerComposite.ShapeFlag) != 0)
            flags |= EffectUniforms.FlagShape;
        if (isFinal && clipShape != 0)
            flags |= EffectUniforms.FlagRoundedClip;
        if (isFinal && pass.ReplacesBackdrop)
            flags |= EffectUniforms.FlagReplace;

        EffectUniforms u = new()
        {
            TargetOriginX = targetOriginX,
            TargetOriginY = targetOriginY,
            TargetWidth = targetWidth,
            TargetHeight = targetHeight,
            QuadMinX = quadRect.X,
            QuadMinY = quadRect.Y,
            QuadMaxX = quadRect.Right,
            QuadMaxY = quadRect.Bottom,
            BoundsX = composite.Bounds.X,
            BoundsY = composite.Bounds.Y,
            BoundsWidth = composite.Bounds.Width,
            BoundsHeight = composite.Bounds.Height,
            CornerTopLeft = composite.CornerRadii.TopLeft,
            CornerTopRight = composite.CornerRadii.TopRight,
            CornerBottomRight = composite.CornerRadii.BottomRight,
            CornerBottomLeft = composite.CornerRadii.BottomLeft,
            ClipIndex = clipShape,
            ClipCount = clipCount,
            LogicalScale = effect.LogicalScale,
            Opacity = composite.Opacity,
            PixelScale = pixelScale,
            Flags = flags,
            ParamCount = pass.ParamCount,
        };

        tex0 = ResolveEffectInput(pass.Input0, layerTarget, content, backdropCopy, backdropCopyRect,
            passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH, passMode,
            out u.In0OriginX, out u.In0OriginY, out u.In0Scale, out u.In0Mode,
            out u.In0ValidWidth, out u.In0ValidHeight, out u.In0InvTexWidth, out u.In0InvTexHeight);

        tex1 = ResolveEffectInput(pass.Input1, layerTarget, content, backdropCopy, backdropCopyRect,
            passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH, passMode,
            out u.In1OriginX, out u.In1OriginY, out u.In1Scale, out u.In1Mode,
            out u.In1ValidWidth, out u.In1ValidHeight, out u.In1InvTexWidth, out u.In1InvTexHeight);

        if (pass.ParamCount > 0)
        {
            ReadOnlySpan<System.Numerics.Vector4> p = scene.EffectParameters.Slice(pass.ParamStart, pass.ParamCount);
            int count = Math.Min(p.Length, EffectUniforms.MaxParameters);
            for (int i = 0; i < count; i++)
            {
                int k = i * 4;
                u.Params[k] = p[i].X;
                u.Params[k + 1] = p[i].Y;
                u.Params[k + 2] = p[i].Z;
                u.Params[k + 3] = p[i].W;
            }
        }

        return u;
    }

    private void* ResolveEffectInput(EffectSource source,
        int layerTarget, PxRect content, int backdropCopy, PxRect backdropCopyRect,
        ReadOnlySpan<int> passTargets, ReadOnlySpan<int> passOriginX, ReadOnlySpan<int> passOriginY,
        ReadOnlySpan<int> passScales, ReadOnlySpan<int> passValidW, ReadOnlySpan<int> passValidH,
        ReadOnlySpan<float> passMode,
        out float ox, out float oy, out float scale, out float mode,
        out float vw, out float vh, out float invW, out float invH)
    {
        ox = oy = vw = vh = invW = invH = 0;
        scale = 1;
        mode = EffectUniforms.SourceNone;

        if (source.IsBackdrop && backdropCopy >= 0)
        {
            PooledTarget bt = _targets[backdropCopy];
            ox = backdropCopyRect.X;
            oy = backdropCopyRect.Y;
            scale = 1;
            mode = EffectUniforms.SourceClamp;
            vw = backdropCopyRect.Width;
            vh = backdropCopyRect.Height;
            invW = 1f / bt.Width;
            invH = 1f / bt.Height;
            return bt.ShaderView;
        }

        if (source.IsContent && layerTarget >= 0 && !content.IsEmpty)
        {
            PooledTarget lt = _targets[layerTarget];
            ox = content.X;
            oy = content.Y;
            scale = 1;
            mode = EffectUniforms.SourceZeroOutside;
            vw = content.Width;
            vh = content.Height;
            invW = 1f / lt.Width;
            invH = 1f / lt.Height;
            return lt.ShaderView;
        }

        if (source.TryGetPass(out int pk) && pk < passTargets.Length && passTargets[pk] >= 0)
        {
            PooledTarget pt = _targets[passTargets[pk]];
            ox = passOriginX[pk];
            oy = passOriginY[pk];
            scale = passScales[pk];
            mode = passMode[pk] > 0 ? passMode[pk] : EffectUniforms.SourceClamp;
            vw = passValidW[pk];
            vh = passValidH[pk];
            invW = 1f / pt.Width;
            invH = 1f / pt.Height;
            return pt.ShaderView;
        }

        return null;
    }

    private void DrawShaderIntermediate(int target, void* vertexShader, void* pixelShader, ref EffectUniforms uniforms, void* tex0, void* tex1)
    {
        ID3D11DeviceContext* context = _context.Context;
        PooledTarget destination = _targets[target];
        void** none = stackalloc void*[2] { null, null };
        context->PSSetShaderResources(SlotImage, 2, none);
        void* view = destination.RenderTargetView;
        context->OMSetRenderTargets(1, &view, null);
        float* clear = stackalloc float[4] { 0, 0, 0, 0 };
        context->ClearRenderTargetView(view, clear);
        D3D11_VIEWPORT viewport = new() { Width = destination.Width, Height = destination.Height, MaxDepth = 1 };
        context->RSSetViewports(1, &viewport);

        D3D11_MAPPED_SUBRESOURCE mapped;
        CheckDevice(context->Map(_context.EffectUniformBuffer, 0, D3D.D3D11_MAP_WRITE_DISCARD, 0, &mapped), "Map(effect uniforms)");
        fixed (EffectUniforms* values = &uniforms)
            *(EffectUniforms*)mapped.Data = *values;
        context->Unmap(_context.EffectUniformBuffer, 0);

        void* buffer = _context.EffectUniformBuffer;
        context->VSSetConstantBuffers(RegisterEffectUniforms, 1, &buffer);
        context->PSSetConstantBuffers(RegisterEffectUniforms, 1, &buffer);
        context->IASetInputLayout(null);
        context->IASetPrimitiveTopology(D3D.D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP);
        context->VSSetShader(vertexShader, null, 0);
        context->PSSetShader(pixelShader, null, 0);
        void** textures = stackalloc void*[2] { tex0, tex1 };
        context->PSSetShaderResources(SlotImage, 2, textures);
        void* sampler = _context.LinearSampler;
        context->PSSetSamplers(0, 1, &sampler);
        context->OMSetBlendState(null, null, 0xFFFFFFFF);
        context->RSSetState(_context.RasterizerState);
        context->Draw(4, 0);

        context->PSSetShaderResources(SlotImage, 2, none);
        context->OMSetRenderTargets(0, null, null);
    }

    private void DrawShaderFinal(void* vertexShader, void* pixelShader, ref EffectUniforms uniforms, void* tex0, void* tex1, bool replacesBackdrop)
    {
        ID3D11DeviceContext* context = _context.Context;
        D3D11_MAPPED_SUBRESOURCE mapped;
        CheckDevice(context->Map(_context.EffectUniformBuffer, 0, D3D.D3D11_MAP_WRITE_DISCARD, 0, &mapped), "Map(effect uniforms)");
        fixed (EffectUniforms* values = &uniforms)
            *(EffectUniforms*)mapped.Data = *values;
        context->Unmap(_context.EffectUniformBuffer, 0);

        void* buffer = _context.EffectUniformBuffer;
        context->VSSetConstantBuffers(RegisterEffectUniforms, 1, &buffer);
        context->PSSetConstantBuffers(RegisterEffectUniforms, 1, &buffer);
        context->IASetInputLayout(null);
        void** textures = stackalloc void*[2] { tex0, tex1 };
        context->PSSetShaderResources(SlotImage, 2, textures);
        context->VSSetShader(vertexShader, null, 0);
        context->PSSetShader(pixelShader, null, 0);
        if (replacesBackdrop)
            context->OMSetBlendState(null, null, 0xFFFFFFFF);
        context->Draw(4, 0);
        if (replacesBackdrop)
            context->OMSetBlendState(_context.BlendState, null, 0xFFFFFFFF);

        void** none = stackalloc void*[2] { null, null };
        context->PSSetShaderResources(SlotImage, 2, none);
        context->IASetInputLayout(_context.InputLayout);
    }

    private void DrawEffectBlurPass(void* shaderView, PxRect rect, int width, int height,
        PxRect region, Rect compositeBounds, int layerTarget, PxRect content,
        in SceneEffectPass p, int pi,
        Span<int> passTargets, Span<int> passOriginX, Span<int> passOriginY, Span<int> passScales,
        Span<int> passValidW, Span<int> passValidH, Span<float> passMode)
    {
        float sigma = p.Value;
        if (p.Input0.IsBackdrop)
        {
            if (shaderView == null)
                return;
            if (sigma <= 0)
            {
                PxRect extent = region.Inflate((int)MathF.Ceiling(p.OutputMargin) + 1).Intersect(rect);
                if (extent.IsEmpty)
                    return;
                int copy = AcquireTarget(extent.Width, extent.Height);
                BlurUniforms u = new()
                {
                    SourceOffsetX = extent.X - rect.X,
                    SourceOffsetY = extent.Y - rect.Y,
                    SourceScaleX = 1,
                    SourceScaleY = 1,
                    InverseSourceWidth = 1f / width,
                    InverseSourceHeight = 1f / height,
                    TapCount = 1,
                };
                DrawFullscreen(copy, _context.DownsamplePixelShader, ref u, shaderView);
                passTargets[pi] = copy;
                passOriginX[pi] = extent.X;
                passOriginY[pi] = extent.Y;
                passScales[pi] = 1;
                passValidW[pi] = extent.Width;
                passValidH[pi] = extent.Height;
                passMode[pi] = EffectUniforms.SourceClamp;
                return;
            }

            int blurred = DrawBlurredRegion(shaderView, rect, width, height, region, sigma, p.OutputMargin,
                out int ox, out int oy, out int factor, out int vw, out int vh);
            passTargets[pi] = blurred;
            passOriginX[pi] = ox;
            passOriginY[pi] = oy;
            passScales[pi] = factor;
            passValidW[pi] = vw;
            passValidH[pi] = vh;
            passMode[pi] = EffectUniforms.SourceClamp;
            return;
        }

        if (p.Input0.IsContent)
        {
            if (layerTarget < 0 || content.IsEmpty)
                return;
            if (sigma <= 0)
            {
                passTargets[pi] = layerTarget;
                passOriginX[pi] = content.X;
                passOriginY[pi] = content.Y;
                passScales[pi] = 1;
                passValidW[pi] = content.Width;
                passValidH[pi] = content.Height;
                passMode[pi] = EffectUniforms.SourceZeroOutside;
                return;
            }

            int guarded = AcquireTarget(content.Width + 2, content.Height + 2);
            PooledTarget gt = _targets[guarded];
            PooledTarget lt = _targets[layerTarget];
            BlurUniforms guardCopy = new()
            {
                SourceOffsetX = -1,
                SourceOffsetY = -1,
                SourceScaleX = 1,
                SourceScaleY = 1,
                InverseSourceWidth = 1f / lt.Width,
                InverseSourceHeight = 1f / lt.Height,
                TapCount = 1,
            };
            DrawGuardedCopy(guarded, content.Width, content.Height, ref guardCopy, lt.ShaderView);

            PxRect contentArea = PxRect.Cover(compositeBounds).Inflate(1);
            var guardedRect = new PxRect(content.X - 1, content.Y - 1, content.Width + 2, content.Height + 2);
            int blurred = DrawBlurredRegion(gt.ShaderView, guardedRect, gt.Width, gt.Height, contentArea,
                sigma, p.OutputMargin, out int ox, out int oy, out int factor, out int vw, out int vh);
            passTargets[pi] = blurred;
            passOriginX[pi] = ox;
            passOriginY[pi] = oy;
            passScales[pi] = factor;
            passValidW[pi] = vw;
            passValidH[pi] = vh;
            passMode[pi] = EffectUniforms.SourceZeroOutside;
            return;
        }

        if (p.Input0.TryGetPass(out int prev) && prev < pi && passTargets[prev] >= 0)
        {
            if (sigma <= 0)
            {
                passTargets[pi] = passTargets[prev];
                passOriginX[pi] = passOriginX[prev];
                passOriginY[pi] = passOriginY[prev];
                passScales[pi] = passScales[prev];
                passValidW[pi] = passValidW[prev];
                passValidH[pi] = passValidH[prev];
                passMode[pi] = passMode[prev];
                return;
            }

            int prevScale = passScales[prev];
            float scaledSigma = sigma / prevScale;
            int stepFactor = scaledSigma <= 8 ? 1 : scaledSigma <= 16 ? 2 : scaledSigma <= 32 ? 4 : 8;
            float reduced = stepFactor == 1 ? scaledSigma : MathF.Sqrt(MathF.Max(scaledSigma * scaledSigma - stepFactor * stepFactor * 0.25f, 0.25f)) / stepFactor;
            int totalScale = prevScale * stepFactor;
            PxRect outExtent = region.Inflate((int)MathF.Ceiling(p.OutputMargin) + totalScale);
            int outW = Math.Max(1, (outExtent.Width + totalScale - 1) / totalScale);
            int outH = Math.Max(1, (outExtent.Height + totalScale - 1) / totalScale);
            int vPad = (int)MathF.Ceiling(3 * reduced) + 1;

            PooledTarget prevTarget = _targets[passTargets[prev]];
            void* input = prevTarget.ShaderView;
            float invW = 1f / prevTarget.Width;
            float invH = 1f / prevTarget.Height;
            float oxIn = (outExtent.X - passOriginX[prev]) / (float)prevScale;
            float oyIn = (outExtent.Y - passOriginY[prev]) / (float)prevScale - vPad * stepFactor;

            BlurUniforms pass = default;
            if (stepFactor > 1)
            {
                int downH = outH + 2 * vPad;
                int down = AcquireTarget(outW, downH);
                pass.SourceOffsetX = oxIn;
                pass.SourceOffsetY = oyIn;
                pass.SourceScaleX = pass.SourceScaleY = stepFactor;
                pass.InverseSourceWidth = invW;
                pass.InverseSourceHeight = invH;
                pass.TapCount = (uint)(stepFactor / 2);
                DrawFullscreen(down, _context.DownsamplePixelShader, ref pass, input);
                input = _targets[down].ShaderView;
                invW = 1f / _targets[down].Width;
                invH = 1f / _targets[down].Height;
                oxIn = oyIn = 0;
            }

            int horizH = outH + 2 * vPad;
            uint taps = BlurTaps(reduced, ref pass);
            int horizontal = AcquireTarget(outW, horizH);
            pass.SourceOffsetX = oxIn;
            pass.SourceOffsetY = oyIn;
            pass.SourceScaleX = pass.SourceScaleY = 1;
            pass.InverseSourceWidth = invW;
            pass.InverseSourceHeight = invH;
            pass.DirectionX = 1;
            pass.DirectionY = 0;
            pass.TapCount = taps;
            DrawFullscreen(horizontal, _context.BlurPixelShader, ref pass, input);

            int vertical = AcquireTarget(outW, outH);
            pass.SourceOffsetX = 0;
            pass.SourceOffsetY = vPad;
            pass.InverseSourceWidth = 1f / _targets[horizontal].Width;
            pass.InverseSourceHeight = 1f / _targets[horizontal].Height;
            pass.DirectionX = 0;
            pass.DirectionY = 1;
            DrawFullscreen(vertical, _context.BlurPixelShader, ref pass, _targets[horizontal].ShaderView);

            passTargets[pi] = vertical;
            passOriginX[pi] = outExtent.X;
            passOriginY[pi] = outExtent.Y;
            passScales[pi] = totalScale;
            passValidW[pi] = outW;
            passValidH[pi] = outH;
            passMode[pi] = passMode[prev];
        }
    }

    private void DrawGuardedCopy(int target, int contentWidth, int contentHeight, ref BlurUniforms uniforms, void* source)
    {
        ID3D11DeviceContext* context = _context.Context;
        PooledTarget destination = _targets[target];
        void** none = stackalloc void*[2] { null, null };
        context->PSSetShaderResources(SlotImage, 2, none);
        void* view = destination.RenderTargetView;
        context->OMSetRenderTargets(1, &view, null);
        float* clear = stackalloc float[4] { 0, 0, 0, 0 };
        context->ClearRenderTargetView(view, clear);
        D3D11_VIEWPORT viewport = new() { Width = destination.Width, Height = destination.Height, MaxDepth = 1 };
        context->RSSetViewports(1, &viewport);
        SetScissor(context, new PxRect(1, 1, contentWidth, contentHeight));

        D3D11_MAPPED_SUBRESOURCE mapped;
        CheckDevice(context->Map(_context.BlurUniformBuffer, 0, D3D.D3D11_MAP_WRITE_DISCARD, 0, &mapped), "Map(blur uniforms)");
        fixed (BlurUniforms* values = &uniforms)
            *(BlurUniforms*)mapped.Data = *values;
        context->Unmap(_context.BlurUniformBuffer, 0);

        void* buffer = _context.BlurUniformBuffer;
        context->PSSetConstantBuffers(RegisterBlurUniforms, 1, &buffer);
        context->IASetInputLayout(null);
        context->IASetPrimitiveTopology(D3D.D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP);
        context->VSSetShader(_context.FullscreenVertexShader, null, 0);
        context->PSSetShader(_context.DownsamplePixelShader, null, 0);
        context->PSSetShaderResources(SlotImage, 1, &source);
        void* sampler = _context.LinearSampler;
        context->PSSetSamplers(0, 1, &sampler);
        context->OMSetBlendState(null, null, 0xFFFFFFFF);
        context->Draw(4, 0);

        context->RSSetState(_context.RasterizerState);
        context->PSSetShaderResources(SlotImage, 1, none);
        context->OMSetRenderTargets(0, null, null);
    }

    private int DrawBackdrop(void* source, PxRect sourceRect, int sourceWidth, int sourceHeight,
        in LayerComposite composite, Rect clipBounds, float sigma, ref CompositeUniforms values)
    {
        PxRect region = PxRect.Cover(composite.Bounds).Inflate(1)
            .Intersect(sourceRect)
            .Intersect(PxRect.Cover(clipBounds));
        if (region.IsEmpty)
            return -1;

        int blurred = DrawBlurredRegion(source, sourceRect, sourceWidth, sourceHeight, region, sigma, 0,
            out int ox, out int oy, out int factor, out _, out _);
        values.BackdropX = ox;
        values.BackdropY = oy;
        values.BackdropScale = factor;
        values.BackdropWidth = _targets[blurred].Width;
        values.BackdropHeight = _targets[blurred].Height;
        return blurred;
    }

    private int DrawBlurredRegion(void* source, PxRect sourceRect, int sourceWidth, int sourceHeight,
        PxRect region, float sigma, float extraMargin,
        out int originX, out int originY, out int factor, out int validWidth, out int validHeight)
    {
        factor = sigma <= 8 ? 1 : sigma <= 16 ? 2 : sigma <= 32 ? 4 : 8;
        float reduced = factor == 1 ? sigma : MathF.Sqrt(MathF.Max(sigma * sigma - factor * factor * 0.25f, 0.25f)) / factor;
        int margin = Math.Max((int)MathF.Ceiling(3 * sigma) + factor, (int)MathF.Ceiling(extraMargin) + factor);
        PxRect extent = region.Inflate(margin);
        int width = Math.Max(1, (extent.Width + factor - 1) / factor);
        int height = Math.Max(1, (extent.Height + factor - 1) / factor);

        BlurUniforms pass = default;
        void* input = source;
        float offsetX = extent.X - sourceRect.X;
        float offsetY = extent.Y - sourceRect.Y;
        float inverseWidth = 1f / sourceWidth;
        float inverseHeight = 1f / sourceHeight;
        if (factor > 1)
        {
            int down = AcquireTarget(width, height);
            pass.SourceOffsetX = offsetX;
            pass.SourceOffsetY = offsetY;
            pass.SourceScaleX = pass.SourceScaleY = factor;
            pass.InverseSourceWidth = inverseWidth;
            pass.InverseSourceHeight = inverseHeight;
            pass.TapCount = (uint)(factor / 2);
            DrawFullscreen(down, _context.DownsamplePixelShader, ref pass, source);
            input = _targets[down].ShaderView;
            offsetX = offsetY = 0;
            inverseWidth = 1f / _targets[down].Width;
            inverseHeight = 1f / _targets[down].Height;
        }

        uint taps = BlurTaps(reduced, ref pass);
        int horizontal = AcquireTarget(width, height);
        pass.SourceOffsetX = offsetX;
        pass.SourceOffsetY = offsetY;
        pass.SourceScaleX = pass.SourceScaleY = 1;
        pass.InverseSourceWidth = inverseWidth;
        pass.InverseSourceHeight = inverseHeight;
        pass.DirectionX = 1;
        pass.DirectionY = 0;
        pass.TapCount = taps;
        DrawFullscreen(horizontal, _context.BlurPixelShader, ref pass, input);

        int vertical = AcquireTarget(width, height);
        pass.SourceOffsetX = pass.SourceOffsetY = 0;
        pass.InverseSourceWidth = 1f / _targets[horizontal].Width;
        pass.InverseSourceHeight = 1f / _targets[horizontal].Height;
        pass.DirectionX = 0;
        pass.DirectionY = 1;
        DrawFullscreen(vertical, _context.BlurPixelShader, ref pass, _targets[horizontal].ShaderView);

        originX = extent.X;
        originY = extent.Y;
        validWidth = width;
        validHeight = height;
        return vertical;
    }

    /// <summary>
    /// Fills in the taps of a Gaussian of standard deviation <paramref name="sigma"/> (in texels), cut at
    /// three standard deviations and normalised: the centre, then one tap per pair of neighbouring texels,
    /// placed between them so that one bilinear fetch weighs both. Returns the number of taps. The same as
    /// the Metal renderer's.
    /// </summary>
    internal static uint BlurTaps(float sigma, ref BlurUniforms uniforms)
    {
        int radius = Math.Min((int)MathF.Ceiling(3 * sigma), 2 * (MaxBlurTaps - 1));
        float twoSigmaSquared = 2 * sigma * sigma;
        float total = 1;
        for (int i = 1; i <= radius; i++)
            total += 2 * MathF.Exp(-i * i / twoSigmaSquared);

        uniforms.Taps[0] = 0;
        uniforms.Taps[1] = 1 / total;
        uint count = 1;
        for (int i = 1; i <= radius; i += 2)
        {
            float a = MathF.Exp(-i * i / twoSigmaSquared) / total;
            float b = i + 1 <= radius ? MathF.Exp(-(i + 1) * (i + 1) / twoSigmaSquared) / total : 0;
            uniforms.Taps[count * 4] = (i * a + (i + 1) * b) / (a + b);
            uniforms.Taps[count * 4 + 1] = a + b;
            count++;
        }

        return count;
    }

    /// <summary>Draws one triangle strip over the whole of a pooled target, without blending, reading <paramref name="source"/>.</summary>
    private void DrawFullscreen(int target, void* pixelShader, ref BlurUniforms uniforms, void* source)
    {
        ID3D11DeviceContext* context = _context.Context;
        PooledTarget destination = _targets[target];
        void** none = stackalloc void*[2] { null, null };
        context->PSSetShaderResources(SlotImage, 2, none);
        void* view = destination.RenderTargetView;
        context->OMSetRenderTargets(1, &view, null);
        D3D11_VIEWPORT viewport = new() { Width = destination.Width, Height = destination.Height, MaxDepth = 1 };
        context->RSSetViewports(1, &viewport);

        D3D11_MAPPED_SUBRESOURCE mapped;
        CheckDevice(context->Map(_context.BlurUniformBuffer, 0, D3D.D3D11_MAP_WRITE_DISCARD, 0, &mapped), "Map(blur uniforms)");
        fixed (BlurUniforms* values = &uniforms)
            *(BlurUniforms*)mapped.Data = *values;
        context->Unmap(_context.BlurUniformBuffer, 0);

        void* buffer = _context.BlurUniformBuffer;
        context->PSSetConstantBuffers(RegisterBlurUniforms, 1, &buffer);
        context->IASetInputLayout(null);
        context->IASetPrimitiveTopology(D3D.D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP);
        context->VSSetShader(_context.FullscreenVertexShader, null, 0);
        context->PSSetShader(pixelShader, null, 0);
        context->PSSetShaderResources(SlotImage, 1, &source);
        void* sampler = _context.LinearSampler;
        context->PSSetSamplers(0, 1, &sampler);
        context->OMSetBlendState(null, null, 0xFFFFFFFF);
        context->RSSetState(_context.RasterizerState);
        context->Draw(4, 0);

        // Unbound, so that the result can be read by the next pass.
        context->PSSetShaderResources(SlotImage, 1, none);
        context->OMSetRenderTargets(0, null, null);
    }

    /// <summary>A pooled target of at least the given size, not yet used in this frame.</summary>
    private int AcquireTarget(int width, int height)
    {
        int max = D3D.D3D11_REQ_TEXTURE2D_U_OR_V_DIMENSION;
        width = Math.Min(max, (width + TargetGranularity - 1) / TargetGranularity * TargetGranularity);
        height = Math.Min(max, (height + TargetGranularity - 1) / TargetGranularity * TargetGranularity);
        for (int i = 0; i < _targetCount; i++)
        {
            ref PooledTarget candidate = ref _targets[i];
            if (!candidate.InUse && candidate.Width == width && candidate.Height == height)
            {
                candidate.InUse = true;
                candidate.LastUsed = _frameNumber;
                return i;
            }
        }

        D3D11_TEXTURE2D_DESC desc = new()
        {
            Width = (uint)width,
            Height = (uint)height,
            MipLevels = 1,
            ArraySize = 1,
            Format = D3D.DXGI_FORMAT_B8G8R8A8_UNORM,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
            Usage = D3D.D3D11_USAGE_DEFAULT,
            BindFlags = D3D.D3D11_BIND_RENDER_TARGET | D3D.D3D11_BIND_SHADER_RESOURCE,
        };
        PooledTarget target = new() { Width = width, Height = height, LastUsed = _frameNumber, InUse = true };
        void* texture = null;
        CheckDevice(_context.Device->CreateTexture2D(&desc, null, &texture), "CreateTexture2D(layer target)");
        target.Texture = texture;
        void* view = null;
        int hr = _context.Device->CreateRenderTargetView(texture, null, &view);
        target.RenderTargetView = view;
        void* shaderView = null;
        if (hr >= 0)
            hr = _context.Device->CreateShaderResourceView(texture, null, &shaderView);
        target.ShaderView = shaderView;
        if (hr < 0)
        {
            ReleaseTarget(ref target);
            CheckDevice(hr, "CreateRenderTargetView or CreateShaderResourceView(layer target)");
        }

        if (_targetCount == _targets.Length)
            Array.Resize(ref _targets, _targets.Length * 2);
        _targets[_targetCount] = target;
        return _targetCount++;
    }

    /// <summary>
    /// Makes every pooled target available to the next frame and releases those unused for a while. Direct3D
    /// orders a later frame's writes after an earlier one's reads of the same texture, so reuse never races
    /// with the GPU.
    /// </summary>
    private void ReleaseTargets()
    {
        int kept = 0;
        for (int i = 0; i < _targetCount; i++)
        {
            PooledTarget target = _targets[i];
            if (_frameNumber - target.LastUsed > TargetIdleFrames)
            {
                ReleaseTarget(ref target);
                continue;
            }

            target.InUse = false;
            _targets[kept++] = target;
        }

        for (int i = kept; i < _targetCount; i++)
            _targets[i] = default;
        _targetCount = kept;
    }

    /// <summary>Releases every pooled target, after a device loss or on disposal.</summary>
    private void ReleaseTargetPool()
    {
        for (int i = 0; i < _targetCount; i++)
            ReleaseTarget(ref _targets[i]);
        _targetCount = 0;
    }

    private static void ReleaseTarget(ref PooledTarget target)
    {
        Com.Release(ref target.ShaderView);
        Com.Release(ref target.RenderTargetView);
        Com.Release(ref target.Texture);
    }

    /// <summary>The number of pooled layer and blur targets, for tests.</summary>
    internal int PooledTargetCount => _targetCount;

    /// <summary>
    /// For tests: <see cref="RenderToPixels"/> treats its target as a swap chain's back buffer, which cannot
    /// be sampled, so that the intermediate route of a top-level backdrop blur runs in session 0 too.
    /// </summary>
    internal bool TreatsOffscreenTargetAsUnreadable { get; set; }

    /// <summary>
    /// Copies <paramref name="ranges"/> of one of the scene's arrays into its buffer, or all of it after growing the buffer if
    /// it is too small. The context applies the copies in call order, so a frame the GPU still draws reads the old contents.
    /// </summary>
    private void Upload(ref InstanceBuffer buffer, ReadOnlySpan<byte> bytes, int count, int stride, SceneRanges ranges, long version)
    {
        if (count == 0)
            return;
        if (buffer.Buffer == null || buffer.Capacity < count)
        {
            Grow(ref buffer, count, stride);
            ranges = SceneRanges.All(count);
        }

        fixed (byte* data = bytes)
        {
            foreach ((int start, int length) in ranges)
            {
                D3D11_BOX box = new() { Left = (uint)(start * stride), Right = (uint)((start + length) * stride), Bottom = 1, Back = 1 };
                _context.Context->UpdateSubresource(buffer.Buffer, 0, &box, data + (nint)start * stride, 0, 0);
            }
        }
        buffer.Version = version;
    }

    /// <summary>Replaces a buffer with one of at least <paramref name="count"/> elements, rounded up to a power of two.</summary>
    private void Grow(ref InstanceBuffer buffer, int count, int stride)
    {
        int capacity = (int)Math.Max(MinimumElements, System.Numerics.BitOperations.RoundUpToPowerOf2((uint)count));
        D3D11_BUFFER_DESC desc = new()
        {
            ByteWidth = (uint)(capacity * stride),
            Usage = D3D.D3D11_USAGE_DEFAULT,
            BindFlags = D3D.D3D11_BIND_SHADER_RESOURCE,
            MiscFlags = D3D.D3D11_RESOURCE_MISC_BUFFER_STRUCTURED,
            StructureByteStride = (uint)stride,
        };
        void* newBuffer = null;
        CheckDevice(_context.Device->CreateBuffer(&desc, null, &newBuffer), "CreateBuffer(instances)");

        D3D11_SHADER_RESOURCE_VIEW_DESC viewDesc = new()
        {
            Format = D3D.DXGI_FORMAT_UNKNOWN,
            ViewDimension = D3D.D3D11_SRV_DIMENSION_BUFFER,
            BufferFirstElement = 0,
            BufferNumElements = (uint)capacity,
        };
        void* newView = null;
        int hr = _context.Device->CreateShaderResourceView(newBuffer, &viewDesc, &newView);
        if (hr < 0)
        {
            Com.Release(newBuffer);
            CheckDevice(hr, "CreateShaderResourceView(instances)");
        }

        ReleaseBuffer(ref buffer);
        buffer.Buffer = newBuffer;
        buffer.View = newView;
        buffer.Capacity = capacity;
    }

    private static void ReleaseBuffer(ref InstanceBuffer buffer)
    {
        Com.Release(ref buffer.View);
        Com.Release(ref buffer.Buffer);
        buffer.Capacity = 0;
        buffer.Version = 0;
    }

    private void EnsureOffscreenTarget(PixelSize size)
    {
        if (_offscreenTarget != null && _offscreenSize == size)
            return;

        Com.Release(ref _offscreenShaderView);
        Com.Release(ref _offscreenView);
        Com.Release(ref _offscreenTarget);
        Com.Release(ref _readback);

        D3D11_TEXTURE2D_DESC desc = new()
        {
            Width = (uint)size.Width,
            Height = (uint)size.Height,
            MipLevels = 1,
            ArraySize = 1,
            Format = D3D.DXGI_FORMAT_B8G8R8A8_UNORM,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
            Usage = D3D.D3D11_USAGE_DEFAULT,
            // Readable too: a scene whose top level blurs its backdrop reads it back.
            BindFlags = D3D.D3D11_BIND_RENDER_TARGET | D3D.D3D11_BIND_SHADER_RESOURCE,
        };
        void* target = null;
        CheckDevice(_context.Device->CreateTexture2D(&desc, null, &target), "CreateTexture2D(offscreen target)");
        _offscreenTarget = target;
        void* view = null;
        CheckDevice(_context.Device->CreateRenderTargetView(target, null, &view), "CreateRenderTargetView(offscreen target)");
        _offscreenView = view;
        void* shaderView = null;
        CheckDevice(_context.Device->CreateShaderResourceView(target, null, &shaderView), "CreateShaderResourceView(offscreen target)");
        _offscreenShaderView = shaderView;

        desc.Usage = D3D.D3D11_USAGE_STAGING;
        desc.BindFlags = 0;
        desc.CPUAccessFlags = D3D.D3D11_CPU_ACCESS_READ;
        void* readback = null;
        CheckDevice(_context.Device->CreateTexture2D(&desc, null, &readback), "CreateTexture2D(readback)");
        _readback = readback;
        _offscreenSize = size;
    }

    private static void CheckRange(Batch batch, int count)
    {
        if (batch.Start < 0 || batch.Start > count - batch.Count)
            throw new InvalidOperationException("A batch refers to primitives the scene does not have.");
    }

    private void* LookUpTextureView(TextureId id) =>
        id.Value != 0 && id.Value < (uint)_textureCount ? _textures[id.Value].View : null;

    private ref TextureEntry GetTexture(TextureId id)
    {
        if (id.Value == 0 || id.Value >= (uint)_textureCount || !_textures[id.Value].Live)
            throw new ArgumentException("Unknown texture.", nameof(id));
        return ref _textures[id.Value];
    }

    /// <summary>Throws for a failed HRESULT: <see cref="DeviceLostException"/> when the device was lost, which the public members recover from.</summary>
    private void CheckDevice(int hr, string what)
    {
        if (hr >= 0 && !_context.SimulatesRemoval)
            return;
        if (_context.SimulatesRemoval || hr == D3D.DXGI_ERROR_DEVICE_REMOVED || hr == D3D.DXGI_ERROR_DEVICE_RESET)
            throw new DeviceLostException(hr < 0 ? hr : D3D.DXGI_ERROR_DEVICE_REMOVED, what);
        Com.Fail(hr, what);
    }

    /// <summary>Moves to the context that replaced this renderer's, if another renderer found the device lost.</summary>
    private void EnsureCurrentDevice()
    {
        if (_context.IsReplaced)
            Move(_context.Latest);
    }

    /// <summary>
    /// Whether the renderer moved to a new device since its last frame: the textures came back empty and may not all have
    /// been written again yet, so the frame is dropped (the reset asks the core for one that writes them).
    /// </summary>
    private bool TakeMoved()
    {
        bool moved = _movedSinceFrame;
        _movedSinceFrame = false;
        return moved;
    }

    private bool _movedSinceFrame;

    /// <summary>This renderer found the device lost: replaces the context and moves to the new one.</summary>
    private void RecoverDevice() => Move(_context.Replace());

    private void Move(D3D11Context next)
    {
        try
        {
            MoveToContext(next);
        }
        catch (DeviceLostException e)
        {
            // The new device was lost as well while the renderer moved to it.
            throw _context.DeviceRemoved(e.HResult, e.What);
        }
    }

    /// <summary>
    /// Releases everything this renderer made on the lost device and makes it again on <paramref name="next"/>:
    /// textures (same identifiers, contents from their copies) and the swap chain at once, buffers and the
    /// offscreen target when they are next needed.
    /// </summary>
    private void MoveToContext(D3D11Context next)
    {
        Com.Release(ref _backBufferShaderView);
        Com.Release(ref _backBufferView);
        Com.Release(ref _backBuffer);
        bool hadSwapChain = _swapChain != null;
        if (_frameLatencyWaitable != 0)
        {
            Kernel32.CloseHandle(_frameLatencyWaitable);
            _frameLatencyWaitable = 0;
        }
        Com.Release(ref _swapChain);
        ReleaseBuffer(ref _quads);
        ReleaseBuffer(ref _sprites);
        ReleaseBuffer(ref _clips);
        ReleaseBuffer(ref _shadows);
        ReleaseBuffer(ref _underlines);
        ReleaseBuffer(ref _polySprites);
        ReleaseBuffer(ref _composites);
        ReleasePaths(); // The path textures are created again, empty, by the next frame with a path.
        ReleaseTargetPool();
        Com.Release(ref _offscreenShaderView);
        Com.Release(ref _offscreenView);
        Com.Release(ref _offscreenTarget);
        Com.Release(ref _readback);
        ReleaseKept(ref _keptOffscreen);
        ForgetBuffers(); // Drawn whole again on the new device.
        for (int i = 1; i < _textureCount; i++)
        {
            Com.Release(ref _textures[i].View);
            Com.Release(ref _textures[i].Texture);
            ReleaseVideoObjects(ref _textures[i]);
            ReleaseSurfaces(ref _textures[i]);
        }

        // Destroys the released swap chain now rather than when the old device goes, so that the window can
        // have a new one; then the old context may go once every renderer has left it.
        _context.FlushReleased();
        _context.Detach();
        _context = next;
        next.Attach();
        DeviceRecoveries++;
        PresentWasOccluded = false;
        _mipmapsToGenerateCount = 0;
        _dirtyVideoCount = 0;
        for (int i = 1; i < _textureCount; i++)
        {
            ref TextureEntry entry = ref _textures[i];
            if (!entry.Live || entry.IsExternal)
                continue; // A free identifier or externally owned surface re-imported on reset.
            if (entry.IsVideo)
            {
                CreateVideoObjects(ref entry); // Empty, until the next frame is written.
                continue;
            }
            CreateTextureObjects(entry.Width, entry.Height, entry.Format, entry.Mipmapped, out entry.Texture, out entry.View);
            entry.MipmapsStale = false; // The list was for the old device; the next update of each marks it again.
        }

        if (hadSwapChain && !_surfaceReleased)
            CreateSwapChain();
        _movedSinceFrame = true;
        ContentsLost?.Invoke();
    }

    /// <summary>
    /// Called after the renderer moved to a new device, when every texture's contents are undefined; the window sets it
    /// to report <see cref="Fuju.Platform.IWindowEvents.OnRendererReset"/>. It may be called from inside any member.
    /// </summary>
    internal Action? ContentsLost { get; set; }

    /// <summary>The bytes of all live textures' full-size levels.</summary>
    internal long TextureBytes { get; private set; }

    /// <summary>A device call reported the device removed or reset.</summary>
    private sealed class DeviceLostException(int hr, string what) : Exception(what)
    {
        public new int HResult { get; } = hr;

        public string What { get; } = what;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
