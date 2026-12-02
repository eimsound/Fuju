using Fuju.Imaging;

namespace Fuju;

public static partial class UI
{
    /// <summary>
    /// An image: a raster file (<c>ImageSource.File</c>), bytes, a stream, an embedded resource or an address, or an
    /// SVG document (<see cref="SvgSource"/>), loaded off the UI thread and drawn at the size it is shown.
    /// </summary>
    /// <param name="source">The image, or <see langword="null"/> for none yet.</param>
    /// <example><code>
    /// Image(ImageSource.File("photo.jpg")).Stretch(Stretch.UniformToFill).Width(320).Height(200).CornerRadius(8)
    /// Image(SvgSource.File("icons/add.svg")).Monochrome().Width(16)
    /// </code></example>
    public static ImageNode Image(ImageSource? source) => new() { ImageSource = source };

    /// <summary>An image from a raster file: <c>Image(ImageSource.File(path))</c>.</summary>
    /// <param name="path">The file's path; relative paths are resolved against the application's base directory.</param>
    public static ImageNode Image(string path) => Image(ImageSource.File(path));

    /// <summary>An image whose source follows a tracked function; a new source cancels the running load.</summary>
    /// <param name="source">The tracked source, for example <c>() =&gt; Selected.Photo</c>.</param>
    public static ImageNode Image(Func<ImageSource?> source) => new ImageNode().Source(source);
}
