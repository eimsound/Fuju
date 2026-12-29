using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class ScrollViewTests
{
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
    private static (Harness Ui, ScrollViewNode Scroll, StackLayout[] Rows) OpenList()
    {
        var rows = new StackLayout[10];
        ScrollViewNode scroll = null!;
        Harness ui = Harness.Open(() =>
        {
            var column = new ColumnLayout();
            for (int i = 0; i < rows.Length; i++)
                column.Add(rows[i] = Stack().Height(50));
            scroll = ScrollView(column.AlignItems(Align.Stretch)).Height(200);
            return Column(scroll).AlignItems(Align.Stretch);
        }, width: 300, height: 400);
        return (ui, scroll, rows);
    }

    private static void Gesture(Harness ui, float x, float y, float dy, ScrollPhase phase, bool momentum = false) =>
        ui.Window.Events.OnScroll(new ScrollEvent(new Point(x, y), 0, dy) { IsPrecise = true, Phase = phase, IsMomentum = momentum });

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
        var (ui, _, _) = OpenList();
        using (ui)
        {
            // Row 5 lies at 250..300 in the content, under the viewport's bottom edge.
            Assert.AreSame(ui.Root, ui.Host.HitTest(new Point(10, 260)));
            Assert.AreEqual(new Rect(0, 0, 300, 200), ui.Scene.Clips[1].Bounds);
        }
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
    }

    [TestMethod]
    public void AGestureThatEndsAtSpeedIsCarriedOnWhereTheSystemSendsNoMomentum()
    {
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => scroll = ScrollView(Box(100, 5000)).Height(300), width: 300, height: 300);
        ui.Platform.FlingsScrollGestures = true;
        ui.Window.Frame(TimeSpan.FromSeconds(1));

        // Delivered in one burst, as after a busy frame: the speed is measured between the times the system gave them.
        void At(int millisecondsAgo, float dy, ScrollPhase phase) =>
            ui.Window.Events.OnScroll(new ScrollEvent(new Point(10, 10), 0, dy)
            {
                IsPrecise = true,
                Phase = phase,
                Time = ui.Window.Now - TimeSpan.FromMilliseconds(millisecondsAgo),
            });
        At(40, 10, ScrollPhase.Began);
        At(30, 10, ScrollPhase.Changed);
        At(20, 10, ScrollPhase.Changed);
        At(10, 10, ScrollPhase.Changed);
        At(10, 0, ScrollPhase.Ended);
        Assert.AreEqual(40, scroll.ScrollOffset.Y);
        Assert.IsTrue(scroll.IsScrollAnimating, "Lifted at a thousand pixels a second.");
        ui.Window.Frame(TimeSpan.FromMilliseconds(16));
        ui.Window.Frame(TimeSpan.FromMilliseconds(16));
        Assert.IsTrue(scroll.ScrollOffset.Y > 45, "The content went on.");

        // Fingers that rest before they lift leave the content where it is.
        scroll.ScrollTo(new Point(0, 0));
        ui.Window.Frame(TimeSpan.FromSeconds(1));
        At(400, 10, ScrollPhase.Began);
        At(390, 10, ScrollPhase.Changed);
        At(0, 0, ScrollPhase.Ended);
        Assert.IsFalse(scroll.IsScrollAnimating);

        // And where the system sends the momentum, the container adds none.
        ui.Platform.FlingsScrollGestures = false;
        ui.Window.Frame(TimeSpan.FromSeconds(1));
        At(20, 10, ScrollPhase.Began);
        At(10, 10, ScrollPhase.Changed);
        At(10, 0, ScrollPhase.Ended);
        Assert.IsFalse(scroll.IsScrollAnimating);
    }

    [TestMethod]
    public void AGestureInAnotherWindowLeavesThisWindowsGestureWhereItIs()
    {
        // Windows on two platforms (two users) can be scrolled at once.
        ScrollViewNode inner = null!;
        ScrollViewNode outer = null!;
        using var ui = Harness.Open(
            () => outer = ScrollView(Column(inner = ScrollView(Box(100, 300)).Height(100), Box(100, 500))).Height(300),
            width: 300, height: 300);
        ScrollViewNode other = null!;
        ui.Host.OpenWindow(new Window("Other", new Size(300, 300), () => other = ScrollView(Box(100, 900)).Height(300)));
        TestWindow second = ui.Platform.Windows[^1];
        second.Settle();

        inner.ScrollTo(new Point(0, 200));
        ui.Pump();
        Gesture(ui, 10, 10, 0, ScrollPhase.MayBegin);
        Gesture(ui, 10, 10, 30, ScrollPhase.Began);
        Assert.AreEqual(30, outer.ScrollOffset.Y, "the outer container took the gesture at the inner one's end");

        second.Events.OnScroll(new ScrollEvent(new Point(10, 10), 0, 0) { IsPrecise = true, Phase = ScrollPhase.MayBegin });
        second.Events.OnScroll(new ScrollEvent(new Point(10, 10), 0, 40) { IsPrecise = true, Phase = ScrollPhase.Began });
        Assert.AreEqual(40, other.ScrollOffset.Y);

        Gesture(ui, 10, 10, -100, ScrollPhase.Changed);
        Assert.AreEqual(0, outer.ScrollOffset.Y, "still latched to the outer container");
        Assert.AreEqual(200, inner.ScrollOffset.Y);
    }

    [TestMethod]
    public void AContainerTheUserMayNotScrollLeavesTheirInputToTheOneAroundItAndMovesOnlyForTheProgram()
    {
        var userScrolls = new Signal<bool>(false);
        StackLayout last = Box(10, 20);
        ScrollViewNode inner = null!, outer = null!;
        using var ui = Harness.Open(
            () => outer = ScrollView(Column(Box(10, 100), inner = ScrollView(Column(Box(10, 1000), last)).Height(100).UserScrollEnabled(() => userScrolls.Value),
                Box(10, 600)).AlignItems(Align.Stretch)).Height(200),
            width: 300, height: 200);
        SemanticTree tree = Accessibility.SemanticTreeTests.Activate(ui);
        SemanticRecord record = SemanticTree.Find(inner)!;

        // The wheel, a finger and the keys pass it by to the page around it.
        ui.Window.Scroll(50, 150, 0, 30);
        Assert.AreEqual((0f, 30f), (inner.ScrollOffset.Y, outer.ScrollOffset.Y));
        ui.Window.Pointer(new PointerEvent(PointerEventKind.Down, new Point(50, 150), PointerButton.Primary) { PointerType = PointerType.Touch, PointerId = 1 });
        ui.Window.Pointer(new PointerEvent(PointerEventKind.Move, new Point(50, 110), PointerButton.None) { PointerType = PointerType.Touch, PointerId = 1 });
        ui.Window.Pointer(new PointerEvent(PointerEventKind.Up, new Point(50, 110), PointerButton.Primary) { PointerType = PointerType.Touch, PointerId = 1 });
        Assert.AreEqual((0f, 70f), (inner.ScrollOffset.Y, outer.ScrollOffset.Y), "the pan is the page's");
        Assert.IsTrue(inner.Focus(FocusOrigin.Pointer));
        Assert.IsTrue(ui.Window.KeyDown(NamedKey.ArrowDown));
        Assert.AreEqual((0f, 110f), (inner.ScrollOffset.Y, outer.ScrollOffset.Y));

        // Nothing invites the user to scroll it: no bar, no scroll action, and one asked for anyway does nothing.
        ui.Settle();
        Assert.IsFalse(inner.VerticalBar!.IsVisible);
        Assert.AreEqual(SemanticActions.None, record.Properties.Actions & (SemanticActions.ScrollDown | SemanticActions.SetScrollOffset));
        Assert.IsFalse(tree.Perform(record.Id, new SemanticActionRequest(SemanticAction.ScrollDown)));

        // The program and focus still move it.
        inner.ScrollTo(0, 300);
        Assert.AreEqual(300f, inner.ScrollOffset.Y);
        Scroller.BringIntoView(last);
        Assert.AreEqual(inner.MaxScrollOffset.Y, inner.ScrollOffset.Y);

        // Turned on again, it takes them back.
        userScrolls.Value = true;
        Reactive.Flush();
        inner.ScrollTo(0, 0);
        ui.Settle();
        float page = outer.ScrollOffset.Y;
        ui.Window.Scroll(50, 50, 0, 30);
        Assert.AreEqual((30f, page), (inner.ScrollOffset.Y, outer.ScrollOffset.Y));
        Assert.IsTrue(inner.VerticalBar.IsVisible);
        Accessibility.SemanticTreeTests.Settle(ui);
        Assert.AreNotEqual(SemanticActions.None, SemanticTree.Find(inner)!.Properties.Actions & SemanticActions.ScrollDown);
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
    public void FocusMovedByTheKeyboardOrTheProgramIsScrolledIntoViewAndShownByWhereItComesFrom()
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

        // Given back without scrolling (a bar over an editor closed), it stays where it is; the keyboard was used last,
        // so it shows.
        Assert.IsTrue(second.Focus(FocusOrigin.Program, preventScroll: true));
        Assert.AreEqual(0, scroll.ScrollOffset.Y);
        Assert.IsTrue(second.InteractionState!.IsFocusVisible);

        // Focus a node takes as it is pressed neither scrolls nor shows, whatever was used last.
        scroll.ScrollTo(0, scroll.MaxScrollOffset.Y);
        Assert.IsTrue(first.Focus(FocusOrigin.Pointer));
        Assert.AreEqual(scroll.MaxScrollOffset.Y, scroll.ScrollOffset.Y);
        Assert.IsFalse(first.InteractionState!.IsFocusVisible);

        // Focus the keyboard moves (a control's arrow keys among its parts) shows and is revealed.
        Assert.IsTrue(second.Focus(FocusOrigin.Keyboard));
        Assert.IsTrue(first.Focus(FocusOrigin.Keyboard));
        Assert.AreEqual(0, scroll.ScrollOffset.Y);
        Assert.IsTrue(first.InteractionState!.IsFocusVisible);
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
    public void ScrollingBeforeTheFirstLayoutIsKeptForIt()
    {
        ScrollViewNode Built(Action<ScrollViewNode> scroll)
        {
            ScrollViewNode node = ScrollView(Box(100, 1000), ScrollAxes.Vertical).Height(200);
            scroll(node);
            return node;
        }

        ScrollViewNode to = null!, by = null!, animated = null!, beyond = null!, replaced = null!;
        using var ui = Harness.Open(() => Row(
            to = Built(s => s.ScrollTo(30, 300)),
            by = Built(s =>
            {
                s.ScrollTo(0, 300);
                s.ScrollBy(0, -50);
            }),
            animated = Built(s => s.ScrollTo(0, 300, animate: true)),
            beyond = Built(s => s.ScrollTo(0, 5000)),
            replaced = Built(s =>
            {
                s.ScrollIntoView(s.Content, ScrollAlignment.End);
                s.ScrollTo(0, 120);
            })), width: 600, height: 400);

        Assert.AreEqual(new Point(0, 300), to.ScrollOffset, "only along the axis it scrolls");
        Assert.AreEqual(-300, to.Content.Position.Y);
        Assert.AreEqual(250, by.ScrollOffset.Y);
        Assert.AreEqual(300, animated.ScrollOffset.Y, "nothing was shown to glide from");
        Assert.AreEqual(800, beyond.ScrollOffset.Y, "clamped to the content");
        Assert.AreEqual(120, replaced.ScrollOffset.Y, "the last call wins");
    }

    [TestMethod]
    public void ABoundOffsetIsWhereItOpensAndGoesBothWays()
    {
        var place = new Signal<Point>(new Point(0, 300));
        var other = new Signal<int>(0);
        var reports = new List<Point>();
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(Box(100, 1000)).Height(200).ScrollOffset(() => place.Value, at =>
        {
            _ = other.Value;
            reports.Add(at);
            place.Value = at;
        })).AlignItems(Align.Stretch), width: 300, height: 400);
        Assert.AreEqual(300, scroll.ScrollOffset.Y, "where it opens");
        Assert.IsEmpty(reports, "which the state knows");

        ui.Window.Scroll(10, 10, 0, 120);
        ui.Settle();
        Assert.AreEqual(420, place.Value.Y);
        Assert.HasCount(1, reports);
        other.Value++;
        ui.Settle();
        Assert.HasCount(1, reports, "what the handler reads is not followed");

        place.Value = new Point(0, 50);
        ui.Settle();
        Assert.AreEqual(50, scroll.ScrollOffset.Y);
        Assert.HasCount(1, reports);

        place.Value = new Point(0, 5000);
        ui.Settle();
        Assert.AreEqual(new Point(0, 800), place.Value, "a value past the end becomes the end");

        scroll.ScrollTo(0, 0, animate: true);
        ui.Window.Wait(TimeSpan.FromSeconds(2));
        ui.Settle();
        Assert.AreEqual(0, scroll.ScrollOffset.Y, "writing back does not stop a glide");
        Assert.AreEqual(0, place.Value.Y);
        Assert.IsGreaterThan(5, reports.Count, "reported on its way");
    }

    [TestMethod]
    public void AnOffsetBoundOneWayOnlyScrolls()
    {
        var place = new Signal<Point>(default);
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => Column(scroll = ScrollView(Box(100, 1000)).Height(200).ScrollOffset(() => place.Value)).AlignItems(Align.Stretch), width: 300, height: 400);
        ui.Window.Scroll(10, 10, 0, 120);
        ui.Settle();
        Assert.AreEqual(120, scroll.ScrollOffset.Y);
        place.Value = new Point(0, 40);
        ui.Settle();
        Assert.AreEqual(40, scroll.ScrollOffset.Y);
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
            float travel = 174 - 70; // The track less the thumb, 2/5 of it rounded to the pixel.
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
    public void ZoomingPreservesTheFocalPointClampsBoundsAndSupportsShortcutsWithoutAllocating()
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

        // Zooming and scrolling allocate nothing once warm.
        scroll.OnZoomChanged = _ => { };
        void Step()
        {
            ui.Window.Events.OnScroll(new ScrollEvent(rtlScreenFocal, 0, -40) { Modifiers = KeyModifiers.Control });
            ui.Window.Events.OnScroll(new ScrollEvent(rtlScreenFocal, 0, 40) { Modifiers = KeyModifiers.Control });
            scroll.ScrollTo(20, 10);
            scroll.ScrollTo(30, 20);
            ui.Settle();
        }
        Allocations.AssertNone(2, _ => Step(), "zooming and scrolling");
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
