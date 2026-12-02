using Fuju.Imaging;
using Fuju.Animation;
using Fuju.Styling;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("images", "Images", PageGroup.Media, Icon = nameof(FluentIcons.Image20Regular),
    Description = "Raster images (PNG, JPEG, GIF, WebP) from resources, files, bytes or the web, decoded off the UI thread at the size they are drawn, with stretch modes, alignment, a monochrome mode, and placeholder and error content.",
    Keywords = "image picture photo png jpeg jpg gif webp stretch uniform fill monochrome placeholder error exif orientation animated")]
public sealed partial class ImagesPage : Component
{
    protected override Node Build() => Column(
            Note("ImageSource also reads files, bytes, streams and the web: ImageSource.FromUri(new Uri(\"https://…\")) loads with the base library's HTTP client. The gallery uses resources only, so that it works offline."),
            Example<FromResource>("images-resource", "From a resource", "PNG and JPEG embedded in the assembly. The JPEG is stored on its side with an EXIF orientation of 6: it must show upright, the red TOP marker at the top left, like the PNG."),
            Example<StretchModes>("images-stretch", "Stretch", "How the image fills a box of another shape: None, Fill, Uniform (the default) and UniformToFill."),
            Example<Alignment>("images-alignment", "Alignment", "Where a uniformly scaled image sits in the space left over; start and end follow the layout direction."),
            Example<MonochromeImage>("images-monochrome", "Monochrome", "Only the image's coverage, drawn in the inherited foreground colour, so it follows the theme and the control's state."),
            Example<Animated>("images-animated", "Animated", "GIF, APNG and animated WebP play at their own timing while visible; with reduced motion the first frame shows."),
            Example<LoadingStates>("images-states", "Placeholder and error", "Nothing has a default look: the application gives the subtree shown while loading and when loading fails."),
            Example<FadeAndPreload>("images-preload", "Fading in and preloading", "An image loads once it is laid out, so a fade-in can start at opacity 0. ImageCache.PreloadAsync decodes one before any node shows it: preload, then show, and it appears in the first frame."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class FromResource : Component
    {
        protected override Node Build() => Row(
            Image(ImageSource.FromResource(typeof(FromResource).Assembly, "Gallery.Images.landscape.png")).Width(240).CornerRadius(8),
            Image(ImageSource.FromResource(typeof(FromResource).Assembly, "Gallery.Images.landscape-exif6.jpg")).Width(240).CornerRadius(8))
            .Gap(12);
    }

    [Example]
    public sealed partial class StretchModes : Component
    {
        private static readonly ImageSource Picture = ImageSource.FromResource(typeof(StretchModes).Assembly, "Gallery.Images.landscape.png");

        protected override Node Build() => Wrap(
            Box("None", Image(Picture).Stretch(Stretch.None)),
            Box("Fill", Image(Picture).Stretch(Stretch.Fill)),
            Box("Uniform", Image(Picture).Stretch(Stretch.Uniform)),
            Box("UniformToFill", Image(Picture).Stretch(Stretch.UniformToFill)))
            .Gap(12, 12);

        private static Node Box(string name, ImageNode image) => Column(
            image.Width(160).Height(120).Background(FluentColors.SubtleFillColorSecondary).Clip(),
            Text(name).TextStyle(FluentTextStyles.Caption))
            .Gap(4);
    }

    [Example]
    public sealed partial class Alignment : Component
    {
        private static readonly ImageSource Picture = ImageSource.FromResource(typeof(Alignment).Assembly, "Gallery.Images.landscape.png");

        protected override Node Build() => Row(
            Image(Picture).ImageAlignment(Align.Start, Align.Start).Width(120).Height(120).Background(FluentColors.SubtleFillColorSecondary),
            Image(Picture).ImageAlignment(Align.Center, Align.Center).Width(120).Height(120).Background(FluentColors.SubtleFillColorSecondary),
            Image(Picture).ImageAlignment(Align.End, Align.End).Width(120).Height(120).Background(FluentColors.SubtleFillColorSecondary))
            .Gap(12);
    }

    [Example]
    public sealed partial class MonochromeImage : Component
    {
        private static readonly ImageSource Star = ImageSource.FromResource(typeof(MonochromeImage).Assembly, "Gallery.Images.star.png");

        protected override Node Build() => Row(
            Image(Star).Width(32).Height(32),
            Image(Star).Monochrome().Width(32).Height(32),
            Image(Star).Monochrome().Width(32).Height(32).Foreground(FluentColors.AccentTextFillColorPrimary),
            Stack(Image(Star).Monochrome().Width(20).Height(20))
                .Padding(8)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary).Foreground(FluentColors.AccentTextFillColorPrimary))
                .Clickable(() => { })
                .AccessibleName("Favourite"))
            .Gap(16)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class Animated : Component
    {
        protected override Node Build() => Row(
            Image(ImageSource.FromResource(typeof(Animated).Assembly, "Gallery.Images.spinner.gif")).Width(64).Height(64),
            Text("Reduce motion in Settings to see the first frame only.").Color(FluentColors.TextFillColorSecondary))
            .Gap(16)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class LoadingStates : Component
    {
        [State] public partial int Attempt { get; set; }

        protected override Node Build() => Row(
            Image(() => ImageSource.File("missing-" + Attempt + ".png"))
                .Placeholder(() => ProgressRing().Width(24).Height(24).AlignSelf(Align.Center, Align.Center))
                .ErrorContent(e => Column(
                        Icon(FluentIcons.ImageOff20Regular).Width(20).Height(20),
                        Text("Could not load").TextStyle(FluentTextStyles.Caption))
                    .Gap(4).AlignItems(Align.Center).Justify(Justify.Center))
                .Width(120).Height(90)
                .Background(FluentColors.SubtleFillColorSecondary)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .TestId("images-missing"),
            Button("Try again", () => Attempt++))
            .Gap(12)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class FadeAndPreload : Component
    {
        private static readonly ImageSource Picture = ImageSource.FromResource(typeof(FadeAndPreload).Assembly, "Gallery.Images.landscape-exif6.jpg");

        [State] public partial bool Shown { get; set; }
        [State] public partial string Status { get; set; } = "Not loaded";

        protected override Node Build() => Row(
            Stack(Show(() => Shown, () =>
                {
                    ImageNode image = Image(Picture).Width(160).CornerRadius(8).TestId("images-preload-picture");

                    // Starts at opacity 0 and fades in when the pixels are there: the image loads although it is not painted.
                    return image.Opacity(() => image.LoadState == ImageLoadState.Loaded ? 1 : 0)
                        .Transition(StyleProperties.Opacity, FluentMotion.ControlNormal);
                }))
                .Width(160).Height(120)
                .Background(FluentColors.SubtleFillColorSecondary)
                .CornerRadius(8),
            Column(
                Button("Preload", async ct =>
                {
                    Status = "Loading";
                    await ImageCache.PreloadAsync(Picture, this, new Size(160, 120), ct);
                    Status = "Preloaded";
                }).TestId("images-preload-button"),
                Button("Show or hide", () => Shown = !Shown).TestId("images-show-button"),
                Text(() => Status).Color(FluentColors.TextFillColorSecondary).TestId("images-preload-status"))
                .Gap(8))
            .Gap(16)
            .AlignItems(Align.Center);
    }
}
