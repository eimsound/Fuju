using Fuju.Graphics;
using Fuju;
using Fuju.Imaging;
using Fuju.Styling;
using Fuju.Theming;
using static Fuju.UI;

namespace ImagesAndIcons;

public static class Images
{
    // snippet: file
    // logo.png beside the executable; logo@2x.png is read instead on a display of scale 2.
    public static Node Logo() => Image("logo.png");
    // endsnippet: file

    // snippet: sized
    public static Node Banner() =>
        Image("banner.png").Stretch(Stretch.UniformToFill).Width(320).Height(120).CornerRadius(8);
    // endsnippet: sized

    // snippet: width-only
    // A width alone: the height follows the image's aspect ratio.
    public static Node Thumbnail() => Image("banner.png").Width(160);
    // endsnippet: width-only

    // snippet: sources
    public static ImageSource FromFile() => ImageSource.File("images/photo.jpg");

    public static ImageSource FromResource() =>
        ImageSource.FromResource(typeof(Images).Assembly, "ImagesAndIcons.logo.png");

    public static ImageSource FromMemory(byte[] png) => ImageSource.FromBytes(png, key: "avatar:42");

    public static ImageSource FromAddress() => ImageSource.FromUri(new Uri("https://example.com/photo.jpg"));
    // endsnippet: sources

    // snippet: states
    public static Node Avatar(ImageSource source) =>
        Image(source)
            .Width(48).Height(48).CornerRadius(24)
            .Placeholder(() => ProgressRing())
            .ErrorContent(error => Text("No picture").TestId("avatar-error"));
    // endsnippet: states

    // snippet: fade
    // No fade-in by default. This one starts invisible and fades in when its pixels are ready: an image
    // loads once it is laid out, whether or not it is painted.
    public static ImageNode FadingPhoto(ImageSource source)
    {
        ImageNode image = Image(source);
        return image
            .Opacity(() => image.LoadState == ImageLoadState.Loaded ? 1 : 0)
            .Transition(StyleProperties.Opacity, FluentMotion.ControlNormal);
    }
    // endsnippet: fade

    // snippet: preload
    // Decodes the next photo while the user looks at this one, so that it shows in the first frame.
    public static Task PreloadNext(ImageSource next, Node shownIn) =>
        ImageCache.PreloadAsync(next, shownIn, new Size(320, 240));
    // endsnippet: preload

    // snippet: animated
    // An animated GIF, APNG or WebP plays by itself; with reduced motion it shows its first frame.
    public static Node Loading() => Image("loading.png").Width(16).Height(16);
    // endsnippet: animated

    // snippet: playing
    // Plays only while the switch is on, and goes on from the frame it was held at.
    public static Node Sticker(ImageSource source, Signal<bool> plays) =>
        Column(Image(source).Width(96).Height(96).Playing(() => plays.Value), ToggleSwitch(() => plays.Value, v => plays.Value = v));
    // endsnippet: playing
}

public sealed partial class Gallery : Component
{
    // snippet: tracked
    [State] public partial ImageSource? Selected { get; set; }

    protected override Node Build() =>
        Image(() => Selected).Width(400).Height(300);
    // endsnippet: tracked
}

public static class Cache
{
    public static void Configure()
    {
        // snippet: cache
        ImageCache.Capacity = 64L * 1024 * 1024; // 64 MiB instead of the default 128 MiB
        // endsnippet: cache
    }
}

// snippet: handle
// A node that draws an image in its own paint holds it from the cache while it is in a window.
public sealed class Stamp(ImageSource source) : Node
{
    private ImageHandle? _image;

    protected override void OnMount() => _image = ImageCache.Load(source, this, new Size(24, 24));

    protected override void OnUnmount()
    {
        _image?.Dispose();
        _image = null;
    }

    protected override void PaintContent(PaintContext context)
    {
        if (_image?.Bitmap is { } bitmap)
            context.DrawImage(bitmap, new Rect(0, 0, 24, 24));
    }
}
// endsnippet: handle
