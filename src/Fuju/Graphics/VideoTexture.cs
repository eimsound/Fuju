namespace Fuju.Graphics;

/// <summary>The matrix that turns a video's luma and chroma (Y'CbCr) into RGB.</summary>
public enum VideoColorMatrix : byte
{
    /// <summary>ITU-R BT.601: standard-definition video.</summary>
    Bt601 = 0,

    /// <summary>ITU-R BT.709: high-definition video.</summary>
    Bt709 = 1,

    /// <summary>ITU-R BT.2020 (non-constant luminance): ultra-high-definition video.</summary>
    Bt2020 = 2,
}

/// <summary>The range of a video's 8-bit samples.</summary>
public enum VideoColorRange : byte
{
    /// <summary>Limited ("TV", "studio") range: luma 16 to 235, chroma 16 to 240.</summary>
    Limited = 0,

    /// <summary>Full ("PC", "JPEG") range: 0 to 255.</summary>
    Full = 1,
}

/// <summary>How a video's Y'CbCr samples map to RGB: the matrix and the range.</summary>
public readonly struct VideoColorimetry : IEquatable<VideoColorimetry>
{
    /// <summary>Creates a colorimetry.</summary>
    /// <param name="matrix">The Y'CbCr to RGB matrix.</param>
    /// <param name="range">The range of the samples.</param>
    public VideoColorimetry(VideoColorMatrix matrix, VideoColorRange range)
    {
        Matrix = matrix;
        Range = range;
    }

    /// <summary>The Y'CbCr to RGB matrix.</summary>
    public VideoColorMatrix Matrix { get; }

    /// <summary>The range of the samples.</summary>
    public VideoColorRange Range { get; }

    /// <summary>
    /// What a video without colorimetry is taken to use: BT.709 from 720 rows up, BT.601 below, limited range (the
    /// convention of players and of GStreamer's defaults).
    /// </summary>
    /// <param name="height">The video's height, in pixels.</param>
    public static VideoColorimetry Default(int height) =>
        new(height >= 720 ? VideoColorMatrix.Bt709 : VideoColorMatrix.Bt601, VideoColorRange.Limited);

    /// <summary>
    /// Writes the 3 x 4 matrix, rows R, G and B, that takes (Y', Cb, Cr, 1), with 8-bit samples normalised to 0..1, to
    /// RGB: the range and the chroma offset are folded in. What a renderer's conversion of <see cref="VideoTexture"/>
    /// frames multiplies by.
    /// </summary>
    /// <param name="rows">Twelve values: R's four coefficients, then G's, then B's.</param>
    /// <exception cref="ArgumentException"><paramref name="rows"/> holds fewer than twelve values.</exception>
    public void ToRgbMatrix(Span<float> rows)
    {
        if (rows.Length < 12)
            throw new ArgumentException("The matrix has twelve values.", nameof(rows));

        // Source: ITU-R BT.601-7, BT.709-6 and BT.2020-2, the luma coefficients Kr and Kb of each.
        (double kr, double kb) = Matrix switch
        {
            VideoColorMatrix.Bt709 => (0.2126, 0.0722),
            VideoColorMatrix.Bt2020 => (0.2627, 0.0593),
            _ => (0.299, 0.114),
        };
        double kg = 1 - kr - kb;

        // Source: the same recommendations, 8-bit quantisation: limited range puts black at 16, white at 235 and
        // chroma between 16 and 240 around 128.
        double yScale = Range == VideoColorRange.Full ? 1 : 255.0 / 219.0;
        double yOffset = Range == VideoColorRange.Full ? 0 : 16.0 / 255.0;
        double cScale = Range == VideoColorRange.Full ? 1 : 255.0 / 224.0;
        double cOffset = 128.0 / 255.0;

        // R = Y + 2(1 - Kr) Cr; B = Y + 2(1 - Kb) Cb; G = Y - (2 Kb (1 - Kb) / Kg) Cb - (2 Kr (1 - Kr) / Kg) Cr.
        double crR = 2 * (1 - kr) * cScale;
        double cbB = 2 * (1 - kb) * cScale;
        double cbG = -2 * kb * (1 - kb) / kg * cScale;
        double crG = -2 * kr * (1 - kr) / kg * cScale;
        double y0 = -yOffset * yScale;

        Set(rows, 0, yScale, 0, crR, y0 - crR * cOffset);
        Set(rows, 4, yScale, cbG, crG, y0 - (cbG + crG) * cOffset);
        Set(rows, 8, yScale, cbB, 0, y0 - cbB * cOffset);

        static void Set(Span<float> rows, int at, double y, double cb, double cr, double constant)
        {
            rows[at] = (float)y;
            rows[at + 1] = (float)cb;
            rows[at + 2] = (float)cr;
            rows[at + 3] = (float)constant;
        }
    }

    /// <inheritdoc/>
    public bool Equals(VideoColorimetry other) => Matrix == other.Matrix && Range == other.Range;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is VideoColorimetry other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Matrix, (int)Range);

    /// <summary>Checks whether two colorimetries are equal.</summary>
    public static bool operator ==(VideoColorimetry left, VideoColorimetry right) => left.Equals(right);

    /// <summary>Checks whether two colorimetries differ.</summary>
    public static bool operator !=(VideoColorimetry left, VideoColorimetry right) => !left.Equals(right);
}

/// <summary>How a video frame's 8-bit Y'CbCr samples are laid out in memory.</summary>
public enum VideoPixelFormat : byte
{
    /// <summary>Two planes: a full-size luma plane, then a plane of interleaved Cb and Cr at half the width and half the height (4:2:0).</summary>
    Nv12 = 0,

    /// <summary>
    /// One plane of pixel pairs, four bytes a pair: Y'0, Cb, Y'1, Cr (4:2:2, chroma at full height and half the width,
    /// sited with the pair's first pixel): what USB cameras and many capture devices give.
    /// </summary>
    Yuy2 = 1,
}

/// <summary>
/// Video frames for a window's renderer, written as 8-bit NV12 planes (a full-size luma plane and a half-size plane of
/// interleaved Cb and Cr) or packed YUY2 (<see cref="VideoPixelFormat"/>) and turned into RGB on the GPU: the frames of a
/// decoder or a camera that does not hand out GPU surfaces,
/// drawn without converting their colours on the CPU. On Android a decoder's hardware buffers are drawn as they are, on
/// the GPU (<see cref="Update(nint, PixelRect, VideoColorimetry)"/>). Created with
/// <see cref="AppWindow.CreateVideoTexture"/> where <see cref="AppWindow.SupportsVideoTexture"/>; drawn with
/// <see cref="CanvasContext.DrawVideoTexture(VideoTexture, Rect, CornerRadii, float, ImageOrientation)"/>.
/// </summary>
/// <remarks>All members must be called on the UI thread.</remarks>
public sealed class VideoTexture : IDisposable
{
    private VideoTextureRegistry? _registry;
    private TextureId _textureId;
    private bool _hasTexture;
    private bool _hasFrame;
    private bool _isReset;
    private bool _disposed;

    internal VideoTexture(VideoTextureRegistry registry, TextureId textureId, int width, int height, VideoPixelFormat format)
    {
        _registry = registry;
        _textureId = textureId;
        _hasTexture = true;
        Width = width;
        Height = height;
        Format = format;
    }

    /// <summary>How the frames written with <c>Update</c> are laid out.</summary>
    public VideoPixelFormat Format { get; }

    /// <summary>The width of the frames, in pixels.</summary>
    public int Width { get; }

    /// <summary>The height of the frames, in pixels.</summary>
    public int Height { get; }

    /// <summary>Whether the renderer lost its textures (a GPU device reset); a new texture is needed.</summary>
    public bool IsReset => _isReset;

    /// <summary>Whether the texture has been disposed.</summary>
    public bool IsDisposed => _disposed;

    /// <summary>Raised when the window's renderer resets and the texture can no longer be drawn.</summary>
    public event Action? Reset;

    /// <summary>
    /// Writes the next frame. The planes are copied before this returns; the frame is converted on the GPU before the
    /// window next draws, and the window draws the texture again.
    /// </summary>
    /// <param name="luma">The Y' plane: <see cref="Height"/> rows of <see cref="Width"/> samples.</param>
    /// <param name="lumaStride">Bytes from one luma row to the next, at least <see cref="Width"/>.</param>
    /// <param name="chroma">The Cb Cr plane: (Height + 1) / 2 rows of (Width + 1) / 2 pairs, Cb first.</param>
    /// <param name="chromaStride">Bytes from one chroma row to the next, at least twice the pairs per row.</param>
    /// <param name="colorimetry">How the samples map to RGB.</param>
    /// <exception cref="ObjectDisposedException">The texture has been disposed.</exception>
    /// <exception cref="InvalidOperationException">The texture was reset with the renderer, or its frames are not NV12.</exception>
    /// <exception cref="ArgumentException">A plane is smaller than its rows and stride require.</exception>
    public void Update(ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, VideoColorimetry colorimetry)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_isReset || !_hasTexture)
            throw new InvalidOperationException("The video texture was reset with the renderer; create another.");
        if (Format != VideoPixelFormat.Nv12)
            throw new InvalidOperationException("The video texture's frames are not NV12.");

        int chromaWidth = (Width + 1) / 2, chromaHeight = (Height + 1) / 2;
        if (lumaStride < Width || luma.Length < (long)lumaStride * (Height - 1) + Width)
            throw new ArgumentException("The luma plane is smaller than its rows and stride require.", nameof(luma));
        if (chromaStride < chromaWidth * 2 || chroma.Length < (long)chromaStride * (chromaHeight - 1) + chromaWidth * 2)
            throw new ArgumentException("The chroma plane is smaller than its rows and stride require.", nameof(chroma));

        VideoTextureRegistry registry = _registry ?? throw new ObjectDisposedException(nameof(VideoTexture));
        registry.Update(_textureId, luma, lumaStride, chroma, chromaStride, colorimetry);
        _hasFrame = true;
    }

    /// <summary>
    /// Writes the next frame of packed YUY2 samples. They are copied before this returns; the frame is converted on the
    /// GPU before the window next draws, and the window draws the texture again.
    /// </summary>
    /// <param name="packed">
    /// <see cref="Height"/> rows of (Width + 1) / 2 pixel pairs, four bytes a pair: Y'0, Cb, Y'1, Cr.
    /// </param>
    /// <param name="stride">Bytes from one row to the next, at least four bytes a pair.</param>
    /// <param name="colorimetry">How the samples map to RGB.</param>
    /// <exception cref="ObjectDisposedException">The texture has been disposed.</exception>
    /// <exception cref="InvalidOperationException">The texture was reset with the renderer, or its frames are not YUY2.</exception>
    /// <exception cref="ArgumentException">The samples are fewer than their rows and stride require.</exception>
    public void Update(ReadOnlySpan<byte> packed, int stride, VideoColorimetry colorimetry)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_isReset || !_hasTexture)
            throw new InvalidOperationException("The video texture was reset with the renderer; create another.");
        if (Format != VideoPixelFormat.Yuy2)
            throw new InvalidOperationException("The video texture's frames are not YUY2.");

        int rowBytes = (Width + 1) / 2 * 4;
        if (stride < rowBytes || packed.Length < (long)stride * (Height - 1) + rowBytes)
            throw new ArgumentException("The samples are fewer than their rows and stride require.", nameof(packed));

        VideoTextureRegistry registry = _registry ?? throw new ObjectDisposedException(nameof(VideoTexture));
        registry.Update(_textureId, packed, stride, colorimetry);
        _hasFrame = true;
    }

    /// <summary>
    /// Draws the next frame from an Android hardware buffer, on the GPU and without a copy through the CPU, where
    /// <see cref="AppWindow.SupportsVideoHardwareBuffers"/> is set: a decoder's output through an <c>AImageReader</c>
    /// made with <c>AHARDWAREBUFFER_USAGE_GPU_SAMPLED_IMAGE</c>, in whatever format the decoder chose. The visible part
    /// is scaled to the texture's size; the window draws the texture again.
    /// </summary>
    /// <param name="hardwareBuffer">The <c>AHardwareBuffer*</c>, which must stay valid until this returns.</param>
    /// <param name="visible">The part of the buffer that is the frame, in the buffer's pixels (a decoder's crop).</param>
    /// <param name="colorimetry">How the buffer's Y'CbCr samples map to RGB (not used for a buffer of RGB pixels).</param>
    /// <returns>
    /// A sync file descriptor, which the caller now owns, that signals when the GPU has finished reading the buffer;
    /// or -1 when it has already finished. Give it to the producer with the buffer (<c>AImage_deleteAsync</c>), or wait
    /// for it and close it.
    /// </returns>
    /// <exception cref="ObjectDisposedException">The texture has been disposed.</exception>
    /// <exception cref="InvalidOperationException">The texture was reset with the renderer, or the buffer could not be
    /// imported.</exception>
    /// <exception cref="NotSupportedException"><see cref="AppWindow.SupportsVideoHardwareBuffers"/> is not set.</exception>
    public int Update(nint hardwareBuffer, PixelRect visible, VideoColorimetry colorimetry)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_isReset || !_hasTexture)
            throw new InvalidOperationException("The video texture was reset with the renderer; create another.");
        VideoTextureRegistry registry = _registry ?? throw new ObjectDisposedException(nameof(VideoTexture));
        int fence = registry.Update(_textureId, hardwareBuffer, visible, colorimetry);
        _hasFrame = true;
        return fence;
    }

    internal bool TryGetDrawable(out TextureId textureId)
    {
        textureId = _textureId;
        return !_disposed && !_isReset && _hasTexture && _hasFrame;
    }

    internal void OnRendererReset(IRenderer renderer)
    {
        if (_disposed)
            return;
        if (_hasTexture)
            renderer.DestroyTexture(_textureId);
        _hasTexture = false;
        _hasFrame = false;
        _textureId = default;
        _isReset = true;
        Reset?.Invoke();
    }

    internal void DisposeFromRegistry(IRenderer renderer)
    {
        if (_disposed)
            return;
        _disposed = true;
        Reset = null;
        _registry = null;
        if (_hasTexture)
            renderer.DestroyTexture(_textureId);
        _hasTexture = false;
        _textureId = default;
    }

    /// <summary>Releases the texture.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        Reset = null;
        VideoTextureRegistry? registry = _registry;
        _registry = null;
        bool hasTexture = _hasTexture;
        TextureId id = _textureId;
        _hasTexture = false;
        _textureId = default;
        registry?.Release(this, hasTexture, id);
    }
}

/// <summary>A window's video textures: created, written, reset with the renderer and released with the window.</summary>
internal sealed class VideoTextureRegistry : IDisposable
{
    private readonly IRenderer _renderer;
    private readonly List<VideoTexture> _textures = [];
    private bool _disposed;

    /// <param name="renderer">The window's renderer, through the tracking renderer that records what changed.</param>
    public VideoTextureRegistry(IRenderer renderer)
    {
        _renderer = renderer;
    }

    public bool IsSupported => !_disposed && _renderer.SupportsVideoTextures;

    public VideoTexture Create(int width, int height, VideoPixelFormat format = VideoPixelFormat.Nv12)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_renderer.SupportsVideoTextures)
            throw new NotSupportedException("This window's renderer does not draw video textures.");
        TextureId id = _renderer.CreateVideoTexture(new PixelSize(width, height), format);
        var texture = new VideoTexture(this, id, width, height, format);
        _textures.Add(texture);
        return texture;
    }

    public void Update(TextureId id, ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, VideoColorimetry colorimetry)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _renderer.UpdateVideoTexture(id, luma, lumaStride, chroma, chromaStride, colorimetry);
    }

    public void Update(TextureId id, ReadOnlySpan<byte> packed, int stride, VideoColorimetry colorimetry)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _renderer.UpdateVideoTexture(id, packed, stride, colorimetry);
    }

    public bool IsHardwareBufferSupported => !_disposed && _renderer.SupportsVideoHardwareBuffers;

    public int Update(TextureId id, nint hardwareBuffer, PixelRect visible, VideoColorimetry colorimetry)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _renderer.UpdateVideoTexture(id, hardwareBuffer, visible, colorimetry);
    }

    public void Release(VideoTexture texture, bool hasTexture, TextureId id)
    {
        _textures.Remove(texture);
        if (!_disposed && hasTexture)
            _renderer.DestroyTexture(id);
    }

    public void ResetContents()
    {
        if (_disposed || _textures.Count == 0)
            return;
        foreach (VideoTexture texture in _textures.ToArray())
            texture.OnRendererReset(_renderer);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        VideoTexture[] snapshot = _textures.ToArray();
        _textures.Clear();
        foreach (VideoTexture texture in snapshot)
            texture.DisposeFromRegistry(_renderer);
    }
}
