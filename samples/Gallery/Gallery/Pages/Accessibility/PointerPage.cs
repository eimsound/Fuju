using System.Globalization;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("pointer", "Pointer, touch and cursors", PageGroup.Accessibility, Icon = nameof(FluentIcons.CursorClick20Regular), Order = 3,
    Description = "The system's cursor shapes, dragging with Draggable, scroll events from wheels and trackpads, double clicks and context requests from the mouse, the keyboard and a held touch.",
    Keywords = "pointer mouse cursor drag draggable scroll wheel trackpad touchpad pen touch double click context menu right click long press")]
public sealed partial class PointerPage : Component
{
    protected override Node Build() => Column(
            Example<Cursors>("pointer-cursors", "Cursors", "Hover each box. A shape the system lacks shows the arrow."),
            Example<Dragging>("pointer-drag", "Dragging", "Drag the box. Positions are physical: x grows to the right in either direction, so this one stays under the pointer in right-to-left layout too."),
            Example<ScrollEvents>("pointer-scroll", "Scroll events", "Scroll over the area with a wheel, a trackpad (precise, with phases and momentum on macOS) or a pen."),
            Example<DoubleClick>("pointer-double", "Double click", "OnDoubleClick takes the second press of a series the system counts, with the user's own double-click speed; each press is still a click."),
            Example<PointerEvents>("pointer-events", "Pointer events", "Press, move and release over the area: OnPointerPressed, OnPointerMoved and OnPointerReleased report every button, the click count and the position in the node."),
            Example<ContextRequests>("pointer-context", "Context requests", "Right-click (Control-click on a Mac), press the Menu key or Shift+F10, or hold a finger on a touch screen."),
            Section("Other pointer kinds"),
            Note("Precision touchpads (Windows) and trackpads (macOS): two-finger scrolling with momentum, which stays with the scroller it started in."),
            Note("Pen: presses, drags and hover as with a mouse; a barrel button is a secondary button."),
            Note("Touch: a tap clicks, a held finger asks for a context menu, a drag on a scroller scrolls (Windows touch screens, Linux on Wayland and X11)."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Cursors : Component
    {
        protected override Node Build() => Wrap(
            Box("Arrow", CursorShape.Arrow),
            Box("Pointing hand", CursorShape.PointingHand),
            Box("Text", CursorShape.Text),
            Box("Vertical text", CursorShape.VerticalText),
            Box("Crosshair", CursorShape.Crosshair),
            Box("Grab", CursorShape.Grab),
            Box("Grabbing", CursorShape.Grabbing),
            Box("Not allowed", CursorShape.NotAllowed),
            Box("Copy", CursorShape.Copy),
            Box("Link", CursorShape.Link),
            Box("Context menu", CursorShape.ContextMenu),
            Box("Help", CursorShape.Help),
            Box("Wait", CursorShape.Wait),
            Box("Progress", CursorShape.Progress),
            Box("Move", CursorShape.Move),
            Box("Resize left-right", CursorShape.ResizeLeftRight),
            Box("Resize up-down", CursorShape.ResizeUpDown))
            .Gap(8, 8);

        private static Node Box(string name, CursorShape cursor) =>
            Stack(Text(name).FontSize(12))
                .AlignItems(Align.Center)
                .Width(120).Height(48)
                .Background(FluentColors.SubtleFillColorSecondary)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .Cursor(cursor)
                .TestId("pointer-cursor:" + name);
    }

    [Example]
    public sealed partial class Dragging : Component
    {
        [State] public partial Point Offset { get; set; }
        [State] public partial string Status { get; set; } = "Not dragged";

        private Point _start;

        protected override Node Build() => Column(
            Stack(
                Stack(Text("Drag me").Color(FluentColors.TextOnAccentFillColorPrimary))
                    .AlignItems(Align.Center)
                    .Width(96).Height(48)
                    .Background(FluentColors.AccentFillColorDefault)
                    .CornerRadius(FluentMetrics.ControlCornerRadius)
                    .AlignSelf(Align.Start, Align.Start)
                    .Translate(() => Offset)
                    .Cursor(CursorShape.Grab)
                    .Draggable(OnDrag, threshold: 2)
                    .TestId("pointer-drag-box"))
                .Height(160)
                .AlignSelf(Align.Stretch)
                .Border(1, FluentColors.CardStrokeColorDefault)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .Clip(),
            Text(() => Status).TestId("pointer-drag-status"))
            .Gap(8)
            .AlignItems(Align.Stretch);

        private void OnDrag(DragEventArgs e)
        {
            switch (e.Phase)
            {
                case DragPhase.Started:
                    _start = Offset;
                    Status = "Dragging";
                    break;
                case DragPhase.Moved:
                    // Translate is physical, like the drag's positions, so the box follows the pointer in either direction.
                    Offset = new Point(Math.Clamp(_start.X + e.Total.X, -400, 400), Math.Clamp(_start.Y + e.Total.Y, 0, 112));
                    break;
                case DragPhase.Ended:
                    Status = FormattableString.Invariant($"Dropped, moved {e.Total.X:0} by {e.Total.Y:0}");
                    break;
                case DragPhase.Cancelled:
                    Offset = _start;
                    Status = "Cancelled";
                    break;
            }
        }
    }

    [Example]
    public sealed partial class ScrollEvents : Component
    {
        [State] public partial string Last { get; set; } = "Nothing yet";
        [State] public partial int Count { get; set; }

        protected override Node Build() => Column(
            Stack(Text("Scroll over me"))
                .AlignItems(Align.Center)
                .Height(96)
                .AlignSelf(Align.Stretch)
                .Background(FluentColors.SubtleFillColorSecondary)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .OnScroll(e =>
                {
                    Count++;
                    Last = FormattableString.Invariant($"dx {e.DeltaX:0.#}, dy {e.DeltaY:0.#}, ") + (e.IsPrecise ? "precise" : "lines")
                        + (e.IsMomentum ? ", momentum" : "") + Phase(e.Phase);
                    e.Handled = true;
                })
                .TestId("pointer-scroll-area"),
            Text(() => $"{Count} events; the last: {Last}").TestId("pointer-scroll-status"))
            .Gap(8)
            .AlignItems(Align.Stretch);

        private static string Phase(ScrollPhase phase) => phase switch
        {
            ScrollPhase.MayBegin => ", may begin",
            ScrollPhase.Began => ", began",
            ScrollPhase.Changed => ", changed",
            ScrollPhase.Ended => ", ended",
            ScrollPhase.Cancelled => ", cancelled",
            _ => "",
        };
    }

    [Example]
    public sealed partial class DoubleClick : Component
    {
        [State] public partial int Clicks { get; set; }
        [State] public partial int Doubles { get; set; }

        protected override Node Build() => Column(
            Stack(Text("Click or double-click"))
                .Padding(16, 8)
                .Background(FluentColors.SubtleFillColorSecondary)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .Hover(s => s.Background(FluentColors.SubtleFillColorTertiary))
                .Clickable(() => Clicks++)
                .OnDoubleClick(() => Doubles++)
                .TestId("pointer-double-target"),
            Text(() => $"{Clicks} clicks, {Doubles} double clicks").TestId("pointer-double-status"))
            .Gap(8);
    }

    [Example]
    public sealed partial class PointerEvents : Component
    {
        [State] public partial string Last { get; set; } = "Nothing yet";

        protected override Node Build() => Column(
            Stack(Text("Press, move and release here"))
                .AlignItems(Align.Center)
                .Height(96)
                .AlignSelf(Align.Stretch)
                .Background(FluentColors.SubtleFillColorSecondary)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .OnPointerPressed(e => Last = Describe("Pressed", e))
                .OnPointerMoved(e => Last = Describe("Moved", e))
                .OnPointerReleased(e => Last = Describe("Released", e))
                .TestId("pointer-events-area"),
            Text(() => Last).TestId("pointer-events-status"))
            .Gap(8)
            .AlignItems(Align.Stretch);

        private static string Describe(string what, PointerEventArgs e)
        {
            string button = e.Button switch
            {
                PointerButton.Primary => " the primary button",
                PointerButton.Secondary => " the secondary button",
                PointerButton.Middle => " the middle button",
                _ => "",
            };
            string count = e.ClickCount > 1 ? FormattableString.Invariant($" (click {e.ClickCount})") : "";
            return what + button + count + FormattableString.Invariant($" at {e.Position.X:0}, {e.Position.Y:0}");
        }
    }

    [Example]
    public sealed partial class ContextRequests : Component
    {
        [State] public partial string Last { get; set; } = "No request yet";

        protected override Node Build() => Column(
            Stack(Text("Ask for a context menu here"))
                .Padding(16, 8)
                .Background(FluentColors.SubtleFillColorSecondary)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .Focusable()
                .FocusVisible(s => s.FocusVisual())
                .OnContextRequested(e =>
                {
                    string how = e.Source switch
                    {
                        ContextRequestSource.Keyboard => "the keyboard",
                        ContextRequestSource.Hold => "a held touch",
                        _ => "the pointer",
                    };
                    Last = "From " + how + (e.Position is { } p ? FormattableString.Invariant($" at {p.X:0}, {p.Y:0}") : "");
                    e.Handled = true;
                })
                .TestId("pointer-context-target"),
            Text(() => Last).TestId("pointer-context-status"))
            .Gap(8);
    }
}
