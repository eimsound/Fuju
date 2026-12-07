using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("popups", "Popups", PageGroup.Overlays, Icon = nameof(FluentIcons.SlideLayout20Regular),
    Description = "ShowPopup, the primitive under flyouts, menus, drop-downs and tooltips: content of its own beside an anchor, on a surface that may reach past the window, placed by direction, alignment, gap and offset, and kept on screen by flipping, sliding and shrinking.",
    Keywords = "popup popover overlay anchor placement flip slide shrink light dismiss monitor screen")]
public sealed partial class PopupsPage : Component
{
    protected override Node Build() => Column(
            Example<Placement>("popups-placement", "Direction, alignment and gap",
                "Choose where the popup opens. Move the window near a screen edge, or onto a second monitor with a different scale, and open it again: it flips to the other side, slides along the anchor, or shrinks to stay on the screen, and is drawn at that monitor's scale."),
            Example<Dismissal>("popups-dismissal", "Light dismissal or not", "A light-dismissed popup closes on a press outside, Escape or the window losing focus; the other closes only when its condition stops holding."),
            Example<AnchorAndOffset>("popups-anchor", "An anchor rectangle, an offset, the anchor's width, a size limit", "AnchorRect puts the popup where you clicked; Offset shifts it; MatchesAnchorWidth makes it at least as wide as the anchor; MaxSize bounds its content."),
            SystemNote("macOS", OperatingSystem.IsMacOS(), "Known gap on macOS: a press on the window's title bar that starts no drag does not close an open popup."),
            SystemNote("Linux", OperatingSystem.IsLinux(), "On Linux, popups are not dismissed by presses on panels, the desktop or the window manager's decorations."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    /// <summary>The content every popup on this page shows.</summary>
    public static Node Card(string text) =>
        Column(Text(text).Wrap())
            .Padding(16)
            .MaxWidth(280)
            .Background(FlyoutStyles.Background)
            .Border(1, FlyoutStyles.Border)
            .CornerRadius(FluentMetrics.OverlayCornerRadius)
            .Elevation(FluentElevation.Flyout);

    [Example]
    public sealed partial class Placement : Component
    {
        [State] public partial bool Open { get; set; }
        [State] public partial int Direction { get; set; }
        [State] public partial int Alignment { get; set; }
        [State] public partial float Distance { get; set; } = 4;

        protected override Node Build()
        {
            StackLayout anchor = Button("Open the popup", () => Open = !Open).TestId("popups-placement-open");
            return Column(
                    Row(
                        RadioButtons(() => Direction, i => Direction = i, "Below", "Above", "Start", "End"),
                        RadioButtons(() => Alignment, i => Alignment = i, "Start", "Center", "End"),
                        Column(Text(() => $"Gap {Distance:0} px"), Slider(() => Distance, v => Distance = (float)v, 0, 32).Width(160).AccessibleName("Gap")).Gap(4))
                    .Gap(32),
                    Stack(anchor).AlignItems(Align.Center).Padding(48),
                    // PopupOptions is fixed when the popup is created, so the popup is created again when a choice changes.
                    Dynamic(() => ShowPopup(() => Open, () => Card("A popup, placed " + DirectionName + " its anchor, aligned at the " + AlignmentName + "."),
                        new PopupOptions
                        {
                            Anchor = anchor,
                            Direction = Direction switch { 1 => PopupDirection.Above, 2 => PopupDirection.Start, 3 => PopupDirection.End, _ => PopupDirection.Below },
                            Align = Alignment switch { 1 => PopupAlign.Center, 2 => PopupAlign.End, _ => PopupAlign.Start },
                            Gap = Distance,
                            Margin = FlyoutStyles.SurfaceMargin,
                            Dismissed = () => Open = false,
                        })))
                .Gap(12);
        }

        private string DirectionName => Direction switch { 1 => "above", 2 => "on the start side of", 3 => "on the end side of", _ => "below" };

        private string AlignmentName => Alignment switch { 1 => "centre", 2 => "end", _ => "start" };
    }

    [Example]
    public sealed partial class Dismissal : Component
    {
        [State] public partial bool Light { get; set; }
        [State] public partial bool Sticky { get; set; }

        protected override Node Build()
        {
            StackLayout light = Button("Light-dismissed", () => Light = true);
            StackLayout sticky = Button("Stays open", () => Sticky = !Sticky);
            return Row(
                    light,
                    ShowPopup(() => Light, () => Card("Press outside, or Escape."), new PopupOptions { Anchor = light, Gap = 4, Margin = FlyoutStyles.SurfaceMargin, Dismissed = () => Light = false }),
                    sticky,
                    ShowPopup(() => Sticky, () => Card("Only the button closes me."),
                        new PopupOptions { Anchor = sticky, Gap = 4, Margin = FlyoutStyles.SurfaceMargin, LightDismiss = false, TakesKeyboard = false }))
                .Gap(12);
        }
    }

    [Example]
    public sealed partial class AnchorAndOffset : Component
    {
        [State] public partial bool AtPointer { get; set; }
        [State] public partial Point Where { get; set; }
        [State] public partial bool Wide { get; set; }

        /// <summary>Where a context request from the keyboard opens: the middle of the node, in window coordinates.</summary>
        private static Point Centre(Node? node)
        {
            if (node is null)
                return default;
            Point at = node.Bounds.Origin;
            for (Node? n = node.Parent; n is not null; n = n.Parent)
                at = new Point(at.X + n.Bounds.X, at.Y + n.Bounds.Y);
            return new Point(at.X + node.Bounds.Width / 2, at.Y + node.Bounds.Height / 2);
        }

        protected override Node Build()
        {
            StackLayout wide = Button("A wide anchor for a list as wide as it", () => Wide = true);
            return Column(
                    Stack(Text("Right-click (or press the context menu key) here").Color(FluentColors.TextFillColorSecondary))
                        .AlignItems(Align.Center)
                        .Height(96)
                        .Background(FluentColors.SubtleFillColorSecondary)
                        .CornerRadius(FluentMetrics.ControlCornerRadius)
                        .OnContextRequested(e => { Where = e.Position ?? Centre(e.Target); AtPointer = true; e.Handled = true; })
                        .TestId("popups-pointer-area"),
                    ShowPopup(() => AtPointer, () => Card("Opened at the pointer, shifted 8 px right and down."),
                        new PopupOptions
                        {
                            AnchorRect = () => new Rect(Where.X, Where.Y, 0, 0),
                            Offset = () => new Point(8, 8),
                            Margin = FlyoutStyles.SurfaceMargin,
                            Dismissed = () => AtPointer = false,
                        }),
                    wide,
                    ShowPopup(() => Wide, () => ScrollView(Column(For(() => Enumerable.Range(1, 40), i => i, i => Text("Row " + i.ToString(System.Globalization.CultureInfo.InvariantCulture)).Padding(12, 6))))
                            .Background(FlyoutStyles.Background).Border(1, FlyoutStyles.Border).CornerRadius(FluentMetrics.OverlayCornerRadius),
                        new PopupOptions
                        {
                            Anchor = wide,
                            Gap = 4,
                            MatchesAnchorWidth = true,
                            MaxSize = new Size(600, 200),
                            Dismissed = () => Wide = false,
                        }))
                .Gap(12)
                .AlignItems(Align.Start);
        }
    }
}
