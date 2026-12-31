using System.Numerics;
using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Wgpu.Interop;
using static Fuju.Wgpu.Interop.WebGpu;

namespace Fuju.Wgpu;

/// <summary>
/// The wgpu implementation of <see cref="IRenderer"/>: Vulkan, with wgpu's GL back end where Vulkan cannot present.
/// </summary>
/// <remarks>
/// <para>
/// A renderer either draws into a window surface that the platform layer gives it, or, when created with
/// <see cref="CreateOffscreen()"/>, only into offscreen targets through <see cref="RenderToPixels"/>. It produces the
/// same pixels as the Metal and Direct3D renderers: <c>shaders/wgsl/Fuju.wgsl</c> is a port of the Metal shaders. It
/// depends on wgpu only, not on the Linux window systems, so that it can serve Android as well.
/// </para>
/// <para>
/// Each frame copies the scene's arrays (quads, sprites, shadows, underlines, colour sprites, layer composites, paths and
/// the clip table) into buffers (or data textures, on devices whose vertex stage has no storage buffers) with
/// <c>wgpuQueueWriteBuffer</c> (of a patched frame, only what changed; <see cref="Scene.GetChanges"/>), which copies the bytes at once and applies them in queue order, so a frame never waits
/// for the previous one to finish reading. The arrays grow to the next power of two when a scene needs more and are
/// reused otherwise, and the bind groups that refer to them are created only when they grow. The values of each pass
/// (and of each composite and blur pass) take one slot of a per-frame uniform buffer, reached with dynamic offsets and
/// written once before the frame is submitted. After warm-up a frame allocates no managed memory. Each texture carries
/// its own bind group, made when the texture is created.
/// </para>
/// <para>
/// Texture updates go through <c>wgpuQueueWriteTexture</c>, which copies the pixels when called and applies them in
/// queue order: frames submitted earlier still see the old contents, every later frame sees the new ones. The smaller
/// levels of a mipmapped texture are regenerated at the start of the next frame, one render pass per level with the
/// downsampling shader (wgpu has no built-in mipmap generation).
/// </para>
/// <para>
/// A scene without layers is drawn in one render pass. With layers, each layer is drawn first, from the last to the
/// first, into a pooled texture covering its content, and then composited into its parent by its
/// <see cref="LayerComposite"/>. A composite that blurs its backdrop ends the pass it is drawn in, blurs the region it
/// needs from that pass's target (downsampled first for large blurs), and resumes the pass. A surface's images are not
/// assumed to be readable, so a scene whose top level blurs a backdrop is drawn into an intermediate texture and copied
/// to the surface. Offscreen targets are sized in steps of 64 pixels and released after some frames without use.
/// </para>
/// <para>
/// A scene with paths first fills their coverage, and paints the pictures of its colour paths, into textures of the
/// renderer's, in passes of their own before the frame's (<c>WgpuRenderer.Paths.cs</c>); the path batches then read them
/// in the scene's order.
/// </para>
/// <para>All members must be called on the UI thread.</para>
/// </remarks>
public sealed unsafe partial class WgpuRenderer : IRenderer
{
    /// <summary>Strides of the instance arrays; equal to the C# struct sizes and the WGSL struct sizes.</summary>
    internal const int QuadStride = 96;
    internal const int MonoSpriteStride = 64;
    internal const int ShadowStride = 112;
    internal const int UnderlineStride = 64;
    internal const int PolySpriteStride = 96;
    internal const int CompositeStride = 80;
    internal const int ClipStride = 128;

    /// <summary>The stride of a primitive kind's array.</summary>
    private static int Stride(int kind) => kind switch
    {
        (int)PrimitiveKind.Quad => QuadStride,
        (int)PrimitiveKind.MonoSprite => MonoSpriteStride,
        (int)PrimitiveKind.Shadow => ShadowStride,
        (int)PrimitiveKind.Underline => UnderlineStride,
        (int)PrimitiveKind.PolySprite => PolySpriteStride,
        (int)PrimitiveKind.Layer => CompositeStride,
        _ => PathStride,
    };

    /// <summary>Columns of the data textures; mirrors <c>texels_per_row</c> in Fuju.texels.wgsl.</summary>
    internal const int TexelsPerRow = 2048;

    /// <summary>The most taps of one blur pass; <c>max_blur_taps</c> in the shaders.</summary>
    internal const int MaxBlurTaps = 32;

    /// <summary>Smallest number of elements allocated for an instance array.</summary>
    private const int MinimumElements = 256;

    /// <summary>Smallest size of the per-frame uniform buffer.</summary>
    private const int MinimumUniformBytes = 16 << 10;

    /// <summary>Offscreen targets are sized up to a multiple of this, so that targets of similar sizes are reused.</summary>
    private const int TargetGranularity = 64;

    /// <summary>Frames an offscreen target may go unused before it is released.</summary>
    private const uint TargetIdleFrames = 120;

    /// <summary>The format of offscreen targets: the read-back order (RGBA), non-sRGB like every target.</summary>
    internal const WGPUTextureFormat OffscreenFormat = WGPUTextureFormat.RGBA8Unorm;

    /// <summary>The format of the pooled layer, blur and intermediate targets, whatever the surface's format.</summary>
    internal const WGPUTextureFormat LayerFormat = WGPUTextureFormat.RGBA8Unorm;

    // The window's last frame, which a partial frame draws over (a surface's images do not keep theirs), and the one
    // RenderKeptToPixels keeps for tests.
    private KeptFrame _frame;
    private KeptFrame _keptOffscreen;

    /// <summary>A frame kept across frames: a readable target of a size, and whether it holds the last frame drawn at it.</summary>
    private struct KeptFrame
    {
        public WGPUTexture Texture;
        public WGPUTextureView View;
        public WGPUBindGroup Group;
        public PixelSize Size;
        public bool Valid;
        public long Frame; // The number of the frame it holds (see FrameDamage); zero when not known.
    }

    private readonly WgpuContext _context;
    private readonly bool _ownsContext;
    private readonly bool _isWindowRenderer;
    private WGPUSurface _surface;
    private WGPUTextureFormat _surfaceFormat;
    private WGPUPresentMode _presentMode;
    private WGPUCompositeAlphaMode _alphaMode;
    private bool _wantsTransparent;
    private uint _offeredAlphaModes; // A bit per WGPUCompositeAlphaMode the surface offers.
    private bool _configured;
    private PixelSize _size;

    private readonly InstanceArray[] _arrays = new InstanceArray[WgpuContext.KindCount];
    private InstanceArray _clips;
    private readonly WGPUBindGroup[] _kindGroups = new WGPUBindGroup[WgpuContext.KindCount];
    private WGPUBindGroup _blurGroup;
    private WGPUBindGroup _effectGroup;

    private WGPUBuffer _uniformBuffer;
    private nuint _uniformCapacity;
    private byte* _uniformStaging;
    private nuint _uniformUsed;

    private TextureEntry[] _textures = new TextureEntry[16];
    private int _textureCount = 1; // Entry zero is never used: TextureId zero is invalid.
    private int[] _freeTextureIds = new int[16];
    private int _freeTextureIdCount;
    private int[] _dirtyMips = new int[8];
    private int _dirtyMipCount;

    private WGPUTexture _offscreenTarget;
    private WGPUTextureView _offscreenView;
    private WGPUBindGroup _offscreenGroup;
    private WGPUBuffer _readback;
    private PixelSize _offscreenSize;
    private uint _readbackRowBytes;
    private bool _disposed;

    // Offscreen targets of layers and blurs, and per-layer state of the frame being encoded.
    private PooledTarget[] _targets = new PooledTarget[8];
    private int _targetCount;
    private uint _frameNumber;
    private PxRect[] _layerRects = new PxRect[4];
    private int[] _layerTargets = new int[4];
    private WGPUTexture _dummyTexture;
    private WGPUTextureView _dummyView;
    private WGPUBindGroup _dummyGroup;
    private WGPUBindGroup _dummyCompositeGroup;
    private uint _dummyCompositeCoverageGeneration;

    /// <summary>One of the scene's arrays on the GPU: a storage buffer, or a data texture and its view.</summary>
    private struct InstanceArray
    {
        public WGPUBuffer Buffer;
        public WGPUTexture Texture;
        public WGPUTextureView View;
        public int Capacity;
        public long Version; // The Scene.Version whose array it holds; zero for none.
    }

    private struct TextureEntry
    {
        public WGPUTexture Texture;
        public WGPUTextureView View;
        public WGPUBindGroup Group;
        public int Width;
        public int Height;
        public TextureFormat Format;
        public WGPUTextureFormat WgpuFormat;

        /// <summary>One view per level, the render targets of mipmap generation; null without mipmaps.</summary>
        public WGPUTextureView[]? LevelViews;

        /// <summary>One bind group per level, the sources of mipmap generation; null without mipmaps.</summary>
        public WGPUBindGroup[]? LevelGroups;

        public bool MipsDirty;

        /// <summary>A video texture's planes and their bind group of the conversion pass; null for other textures.</summary>
        public WGPUTexture LumaTexture;
        public WGPUTextureView LumaView;
        public WGPUTexture ChromaTexture;
        public WGPUTextureView ChromaView;
        public WGPUBindGroup VideoGroup;

        /// <summary>A video texture's conversion matrix (VideoColorimetry.ToRgbMatrix); null for other textures.</summary>
        public float[]? VideoMatrix;

        /// <summary>How a video texture's frames are written: NV12 planes, or YUY2 pairs in <see cref="LumaTexture"/>.</summary>
        public VideoPixelFormat VideoFormat;

        public bool VideoDirty;

        /// <summary>Whether the texture shows an external surface, copied into it (WgpuRenderer.DmaBuf.cs).</summary>
        public bool IsExternal;
    }

    private struct PooledTarget
    {
        public WGPUTexture Texture;
        public WGPUTextureView View;
        public WGPUBindGroup Group;
        public WGPUBindGroup CompositeGroup;
        public uint CompositeCoverageGeneration;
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
            int left = Math.Max(X, other.X), top = Math.Max(Y, other.Y);
            int right = Math.Min(X + Width, other.X + other.Width), bottom = Math.Min(Y + Height, other.Y + other.Height);
            return right > left && bottom > top ? new PxRect(left, top, right - left, bottom - top) : default;
        }

        public PxRect Inflate(int amount) => new(X - amount, Y - amount, Width + 2 * amount, Height + 2 * amount);
    }

    /// <summary>Matches <c>struct Uniforms</c> in the shaders.</summary>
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

    /// <summary>Matches <c>struct CompositeUniforms</c> in the shaders.</summary>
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

    /// <summary>Matches <c>struct BlurUniforms</c> in the shaders.</summary>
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

    private WgpuRenderer(WgpuContext context, bool ownsContext, WGPUSurface surface, PixelSize size, WGPUPresentMode presentMode, bool forWindow = false)
    {
        _context = context;
        _ownsContext = ownsContext;
        _isWindowRenderer = forWindow || !surface.IsNull;
        _surface = surface;
        _size = size;
        _presentMode = presentMode;
        _generation = context.Generation;

        for (int kind = 0; kind < WgpuContext.KindCount; kind++)
            Grow(ref _arrays[kind], MinimumElements, Stride(kind));
        Grow(ref _clips, MinimumElements, ClipStride);
        EnsureUniformCapacity(MinimumUniformBytes);
        CreateBindGroups(allKinds: true, grownKinds: 0);
        context.ThrowIfFailed("creating the renderer's buffers");

        if (!surface.IsNull)
            ChooseSurfaceFormat();
    }

    /// <summary>
    /// Creates a renderer that draws into <paramref name="surface"/>, which it then owns, with
    /// <paramref name="size"/> device pixels. The platform layer resizes it with <see cref="Resize"/>.
    /// </summary>
    /// <param name="context">The device to draw with.</param>
    /// <param name="surface">The window's surface.</param>
    /// <param name="size">Its size in device pixels.</param>
    /// <param name="presentMode">The present mode, if the surface supports it (FIFO otherwise).</param>
    /// <param name="transparent">
    /// Whether the window system composites the surface with its alpha (popups, transparent windows): the surface is
    /// configured with premultiplied alpha where it offers it, else it stays opaque. See <see cref="SetTransparent"/>.
    /// </param>
    internal static WgpuRenderer ForSurface(WgpuContext context, WGPUSurface surface, PixelSize size, WGPUPresentMode presentMode, bool transparent = false)
    {
        if (surface.IsNull)
            throw new ArgumentException("A surface is required.", nameof(surface));
        WgpuRenderer renderer = new(context, false, surface, size, presentMode);
        if (transparent)
            renderer.SetTransparent(true);
        return renderer;
    }

    /// <summary>
    /// Creates a renderer for a window whose surface comes later, through <see cref="AttachSurface"/> (an Android
    /// popup's view gets its surface after it is laid out). Until then <see cref="Render(Scene, Color)"/> draws nothing.
    /// </summary>
    internal static WgpuRenderer ForPendingSurface(WgpuContext context, PixelSize size, WGPUPresentMode presentMode, bool transparent = false)
    {
        WgpuRenderer renderer = new(context, false, default, size, presentMode, forWindow: true);
        renderer.SetTransparent(transparent);
        return renderer;
    }

    /// <summary>
    /// Makes the window system composite the surface with its alpha (premultiplied, as every Fuju target is), or
    /// opaquely. A surface that offers no premultiplied composition stays opaque; <see cref="IsTransparent"/> says which.
    /// </summary>
    internal void SetTransparent(bool transparent)
    {
        ThrowIfDisposed();
        _wantsTransparent = transparent;
        if (_surface.IsNull)
            return;
        WGPUCompositeAlphaMode mode = ChooseAlphaMode();
        if (mode == _alphaMode)
            return;
        _alphaMode = mode;
        if (_configured)
            Configure();
    }

    /// <summary>Whether the surface is composited with its alpha (premultiplied).</summary>
    internal bool IsTransparent => _alphaMode == WGPUCompositeAlphaMode.Premultiplied;

    private bool Offers(WGPUCompositeAlphaMode mode) => (_offeredAlphaModes & (1u << (int)mode)) != 0;

    private WGPUCompositeAlphaMode ChooseAlphaMode() =>
        _wantsTransparent && Offers(WGPUCompositeAlphaMode.Premultiplied) ? WGPUCompositeAlphaMode.Premultiplied
        : Offers(WGPUCompositeAlphaMode.Opaque) ? WGPUCompositeAlphaMode.Opaque
        : WGPUCompositeAlphaMode.Auto;

    /// <summary>
    /// Creates a renderer without a surface, on a device of its own process-wide headless context (Vulkan, else GL).
    /// Only <see cref="RenderToPixels"/> draws anything; <see cref="Render(Scene, Color)"/> throws. Useful for tests and for
    /// rendering images.
    /// </summary>
    public static WgpuRenderer CreateOffscreen() => new(WgpuContext.Headless, false, default, default, WGPUPresentMode.Fifo);

    /// <summary>Creates an offscreen renderer on a given context, for tests.</summary>
    internal static WgpuRenderer CreateOffscreen(WgpuContext context) => new(context, false, default, default, WGPUPresentMode.Fifo);

    /// <inheritdoc />
    /// <remarks>The device's <c>maxTextureDimension2D</c>.</remarks>
    public int MaxTextureSize => _context.MaxTextureSize;

    /// <inheritdoc />
    public bool SupportsMipmaps => true;

    /// <inheritdoc />
    public bool SupportsEffect(EffectShader shader)
    {
        ArgumentNullException.ThrowIfNull(shader);
        return !_disposed && _context.TryPrepareEffect(shader);
    }

    /// <summary>The context this renderer draws with.</summary>
    internal WgpuContext Context => _context;

    /// <summary>The surface size last passed to <see cref="Resize"/>, in device pixels.</summary>
    internal PixelSize Size => _size;

    /// <summary>The format the surface is configured with; Undefined for an offscreen renderer.</summary>
    internal WGPUTextureFormat SurfaceFormat => _surfaceFormat;

    /// <summary>The present mode the surface is configured with.</summary>
    internal WGPUPresentMode PresentMode => _presentMode;

    /// <summary>The capacity, in elements, of the quad array, for tests of growth and reuse.</summary>
    internal int QuadCapacity => _arrays[(int)PrimitiveKind.Quad].Capacity;

    /// <summary>The quad buffer (or data texture) itself, for tests of reuse.</summary>
    internal nint QuadArrayHandle
    {
        get
        {
            ref InstanceArray quads = ref _arrays[(int)PrimitiveKind.Quad];
            return quads.Buffer.IsNull ? quads.Texture.Handle : quads.Buffer.Handle;
        }
    }

    /// <summary>The number of pooled offscreen targets, for tests.</summary>
    internal int PooledTargetCount => _targetCount;

    /// <summary>
    /// For tests: makes <see cref="RenderToPixels"/> treat its target as unreadable, as a surface's image is, so that a
    /// scene whose top level blurs a backdrop takes the path of <see cref="Render(Scene, Color)"/>: an intermediate texture copied to
    /// the target.
    /// </summary>
    internal bool TreatOffscreenTargetAsUnreadable { get; set; }

    /// <summary>How many frames <see cref="Render(Scene, Color)"/> skipped because the surface had no image to give.</summary>
    internal int SkippedFrames { get; private set; }

    /// <summary>How many images <see cref="Render(Scene, Color)"/> has presented; the platform layer compares it around a frame.</summary>
    internal long Presents { get; private set; }

    /// <inheritdoc />
    /// <remarks>Reconfigures the surface. A size with no area is remembered; nothing is drawn while it lasts.</remarks>
    public void Resize(PixelSize size)
    {
        ThrowIfDisposed();
        if (size.Width < 0 || size.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        if (size == _size && (_configured || _surface.IsNull))
            return;
        _size = size;
        if (!_surface.IsNull)
            Configure();
    }

    /// <inheritdoc />
    /// <remarks>
    /// Does nothing while the surface has no area. Acquires the surface's next image (reconfiguring the surface once
    /// when wgpu reports it outdated or lost), draws and presents. A frame for which the surface gives no image (a
    /// timeout) is skipped.
    /// </remarks>
    public void Render(Scene scene, Color clear) => Present(scene, clear, default, 0);

    /// <inheritdoc />
    /// <remarks>
    /// Draws only inside the damage, in the frame the renderer keeps (each rectangle confined by a scissor rectangle, in
    /// the coordinates of a whole frame, so that the pixels are exactly those of one), then copies the kept frame to the
    /// surface's image. Draws everything if no frame is kept at the surface's size. An empty region does nothing.
    /// </remarks>
    public void Render(Scene scene, Color clear, FrameDamage damage)
    {
        if (damage.Frame != 0 && damage.Frame == _frame.Frame)
            return; // The window shows this frame already.
        if (_frame.Frame > 0 && damage.TryGetSince(_frame.Frame, out ReadOnlySpan<PixelRect> rects) && !rects.IsEmpty)
            Present(scene, clear, rects, damage.Frame);
        else
            Present(scene, clear, default, damage.Frame);
    }

    /// <summary>The number of frames drawn only inside their damage, for tests.</summary>
    internal int PartialFrames { get; private set; }

    private void Present(Scene scene, Color clear, ReadOnlySpan<PixelRect> damage, long frame)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ThrowIfDisposed();
        if (!_isWindowRenderer)
            throw new InvalidOperationException("This renderer has no surface; use RenderToPixels.");
        if (_surface.IsNull)
            return; // The window is gone.
        EnsureDevice();
        if (TakeMoved())
            return; // The textures came back empty: the reset asks the core for a frame that writes them again.
        _context.ThrowIfFailed("drawing a frame");
        if (_size.Width <= 0 || _size.Height <= 0)
            return;
        if (!_configured)
            Configure();

        WGPUSurfaceTexture surfaceTexture = default;
        wgpuSurfaceGetCurrentTexture(_surface, &surfaceTexture);
        if (surfaceTexture.Status is WGPUSurfaceGetCurrentTextureStatus.Outdated or WGPUSurfaceGetCurrentTextureStatus.Lost)
        {
            if (!surfaceTexture.Texture.IsNull)
                wgpuTextureRelease(surfaceTexture.Texture);
            Configure();
            surfaceTexture = default;
            wgpuSurfaceGetCurrentTexture(_surface, &surfaceTexture);
        }
        if (surfaceTexture.Status is not (WGPUSurfaceGetCurrentTextureStatus.SuccessOptimal or WGPUSurfaceGetCurrentTextureStatus.SuccessSuboptimal))
        {
            if (!surfaceTexture.Texture.IsNull)
                wgpuTextureRelease(surfaceTexture.Texture);
            if (_context.IsLost)
            {
                EnsureDevice(); // Lost while acquiring: the frame is dropped and the reset reported.
                _movedSinceFrame = false;
                return;
            }

            _context.ThrowIfFailed("acquiring the surface's image");
            if (surfaceTexture.Status == WGPUSurfaceGetCurrentTextureStatus.Error)
                throw new InvalidOperationException("The window's surface reported an error and gave no image to draw into.");
            SkippedFrames++;
            return; // The kept frame keeps the number of the frame it holds: the next draws all that changed since.
        }

        WGPUTextureView view = wgpuTextureCreateView(surfaceTexture.Texture, null);
        try
        {
            // Drawn into the kept frame, which the shaders can read (a backdrop blur at the top level) and which keeps
            // what a partial frame does not draw; then copied to the image.
            DrawFrame(ref _frame, _size, scene, clear, damage, default, view);
            _frame.Frame = _frame.Valid ? frame : 0;
            wgpuSurfacePresent(_surface);
            Presents++;
        }
        finally
        {
            wgpuTextureViewRelease(view);
            wgpuTextureRelease(surfaceTexture.Texture);
        }
        if (surfaceTexture.Status == WGPUSurfaceGetCurrentTextureStatus.SuccessSuboptimal)
            Configure();
        if (_context.IsLost)
        {
            EnsureDevice(); // Lost while drawing: the frame is dropped and the reset reported.
            _movedSinceFrame = false;
            return;
        }

        _context.ThrowIfFailed("drawing a frame");
    }

    /// <summary>
    /// Draws a frame into a kept frame (whole, or with <paramref name="damage"/> only those rectangles if it holds the
    /// last frame at this size) and copies it to <paramref name="present"/> or to the read-back buffer. Creates the kept
    /// frame at the size if needed.
    /// </summary>
    private void DrawFrame(ref KeptFrame kept, PixelSize size, Scene scene, Color clear, ReadOnlySpan<PixelRect> damage, ReadbackCopy copy, WGPUTextureView present)
    {
        EnsureKept(ref kept, size);
        bool partial = kept.Valid && !damage.IsEmpty;
        kept.Valid = false;
        if (copy.Source != null)
            copy.Source->Texture = kept.Texture;
        DrawScene(kept.View, LayerFormat, kept.Group, size, scene, clear, copy, partial ? damage : default, present, kept.Group);
        kept.Valid = !_context.IsLost;
        if (partial)
            PartialFrames++;
    }

    private void EnsureKept(ref KeptFrame kept, PixelSize size)
    {
        if (!kept.Texture.IsNull && kept.Size == size)
            return;
        ReleaseKept(ref kept);
        WGPUTextureDescriptor descriptor = default;
        descriptor.Usage = WGPUTextureUsage.RenderAttachment | WGPUTextureUsage.CopySrc | WGPUTextureUsage.TextureBinding;
        descriptor.Dimension = WGPUTextureDimension.D2;
        descriptor.Size = new WGPUExtent3D { Width = (uint)size.Width, Height = (uint)size.Height, DepthOrArrayLayers = 1 };
        descriptor.Format = LayerFormat;
        descriptor.MipLevelCount = 1;
        descriptor.SampleCount = 1;
        kept.Texture = wgpuDeviceCreateTexture(_context.Device, &descriptor);
        kept.View = wgpuTextureCreateView(kept.Texture, null);
        kept.Group = CreateTextureGroup(kept.View);
        kept.Size = size;
        kept.Valid = false;
        _context.ThrowIfFailed("creating the kept frame");
    }

    private static void ReleaseKept(ref KeptFrame kept)
    {
        ReleaseGroup(ref kept.Group);
        if (!kept.View.IsNull)
            wgpuTextureViewRelease(kept.View);
        if (!kept.Texture.IsNull)
            wgpuTextureRelease(kept.Texture);
        kept = default;
    }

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
        EnsureDevice();
        _context.ThrowIfFailed("rendering offscreen");
        EnsureOffscreenTarget(size); // For its read-back buffer.
        WGPUTexelCopyTextureInfo source = default;
        source.Aspect = WGPUTextureAspect.All;
        WGPUTexelCopyBufferInfo destination = default;
        destination.Buffer = _readback;
        destination.Layout.BytesPerRow = _readbackRowBytes;
        destination.Layout.RowsPerImage = (uint)size.Height;
        WGPUExtent3D extent = new() { Width = (uint)size.Width, Height = (uint)size.Height, DepthOrArrayLayers = 1 };
        ReadbackCopy copy = new() { Source = &source, Destination = &destination, Extent = &extent };
        DrawFrame(ref _keptOffscreen, size, scene, clear, damage, copy, default);
        ReadBack(size, rgba);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Uses the same pipelines as <see cref="Render(Scene, Color)"/> on an RGBA8Unorm target, copies it to a buffer and maps it. The
    /// values are the target's contents, so alpha is premultiplied. The target is also readable by the shaders, so a
    /// backdrop blur at the top level reads it directly. Waits for the GPU to finish.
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
        EnsureDevice();
        _context.ThrowIfFailed("rendering offscreen");

        EnsureOffscreenTarget(size);
        WGPUTexelCopyTextureInfo source = default;
        source.Texture = _offscreenTarget;
        source.Aspect = WGPUTextureAspect.All;
        WGPUTexelCopyBufferInfo destination = default;
        destination.Buffer = _readback;
        destination.Layout.BytesPerRow = _readbackRowBytes;
        destination.Layout.RowsPerImage = (uint)size.Height;
        WGPUExtent3D extent = new() { Width = (uint)size.Width, Height = (uint)size.Height, DepthOrArrayLayers = 1 };
        ReadbackCopy copy = new() { Source = &source, Destination = &destination, Extent = &extent };
        DrawScene(_offscreenView, OffscreenFormat, TreatOffscreenTargetAsUnreadable ? default : _offscreenGroup, size, scene, clear, copy);
        ReadBack(size, rgba);
    }

    /// <summary>Maps the read-back buffer, once the copy into it has run, and copies its rows out.</summary>
    private void ReadBack(PixelSize size, Span<byte> rgba)
    {
        MapResult result = default;
        WGPUBufferMapCallbackInfo callback = default;
        callback.Mode = WGPUCallbackMode.AllowProcessEvents;
        callback.Callback = &OnMapped;
        callback.Userdata1 = &result;
        nuint mappedBytes = (nuint)_readbackRowBytes * (nuint)size.Height;
        wgpuBufferMapAsync(_readback, WGPUMapMode.Read, 0, mappedBytes, callback);
        while (Volatile.Read(ref result.Done) == 0)
        {
            wgpuDevicePoll(_context.Device, 1, null);
            wgpuInstanceProcessEvents(_context.Instance);
            if (_context.IsLost)
                break;
        }
        _context.ThrowIfFailed("reading the offscreen target back");
        if (result.Status != WGPUMapAsyncStatus.Success)
            throw new InvalidOperationException("Mapping the read-back buffer failed (status " + ((uint)result.Status).ToString() + ").");

        try
        {
            byte* mapped = (byte*)wgpuBufferGetConstMappedRange(_readback, 0, mappedBytes);
            int rowBytes = size.Width * 4;
            for (int y = 0; y < size.Height; y++)
                new ReadOnlySpan<byte>(mapped + (nuint)y * _readbackRowBytes, rowBytes).CopyTo(rgba.Slice(y * rowBytes, rowBytes));
        }
        finally
        {
            wgpuBufferUnmap(_readback);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// <see cref="TextureFormat.Alpha8"/> is <c>R8Unorm</c>; <see cref="TextureFormat.Rgba8"/> and
    /// <see cref="TextureFormat.Rgba8Premultiplied"/> are <c>RGBA8Unorm</c>. Their contents are written only through
    /// <see cref="UpdateTexture"/>.
    /// </remarks>
    public TextureId CreateTexture(PixelSize size, TextureFormat format) => CreateTexture(size, format, mipmapped: false);

    /// <inheritdoc />
    /// <remarks>
    /// A mipmapped texture can also be a render target: its smaller levels are generated on the GPU with the
    /// downsampling shader, a 2 x 2 box filter per level, at the start of the first frame after its updates.
    /// </remarks>
    public TextureId CreateTexture(PixelSize size, TextureFormat format, bool mipmapped)
    {
        ThrowIfDisposed();
        EnsureDevice();
        if (size.Width <= 0 || size.Height <= 0 || size.Width > MaxTextureSize || size.Height > MaxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(size), "Texture dimensions must be between 1 and MaxTextureSize.");
        WGPUTextureFormat wgpuFormat = format switch
        {
            TextureFormat.Alpha8 => WGPUTextureFormat.R8Unorm,
            TextureFormat.Rgba8 or TextureFormat.Rgba8Premultiplied => WGPUTextureFormat.RGBA8Unorm,
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };

        TextureEntry entry = new()
        {
            Width = size.Width,
            Height = size.Height,
            Format = format,
            WgpuFormat = wgpuFormat,
        };
        CreateTextureObjects(ref entry, mipmapped);
        _context.ThrowIfFailed("creating a texture");

        return AddTexture(in entry);
    }

    /// <summary>Keeps a texture's entry under a free identifier.</summary>
    private TextureId AddTexture(in TextureEntry entry)
    {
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

        _textures[id] = entry;
        return new TextureId((uint)id);
    }

    /// <summary>Makes a texture's objects on the current device: the texture, its view and bind group, and its levels'.</summary>
    private void CreateTextureObjects(ref TextureEntry entry, bool mipmapped)
    {
        var size = new PixelSize(entry.Width, entry.Height);
        WGPUTextureFormat wgpuFormat = entry.WgpuFormat;
        int levels = mipmapped ? 32 - System.Numerics.BitOperations.LeadingZeroCount((uint)Math.Max(size.Width, size.Height)) : 1;
        WGPUTextureDescriptor descriptor = default;
        descriptor.Usage = WGPUTextureUsage.TextureBinding | WGPUTextureUsage.CopyDst | (mipmapped ? WGPUTextureUsage.RenderAttachment : 0);
        descriptor.Dimension = WGPUTextureDimension.D2;
        descriptor.Size = new WGPUExtent3D { Width = (uint)size.Width, Height = (uint)size.Height, DepthOrArrayLayers = 1 };
        descriptor.Format = wgpuFormat;
        descriptor.MipLevelCount = (uint)levels;
        descriptor.SampleCount = 1;
        WGPUTexture texture = wgpuDeviceCreateTexture(_context.Device, &descriptor);
        WGPUTextureView view = wgpuTextureCreateView(texture, null);
        entry.Texture = texture;
        entry.View = view;
        entry.Group = CreateTextureGroup(view);
        entry.MipsDirty = false;

        if (mipmapped)
        {
            entry.LevelViews = new WGPUTextureView[levels];
            entry.LevelGroups = new WGPUBindGroup[levels];
            for (int level = 0; level < levels; level++)
            {
                WGPUTextureViewDescriptor levelView = default;
                levelView.Format = wgpuFormat;
                levelView.Dimension = WGPUTextureViewDimension.D2;
                levelView.BaseMipLevel = (uint)level;
                levelView.MipLevelCount = 1;
                levelView.BaseArrayLayer = 0;
                levelView.ArrayLayerCount = 1;
                levelView.Aspect = WGPUTextureAspect.All;
                entry.LevelViews[level] = wgpuTextureCreateView(texture, &levelView);
                entry.LevelGroups[level] = CreateTextureGroup(entry.LevelViews[level]);
            }
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// The pixels are copied before this method returns. The GPU applies the update after every frame already
    /// submitted and before every frame submitted later, so an update can never race with a frame in flight. The smaller
    /// levels of a mipmapped texture follow at the start of the next frame.
    /// </remarks>
    public void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels)
    {
        ThrowIfDisposed();
        EnsureDevice();
        ref TextureEntry entry = ref GetTexture(texture);
        if (x < 0 || y < 0 || width < 0 || height < 0 || x + width > entry.Width || y + height > entry.Height)
            throw new ArgumentOutOfRangeException(nameof(width), "The rectangle does not lie inside the texture.");
        if (width == 0 || height == 0)
            return;

        int bytesPerPixel = entry.Format == TextureFormat.Alpha8 ? 1 : 4;
        int rowBytes = width * bytesPerPixel;
        if (pixels.Length < (long)rowBytes * height)
            throw new ArgumentException("The pixel data is smaller than width * height texels.", nameof(pixels));

        WGPUTexelCopyTextureInfo destination = default;
        destination.Texture = entry.Texture;
        destination.Origin = new WGPUOrigin3D { X = (uint)x, Y = (uint)y };
        destination.Aspect = WGPUTextureAspect.All;
        WGPUTexelCopyBufferLayout layout = new() { BytesPerRow = (uint)rowBytes, RowsPerImage = (uint)height };
        WGPUExtent3D extent = new() { Width = (uint)width, Height = (uint)height, DepthOrArrayLayers = 1 };
        fixed (byte* data = pixels)
            wgpuQueueWriteTexture(_context.Queue, &destination, data, (nuint)rowBytes * (nuint)height, &layout, &extent);
        _context.ThrowIfFailed("updating a texture");

        if (entry.LevelViews is not null && !entry.MipsDirty)
        {
            entry.MipsDirty = true;
            if (_dirtyMipCount == _dirtyMips.Length)
                Array.Resize(ref _dirtyMips, _dirtyMips.Length * 2);
            _dirtyMips[_dirtyMipCount++] = (int)texture.Value;
        }
    }

    /// <inheritdoc />
    /// <remarks>wgpu keeps the texture alive until the GPU no longer needs it.</remarks>
    public void DestroyTexture(TextureId texture)
    {
        ThrowIfDisposed();
        ref TextureEntry entry = ref GetTexture(texture);
        ReleaseImportedBuffers((int)texture.Value);
        ReleaseTexture(ref entry);

        if (_freeTextureIdCount == _freeTextureIds.Length)
            Array.Resize(ref _freeTextureIds, _freeTextureIds.Length * 2);
        _freeTextureIds[_freeTextureIdCount++] = (int)texture.Value;
    }

    /// <summary>
    /// Releases the surface ahead of the window it presents to. Called by the platform layer before it destroys the
    /// window; afterwards <see cref="Render(Scene, Color)"/> does nothing, and textures stay usable.
    /// </summary>
    internal void ReleaseSurface()
    {
        if (_surface.IsNull)
            return;
        if (_configured)
            wgpuSurfaceUnconfigure(_surface);
        _configured = false;
        wgpuSurfaceRelease(_surface);
        _surface = default;
    }

    /// <summary>
    /// Presents to a new surface for the same window, after <see cref="ReleaseSurface"/> (a Wayland window shown again
    /// after it was unmapped). The surface is configured at the current size; what it shows is drawn by the next frame,
    /// which the platform asks the core to paint in full.
    /// </summary>
    internal void AttachSurface(WGPUSurface surface)
    {
        ThrowIfDisposed();
        ReleaseSurface();
        _surface = surface;
        if (_surfaceFormat == WGPUTextureFormat.Undefined)
            ChooseSurfaceFormat(); // The first surface of a renderer made by ForPendingSurface.
        Configure();
    }

    /// <summary>Releases every wgpu object this renderer owns, including its surface.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        ReleaseSurface();
        ReleaseImportDevice(deviceLost: false);
        for (int kind = 0; kind < WgpuContext.KindCount; kind++)
        {
            ReleaseGroup(ref _kindGroups[kind]);
            ReleaseArray(ref _arrays[kind]);
        }
        ReleaseGroup(ref _blurGroup);
        ReleaseGroup(ref _effectGroup);
        ReleaseArray(ref _clips);
        ReleasePathObjects();
        if (!_uniformBuffer.IsNull)
            wgpuBufferRelease(_uniformBuffer);
        _uniformBuffer = default;
        NativeMemory.Free(_uniformStaging);
        _uniformStaging = null;
        for (int i = 1; i < _textureCount; i++)
            ReleaseTexture(ref _textures[i]);
        _textures = [];
        for (int i = 0; i < _targetCount; i++)
            ReleaseTarget(ref _targets[i]);
        _targetCount = 0;
        ReleaseGroup(ref _dummyCompositeGroup);
        _dummyCompositeCoverageGeneration = 0;
        ReleaseGroup(ref _dummyGroup);
        if (!_dummyView.IsNull)
            wgpuTextureViewRelease(_dummyView);
        if (!_dummyTexture.IsNull)
            wgpuTextureRelease(_dummyTexture);
        _dummyView = default;
        _dummyTexture = default;
        ReleaseOffscreenTarget();
        ReleaseKept(ref _frame);
        ReleaseKept(ref _keptOffscreen);
        if (_ownsContext)
            _context.Dispose();
    }

    /// <summary>Blocks until the GPU has finished everything submitted.</summary>
    private void WaitForGpu() => wgpuDevicePoll(_context.Device, 1, null);

    /// <summary>
    /// Releases what importing the system's buffers made for a texture (WgpuRenderer.HardwareBuffer.cs on Android,
    /// WgpuRenderer.DmaBuf.cs on Linux).
    /// </summary>
    partial void ReleaseImportedBuffers(int texture);

    /// <summary>Releases what importing the system's buffers made on the device.</summary>
    partial void ReleaseImportDevice(bool deviceLost);

    // ---- Drawing ----

    /// <summary>A copy of the target into the read-back buffer, encoded after the passes.</summary>
    private struct ReadbackCopy
    {
        public WGPUTexelCopyTextureInfo* Source;
        public WGPUTexelCopyBufferInfo* Destination;
        public WGPUExtent3D* Extent;
    }

    /// <summary>
    /// Uploads the scene and submits one command buffer that regenerates pending mipmaps and draws the scene into
    /// <paramref name="target"/>. <paramref name="targetGroup"/> is the target's bind group when the shaders can read
    /// it, and null otherwise (a surface's image).
    /// </summary>
    private void DrawScene(WGPUTextureView target, WGPUTextureFormat format, WGPUBindGroup targetGroup, PixelSize size, Scene scene, Color clear, ReadbackCopy copy,
        ReadOnlySpan<PixelRect> damage = default, WGPUTextureView present = default, WGPUBindGroup presentSource = default)
    {
        UploadScene(scene, size, damage);
        EnsureUniformCapacity(UniformBound(scene, damage.Length));
        _uniformUsed = 0;

        WGPUCommandEncoder encoder = wgpuDeviceCreateCommandEncoder(_context.Device, null);
        EncodeMipmaps(encoder);
        EncodeVideoConversions(encoder);
        EncodePaths(encoder, scene);
        EncodeScene(encoder, target, format, targetGroup, size, scene, clear, damage);
        if (!present.IsNull)
        {
            // The frame drawn, copied to the surface's image: the downsampling shader with scale one and one tap.
            BlurUniforms copyUniforms = default;
            copyUniforms.SourceScaleX = copyUniforms.SourceScaleY = 1;
            copyUniforms.InverseSourceWidth = 1f / size.Width;
            copyUniforms.InverseSourceHeight = 1f / size.Height;
            copyUniforms.TapCount = 1;
            EncodeFullscreen(encoder, present, _surfaceFormat, WgpuPipeline.Downsample, ref copyUniforms, presentSource);
        }

        // Every slot of this frame lands before the frame runs; frames submitted earlier have read theirs already.
        if (_uniformUsed > 0)
            wgpuQueueWriteBuffer(_context.Queue, _uniformBuffer, 0, _uniformStaging, _uniformUsed);
        if (copy.Source != null)
            wgpuCommandEncoderCopyTextureToBuffer(encoder, copy.Source, copy.Destination, copy.Extent);
        WGPUCommandBuffer commands = wgpuCommandEncoderFinish(encoder, null);
        wgpuQueueSubmit(_context.Queue, 1, &commands);
        wgpuCommandBufferRelease(commands);
        wgpuCommandEncoderRelease(encoder);
    }

    /// <summary>
    /// Encodes the scene: one pass over the target without layers; otherwise every layer into its own texture first,
    /// from the last to the first, then layer zero into the target (through an intermediate texture when layer zero
    /// blurs a backdrop and the target cannot be read).
    /// </summary>
    private void EncodeScene(WGPUCommandEncoder encoder, WGPUTextureView target, WGPUTextureFormat format, WGPUBindGroup targetGroup, PixelSize size, Scene scene, Color clear,
        ReadOnlySpan<PixelRect> damage)
    {
        ReadOnlySpan<LayerInfo> layers = scene.Layers;
        var surface = new PxRect(0, 0, size.Width, size.Height);
        WGPUColor clearColor = new() { R = clear.R * clear.A, G = clear.G * clear.A, B = clear.B * clear.A, A = clear.A };
        bool layered = layers.Length > 1;
        if (!layered && damage.IsEmpty)
        {
            EncodePass(encoder, target, format, targetGroup, surface, size.Width, size.Height, 0, scene.Batches.Length, clearColor, scene, layered: false);
            return;
        }

        _frameNumber++;
        if (layered)
            EncodeLayers(encoder, surface, scene);
        int batchStart = layered ? layers[0].BatchStart : 0;
        int batchCount = layered ? layers[0].BatchCount : scene.Batches.Length;

        if (!damage.IsEmpty)
        {
            EncodeDamage(encoder, target, format, targetGroup, surface, batchStart, batchCount, clearColor, damage, scene, layered);
        }
        else if (layers[0].HasBackdrop && targetGroup.IsNull)
        {
            int index = AcquireTarget(size.Width, size.Height);
            PooledTarget root = _targets[index];
            EncodePass(encoder, root.View, LayerFormat, root.Group, surface, root.Width, root.Height,
                batchStart, batchCount, clearColor, scene, layered: true);
            BlurUniforms copy = default;
            copy.SourceScaleX = copy.SourceScaleY = 1;
            copy.InverseSourceWidth = 1f / root.Width;
            copy.InverseSourceHeight = 1f / root.Height;
            copy.TapCount = 1;
            EncodeFullscreen(encoder, target, format, WgpuPipeline.Downsample, ref copy, root.Group);
        }
        else
        {
            EncodePass(encoder, target, format, targetGroup, surface, size.Width, size.Height,
                batchStart, batchCount, clearColor, scene, layered: true);
        }

        ReleaseTargets();
    }

    /// <summary>
    /// Encodes every layer but layer zero into a pooled texture of its own: each covers its content, within what its
    /// composite can show of it and within the texture of the layer it is composited into; from the last to the first.
    /// </summary>
    private void EncodeLayers(WGPUCommandEncoder encoder, PxRect surface, Scene scene)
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
            if (info.Composite >= 0 && info.Composite < composites.Length && (uint)info.Parent < (uint)l && !_layerRects[info.Parent].IsEmpty)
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

        for (int l = count - 1; l >= 1; l--)
        {
            PxRect rect = _layerRects[l];
            if (rect.IsEmpty)
                continue;
            int index = AcquireTarget(rect.Width, rect.Height);
            _layerTargets[l] = index;
            PooledTarget texture = _targets[index];
            EncodePass(encoder, texture.View, LayerFormat, texture.Group, rect, texture.Width, texture.Height,
                layers[l].BatchStart, layers[l].BatchCount, default, scene, layered: true);
        }
    }

    /// <summary>
    /// Encodes layer zero only inside the damage, in place, in one pass that keeps what the target holds: for each
    /// rectangle, a scissor rectangle, the clear colour filled without blending (the fill pipeline, whose colour is the
    /// first tap of its BlurUniforms), and every batch. A backdrop blur drawn in a rectangle reads only inside it (the core
    /// puts all a blur reads in the rectangle that draws it).
    /// </summary>
    private void EncodeDamage(WGPUCommandEncoder encoder, WGPUTextureView target, WGPUTextureFormat format, WGPUBindGroup targetGroup,
        PxRect surface, int batchStart, int batchCount, WGPUColor clear, ReadOnlySpan<PixelRect> damage, Scene scene, bool layered)
    {
        Uniforms uniforms = new()
        {
            ViewportWidth = surface.Width,
            ViewportHeight = surface.Height,
            ClipCount = (uint)scene.Clips.Length,
            TextContrast = scene.GlyphCorrection.Contrast,
            TextGamma = scene.GlyphCorrection.GammaRatios,
        };
        uint uniformOffset = PushUniforms(&uniforms, (uint)sizeof(Uniforms));
        BlurUniforms fill = default;
        fill.Taps[0] = (float)clear.R;
        fill.Taps[1] = (float)clear.G;
        fill.Taps[2] = (float)clear.B;
        fill.Taps[3] = (float)clear.A;
        uint fillOffset = PushUniforms(&fill, (uint)sizeof(BlurUniforms));
        WGPURenderPassEncoder pass = BeginPass(encoder, target, WGPULoadOp.Load, default);
        for (int i = 0; i < damage.Length; i++)
        {
            PxRect rect = new PxRect(damage[i].X, damage[i].Y, damage[i].Width, damage[i].Height).Intersect(surface);
            if (rect.IsEmpty)
                continue;
            SetScissor(pass, rect);
            wgpuRenderPassEncoderSetPipeline(pass, _context.GetPipeline(format, WgpuPipeline.Fill));
            wgpuRenderPassEncoderSetBindGroup(pass, 0, _blurGroup, 1, &fillOffset);
            wgpuRenderPassEncoderSetBindGroup(pass, 1, DummyGroup(), 0, null);
            wgpuRenderPassEncoderDraw(pass, 4, 1, 0, 0);
            if (batchCount > 0)
                pass = EncodeBatches(encoder, pass, target, format, targetGroup, surface, surface.Width, surface.Height, uniformOffset,
                    batchStart, batchCount, scene, layered, rect);
        }

        EndPass(pass);
    }

    private static void SetScissor(WGPURenderPassEncoder pass, PxRect rect) =>
        wgpuRenderPassEncoderSetScissorRect(pass, (uint)rect.X, (uint)rect.Y, (uint)rect.Width, (uint)rect.Height);

    /// <summary>
    /// Encodes the batches of one layer into a target that covers <paramref name="rect"/> of the window and is
    /// <paramref name="width"/> by <paramref name="height"/> texels.
    /// </summary>
    private void EncodePass(WGPUCommandEncoder encoder, WGPUTextureView target, WGPUTextureFormat format, WGPUBindGroup targetGroup,
        PxRect rect, int width, int height, int batchStart, int batchCount, WGPUColor clear, Scene scene, bool layered)
    {
        Uniforms uniforms = new()
        {
            ViewportWidth = width,
            ViewportHeight = height,
            ClipCount = (uint)scene.Clips.Length,
            TextContrast = scene.GlyphCorrection.Contrast,
            TextGamma = scene.GlyphCorrection.GammaRatios,
            OriginX = rect.X,
            OriginY = rect.Y,
        };
        uint uniformOffset = PushUniforms(&uniforms, (uint)sizeof(Uniforms));
        WGPURenderPassEncoder pass = BeginPass(encoder, target, WGPULoadOp.Clear, clear);
        pass = EncodeBatches(encoder, pass, target, format, targetGroup, rect, width, height, uniformOffset, batchStart, batchCount, scene, layered, default);
        EndPass(pass);
    }

    /// <summary>
    /// Encodes batches into an open pass, confined to <paramref name="scissor"/> if it is not empty. Returns the pass to
    /// continue with: a backdrop blur ends the pass and starts it again.
    /// </summary>
    private WGPURenderPassEncoder EncodeBatches(WGPUCommandEncoder encoder, WGPURenderPassEncoder pass, WGPUTextureView target, WGPUTextureFormat format,
        WGPUBindGroup targetGroup, PxRect rect, int width, int height, uint uniformOffset, int batchStart, int batchCount, Scene scene, bool layered, PxRect scissor)
    {
        ReadOnlySpan<Batch> batches = scene.Batches;
        int boundKind = -1;
        nint boundTexture = 0;
        for (int i = batchStart; i < batchStart + batchCount; i++)
        {
            Batch batch = batches[i];
            if (batch.Count <= 0)
                continue;

            WGPUBindGroup texture = default;
            switch (batch.Kind)
            {
                case PrimitiveKind.Quad:
                    CheckRange(batch, scene.Quads.Length);
                    break;

                case PrimitiveKind.MonoSprite:
                    CheckRange(batch, scene.MonoSprites.Length);
                    texture = LookUpTextureGroup(batch.Texture);
                    if (texture.IsNull)
                        continue; // The texture was destroyed; nothing sensible can be drawn.
                    break;

                case PrimitiveKind.Shadow:
                    CheckRange(batch, scene.Shadows.Length);
                    break;

                case PrimitiveKind.Underline:
                    CheckRange(batch, scene.Underlines.Length);
                    break;

                case PrimitiveKind.PolySprite:
                    CheckRange(batch, scene.PolySprites.Length);
                    texture = LookUpTextureGroup(batch.Texture);
                    if (texture.IsNull)
                        continue;
                    break;

                case PrimitiveKind.Path:
                    CheckRange(batch, scene.PathFills.Length);
                    texture = _pathCoverageGroup; // Made by EncodePaths for every scene with a path.
                    if (texture.IsNull)
                        continue;
                    break;

                case PrimitiveKind.Layer:
                    CheckRange(batch, scene.LayerComposites.Length);
                    if (!layered)
                        continue; // A scene with one layer has no layer textures to composite.
                    for (int c = batch.Start; c < batch.Start + batch.Count; c++)
                        pass = EncodeComposite(encoder, pass, target, format, targetGroup, rect, width, height, uniformOffset, c, scene, scissor);
                    boundKind = -1; // The composite binds its own state, and may have started a new pass.
                    boundTexture = 0;
                    continue;

                default:
                    continue;
            }

            int kind = (int)batch.Kind;
            if (kind != boundKind)
            {
                wgpuRenderPassEncoderSetPipeline(pass, _context.GetPipeline(format, (WgpuPipeline)kind));
                wgpuRenderPassEncoderSetBindGroup(pass, 0, _kindGroups[kind], 1, &uniformOffset);
                boundKind = kind;
                boundTexture = 0;
            }
            if (!texture.IsNull && texture.Handle != boundTexture)
            {
                wgpuRenderPassEncoderSetBindGroup(pass, 1, texture, 0, null);
                boundTexture = texture.Handle;
            }
            wgpuRenderPassEncoderDraw(pass, 4, (uint)batch.Count, 0, (uint)batch.Start);
        }

        return pass;
    }

    /// <summary>
    /// Draws one layer composite into the pass's target. A backdrop blur ends the pass, blurs the region of the target
    /// it reads into a texture, and starts the pass again over what was drawn; the pass to continue with is returned.
    /// </summary>
    private WGPURenderPassEncoder EncodeComposite(WGPUCommandEncoder encoder, WGPURenderPassEncoder pass, WGPUTextureView target, WGPUTextureFormat format,
        WGPUBindGroup targetGroup, PxRect rect, int width, int height, uint uniformOffset, int index, Scene scene, PxRect scissor)
    {
        ref readonly LayerComposite composite = ref scene.LayerComposites[index];
        int source = (int)composite.Source;
        int layerTarget = source > 0 && source < scene.Layers.Length && source < _layerTargets.Length ? _layerTargets[source] : -1;
        PxRect content = layerTarget >= 0 ? _layerRects[source] : default;
        bool hasEffect = composite.Effect != 0 && composite.Effect <= (uint)scene.LayerEffects.Length;
        if (!hasEffect)
        {
            if (content.IsEmpty)
                return pass;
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
            DrawComposite(pass, format, uniformOffset, index, layerTarget, -1, ref simple, scene);
            return pass;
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
                return EncodeCompositeFallback(encoder, pass, target, format, targetGroup, rect, width, height,
                    uniformOffset, index, composite, clip.Bounds, layerTarget, content, scene, scissor);
            }
        }

        PxRect region = PxRect.Cover(composite.Bounds).Inflate(1)
            .Intersect(rect)
            .Intersect(PxRect.Cover(clip.Bounds));
        if (region.IsEmpty)
            return pass;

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
            EndPass(pass);
            if (hasDirectBackdropRead && !targetGroup.IsNull)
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
                    EncodeFullscreen(encoder, _targets[backdropCopy].View, LayerFormat, WgpuPipeline.Downsample, ref copy, targetGroup);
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
                EncodeEffectBlurPass(encoder, targetGroup, rect, width, height, region, composite.Bounds,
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
                if (!_context.TryGetEffectPipeline(p.Shader!, LayerFormat, blend: false, out WGPURenderPipeline interPipe))
                    continue;

                var quadRect = new Rect(extent.X, extent.Y, vw * divisor, vh * divisor);
                PooledTarget dst = _targets[outTarget];
                EffectUniforms uniforms = BuildEffectUniforms(
                    in p, in effect, in composite, 0, clips.Length,
                    extent.X, extent.Y, dst.Width, dst.Height, divisor, isFinal: false,
                    quadRect, layerTarget, content, backdropCopy, backdropCopyRect,
                    passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH, passMode, scene,
                    out WGPUBindGroup tex0Group, out WGPUBindGroup tex1Group);
                uint effectOffset = PushUniforms(&uniforms, (uint)sizeof(EffectUniforms));

                WGPURenderPassEncoder subPass = BeginPass(encoder, dst.View, WGPULoadOp.Clear, default);
                wgpuRenderPassEncoderSetPipeline(subPass, interPipe);
                wgpuRenderPassEncoderSetBindGroup(subPass, 0, _effectGroup, 1, &effectOffset);
                wgpuRenderPassEncoderSetBindGroup(subPass, 1, tex0Group, 0, null);
                wgpuRenderPassEncoderSetBindGroup(subPass, 2, tex1Group, 0, null);
                wgpuRenderPassEncoderDraw(subPass, 4, 1, 0, 0);
                EndPass(subPass);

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
            ResolveCompositeFinal(encoder, finalPass, layerTarget, content, backdropCopy, backdropCopyRect, region,
                passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH,
                out int frontTarget, out int backTarget, out CompositeUniforms values);

            if (needsOffscreen)
            {
                pass = BeginPass(encoder, target, WGPULoadOp.Load, default);
                if (!scissor.IsEmpty)
                    SetScissor(pass, scissor);
            }

            if (frontTarget < 0 && backTarget < 0)
                return pass;

            DrawComposite(pass, format, uniformOffset, index, frontTarget, backTarget, ref values, scene);
            return pass;
        }

        if (finalPass.Kind == SceneEffectPass.ShaderKind)
        {
            if (!_context.TryGetEffectPipeline(finalPass.Shader!, format, blend: !finalPass.ReplacesBackdrop, out WGPURenderPipeline finalPipe))
            {
                if (needsOffscreen)
                {
                    pass = BeginPass(encoder, target, WGPULoadOp.Load, default);
                    if (!scissor.IsEmpty)
                        SetScissor(pass, scissor);
                }
                return pass;
            }

            EffectUniforms uniforms = BuildEffectUniforms(
                in finalPass, in effect, in composite, clip.NeedsShape ? clipIndex : 0u, clips.Length,
                rect.X, rect.Y, width, height, pixelScale: 1, isFinal: true,
                new Rect(region.X, region.Y, region.Width, region.Height),
                layerTarget, content, backdropCopy, backdropCopyRect,
                passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH, passMode, scene,
                out WGPUBindGroup tex0Group, out WGPUBindGroup tex1Group);
            uint effectOffset = PushUniforms(&uniforms, (uint)sizeof(EffectUniforms));

            if (needsOffscreen)
            {
                pass = BeginPass(encoder, target, WGPULoadOp.Load, default);
                if (!scissor.IsEmpty)
                    SetScissor(pass, scissor);
            }

            wgpuRenderPassEncoderSetPipeline(pass, finalPipe);
            wgpuRenderPassEncoderSetBindGroup(pass, 0, _effectGroup, 1, &effectOffset);
            wgpuRenderPassEncoderSetBindGroup(pass, 1, tex0Group, 0, null);
            wgpuRenderPassEncoderSetBindGroup(pass, 2, tex1Group, 0, null);
            wgpuRenderPassEncoderDraw(pass, 4, 1, 0, 0);
            return pass;
        }

        // Fallback if a scene ended with an explicit Blur pass without an appended Composite pass.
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
        {
            pass = BeginPass(encoder, target, WGPULoadOp.Load, default);
            if (!scissor.IsEmpty)
                SetScissor(pass, scissor);
        }
        if (blurIdx >= 0 || layerTarget >= 0)
            DrawComposite(pass, format, uniformOffset, index, layerTarget, blurIdx, ref blurValues, scene);
        return pass;
    }

    private void DrawComposite(WGPURenderPassEncoder pass, WGPUTextureFormat format, uint uniformOffset, int index,
        int frontTarget, int backTarget, ref CompositeUniforms values, Scene scene)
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

        uint* offsets = stackalloc uint[2];
        offsets[0] = uniformOffset;
        fixed (CompositeUniforms* ptr = &values)
            offsets[1] = PushUniforms(ptr, (uint)sizeof(CompositeUniforms));
        WGPUBindGroup front = CompositeTargetGroup(frontTarget);
        WGPUBindGroup back = backTarget >= 0 ? _targets[backTarget].Group : DummyGroup();
        wgpuRenderPassEncoderSetPipeline(pass, _context.GetPipeline(format, WgpuPipeline.Composite));
        wgpuRenderPassEncoderSetBindGroup(pass, 0, _kindGroups[(int)PrimitiveKind.Layer], 2, offsets);
        wgpuRenderPassEncoderSetBindGroup(pass, 1, front, 0, null);
        wgpuRenderPassEncoderSetBindGroup(pass, 2, back, 0, null);
        wgpuRenderPassEncoderDraw(pass, 4, 1, 0, (uint)index);
    }

    private WGPURenderPassEncoder EncodeCompositeFallback(WGPUCommandEncoder encoder, WGPURenderPassEncoder pass,
        WGPUTextureView target, WGPUTextureFormat format, WGPUBindGroup targetGroup, PxRect rect, int width, int height,
        uint uniformOffset, int index, in LayerComposite composite, Rect clipBounds, int layerTarget, PxRect content,
        Scene scene, PxRect scissor)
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

        int blurred = -1;
        if (LayerEffectData.TryGetBackdropBlurSigma(scene, composite.Effect, out float sigma))
        {
            EndPass(pass);
            if (!targetGroup.IsNull)
                blurred = EncodeBackdrop(encoder, targetGroup, rect, width, height, composite, clipBounds, sigma, ref values);
            pass = BeginPass(encoder, target, WGPULoadOp.Load, default);
            if (!scissor.IsEmpty)
                SetScissor(pass, scissor);
            if (blurred < 0 && content.IsEmpty)
                return pass;
        }
        else if (content.IsEmpty)
        {
            return pass;
        }

        DrawComposite(pass, format, uniformOffset, index, layerTarget, blurred, ref values, scene);
        return pass;
    }

    private void ResolveCompositeFinal(WGPUCommandEncoder encoder, in SceneEffectPass finalPass,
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
                EncodeFullscreen(encoder, _targets[up].View, LayerFormat, WgpuPipeline.Downsample, ref upsample, _targets[src].Group);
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
        out WGPUBindGroup tex0Group, out WGPUBindGroup tex1Group)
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

        WGPUBindGroup dummy = DummyGroup();
        tex0Group = ResolveEffectInput(pass.Input0, layerTarget, content, backdropCopy, backdropCopyRect,
            passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH, passMode, dummy,
            out u.In0OriginX, out u.In0OriginY, out u.In0Scale, out u.In0Mode,
            out u.In0ValidWidth, out u.In0ValidHeight, out u.In0InvTexWidth, out u.In0InvTexHeight);

        tex1Group = ResolveEffectInput(pass.Input1, layerTarget, content, backdropCopy, backdropCopyRect,
            passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH, passMode, dummy,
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

    private WGPUBindGroup ResolveEffectInput(EffectSource source,
        int layerTarget, PxRect content, int backdropCopy, PxRect backdropCopyRect,
        ReadOnlySpan<int> passTargets, ReadOnlySpan<int> passOriginX, ReadOnlySpan<int> passOriginY,
        ReadOnlySpan<int> passScales, ReadOnlySpan<int> passValidW, ReadOnlySpan<int> passValidH,
        ReadOnlySpan<float> passMode, WGPUBindGroup dummy,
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
            return bt.Group;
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
            return lt.Group;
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
            return pt.Group;
        }

        return dummy;
    }

    private void EncodeEffectBlurPass(WGPUCommandEncoder encoder, WGPUBindGroup targetGroup, PxRect rect, int width, int height,
        PxRect region, Rect compositeBounds, int layerTarget, PxRect content,
        in SceneEffectPass p, int pi,
        Span<int> passTargets, Span<int> passOriginX, Span<int> passOriginY, Span<int> passScales,
        Span<int> passValidW, Span<int> passValidH, Span<float> passMode)
    {
        float sigma = p.Value;
        if (p.Input0.IsBackdrop)
        {
            if (targetGroup.IsNull)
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
                EncodeFullscreen(encoder, _targets[copy].View, LayerFormat, WgpuPipeline.Downsample, ref u, targetGroup);
                passTargets[pi] = copy;
                passOriginX[pi] = extent.X;
                passOriginY[pi] = extent.Y;
                passScales[pi] = 1;
                passValidW[pi] = extent.Width;
                passValidH[pi] = extent.Height;
                passMode[pi] = EffectUniforms.SourceClamp;
                return;
            }

            int blurred = EncodeBlurredRegion(encoder, targetGroup, rect, width, height, region, sigma, p.OutputMargin,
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

            // Copy content with a 1-texel transparent border into a cleared target so ClampToEdge reads zero outside.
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
            uint guardOffset = PushUniforms(&guardCopy, (uint)sizeof(BlurUniforms));
            WGPURenderPassEncoder gp = BeginPass(encoder, gt.View, WGPULoadOp.Clear, default);
            SetScissor(gp, new PxRect(1, 1, content.Width, content.Height));
            wgpuRenderPassEncoderSetPipeline(gp, _context.GetPipeline(LayerFormat, WgpuPipeline.Downsample));
            wgpuRenderPassEncoderSetBindGroup(gp, 0, _blurGroup, 1, &guardOffset);
            wgpuRenderPassEncoderSetBindGroup(gp, 1, lt.Group, 0, null);
            wgpuRenderPassEncoderDraw(gp, 4, 1, 0, 0);
            EndPass(gp);

            PxRect contentArea = PxRect.Cover(compositeBounds).Inflate(1);
            var guardedRect = new PxRect(content.X - 1, content.Y - 1, content.Width + 2, content.Height + 2);
            int blurred = EncodeBlurredRegion(encoder, gt.Group, guardedRect, gt.Width, gt.Height, contentArea,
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
            WGPUBindGroup input = prevTarget.Group;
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
                EncodeFullscreen(encoder, _targets[down].View, LayerFormat, WgpuPipeline.Downsample, ref pass, input);
                input = _targets[down].Group;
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
            EncodeFullscreen(encoder, _targets[horizontal].View, LayerFormat, WgpuPipeline.Blur, ref pass, input);

            int vertical = AcquireTarget(outW, outH);
            pass.SourceOffsetX = 0;
            pass.SourceOffsetY = vPad;
            pass.InverseSourceWidth = 1f / _targets[horizontal].Width;
            pass.InverseSourceHeight = 1f / _targets[horizontal].Height;
            pass.DirectionX = 0;
            pass.DirectionY = 1;
            EncodeFullscreen(encoder, _targets[vertical].View, LayerFormat, WgpuPipeline.Blur, ref pass, _targets[horizontal].Group);

            passTargets[pi] = vertical;
            passOriginX[pi] = outExtent.X;
            passOriginY[pi] = outExtent.Y;
            passScales[pi] = totalScale;
            passValidW[pi] = outW;
            passValidH[pi] = outH;
            passMode[pi] = passMode[prev];
        }
    }

    /// <summary>
    /// Blurs the part of a pass's target that a backdrop-blurring composite reads: its bounds (and a pixel of
    /// anti-aliasing) grown by three standard deviations, as far as the target goes. A large blur is computed on a copy
    /// reduced by a power of two, so that no pass needs more than <see cref="MaxBlurTaps"/> taps; the box filter of the
    /// reduction and the bilinear enlargement when the composite samples it are taken out of the blur's variance.
    /// Returns the pooled target holding the result, and fills in where it lies, or -1 if the composite shows nothing.
    /// </summary>
    private int EncodeBackdrop(WGPUCommandEncoder encoder, WGPUBindGroup source, PxRect sourceRect, int sourceWidth, int sourceHeight,
        in LayerComposite composite, Rect clipBounds, float sigma, ref CompositeUniforms values)
    {
        PxRect region = PxRect.Cover(composite.Bounds).Inflate(1)
            .Intersect(sourceRect)
            .Intersect(PxRect.Cover(clipBounds));
        if (region.IsEmpty)
            return -1;

        int vertical = EncodeBlurredRegion(encoder, source, sourceRect, sourceWidth, sourceHeight, region, sigma, 0,
            out int ox, out int oy, out int factor, out _, out _);
        values.BackdropX = ox;
        values.BackdropY = oy;
        values.BackdropScale = factor;
        values.BackdropWidth = _targets[vertical].Width;
        values.BackdropHeight = _targets[vertical].Height;
        return vertical;
    }

    private int EncodeBlurredRegion(WGPUCommandEncoder encoder, WGPUBindGroup source, PxRect sourceRect, int sourceWidth, int sourceHeight,
        PxRect region, float sigma, float extraMargin, out int outX, out int outY, out int factor, out int validW, out int validH)
    {
        factor = sigma <= 8 ? 1 : sigma <= 16 ? 2 : sigma <= 32 ? 4 : 8;
        float reduced = factor == 1 ? sigma : MathF.Sqrt(MathF.Max(sigma * sigma - factor * factor * 0.25f, 0.25f)) / factor;
        int margin = (int)MathF.Ceiling(3 * sigma + extraMargin) + factor;
        PxRect extent = region.Inflate(margin);
        int width = Math.Max(1, (extent.Width + factor - 1) / factor);
        int height = Math.Max(1, (extent.Height + factor - 1) / factor);

        BlurUniforms pass = default;
        WGPUBindGroup input = source;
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
            EncodeFullscreen(encoder, _targets[down].View, LayerFormat, WgpuPipeline.Downsample, ref pass, source);
            input = _targets[down].Group;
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
        EncodeFullscreen(encoder, _targets[horizontal].View, LayerFormat, WgpuPipeline.Blur, ref pass, input);

        int vertical = AcquireTarget(width, height);
        pass.SourceOffsetX = pass.SourceOffsetY = 0;
        pass.InverseSourceWidth = 1f / _targets[horizontal].Width;
        pass.InverseSourceHeight = 1f / _targets[horizontal].Height;
        pass.DirectionX = 0;
        pass.DirectionY = 1;
        EncodeFullscreen(encoder, _targets[vertical].View, LayerFormat, WgpuPipeline.Blur, ref pass, _targets[horizontal].Group);

        outX = extent.X;
        outY = extent.Y;
        validW = width;
        validH = height;
        return vertical;
    }

    /// <summary>
    /// Fills in the taps of a Gaussian of standard deviation <paramref name="sigma"/> (in texels), cut at three standard
    /// deviations and normalised: the centre, then one tap per pair of neighbouring texels, placed between them so that
    /// one bilinear fetch weighs both. Returns the number of taps. The formula of <c>MetalRenderer.BlurTaps</c>.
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

    /// <summary>Draws one triangle strip over the whole of a target, without blending.</summary>
    private void EncodeFullscreen(WGPUCommandEncoder encoder, WGPUTextureView target, WGPUTextureFormat format, WgpuPipeline pipeline, ref BlurUniforms uniforms, WGPUBindGroup source)
    {
        uint offset;
        fixed (BlurUniforms* values = &uniforms)
            offset = PushUniforms(values, (uint)sizeof(BlurUniforms));
        WGPURenderPassEncoder pass = BeginPass(encoder, target, WGPULoadOp.Clear, default);
        wgpuRenderPassEncoderSetPipeline(pass, _context.GetPipeline(format, pipeline));
        wgpuRenderPassEncoderSetBindGroup(pass, 0, _blurGroup, 1, &offset);
        wgpuRenderPassEncoderSetBindGroup(pass, 1, source, 0, null);
        wgpuRenderPassEncoderDraw(pass, 4, 1, 0, 0);
        EndPass(pass);
    }

    /// <summary>
    /// Regenerates the smaller levels of every mipmapped texture updated since the last frame: each level from the one
    /// above it, a 2 x 2 box filter (the downsampling shader with scale 2 and one bilinear tap on the shared corner).
    /// </summary>
    private void EncodeMipmaps(WGPUCommandEncoder encoder)
    {
        for (int i = 0; i < _dirtyMipCount; i++)
        {
            ref TextureEntry entry = ref _textures[_dirtyMips[i]];
            if (entry.Texture.IsNull || !entry.MipsDirty || entry.LevelViews is null || entry.LevelGroups is null)
                continue;
            entry.MipsDirty = false;
            int width = entry.Width, height = entry.Height;
            for (int level = 1; level < entry.LevelViews.Length; level++)
            {
                BlurUniforms down = default;
                down.SourceScaleX = down.SourceScaleY = 2;
                down.InverseSourceWidth = 1f / width;
                down.InverseSourceHeight = 1f / height;
                down.TapCount = 1;
                EncodeFullscreen(encoder, entry.LevelViews[level], entry.WgpuFormat, WgpuPipeline.Downsample, ref down, entry.LevelGroups[level - 1]);
                width = Math.Max(1, width / 2);
                height = Math.Max(1, height / 2);
            }
        }
        _dirtyMipCount = 0;
    }

    private static WGPURenderPassEncoder BeginPass(WGPUCommandEncoder encoder, WGPUTextureView target, WGPULoadOp load, WGPUColor clear)
    {
        WGPURenderPassColorAttachment attachment = default;
        attachment.View = target;
        attachment.DepthSlice = DepthSliceUndefined;
        attachment.LoadOp = load;
        attachment.StoreOp = WGPUStoreOp.Store;
        attachment.ClearValue = clear;
        WGPURenderPassDescriptor descriptor = default;
        descriptor.ColorAttachmentCount = 1;
        descriptor.ColorAttachments = &attachment;
        return wgpuCommandEncoderBeginRenderPass(encoder, &descriptor);
    }

    private static void EndPass(WGPURenderPassEncoder pass)
    {
        wgpuRenderPassEncoderEnd(pass);
        wgpuRenderPassEncoderRelease(pass);
    }

    // ---- Uniforms ----

    /// <summary>The size of one slot of the uniform buffer for a struct of <paramref name="size"/> bytes.</summary>
    private nuint Slot(int size) => Align((nuint)size, _context.UniformAlignment);

    /// <summary>
    /// The most uniform bytes a frame of this scene can use: a slot per layer pass, one for an intermediate target and one
    /// for the paths' passes, a slot per paint, shadow and blur of the paths, a composite's slot and up to three blur
    /// passes per composite, the copy, and a slot per mipmap level to regenerate.
    /// </summary>
    private nuint UniformBound(Scene scene, int damageRects = 0)
    {
        nuint passes = (nuint)Math.Max(1, scene.Layers.Length) + 2;
        // A partial frame draws layer zero's composites once per rectangle; its fill colour takes a blur slot.
        nuint composites = (nuint)scene.LayerComposites.Length * (nuint)Math.Max(1, damageRects);
        nuint blurs = damageRects > 0 ? 2u : 1u;
        for (int i = 0; i < _dirtyMipCount; i++)
        {
            ref TextureEntry entry = ref _textures[_dirtyMips[i]];
            if (entry.MipsDirty && entry.LevelViews is not null)
                blurs += (nuint)entry.LevelViews.Length;
        }
        blurs += (nuint)_dirtyVideoCount; // One conversion pass per video texture written since the last frame.
        nuint blurSlot = Slot(sizeof(BlurUniforms));
        nuint compositeSlot = Slot(sizeof(CompositeUniforms));
        nuint effectSlot = Slot(sizeof(EffectUniforms));
        nuint effectBytes = 0;
        ReadOnlySpan<SceneEffectPass> effectPasses = scene.EffectPasses;
        for (int i = 0; i < effectPasses.Length; i++)
        {
            effectBytes += effectPasses[i].Kind switch
            {
                SceneEffectPass.ShaderKind => effectSlot + 2 * blurSlot,
                SceneEffectPass.BlurKind => 4 * blurSlot,
                _ => compositeSlot + 2 * blurSlot,
            };
        }
        return passes * Slot(sizeof(Uniforms)) + (nuint)PathPaintCount(scene) * Slot(sizeof(PathPaintUniforms)) +
            composites * (compositeSlot + 3 * blurSlot) + effectBytes * (nuint)Math.Max(1, damageRects) + blurs * blurSlot;
    }

    /// <summary>Appends one value to the frame's uniforms and returns its dynamic offset.</summary>
    private uint PushUniforms(void* value, uint size)
    {
        nuint offset = _uniformUsed;
        nuint slot = Slot((int)size);
        if (offset + slot > _uniformCapacity)
            throw new InvalidOperationException("The frame's uniforms exceed the bound computed for it.");
        Buffer.MemoryCopy(value, _uniformStaging + offset, size, size);
        _uniformUsed = offset + slot;
        return (uint)offset;
    }

    /// <summary>Grows the uniform buffer and its staging copy to at least <paramref name="bytes"/>; the bind groups follow.</summary>
    private void EnsureUniformCapacity(nuint bytes)
    {
        if (!_uniformBuffer.IsNull && _uniformCapacity >= bytes)
            return;
        nuint capacity = Math.Max((nuint)MinimumUniformBytes, (nuint)System.Numerics.BitOperations.RoundUpToPowerOf2((ulong)bytes));
        if (!_uniformBuffer.IsNull)
            wgpuBufferRelease(_uniformBuffer);
        WGPUBufferDescriptor descriptor = default;
        descriptor.Label = WGPUStringView.Literal("Fuju uniforms"u8);
        descriptor.Usage = WGPUBufferUsage.Uniform | WGPUBufferUsage.CopyDst;
        descriptor.Size = capacity;
        _uniformBuffer = wgpuDeviceCreateBuffer(_context.Device, &descriptor);
        _uniformStaging = (byte*)NativeMemory.Realloc(_uniformStaging, capacity);
        bool existing = _uniformCapacity > 0;
        _uniformCapacity = capacity;
        if (existing)
            CreateBindGroups(allKinds: true, grownKinds: 0);
    }

    // ---- Instance arrays ----

    /// <summary>
    /// Copies the scene's arrays to the GPU (of a patched frame, only what changed since each was last written), growing
    /// those that are too small and remaking their bind groups; the paths as laid out for a frame of <paramref name="size"/> drawn inside <paramref name="damage"/> (see
    /// <see cref="LayOutPaths"/>).
    /// </summary>
    private void UploadScene(Scene scene, PixelSize size, ReadOnlySpan<PixelRect> damage)
    {
        ReadOnlySpan<byte> paths = LayOutPaths(scene, size, damage, out SceneRanges pathRanges);
        int grown = 0;
        for (int kind = 0; kind < WgpuContext.KindCount; kind++)
        {
            bool isPath = kind == (int)PrimitiveKind.Path;
            ReadOnlySpan<byte> bytes = isPath ? paths : KindBytes(scene, (PrimitiveKind)kind);
            ref InstanceArray array = ref _arrays[kind];
            if (Upload(ref array, bytes, bytes.Length / Stride(kind), Stride(kind), isPath ? pathRanges : scene.GetChanges(array.Version, (PrimitiveKind)kind), scene.Version))
                grown |= 1 << kind;
        }
        bool clipsGrown = Upload(ref _clips, MemoryMarshal.AsBytes(scene.Clips), scene.Clips.Length, ClipStride, scene.GetClipChanges(_clips.Version), scene.Version);
        if (clipsGrown || grown != 0)
            CreateBindGroups(clipsGrown, grown);
    }

    /// <summary>The bytes of a kind's array as the scene holds them; the paths' are uploaded from the renderer's copy.</summary>
    private static ReadOnlySpan<byte> KindBytes(Scene scene, PrimitiveKind kind) => kind switch
    {
        PrimitiveKind.Quad => MemoryMarshal.AsBytes(scene.Quads),
        PrimitiveKind.MonoSprite => MemoryMarshal.AsBytes(scene.MonoSprites),
        PrimitiveKind.Shadow => MemoryMarshal.AsBytes(scene.Shadows),
        PrimitiveKind.Underline => MemoryMarshal.AsBytes(scene.Underlines),
        PrimitiveKind.PolySprite => MemoryMarshal.AsBytes(scene.PolySprites),
        PrimitiveKind.Layer => MemoryMarshal.AsBytes(scene.LayerComposites),
        _ => MemoryMarshal.AsBytes(scene.PathFills),
    };

    /// <summary>
    /// Copies <paramref name="ranges"/> of one of the scene's arrays to the GPU, or all of it after growing it if it is too
    /// small; returns whether it grew.
    /// </summary>
    private bool Upload(ref InstanceArray array, ReadOnlySpan<byte> bytes, int count, int stride, SceneRanges ranges, long version)
    {
        if (count == 0)
            return false;
        bool grown = false;
        if (array.Capacity < count)
        {
            Grow(ref array, count, stride);
            ranges = SceneRanges.All(count);
            grown = true;
        }

        fixed (byte* data = bytes)
        {
            foreach ((int start, int length) in ranges)
            {
                if (!array.Buffer.IsNull)
                    wgpuQueueWriteBuffer(_context.Queue, array.Buffer, (ulong)start * (ulong)stride, data + (nint)start * stride, (nuint)length * (nuint)stride);
                else
                    WriteTexels(array.Texture, data, start * (stride / 16), (start + length) * (stride / 16), bytes.Length / 16);
            }
        }
        array.Version = version;
        return grown;
    }

    /// <summary>
    /// Writes into a data texture the texels from <paramref name="start"/> to <paramref name="end"/> of
    /// <paramref name="data"/>, which has <paramref name="texels"/>: only those if they are in one row, otherwise all of the
    /// rows that hold them, whole rows first, then what is left of its last row
    /// (every element is a whole number of 16-byte texels, so the remainder is too).
    /// </summary>
    private void WriteTexels(WGPUTexture texture, byte* data, int start, int end, int texels)
    {
        int row = start / TexelsPerRow;
        WGPUTexelCopyTextureInfo destination = default;
        destination.Texture = texture;
        destination.Aspect = WGPUTextureAspect.All;
        WGPUTexelCopyBufferLayout layout = new() { BytesPerRow = TexelsPerRow * 16, RowsPerImage = 1 };
        if ((end - 1) / TexelsPerRow == row)
        {
            destination.Origin = new WGPUOrigin3D { X = (uint)(start % TexelsPerRow), Y = (uint)row };
            WGPUExtent3D part = new() { Width = (uint)(end - start), Height = 1, DepthOrArrayLayers = 1 };
            wgpuQueueWriteTexture(_context.Queue, &destination, data + (nint)start * 16, (nuint)(end - start) * 16, &layout, &part);
            return;
        }

        end = Math.Min(texels, (end + TexelsPerRow - 1) / TexelsPerRow * TexelsPerRow);
        int rows = end / TexelsPerRow - row;
        int rest = end % TexelsPerRow;
        data += (nint)row * TexelsPerRow * 16;
        layout.RowsPerImage = (uint)Math.Max(rows, 1);
        if (rows > 0)
        {
            destination.Origin = new WGPUOrigin3D { X = 0, Y = (uint)row };
            WGPUExtent3D extent = new() { Width = TexelsPerRow, Height = (uint)rows, DepthOrArrayLayers = 1 };
            wgpuQueueWriteTexture(_context.Queue, &destination, data, (nuint)rows * TexelsPerRow * 16, &layout, &extent);
        }
        if (rest > 0)
        {
            destination.Origin = new WGPUOrigin3D { X = 0, Y = (uint)(row + rows) };
            layout.RowsPerImage = 1;
            WGPUExtent3D extent = new() { Width = (uint)rest, Height = 1, DepthOrArrayLayers = 1 };
            wgpuQueueWriteTexture(_context.Queue, &destination, data + (nint)rows * TexelsPerRow * 16, (nuint)rest * 16, &layout, &extent);
        }
    }

    /// <summary>Replaces an array with one of at least <paramref name="count"/> elements, rounded up to a power of two.</summary>
    private void Grow(ref InstanceArray array, int count, int stride)
    {
        int capacity = (int)Math.Max(MinimumElements, System.Numerics.BitOperations.RoundUpToPowerOf2((uint)count));
        ReleaseArray(ref array);
        if (_context.UsesTexelData)
        {
            int texels = capacity * (stride / 16);
            WGPUTextureDescriptor descriptor = default;
            descriptor.Usage = WGPUTextureUsage.TextureBinding | WGPUTextureUsage.CopyDst;
            descriptor.Dimension = WGPUTextureDimension.D2;
            descriptor.Size = new WGPUExtent3D { Width = TexelsPerRow, Height = (uint)((texels + TexelsPerRow - 1) / TexelsPerRow), DepthOrArrayLayers = 1 };
            descriptor.Format = WGPUTextureFormat.RGBA32Uint;
            descriptor.MipLevelCount = 1;
            descriptor.SampleCount = 1;
            array.Texture = wgpuDeviceCreateTexture(_context.Device, &descriptor);
            array.View = wgpuTextureCreateView(array.Texture, null);
        }
        else
        {
            WGPUBufferDescriptor descriptor = default;
            descriptor.Usage = WGPUBufferUsage.Storage | WGPUBufferUsage.CopyDst;
            descriptor.Size = (ulong)capacity * (ulong)stride;
            array.Buffer = wgpuDeviceCreateBuffer(_context.Device, &descriptor);
        }
        array.Capacity = capacity;
    }

    private static void ReleaseArray(ref InstanceArray array)
    {
        if (!array.Buffer.IsNull)
            wgpuBufferRelease(array.Buffer);
        if (!array.View.IsNull)
            wgpuTextureViewRelease(array.View);
        if (!array.Texture.IsNull)
            wgpuTextureRelease(array.Texture);
        array = default;
    }

    /// <summary>
    /// Makes bind group 0 of every kind whose array grew (a bit per kind in <paramref name="grownKinds"/>), or of every
    /// kind, the blur passes and the paths' passes when <paramref name="allKinds"/> (the clips or the uniform
    /// buffer changed).
    /// </summary>
    private void CreateBindGroups(bool allKinds, int grownKinds)
    {
        WGPUBindGroupEntry* entries = stackalloc WGPUBindGroupEntry[4];
        for (int kind = 0; kind < WgpuContext.KindCount; kind++)
        {
            if (!allKinds && (grownKinds & (1 << kind)) == 0)
                continue;
            new Span<WGPUBindGroupEntry>(entries, 4).Clear();
            entries[0].Binding = 0;
            entries[0].Buffer = _uniformBuffer;
            entries[0].Size = (ulong)sizeof(Uniforms);
            SetArrayEntry(ref entries[1], WgpuContext.ArrayBindings[kind], _arrays[kind]);
            SetArrayEntry(ref entries[2], WgpuContext.ClipBinding, _clips);
            nuint count = 3;
            if (kind == (int)PrimitiveKind.Layer)
            {
                entries[3].Binding = WgpuContext.CompositeUniformsBinding;
                entries[3].Buffer = _uniformBuffer;
                entries[3].Size = (ulong)sizeof(CompositeUniforms);
                count = 4;
            }
            WGPUBindGroupDescriptor descriptor = default;
            descriptor.Layout = _context.KindLayout((PrimitiveKind)kind);
            descriptor.EntryCount = count;
            descriptor.Entries = entries;
            ReleaseGroup(ref _kindGroups[kind]);
            _kindGroups[kind] = wgpuDeviceCreateBindGroup(_context.Device, &descriptor);
        }

        if (allKinds)
        {
            new Span<WGPUBindGroupEntry>(entries, 1).Clear();
            entries[0].Binding = WgpuContext.BlurUniformsBinding;
            entries[0].Buffer = _uniformBuffer;
            entries[0].Size = (ulong)sizeof(BlurUniforms);
            WGPUBindGroupDescriptor descriptor = default;
            descriptor.Layout = _context.BlurLayout;
            descriptor.EntryCount = 1;
            descriptor.Entries = entries;
            ReleaseGroup(ref _blurGroup);
            _blurGroup = wgpuDeviceCreateBindGroup(_context.Device, &descriptor);

            entries[0].Binding = 0;
            entries[0].Buffer = _uniformBuffer;
            entries[0].Size = (ulong)sizeof(EffectUniforms);
            entries[1] = default;
            SetArrayEntry(ref entries[1], WgpuContext.ClipBinding, _clips);
            descriptor.Layout = _context.EffectLayout;
            descriptor.EntryCount = 2;
            descriptor.Entries = entries;
            ReleaseGroup(ref _effectGroup);
            _effectGroup = wgpuDeviceCreateBindGroup(_context.Device, &descriptor);

            CreatePathPassGroup();
        }
        _context.ThrowIfFailed("creating the scene's bind groups");
    }

    private static void SetArrayEntry(ref WGPUBindGroupEntry entry, uint binding, in InstanceArray array)
    {
        entry.Binding = binding;
        if (array.Buffer.IsNull)
        {
            entry.TextureView = array.View;
        }
        else
        {
            entry.Buffer = array.Buffer;
            entry.Size = WholeSize;
        }
    }

    /// <summary>A bind group of the texture layout: <paramref name="view"/> and the linear sampler.</summary>
    private WGPUBindGroup CreateTextureGroup(WGPUTextureView view)
    {
        WGPUBindGroupEntry* entries = stackalloc WGPUBindGroupEntry[2];
        new Span<WGPUBindGroupEntry>(entries, 2).Clear();
        entries[0].Binding = 0;
        entries[0].TextureView = view;
        entries[1].Binding = 1;
        entries[1].Sampler = _context.LinearSampler;
        WGPUBindGroupDescriptor descriptor = default;
        descriptor.Layout = _context.TextureLayout;
        descriptor.EntryCount = 2;
        descriptor.Entries = entries;
        return wgpuDeviceCreateBindGroup(_context.Device, &descriptor);
    }

    /// <summary>A bind group of the composite texture layout: <paramref name="view"/>, the linear sampler and <paramref name="coverageView"/>.</summary>
    private WGPUBindGroup CreateCompositeTextureGroup(WGPUTextureView view, WGPUTextureView coverageView)
    {
        WGPUBindGroupEntry* entries = stackalloc WGPUBindGroupEntry[3];
        new Span<WGPUBindGroupEntry>(entries, 3).Clear();
        entries[0].Binding = 0;
        entries[0].TextureView = view;
        entries[1].Binding = 1;
        entries[1].Sampler = _context.LinearSampler;
        entries[2].Binding = WgpuContext.PathCoverageBinding;
        entries[2].TextureView = coverageView;
        WGPUBindGroupDescriptor descriptor = default;
        descriptor.Layout = _context.CompositeTextureLayout;
        descriptor.EntryCount = 3;
        descriptor.Entries = entries;
        return wgpuDeviceCreateBindGroup(_context.Device, &descriptor);
    }

    private WGPUBindGroup CompositeTargetGroup(int targetIndex)
    {
        WGPUTextureView coverageView = CurrentPathCoverageView;
        if (targetIndex < 0)
        {
            if (_dummyCompositeGroup.IsNull || _dummyCompositeCoverageGeneration != _pathCoverageGeneration)
            {
                DummyGroup();
                ReleaseGroup(ref _dummyCompositeGroup);
                _dummyCompositeGroup = CreateCompositeTextureGroup(_dummyView, coverageView);
                _dummyCompositeCoverageGeneration = _pathCoverageGeneration;
            }

            return _dummyCompositeGroup;
        }

        ref PooledTarget target = ref _targets[targetIndex];
        if (target.CompositeGroup.IsNull || target.CompositeCoverageGeneration != _pathCoverageGeneration)
        {
            ReleaseGroup(ref target.CompositeGroup);
            target.CompositeGroup = CreateCompositeTextureGroup(target.View, coverageView);
            target.CompositeCoverageGeneration = _pathCoverageGeneration;
        }

        return target.CompositeGroup;
    }

    private static void ReleaseGroup(ref WGPUBindGroup group)
    {
        if (!group.IsNull)
            wgpuBindGroupRelease(group);
        group = default;
    }

    // ---- Pooled targets ----

    /// <summary>A pooled offscreen target of at least the given size, not yet used in this frame.</summary>
    private int AcquireTarget(int width, int height)
    {
        int limit = MaxTextureSize;
        width = Math.Min(limit, (width + TargetGranularity - 1) / TargetGranularity * TargetGranularity);
        height = Math.Min(limit, (height + TargetGranularity - 1) / TargetGranularity * TargetGranularity);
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

        WGPUTextureDescriptor descriptor = default;
        descriptor.Usage = WGPUTextureUsage.RenderAttachment | WGPUTextureUsage.TextureBinding;
        descriptor.Dimension = WGPUTextureDimension.D2;
        descriptor.Size = new WGPUExtent3D { Width = (uint)width, Height = (uint)height, DepthOrArrayLayers = 1 };
        descriptor.Format = LayerFormat;
        descriptor.MipLevelCount = 1;
        descriptor.SampleCount = 1;
        WGPUTexture texture = wgpuDeviceCreateTexture(_context.Device, &descriptor);
        WGPUTextureView view = wgpuTextureCreateView(texture, null);
        WGPUBindGroup group = CreateTextureGroup(view);
        _context.ThrowIfFailed("creating an offscreen target");

        if (_targetCount == _targets.Length)
            Array.Resize(ref _targets, _targets.Length * 2);
        _targets[_targetCount] = new PooledTarget { Texture = texture, View = view, Group = group, Width = width, Height = height, LastUsed = _frameNumber, InUse = true };
        return _targetCount++;
    }

    /// <summary>
    /// Makes every pooled target available to the next frame and releases those unused for a while. wgpu orders a
    /// later frame's writes after an earlier one's reads, and keeps released textures alive while the GPU uses them, so
    /// reuse never races with the GPU.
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

    private static void ReleaseTarget(ref PooledTarget target)
    {
        ReleaseGroup(ref target.CompositeGroup);
        ReleaseGroup(ref target.Group);
        if (!target.View.IsNull)
            wgpuTextureViewRelease(target.View);
        if (!target.Texture.IsNull)
            wgpuTextureRelease(target.Texture);
        target = default;
    }

    /// <summary>A texture bound where a pipeline layout declares one that a draw does not read.</summary>
    private WGPUBindGroup DummyGroup()
    {
        if (!_dummyGroup.IsNull)
            return _dummyGroup;
        WGPUTextureDescriptor descriptor = default;
        descriptor.Usage = WGPUTextureUsage.TextureBinding;
        descriptor.Dimension = WGPUTextureDimension.D2;
        descriptor.Size = new WGPUExtent3D { Width = 1, Height = 1, DepthOrArrayLayers = 1 };
        descriptor.Format = LayerFormat;
        descriptor.MipLevelCount = 1;
        descriptor.SampleCount = 1;
        _dummyTexture = wgpuDeviceCreateTexture(_context.Device, &descriptor);
        _dummyView = wgpuTextureCreateView(_dummyTexture, null);
        _dummyGroup = CreateTextureGroup(_dummyView);
        return _dummyGroup;
    }

    // ---- Surface ----

    /// <summary>
    /// Picks the surface format: BGRA8Unorm or RGBA8Unorm, non-sRGB like every Fuju target (blending happens in gamma
    /// space), and an opaque alpha mode where the surface offers one (premultiplied for a transparent surface).
    /// </summary>
    private void ChooseSurfaceFormat()
    {
        WGPUSurfaceCapabilities capabilities = default;
        if (wgpuSurfaceGetCapabilities(_surface, _context.Adapter, &capabilities) != WGPUStatus.Success)
            throw new InvalidOperationException("wgpu could not read the window surface's capabilities.");
        try
        {
            WGPUTextureFormat chosen = WGPUTextureFormat.Undefined;
            for (nuint i = 0; i < capabilities.FormatCount && chosen == WGPUTextureFormat.Undefined; i++)
            {
                if (capabilities.Formats[i] is WGPUTextureFormat.BGRA8Unorm)
                    chosen = WGPUTextureFormat.BGRA8Unorm;
            }
            for (nuint i = 0; i < capabilities.FormatCount && chosen == WGPUTextureFormat.Undefined; i++)
            {
                if (capabilities.Formats[i] is WGPUTextureFormat.RGBA8Unorm)
                    chosen = WGPUTextureFormat.RGBA8Unorm;
            }
            if (chosen == WGPUTextureFormat.Undefined)
                throw new NotSupportedException("The window surface offers neither BGRA8Unorm nor RGBA8Unorm.");
            _surfaceFormat = chosen;

            _offeredAlphaModes = 0;
            for (nuint i = 0; i < capabilities.AlphaModeCount; i++)
            {
                if ((uint)capabilities.AlphaModes[i] < 32)
                    _offeredAlphaModes |= 1u << (int)capabilities.AlphaModes[i];
            }
            _alphaMode = ChooseAlphaMode();

            bool supported = false;
            for (nuint i = 0; i < capabilities.PresentModeCount; i++)
                supported |= capabilities.PresentModes[i] == _presentMode;
            if (!supported)
                _presentMode = WGPUPresentMode.Fifo; // The one mode every surface supports.
        }
        finally
        {
            wgpuSurfaceCapabilitiesFreeMembers(capabilities);
        }
    }

    private void Configure()
    {
        if (_size.Width <= 0 || _size.Height <= 0)
        {
            if (_configured)
                wgpuSurfaceUnconfigure(_surface);
            _configured = false;
            return;
        }
        WGPUSurfaceConfiguration configuration = default;
        configuration.Device = _context.Device;
        configuration.Format = _surfaceFormat;
        configuration.Usage = WGPUTextureUsage.RenderAttachment;
        configuration.Width = (uint)_size.Width;
        configuration.Height = (uint)_size.Height;
        configuration.AlphaMode = _alphaMode;
        configuration.PresentMode = _presentMode;
        wgpuSurfaceConfigure(_surface, &configuration);
        _configured = true;
        _context.ThrowIfFailed("configuring the window surface");
    }

    // ---- Offscreen ----

    private void EnsureOffscreenTarget(PixelSize size)
    {
        if (!_offscreenTarget.IsNull && _offscreenSize == size)
            return;
        ReleaseOffscreenTarget();

        // Readable by the shaders too: a scene whose top level blurs its backdrop reads it.
        WGPUTextureDescriptor descriptor = default;
        descriptor.Usage = WGPUTextureUsage.RenderAttachment | WGPUTextureUsage.CopySrc | WGPUTextureUsage.TextureBinding;
        descriptor.Dimension = WGPUTextureDimension.D2;
        descriptor.Size = new WGPUExtent3D { Width = (uint)size.Width, Height = (uint)size.Height, DepthOrArrayLayers = 1 };
        descriptor.Format = OffscreenFormat;
        descriptor.MipLevelCount = 1;
        descriptor.SampleCount = 1;
        _offscreenTarget = wgpuDeviceCreateTexture(_context.Device, &descriptor);
        _offscreenView = wgpuTextureCreateView(_offscreenTarget, null);
        _offscreenGroup = CreateTextureGroup(_offscreenView);

        _readbackRowBytes = ((uint)size.Width * 4 + CopyBytesPerRowAlignment - 1) / CopyBytesPerRowAlignment * CopyBytesPerRowAlignment;
        WGPUBufferDescriptor readback = default;
        readback.Usage = WGPUBufferUsage.MapRead | WGPUBufferUsage.CopyDst;
        readback.Size = (ulong)_readbackRowBytes * (ulong)size.Height;
        _readback = wgpuDeviceCreateBuffer(_context.Device, &readback);
        _offscreenSize = size;
        _context.ThrowIfFailed("creating the offscreen target");
    }

    private void ReleaseOffscreenTarget()
    {
        ReleaseGroup(ref _offscreenGroup);
        if (!_offscreenView.IsNull)
            wgpuTextureViewRelease(_offscreenView);
        if (!_offscreenTarget.IsNull)
            wgpuTextureRelease(_offscreenTarget);
        if (!_readback.IsNull)
            wgpuBufferRelease(_readback);
        _offscreenView = default;
        _offscreenTarget = default;
        _readback = default;
        _offscreenSize = default;
    }

    private struct MapResult
    {
        public int Done;
        public WGPUMapAsyncStatus Status;
    }

    [UnmanagedCallersOnly]
    private static void OnMapped(WGPUMapAsyncStatus status, WGPUStringView message, void* userdata1, void* userdata2)
    {
        MapResult* result = (MapResult*)userdata1;
        result->Status = status;
        Volatile.Write(ref result->Done, 1);
    }

    // ---- Textures ----

    private static void ReleaseTexture(ref TextureEntry entry)
    {
        ReleaseVideoObjects(ref entry);
        ReleaseGroup(ref entry.Group);
        if (entry.LevelGroups is not null)
        {
            for (int i = 0; i < entry.LevelGroups.Length; i++)
                ReleaseGroup(ref entry.LevelGroups[i]);
        }
        if (entry.LevelViews is not null)
        {
            foreach (WGPUTextureView view in entry.LevelViews)
            {
                if (!view.IsNull)
                    wgpuTextureViewRelease(view);
            }
        }
        if (!entry.View.IsNull)
            wgpuTextureViewRelease(entry.View);
        if (!entry.Texture.IsNull)
            wgpuTextureRelease(entry.Texture);
        entry = default;
    }

    private static void CheckRange(Batch batch, int count)
    {
        if (batch.Start < 0 || batch.Start > count - batch.Count)
            throw new InvalidOperationException("A batch refers to primitives the scene does not have.");
    }

    private WGPUBindGroup LookUpTextureGroup(TextureId id) =>
        id.Value != 0 && id.Value < (uint)_textureCount ? _textures[id.Value].Group : default;

    private ref TextureEntry GetTexture(TextureId id)
    {
        if (id.Value == 0 || id.Value >= (uint)_textureCount || _textures[id.Value].Texture.IsNull)
            throw new ArgumentException("Unknown texture.", nameof(id));
        return ref _textures[id.Value];
    }

    private static nuint Align(nuint value, uint alignment) => (value + alignment - 1) / alignment * alignment;

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
