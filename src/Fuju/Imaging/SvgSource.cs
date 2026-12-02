using System.Reflection;
using Fuju.Imaging.Svg;
using Fuju.Platform;

namespace Fuju.Imaging;

/// <summary>
/// An SVG document to show with <c>UI.Image</c>, rasterised by resvg (in Fuju's native library) at exactly the size
/// and scale it is shown, and again whenever that changes: an SVG image is never a scaled bitmap.
/// </summary>
/// <remarks>
/// <para>
/// resvg implements SVG 1.1 and most of SVG 2 and CSS styling, including SVGZ, embedded raster images, filters,
/// masks and gradients. Text is drawn with the system's fonts unless the application is built with
/// <c>FujuSvgText=false</c>, which leaves <c>&lt;text&gt;</c> out (and about 1.2 to 1.4 MB). Scripts, animation (SMIL)
/// and external resources other than embedded data are not supported.
/// </para>
/// <para>
/// The document's intrinsic size is its <c>width</c> and <c>height</c> (or its view box) in CSS pixels, which are
/// logical pixels. A monochrome icon can follow the theme: <c>UI.Image(SvgSource.File("add.svg")).Monochrome()</c>
/// draws the document's coverage in the inherited foreground colour, so it changes with hover, pressed and disabled
/// states and with the theme, without being rasterised again.
/// </para>
/// <para>
/// Only an application that makes an <see cref="SvgSource"/> links resvg.
/// </para>
/// </remarks>
public sealed class SvgSource : ImageSource
{
    private SvgSource(ImageData data)
        : base(data)
    {
    }

    /// <summary>An SVG document in a file (<c>.svg</c>, or compressed <c>.svgz</c>).</summary>
    /// <param name="path">The file's path; relative paths are resolved against the application's base directory.</param>
    public static new SvgSource File(string path) => new(new FileData(path, variants: false));

    /// <summary>An SVG document held in memory, as UTF-8 text or SVGZ.</summary>
    /// <param name="data">The document; not copied, so it must not change while the source is in use.</param>
    /// <param name="key">Identifies the content for the cache; <see langword="null"/> makes the source equal only to itself.</param>
    public static new SvgSource FromBytes(ReadOnlyMemory<byte> data, string? key = null) => new(new BytesData(data, key));

    /// <summary>An SVG document given as text; the text identifies it for the cache.</summary>
    /// <param name="svg">The document, for example <c>"&lt;svg xmlns=…&gt;…&lt;/svg&gt;"</c>.</param>
    public static SvgSource FromText(string svg)
    {
        ArgumentNullException.ThrowIfNull(svg);
        return new(new BytesData(System.Text.Encoding.UTF8.GetBytes(svg), "svg-text:" + svg));
    }

    /// <summary>An SVG document read from a stream, opened and read to the end off the UI thread.</summary>
    /// <param name="open">Opens the stream; called on a thread-pool thread, once per load.</param>
    /// <param name="key">Identifies the content for the cache.</param>
    public static new SvgSource FromStream(Func<Stream> open, string key) => new(new StreamData(open, key));

    /// <summary>An SVG document embedded in an assembly as a manifest resource.</summary>
    /// <param name="assembly">The assembly, for example <c>typeof(MyApp).Assembly</c>.</param>
    /// <param name="name">The resource's manifest name.</param>
    public static new SvgSource FromResource(Assembly assembly, string name) => new(new ResourceData(assembly, name, variants: false));

    /// <summary>An SVG document downloaded from an <c>http</c> or <c>https</c> address.</summary>
    public static new SvgSource FromUri(Uri uri) => new(new UriData(uri));

    internal override bool IsVector => true;

    internal override SourceInfo ReadInfo(ReadOnlySpan<byte> data, IPlatform? platform)
    {
        Size size = SvgRasterizer.ReadSize(data);
        if (!(size.Width > 0 && size.Height > 0))
            throw new ImageDecodeException("The SVG document has no size.");
        return new SourceInfo((int)MathF.Ceiling(size.Width), (int)MathF.Ceiling(size.Height), false);
    }

    internal override DecodedImage Decode(ReadOnlySpan<byte> data, PixelSize desired, bool monochrome, IPlatform? platform, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        int width = Math.Max(1, desired.Width), height = Math.Max(1, desired.Height);
        byte[] pixels = SvgRasterizer.Render(data, width, height, monochrome, out Size size);
        int iw = Math.Max(1, (int)MathF.Ceiling(size.Width)), ih = Math.Max(1, (int)MathF.Ceiling(size.Height));
        return new DecodedImage(width, height, iw, ih, [new ImageFrame(pixels, 0)]);
    }
}
