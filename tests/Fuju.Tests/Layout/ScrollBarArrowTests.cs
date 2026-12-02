using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

/// <summary>
/// Scroll-bar arrow pointer-over and pressed colours (<see cref="ScrollBarColors.ArrowPointerOver"/>,
/// <see cref="ScrollBarColors.ArrowPressed"/>), pressed scale (<c>0.875</c>), drag-off/drag-back tracking, disabled
/// visuals, mirrored right-to-left layout, retained-paint parity and steady-frame allocation.
/// </summary>
[TestClass]
public sealed class ScrollBarArrowTests
{
    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static (Harness Ui, ScrollViewNode Scroll) Open(
        ScrollAxes axes = ScrollAxes.Vertical,
        bool rightToLeft = false,
        float scale = 1f,
        bool enabled = true,
        ScrollBarMode mode = ScrollBarMode.AlwaysShown,
        float width = 200,
        float height = 200)
    {
        AppTheme.ScrollBars = mode;
        ScrollViewNode scroll = null!;
        Harness ui = Harness.Open(() =>
        {
            scroll = ScrollView(Stack().Width(600).Height(600), axes).Width(width).Height(height);
            if (!enabled)
                scroll.Enabled(false);
            return Column(scroll).Direction(rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight);
        }, width: MathF.Max(300, width + 40), height: MathF.Max(300, height + 40), scale: scale);
        return (ui, scroll);
    }

    private static Theme WithDistinctArrowColors() => Theme.Light.With(b => b
        .Set(ScrollBarColors.Arrow, Color.Rgb(40, 50, 60))
        .Set(ScrollBarColors.ArrowPointerOver, Color.Rgb(10, 120, 220))
        .Set(ScrollBarColors.ArrowPressed, Color.Rgb(200, 40, 60)));

    private static Point StartArrowCenter(ScrollBar bar)
    {
        Point o = Origin(bar);
        if (bar.IsVertical)
            return new Point(o.X + (bar.Size.Width * 0.5f), o.Y + 6);
        float x = bar.IsRightToLeft ? o.X + bar.Size.Width - 6 : o.X + 6;
        return new Point(x, o.Y + (bar.Size.Height * 0.5f));
    }

    private static Point EndArrowCenter(ScrollBar bar)
    {
        Point o = Origin(bar);
        if (bar.IsVertical)
            return new Point(o.X + (bar.Size.Width * 0.5f), o.Y + bar.Size.Height - 6);
        float x = bar.IsRightToLeft ? o.X + 6 : o.X + bar.Size.Width - 6;
        return new Point(x, o.Y + (bar.Size.Height * 0.5f));
    }

    private static Point TrackPoint(ScrollBar bar)
    {
        Point o = Origin(bar);
        if (bar.IsVertical)
            return new Point(o.X + (bar.Size.Width * 0.5f), o.Y + bar.Size.Height - 20);
        float x = bar.IsRightToLeft ? o.X + 20 : o.X + bar.Size.Width - 20;
        return new Point(x, o.Y + (bar.Size.Height * 0.5f));
    }

    private static Point OutsideBar(ScrollViewNode scroll)
    {
        Point o = Origin(scroll);
        return new Point(o.X + (scroll.Size.Width * 0.5f), o.Y + (scroll.Size.Height * 0.5f));
    }

    private static (PathFill Start, PathFill End) ArrowSprites(Harness ui, ScrollBar bar)
    {
        Point o = Origin(bar);
        float s = ui.Host.Scale;
        float left = o.X * s;
        float top = o.Y * s;
        float right = (o.X + bar.Size.Width) * s;
        float bottom = (o.Y + bar.Size.Height) * s;

        PathFill start = default, end = default;
        bool hasStart = false, hasEnd = false;
        foreach (PathFill path in ui.Scene.PathFills)
        {
            // An arrow scaled while pressed is scaled by its clip entry's transform: its bounds as drawn.
            PathFill sprite = path;
            sprite.Bounds = ui.Scene.Clips[(int)path.Clip].Transform.Map(path.Bounds);
            Rect b = sprite.Bounds;
            float cx = b.X + (b.Width * 0.5f);
            float cy = b.Y + (b.Height * 0.5f);
            if (cx < left || cx > right || cy < top || cy > bottom)
                continue;

            bool isStart = bar.IsVertical
                ? cy < (top + bottom) * 0.5f
                : (bar.IsRightToLeft ? cx > (left + right) * 0.5f : cx < (left + right) * 0.5f);
            if (isStart)
            {
                Assert.IsFalse(hasStart, "duplicate start arrow sprite");
                start = sprite;
                hasStart = true;
            }
            else
            {
                Assert.IsFalse(hasEnd, "duplicate end arrow sprite");
                end = sprite;
                hasEnd = true;
            }
        }

        Assert.IsTrue(hasStart, "missing start arrow sprite");
        Assert.IsTrue(hasEnd, "missing end arrow sprite");
        return (start, end);
    }

    private static void AssertSmallerBounds(Rect pressed, Rect unpressed, float scale, string what)
    {
        Assert.IsLessThanOrEqualTo(unpressed.Width, pressed.Width, what + ": width should not grow");
        Assert.IsLessThanOrEqualTo(unpressed.Height, pressed.Height, what + ": height should not grow");
        Assert.IsLessThan(unpressed.Width * unpressed.Height, pressed.Width * pressed.Height, what + ": pressed area should shrink");
        if (scale >= 2f)
        {
            Assert.IsLessThan(unpressed.Width, pressed.Width, what + ": width at 2x");
            Assert.IsLessThan(unpressed.Height, pressed.Height, what + ": height at 2x");
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void VerticalArrowHoverSetsHoveredArrowAndTintsOnlyHoveredArrow(bool rightToLeft)
    {
        var (ui, scroll) = Open(ScrollAxes.Vertical, rightToLeft);
        using (ui)
        {
            ScrollBar bar = scroll.VerticalBar!;
            Theme theme = ui.Host.Theme;
            Color restColor = theme.Get(ScrollBarColors.Arrow);
            Color hoverColor = theme.Get(ScrollBarColors.ArrowPointerOver);
            Assert.AreNotEqual(restColor, hoverColor);

            Assert.AreEqual(0, bar.HoveredArrow);
            (PathFill start, PathFill end) = ArrowSprites(ui, bar);
            AssertColor(restColor, start.Color, "rest start");
            AssertColor(restColor, end.Color, "rest end");

            ui.Window.Move(StartArrowCenter(bar));
            Finish(ui);
            Assert.AreEqual(-1, bar.HoveredArrow);
            (start, end) = ArrowSprites(ui, bar);
            AssertColor(hoverColor, start.Color, "hovered start");
            AssertColor(restColor, end.Color, "unhovered end");

            ui.Window.Move(TrackPoint(bar));
            Finish(ui);
            Assert.AreEqual(0, bar.HoveredArrow);
            (start, end) = ArrowSprites(ui, bar);
            AssertColor(restColor, start.Color, "track start");
            AssertColor(restColor, end.Color, "track end");

            ui.Window.Move(EndArrowCenter(bar));
            Finish(ui);
            Assert.AreEqual(1, bar.HoveredArrow);
            (start, end) = ArrowSprites(ui, bar);
            AssertColor(restColor, start.Color, "unhovered start");
            AssertColor(hoverColor, end.Color, "hovered end");

            ui.Window.Leave();
            Finish(ui);
            Assert.AreEqual(0, bar.HoveredArrow);
            (start, end) = ArrowSprites(ui, bar);
            AssertColor(restColor, start.Color, "left start");
            AssertColor(restColor, end.Color, "left end");
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void HorizontalArrowHoverMirrorsInRtlAndTintsOnlyHoveredArrow(bool rightToLeft)
    {
        var (ui, scroll) = Open(ScrollAxes.Horizontal, rightToLeft);
        using (ui)
        {
            ScrollBar bar = scroll.HorizontalBar!;
            Theme theme = ui.Host.Theme;
            Color restColor = theme.Get(ScrollBarColors.Arrow);
            Color hoverColor = theme.Get(ScrollBarColors.ArrowPointerOver);

            Point startPoint = StartArrowCenter(bar);
            Point endPoint = EndArrowCenter(bar);
            Assert.AreEqual(rightToLeft, startPoint.X > endPoint.X, "start arrow sits on the right in RTL");

            ui.Window.Move(startPoint);
            Finish(ui);
            Assert.AreEqual(-1, bar.HoveredArrow);
            (PathFill start, PathFill end) = ArrowSprites(ui, bar);
            AssertColor(hoverColor, start.Color, "hovered horizontal start");
            AssertColor(restColor, end.Color, "unhovered horizontal end");

            ui.Window.Move(endPoint);
            Finish(ui);
            Assert.AreEqual(1, bar.HoveredArrow);
            (start, end) = ArrowSprites(ui, bar);
            AssertColor(restColor, start.Color, "unhovered horizontal start");
            AssertColor(hoverColor, end.Color, "hovered horizontal end");

            ui.Window.Move(OutsideBar(scroll));
            Finish(ui);
            Assert.AreEqual(0, bar.HoveredArrow);
            (start, end) = ArrowSprites(ui, bar);
            AssertColor(restColor, start.Color, "outside start");
            AssertColor(restColor, end.Color, "outside end");
        }
    }

    [TestMethod]
    [DataRow(true, false, 1f)]
    [DataRow(true, true, 2f)]
    [DataRow(false, false, 1f)]
    [DataRow(false, true, 1f)]
    [DataRow(false, true, 2f)]
    public void PressingArrowsSetsPressedArrowUsesArrowPressedAndScalesDownToZeroPointEightSevenFive(bool vertical, bool rightToLeft, float scale)
    {
        AppTheme.Light = WithDistinctArrowColors();
        var (ui, scroll) = Open(vertical ? ScrollAxes.Vertical : ScrollAxes.Horizontal, rightToLeft, scale);
        using (ui)
        {
            ScrollBar bar = vertical ? scroll.VerticalBar! : scroll.HorizontalBar!;
            Theme theme = ui.Host.Theme;
            Color restColor = theme.Get(ScrollBarColors.Arrow);
            Color hoverColor = theme.Get(ScrollBarColors.ArrowPointerOver);
            Color pressedColor = theme.Get(ScrollBarColors.ArrowPressed);

            (PathFill unpressedStart, PathFill unpressedEnd) = ArrowSprites(ui, bar);

            // Start arrow press (after moving away from 0 via End arrow so both directions can step).
            Point endPoint = EndArrowCenter(bar);
            ui.Window.Move(endPoint);
            Finish(ui);
            ui.Window.Down(endPoint);
            Finish(ui);

            Assert.AreEqual(1, bar.PressedArrow);
            Assert.AreEqual(1, bar.HoveredArrow);
            (PathFill start, PathFill end) = ArrowSprites(ui, bar);
            AssertColor(restColor, start.Color, "unpressed start during end press");
            Assert.AreEqual(unpressedStart.Bounds, start.Bounds, "start keeps rest bounds");
            AssertColor(pressedColor, end.Color, "pressed end");
            AssertSmallerBounds(end.Bounds, unpressedEnd.Bounds, scale, "pressed end");

            ui.Window.Up(endPoint);
            Finish(ui);
            Assert.AreEqual(0, bar.PressedArrow);
            Assert.AreEqual(1, bar.HoveredArrow);
            (_, end) = ArrowSprites(ui, bar);
            AssertColor(hoverColor, end.Color, "released end returns to hover");
            Assert.AreEqual(unpressedEnd.Bounds, end.Bounds, "released end restores rest bounds");

            // Now press the start arrow.
            Point startPoint = StartArrowCenter(bar);
            ui.Window.Move(startPoint);
            Finish(ui);
            ui.Window.Down(startPoint);
            Finish(ui);

            Assert.AreEqual(-1, bar.PressedArrow);
            Assert.AreEqual(-1, bar.HoveredArrow);
            (start, end) = ArrowSprites(ui, bar);
            AssertColor(pressedColor, start.Color, "pressed start");
            AssertSmallerBounds(start.Bounds, unpressedStart.Bounds, scale, "pressed start");
            AssertColor(restColor, end.Color, "unpressed end during start press");
            Assert.AreEqual(unpressedEnd.Bounds, end.Bounds, "end keeps rest bounds");

            ui.Window.Up(startPoint);
            Finish(ui);
            Assert.AreEqual(0, bar.PressedArrow);
            Assert.AreEqual(-1, bar.HoveredArrow);
            (start, _) = ArrowSprites(ui, bar);
            AssertColor(hoverColor, start.Color, "released start returns to hover");
            Assert.AreEqual(unpressedStart.Bounds, start.Bounds, "released start restores rest bounds");
        }
    }

    [TestMethod]
    public void HighContrastUsesHighlightForHoveredAndPressedArrows()
    {
        AppTheme.Mode = ThemeMode.HighContrast;
        var (ui, scroll) = Open(ScrollAxes.Vertical, scale: 2f);
        using (ui)
        {
            ScrollBar bar = scroll.VerticalBar!;
            Theme theme = ui.Host.Theme;
            Color buttonText = theme.HighContrastColors.ButtonText;
            Color highlight = theme.HighContrastColors.Highlight;
            Assert.AreNotEqual(buttonText, highlight);

            AssertColor(buttonText, theme.Get(ScrollBarColors.Arrow), "HC Arrow");
            AssertColor(highlight, theme.Get(ScrollBarColors.ArrowPointerOver), "HC ArrowPointerOver");
            AssertColor(highlight, theme.Get(ScrollBarColors.ArrowPressed), "HC ArrowPressed");

            (PathFill restStart, PathFill restEnd) = ArrowSprites(ui, bar);
            AssertColor(buttonText, restStart.Color, "HC rest start");
            AssertColor(buttonText, restEnd.Color, "HC rest end");

            Point endPoint = EndArrowCenter(bar);
            ui.Window.Move(endPoint);
            Finish(ui);
            (PathFill hoveredStart, PathFill hoveredEnd) = ArrowSprites(ui, bar);
            AssertColor(buttonText, hoveredStart.Color, "HC unhovered start");
            AssertColor(highlight, hoveredEnd.Color, "HC hovered end");
            Assert.AreEqual(restEnd.Bounds, hoveredEnd.Bounds, "HC hover stays 1.0 scale");

            ui.Window.Down(endPoint);
            Finish(ui);
            (PathFill pressedStart, PathFill pressedEnd) = ArrowSprites(ui, bar);
            AssertColor(buttonText, pressedStart.Color, "HC unpressed start");
            AssertColor(highlight, pressedEnd.Color, "HC pressed end");
            AssertSmallerBounds(pressedEnd.Bounds, restEnd.Bounds, 2f, "HC pressed end");
        }
    }

    [TestMethod]
    public void DraggingOffPressedArrowClearsPressedArrowAndDraggingBackRestoresIt()
    {
        AppTheme.Light = WithDistinctArrowColors();
        var (ui, scroll) = Open(ScrollAxes.Vertical);
        using (ui)
        {
            ScrollBar bar = scroll.VerticalBar!;
            Theme theme = ui.Host.Theme;
            Color restColor = theme.Get(ScrollBarColors.Arrow);
            Color hoverColor = theme.Get(ScrollBarColors.ArrowPointerOver);
            Color pressedColor = theme.Get(ScrollBarColors.ArrowPressed);

            (PathFill unpressedStart, PathFill unpressedEnd) = ArrowSprites(ui, bar);
            Point endPoint = EndArrowCenter(bar);
            Point trackPoint = TrackPoint(bar);
            Point startPoint = StartArrowCenter(bar);
            Point outsidePoint = OutsideBar(scroll);

            ui.Window.Move(endPoint);
            Finish(ui);
            ui.Window.Down(endPoint);
            Finish(ui);
            Assert.AreEqual(1, bar.PressedArrow);

            // Drag onto track (still inside the bar).
            ui.Window.Move(trackPoint);
            Finish(ui);
            Assert.AreEqual(0, bar.PressedArrow);
            Assert.AreEqual(0, bar.HoveredArrow);
            (_, PathFill end) = ArrowSprites(ui, bar);
            AssertColor(restColor, end.Color, "dragged to track");
            Assert.AreEqual(unpressedEnd.Bounds, end.Bounds, "dragged to track restores bounds");

            // Drag back onto pressed arrow.
            ui.Window.Move(endPoint);
            Finish(ui);
            Assert.AreEqual(1, bar.PressedArrow);
            Assert.AreEqual(1, bar.HoveredArrow);
            (_, end) = ArrowSprites(ui, bar);
            AssertColor(pressedColor, end.Color, "dragged back from track");
            AssertSmallerBounds(end.Bounds, unpressedEnd.Bounds, 1f, "dragged back from track");

            // Drag completely outside the bar.
            ui.Window.Move(outsidePoint);
            Finish(ui);
            Assert.AreEqual(0, bar.PressedArrow);
            Assert.AreEqual(0, bar.HoveredArrow);
            (_, end) = ArrowSprites(ui, bar);
            AssertColor(restColor, end.Color, "dragged outside bar");
            Assert.AreEqual(unpressedEnd.Bounds, end.Bounds, "dragged outside bar restores bounds");

            // Drag back from outside onto the pressed arrow.
            ui.Window.Move(endPoint);
            Finish(ui);
            Assert.AreEqual(1, bar.PressedArrow);
            Assert.AreEqual(1, bar.HoveredArrow);
            (_, end) = ArrowSprites(ui, bar);
            AssertColor(pressedColor, end.Color, "dragged back from outside");
            AssertSmallerBounds(end.Bounds, unpressedEnd.Bounds, 1f, "dragged back from outside");

            // Drag onto the opposite arrow: must NOT press the opposite arrow.
            ui.Window.Move(startPoint);
            Finish(ui);
            Assert.AreEqual(0, bar.PressedArrow);
            Assert.AreEqual(-1, bar.HoveredArrow);
            (PathFill start, _) = ArrowSprites(ui, bar);
            (_, end) = ArrowSprites(ui, bar);
            AssertColor(hoverColor, start.Color, "opposite arrow only hovered");
            Assert.AreEqual(unpressedStart.Bounds, start.Bounds, "opposite arrow not scaled");
            AssertColor(restColor, end.Color, "original arrow unpressed");
            Assert.AreEqual(unpressedEnd.Bounds, end.Bounds, "original arrow restored");

            // Drag back to original arrow, then drag outside and release.
            ui.Window.Move(endPoint);
            Finish(ui);
            Assert.AreEqual(1, bar.PressedArrow);
            ui.Window.Move(outsidePoint);
            Finish(ui);
            ui.Window.Up(outsidePoint);
            Finish(ui);
            Assert.AreEqual(0, bar.PressedArrow);
            Assert.AreEqual(0, bar.HoveredArrow);
        }
    }

    [TestMethod]
    public void CancellingPressClearsPressedAndHoveredArrow()
    {
        AppTheme.Light = WithDistinctArrowColors();
        var (ui, scroll) = Open(ScrollAxes.Vertical);
        using (ui)
        {
            ScrollBar bar = scroll.VerticalBar!;
            Color restColor = ui.Host.Theme.Get(ScrollBarColors.Arrow);
            (PathFill _, PathFill unpressedEnd) = ArrowSprites(ui, bar);

            Point endPoint = EndArrowCenter(bar);
            ui.Window.Move(endPoint);
            Finish(ui);
            ui.Window.Down(endPoint);
            Finish(ui);
            Assert.AreEqual(1, bar.PressedArrow);
            Assert.AreEqual(1, bar.HoveredArrow);

            ui.Window.Pointer(new PointerEvent(PointerEventKind.Cancel, default, PointerButton.None));
            Finish(ui);

            Assert.AreEqual(0, bar.PressedArrow);
            Assert.AreEqual(0, bar.HoveredArrow);
            (PathFill start, PathFill end) = ArrowSprites(ui, bar);
            AssertColor(restColor, start.Color, "cancelled start");
            AssertColor(restColor, end.Color, "cancelled end");
            Assert.AreEqual(unpressedEnd.Bounds, end.Bounds, "cancelled restores rest bounds");
        }
    }

    [TestMethod]
    public void DisabledScrollBarPaintsArrowDisabledAtRestScaleEvenWhenHoveredAndPressed()
    {
        var (ui, scroll) = Open(ScrollAxes.Vertical, enabled: false, scale: 2f);
        using (ui)
        {
            ScrollBar bar = scroll.VerticalBar!;
            Color disabledColor = ui.Host.Theme.Get(ScrollBarColors.ArrowDisabled).Faded(0.5f);
            (PathFill restStart, PathFill restEnd) = ArrowSprites(ui, bar);
            AssertColor(disabledColor, restStart.Color, "disabled rest start");
            AssertColor(disabledColor, restEnd.Color, "disabled rest end");

            Point endPoint = EndArrowCenter(bar);
            ui.Window.Move(endPoint);
            Finish(ui);
            ui.Window.Down(endPoint);
            Finish(ui);

            Assert.AreEqual(Point.Zero, scroll.ScrollOffset, "disabled scrollbar does not scroll");
            Assert.AreEqual(0, bar.PressedArrow, "disabled scrollbar does not enter pressed state");
            (PathFill start, PathFill end) = ArrowSprites(ui, bar);
            AssertColor(disabledColor, start.Color, "disabled start after hover/press");
            AssertColor(disabledColor, end.Color, "disabled end after hover/press");
            Assert.AreEqual(restStart.Bounds, start.Bounds, "disabled start stays 1.0 scale");
            Assert.AreEqual(restEnd.Bounds, end.Bounds, "disabled end stays 1.0 scale");
        }

        // Also verify disabling mid-press suppresses pressed colour and scale immediately.
        var (ui2, scroll2) = Open(ScrollAxes.Vertical, enabled: true, scale: 2f);
        using (ui2)
        {
            ScrollBar bar2 = scroll2.VerticalBar!;
            Color disabledColor = ui2.Host.Theme.Get(ScrollBarColors.ArrowDisabled).Faded(0.5f);
            (_, PathFill unpressedEnd) = ArrowSprites(ui2, bar2);

            Point endPoint = EndArrowCenter(bar2);
            ui2.Window.Move(endPoint);
            Finish(ui2);
            ui2.Window.Down(endPoint);
            Finish(ui2);
            Assert.AreEqual(1, bar2.PressedArrow);

            scroll2.IsEnabled = false;
            Finish(ui2);
            (_, PathFill disabledEnd) = ArrowSprites(ui2, bar2);
            AssertColor(disabledColor, disabledEnd.Color, "disabled mid-press colour");
            Assert.AreEqual(unpressedEnd.Bounds, disabledEnd.Bounds, "disabled mid-press restores 1.0 scale");
        }
    }

    [TestMethod]
    public void AutoHideExpandedBarShowsArrowHoverState()
    {
        AppTheme.Light = WithDistinctArrowColors();
        var (ui, scroll) = Open(ScrollAxes.Vertical, mode: ScrollBarMode.AutoHide);
        using (ui)
        {
            ScrollBar bar = scroll.VerticalBar!;
            Theme theme = ui.Host.Theme;
            Color restColor = theme.Get(ScrollBarColors.Arrow);
            Color hoverColor = theme.Get(ScrollBarColors.ArrowPointerOver);

            Point startPoint = StartArrowCenter(bar);
            ui.Window.Move(startPoint);
            Finish(ui);
            Assert.AreEqual(-1, bar.HoveredArrow);
            Assert.IsFalse(bar.IsExpanded);

            ui.Window.Wait(TimeSpan.FromMilliseconds(400));
            Finish(ui);
            Assert.IsTrue(bar.IsExpanded);
            (PathFill start, PathFill end) = ArrowSprites(ui, bar);
            AssertColor(hoverColor, start.Color, "auto-hide expanded hovered start");
            AssertColor(restColor, end.Color, "auto-hide expanded unhovered end");

            ui.Window.Move(TrackPoint(bar));
            Finish(ui);
            Assert.AreEqual(0, bar.HoveredArrow);
            (start, end) = ArrowSprites(ui, bar);
            AssertColor(restColor, start.Color, "auto-hide expanded track start");
            AssertColor(restColor, end.Color, "auto-hide expanded track end");
        }
    }

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(false, true)]
    public void RetainedPaintMatchesFullRepaintAcrossArrowHoverPressMoveAndRelease(bool vertical, bool rightToLeft)
    {
        AppTheme.Light = WithDistinctArrowColors();
        var (ui, scroll) = Open(vertical ? ScrollAxes.Vertical : ScrollAxes.Horizontal, rightToLeft);
        using (ui)
        {
            ScrollBar bar = vertical ? scroll.VerticalBar! : scroll.HorizontalBar!;
            Point startPoint = StartArrowCenter(bar);
            Point endPoint = EndArrowCenter(bar);
            Point trackPoint = TrackPoint(bar);

            AssertSameAsFullRepaint(ui, "rest");

            ui.Window.Move(endPoint);
            Finish(ui);
            (int painted, _) = AssertSameAsFullRepaint(ui, "hover end arrow");
            Assert.IsGreaterThan(0, painted, "hovering arrow repaints");

            ui.Window.Down(endPoint);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "press end arrow");

            ui.Window.Move(trackPoint);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "drag to track");

            ui.Window.Move(endPoint);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "drag back onto end arrow");

            ui.Window.Up(endPoint);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "release end arrow");

            ui.Window.Move(startPoint);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "move to start arrow");

            ui.Window.Leave();
            Finish(ui);
            AssertSameAsFullRepaint(ui, "leave bar");
        }
    }

    [TestMethod]
    public void HoverAndPressTransitionsAllocateNothingOnceWarm()
    {
        AppTheme.Light = WithDistinctArrowColors();
        var (ui, scroll) = Open(ScrollAxes.Vertical);
        using (ui)
        {
            scroll.ScrollTo(0, 100);
            Finish(ui);

            ScrollBar bar = scroll.VerticalBar!;
            Point start = StartArrowCenter(bar);
            Point track = TrackPoint(bar);
            Point end = EndArrowCenter(bar);

            void Round()
            {
                ui.Window.Move(start);
                Finish(ui);
                ui.Window.Down(start);
                Finish(ui);
                ui.Window.Move(track);
                Finish(ui);
                ui.Window.Move(start);
                Finish(ui);
                ui.Window.Up(start);
                Finish(ui);
                ui.Window.Move(end);
                Finish(ui);
                ui.Window.Down(end);
                Finish(ui);
                ui.Window.Up(end);
                Finish(ui);
                ui.Window.Leave();
                Finish(ui);
            }

            Assert.AreEqual(0, Allocations(Round));
        }
    }

    [TestMethod]
    public void TinyBarStillClassifiesStartAndEndHalvesWithoutOverlap()
    {
        var (ui, scroll) = Open(ScrollAxes.Vertical, height: 20);
        using (ui)
        {
            ScrollBar bar = scroll.VerticalBar!;
            Assert.IsLessThan(24f, bar.Size.Height, "bar shorter than twice ArrowLength");
            Point o = Origin(bar);
            float x = o.X + (bar.Size.Width * 0.5f);

            Point topHalf = new(x, o.Y + (bar.Size.Height * 0.25f));
            Point bottomHalf = new(x, o.Y + (bar.Size.Height * 0.75f));

            ui.Window.Move(topHalf);
            Finish(ui);
            Assert.AreEqual(-1, bar.HoveredArrow);

            ui.Window.Move(bottomHalf);
            Finish(ui);
            Assert.AreEqual(1, bar.HoveredArrow);

            ui.Window.Down(bottomHalf);
            Finish(ui);
            Assert.AreEqual(1, bar.PressedArrow);

            ui.Window.Move(topHalf);
            Finish(ui);
            Assert.AreEqual(-1, bar.HoveredArrow);
            Assert.AreEqual(0, bar.PressedArrow);
        }
    }
}
