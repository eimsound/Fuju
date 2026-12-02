using Fuju.Imaging;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("svg", "SVG", PageGroup.Media, Icon = nameof(FluentIcons.DocumentData20Regular),
    Description = "SVG documents shown with Image, rasterised by resvg at exactly the size and scale shown (never a scaled bitmap): gradients, strokes and text, from text in code or a resource, and monochrome to follow the theme.",
    Keywords = "svg vector image resvg gradient text monochrome scalable")]
public sealed partial class SvgPage : Component
{
    protected override Node Build() => Column(
            Example<FromText>("svg-text", "From text", "A document written in code; the text identifies it in the cache."),
            Example<FromResource>("svg-resource", "From a resource, with text", "A gradient, a stroked path and <text> drawn with the system's fonts (left out by FujuSvgText=false)."),
            Example<Scaled>("svg-scaled", "Drawn at every size", "Each size is rasterised afresh, so edges stay sharp; Stretch decides how it fills a box of another shape."),
            Example<Themed>("svg-monochrome", "Monochrome", "The document's coverage in the inherited foreground: it follows the theme and states without being rasterised again."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class FromText : Component
    {
        private static readonly SvgSource Sun = SvgSource.FromText(
            """
            <svg xmlns="http://www.w3.org/2000/svg" width="64" height="64" viewBox="0 0 64 64">
              <circle cx="32" cy="32" r="14" fill="#FFB900"/>
              <g stroke="#FFB900" stroke-width="4" stroke-linecap="round">
                <path d="M32 4v8M32 52v8M4 32h8M52 32h8M12 12l6 6M46 46l6 6M12 52l6-6M46 18l6-6"/>
              </g>
            </svg>
            """);

        protected override Node Build() => Row(Image(Sun).Width(64).Height(64).AccessibleName("Sun"));
    }

    [Example]
    public sealed partial class FromResource : Component
    {
        protected override Node Build() => Row(
            Image(SvgSource.FromResource(typeof(FromResource).Assembly, "Gallery.Images.badge.svg")).Width(240).AccessibleName("Fuju badge"));
    }

    [Example]
    public sealed partial class Scaled : Component
    {
        private static readonly SvgSource Badge = SvgSource.FromResource(typeof(Scaled).Assembly, "Gallery.Images.badge.svg");

        protected override Node Build() => Column(
            Row(
                Image(Badge).Width(40),
                Image(Badge).Width(80),
                Image(Badge).Width(160)).Gap(16).AlignItems(Align.End),
            Row(
                Image(Badge).Stretch(Stretch.Uniform).Width(120).Height(120).Background(FluentColors.SubtleFillColorSecondary),
                Image(Badge).Stretch(Stretch.Fill).Width(120).Height(120).Background(FluentColors.SubtleFillColorSecondary),
                Image(Badge).Stretch(Stretch.UniformToFill).Width(120).Height(120).Background(FluentColors.SubtleFillColorSecondary).Clip()).Gap(16))
            .Gap(16);
    }

    [Example]
    public sealed partial class Themed : Component
    {
        private static readonly SvgSource Bell = SvgSource.FromText(
            """
            <svg xmlns="http://www.w3.org/2000/svg" width="20" height="20" viewBox="0 0 20 20">
              <path d="M10 2a5 5 0 0 0-5 5v3.6L3.3 14h13.4L15 10.6V7a5 5 0 0 0-5-5zm-2 13a2 2 0 0 0 4 0z"/>
            </svg>
            """);

        protected override Node Build() => Row(
            Image(Bell).Width(20).Height(20).AccessibleName("As drawn"),
            Image(Bell).Monochrome().Width(20).Height(20).AccessibleName("Monochrome"),
            Stack(Image(Bell).Monochrome().Width(20).Height(20))
                .Padding(8)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary).Foreground(FluentColors.AccentTextFillColorPrimary))
                .Clickable(() => { })
                .AccessibleName("Notifications"))
            .Gap(16)
            .AlignItems(Align.Center);
    }
}
