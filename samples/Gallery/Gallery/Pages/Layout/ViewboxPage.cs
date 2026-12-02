using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;
using static Gallery.Pages.LayoutSwatch;

namespace Gallery.Pages;

[GalleryPage("viewbox", "Viewbox", PageGroup.Layout, Icon = nameof(FluentIcons.ZoomFit20Regular), Order = 6,
    Description = "Viewbox measures its single child at its natural size and scales it uniformly to fit or fill the space given, honouring Stretch and StretchDirection.",
    Keywords = "viewbox scale uniform zoom stretch direction aspect")]
public sealed partial class ViewboxPage : Component
{
    protected override Node Build() => Column(
            Example<Modes>("viewbox-modes", "Stretch modes", "Uniform fits inside the box, UniformToFill fills it and clips overflow, None keeps natural size."),
            Example<Directions>("viewbox-directions", "Stretch directions", "UpOnly never shrinks below natural size; DownOnly never grows above it."),
            Example<Interactive>("viewbox-interactive", "Interactive scaling", "Drag the slider to resize the container; hit testing and text scale together."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    private static Node SampleBadge() =>
        Row(
            Stack().Width(16).Height(16).Background(FluentColors.AccentFillColorDefault).CornerRadius(8),
            Text("Fuju").TextStyle(FluentTextStyles.BodyStrong))
            .Gap(8)
            .Padding(12, 8)
            .AlignItems(Align.Center)
            .Background(FluentColors.CardBackgroundFillColorDefault)
            .Border(1, FluentColors.CardStrokeColorDefault)
            .CornerRadius(FluentMetrics.ControlCornerRadius);

    [Example]
    public sealed partial class Modes : Component
    {
        protected override Node Build() => Row(
            Viewbox(SampleBadge()).Stretch(Stretch.Uniform).Width(140).Height(90).Area(),
            Viewbox(SampleBadge()).Stretch(Stretch.UniformToFill).Width(140).Height(90).Area(),
            Viewbox(SampleBadge()).Stretch(Stretch.None).Width(140).Height(90).Area())
            .Gap(12);
    }

    [Example]
    public sealed partial class Directions : Component
    {
        protected override Node Build() => Row(
            Viewbox(SampleBadge()).StretchDirection(StretchDirection.UpOnly).Width(70).Height(50).Area(),
            Viewbox(SampleBadge()).StretchDirection(StretchDirection.DownOnly).Width(180).Height(90).Area(),
            Viewbox(SampleBadge()).StretchDirection(StretchDirection.Both).Width(180).Height(90).Area())
            .Gap(12);
    }

    [Example]
    public sealed partial class Interactive : Component
    {
        [State] public partial double Width { get; set; } = 220;
        [State] public partial int Clicks { get; set; }

        protected override Node Build() => Column(
            Slider(() => Width, v => Width = v, 80, 360).Width(240).AccessibleName("Width"),
            Viewbox(
                Column(
                    Text(() => $"Clicked {Clicks}"),
                    Button("Tap me", () => Clicks++))
                .Gap(8).AlignItems(Align.Center))
                .Width(() => (float)Width)
                .Height(140)
                .Area())
            .Gap(12);
    }
}
