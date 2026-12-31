using Fuju;
using Fuju.Styling;
using Fuju.Theming;
using static Fuju.UI;

namespace Styling;

public static class Basics
{
    // snippet: card
    public static Node StorageCard() =>
        Column(
            Text("Storage").TextStyle(FluentTextStyles.Subtitle),
            Text("12 GB of 64 GB used").Foreground(FluentColors.TextFillColorSecondary)
        ).Gap(4).Padding(16)
            .Background(FluentColors.CardBackgroundFillColorDefault)
            .Border(1, FluentColors.CardStrokeColorDefault)
            .CornerRadius(FluentMetrics.OverlayCornerRadius)
            .TestId("card");
    // endsnippet: card

    // snippet: border-style
    public static Node DropZone() =>
        Stack(Text("Drop files here"))
            .Padding(24)
            .Border(1, FluentColors.ControlStrongStrokeColorDefault)
            .BorderStyle(BorderStyle.Dashed)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .DragOver(s => s.BorderStyle(BorderStyle.Solid))
            .TestId("drop-zone");
    // endsnippet: border-style

    // snippet: fixed
    public static Node Swatches() =>
        Row(
            Stack().Width(40).Height(40).Background(FluentColors.SystemFillColorCautionBackground).TestId("token"),
            Stack().Width(40).Height(40).Background(Color.Hex(0xFFF4CE)).TestId("fixed")
        ).Gap(8);
    // endsnippet: fixed

    // snippet: inherit
    public static Node Heading() =>
        Column(
            Text("Holiday photos").TestId("title"),
            Text("214 items").FontSize(12).TestId("count")
        ).FontSize(20).Foreground(FluentColors.AccentTextFillColorPrimary);
    // endsnippet: inherit

    // snippet: elevation
    public static Node Toast() =>
        Stack(Text("Saved"))
            .Padding(12)
            .Background(FluentColors.SolidBackgroundFillColorQuarternary)
            .CornerRadius(FluentMetrics.OverlayCornerRadius)
            .Elevation(FluentElevation.Flyout)
            .TestId("toast");
    // endsnippet: elevation

    // snippet: opacity
    public static Node Faded() =>
        Stack(Text("Offline"))
            .Padding(12)
            .Background(Color.Hex(0x000000))
            .Opacity(0.5f)
            .TestId("faded");
    // endsnippet: opacity

    // snippet: transforms
    public static Node Badge(Func<bool> open) =>
        Row(
            Text("Downloads"),
            Text("›")
                .Rotate(() => open() ? 90 : 0)
                .Transition(StyleProperties.Rotation, FluentMotion.ControlNormal)
                .TestId("chevron"))
            .Gap(8);
    // endsnippet: transforms
}
