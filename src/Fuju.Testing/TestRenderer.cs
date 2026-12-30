using Fuju.Graphics;

namespace Fuju.Testing;

/// <summary>
/// The renderer of a <see cref="TestWindow"/>: it records what the core asks of it (the last scene, the clear
/// colour, counts, every texture's contents) and draws only when a test captures the window.
/// </summary>
/// <remarks>
/// <para>
/// By default captures are drawn by a <see cref="SoftwareRenderer"/> that is created on the first capture and reads
/// the textures kept here, so a window that is never captured costs no drawing and no second copy of its textures.
/// With a capture renderer given (<see cref="TestOptions.CreateRenderer"/>, such as a platform's offscreen GPU
/// renderer), texture calls go to it as they happen.
/// </para>
/// <para>
/// A frame allocates nothing. A capture draws the last rendered scene, which the window keeps unchanged until its
/// next frame.
/// </para>
/// </remarks>
public sealed class TestRenderer : IRenderer
{
    private readonly IRenderer? _capture;
    private readonly int _maxTextureSize;
    private readonly Dictionary<uint, TextureContents> _textures = [];
    private SoftwareRenderer? _software;
    private uint _nextTexture = 1;

    /// <summary>Creates a renderer whose captures are drawn by a <see cref="SoftwareRenderer"/>.</summary>
    /// <param name="maxTextureSize">The largest texture dimension to report.</param>
    public TestRenderer(int maxTextureSize = 8192)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxTextureSize);
        _maxTextureSize = maxTextureSize;
    }

    /// <summary>Creates a renderer that captures through another, which owns the textures.</summary>
    /// <param name="capture">The renderer that draws captures; disposed with this one.</param>
    public TestRenderer(IRenderer capture)
    {
        ArgumentNullException.ThrowIfNull(capture);
        _capture = capture;
        _maxTextureSize = capture.MaxTextureSize;
    }

    /// <summary>The renderer that draws captures: the one given, or the software renderer once something has been captured.</summary>
    public IRenderer? CaptureRenderer => _capture ?? _software;

    /// <inheritdoc/>
    public int MaxTextureSize => _maxTextureSize;

    /// <inheritdoc/>
    public bool SupportsMipmaps => _capture?.SupportsMipmaps ?? false;

    /// <inheritdoc/>
    public bool SupportsEffect(EffectShader shader) =>
        _capture is not null
            ? _capture.SupportsEffect(shader)
            : ReferenceEquals(shader, BlendModes.Shader) || ReferenceEquals(shader, LayerOperators.Shader);

    /// <inheritdoc/>
    public NativeGraphicsDevice NativeDevice =>
        _capture is not null ? _capture.NativeDevice : new NativeGraphicsDevice(NativeGraphicsApi.Software, 1, 0);

    /// <inheritdoc/>
    public bool SupportsExternalTexture(ExternalTextureKind kind) =>
        _capture is not null ? _capture.SupportsExternalTexture(kind) : kind == ExternalTextureKind.SoftwarePixels;

    /// <inheritdoc/>
    public ulong[] GetDmaBufModifiers(ExternalTexturePixelFormat pixelFormat) => _capture?.GetDmaBufModifiers(pixelFormat) ?? [];

    /// <summary>The number of <see cref="ImportExternalTexture"/> calls.</summary>
    public int ExternalTextureImportCount { get; private set; }

    /// <summary>The number of <see cref="ReplaceExternalTexture"/> calls.</summary>
    public int ExternalTextureReplaceCount { get; private set; }

    /// <summary>The surface size in device pixels, which the window sets as a platform does.</summary>
    public PixelSize SurfaceSize { get; internal set; }

    /// <summary>The last scene rendered, or <see langword="null"/> before the first frame.</summary>
    public Scene? LastScene { get; private set; }

    /// <summary>The colour the last frame was cleared to.</summary>
    public Color LastClear { get; private set; }

    /// <summary>The number of frames rendered.</summary>
    public int RenderCount { get; private set; }

    /// <summary>The number of <see cref="UpdateTexture"/> calls.</summary>
    public int UploadCount { get; private set; }

    /// <summary>
    /// The number of <see cref="IRenderer.Resize"/> calls. The core never resizes a window's renderer (the platform
    /// owns the surface), so this stays zero in a correct program.
    /// </summary>
    public int ResizeCalls { get; private set; }

    /// <summary>The number of textures that exist.</summary>
    public int LiveTextures => _textures.Count;

    /// <inheritdoc/>
    public void Resize(PixelSize size)
    {
        SurfaceSize = size;
        ResizeCalls++;
    }

    /// <inheritdoc/>
    public void Render(Scene scene, Color clear)
    {
        LastScene = scene;
        LastClear = clear;
        RenderCount++;
        _lastDamage.Clear();
        LastFrameWasPartial = false;
        if (KeepsPresentedFrame)
            Presenter().Render(scene, clear);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Records the scene and its damage. With <see cref="KeepsPresentedFrame"/>, also draws the frame as a GPU renderer
    /// does, into one of <see cref="PresentedBufferCount"/> buffers in turn, only where it differs from what that buffer
    /// holds, for <see cref="CapturePresented"/>.
    /// </remarks>
    public void Render(Scene scene, Color clear, FrameDamage damage)
    {
        LastScene = scene;
        LastClear = clear;
        RenderCount++;
        _lastDamage.Clear();
        foreach (PixelRect rect in damage.Rects)
            _lastDamage.Add(rect);
        LastFrameWasPartial = !damage.IsWhole;
        if (damage.IsUnchanged)
            UnchangedRenderCount++;
        else if (!damage.IsWhole)
            PartialRenderCount++;
        if (KeepsPresentedFrame)
            Presenter().Render(scene, clear, damage);
    }

    /// <summary>
    /// Whether the last frame came with its damage (<see cref="IRenderer.Render(Scene, Color, FrameDamage)"/>) and was not
    /// whole: then <see cref="LastDamage"/> lists the rectangles it changes, none if it changed nothing.
    /// </summary>
    public bool LastFrameWasPartial { get; private set; }

    /// <summary>The rectangles the last frame changed since the one before it, in device pixels (see <see cref="LastFrameWasPartial"/>).</summary>
    public IReadOnlyList<PixelRect> LastDamage => _lastDamage;

    /// <summary>The number of frames that changed some rectangles, not all of the surface.</summary>
    public int PartialRenderCount { get; private set; }

    /// <summary>The number of frames that changed nothing on the surface.</summary>
    public int UnchangedRenderCount { get; private set; }

    /// <summary>
    /// How many buffers <see cref="KeepsPresentedFrame"/> draws into in turn, as a swap chain whose buffers keep their
    /// contents (see <see cref="SoftwareRenderer.BufferCount"/>): one, the default, keeps the last frame.
    /// </summary>
    public int PresentedBufferCount { get; set; } = 1;

    /// <summary>
    /// Whether every frame is also drawn as a renderer that keeps what it drew presents it: into one of
    /// <see cref="PresentedBufferCount"/> buffers, only where the frame differs from what that buffer held. <see cref="CapturePresented"/> returns
    /// the result, which must equal <see cref="Capture"/> (every frame drawn whole) if the damage was right. Off by
    /// default: it draws every frame in software.
    /// </summary>
    public bool KeepsPresentedFrame { get; set; }

    /// <summary>The surface as the frames rendered since <see cref="KeepsPresentedFrame"/> was set have left it.</summary>
    /// <exception cref="InvalidOperationException">No frame was rendered while <see cref="KeepsPresentedFrame"/> was set.</exception>
    public Image CapturePresented()
    {
        if (_presenter is not { HasFrame: true } presenter)
            throw new InvalidOperationException("No frame has been presented while KeepsPresentedFrame was set.");
        return presenter.CaptureFrame();
    }

    private readonly List<PixelRect> _lastDamage = [];
    private SoftwareRenderer? _presenter;

    private SoftwareRenderer Presenter()
    {
        _presenter ??= new SoftwareRenderer(_maxTextureSize);
        if (_presenter.BufferCount != PresentedBufferCount)
            _presenter.BufferCount = PresentedBufferCount;
        _presenter.ShareTextures(_textures);
        _presenter.Resize(SurfaceSize);
        return _presenter;
    }

    /// <summary>
    /// The last scene drawn offscreen through <see cref="RenderToPixels"/> (a drag image, say), or
    /// <see langword="null"/>. The core does not reuse such a scene, so it stays as it was drawn.
    /// </summary>
    public Scene? LastOffscreenScene { get; private set; }

    /// <summary>The size of the last offscreen render, in device pixels.</summary>
    public PixelSize LastOffscreenSize { get; private set; }

    /// <summary>The number of <see cref="RenderToPixels"/> calls.</summary>
    public int OffscreenRenderCount { get; private set; }

    /// <inheritdoc/>
    public void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba)
    {
        LastOffscreenScene = scene;
        LastOffscreenSize = size;
        OffscreenRenderCount++;
        Capturer().RenderToPixels(scene, size, clear, rgba);
    }

    /// <summary>Draws the last rendered scene at the surface size.</summary>
    /// <exception cref="InvalidOperationException">Nothing has been rendered yet.</exception>
    public Image Capture()
    {
        Scene scene = LastScene ?? throw new InvalidOperationException("Nothing has been rendered yet.");
        PixelSize size = SurfaceSize;
        var pixels = new byte[size.Width * size.Height * 4];
        Capturer().RenderToPixels(scene, size, LastClear, pixels);
        return new Image(size.Width, size.Height, pixels);
    }

    /// <inheritdoc/>
    public TextureId CreateTexture(PixelSize size, TextureFormat format)
    {
        if (_capture is not null)
            return Track(_capture.CreateTexture(size, format), size, format);
        if (size.Width <= 0 || size.Height <= 0 || size.Width > _maxTextureSize || size.Height > _maxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(size), "Texture dimensions must be between 1 and MaxTextureSize.");
        return Track(new TextureId(_nextTexture++), size, format);
    }

    /// <inheritdoc/>
    public TextureId CreateTexture(PixelSize size, TextureFormat format, bool mipmapped)
    {
        if (_capture is not null)
            return Track(_capture.CreateTexture(size, format, mipmapped), size, format);
        if (mipmapped)
            throw new NotSupportedException("The software renderer does not support mipmapped textures.");
        return CreateTexture(size, format);
    }

    /// <inheritdoc/>
    public TextureId ImportExternalTexture(in ExternalTextureDescriptor descriptor)
    {
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));
        if (!SupportsExternalTexture(descriptor.Kind))
            throw new NotSupportedException("Unsupported external texture kind for test renderer.");
        if (descriptor.Sync.Kind != ExternalTextureSyncKind.None)
            throw new NotSupportedException("The test renderer cannot synchronise a surface with a keyed mutex or a fence; only Direct3D 11 can.");

        ExternalTextureImportCount++;
        TextureFormat format = TextureFormat.Rgba8Premultiplied;
        PixelSize size = new(descriptor.Width, descriptor.Height);

        if (_capture is not null)
            return Track(_capture.ImportExternalTexture(in descriptor), size, format, isExternal: true);
        if (descriptor.Width > _maxTextureSize || descriptor.Height > _maxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(descriptor), "Texture dimensions exceed MaxTextureSize.");

        // A software surface is read where it is, at a capture, as a GPU renderer samples a shared one: nothing is copied.
        var contents = new TextureContents(size, format, [], isExternal: true);
        contents.Bind(in descriptor);
        TextureId id = new(_nextTexture++);
        _textures[id.Value] = contents;
        return id;
    }

    /// <inheritdoc/>
    public void ReplaceExternalTexture(TextureId texture, in ExternalTextureDescriptor descriptor)
    {
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));
        if (!SupportsExternalTexture(descriptor.Kind))
            throw new NotSupportedException("Unsupported external texture kind for test renderer.");
        if (descriptor.Sync.Kind != ExternalTextureSyncKind.None)
            throw new NotSupportedException("The test renderer cannot synchronise a surface with a keyed mutex or a fence; only Direct3D 11 can.");
        if (!_textures.TryGetValue(texture.Value, out TextureContents? existing))
            throw new ArgumentException("The texture does not exist.", nameof(texture));
        if (!existing.IsExternal)
            throw new InvalidOperationException("Only external textures can be replaced via ReplaceExternalTexture.");

        ExternalTextureReplaceCount++;
        if (_capture is not null)
        {
            _capture.ReplaceExternalTexture(texture, in descriptor);
            existing.Size = new PixelSize(descriptor.Width, descriptor.Height);
            return;
        }

        if (descriptor.Width > _maxTextureSize || descriptor.Height > _maxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(descriptor), "Texture dimensions exceed MaxTextureSize.");
        existing.Bind(in descriptor);
    }

    /// <inheritdoc/>
    public bool SupportsVideoTextures => _capture?.SupportsVideoTextures ?? true;

    /// <summary>The number of frames written to video textures.</summary>
    public int VideoTextureUpdateCount { get; private set; }

    /// <inheritdoc/>
    public TextureId CreateVideoTexture(PixelSize size, VideoPixelFormat format)
    {
        if (_capture is not null)
            return Track(_capture.CreateVideoTexture(size, format), size, TextureFormat.Rgba8Premultiplied, isVideo: true, videoFormat: format);
        if (size.Width <= 0 || size.Height <= 0 || size.Width > _maxTextureSize || size.Height > _maxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(size), "Texture dimensions must be between 1 and MaxTextureSize.");
        TextureId id = Track(new TextureId(_nextTexture++), size, TextureFormat.Rgba8Premultiplied, isVideo: true, videoFormat: format);
        byte[] pixels = _textures[id.Value].Pixels;
        for (int i = 3; i < pixels.Length; i += 4)
            pixels[i] = 255;
        return id;
    }

    /// <inheritdoc/>
    /// <remarks>Converted into the texture's contents as the GPU renderers convert it, before this returns; nothing is allocated.</remarks>
    public void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, VideoColorimetry colorimetry)
    {
        if (!_textures.TryGetValue(texture.Value, out TextureContents? target) || !target.IsVideo || target.VideoFormat != VideoPixelFormat.Nv12)
            throw new ArgumentException("The texture is not an NV12 video texture.", nameof(texture));
        VideoTextureUpdateCount++;
        if (_capture is not null)
            _capture.UpdateVideoTexture(texture, luma, lumaStride, chroma, chromaStride, colorimetry);
        else
            VideoConversion.Nv12(luma, lumaStride, chroma, chromaStride, target.Size.Width, target.Size.Height, colorimetry, target.Pixels);
    }

    /// <inheritdoc/>
    /// <remarks>Converted into the texture's contents as the GPU renderers convert it, before this returns; nothing is allocated.</remarks>
    public void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> packed, int stride, VideoColorimetry colorimetry)
    {
        if (!_textures.TryGetValue(texture.Value, out TextureContents? target) || !target.IsVideo || target.VideoFormat != VideoPixelFormat.Yuy2)
            throw new ArgumentException("The texture is not a YUY2 video texture.", nameof(texture));
        VideoTextureUpdateCount++;
        if (_capture is not null)
            _capture.UpdateVideoTexture(texture, packed, stride, colorimetry);
        else
            VideoConversion.Yuy2(packed, stride, target.Size.Width, target.Size.Height, colorimetry, target.Pixels);
    }

    /// <inheritdoc/>
    public void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels)
    {
        if (BeforeNextUpdate is { } before)
        {
            BeforeNextUpdate = null;
            before();
        }

        if (!_textures.TryGetValue(texture.Value, out TextureContents? target))
            throw new ArgumentException("The texture does not exist.", nameof(texture));
        if (target.IsExternal)
            throw new InvalidOperationException("External textures cannot be updated via UpdateTexture.");
        int bytes = target.Format == TextureFormat.Alpha8 ? 1 : 4;
        if (x < 0 || y < 0 || width < 0 || height < 0 || x + width > target.Size.Width || y + height > target.Size.Height)
            throw new ArgumentOutOfRangeException(nameof(x), "The rectangle is outside the texture.");
        if (pixels.Length != width * height * bytes)
            throw new ArgumentException("The number of bytes does not match the rectangle.", nameof(pixels));
        for (int row = 0; row < height; row++)
        {
            pixels.Slice(row * width * bytes, width * bytes)
                .CopyTo(target.Pixels.AsSpan(((y + row) * target.Size.Width + x) * bytes));
        }

        _capture?.UpdateTexture(texture, x, y, width, height, pixels);
        UploadCount++;
    }

    /// <inheritdoc/>
    public void DestroyTexture(TextureId texture)
    {
        _textures.Remove(texture.Value);
        _capture?.DestroyTexture(texture);
    }

    /// <summary>
    /// Loses every texture's contents, as a renderer that moved to a new device does: each keeps its identifier and size,
    /// and its texels become a pattern no real image has (0xCD), so that whatever is not written again shows. Used by
    /// <see cref="TestWindow.SimulateRendererReset"/>; textures of a capture renderer given at construction are kept.
    /// </summary>
    public void LoseContents()
    {
        foreach (TextureContents texture in _textures.Values)
            texture.Pixels.AsSpan().Fill(0xCD);
        ContentsLost++;
    }

    /// <summary>Called once, then cleared, at the start of the next <see cref="UpdateTexture"/>: for a device lost in the middle of a frame.</summary>
    public Action? BeforeNextUpdate { get; set; }

    /// <summary>The number of times <see cref="LoseContents"/> ran.</summary>
    public int ContentsLost { get; private set; }

    /// <summary>A texture's contents as uploaded so far.</summary>
    /// <exception cref="KeyNotFoundException">The texture does not exist.</exception>
    public TextureContents GetTexture(TextureId texture) => _textures[texture.Value];

    /// <inheritdoc/>
    public void Dispose()
    {
        _textures.Clear();
        _capture?.Dispose();
        _software?.Dispose();
        _software = null;
        _presenter?.Dispose();
        _presenter = null;
    }

    private IRenderer Capturer()
    {
        if (_capture is not null)
            return _capture;
        _software ??= new SoftwareRenderer(_maxTextureSize);
        _software.ShareTextures(_textures);
        return _software;
    }

    private TextureId Track(TextureId id, PixelSize size, TextureFormat format, bool isExternal = false, bool isVideo = false,
        VideoPixelFormat videoFormat = VideoPixelFormat.Nv12)
    {
        int bytes = format == TextureFormat.Alpha8 ? 1 : 4;
        _textures[id.Value] = new TextureContents(size, format, isExternal ? [] : new byte[size.Width * size.Height * bytes], isExternal)
        {
            IsVideo = isVideo,
            VideoFormat = videoFormat,
        };
        return id;
    }
}

/// <summary>A texture's size, format and contents: rows top to bottom, tightly packed.</summary>
public sealed class TextureContents
{
    internal TextureContents(PixelSize size, TextureFormat format, byte[] pixels, bool isExternal = false)
    {
        Size = size;
        Format = format;
        Pixels = pixels;
        IsExternal = isExternal;
    }

    /// <summary>The size in texels.</summary>
    public PixelSize Size { get; internal set; }

    /// <summary>The pixel format: one byte per texel for <see cref="TextureFormat.Alpha8"/>, four otherwise.</summary>
    public TextureFormat Format { get; }

    /// <summary>
    /// The texels as last uploaded, rows top to bottom, tightly packed in <see cref="Format"/>; a video texture's last frame
    /// converted to RGBA. Empty for an external surface, whose texels are read where they are (<see cref="SoftwareSurface"/>).
    /// </summary>
    public byte[] Pixels { get; private set; }

    /// <summary>Whether this texture tracks an external zero-copy surface.</summary>
    public bool IsExternal { get; }

    /// <summary>Whether this is a video texture.</summary>
    public bool IsVideo { get; internal init; }

    /// <summary>How a video texture's frames are written.</summary>
    public VideoPixelFormat VideoFormat { get; internal init; }

    /// <summary>An external surface's first row, or 0.</summary>
    internal nint Surface { get; private set; }

    /// <summary>Bytes from one of <see cref="Surface"/>'s rows to the next.</summary>
    internal int Stride { get; private set; }

    /// <summary>Whether <see cref="Surface"/>'s texels are BGRA rather than RGBA.</summary>
    internal bool Bgra { get; private set; }

    /// <summary>Points the texture at the surface a descriptor names.</summary>
    internal void Bind(in ExternalTextureDescriptor descriptor)
    {
        if (descriptor.IsYuv)
        {
            // Converted now, as a GPU renderer's pass converts a written surface; the picture is Pixels.
            byte[] rgba = Pixels;
            VideoConversion.Surface(in descriptor, ref rgba);
            Pixels = rgba;
            Surface = 0;
            Size = new PixelSize(descriptor.Width, descriptor.Height);
            return;
        }

        int stride = descriptor.Stride == 0 ? descriptor.Width * 4 : descriptor.Stride;
        if (stride < descriptor.Width * 4)
            throw new ArgumentException("A surface's rows are at least four bytes a texel apart.", nameof(descriptor));
        Surface = descriptor.Handle;
        Stride = stride;
        Bgra = descriptor.PixelFormat == ExternalTexturePixelFormat.Bgra8Unorm;
        Size = new PixelSize(descriptor.Width, descriptor.Height);
    }
}
