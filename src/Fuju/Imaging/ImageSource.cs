using System.Reflection;
using Fuju.Platform;

namespace Fuju.Imaging;

/// <summary>
/// Where an image comes from and what kind it is: a raster image (PNG, JPEG and whatever else the platform decodes),
/// made with the factories here, or an SVG document, made with <see cref="SvgSource"/>'s. Shown with <c>UI.Image</c>.
/// </summary>
/// <remarks>
/// <para>
/// Sources are values: two sources of the same kind made from the same path, resource, address or key are equal,
/// and share the cache of decoded images. Making a source reads nothing; the image is read and decoded off the UI
/// thread when a node first needs it, at the size it is shown.
/// </para>
/// <para>
/// <b>High-DPI variants.</b> A file or embedded resource named <c>logo.png</c> may have variants for higher display
/// scales beside it, named <c>logo@2x.png</c>, <c>logo@3x.png</c> and <c>logo@4x.png</c>. On a display of scale
/// <c>s</c> the variant with the smallest scale of at least <c>s</c> is read, else the largest there is; an image
/// read from a variant of scale <c>n</c> is <c>1/n</c> as large in logical pixels as in pixels. A name that already
/// ends in <c>@2x</c> (and so on) is read as it is, at that scale. Other sources have scale 1: an image of 200 by 100
/// pixels is 200 by 100 logical pixels. Resolution metadata in the file (DPI) is ignored: scale comes from the name.
/// </para>
/// <para>
/// Which kind a source is decides what an application links: a raster source keeps the platform's decoder, an SVG
/// source resvg (about 1.4 to 2.9 MB of native code, depending on the system and on <c>FujuSvgText</c>), a URL source
/// the HTTP client (about 3.3 to 3.9 MB). The kind is never guessed from a
/// file name or the data, so an application that shows only PNG files carries no SVG renderer.
/// </para>
/// </remarks>
public abstract class ImageSource : IEquatable<ImageSource>
{
    private protected ImageSource(ImageData data)
    {
        Data = data;
    }

    internal ImageData Data { get; }

    /// <summary>What identifies the content: a path, resource name, address or key, with the kind.</summary>
    internal string Key => Data.Key;

    /// <summary>A raster image in a file.</summary>
    /// <param name="path">The file's path; relative paths are resolved against the application's base directory.</param>
    public static ImageSource File(string path) => new RasterSource(new FileData(path));

    /// <summary>A raster image held in memory.</summary>
    /// <param name="data">The encoded file; not copied, so it must not change while the source is in use.</param>
    /// <param name="key">
    /// Identifies the content for the cache: sources with equal keys are the same image. <see langword="null"/>
    /// makes the source equal only to itself.
    /// </param>
    public static ImageSource FromBytes(ReadOnlyMemory<byte> data, string? key = null) => new RasterSource(new BytesData(data, key));

    /// <summary>A raster image read from a stream, which is opened, read to the end and disposed off the UI thread.</summary>
    /// <param name="open">Opens the stream; called on a thread-pool thread, once per load.</param>
    /// <param name="key">Identifies the content for the cache: sources with equal keys are the same image.</param>
    public static ImageSource FromStream(Func<Stream> open, string key) => new RasterSource(new StreamData(open, key));

    /// <summary>A raster image embedded in an assembly as a manifest resource.</summary>
    /// <param name="assembly">The assembly, for example <c>typeof(MyApp).Assembly</c>.</param>
    /// <param name="name">The resource's manifest name, for example <c>MyApp.Images.logo.png</c>.</param>
    public static ImageSource FromResource(Assembly assembly, string name) => new RasterSource(new ResourceData(assembly, name));

    /// <summary>A raster image downloaded from an <c>http</c> or <c>https</c> address with the base library's HTTP client.</summary>
    /// <remarks>
    /// The download is cancelled with the load. The encoded bytes are kept, within the cache's budget, so that a
    /// larger decode does not download again. Only an application that calls this links the HTTP client.
    /// </remarks>
    public static ImageSource FromUri(Uri uri) => new RasterSource(new UriData(uri));

    /// <summary>Reads the header: the upright size in pixels and whether the image is animated. Off the UI thread.</summary>
    internal abstract SourceInfo ReadInfo(ReadOnlySpan<byte> data, IPlatform? platform);

    /// <summary>Whether this source decodes asynchronously via <see cref="ReadInfoAsync"/> and <see cref="DecodeAsync"/>.</summary>
    internal virtual bool UsesAsyncDecoder(IPlatform? platform) => false;

    /// <summary>Reads the header asynchronously: the upright size in pixels and whether the image is animated.</summary>
    internal virtual ValueTask<SourceInfo> ReadInfoAsync(ReadOnlyMemory<byte> data, IPlatform? platform, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return new ValueTask<SourceInfo>(ReadInfo(data.Span, platform));
    }

    /// <summary>
    /// Decodes or rasterises at <paramref name="desired"/> pixels (a raster image at the size covering it, an SVG document
    /// at exactly that size). Off the UI thread.
    /// </summary>
    internal abstract DecodedImage Decode(ReadOnlySpan<byte> data, PixelSize desired, bool monochrome, IPlatform? platform, CancellationToken token);

    /// <summary>
    /// Decodes or rasterises asynchronously at <paramref name="desired"/> pixels (a raster image at the size covering it,
    /// an SVG document at exactly that size).
    /// </summary>
    internal virtual ValueTask<DecodedImage> DecodeAsync(
        ReadOnlyMemory<byte> data, PixelSize desired, bool monochrome, IPlatform? platform, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return new ValueTask<DecodedImage>(Decode(data.Span, desired, monochrome, platform, token));
    }

    /// <summary>Whether the image is drawn from a vector source and rasterised at exactly the size shown.</summary>
    internal abstract bool IsVector { get; }

    /// <inheritdoc/>
    public bool Equals(ImageSource? other) =>
        other is not null && other.GetType() == GetType() && Data.Equals(other.Data);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as ImageSource);

    /// <inheritdoc/>
    public override int GetHashCode() => Data.GetHashCode();

    /// <summary>Whether two sources are the same image.</summary>
    public static bool operator ==(ImageSource? left, ImageSource? right) => left is null ? right is null : left.Equals(right);

    /// <summary>Whether two sources are different images.</summary>
    public static bool operator !=(ImageSource? left, ImageSource? right) => !(left == right);
}

/// <summary>What a source's header says, with the scale of the variant read.</summary>
internal readonly struct SourceInfo(int width, int height, bool animated)
{
    /// <summary>The upright width in pixels (for an SVG document, in its own units, rounded up).</summary>
    public readonly int Width = width;

    /// <summary>The upright height in pixels.</summary>
    public readonly int Height = height;

    public readonly bool IsAnimated = animated;
}

/// <summary>A raster image source, decoded by the platform's <see cref="IImageDecoder"/>.</summary>
internal sealed class RasterSource(ImageData data) : ImageSource(data)
{
    internal override bool IsVector => false;

    internal override bool UsesAsyncDecoder(IPlatform? platform) =>
        platform?.ImageDecoder is { IsAsynchronous: true };

    internal override SourceInfo ReadInfo(ReadOnlySpan<byte> data, IPlatform? platform) =>
        ValidateInfo(DecoderOf(platform).ReadInfo(data));

    internal override async ValueTask<SourceInfo> ReadInfoAsync(ReadOnlyMemory<byte> data, IPlatform? platform, CancellationToken token) =>
        ValidateInfo(await DecoderOf(platform).ReadInfoAsync(data, token).ConfigureAwait(false));

    internal override DecodedImage Decode(ReadOnlySpan<byte> data, PixelSize desired, bool monochrome, IPlatform? platform, CancellationToken token) =>
        ApplyMonochrome(DecoderOf(platform).Decode(data, desired, token), monochrome);

    internal override async ValueTask<DecodedImage> DecodeAsync(
        ReadOnlyMemory<byte> data, PixelSize desired, bool monochrome, IPlatform? platform, CancellationToken token) =>
        ApplyMonochrome(await DecoderOf(platform).DecodeAsync(data, desired, token).ConfigureAwait(false), monochrome);

    private static SourceInfo ValidateInfo(ImageInfo info)
    {
        if (info.Width <= 0 || info.Height <= 0)
            throw new ImageDecodeException("The image has no size.");
        return new SourceInfo(info.Width, info.Height, info.IsAnimated);
    }

    private static DecodedImage ApplyMonochrome(DecodedImage image, bool monochrome)
    {
        if (monochrome)
        {
            foreach (ImageFrame frame in image.Frames)
                ImagePixels.ToCoverage(frame.Pixels);
        }

        return image;
    }

    private static IImageDecoder DecoderOf(IPlatform? platform) =>
        platform?.ImageDecoder ?? throw new NotSupportedException("This platform has no image decoder.");
}
