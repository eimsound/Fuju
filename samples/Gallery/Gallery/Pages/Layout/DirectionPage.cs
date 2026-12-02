using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;
using static Gallery.Pages.LayoutSwatch;

namespace Gallery.Pages;

[GalleryPage("direction", "Layout direction", PageGroup.Layout, Icon = nameof(FluentIcons.TextDirectionHorizontalRight20Regular), Order = 5,
    Description = "Layout is written in start and end, so one description serves left-to-right and right-to-left languages. A window starts in one direction; any subtree can take another with .Direction(...). Settings > Layout direction switches the whole gallery, which is the same modifier on the shell's root.",
    Keywords = "direction rtl ltr right to left mirror arabic hebrew start end insets corner radii bidi")]
public sealed partial class DirectionPage : Component
{
    protected override Node Build() => Column(
            Example<SideBySide>("direction-side-by-side", "The same subtree in both directions", "Rows, padding, alignment, icons that mirror and controls, described once."),
            Example<StartAndEnd>("direction-insets", "Start and end", "Insets and RelativeCornerRadii name the start and end edges; the physical CornerRadii does not mirror."),
            Example<TextInBothDirections>("direction-text", "Text", "The paragraph's direction comes from its text; alignment to the start follows the layout."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class SideBySide : Component
    {
        [State] public partial bool Notify { get; set; }

        protected override Node Build() => Row(
            Sample().Direction(LayoutDirection.LeftToRight),
            Sample().Direction(LayoutDirection.RightToLeft))
            .Gap(16);

        private Node Sample() => Column(
            Row(Icon(FluentIcons.Send20Regular).Width(20).Height(20), Text("Message").TextStyle(FluentTextStyles.BodyStrong), Spacer(), Box("End")).Gap(8).AlignItems(Align.Center),
            ToggleSwitch("Notify me", () => Notify, v => Notify = v),
            Row(AccentButton("Send", () => { }), Button("Cancel", () => { })).Gap(8))
            .Gap(12)
            .Width(260)
            .Area();
    }

    [Example]
    public sealed partial class StartAndEnd : Component
    {
        protected override Node Build() => Row(
            Sample().Direction(LayoutDirection.LeftToRight),
            Sample().Direction(LayoutDirection.RightToLeft))
            .Gap(16);

        private static Node Sample() => Column(
            Box("Start padding 32").Padding(new Insets(32, 4, 8, 4)),
            Box("Start corners", 1).CornerRadius(new RelativeCornerRadii(16, 0, 0, 16)),
            Box("Physical corners", 2).CornerRadius(new CornerRadii(16, 0, 0, 16)),
            Stack().Height(24).Width(200).Border(new Insets(6, 1, 1, 1), FluentColors.AccentFillColorDefault))
            .Gap(8)
            .AlignItems(Align.Start)
            .Area();
    }

    [Example]
    public sealed partial class TextInBothDirections : Component
    {
        protected override Node Build() => Row(
            Column(Text("Hello, world."), Text("مرحبا بالعالم"), Text("שלום עולם")).Gap(4).Width(200).Area().Direction(LayoutDirection.LeftToRight),
            Column(Text("Hello, world."), Text("مرحبا بالعالم"), Text("שלום עולם")).Gap(4).Width(200).Area().Direction(LayoutDirection.RightToLeft))
            .Gap(16);
    }
}
