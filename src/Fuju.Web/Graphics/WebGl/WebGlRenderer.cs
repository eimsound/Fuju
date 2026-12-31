using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Fuju.Graphics;
using Fuju.Web.Interop;
using static Fuju.Web.Graphics.WebGl.Gl;

namespace Fuju.Web.Graphics.WebGl;

/// <summary>
/// The WebGL 2 implementation of <see cref="IRenderer"/>, written by hand after the design of Zed's GPUI web
/// backend, for browsers and pages without WebGPU (plain HTTP on a LAN address has no secure context, hence no
/// WebGPU).
/// </summary>
/// <remarks>
/// <para>
/// WebGL 2 has no storage buffers, so the scene's arrays travel in RGBA32UI textures, one texel per 16 bytes,
/// byte for byte as the C# structs lay them out, and the shaders read them with <c>texelFetch</c>. The shaders are
/// the WebGPU renderer's, translated from WGSL to GLSL ES 3.00 at build time (naga); only the transport part
/// differs (<c>transport_texture.wgsl</c>). Its output equals the WebGPU renderer's within one unit per channel
/// at anti-aliased edges, the tolerance the native renderers keep between each other.
/// </para>
/// <para>
/// Each frame uploads the arrays with <c>texSubImage2D</c> straight from the scene (whole rows, then the partial
/// last row; of a patched frame, only what changed, see <see cref="Scene.GetChanges"/>), grows a texture to the next power of two of rows only when a scene needs more, and issues one
/// instanced draw per batch; GLSL ES has no base instance, so naga's <c>naga_vs_first_instance</c> uniform carries
/// the batch's start. After warm-up a frame allocates no managed memory.
/// </para>
/// <para>
/// <b>Layers</b> follow <c>shaders/metal/PORTING.md</c>: each layer is drawn, from the last to the first, into a
/// pooled RGBA8 texture covering its rectangle, and composited by its <see cref="PrimitiveKind.Layer"/> batch; a
/// backdrop blur reads the pass's own target, so layer zero goes through a pooled texture when it has one (the
/// canvas's framebuffer cannot be sampled). GL stores a render target's rows bottom to top: the composite reads
/// layer textures and backdrops upside down (<c>flip_y</c>), and the blur passes take their offsets from the
/// bottom (<see cref="FlipOffset"/>), so the shaders are those of WebGPU.
/// </para>
/// <para>
/// <b>Paths</b> follow <c>shaders/metal/PORTING.md</c>: before the frame's other passes, the pieces of each path
/// are filled with four samples per pixel through the stencil and resolved into the layers of an R8 array texture, the
/// silhouettes of shadows are blurred into the layers of another, and the pictures of colour paths are painted with four
/// samples per pixel through the same stencil and resolved into the layers of an RGBA8 array texture
/// (<c>WebGlRenderer.Paths.cs</c>); the path batches then read those textures in the scene's order.
/// </para>
/// <para>
/// <b>Context loss.</b> When the browser loses the context (<c>webglcontextlost</c>, or <c>WEBGL_lose_context</c>),
/// drawing stops; when it restores it, <see cref="OnContextRestored"/> recreates every object. Textures keep their
/// ids and sizes; their contents are lost, and the window notifies the core via
/// <see cref="Fuju.Platform.IWindowEvents.OnRendererReset"/> so atlases are uploaded again.
/// </para>
/// <para>
/// Each window's canvas has its own context. Every entry point makes this renderer's context current first.
/// </para>
/// </remarks>
internal sealed unsafe partial class WebGlRenderer : IRenderer
{
    // Texture units: the instance arrays (group 0, bindings 1 to 7) on units 0 to 6, then what one batch reads; the
    // paths' instance array and their coverage, blur and colour textures on units 9 to 12 (WebGlRenderer.Paths.cs).
    private const uint UnitQuads = 0;
    private const uint UnitSprites = 1;
    private const uint UnitClips = 2;
    private const uint UnitShadows = 3;
    private const uint UnitUnderlines = 4;
    private const uint UnitPolySprites = 5;
    private const uint UnitComposites = 6;
    private const uint UnitImage = 7;     // mask, image, layer content, blur source
    private const uint UnitBackdrop = 8;

    // Uniform buffer binding points.
    private const uint BlockUniforms = 0;
    private const uint BlockComposite = 1;
    private const uint BlockBlur = 2;
    private const uint BlockYuv = 3;
    private const uint BlockPathPaint = 4; // one draw's slot of the paths' paint uniforms (WebGlRenderer.Paths.cs)

    /// <summary>Offscreen targets are rounded up to a multiple of this, so that sizes repeat from frame to frame.</summary>
    private const int TargetGranularity = 64;

    /// <summary>Frames an unused pooled target is kept for.</summary>
    private const uint TargetIdleFrames = 120;

    private readonly nint _context;
    private readonly bool _hasSurface;
    private readonly TextureTable _textures = new();
    private readonly LayerPlan _plan = new();
    private uint[] _glTextures = new uint[16];
    private VideoObjects[] _video = new VideoObjects[16];
    private int[] _dirtyVideos = new int[4];
    private int _dirtyVideoCount;
    private PixelSize _size;
    private int _maxTextureSize;
    private bool _lost;
    private bool _disposed;

    private Program _quadProgram;
    private Program _spriteProgram;
    private Program _shadowProgram;
    private Program _underlineProgram;
    private Program _polySpriteProgram;
    private Program _compositeProgram;
    private Program _blurProgram;
    private Program _downsampleProgram;
    private Program _yuvProgram;
    private uint _uniformBuffer;
    private uint _compositeBuffer;
    private uint _blurBuffer;
    private uint _yuvBuffer;
    private uint _vertexArray;
    private uint _linearSampler;
    private uint _transparent;
    private InstanceTexture _quads;
    private InstanceTexture _sprites;
    private InstanceTexture _clips;
    private InstanceTexture _shadows;
    private InstanceTexture _underlines;
    private InstanceTexture _polySprites;
    private InstanceTexture _composites;

    private uint _framebuffer;
    private uint _framebufferTexture;
    private PixelSize _framebufferSize;
    private uint _passFramebuffer;

    private PooledTarget[] _targets = new PooledTarget[8];
    private int _targetCount;
    private uint _frameNumber;
    private int[] _layerTargets = new int[4];

    private struct Program
    {
        public uint Handle;
        public int FirstInstance;
    }

    private struct InstanceTexture
    {
        public uint Handle;
        public int Rows;
        public long Version; // The Scene.Version whose array it holds; zero for none.
    }

    private struct VideoObjects
    {
        public uint Luma;
        public uint Chroma;
        public float[]? Matrix;
        public bool Dirty;
    }

    private struct PooledTarget
    {
        public uint Texture;
        public int Width;
        public int Height;
        public uint LastUsed;
        public bool InUse;
    }

    /// <summary>Where a pass draws: a framebuffer (zero for the canvas), the texture it samples as, and its size.</summary>
    private readonly struct Target(uint framebuffer, uint texture, int width, int height)
    {
        public uint Framebuffer { get; } = framebuffer;

        public uint Texture { get; } = texture;

        public int Width { get; } = width;

        public int Height { get; } = height;
    }

    private WebGlRenderer(nint context, bool hasSurface, PixelSize size)
    {
        _context = context;
        _hasSurface = hasSurface;
        _size = size;
        MakeCurrent();
        CreateObjects();
    }

    /// <summary>
    /// Creates a WebGL 2 context on the canvas with the given element id and a renderer on it. Returns
    /// <see langword="null"/> with the reason when the browser refuses the context.
    /// </summary>
    internal static WebGlRenderer? ForCanvas(string canvasId, PixelSize size, bool hasSurface, out string reason, bool opaque = true)
    {
        nint context = CreateContext(canvasId, opaque, out reason);
        return context <= 0 ? null : new WebGlRenderer(context, hasSurface, size);
    }

    /// <summary>Whether the context offers <c>WEBGL_blend_func_extended</c> (dual-source blending, for subpixel text).</summary>
    internal bool HasDualSourceBlending { get; private set; }

    /// <summary>The GL renderer string, for diagnostics.</summary>
    internal string RendererName { get; private set; } = "";

    /// <summary>Whether the context is lost now.</summary>
    internal bool IsLost => _lost;

    /// <summary>The surface size, in device pixels.</summary>
    internal PixelSize Size => _size;

    /// <summary>The number of pooled offscreen targets, for tests.</summary>
    internal int PooledTargetCount => _targetCount;

    /// <summary>The Emscripten context handle.</summary>
    internal nint Context => _context;

    /// <inheritdoc />
    /// <remarks>The context's <c>MAX_TEXTURE_SIZE</c>.</remarks>
    public int MaxTextureSize => _maxTextureSize;

    /// <inheritdoc />
    /// <remarks>WebGL 2 generates the levels (<c>generateMipmap</c>) after every update.</remarks>
    public bool SupportsMipmaps => true;

    /// <inheritdoc />
    public bool SupportsVideoTextures => true;

    /// <inheritdoc />
    public bool SupportsExternalTexture(ExternalTextureKind kind) => kind == ExternalTextureKind.BrowserExternalImage;

    /// <inheritdoc />
    public NativeGraphicsDevice NativeDevice =>
        _disposed || _lost ? default : new NativeGraphicsDevice(NativeGraphicsApi.WebGl2, _context, 0);

    private static nint CreateContext(string canvasId, bool opaque, out string reason)
    {
        EmscriptenWebGLContextAttributes attributes;
        EmscriptenGl.emscripten_webgl_init_context_attributes(&attributes);
        attributes.MajorVersion = 2;
        attributes.MinorVersion = 0;
        attributes.Alpha = (byte)(opaque ? 0 : 1); // transparent surface for non-opaque popups
        attributes.Depth = 0;
        attributes.Stencil = 0;
        attributes.Antialias = 0;          // coverage comes from the shaders
        attributes.PremultipliedAlpha = 1;
        attributes.PreserveDrawingBuffer = 0;
        attributes.EnableExtensionsByDefault = 0;

        int length = canvasId.Length + 1;
        byte* selector = stackalloc byte[length + 1];
        selector[0] = (byte)'#';
        for (int i = 0; i < canvasId.Length; i++)
            selector[i + 1] = (byte)canvasId[i];
        selector[length] = 0;
        nint context = EmscriptenGl.emscripten_webgl_create_context(selector, &attributes);
        reason = context <= 0 ? "the browser refused a WebGL 2 context (" + context.ToString() + ")" : "";
        return context;
    }

    /// <inheritdoc />
    public void Resize(PixelSize size)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (size.Width < 0 || size.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        _size = size;
    }

    /// <inheritdoc />
    /// <remarks>Does nothing while the surface has no area or the context is lost.</remarks>
    public void Render(Scene scene, Color clear)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_hasSurface)
            throw new InvalidOperationException("This renderer has no surface; use RenderToPixels.");
        if (_lost || _size.Width <= 0 || _size.Height <= 0)
            return;
        MakeCurrent();
        DrawScene(new Target(0, 0, _size.Width, _size.Height), _size, scene, clear, readable: false);
        glBindFramebuffer(FRAMEBUFFER, 0);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Draws into an RGBA8 framebuffer with the same programs as <see cref="Render"/> and reads it with
    /// <c>readPixels</c>, which returns rows bottom to top; they are reordered in place.
    /// </remarks>
    public void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ObjectDisposedException.ThrowIf(_disposed, this);
        TextureTable.CheckReadback(size, _maxTextureSize, rgba.Length);
        if (_lost)
            throw new InvalidOperationException("The WebGL context is lost.");
        MakeCurrent();
        EnsureFramebuffer(size);
        DrawScene(new Target(_framebuffer, _framebufferTexture, size.Width, size.Height), size, scene, clear, readable: true);
        glBindFramebuffer(FRAMEBUFFER, _framebuffer);
        glPixelStorei(PACK_ALIGNMENT, 4);
        fixed (byte* pixels = rgba)
            glReadPixels(0, 0, size.Width, size.Height, RGBA, UNSIGNED_BYTE, pixels);
        glBindFramebuffer(FRAMEBUFFER, 0);
        FlipRows(rgba.Slice(0, size.Width * size.Height * 4), size.Width * 4, size.Height);
    }

    /// <inheritdoc />
    public TextureId CreateTexture(PixelSize size, TextureFormat format) => CreateTexture(size, format, mipmapped: false);

    /// <inheritdoc />
    /// <remarks>
    /// <see cref="TextureFormat.Alpha8"/> is <c>R8</c>; <see cref="TextureFormat.Rgba8"/> and
    /// <see cref="TextureFormat.Rgba8Premultiplied"/> are <c>RGBA8</c>.
    /// </remarks>
    public TextureId CreateTexture(PixelSize size, TextureFormat format, bool mipmapped)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        int id = _textures.Add(size, format, _maxTextureSize, mipmapped);
        if (_glTextures.Length < _textures.Capacity)
            Array.Resize(ref _glTextures, _textures.Capacity);
        _glTextures[id] = 0;
        if (!_lost)
        {
            MakeCurrent();
            _glTextures[id] = CreateGlTexture(_textures.At(id));
        }
        return new TextureId((uint)id);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The pixels are copied before this method returns; a mipmapped texture's smaller levels are generated again.
    /// Updates while the context is lost are dropped.
    /// </remarks>
    public void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ref TextureInfo entry = ref _textures.Get(texture);
        int rowBytes = TextureTable.CheckUpdate(entry, x, y, width, height, pixels.Length);
        if (rowBytes == 0 || _lost)
            return;
        MakeCurrent();
        glActiveTexture(TEXTURE0 + UnitImage);
        glBindTexture(TEXTURE_2D, _glTextures[texture.Value]);
        glPixelStorei(UNPACK_ALIGNMENT, 1);
        fixed (byte* data = pixels)
        {
            glTexSubImage2D(TEXTURE_2D, 0, x, y, width, height,
                entry.Format == TextureFormat.Alpha8 ? RED : RGBA, UNSIGNED_BYTE, data);
        }
        glPixelStorei(UNPACK_ALIGNMENT, 4);
        if (entry.Mipmapped)
            glGenerateMipmap(TEXTURE_2D);
    }

    /// <inheritdoc />
    public void DestroyTexture(TextureId texture)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _textures.Get(texture);
        uint handle = _glTextures[texture.Value];
        if (handle != 0 && !_lost)
        {
            MakeCurrent();
            glDeleteTextures(1, &handle);
            DeleteTexture(ref _video[texture.Value].Luma);
            DeleteTexture(ref _video[texture.Value].Chroma);
        }
        _glTextures[texture.Value] = 0;
        _video[texture.Value] = default;
        _textures.Remove(texture);
    }

    /// <inheritdoc />
    public TextureId CreateVideoTexture(PixelSize size, VideoPixelFormat format)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        int id = _textures.Add(size, TextureFormat.Rgba8Premultiplied, _maxTextureSize, mipmapped: false, isExternal: false, isVideo: true);
        _textures.At(id).VideoFormat = format;
        if (_glTextures.Length < _textures.Capacity)
        {
            Array.Resize(ref _glTextures, _textures.Capacity);
            Array.Resize(ref _video, _textures.Capacity);
        }
        _glTextures[id] = 0;
        _video[id] = new VideoObjects { Matrix = new float[12] };
        if (!_lost)
        {
            MakeCurrent();
            _glTextures[id] = CreateGlTexture(_textures.At(id));
            CreateGlVideoPlanes(id, _textures.At(id));
        }
        return new TextureId((uint)id);
    }

    /// <inheritdoc />
    public void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, VideoColorimetry colorimetry)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ref TextureInfo entry = ref _textures.Get(texture);
        if (!entry.IsVideo || entry.VideoFormat != VideoPixelFormat.Nv12)
            throw new ArgumentException("The texture is not an NV12 video texture.", nameof(texture));

        int chromaWidth = (entry.Width + 1) / 2, chromaHeight = (entry.Height + 1) / 2;
        if (lumaStride < entry.Width || luma.Length < (long)lumaStride * (entry.Height - 1) + entry.Width)
            throw new ArgumentException("The luma plane is smaller than its rows and stride require.", nameof(luma));
        if (chromaStride < chromaWidth * 2 || chroma.Length < (long)chromaStride * (chromaHeight - 1) + chromaWidth * 2)
            throw new ArgumentException("The chroma plane is smaller than its rows and stride require.", nameof(chroma));

        ref VideoObjects v = ref _video[texture.Value];
        v.Matrix ??= new float[12];
        colorimetry.ToRgbMatrix(v.Matrix);
        if (_lost || v.Luma == 0 || v.Chroma == 0)
            return;

        MakeCurrent();
        UploadGlPlane(v.Luma, luma, lumaStride, entry.Width, entry.Height, bytesPerTexel: 1, RED);
        UploadGlPlane(v.Chroma, chroma, chromaStride, chromaWidth, chromaHeight, bytesPerTexel: 2, RG);
        MarkVideoDirty(ref v, texture);
    }

    /// <inheritdoc />
    public void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> packed, int stride, VideoColorimetry colorimetry)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ref TextureInfo entry = ref _textures.Get(texture);
        if (!entry.IsVideo || entry.VideoFormat != VideoPixelFormat.Yuy2)
            throw new ArgumentException("The texture is not a YUY2 video texture.", nameof(texture));

        int pairs = (entry.Width + 1) / 2;
        if (stride < pairs * 4 || packed.Length < (long)stride * (entry.Height - 1) + pairs * 4)
            throw new ArgumentException("The samples are fewer than their rows and stride require.", nameof(packed));

        ref VideoObjects v = ref _video[texture.Value];
        v.Matrix ??= new float[12];
        colorimetry.ToRgbMatrix(v.Matrix);
        if (_lost || v.Luma == 0)
            return;

        MakeCurrent();
        UploadGlPlane(v.Luma, packed, stride, pairs, entry.Height, bytesPerTexel: 4, RGBA);
        MarkVideoDirty(ref v, texture);
    }

    private void MarkVideoDirty(ref VideoObjects v, TextureId texture)
    {
        if (!v.Dirty)
        {
            v.Dirty = true;
            if (_dirtyVideoCount == _dirtyVideos.Length)
                Array.Resize(ref _dirtyVideos, _dirtyVideos.Length * 2);
            _dirtyVideos[_dirtyVideoCount++] = (int)texture.Value;
        }
    }

    /// <inheritdoc />
    public TextureId ImportExternalTexture(in ExternalTextureDescriptor descriptor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));
        if (!SupportsExternalTexture(descriptor.Kind))
            throw new NotSupportedException("Unsupported external texture kind for WebGL 2.");
        if (descriptor.Sync.Kind != ExternalTextureSyncKind.None)
            throw new NotSupportedException("WebGL cannot synchronise a surface with a keyed mutex or a fence; only Direct3D 11 can.");

        TextureFormat format = TextureFormat.Rgba8Premultiplied;
        int id = _textures.Add(new PixelSize(descriptor.Width, descriptor.Height), format, _maxTextureSize, mipmapped: false, isExternal: true);
        if (_glTextures.Length < _textures.Capacity)
        {
            Array.Resize(ref _glTextures, _textures.Capacity);
            Array.Resize(ref _video, _textures.Capacity);
        }
        _video[id] = default;
        if (_lost)
        {
            _glTextures[id] = 0;
            return new TextureId((uint)id);
        }

        MakeCurrent();
        uint handle = CreateExternalGlTexture();
        int status = Browser.fuju_web_external_image_upload_webgl(handle, (int)descriptor.Handle);
        if (status == 0)
        {
            glDeleteTextures(1, &handle);
            _textures.Remove(new TextureId((uint)id));
            throw new ArgumentException("The external browser visual handle was not found.", nameof(descriptor));
        }
        _glTextures[id] = handle;
        return new TextureId((uint)id);
    }

    /// <inheritdoc />
    public void ReplaceExternalTexture(TextureId texture, in ExternalTextureDescriptor descriptor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));
        if (!SupportsExternalTexture(descriptor.Kind))
            throw new NotSupportedException("Unsupported external texture kind for WebGL 2.");
        if (descriptor.Sync.Kind != ExternalTextureSyncKind.None)
            throw new NotSupportedException("WebGL cannot synchronise a surface with a keyed mutex or a fence; only Direct3D 11 can.");

        ref TextureInfo entry = ref _textures.Get(texture);
        if (!entry.IsExternal)
            throw new InvalidOperationException("Only external textures can be replaced via ReplaceExternalTexture.");
        if (descriptor.Width > _maxTextureSize || descriptor.Height > _maxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(descriptor), "Texture dimensions must be between 1 and MaxTextureSize.");

        entry.Width = descriptor.Width;
        entry.Height = descriptor.Height;
        entry.Format = TextureFormat.Rgba8Premultiplied;
        if (_lost)
            return;

        MakeCurrent();
        uint handle = _glTextures[texture.Value];
        if (handle == 0)
        {
            handle = CreateExternalGlTexture();
            _glTextures[texture.Value] = handle;
        }
        int status = Browser.fuju_web_external_image_upload_webgl(handle, (int)descriptor.Handle);
        if (status == 0)
            throw new ArgumentException("The external browser visual handle was not found.", nameof(descriptor));
    }

    /// <summary>The browser lost the context: every GL object is gone.</summary>
    internal void OnContextLost() => _lost = true;

    /// <summary>The browser restored the context: recreates every object. Texture contents are lost.</summary>
    internal void OnContextRestored()
    {
        if (_disposed)
            return;
        _lost = false;
        MakeCurrent();
        ForgetObjects();
        CreateObjects();
        for (int i = 1; i < _textures.Count; i++)
        {
            ref TextureInfo info = ref _textures.At(i);
            if (!info.Live)
            {
                _glTextures[i] = 0;
                continue;
            }
            if (info.IsExternal)
            {
                _glTextures[i] = CreateExternalGlTexture();
            }
            else if (info.IsVideo)
            {
                _glTextures[i] = CreateGlTexture(info);
                CreateGlVideoPlanes(i, info);
            }
            else
            {
                _glTextures[i] = CreateGlTexture(info);
            }
        }
    }

    /// <summary>Deletes every GL object and the context.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (!_lost)
        {
            MakeCurrent();
            for (int i = 1; i < _textures.Count; i++)
            {
                uint handle = _glTextures[i];
                if (handle != 0)
                    glDeleteTextures(1, &handle);
                DeleteTexture(ref _video[i].Luma);
                DeleteTexture(ref _video[i].Chroma);
            }
            DeleteObjects();
        }
        EmscriptenGl.emscripten_webgl_destroy_context(_context);
        _textures.Clear();
        _glTextures = [];
        _video = [];
    }

    private void MakeCurrent() => EmscriptenGl.emscripten_webgl_make_context_current(_context);

    private void CreateObjects()
    {
        int max;
        glGetIntegerv(MAX_TEXTURE_SIZE, &max);
        _maxTextureSize = max > 0 ? max : 2048;
        fixed (byte* extension = "WEBGL_blend_func_extended\0"u8)
            HasDualSourceBlending = EmscriptenGl.emscripten_webgl_enable_extension(_context, extension) != 0;
        byte* renderer = glGetString(RENDERER);
        RendererName = renderer == null ? "" : Marshal.PtrToStringUTF8((nint)renderer) ?? "";

        _quadProgram = Link(Shaders.QuadVertexGlsl, Shaders.QuadFragmentGlsl, scene: true);
        _spriteProgram = Link(Shaders.MonoSpriteVertexGlsl, Shaders.MonoSpriteFragmentGlsl, scene: true);
        _shadowProgram = Link(Shaders.ShadowVertexGlsl, Shaders.ShadowFragmentGlsl, scene: true);
        _underlineProgram = Link(Shaders.UnderlineVertexGlsl, Shaders.UnderlineFragmentGlsl, scene: true);
        _polySpriteProgram = Link(Shaders.PolySpriteVertexGlsl, Shaders.PolySpriteFragmentGlsl, scene: true);
        _compositeProgram = Link(Shaders.CompositeVertexGlsl, Shaders.CompositeFragmentGlsl, scene: true);
        _blurProgram = Link(Shaders.FullscreenVertexGlsl, Shaders.BlurFragmentGlsl, scene: false);
        _downsampleProgram = Link(Shaders.FullscreenVertexGlsl, Shaders.DownsampleFragmentGlsl, scene: false);
        _yuvProgram = LinkYuv(Shaders.YuvVertexGlsl, Shaders.YuvFragmentGlsl);
        CreatePathObjects();

        _uniformBuffer = CreateUniformBuffer(BlockUniforms, sizeof(Shaders.Uniforms));
        _compositeBuffer = CreateUniformBuffer(BlockComposite, sizeof(Shaders.CompositeUniforms));
        _blurBuffer = CreateUniformBuffer(BlockBlur, sizeof(Shaders.BlurUniforms));
        _yuvBuffer = CreateUniformBuffer(BlockYuv, sizeof(Shaders.YuvUniforms));

        // No vertex attributes: corners come from gl_VertexID. WebGL 2 still wants a vertex array bound.
        uint vertexArray;
        glGenVertexArrays(1, &vertexArray);
        _vertexArray = vertexArray;

        _quads = CreateInstanceTexture(UnitQuads, 1);
        _sprites = CreateInstanceTexture(UnitSprites, 1);
        _clips = CreateInstanceTexture(UnitClips, 1);
        _shadows = CreateInstanceTexture(UnitShadows, 1);
        _underlines = CreateInstanceTexture(UnitUnderlines, 1);
        _polySprites = CreateInstanceTexture(UnitPolySprites, 1);
        _composites = CreateInstanceTexture(UnitComposites, 1);

        // One sampler object for every filtered read: bilinear, clamped, linear between levels. texelFetch ignores
        // it, so it stays bound to the units that also serve unfiltered reads.
        uint sampler;
        glGenSamplers(1, &sampler);
        _linearSampler = sampler;
        glSamplerParameteri(sampler, TEXTURE_MIN_FILTER, (int)LINEAR_MIPMAP_LINEAR);
        glSamplerParameteri(sampler, TEXTURE_MAG_FILTER, (int)LINEAR);
        glSamplerParameteri(sampler, TEXTURE_WRAP_S, (int)CLAMP_TO_EDGE);
        glSamplerParameteri(sampler, TEXTURE_WRAP_T, (int)CLAMP_TO_EDGE);
        glBindSampler(UnitImage, sampler);
        glBindSampler(UnitBackdrop, sampler);

        // Bound where a composite reads no layer texture or no backdrop.
        uint transparent;
        glGenTextures(1, &transparent);
        glActiveTexture(TEXTURE0 + UnitImage);
        glBindTexture(TEXTURE_2D, transparent);
        glTexStorage2D(TEXTURE_2D, 1, RGBA8, 1, 1);
        uint zero = 0;
        glTexSubImage2D(TEXTURE_2D, 0, 0, 0, 1, 1, RGBA, UNSIGNED_BYTE, &zero);
        _transparent = transparent;

        uint framebuffer;
        glGenFramebuffers(1, &framebuffer);
        _passFramebuffer = framebuffer;

        glDisable(DITHER); // dithering may change the low bits of blended values
    }

    private uint CreateUniformBuffer(uint binding, int size)
    {
        uint buffer;
        glGenBuffers(1, &buffer);
        glBindBuffer(UNIFORM_BUFFER, buffer);
        glBufferData(UNIFORM_BUFFER, size, null, DYNAMIC_DRAW);
        glBindBufferBase(UNIFORM_BUFFER, binding, buffer);
        return buffer;
    }

    /// <summary>Forgets every object after a context loss (the browser has deleted them all).</summary>
    private void ForgetObjects()
    {
        _quadProgram = _spriteProgram = _shadowProgram = _underlineProgram = default;
        _polySpriteProgram = _compositeProgram = _blurProgram = _downsampleProgram = _yuvProgram = default;
        _quads = _sprites = _clips = _shadows = _underlines = _polySprites = _composites = default;
        _uniformBuffer = _compositeBuffer = _blurBuffer = _yuvBuffer = _vertexArray = _linearSampler = _transparent = 0;
        _framebuffer = _framebufferTexture = _passFramebuffer = 0;
        _framebufferSize = default;
        ForgetPathObjects();
        Array.Clear(_targets);
        _targetCount = 0;
        _dirtyVideoCount = 0;
    }

    private void DeleteObjects()
    {
        DeleteTexture(ref _quads.Handle);
        DeleteTexture(ref _sprites.Handle);
        DeleteTexture(ref _clips.Handle);
        DeleteTexture(ref _shadows.Handle);
        DeleteTexture(ref _underlines.Handle);
        DeleteTexture(ref _polySprites.Handle);
        DeleteTexture(ref _composites.Handle);
        DeleteTexture(ref _framebufferTexture);
        DeleteTexture(ref _transparent);
        for (int i = 0; i < _targetCount; i++)
            DeleteTexture(ref _targets[i].Texture);
        _targetCount = 0;
        _dirtyVideoCount = 0;
        DeleteFramebuffer(ref _framebuffer);
        DeleteFramebuffer(ref _passFramebuffer);
        DeleteBuffer(ref _uniformBuffer);
        DeleteBuffer(ref _compositeBuffer);
        DeleteBuffer(ref _blurBuffer);
        DeleteBuffer(ref _yuvBuffer);
        uint vertexArray = _vertexArray;
        glDeleteVertexArrays(1, &vertexArray);
        uint sampler = _linearSampler;
        glDeleteSamplers(1, &sampler);
        glDeleteProgram(_quadProgram.Handle);
        glDeleteProgram(_spriteProgram.Handle);
        glDeleteProgram(_shadowProgram.Handle);
        glDeleteProgram(_underlineProgram.Handle);
        glDeleteProgram(_polySpriteProgram.Handle);
        glDeleteProgram(_compositeProgram.Handle);
        glDeleteProgram(_blurProgram.Handle);
        glDeleteProgram(_downsampleProgram.Handle);
        glDeleteProgram(_yuvProgram.Handle);
        DeletePathObjects();
    }

    /// <summary>
    /// Compiles and links a program and binds its uniform blocks and samplers. GLSL ES 3.00 has no
    /// <c>layout(binding = N)</c>: they are bound by name. Sampler names depend only on group and binding
    /// (<c>_group_G_binding_B_vs</c>/<c>_fs</c>); block names start with their struct's name.
    /// </summary>
    private static Program Link(ReadOnlySpan<byte> vertexSource, ReadOnlySpan<byte> fragmentSource, bool scene)
    {
        uint vertex = Compile(VERTEX_SHADER, vertexSource);
        uint fragment = Compile(FRAGMENT_SHADER, fragmentSource);
        uint program = glCreateProgram();
        glAttachShader(program, vertex);
        glAttachShader(program, fragment);
        glLinkProgram(program);
        int linked;
        glGetProgramiv(program, LINK_STATUS, &linked);
        glDeleteShader(vertex);
        glDeleteShader(fragment);
        if (linked == 0)
            throw new InvalidOperationException("A WebGL 2 program failed to link: " + ProgramLog(program));

        glUseProgram(program);
        BindBlocks(program);
        if (scene)
        {
            // Group 0: the instance arrays; group 1: what a batch reads.
            BindSampler(program, "_group_0_binding_1_vs\0"u8, UnitQuads);
            BindSampler(program, "_group_0_binding_1_fs\0"u8, UnitQuads);
            BindSampler(program, "_group_0_binding_2_vs\0"u8, UnitSprites);
            BindSampler(program, "_group_0_binding_2_fs\0"u8, UnitSprites);
            BindSampler(program, "_group_0_binding_3_vs\0"u8, UnitClips);
            BindSampler(program, "_group_0_binding_3_fs\0"u8, UnitClips);
            BindSampler(program, "_group_0_binding_4_vs\0"u8, UnitShadows);
            BindSampler(program, "_group_0_binding_4_fs\0"u8, UnitShadows);
            BindSampler(program, "_group_0_binding_5_vs\0"u8, UnitUnderlines);
            BindSampler(program, "_group_0_binding_5_fs\0"u8, UnitUnderlines);
            BindSampler(program, "_group_0_binding_6_vs\0"u8, UnitPolySprites);
            BindSampler(program, "_group_0_binding_6_fs\0"u8, UnitPolySprites);
            BindSampler(program, "_group_0_binding_7_vs\0"u8, UnitComposites);
            BindSampler(program, "_group_0_binding_7_fs\0"u8, UnitComposites);
            BindSampler(program, "_group_0_binding_8_vs\0"u8, UnitPaths);
            BindSampler(program, "_group_0_binding_8_fs\0"u8, UnitPaths);
            BindSampler(program, "_group_1_binding_0_fs\0"u8, UnitImage);
            BindSampler(program, "_group_1_binding_1_fs\0"u8, UnitImage);
            BindSampler(program, "_group_1_binding_3_fs\0"u8, UnitImage);
            BindSampler(program, "_group_1_binding_4_fs\0"u8, UnitBackdrop);
            BindSampler(program, "_group_1_binding_6_fs\0"u8, UnitCoverage);
            BindSampler(program, "_group_1_binding_8_fs\0"u8, UnitPathBlur);
            BindSampler(program, "_group_1_binding_9_fs\0"u8, UnitPathColor);
            BindSampler(program, "_group_2_binding_1_fs\0"u8, UnitImage); // An image paint's texture.
        }
        else
        {
            BindSampler(program, "_group_0_binding_1_fs\0"u8, UnitImage);
        }
        int firstInstance;
        fixed (byte* name = "naga_vs_first_instance\0"u8)
            firstInstance = glGetUniformLocation(program, name);
        return new Program { Handle = program, FirstInstance = firstInstance };
    }

    private static Program LinkYuv(ReadOnlySpan<byte> vertexSource, ReadOnlySpan<byte> fragmentSource)
    {
        uint vertex = Compile(VERTEX_SHADER, vertexSource);
        uint fragment = Compile(FRAGMENT_SHADER, fragmentSource);
        uint program = glCreateProgram();
        glAttachShader(program, vertex);
        glAttachShader(program, fragment);
        glLinkProgram(program);
        int linked;
        glGetProgramiv(program, LINK_STATUS, &linked);
        glDeleteShader(vertex);
        glDeleteShader(fragment);
        if (linked == 0)
            throw new InvalidOperationException("A WebGL 2 program failed to link: " + ProgramLog(program));

        glUseProgram(program);
        BindBlocks(program);
        BindSampler(program, "_group_0_binding_1_fs\0"u8, UnitImage);
        BindSampler(program, "_group_0_binding_2_fs\0"u8, UnitBackdrop);
        return new Program { Handle = program, FirstInstance = -1 };
    }

    private static void BindBlocks(uint program)
    {
        int count;
        glGetProgramiv(program, ACTIVE_UNIFORM_BLOCKS, &count);
        byte* name = stackalloc byte[128];
        for (uint i = 0; i < (uint)count; i++)
        {
            int length;
            glGetActiveUniformBlockName(program, i, 128, &length, name);
            var text = new ReadOnlySpan<byte>(name, length);
            uint binding = text.StartsWith("PathPaintUniforms_"u8) ? BlockPathPaint
                : text.StartsWith("CompositeUniforms_"u8) ? BlockComposite
                : text.StartsWith("BlurUniforms_"u8) ? BlockBlur
                : text.StartsWith("YuvUniforms_"u8) ? BlockYuv
                : text.StartsWith("Uniforms_"u8) ? BlockUniforms
                : throw new InvalidOperationException("Unknown uniform block " + Encoding.UTF8.GetString(text) + ".");
            glUniformBlockBinding(program, i, binding);
        }
    }

    private static void BindSampler(uint program, ReadOnlySpan<byte> name, uint unit)
    {
        int location;
        fixed (byte* n = name)
            location = glGetUniformLocation(program, n);
        if (location >= 0)
            glUniform1i(location, (int)unit);
    }

    private static uint Compile(uint type, ReadOnlySpan<byte> source)
    {
        uint shader = glCreateShader(type);
        fixed (byte* text = source)
        {
            byte* pointer = text;
            int length = source.Length;
            glShaderSource(shader, 1, &pointer, &length);
        }
        glCompileShader(shader);
        int compiled;
        glGetShaderiv(shader, COMPILE_STATUS, &compiled);
        if (compiled == 0)
        {
            byte* log = stackalloc byte[2048];
            int written;
            glGetShaderInfoLog(shader, 2048, &written, log);
            glDeleteShader(shader);
            throw new InvalidOperationException("A WebGL 2 shader failed to compile: " + Encoding.UTF8.GetString(log, written));
        }
        return shader;
    }

    private static string ProgramLog(uint program)
    {
        byte* log = stackalloc byte[2048];
        int written;
        glGetProgramInfoLog(program, 2048, &written, log);
        return Encoding.UTF8.GetString(log, written);
    }

    private InstanceTexture CreateInstanceTexture(uint unit, int rows)
    {
        rows = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(1, rows));
        if (rows > _maxTextureSize)
            throw new InvalidOperationException("The scene does not fit the WebGL 2 instance textures.");
        uint texture;
        glGenTextures(1, &texture);
        glActiveTexture(TEXTURE0 + unit);
        glBindTexture(TEXTURE_2D, texture);
        glTexStorage2D(TEXTURE_2D, 1, RGBA32UI, Shaders.InstanceTextureWidth, rows);
        // Integer textures are incomplete with linear filtering, even though texelFetch ignores it.
        glTexParameteri(TEXTURE_2D, TEXTURE_MIN_FILTER, (int)NEAREST);
        glTexParameteri(TEXTURE_2D, TEXTURE_MAG_FILTER, (int)NEAREST);
        return new InstanceTexture { Handle = texture, Rows = rows };
    }

    private uint CreateGlTexture(in TextureInfo info)
    {
        uint texture;
        glGenTextures(1, &texture);
        glActiveTexture(TEXTURE0 + UnitImage);
        glBindTexture(TEXTURE_2D, texture);
        glTexStorage2D(TEXTURE_2D, info.Levels, info.Format == TextureFormat.Alpha8 ? R8 : RGBA8, info.Width, info.Height);
        glTexParameteri(TEXTURE_2D, TEXTURE_MIN_FILTER, (int)NEAREST);
        glTexParameteri(TEXTURE_2D, TEXTURE_MAG_FILTER, (int)NEAREST);
        glTexParameteri(TEXTURE_2D, TEXTURE_WRAP_S, (int)CLAMP_TO_EDGE);
        glTexParameteri(TEXTURE_2D, TEXTURE_WRAP_T, (int)CLAMP_TO_EDGE);
        return texture;
    }

    private static uint CreateExternalGlTexture()
    {
        uint texture;
        glGenTextures(1, &texture);
        glActiveTexture(TEXTURE0 + UnitImage);
        glBindTexture(TEXTURE_2D, texture);
        // UnitImage binds a LINEAR_MIPMAP_LINEAR sampler object; cap max level at 0 so single-level mutable texImage2D textures stay complete.
        glTexParameteri(TEXTURE_2D, TEXTURE_MAX_LEVEL, 0);
        glTexParameteri(TEXTURE_2D, TEXTURE_MIN_FILTER, (int)LINEAR);
        glTexParameteri(TEXTURE_2D, TEXTURE_MAG_FILTER, (int)LINEAR);
        glTexParameteri(TEXTURE_2D, TEXTURE_WRAP_S, (int)CLAMP_TO_EDGE);
        glTexParameteri(TEXTURE_2D, TEXTURE_WRAP_T, (int)CLAMP_TO_EDGE);
        return texture;
    }

    /// <summary>A video texture's planes: luma and chroma for NV12; for YUY2 one RGBA texture, a texel a pair of pixels.</summary>
    private void CreateGlVideoPlanes(int id, in TextureInfo info)
    {
        if (info.VideoFormat == VideoPixelFormat.Yuy2)
        {
            _video[id].Luma = CreatePlaneTexture(RGBA8, (info.Width + 1) / 2, info.Height);
            return;
        }

        _video[id].Luma = CreatePlaneTexture(R8, info.Width, info.Height);
        _video[id].Chroma = CreatePlaneTexture(RG8, (info.Width + 1) / 2, (info.Height + 1) / 2);
    }

    private static uint CreatePlaneTexture(uint internalFormat, int width, int height)
    {
        uint texture;
        glGenTextures(1, &texture);
        glActiveTexture(TEXTURE0 + UnitImage);
        glBindTexture(TEXTURE_2D, texture);
        glTexStorage2D(TEXTURE_2D, 1, internalFormat, width, height);
        glTexParameteri(TEXTURE_2D, TEXTURE_MIN_FILTER, (int)LINEAR);
        glTexParameteri(TEXTURE_2D, TEXTURE_MAG_FILTER, (int)LINEAR);
        glTexParameteri(TEXTURE_2D, TEXTURE_WRAP_S, (int)CLAMP_TO_EDGE);
        glTexParameteri(TEXTURE_2D, TEXTURE_WRAP_T, (int)CLAMP_TO_EDGE);
        return texture;
    }

    private static void UploadGlPlane(uint handle, ReadOnlySpan<byte> data, int stride, int width, int height, int bytesPerTexel, uint format)
    {
        glActiveTexture(TEXTURE0 + UnitImage);
        glBindTexture(TEXTURE_2D, handle);
        glPixelStorei(UNPACK_ALIGNMENT, 1);
        int tightRow = width * bytesPerTexel;
        if (stride == tightRow)
        {
            glPixelStorei(UNPACK_ROW_LENGTH, 0);
            fixed (byte* bytes = data)
                glTexSubImage2D(TEXTURE_2D, 0, 0, 0, width, height, format, UNSIGNED_BYTE, bytes);
        }
        else if (bytesPerTexel == 1 || (stride % bytesPerTexel) == 0)
        {
            glPixelStorei(UNPACK_ROW_LENGTH, stride / bytesPerTexel);
            fixed (byte* bytes = data)
                glTexSubImage2D(TEXTURE_2D, 0, 0, 0, width, height, format, UNSIGNED_BYTE, bytes);
            glPixelStorei(UNPACK_ROW_LENGTH, 0);
        }
        else
        {
            // Rows a fraction of a texel apart, which UNPACK_ROW_LENGTH cannot say: one row at a time, nothing copied.
            glPixelStorei(UNPACK_ROW_LENGTH, 0);
            fixed (byte* bytes = data)
            {
                for (int row = 0; row < height; row++)
                    glTexSubImage2D(TEXTURE_2D, 0, 0, row, width, 1, format, UNSIGNED_BYTE, bytes + (nint)row * stride);
            }
        }
        glPixelStorei(UNPACK_ALIGNMENT, 4);
    }

    private void ConvertDirtyVideos()
    {
        glBindVertexArray(_vertexArray);
        glDisable(BLEND);
        for (int i = 0; i < _dirtyVideoCount; i++)
        {
            int id = _dirtyVideos[i];
            if (!_textures.IsLive((uint)id))
                continue;
            ref TextureInfo info = ref _textures.At(id);
            ref VideoObjects v = ref _video[id];
            if (!v.Dirty || _glTextures[id] == 0 || v.Luma == 0 || (v.Chroma == 0 && info.VideoFormat == VideoPixelFormat.Nv12) || v.Matrix is null)
                continue;
            v.Dirty = false;

            BindTarget(new Target(_passFramebuffer, _glTextures[id], info.Width, info.Height));
            Shaders.YuvUniforms uniforms = new()
            {
                InverseWidth = 1f / info.Width,
                InverseHeight = 1f / info.Height,
                Format = (uint)info.VideoFormat,
            };
            for (int k = 0; k < 12; k++)
                uniforms.Matrix[k] = v.Matrix[k];
            glBindBuffer(UNIFORM_BUFFER, _yuvBuffer);
            glBufferSubData(UNIFORM_BUFFER, 0, sizeof(Shaders.YuvUniforms), &uniforms);
            glActiveTexture(TEXTURE0 + UnitImage);
            glBindTexture(TEXTURE_2D, v.Luma);
            glActiveTexture(TEXTURE0 + UnitBackdrop);
            glBindTexture(TEXTURE_2D, v.Chroma != 0 ? v.Chroma : v.Luma);
            glUseProgram(_yuvProgram.Handle);
            glDrawArraysInstanced(TRIANGLE_STRIP, 0, 4, 1);
            glBindTexture(TEXTURE_2D, 0);
            glActiveTexture(TEXTURE0 + UnitImage);
            glBindTexture(TEXTURE_2D, 0);
        }
        _dirtyVideoCount = 0;
    }

    private static void DeleteTexture(ref uint handle)
    {
        if (handle == 0)
            return;
        uint texture = handle;
        glDeleteTextures(1, &texture);
        handle = 0;
    }

    private static void DeleteFramebuffer(ref uint handle)
    {
        if (handle == 0)
            return;
        uint framebuffer = handle;
        glDeleteFramebuffers(1, &framebuffer);
        handle = 0;
    }

    private static void DeleteBuffer(ref uint handle)
    {
        if (handle == 0)
            return;
        uint buffer = handle;
        glDeleteBuffers(1, &buffer);
        handle = 0;
    }

    private void EnsureFramebuffer(PixelSize size)
    {
        if (_framebuffer != 0 && _framebufferSize == size)
            return;
        DeleteTexture(ref _framebufferTexture);
        if (_framebuffer == 0)
        {
            uint framebuffer;
            glGenFramebuffers(1, &framebuffer);
            _framebuffer = framebuffer;
        }
        uint texture;
        glGenTextures(1, &texture);
        glActiveTexture(TEXTURE0 + UnitImage);
        glBindTexture(TEXTURE_2D, texture);
        glTexStorage2D(TEXTURE_2D, 1, RGBA8, size.Width, size.Height);
        _framebufferTexture = texture;
        glBindFramebuffer(FRAMEBUFFER, _framebuffer);
        glFramebufferTexture2D(FRAMEBUFFER, COLOR_ATTACHMENT0, TEXTURE_2D, texture, 0);
        if (glCheckFramebufferStatus(FRAMEBUFFER) != FRAMEBUFFER_COMPLETE)
            throw new InvalidOperationException("The WebGL 2 read-back framebuffer is incomplete.");
        glBindFramebuffer(FRAMEBUFFER, 0);
        _framebufferSize = size;
    }

    /// <summary>
    /// Uploads the scene and draws it into <paramref name="target"/>: in one pass, or with its layers each in a
    /// pooled texture first. <paramref name="readable"/> says whether the target's texture can be sampled (the
    /// canvas's framebuffer cannot).
    /// </summary>
    private void DrawScene(Target target, PixelSize size, Scene scene, Color clear, bool readable)
    {
        if (_dirtyVideoCount > 0)
            ConvertDirtyVideos();
        ReadOnlySpan<Batch> batches = scene.Batches;
        if (batches.Length > 0)
        {
            Upload(ref _quads, UnitQuads, MemoryMarshal.AsBytes(scene.Quads), scene.Quads.Length, Shaders.QuadTexels, scene.GetChanges(_quads.Version, PrimitiveKind.Quad), scene.Version);
            Upload(ref _sprites, UnitSprites, MemoryMarshal.AsBytes(scene.MonoSprites), scene.MonoSprites.Length, Shaders.MonoSpriteTexels, scene.GetChanges(_sprites.Version, PrimitiveKind.MonoSprite), scene.Version);
            Upload(ref _clips, UnitClips, MemoryMarshal.AsBytes(scene.Clips), scene.Clips.Length, Shaders.ClipTexels, scene.GetClipChanges(_clips.Version), scene.Version);
            Upload(ref _shadows, UnitShadows, MemoryMarshal.AsBytes(scene.Shadows), scene.Shadows.Length, Shaders.ShadowTexels, scene.GetChanges(_shadows.Version, PrimitiveKind.Shadow), scene.Version);
            Upload(ref _underlines, UnitUnderlines, MemoryMarshal.AsBytes(scene.Underlines), scene.Underlines.Length, Shaders.UnderlineTexels, scene.GetChanges(_underlines.Version, PrimitiveKind.Underline), scene.Version);
            Upload(ref _polySprites, UnitPolySprites, MemoryMarshal.AsBytes(scene.PolySprites), scene.PolySprites.Length, Shaders.PolySpriteTexels, scene.GetChanges(_polySprites.Version, PrimitiveKind.PolySprite), scene.Version);
            Upload(ref _composites, UnitComposites, MemoryMarshal.AsBytes(scene.LayerComposites), scene.LayerComposites.Length, Shaders.CompositeTexels, scene.GetChanges(_composites.Version, PrimitiveKind.Layer), scene.Version);
            UploadPaths(scene, size);
        }

        if (batches.Length > 0 && (!scene.PathFills.IsEmpty || !scene.LayerMasks.IsEmpty))
            DrawPaths(scene);
        glBindVertexArray(_vertexArray);
        var surface = new PixelRect(0, 0, size.Width, size.Height);
        ReadOnlySpan<LayerInfo> layers = scene.Layers;
        if (layers.Length <= 1)
        {
            DrawPass(target, surface, 0, batches.Length, clear, scene);
        }
        else
        {
            _frameNumber++;
            _plan.Plan(scene, size);
            ReadOnlySpan<PixelRect> rects = _plan.Rects;
            if (_layerTargets.Length < layers.Length)
                _layerTargets = new int[Math.Max(layers.Length, _layerTargets.Length * 2)];
            _layerTargets[0] = -1;
            for (int l = layers.Length - 1; l >= 1; l--)
            {
                _layerTargets[l] = -1;
                PixelRect rect = rects[l];
                if (rect.IsEmpty)
                    continue;
                int index = AcquireTarget(rect.Width, rect.Height);
                _layerTargets[l] = index;
                PooledTarget pooled = _targets[index];
                DrawPass(new Target(_passFramebuffer, pooled.Texture, pooled.Width, pooled.Height), rect,
                    layers[l].BatchStart, layers[l].BatchCount, default, scene);
            }

            if (layers[0].HasBackdrop && !readable)
            {
                // The canvas cannot be sampled: layer zero goes through a texture that can, then is copied.
                int index = AcquireTarget(size.Width, size.Height);
                PooledTarget root = _targets[index];
                DrawPass(new Target(_passFramebuffer, root.Texture, root.Width, root.Height), surface,
                    layers[0].BatchStart, layers[0].BatchCount, clear, scene);
                Shaders.BlurUniforms copy = default;
                copy.SourceScaleX = copy.SourceScaleY = 1;
                copy.SourceOffsetY = FlipOffset(0, root.Height, target.Height, 1);
                copy.InverseSourceWidth = 1f / root.Width;
                copy.InverseSourceHeight = 1f / root.Height;
                copy.TapCount = 1;
                DrawFullscreen(target, _downsampleProgram, ref copy, root.Texture);
            }
            else
            {
                DrawPass(target, surface, layers[0].BatchStart, layers[0].BatchCount, clear, scene);
            }

            ReleaseTargets();
        }

        glBindVertexArray(0);
        glDisable(BLEND);
    }

    private void BindTarget(Target target)
    {
        glBindFramebuffer(FRAMEBUFFER, target.Framebuffer);
        if (target.Framebuffer == _passFramebuffer)
            glFramebufferTexture2D(FRAMEBUFFER, COLOR_ATTACHMENT0, TEXTURE_2D, target.Texture, 0);
        glViewport(0, 0, target.Width, target.Height);
    }

    /// <summary>Clears a target and draws the batches of one layer into it; the target covers <paramref name="rect"/> of the window.</summary>
    private void DrawPass(Target target, PixelRect rect, int batchStart, int batchCount, Color clear, Scene scene)
    {
        BindTarget(target);
        glClearColor(clear.R * clear.A, clear.G * clear.A, clear.B * clear.A, clear.A);
        glClear(COLOR_BUFFER_BIT);
        if (batchCount <= 0)
            return;

        Shaders.Uniforms uniforms = new()
        {
            ViewportWidth = target.Width,
            ViewportHeight = target.Height,
            ClipCount = (uint)scene.Clips.Length,
            TextContrast = scene.GlyphCorrection.Contrast,
            TextGamma = scene.GlyphCorrection.GammaRatios,
            OriginX = rect.X,
            OriginY = rect.Y,
        };
        glBindBuffer(UNIFORM_BUFFER, _uniformBuffer);
        glBufferSubData(UNIFORM_BUFFER, 0, sizeof(Shaders.Uniforms), &uniforms);

        glEnable(BLEND);
        glBlendFunc(ONE, ONE_MINUS_SRC_ALPHA); // premultiplied colour, as on every other renderer

        ReadOnlySpan<Batch> batches = scene.Batches;
        uint program = 0;
        uint boundTexture = 0;
        for (int i = batchStart; i < batchStart + batchCount; i++)
        {
            Batch batch = batches[i];
            if (batch.Count <= 0)
                continue;

            Program next;
            switch (batch.Kind)
            {
                case PrimitiveKind.Quad:
                    TextureTable.CheckRange(batch, scene.Quads.Length);
                    next = _quadProgram;
                    break;

                case PrimitiveKind.MonoSprite:
                case PrimitiveKind.PolySprite:
                {
                    TextureTable.CheckRange(batch, batch.Kind == PrimitiveKind.MonoSprite ? scene.MonoSprites.Length : scene.PolySprites.Length);
                    uint texture = batch.Texture.Value;
                    if (!_textures.IsLive(texture) || _glTextures[texture] == 0)
                        continue; // The texture was destroyed; nothing sensible can be drawn.
                    if (_glTextures[texture] != boundTexture)
                    {
                        glActiveTexture(TEXTURE0 + UnitImage);
                        glBindTexture(TEXTURE_2D, _glTextures[texture]);
                        boundTexture = _glTextures[texture];
                    }
                    next = batch.Kind == PrimitiveKind.MonoSprite ? _spriteProgram : _polySpriteProgram;
                    break;
                }

                case PrimitiveKind.Shadow:
                    TextureTable.CheckRange(batch, scene.Shadows.Length);
                    next = _shadowProgram;
                    break;

                case PrimitiveKind.Underline:
                    TextureTable.CheckRange(batch, scene.Underlines.Length);
                    next = _underlineProgram;
                    break;

                case PrimitiveKind.Path:
                    TextureTable.CheckRange(batch, scene.PathFills.Length);
                    if (_pathCoverage == 0)
                        continue;
                    glActiveTexture(TEXTURE0 + UnitCoverage);
                    glBindTexture(TEXTURE_2D_ARRAY, _pathCoverage);
                    glActiveTexture(TEXTURE0 + UnitPathColor);
                    glBindTexture(TEXTURE_2D_ARRAY, _pathColor);
                    next = _pathProgram;
                    break;

                case PrimitiveKind.Layer:
                    TextureTable.CheckRange(batch, scene.LayerComposites.Length);
                    for (int c = 0; c < batch.Count; c++)
                        DrawComposite(target, rect, batch.Start + c, scene);
                    program = boundTexture = 0; // The composite rebinds both and may have drawn elsewhere.
                    continue;

                default:
                    continue;
            }

            if (next.Handle != program)
            {
                glUseProgram(next.Handle);
                program = next.Handle;
            }
            if (next.FirstInstance >= 0)
                glUniform1ui(next.FirstInstance, (uint)batch.Start);
            glDrawArraysInstanced(TRIANGLE_STRIP, 0, 4, batch.Count);
        }
    }

    /// <summary>
    /// Draws one layer composite into the pass's target. A backdrop blur first blurs the region of the target the
    /// composite reads into a pooled texture, then binds the pass's target again.
    /// </summary>
    private void DrawComposite(Target target, PixelRect rect, int index, Scene scene)
    {
        ref readonly LayerComposite composite = ref scene.LayerComposites[index];
        int source = (int)composite.Source;
        int layerTarget = source > 0 && source < scene.Layers.Length ? _layerTargets[source] : -1;
        PixelRect content = layerTarget >= 0 ? _plan.Rects[source] : default;
        float sigma = 0;
        bool backdrop = (composite.Flags & LayerComposite.BackdropFlag) != 0 &&
            LayerEffectData.TryGetBackdropBlurSigma(scene, composite.Effect, out sigma);
        if (content.IsEmpty && !backdrop)
            return;

        Point maskOffset = default;
        int maskLayer = 0;
        if ((composite.Flags & LayerComposite.PathMaskFlag) != 0 &&
            !_pathLayout.TryGetMask(scene, composite, out maskOffset, out maskLayer))
        {
            return;
        }

        Shaders.CompositeUniforms values = new()
        {
            ContentX = content.X,
            ContentY = content.Y,
            ContentWidth = content.Width,
            ContentHeight = content.Height,
            BackdropScale = 1,
            BackdropWidth = 1,
            BackdropHeight = 1,
            MaskOffsetX = maskOffset.X,
            MaskOffsetY = maskOffset.Y,
            MaskLayer = (uint)maskLayer,
            FlipY = 1,
        };

        uint blurred = 0;
        if (backdrop && target.Texture != 0)
        {
            ReadOnlySpan<ClipRect> clips = scene.Clips;
            Rect clipBounds = composite.Clip < (uint)clips.Length ? clips[(int)composite.Clip].Bounds : clips[0].Bounds;
            int blur = DrawBackdrop(target, rect, composite, clipBounds, sigma, ref values);
            if (blur >= 0)
                blurred = _targets[blur].Texture;
            BindTarget(target);
            glEnable(BLEND);
            if (blurred == 0 && content.IsEmpty)
                return;
        }

        glBindBuffer(UNIFORM_BUFFER, _compositeBuffer);
        glBufferSubData(UNIFORM_BUFFER, 0, sizeof(Shaders.CompositeUniforms), &values);
        glActiveTexture(TEXTURE0 + UnitImage);
        glBindTexture(TEXTURE_2D, layerTarget >= 0 ? _targets[layerTarget].Texture : _transparent);
        glActiveTexture(TEXTURE0 + UnitBackdrop);
        glBindTexture(TEXTURE_2D, blurred != 0 ? blurred : _transparent);
        glActiveTexture(TEXTURE0 + UnitCoverage);
        glBindTexture(TEXTURE_2D_ARRAY, _pathCoverage != 0 ? _pathCoverage : _pathDummyCoverage);
        glUseProgram(_compositeProgram.Handle);
        if (_compositeProgram.FirstInstance >= 0)
            glUniform1ui(_compositeProgram.FirstInstance, (uint)index);
        glDrawArraysInstanced(TRIANGLE_STRIP, 0, 4, 1);
        // Unbind the layer textures, which later passes may draw into (WebGL forbids a feedback loop).
        glBindTexture(TEXTURE_2D_ARRAY, 0);
        glActiveTexture(TEXTURE0 + UnitBackdrop);
        glBindTexture(TEXTURE_2D, 0);
        glActiveTexture(TEXTURE0 + UnitImage);
        glBindTexture(TEXTURE_2D, 0);
    }

    /// <summary>
    /// Blurs the part of a pass's target that a backdrop-blurring composite reads (see <see cref="LayerPlan.Backdrop"/>):
    /// reduced by a power of two first when the blur is large, then horizontally and vertically. Returns the pooled
    /// target holding the result and fills in where it lies, or -1 when the composite shows nothing.
    /// </summary>
    private int DrawBackdrop(Target source, PixelRect sourceRect, in LayerComposite composite, Rect clipBounds, float sigma, ref Shaders.CompositeUniforms values)
    {
        if (!LayerPlan.Backdrop(composite, clipBounds, sourceRect, sigma, out PixelRect extent, out int factor, out float reduced))
            return -1;
        int width = (extent.Width + factor - 1) / factor;
        int height = (extent.Height + factor - 1) / factor;

        Shaders.BlurUniforms pass = default;
        uint input = source.Texture;
        int inputHeight = source.Height;
        float offsetX = extent.X - sourceRect.X;
        float offsetY = extent.Y - sourceRect.Y;
        float inverseWidth = 1f / source.Width;
        float inverseHeight = 1f / source.Height;
        if (factor > 1)
        {
            int down = AcquireTarget(width, height);
            PooledTarget target = _targets[down];
            pass.SourceOffsetX = offsetX;
            pass.SourceOffsetY = FlipOffset(offsetY, inputHeight, target.Height, factor);
            pass.SourceScaleX = pass.SourceScaleY = factor;
            pass.InverseSourceWidth = inverseWidth;
            pass.InverseSourceHeight = inverseHeight;
            pass.TapCount = (uint)(factor / 2);
            DrawFullscreen(new Target(_passFramebuffer, target.Texture, target.Width, target.Height), _downsampleProgram, ref pass, input);
            input = target.Texture;
            inputHeight = target.Height;
            offsetX = offsetY = 0;
            inverseWidth = 1f / target.Width;
            inverseHeight = 1f / target.Height;
        }

        uint taps = Shaders.BlurTaps(reduced, ref pass);
        int horizontal = AcquireTarget(width, height);
        PooledTarget first = _targets[horizontal];
        pass.SourceOffsetX = offsetX;
        pass.SourceOffsetY = FlipOffset(offsetY, inputHeight, first.Height, 1);
        pass.SourceScaleX = pass.SourceScaleY = 1;
        pass.InverseSourceWidth = inverseWidth;
        pass.InverseSourceHeight = inverseHeight;
        pass.DirectionX = 1;
        pass.DirectionY = 0;
        pass.TapCount = taps;
        DrawFullscreen(new Target(_passFramebuffer, first.Texture, first.Width, first.Height), _blurProgram, ref pass, input);

        int vertical = AcquireTarget(width, height);
        PooledTarget second = _targets[vertical];
        pass.SourceOffsetX = 0;
        pass.SourceOffsetY = FlipOffset(0, first.Height, second.Height, 1);
        pass.InverseSourceWidth = 1f / first.Width;
        pass.InverseSourceHeight = 1f / first.Height;
        pass.DirectionX = 0;
        pass.DirectionY = 1;
        DrawFullscreen(new Target(_passFramebuffer, second.Texture, second.Width, second.Height), _blurProgram, ref pass, first.Texture);

        values.BackdropX = extent.X;
        values.BackdropY = extent.Y;
        values.BackdropScale = factor;
        values.BackdropWidth = second.Width;
        values.BackdropHeight = second.Height;
        return vertical;
    }

    /// <summary>
    /// The vertical source offset of a full-target pass in GL's bottom-up coordinates. A destination pixel centre
    /// reads source position p * scale + offset; with rows counted from the top (Metal, WebGPU) the offset is
    /// <paramref name="topDownOffset"/>, and counting both the destination's and the source's rows from the bottom,
    /// as gl_FragCoord and GL's render targets do, it is source height − top-down offset − destination height × scale.
    /// </summary>
    internal static float FlipOffset(float topDownOffset, int sourceHeight, int targetHeight, float scale) =>
        sourceHeight - topDownOffset - targetHeight * scale;

    /// <summary>Draws one triangle strip over the whole of a target, without blending.</summary>
    private void DrawFullscreen(Target target, Program program, ref Shaders.BlurUniforms uniforms, uint source)
    {
        BindTarget(target);
        glDisable(BLEND);
        glBindBuffer(UNIFORM_BUFFER, _blurBuffer);
        fixed (Shaders.BlurUniforms* values = &uniforms)
            glBufferSubData(UNIFORM_BUFFER, 0, sizeof(Shaders.BlurUniforms), values);
        glActiveTexture(TEXTURE0 + UnitImage);
        glBindTexture(TEXTURE_2D, source);
        glUseProgram(program.Handle);
        glDrawArraysInstanced(TRIANGLE_STRIP, 0, 4, 1);
        glBindTexture(TEXTURE_2D, 0);
    }

    /// <summary>A pooled offscreen target of at least the given size, not yet used in this frame.</summary>
    private int AcquireTarget(int width, int height)
    {
        width = Math.Min(_maxTextureSize, (width + TargetGranularity - 1) / TargetGranularity * TargetGranularity);
        height = Math.Min(_maxTextureSize, (height + TargetGranularity - 1) / TargetGranularity * TargetGranularity);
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

        uint texture;
        glGenTextures(1, &texture);
        glActiveTexture(TEXTURE0 + UnitImage);
        glBindTexture(TEXTURE_2D, texture);
        glTexStorage2D(TEXTURE_2D, 1, RGBA8, width, height);
        glBindTexture(TEXTURE_2D, 0);
        if (_targetCount == _targets.Length)
            Array.Resize(ref _targets, _targets.Length * 2);
        _targets[_targetCount] = new PooledTarget { Texture = texture, Width = width, Height = height, LastUsed = _frameNumber, InUse = true };
        return _targetCount++;
    }

    /// <summary>Makes every pooled target available to the next frame and deletes those unused for a while.</summary>
    private void ReleaseTargets()
    {
        int kept = 0;
        for (int i = 0; i < _targetCount; i++)
        {
            PooledTarget target = _targets[i];
            if (_frameNumber - target.LastUsed > TargetIdleFrames)
            {
                DeleteTexture(ref target.Texture);
                continue;
            }
            target.InUse = false;
            _targets[kept++] = target;
        }
        for (int i = kept; i < _targetCount; i++)
            _targets[i] = default;
        _targetCount = kept;
    }

    /// <summary>
    /// Binds the texture of one of the scene's arrays to its unit and uploads <paramref name="ranges"/>, in
    /// whole rows where one spans several, of the array's <paramref name="count"/> elements, each of <paramref name="elementTexels"/> texels; all of it after growing
    /// the texture when it has too few rows.
    /// </summary>
    private void Upload(ref InstanceTexture texture, uint unit, ReadOnlySpan<byte> bytes, int count, int elementTexels, SceneRanges ranges, long version)
    {
        int width = Shaders.InstanceTextureWidth;
        int texels = count * elementTexels;
        int rows = (texels + width - 1) / width;
        if (rows > texture.Rows)
        {
            DeleteTexture(ref texture.Handle);
            texture = CreateInstanceTexture(unit, rows);
            ranges = SceneRanges.All(count);
        }
        glActiveTexture(TEXTURE0 + unit);
        glBindTexture(TEXTURE_2D, texture.Handle);
        if (texels == 0)
            return;

        glPixelStorei(UNPACK_ALIGNMENT, 4);
        fixed (byte* data = bytes)
        {
            foreach ((int start, int length) in ranges)
            {
                int first = start * elementTexels, end = first + length * elementTexels;
                int row = first / width;
                if ((end - 1) / width == row)
                {
                    glTexSubImage2D(TEXTURE_2D, 0, first % width, row, end - first, 1, RGBA_INTEGER, UNSIGNED_INT, data + (long)first * 16);
                    continue;
                }

                // Whole rows in one call, then the partial last row of the array.
                end = Math.Min(texels, (end + width - 1) / width * width);
                int fullRows = end / width - row;
                int rest = end % width;
                if (fullRows > 0)
                    glTexSubImage2D(TEXTURE_2D, 0, 0, row, width, fullRows, RGBA_INTEGER, UNSIGNED_INT, data + (long)row * width * 16);
                if (rest > 0)
                    glTexSubImage2D(TEXTURE_2D, 0, 0, row + fullRows, rest, 1, RGBA_INTEGER, UNSIGNED_INT, data + (long)(row + fullRows) * width * 16);
            }
        }
        texture.Version = version;
    }

    /// <summary>Reverses the order of rows in place, with a small stack buffer.</summary>
    private static void FlipRows(Span<byte> pixels, int rowBytes, int rows)
    {
        Span<byte> chunk = stackalloc byte[256];
        for (int top = 0, bottom = rows - 1; top < bottom; top++, bottom--)
        {
            Span<byte> a = pixels.Slice(top * rowBytes, rowBytes);
            Span<byte> b = pixels.Slice(bottom * rowBytes, rowBytes);
            for (int offset = 0; offset < rowBytes; offset += chunk.Length)
            {
                int length = Math.Min(chunk.Length, rowBytes - offset);
                Span<byte> part = chunk.Slice(0, length);
                a.Slice(offset, length).CopyTo(part);
                b.Slice(offset, length).CopyTo(a.Slice(offset, length));
                part.CopyTo(b.Slice(offset, length));
            }
        }
    }
}
