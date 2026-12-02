namespace Fuju.Imaging;

/// <summary>
/// Turns encoded raster images (PNG, JPEG and whatever else the platform reads) into pixels the framework can
/// draw. Each platform supplies one as <see cref="Platform.IPlatform.ImageDecoder"/>: the system's own decoder
/// where there is one (ImageIO on macOS, WIC on Windows), <see cref="NativeImageDecoder"/> on Linux, the browser's
/// on the web. Every platform must decode PNG and JPEG.
/// </summary>
/// <remarks>
/// <para>
/// <b>Threads.</b> Both methods are called on thread-pool threads, never on the UI thread, and may be called
/// concurrently from several threads; an implementation keeps no per-call state in fields. They are synchronous:
/// the caller is already off the UI thread, and a decode is CPU work.
/// </para>
/// <para>
/// <b>Size.</b> <see cref="Decode"/> decodes at the smallest size, keeping the aspect ratio, that covers the
/// requested size in both dimensions, and never larger than the image itself; see
/// <see cref="ImagePixels.CoverSize"/>. A decoder that can only decode at a few sizes (a JPEG decoder's 1/2, 1/4,
/// 1/8 DCT scaling, say) decodes at the nearest larger one and may return that, or resample to the exact size;
/// it never returns less than the covering size unless the image is smaller.
/// </para>
/// <para>
/// <b>Pixels.</b> The result is 8-bit RGBA with premultiplied alpha, rows top to bottom, no padding: what
/// <see cref="Graphics.Bitmap"/> takes. Orientation metadata (EXIF, or the format's own) is applied, so the
/// pixels are upright and the reported sizes are those of the upright image. Colours are converted to the
/// framework's working space, which is sRGB (the scene's colours are sRGB values blended in gamma space on an
/// 8-bit target): an image with an embedded profile or gamma is converted to sRGB; a wide-gamut image (Display
/// P3, Adobe RGB, Rec. 2020) is converted to sRGB with out-of-gamut colours clipped, losing the colours sRGB
/// cannot show; an HDR image is tone-mapped to standard dynamic range where the system decoder can do it,
/// otherwise its SDR base (gain-map formats) or its clipped values are used. Each implementation documents
/// which of these it does.
/// </para>
/// <para>
/// <b>Animation.</b> An animated image (GIF, APNG, animated WebP, HEICS) returns every frame, each fully
/// composited onto the canvas as it is shown (disposal and blending already applied), with how long it shows.
/// A still image returns one frame.
/// </para>
/// <para>
/// <b>Failure.</b> Data that is not an image the decoder reads, or that is damaged, throws
/// <see cref="ImageDecodeException"/>; nothing else escapes, whatever the input.
/// </para>
/// </remarks>
public interface IImageDecoder
{
    /// <summary>Reads an image's header: its upright size and whether it is animated. Called on a thread-pool thread.</summary>
    /// <param name="data">The whole encoded file.</param>
    /// <exception cref="ImageDecodeException">The data is not an image this decoder reads, or is damaged.</exception>
    ImageInfo ReadInfo(ReadOnlySpan<byte> data);

    /// <summary>Decodes an image at a requested size. Called on a thread-pool thread.</summary>
    /// <param name="data">The whole encoded file.</param>
    /// <param name="desiredSize">
    /// The size, in pixels of the upright image, the result must cover in both dimensions (see the remarks); a
    /// zero or negative dimension places no demand on that dimension, and <c>default</c> asks for the full size.
    /// </param>
    /// <param name="cancellationToken">Checked between frames and, where the decoder allows, during one.</param>
    /// <exception cref="ImageDecodeException">The data is not an image this decoder reads, or is damaged.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    DecodedImage Decode(ReadOnlySpan<byte> data, PixelSize desiredSize, CancellationToken cancellationToken);

    /// <summary>
    /// Whether this decoder executes asynchronously via <see cref="ReadInfoAsync"/> and <see cref="DecodeAsync"/>
    /// rather than blocking on a background worker thread.
    /// </summary>
    bool IsAsynchronous => false;

    /// <summary>Reads an image's header asynchronously: its upright size and whether it is animated.</summary>
    /// <param name="data">The whole encoded file.</param>
    /// <param name="cancellationToken">Token monitored for cancellation.</param>
    /// <exception cref="ImageDecodeException">The data is not an image this decoder reads, or is damaged.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    ValueTask<ImageInfo> ReadInfoAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return new ValueTask<ImageInfo>(ReadInfo(data.Span));
    }

    /// <summary>Decodes an image asynchronously at a requested size.</summary>
    /// <param name="data">The whole encoded file.</param>
    /// <param name="desiredSize">
    /// The size, in pixels of the upright image, the result must cover in both dimensions (see the remarks); a
    /// zero or negative dimension places no demand on that dimension, and <c>default</c> asks for the full size.
    /// </param>
    /// <param name="cancellationToken">Checked between frames and, where the decoder allows, during one.</param>
    /// <exception cref="ImageDecodeException">The data is not an image this decoder reads, or is damaged.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    ValueTask<DecodedImage> DecodeAsync(ReadOnlyMemory<byte> data, PixelSize desiredSize, CancellationToken cancellationToken)
        => new ValueTask<DecodedImage>(Decode(data.Span, desiredSize, cancellationToken));
}

/// <summary>What an image's header says: its upright size and whether it is animated.</summary>
public readonly struct ImageInfo : IEquatable<ImageInfo>
{
    /// <summary>Creates an image header.</summary>
    /// <param name="Width">The width of the upright image, in pixels.</param>
    /// <param name="Height">The height of the upright image, in pixels.</param>
    /// <param name="IsAnimated">Whether the image has more than one frame to animate.</param>
    public ImageInfo(int Width, int Height, bool IsAnimated)
    {
        this.Width = Width;
        this.Height = Height;
        this.IsAnimated = IsAnimated;
    }

    /// <summary>The width of the upright image (orientation applied), in pixels.</summary>
    public int Width { get; init; }

    /// <summary>The height of the upright image (orientation applied), in pixels.</summary>
    public int Height { get; init; }

    /// <summary>Whether the image has more than one frame to animate.</summary>
    public bool IsAnimated { get; init; }

    /// <inheritdoc/>
    public bool Equals(ImageInfo other) => Width == other.Width && Height == other.Height && IsAnimated == other.IsAnimated;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ImageInfo other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Width, Height, IsAnimated);

    /// <summary>Whether two headers are equal.</summary>
    public static bool operator ==(ImageInfo left, ImageInfo right) => left.Equals(right);

    /// <summary>Whether two headers differ.</summary>
    public static bool operator !=(ImageInfo left, ImageInfo right) => !left.Equals(right);
}

/// <summary>One frame of a decoded image: its pixels and how long it shows.</summary>
public sealed class ImageFrame
{
    /// <summary>Creates a frame.</summary>
    /// <param name="pixels">
    /// The pixels, premultiplied RGBA, rows top to bottom, as large as the image's <see cref="DecodedImage.Width"/>
    /// by <see cref="DecodedImage.Height"/>. Taken over, not copied.
    /// </param>
    /// <param name="durationMilliseconds">How long the frame shows, in milliseconds; zero for a still image.</param>
    public ImageFrame(byte[] pixels, int durationMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        ArgumentOutOfRangeException.ThrowIfNegative(durationMilliseconds);
        Pixels = pixels;
        DurationMilliseconds = durationMilliseconds;
    }

    /// <summary>The pixels: premultiplied RGBA, rows top to bottom, no padding.</summary>
    public byte[] Pixels { get; }

    /// <summary>
    /// How long the frame shows, in milliseconds; zero for a still image. Decoders apply the browsers' rule to
    /// very short delays (<see cref="ImagePixels.FrameDuration"/>), so in an animation this is never 10 or less.
    /// </summary>
    public int DurationMilliseconds { get; }
}

/// <summary>A decoded image: upright, premultiplied RGBA frames at the size decoded, and the image's full size.</summary>
public sealed class DecodedImage
{
    /// <summary>Creates a decoded image.</summary>
    /// <param name="width">The width of the frames, in pixels.</param>
    /// <param name="height">The height of the frames, in pixels.</param>
    /// <param name="intrinsicWidth">The width of the whole upright image in the file, in pixels.</param>
    /// <param name="intrinsicHeight">The height of the whole upright image in the file, in pixels.</param>
    /// <param name="frames">One frame for a still image; every frame, composited, for an animation.</param>
    /// <param name="loopCount">How many times an animation plays; zero for forever. One for a still image.</param>
    public DecodedImage(int width, int height, int intrinsicWidth, int intrinsicHeight, ImageFrame[] frames, int loopCount = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(intrinsicWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(intrinsicHeight);
        ArgumentNullException.ThrowIfNull(frames);
        ArgumentOutOfRangeException.ThrowIfZero(frames.Length);
        ArgumentOutOfRangeException.ThrowIfNegative(loopCount);
        long bytes = (long)width * height * 4;
        foreach (ImageFrame frame in frames)
        {
            ArgumentNullException.ThrowIfNull(frame, nameof(frames));
            if (frame.Pixels.LongLength != bytes)
                throw new ArgumentException("Every frame must hold width * height * 4 bytes.", nameof(frames));
        }

        Width = width;
        Height = height;
        IntrinsicWidth = intrinsicWidth;
        IntrinsicHeight = intrinsicHeight;
        Frames = frames;
        LoopCount = loopCount;
    }

    /// <summary>The width of the frames, in pixels.</summary>
    public int Width { get; }

    /// <summary>The height of the frames, in pixels.</summary>
    public int Height { get; }

    /// <summary>The width of the whole upright image in the file, in pixels.</summary>
    public int IntrinsicWidth { get; }

    /// <summary>The height of the whole upright image in the file, in pixels.</summary>
    public int IntrinsicHeight { get; }

    /// <summary>How the decoded size relates to the image's: <see cref="Width"/> over <see cref="IntrinsicWidth"/>, at most one.</summary>
    public float Scale => (float)Width / IntrinsicWidth;

    /// <summary>The frames: one for a still image.</summary>
    public ImageFrame[] Frames { get; }

    /// <summary>Whether there is more than one frame.</summary>
    public bool IsAnimated => Frames.Length > 1;

    /// <summary>How many times an animation plays; zero for forever. One for a still image.</summary>
    public int LoopCount { get; }

    /// <summary>The bytes the frames hold.</summary>
    public long ByteCount => (long)Width * Height * 4 * Frames.Length;
}

/// <summary>The data is not an image the decoder reads, or is damaged.</summary>
public sealed class ImageDecodeException : Exception
{
    /// <summary>Creates the exception.</summary>
    public ImageDecodeException()
        : base("The data is not an image that can be decoded.")
    {
    }

    /// <summary>Creates the exception with a message.</summary>
    public ImageDecodeException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and the failure behind it.</summary>
    public ImageDecodeException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
