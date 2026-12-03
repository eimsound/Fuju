using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class ScrollViewTests
{
    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    [TestMethod]
    public void ZoomedContentIsMeasuredPointedAtAndRevealedAtItsZoom()
    {
        Point local = default;
        StackLayout target = Box(40, 20).Clickable(() => { }).OnPointerPressed(e => local = e.Position);
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(
            () => Column(scroll = ScrollView(Column(Box(100, 60), Row(Box(20, 20), target)).AlignItems(Align.Start), ScrollAxes.Both).Width(200).Height(150)).AlignItems(Align.Start),
            width: 300, height: 400);

        scroll.ChangeZoom(2, focalPoint: new Point(0, 0));
        ui.Settle();
        Assert.AreEqual(new Rect(40, 120, 80, 40), target.BoundsInWindow, "at (20, 60) in the content, twice the size");

        ui.Window.Click(new Point(60, 130));
        Assert.AreEqual((10f, 5f), (local.X, local.Y), "the pointer in the target's own coordinates");

        Scroller.BringIntoView(target);
        ui.Settle();
        Assert.AreEqual(10f, scroll.ScrollOffset.Y, 0.01f, "the zoomed target's bottom edge at the viewport's");
    }

    /// <summary>Ten rows 50 high in a vertical scroll 200 high, in a 300 by 400 window.</summary>
    private static (Harness Ui, ScrollViewNode Scroll, StackLayout[] Rows) OpenList(Func<Node, Node>? wrap = null)
    {
        var rows = new StackLayout[10];
        ScrollViewNode scroll = null!;
        Harness ui = Harness.Open(() =>
        {
            var column = new ColumnLayout();
            for (int i = 0; i < rows.Length; i++)
                column.Add(rows[i] = Stack().Height(50));
            scroll = ScrollView(column.AlignItems(Align.Stretch)).Height(200);
            return wrap is null ? Column(scroll).AlignItems(Align.Stretch) : wrap(scroll);
        }, width: 300, height: 400);
        return (ui, scroll, rows);
    }

    private static void Gesture(Harness ui, float x, float y, float dy, ScrollPhase phase, bool momentum = false) =>
        ui.Window.Events.OnScroll(new ScrollEvent(new Point(x, y), 0, dy) { IsPrecise = true, Phase = phase, IsMomentum = momentum });

    [TestMethod]
    public void TheContentIsMeasuredUnboundedAlongTheAxisAndTheExtentsAreTracked()
    {
        var (ui, scroll, rows) = OpenList();
        using (ui)
        {
            Assert.AreEqual(new Size(300, 200), scroll.Size);
            Assert.AreEqual(new Size(300, 200), scroll.ViewportSize);
            Assert.AreEqual(new Size(300, 500), scroll.ContentSize);
            Assert.AreEqual(new Point(0, 300), scroll.MaxScrollOffset);
            Assert.AreEqual(300, rows[0].Size.Width, "Across the axis the content gets the container's constraints.");
        }
    }

    [TestMethod]
    public void TheWheelScrollsAndHitTestingFollowsTheContent()
    {
        var (ui, scroll, rows) = OpenList();
        using (ui)
        {
            ui.Window.Scroll(100, 100, 0, 120);
            Assert.AreEqual(new Point(0, 120), scroll.ScrollOffset);
            Assert.AreEqual(-120, scroll.Content.Position.Y);
            Assert.AreSame(rows[2], ui.Host.HitTest(new Point(100, 10)), "120 + 10 falls in the third row.");

            ui.Window.Scroll(100, 100, 0, 1000);
            Assert.AreEqual(300, scroll.ScrollOffset.Y, "Clamped at the end.");
            ui.Window.Scroll(100, 100, 0, -5000);
            Assert.AreEqual(0, scroll.ScrollOffset.Y, "Clamped at the start.");
        }
    }

    [TestMethod]
    public void ScrollingRepaintsWithoutLayout()
    {
        CountingColumn content = null!;
        ScrollViewNode scroll = null!;
        int arrangesBefore;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(content = new CountingColumn(Box(10, 1000))).Height(200)).AlignItems(Align.Stretch), width: 300, height: 400);
        arrangesBefore = content.Arranges;
        int renders = ui.Renderer.RenderCount;

        ui.Window.Scroll(10, 10, 0, 300);
        Assert.IsTrue(ui.Window.FramePending);
        ui.Settle();
        Assert.AreEqual(arrangesBefore, content.Arranges, "Scrolling only moves the content.");
        Assert.AreEqual(renders + 1, ui.Renderer.RenderCount);
        Assert.AreEqual(-300, content.Position.Y);
    }

    [TestMethod]
    public void ContentOutsideTheViewportIsClippedForHitTestingAndPainting()
    {
        StackLayout below = Box(300, 100);
        var (ui, scroll, rows) = OpenList(s => Column(s, below).AlignItems(Align.Stretch));
        using (ui)
        {
            // Row 5 lies at 250..300 in the content, under the viewport's bottom edge.
            Assert.AreSame(below, ui.Host.HitTest(new Point(10, 260)));
            Assert.AreEqual(1, ui.Scene.Clips.Length - 1, "The scroll pushes one clip.");
            Assert.AreEqual(new Rect(0, 0, 300, 200), ui.Scene.Clips[1].Bounds);
        }
    }

    [TestMethod]
    public void AnEdgeLetsTheEventGoToTheOuterContainer()
    {
        ScrollViewNode inner = null!;
        ScrollViewNode outer = null!;
        using var ui = Harness.Open(
            () => outer = ScrollView(Column(inner = ScrollView(Box(100, 300)).Height(100), Box(100, 500))).Height(300),
            width: 300, height: 300);

        ui.Window.Scroll(10, 10, 0, 150);
        Assert.AreEqual(150, inner.ScrollOffset.Y);
        Assert.AreEqual(0, outer.ScrollOffset.Y);

        ui.Window.Scroll(10, 10, 0, 150);
        Assert.AreEqual(200, inner.ScrollOffset.Y, "Clamped, and it moved, so it handled the event.");
        Assert.AreEqual(0, outer.ScrollOffset.Y);

        ui.Window.Scroll(10, 10, 0, 50);
        Assert.AreEqual(50, outer.ScrollOffset.Y, "The inner container is at its end.");
    }

    [TestMethod]
    public void AGestureAndItsMomentumStayWithTheContainerThatTookIt()
    {
        ScrollViewNode inner = null!;
        ScrollViewNode outer = null!;
        using var ui = Harness.Open(
            () => outer = ScrollView(Column(inner = ScrollView(Box(100, 300)).Height(100), Box(100, 500))).Height(300),
            width: 300, height: 300);

        Gesture(ui, 10, 10, 0, ScrollPhase.MayBegin);
        Gesture(ui, 10, 10, 100, ScrollPhase.Began);
        Gesture(ui, 10, 10, 150, ScrollPhase.Changed);
        Assert.AreEqual(200, inner.ScrollOffset.Y);
        Gesture(ui, 10, 10, 50, ScrollPhase.Changed);
        Gesture(ui, 10, 10, 0, ScrollPhase.Ended);
        Gesture(ui, 10, 10, 40, ScrollPhase.Began, momentum: true);
        Gesture(ui, 10, 10, 20, ScrollPhase.Changed, momentum: true);
        Assert.AreEqual(0, outer.ScrollOffset.Y, "The inner container keeps the gesture at its edge.");
        Gesture(ui, 10, 10, 0, ScrollPhase.Ended, momentum: true);

        // A new gesture starts at the inner container's end, so the outer one takes it.
        Gesture(ui, 10, 10, 0, ScrollPhase.MayBegin);
        Gesture(ui, 10, 10, 30, ScrollPhase.Began);
        Gesture(ui, 10, 10, 30, ScrollPhase.Changed);
        Assert.AreEqual(60, outer.ScrollOffset.Y);
        Gesture(ui, 10, 10, -100, ScrollPhase.Changed);
        Assert.AreEqual(0, outer.ScrollOffset.Y, "Latched to the outer one even though the inner one could now move.");
        Assert.AreEqual(200, inner.ScrollOffset.Y);
    }

    [TestMethod]
    public void KeysScrollTheFocusedContainer()
    {
        var (ui, scroll, _) = OpenList();
        using (ui)
        {
            Assert.IsTrue(scroll.Focus());
            Assert.IsTrue(ui.Window.KeyDown(NamedKey.ArrowDown));
            Assert.AreEqual(40, scroll.ScrollOffset.Y);
            ui.Window.KeyDown(NamedKey.PageDown);
            Assert.AreEqual(215, scroll.ScrollOffset.Y, "A page is seven eighths of 200.");
            ui.Window.KeyDown(NamedKey.End);
            Assert.AreEqual(300, scroll.ScrollOffset.Y);
            Assert.IsFalse(ui.Window.KeyDown(NamedKey.ArrowDown), "At the end the key is not handled.");
            ui.Window.KeyDown(Key.Space, KeyModifiers.Shift);
            Assert.AreEqual(125, scroll.ScrollOffset.Y);
            ui.Window.KeyDown(NamedKey.Home);
            Assert.AreEqual(0, scroll.ScrollOffset.Y);
            ui.Window.KeyDown(Key.Space);
            Assert.AreEqual(175, scroll.ScrollOffset.Y);
            Assert.IsFalse(ui.Window.KeyDown(NamedKey.ArrowDown, KeyModifiers.Control));
        }
    }

    [TestMethod]
    public void KeysBubbleFromAFocusedDescendant()
    {
        StackLayout button = Box(50, 20).Clickable(() => { });
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(Column(button, Box(10, 1000))).Height(200)).AlignItems(Align.Stretch), width: 300, height: 400);
        button.Focus();
        ui.Window.KeyDown(NamedKey.ArrowDown);
        Assert.AreEqual(40, scroll.ScrollOffset.Y);
        Assert.IsTrue(button.IsFocused);
    }

    [TestMethod]
    public void TabVisitsTheContainerThenItsContentInTreeOrder()
    {
        StackLayout first = Box(50, 20).Clickable(() => { }), second = Box(50, 20).Clickable(() => { });
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(Column(first, Box(10, 1000), second)).Height(200)).AlignItems(Align.Stretch), width: 300, height: 400);
        ui.Window.Tab();
        Assert.IsTrue(scroll.IsFocused);
        ui.Window.Tab();
        Assert.IsTrue(first.IsFocused);
        ui.Window.Tab();
        Assert.IsTrue(second.IsFocused, "Content outside the viewport still takes part in traversal.");
    }

    [TestMethod]
    public void FocusMovedByTheKeyboardOrTheProgramIsScrolledIntoView()
    {
        StackLayout first = Box(50, 20).Clickable(() => { }), second = Box(50, 20).Clickable(() => { });
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(Column(first, Box(10, 1000), second)).Height(200)).AlignItems(Align.Stretch), width: 300, height: 400);
        ui.Window.Tab();
        ui.Window.Tab();
        Assert.AreEqual(0, scroll.ScrollOffset.Y);
        ui.Window.Tab();
        Assert.IsTrue(second.IsFocused);
        Assert.AreEqual(scroll.MaxScrollOffset.Y, scroll.ScrollOffset.Y, "Tab reveals the node it lands on.");

        Assert.IsTrue(first.Focus());
        Assert.AreEqual(0, scroll.ScrollOffset.Y, "So does focusing from code.");
    }

    [TestMethod]
    public void AHorizontalScrollStartsAtTheStartEdgeInMirroredLayout()
    {
        StackLayout first = Box(100, 20), last = Box(100, 20);
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(Row(first, Box(300, 20), last), ScrollAxes.Horizontal)).AlignItems(Align.Stretch), width: 200, height: 100);
        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();

        Assert.AreEqual(300, scroll.MaxScrollOffset.X);
        Assert.AreEqual(-300, scroll.Content.Position.X, "Offset zero shows the content's right edge.");
        Assert.AreSame(first, ui.Host.HitTest(new Point(150, 5)), "Above the overlay bar at the bottom.");

        ui.Window.Scroll(10, 10, 50, 0);
        Assert.AreEqual(0, scroll.ScrollOffset.X, "Scrolling right is backwards in mirrored layout, and it is at the start.");
        ui.Window.Scroll(10, 10, -120, 0);
        Assert.AreEqual(120, scroll.ScrollOffset.X);
        Assert.AreEqual(-180, scroll.Content.Position.X);

        scroll.Focus();
        ui.Window.KeyDown(NamedKey.ArrowLeft);
        Assert.AreEqual(160, scroll.ScrollOffset.X, "The left arrow moves towards the end.");
        ui.Window.KeyDown(NamedKey.End);
        Assert.AreSame(last, ui.Host.HitTest(new Point(50, 5)));
    }

    [TestMethod]
    public void AVerticalWheelScrollsAHorizontalContainerOnlyWithShift()
    {
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(Box(1000, 20), ScrollAxes.Horizontal)).AlignItems(Align.Stretch), width: 200, height: 100);
        ui.Window.Scroll(10, 10, 0, 60, precise: false);
        ui.Window.Settle(100);
        Assert.AreEqual(new Point(0, 0), scroll.ScrollOffset, "Unshifted vertical wheel is left for enclosing vertical scrollers.");
        ui.Window.Events.OnScroll(new ScrollEvent(new Point(10, 10), 0, 60) { Modifiers = KeyModifiers.Shift });
        ui.Window.Settle(300);
        Assert.AreEqual(new Point(60, 0), scroll.ScrollOffset);
        ui.Window.Events.OnScroll(new ScrollEvent(new Point(10, 10), 0, 30) { IsPrecise = true, Modifiers = KeyModifiers.Shift });
        Assert.AreEqual(60, scroll.ScrollOffset.X, "Precise vertical deltas are not converted.");
    }

    [TestMethod]
    public void AVerticalWheelOverANestedHorizontalScrollerScrollsTheOuterVerticalPage()
    {
        ScrollViewNode outer = null!;
        ScrollViewNode inner = null!;
        using var ui = Harness.Open(() =>
            outer = ScrollView(Column(
                Box(200, 40),
                inner = ScrollView(Box(1000, 60), ScrollAxes.Horizontal).Height(60),
                Box(200, 600)).AlignItems(Align.Stretch)).Height(200),
            width: 200, height: 200);

        ui.Window.Scroll(50, 60, 0, 80, precise: false);
        ui.Window.Settle(300);
        Assert.AreEqual(new Point(0, 0), inner.ScrollOffset, "Unshifted vertical wheel over inner horizontal code block must not scroll it.");
        Assert.AreEqual(new Point(0, 80), outer.ScrollOffset, "Outer vertical page scrolls cleanly past the inner horizontal scroller.");
    }

    [TestMethod]
    public void BothAxesScrollIndependently()
    {
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => scroll = ScrollView(Box(1000, 1000), ScrollAxes.Both), width: 200, height: 100);
        ui.Window.Events.OnScroll(new ScrollEvent(new Point(10, 10), 30, 40) { IsPrecise = true });
        Assert.AreEqual(new Point(30, 40), scroll.ScrollOffset);
        Assert.AreEqual(new Point(-30, -40), scroll.Content.Position);
        Assert.IsTrue(scroll.VerticalBar!.IsVisible);
        Assert.IsTrue(scroll.HorizontalBar!.IsVisible);
        Assert.AreEqual(new Rect(187, 1, 12, 85), scroll.VerticalBar.Bounds, "12 thick, 1 in from the edges, leaving the corner to the horizontal one.");
        Assert.AreEqual(new Rect(1, 87, 185, 12), scroll.HorizontalBar.Bounds);
    }

    [TestMethod]
    public void ScrollToAndScrollIntoView()
    {
        var (ui, scroll, rows) = OpenList();
        using (ui)
        {
            scroll.ScrollTo(0, 40);
            Assert.AreEqual(40, scroll.ScrollOffset.Y);
            scroll.ScrollIntoView(rows[1]);
            Assert.AreEqual(40, scroll.ScrollOffset.Y, "Already fully visible.");
            scroll.ScrollIntoView(rows[8]);
            Assert.AreEqual(250, scroll.ScrollOffset.Y, "Its bottom at the viewport's bottom.");
            scroll.ScrollIntoView(rows[0]);
            Assert.AreEqual(0, scroll.ScrollOffset.Y, "Its top at the viewport's top.");
            scroll.ScrollIntoView(rows[4], ScrollAlignment.Center);
            Assert.AreEqual(125, scroll.ScrollOffset.Y);
            scroll.ScrollIntoView(rows[9], ScrollAlignment.Start);
            Assert.AreEqual(300, scroll.ScrollOffset.Y, "Clamped.");
            Assert.ThrowsExactly<ArgumentException>(() => scroll.ScrollIntoView(ui.Root));
        }
    }

    [TestMethod]
    public void ScrollIntoViewBeforeLayoutWaitsForIt()
    {
        var items = new StateList<int> { 1 };
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(Column(For(() => items, i => i, i => Stack().Height(50)))).Height(100)).AlignItems(Align.Stretch), width: 100, height: 200);
        for (int i = 2; i <= 10; i++)
            items.Add(i);
        Reactive.Flush();
        Node last = scroll.Content.Children[0].Children[^1];
        scroll.ScrollIntoView(last);
        ui.Settle();
        Assert.AreEqual(400, scroll.ScrollOffset.Y);
    }

    [TestMethod]
    public void BringIntoViewScrollsEveryContainerAroundANode()
    {
        StackLayout target = Box(50, 50);
        ScrollViewNode inner = null!, outer = null!;
        using var ui = Harness.Open(
            () => outer = ScrollView(Column(Box(10, 400), inner = ScrollView(Column(Box(10, 300), target)).Height(100))).Height(200),
            width: 300, height: 200);
        Scroller.BringIntoView(target);
        Assert.AreEqual(250, inner.ScrollOffset.Y);
        Assert.AreEqual(300, outer.ScrollOffset.Y, "The inner container, 400..500, is brought to the bottom.");
        Assert.AreSame(target, ui.Host.HitTest(new Point(10, 150)));
    }

    [TestMethod]
    public void TheOffsetIsTrackedState()
    {
        ScrollViewNode scroll = null!;
        TextNode label = null!;
        using var ui = Harness.Open(
            () =>
            {
                scroll = ScrollView(Box(10, 1000)).Height(100);
                return Column(label = Text(() => "y=" + scroll.ScrollOffset.Y), scroll).AlignItems(Align.Stretch);
            },
            width: 100, height: 200);
        ui.Settle();
        Assert.AreEqual("y=0", label.Content);
        ui.Window.Scroll(10, 50, 0, 77);
        ui.Settle();
        Assert.AreEqual("y=77", label.Content);
    }

    [TestMethod]
    public void TheOffsetIsClampedWhenTheContentShrinks()
    {
        StackLayout content = Box(10, 1000);
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(content).Height(100)).AlignItems(Align.Stretch), width: 100, height: 200);
        scroll.ScrollTo(0, 800);
        content.FixedHeight = 300;
        ui.Settle();
        Assert.AreEqual(200, scroll.ScrollOffset.Y);
        Assert.AreEqual(-200, content.Position.Y);
    }

    [TestMethod]
    public void TheThumbShowsTheVisiblePart()
    {
        var (ui, scroll, _) = OpenList();
        using (ui)
        {
            ScrollBar bar = scroll.VerticalBar!;
            Assert.IsTrue(bar.IsVisible);
            Assert.IsNull(scroll.HorizontalBar);
            Assert.AreEqual(new Rect(287, 1, 12, 198), bar.Bounds, "WinUI's 12 px bar, 1 px in from the edges");

            // The track is 198 less the two 12 px arrows; the viewport is 2/5 of the content.
            Assert.AreEqual(174 * 0.4f, bar.Thumb.Size.Height, 0.01f);
            Assert.AreEqual(new Point(0, 12), bar.Thumb.Position);
            scroll.ScrollTo(0, 150);
            Assert.AreEqual(12 + ((174 - (174 * 0.4f)) / 2), bar.Thumb.Position.Y, 0.01f);
        }
    }

    [TestMethod]
    public void DraggingTheThumbScrollsInProportion()
    {
        var (ui, scroll, _) = OpenList();
        using (ui)
        {
            ScrollBarThumb thumb = scroll.VerticalBar!.Thumb;
            Point start = UITest.CenterOf(thumb);
            ui.Window.Move(start.X, start.Y);
            ui.Window.Down(start.X, start.Y);
            Assert.IsTrue(thumb.IsDragging);
            float travel = 174 - (174 * 0.4f);
            ui.Window.Move(start.X + 30, start.Y + (travel / 2));
            Assert.AreEqual(150, scroll.ScrollOffset.Y, 0.01f);
            ui.Window.Move(start.X, start.Y + 1000);
            Assert.AreEqual(300, scroll.ScrollOffset.Y);
            ui.Window.Up(start.X, start.Y + 1000);
            Assert.IsFalse(thumb.IsDragging);
            Assert.IsTrue(scroll.IsFocused, "Pressing the bar focuses its container.");
        }
    }

    [TestMethod]
    public void PressingTheTrackPagesTowardsThePress()
    {
        var (ui, scroll, _) = OpenList();
        using (ui)
        {
            ui.Window.Click(293, 170);
            Assert.AreEqual(175, scroll.ScrollOffset.Y);
            ui.Window.Click(293, 30);
            Assert.AreEqual(0, scroll.ScrollOffset.Y);
        }
    }

    [TestMethod]
    public void BarsAreHiddenWithoutOverflowOrWhenTurnedOff()
    {
        ScrollViewNode fits = null!, off = null!;
        using var ui = Harness.Open(() => Column(fits = ScrollView(Box(10, 50)).Height(100), off = ScrollView(Box(10, 500)).Height(100).ScrollBars(false)).AlignItems(Align.Stretch), width: 100, height: 300);
        Assert.IsFalse(fits.VerticalBar!.IsVisible);
        Assert.IsFalse(off.VerticalBar!.IsVisible);
        off.ShowsScrollBars = true;
        ui.Settle();
        Assert.IsTrue(off.VerticalBar.IsVisible);
    }

    [TestMethod]
    public void TheVerticalBarIsOnTheEndSideInMirroredLayout()
    {
        var (ui, scroll, _) = OpenList();
        using (ui)
        {
            ui.Host.Direction = LayoutDirection.RightToLeft;
            ui.Settle();
            Assert.AreEqual(1, scroll.VerticalBar!.Position.X, "The end edge is on the left.");
        }
    }

    [TestMethod]
    public void AScrollSizedToItsContentDoesNotScroll()
    {
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(Box(10, 150))), width: 100, height: 400);
        Assert.AreEqual(150, scroll.Size.Height);
        Assert.AreEqual(Point.Zero, scroll.MaxScrollOffset);
        ui.Window.Scroll(5, 5, 0, 50);
        Assert.AreEqual(Point.Zero, scroll.ScrollOffset);
    }

    [TestMethod]
    public void ZoomingPreservesFocalPointClampsBoundsSupportsShortcutsReplaysAndAllocatesZero()
    {
        var zoom = new Signal<float>(1f);
        var zoomEvents = new List<float>();
        var direction = new Signal<LayoutDirection>(LayoutDirection.LeftToRight);

        ScrollViewNode disabledScroll = null!;
        using (var offUi = Harness.Open(() => Column(
            disabledScroll = ScrollView(Box(400, 400).Background(Color.Rgb(200, 50, 50)), ScrollAxes.Both)
                .Width(200).Height(150)).AlignItems(Align.Start)))
        {
            offUi.Window.Events.OnScroll(new ScrollEvent(new Point(80, 60), 0, -240) { Modifiers = KeyModifiers.Control });
            offUi.Settle();
            Assert.AreEqual(1f, disabledScroll.ZoomFactor);
            disabledScroll.Focus();
            Assert.IsFalse(offUi.Window.KeyDown('+', KeyModifiers.Control));
            Assert.AreEqual(1f, disabledScroll.ZoomFactor);
        }

        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => Column(
            scroll = ScrollView(
                    Column(Box(400, 200).Background(Color.Rgb(20, 80, 180)), Box(400, 200).Background(Color.Rgb(80, 180, 20))),
                    ScrollAxes.Both)
                .Width(200).Height(150)
                .ZoomMode(ScrollZoomMode.Enabled)
                .ZoomRange(0.5f, 3f)
                .ZoomFactor(() => zoom.Value, z => { zoom.Value = z; zoomEvents.Add(z); }))
            .Direction(() => direction.Value)
            .AlignItems(Align.Start), width: 240, height: 200);

        scroll.ScrollTo(40, 20);
        ui.Settle();

        // LTR Ctrl+wheel keeps content under focal (80, 60) anchored.
        float oldZoom = scroll.ZoomFactor;
        Point oldOffset = scroll.ScrollOffset;
        ui.Window.Events.OnScroll(new ScrollEvent(new Point(80, 60), 0, -160) { Modifiers = KeyModifiers.Control });
        ui.Settle();
        float afterWheel = scroll.ZoomFactor;
        Assert.IsGreaterThan(oldZoom, afterWheel);
        float expectedX = (oldOffset.X + 80f) * (afterWheel / oldZoom) - 80f;
        float expectedY = (oldOffset.Y + 60f) * (afterWheel / oldZoom) - 60f;
        Assert.AreEqual(expectedX, scroll.ScrollOffset.X, 0.1f);
        Assert.AreEqual(expectedY, scroll.ScrollOffset.Y, 0.1f);

        // Keyboard shortcuts: Ctrl+'+', Ctrl+'=', Ctrl+'-', Ctrl+'0'.
        scroll.Focus();
        float beforePlus = scroll.ZoomFactor;
        Assert.IsTrue(ui.Window.KeyDown('+', KeyModifiers.Control));
        Assert.AreEqual(Math.Clamp(beforePlus * 1.25f, 0.5f, 3f), scroll.ZoomFactor, 1e-4f);
        float beforeEq = scroll.ZoomFactor;
        Assert.IsTrue(ui.Window.KeyDown('=', KeyModifiers.Control));
        Assert.AreEqual(Math.Clamp(beforeEq * 1.25f, 0.5f, 3f), scroll.ZoomFactor, 1e-4f);
        float beforeMinus = scroll.ZoomFactor;
        Assert.IsTrue(ui.Window.KeyDown('-', KeyModifiers.Control));
        Assert.AreEqual(Math.Clamp(beforeMinus / 1.25f, 0.5f, 3f), scroll.ZoomFactor, 1e-4f);
        Assert.IsTrue(ui.Window.KeyDown('0', KeyModifiers.Control));
        Assert.AreEqual(1f, scroll.ZoomFactor, 1e-4f);

        // Clamping to MinZoomFactor..MaxZoomFactor and reactive binding update.
        zoom.Value = 10f;
        ui.Settle();
        Assert.AreEqual(3f, scroll.ZoomFactor, 1e-4f);
        zoom.Value = 0.1f;
        ui.Settle();
        Assert.AreEqual(0.5f, scroll.ZoomFactor, 1e-4f);
        Assert.IsNotEmpty(zoomEvents);

        // Retained-paint parity under zoom with unscaled scrollbars.
        scroll.ChangeZoom(1.5f);
        scroll.ScrollTo(30, 15);
        ui.Settle();
        Controls.ControlTestSupport.AssertSameAsFullRepaint(ui, "zoomed scrollview");

        // RTL Ctrl+wheel anchors from viewport right edge.
        direction.Value = LayoutDirection.RightToLeft;
        scroll.ChangeZoom(1f);
        scroll.ScrollTo(50, 20);
        ui.Settle();
        float rtlZoomBefore = scroll.ZoomFactor;
        float rtlOffsetXBefore = scroll.ScrollOffset.X;
        float focalX = 40f;
        Point rtlScreenFocal = new(scroll.BoundsInWindow.X + focalX, scroll.BoundsInWindow.Y + 50f);
        ui.Window.Events.OnScroll(new ScrollEvent(rtlScreenFocal, 0, -160) { Modifiers = KeyModifiers.Control });
        ui.Settle();
        float rtlZoomAfter = scroll.ZoomFactor;
        float startX = scroll.ViewportSize.Width - focalX;
        float expectedRtlX = Math.Clamp((rtlOffsetXBefore + startX) * (rtlZoomAfter / rtlZoomBefore) - startX, 0f, scroll.MaxScrollOffset.X);
        Assert.AreEqual(expectedRtlX, scroll.ScrollOffset.X, 0.1f);

        // Steady-state zero allocation while zooming and scrolling after warm-up.
        scroll.OnZoomChanged = _ => { };
        void Step()
        {
            ui.Window.Events.OnScroll(new ScrollEvent(rtlScreenFocal, 0, -40) { Modifiers = KeyModifiers.Control });
            ui.Window.Events.OnScroll(new ScrollEvent(rtlScreenFocal, 0, 40) { Modifiers = KeyModifiers.Control });
            scroll.ScrollTo(20, 10);
            scroll.ScrollTo(30, 20);
            ui.Settle();
        }
        Step();
        Step();
        Step();
        long beforeAlloc = GC.GetAllocatedBytesForCurrentThread();
        Step();
        Step();
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - beforeAlloc);
    }

    /// <summary>A column that counts how often it is arranged.</summary>
    private sealed class CountingColumn : Fuju.Layout
    {
        public CountingColumn(Node child) => AddChild(child);

        public int Arranges { get; private set; }

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            Arranges++;
            Size size = children[0].Measure(constraints);
            children[0].Place(0, 0);
            return size;
        }
    }
}
