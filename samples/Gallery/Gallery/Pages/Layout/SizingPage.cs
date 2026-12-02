using System.Globalization;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;
using static Gallery.Pages.LayoutSwatch;

namespace Gallery.Pages;

[GalleryPage("sizing", "Sizing", PageGroup.Layout, Icon = nameof(FluentIcons.ResizeLarge20Regular), Order = 4,
    Description = "A node narrows its parent's constraints by MinWidth, MaxWidth, MinHeight and MaxHeight, then a fixed Width or Height, then an AspectRatio; the parent always wins. Change the values and watch the box.",
    Keywords = "size sizing width height min max minwidth maxwidth aspect ratio constraints limits fixed")]
public sealed partial class SizingPage : Component
{
    protected override Node Build() => Column(
            Example<Limits>("sizing-limits", "Limits", "The text wants to be as wide as it is long; MinWidth and MaxWidth keep it between the two, and it wraps when narrower."),
            Example<Fixed>("sizing-fixed", "Fixed size", "Width and Height fix a size, clamped into the limits."),
            Example<Aspect>("sizing-aspect", "Aspect ratio", "AspectRatio takes the available width and sets the height to match."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Limits : Component
    {
        [State] public partial double Minimum { get; set; } = 120;
        [State] public partial double Maximum { get; set; } = 320;

        protected override Node Build() => Column(
            Grid([Auto, 240],
                Text(() => "MinWidth " + Minimum.ToString("0", CultureInfo.InvariantCulture)), Slider(() => Minimum, v => Minimum = v, 0, 400).AccessibleName("Minimum width"),
                Text(() => "MaxWidth " + Maximum.ToString("0", CultureInfo.InvariantCulture)), Slider(() => Maximum, v => Maximum = v, 40, 600).AccessibleName("Maximum width"))
                .Gap(12, 4)
                .AlignItems(Align.Start, Align.Center),
            Row(
                Text("A sentence of text that is long enough to need more than one line when it is narrow.").Wrap()
                    .MinWidth(() => (float)Minimum)
                    .MaxWidth(() => (float)Maximum)
                    .Padding(8)
                    .Background(FluentColors.AccentFillColorTertiary)
                    .Foreground(FluentColors.TextOnAccentFillColorPrimary)))
            .Gap(12);
    }

    [Example]
    public sealed partial class Fixed : Component
    {
        [State] public partial double Size { get; set; } = 80;

        protected override Node Build() => Column(
            Slider(() => Size, v => Size = v, 32, 200).Width(240).AccessibleName("Width and height"),
            Row(
                Box("Fixed").Width(() => (float)Size).Height(() => (float)Size),
                Box("Limited to 100", 1).Width(() => (float)Size).Height(() => (float)Size).MaxWidth(100).MaxHeight(100))
                .Gap(16)
                .AlignItems(Align.Start))
            .Gap(12);
    }

    [Example]
    public sealed partial class Aspect : Component
    {
        [State] public partial double Ratio { get; set; } = 16.0 / 9;

        protected override Node Build() => Column(
            Row(
                Button("16:9", () => Ratio = 16.0 / 9),
                Button("4:3", () => Ratio = 4.0 / 3),
                Button("1:1", () => Ratio = 1)).Gap(8),
            Box("Width 240").AspectRatio(() => (float)Ratio).Width(240).TestId("sizing-aspect-box"))
            .Gap(12);
    }
}
