using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class TouchScrollTests
{
    private static void TouchDown(TestWindow window, float x, float y, uint id = 1) =>
        window.Pointer(new PointerEvent(PointerEventKind.Down, new Point(x, y), PointerButton.Primary) { PointerType = PointerType.Touch, PointerId = id });

    private static void TouchMove(TestWindow window, float x, float y, uint id = 1) =>
        window.Pointer(new PointerEvent(PointerEventKind.Move, new Point(x, y), PointerButton.None) { PointerType = PointerType.Touch, PointerId = id });

    private static void TouchUp(TestWindow window, float x, float y, uint id = 1) =>
        window.Pointer(new PointerEvent(PointerEventKind.Up, new Point(x, y), PointerButton.Primary) { PointerType = PointerType.Touch, PointerId = id });

    [TestMethod]
    public void TouchTapClicksWithoutLeavingHoverState()
    {
        int clicks = 0;
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("Tap", () => clicks++)), width: 300, height: 200);
        Point centre = UITest.CenterOf(button);

        TouchDown(ui.Window, centre.X, centre.Y);
        Assert.IsTrue(button.IsPressed);
        Assert.IsFalse(button.IsHovered, "Touch presses do not set hover.");

        TouchMove(ui.Window, centre.X + 2, centre.Y + 2);
        TouchUp(ui.Window, centre.X + 2, centre.Y + 2);

        Assert.AreEqual(1, clicks);
        Assert.IsFalse(button.IsPressed);
        Assert.IsFalse(button.IsHovered, "Touch release clears hover.");
    }

    [TestMethod]
    public void SecondTouchReleaseDoesNotClickFirstCapturedButton()
    {
        int clicksA = 0, clicksB = 0;
        StackLayout a = null!, b = null!;
        using var ui = Harness.Open(() => Row(
            a = Button("A", () => clicksA++),
            b = Button("B", () => clicksB++)));

        Point ca = UITest.CenterOf(a);
        Point cb = UITest.CenterOf(b);
        TouchDown(ui.Window, ca.X, ca.Y, id: 1);
        TouchDown(ui.Window, cb.X, cb.Y, id: 2);
        TouchUp(ui.Window, cb.X, cb.Y, id: 2);
        Assert.AreEqual(0, clicksA);
        Assert.AreEqual(0, clicksB);
        Assert.IsTrue(a.IsPressed);

        TouchUp(ui.Window, ca.X, ca.Y, id: 1);
        Assert.AreEqual(1, clicksA);
        Assert.AreEqual(0, clicksB);
    }

    [TestMethod]
    public void TouchDragScrollsAndCancelsChildClick()
    {
        int clicks = 0;
        StackLayout button = null!;
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() =>
            scroll = ScrollView(Column(
                button = Button("Item", () => clicks++).Height(60),
                Stack().Height(600)).AlignItems(Align.Stretch)).Height(200),
            width: 300, height: 200);

        Point start = UITest.CenterOf(button);
        TouchDown(ui.Window, start.X, start.Y);
        Assert.IsTrue(button.IsPressed);

        TouchMove(ui.Window, start.X, start.Y - 40);
        TouchUp(ui.Window, start.X, start.Y - 40);

        Assert.AreEqual(40, scroll.ScrollOffset.Y, 0.01f);
        Assert.AreEqual(0, clicks);
        Assert.IsFalse(button.IsPressed);
        Assert.IsFalse(button.IsHovered);
    }

    [TestMethod]
    public void APensTipPansAsAFingerDoesExceptWhereADragTakesPens()
    {
        static PointerEvent Pen(PointerEventKind kind, float x, float y, PointerButton button) =>
            new(kind, new Point(x, y), button) { PointerType = PointerType.Pen, PointerId = 3 };

        int clicks = 0, drags = 0;
        StackLayout button = null!, handle = null!;
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() =>
            scroll = ScrollView(Column(
                button = Button("Item", () => clicks++).Height(60),
                handle = Stack().Height(60).Draggable(_ => drags++, pointers: DragPointers.Mouse | DragPointers.Pen),
                Stack().Height(600)).AlignItems(Align.Stretch)).Height(200),
            width: 300, height: 200);

        Point start = UITest.CenterOf(button);
        ui.Window.Pointer(Pen(PointerEventKind.Move, start.X, start.Y + 10, PointerButton.None)); // Hovering.
        ui.Window.Pointer(Pen(PointerEventKind.Down, start.X, start.Y, PointerButton.Primary));
        ui.Window.Pointer(Pen(PointerEventKind.Move, start.X, start.Y - 40, PointerButton.None));
        ui.Window.Pointer(Pen(PointerEventKind.Up, start.X, start.Y - 40, PointerButton.Primary));
        Assert.AreEqual(40, scroll.ScrollOffset.Y, 0.01f);
        Assert.AreEqual(0, clicks);
        Assert.IsFalse(button.IsPressed);

        // A drag that takes pens keeps the pen, as one that takes fingers keeps a finger.
        Point onHandle = UITest.CenterOf(handle);
        ui.Window.Pointer(Pen(PointerEventKind.Down, onHandle.X, onHandle.Y, PointerButton.Primary));
        ui.Window.Pointer(Pen(PointerEventKind.Move, onHandle.X, onHandle.Y - 30, PointerButton.None));
        ui.Window.Pointer(Pen(PointerEventKind.Up, onHandle.X, onHandle.Y - 30, PointerButton.Primary));
        Assert.AreEqual(40, scroll.ScrollOffset.Y, 0.01f);
        Assert.IsGreaterThan(0, drags);
    }

    [TestMethod]
    public void NestedScrollersRouteTouchDragToMatchingAxisOrOuterAtEdge()
    {
        ScrollViewNode outer = null!;
        ScrollViewNode innerHorizontal = null!;
        ScrollViewNode innerVertical = null!;
        using var ui = Harness.Open(() =>
            outer = ScrollView(Column(
                innerHorizontal = ScrollView(Stack().Width(800).Height(80), ScrollAxes.Horizontal).Height(80),
                innerVertical = ScrollView(Stack().Width(200).Height(300)).Height(100),
                Stack().Width(200).Height(600)).AlignItems(Align.Stretch)).Height(200),
            width: 300, height: 200);

        // Vertical drag over an inner horizontal scroller scrolls the outer vertical page.
        TouchDown(ui.Window, 50, 40);
        TouchMove(ui.Window, 48, 0);
        TouchUp(ui.Window, 48, 0);
        Assert.AreEqual(0, innerHorizontal.ScrollOffset.X, 0.01f);
        Assert.AreEqual(40, outer.ScrollOffset.Y, 0.01f);

        // Horizontal drag over the inner horizontal scroller pans it without moving outer.
        TouchDown(ui.Window, 100, 10);
        TouchMove(ui.Window, 60, 12);
        TouchUp(ui.Window, 60, 12);
        Assert.AreEqual(40, innerHorizontal.ScrollOffset.X, 0.01f);
        Assert.AreEqual(40, outer.ScrollOffset.Y, 0.01f);

        // Once the inner vertical scroller is at its end, dragging further delegates to the outer scroller.
        innerVertical.ScrollTo(0, innerVertical.MaxScrollOffset.Y);
        TouchDown(ui.Window, 50, 90);
        TouchMove(ui.Window, 50, 50);
        TouchUp(ui.Window, 50, 50);
        Assert.AreEqual(80, outer.ScrollOffset.Y, 0.01f);
    }

    [TestMethod]
    public void TouchFlingDeceleratesAndStopsImmediatelyOnNextTouchDown()
    {
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() =>
            scroll = ScrollView(Stack().Width(200).Height(3000)).Height(200),
            width: 200, height: 200);

        TouchDown(ui.Window, 100, 180);
        TouchMove(ui.Window, 100, 150);
        ui.Window.Frame();
        TouchMove(ui.Window, 100, 110);
        ui.Window.Frame();
        TouchMove(ui.Window, 100, 70);
        ui.Window.Frame();
        TouchUp(ui.Window, 100, 70);

        Assert.IsTrue(scroll.IsScrollAnimating);
        float offsetAtLift = scroll.ScrollOffset.Y;
        ui.Window.Frame();
        ui.Window.Frame();
        float afterFling = scroll.ScrollOffset.Y;
        Assert.IsGreaterThan(offsetAtLift, afterFling);

        // Touching down stops the active fling right where it is.
        TouchDown(ui.Window, 100, 100);
        Assert.IsFalse(scroll.IsScrollAnimating);
        TouchUp(ui.Window, 100, 100);
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        Assert.AreEqual(afterFling, scroll.ScrollOffset.Y, 0.01f);
    }

    [TestMethod]
    public void WhereThePlatformBouncesAFingerPullsPastTheEdgeAndAFlingCarriesPastItAndBothSpringBack()
    {
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() =>
            scroll = ScrollView(Stack().Width(200).Height(400)).Height(200),
            width: 200, height: 200);

        TouchDown(ui.Window, 100, 50);
        TouchMove(ui.Window, 100, 150);
        Assert.AreEqual(default, scroll.OverscrollShift, "Where the platform does not bounce, the content stops at the edge.");
        TouchUp(ui.Window, 100, 150);

        ui.Platform.TouchOverscroll = TouchOverscroll.Bounce;
        TouchDown(ui.Window, 100, 50);
        TouchMove(ui.Window, 100, 150);
        Assert.AreEqual(0, scroll.ScrollOffset.Y, "The offset stays at the edge.");
        Assert.IsTrue(scroll.OverscrollShift.Y is > 0 and < 100, $"Pulled down, less than the finger moved: {scroll.OverscrollShift.Y}.");
        Assert.AreEqual(-scroll.OverscrollShift.Y, scroll.Overscroll.Y, 0.5f, "Overscroll reads the pull past the start, as shown.");
        TouchMove(ui.Window, 100, 30);
        Assert.AreEqual(default, scroll.OverscrollShift);
        Assert.AreEqual(20, scroll.ScrollOffset.Y, 0.01f, "Back past the edge, the rest scrolls.");
        TouchMove(ui.Window, 100, 150);
        TouchUp(ui.Window, 100, 150);
        Assert.IsGreaterThan(0f, scroll.OverscrollShift.Y);
        ui.Window.Wait(TimeSpan.FromSeconds(1));
        Assert.AreEqual(default, scroll.OverscrollShift, "Released, it springs back.");
        Assert.AreEqual(default, scroll.Overscroll);

        TouchDown(ui.Window, 100, 180);
        TouchMove(ui.Window, 100, 150);
        ui.Window.Frame();
        TouchMove(ui.Window, 100, 100);
        ui.Window.Frame();
        TouchUp(ui.Window, 100, 50);
        float furthest = 0;
        for (int i = 0; i < 60; i++)
        {
            ui.Window.Frame();
            furthest = MathF.Min(furthest, scroll.OverscrollShift.Y);
        }

        Assert.IsLessThan(0f, furthest, "A fling that reaches the end carries the content past it.");
        Assert.AreEqual(200, scroll.ScrollOffset.Y, 0.01f);
        Assert.AreEqual(default, scroll.OverscrollShift);
        Assert.IsFalse(scroll.IsScrollAnimating);
    }

    [TestMethod]
    public void WhereThePlatformStretchesAFingerStretchesTheContentFromTheEdgeItPullsAndAFlingStretchesTheOtherEndAndBothSpringBack()
    {
        ScrollViewNode scroll = null!;
        var rows = new Node[10];
        using var ui = Harness.Open(() =>
        {
            for (int i = 0; i < rows.Length; i++)
                rows[i] = Stack().Width(200).Height(40);
            return scroll = ScrollView(Column(rows)).Height(200);
        }, width: 200, height: 200);
        ui.Platform.TouchOverscroll = TouchOverscroll.Stretch;

        TouchDown(ui.Window, 100, 50);
        TouchMove(ui.Window, 100, 150);
        AffineTransform pulled = scroll.OverscrollMap;
        Assert.AreEqual(0, scroll.ScrollOffset.Y, "The offset stays at the edge.");
        Assert.AreEqual(default, scroll.OverscrollShift, "Stretched, not moved.");
        Assert.IsTrue(pulled.M22 is > 1.01f and < 1.033f, $"Stretched by a few hundredths at most: {pulled.M22}.");
        Assert.AreEqual(1, pulled.M11, "Along the drag only.");
        Assert.AreEqual(0, pulled.OffsetY, 0.001f, "From the top, the edge pulled past.");
        Assert.AreSame(rows[3], ui.Host.HitTest(new Point(100, 162)), "What is under the finger is what is drawn there, stretched.");
        TouchUp(ui.Window, 100, 150);
        ui.Window.Wait(TimeSpan.FromSeconds(1));
        Assert.IsFalse(scroll.IsOverscrolled, "Released, it springs back.");
        Assert.AreSame(rows[4], ui.Host.HitTest(new Point(100, 162)));

        TouchDown(ui.Window, 100, 180);
        TouchMove(ui.Window, 100, 150);
        ui.Window.Frame();
        TouchMove(ui.Window, 100, 100);
        ui.Window.Frame();
        TouchUp(ui.Window, 100, 50);
        AffineTransform furthest = AffineTransform.Identity;
        for (int i = 0; i < 60; i++)
        {
            ui.Window.Frame();
            if (scroll.OverscrollMap.M22 > furthest.M22)
                furthest = scroll.OverscrollMap;
        }

        Assert.IsGreaterThan(1.005f, furthest.M22, "A fling that reaches the end stretches the content.");
        Assert.AreEqual(200, furthest.Map(new Point(0, 200)).Y, 0.001f, "From the bottom, the edge it reached.");
        Assert.AreEqual(200, scroll.ScrollOffset.Y, 0.01f);
        Assert.IsFalse(scroll.IsOverscrolled);
        Assert.IsFalse(scroll.IsScrollAnimating);
    }

    [TestMethod]
    public void ADraggableKeepsAFingerAndTheScrollIndicatorLetsItPan()
    {
        int drags = 0;
        StackLayout draggable = null!;
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() =>
            scroll = ScrollView(Column(
                draggable = Stack().Width(100).Height(60).Draggable(_ => drags++),
                Stack().Width(100).Height(500)).AlignItems(Align.Stretch)).Height(200),
            width: 200, height: 200);

        Point d = UITest.CenterOf(draggable);
        TouchDown(ui.Window, d.X, d.Y);
        TouchMove(ui.Window, d.X, d.Y - 40);
        TouchUp(ui.Window, d.X, d.Y - 40);
        Assert.IsGreaterThan(0, drags);
        Assert.AreEqual(0, scroll.ScrollOffset.Y, 0.01f, "Draggable claims the touch instead of outer scrolling.");

        // The thin indicator a finger sees is not interactive, as WinUI's touch indicator is not: a finger on the thumb
        // pans the content as anywhere else.
        Point thumb = UITest.CenterOf(scroll.VerticalBar!.Thumb);
        TouchDown(ui.Window, thumb.X, thumb.Y);
        TouchMove(ui.Window, thumb.X, thumb.Y - 30);
        TouchUp(ui.Window, thumb.X, thumb.Y - 30);
        Assert.AreEqual(30, scroll.ScrollOffset.Y, 0.01f);
        Assert.IsFalse(scroll.VerticalBar.Thumb.IsDragging);

        // The mouse that follows drags the thumb: the finger's lift ended its press, whoever took it.
        scroll.ScrollTo(0, 0);
        ui.Window.Frame();
        thumb = UITest.CenterOf(scroll.VerticalBar.Thumb);
        ui.Window.Move(thumb);
        ui.Window.Down(thumb);
        ui.Window.Move(new Point(thumb.X, thumb.Y + 30));
        ui.Window.Up(new Point(thumb.X, thumb.Y + 30));
        Assert.IsGreaterThan(0, scroll.ScrollOffset.Y, "Dragging the thumb downward scrolls forward.");
    }

    [TestMethod]
    public void AnAxisDragKeepsAFingerAlongItsAxisAndLeavesOneAcrossItToTheScrollerAround()
    {
        List<DragPhase> phases = [];
        int clicks = 0;
        StackLayout item = null!, button = null!;
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() =>
            scroll = ScrollView(Column(
                item = Stack(button = Button("Open", () => clicks++).Width(120)).Height(60)
                    .Draggable(e => phases.Add(e.Phase), axis: Orientation.Horizontal, pointers: DragPointers.Touch | DragPointers.Pen),
                Stack().Height(600)).AlignItems(Align.Stretch)).Height(200),
            width: 300, height: 200);
        Point c = UITest.CenterOf(item);

        // Across the axis: the list scrolls, the drag never starts, and the button's press is cancelled.
        TouchDown(ui.Window, c.X, c.Y);
        TouchMove(ui.Window, c.X + 2, c.Y - 20);
        TouchMove(ui.Window, c.X + 3, c.Y - 40);
        TouchUp(ui.Window, c.X + 3, c.Y - 40);
        Assert.AreEqual(40, scroll.ScrollOffset.Y, 0.01f);
        Assert.IsEmpty(phases);
        Assert.AreEqual(0, clicks);

        // Along it: the drag has the finger, the list stays, and the release clicks nothing.
        scroll.ScrollTo(0, 0);
        ui.Window.Frame();
        TouchDown(ui.Window, c.X, c.Y);
        TouchMove(ui.Window, c.X - 20, c.Y + 2);
        TouchMove(ui.Window, c.X - 60, c.Y + 3);
        TouchUp(ui.Window, c.X - 60, c.Y + 3);
        Assert.AreEqual(0, scroll.ScrollOffset.Y, 0.01f);
        CollectionAssert.AreEqual(new[] { DragPhase.Started, DragPhase.Moved, DragPhase.Ended }, phases);
        Assert.AreEqual(0, clicks);

        // The mouse is not one of its pointers: a press that wanders before its release is still a click.
        phases.Clear();
        Point b = UITest.CenterOf(button);
        ui.Window.Move(b);
        ui.Window.Down(b);
        ui.Window.Move(new Point(b.X - 6, b.Y));
        ui.Window.Up(new Point(b.X - 6, b.Y));
        Assert.IsEmpty(phases);
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void AnAxisDragFromThePressTakesAMouseAtOnceAndAFingerAlongItsAxisOrAsATap()
    {
        List<string> log = [];
        StackLayout track = null!;
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() =>
            scroll = ScrollView(Column(
                track = Stack().Width(200).Height(40)
                    .Draggable(e => log.Add(e.Phase + " " + e.Position.X), axis: Orientation.Horizontal),
                Stack().Height(600))).Height(200),
            width: 300, height: 200);
        Point c = UITest.CenterOf(track);

        // A mouse: from the press, as a slider's track jumps to a click.
        ui.Window.Down(c);
        ui.Window.Up(c);
        CollectionAssert.AreEqual(new[] { "Started 100", "Ended 100" }, log);

        // A finger that goes across the axis: the page scrolls, and the drag never starts.
        log.Clear();
        TouchDown(ui.Window, c.X, c.Y);
        Assert.IsEmpty(log, "a finger waits to see which way it goes");
        TouchMove(ui.Window, c.X, c.Y - 20);
        TouchUp(ui.Window, c.X, c.Y - 20);
        Assert.AreEqual(20, scroll.ScrollOffset.Y, 0.01f);
        Assert.IsEmpty(log);

        // A tap: the drag a click makes, where the finger landed.
        scroll.ScrollTo(0, 0);
        ui.Window.Frame();
        TouchDown(ui.Window, c.X - 50, c.Y);
        TouchUp(ui.Window, c.X - 50, c.Y);
        CollectionAssert.AreEqual(new[] { "Started 50", "Ended 50" }, log);

        // Along the axis: the drag has the finger.
        log.Clear();
        TouchDown(ui.Window, c.X, c.Y);
        TouchMove(ui.Window, c.X + 20, c.Y);
        TouchUp(ui.Window, c.X + 20, c.Y);
        CollectionAssert.AreEqual(new[] { "Started 120", "Ended 120" }, log);
        Assert.AreEqual(0, scroll.ScrollOffset.Y, 0.01f);
    }

    [TestMethod]
    public void AnAxisDragThatBeganAcrossAndThatNothingTookStartsOnceItGoesAlong()
    {
        List<string> log = [];
        int clicks = 0;
        StackLayout track = null!, knob = null!;
        using var ui = Harness.Open(() => Column(
                track = Stack().Width(200).Height(40)
                    .Draggable(e => log.Add(e.Phase + " " + e.Position.X), axis: Orientation.Horizontal),
                knob = Stack().Width(200).Height(40).Clickable(() => clicks++)
                    .Draggable(e => log.Add(e.Phase + " " + e.Position.X), threshold: 1, axis: Orientation.Horizontal)),
            width: 300, height: 200);

        // A finger that first moves down, with no scroll view to take it, then along.
        Point c = UITest.CenterOf(track);
        TouchDown(ui.Window, c.X, c.Y);
        TouchMove(ui.Window, c.X, c.Y + 30);
        TouchMove(ui.Window, c.X + 20, c.Y + 30);
        TouchMove(ui.Window, c.X + 50, c.Y + 30);
        TouchUp(ui.Window, c.X + 50, c.Y + 30);
        CollectionAssert.AreEqual(new[] { "Started 120", "Moved 150", "Ended 150" }, log);

        // One that only goes down is no tap: a slider does not jump to it.
        log.Clear();
        TouchDown(ui.Window, c.X, c.Y);
        TouchMove(ui.Window, c.X, c.Y + 30);
        TouchUp(ui.Window, c.X, c.Y + 30);
        Assert.IsEmpty(log);

        // The mouse: a hand that shakes while it presses still clicks, and one that goes on along the axis drags.
        Point k = UITest.CenterOf(knob);
        ui.Window.Move(k);
        ui.Window.Down(k);
        ui.Window.Move(new Point(k.X + 1, k.Y + 2));
        ui.Window.Up(new Point(k.X + 1, k.Y + 2));
        Assert.IsEmpty(log);
        Assert.AreEqual(1, clicks);
        ui.Window.Down(k);
        ui.Window.Move(new Point(k.X, k.Y + 2));
        ui.Window.Move(new Point(k.X + 30, k.Y + 2));
        ui.Window.Up(new Point(k.X + 30, k.Y + 2));
        CollectionAssert.AreEqual(new[] { "Started 130", "Ended 130" }, log);
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void ADragForHeldFingersLeavesAFingerThatMovesAtOnceToTheScroller()
    {
        List<DragPhase> phases = [];
        StackLayout tab = null!;
        ScrollViewNode strip = null!;
        using var ui = UITest.Mount(
            () => strip = ScrollView(Row(
                tab = Stack().Width(100).Height(40)
                    .Draggable(e => phases.Add(e.Phase), threshold: 4, pointers: DragPointers.Mouse | DragPointers.HeldTouch),
                Stack().Width(800).Height(40)), ScrollAxes.Horizontal).Width(300).Height(40),
            new Size(300, 40));
        Point c = UITest.CenterOf(tab);

        ui.Swipe(tab, -40, 0);
        Assert.IsEmpty(phases);
        Assert.IsTrue(strip.ScrollOffset.X > 0, "the strip pans");

        strip.ScrollTo(0, 0);
        ui.RunAnimations();
        ui.Window.TouchDown(c);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(520));
        ui.Window.TouchMove(new Point(c.X + 30, c.Y));
        ui.Window.TouchUp(new Point(c.X + 30, c.Y));
        CollectionAssert.AreEqual(new[] { DragPhase.Started, DragPhase.Ended }, phases);
        Assert.AreEqual(0, strip.ScrollOffset.X, 0.01f);
    }

    [TestMethod]
    public void AnAxisDragAroundAScrollerTakesAFingerTheScrollerCannotFollow()
    {
        int pulled = 0;
        ScrollViewNode list = null!;
        using var ui = Harness.Open(() =>
            Column(list = ScrollView(Stack().Width(200).Height(600)).Height(200))
                .Draggable(e => { if (e.Phase == DragPhase.Moved) pulled++; }, axis: Orientation.Vertical, pointers: DragPointers.Touch),
            width: 200, height: 200);

        // At the top, pulling down moves nothing in the list: the drag around it has the finger.
        TouchDown(ui.Window, 100, 50);
        TouchMove(ui.Window, 100, 70);
        TouchMove(ui.Window, 100, 110);
        TouchUp(ui.Window, 100, 110);
        Assert.IsGreaterThan(0, pulled);
        Assert.AreEqual(0, list.ScrollOffset.Y, 0.01f);

        // Pushing up scrolls the list, and once it has scrolled, pulling down scrolls it back.
        pulled = 0;
        TouchDown(ui.Window, 100, 150);
        TouchMove(ui.Window, 100, 130);
        TouchMove(ui.Window, 100, 90);
        TouchUp(ui.Window, 100, 90);
        Assert.AreEqual(60, list.ScrollOffset.Y, 1f);
        TouchDown(ui.Window, 100, 50);
        TouchMove(ui.Window, 100, 70);
        TouchMove(ui.Window, 100, 80);
        TouchUp(ui.Window, 100, 80);
        Assert.AreEqual(30, list.ScrollOffset.Y, 1f);
        Assert.AreEqual(0, pulled);
    }

    [TestMethod]
    public void APullToRefreshAroundAListTakesOnlyAPullDownAndTakesItFromAnItemThatSwipesAcross()
    {
        int pulled = 0, swiped = 0;
        ScrollViewNode outer = null!, list = null!;
        using var ui = Harness.Open(() =>
            outer = ScrollView(Column(
                    Column(list = ScrollView(Column(
                            Stack().Height(100).Draggable(e => swiped++, axis: Orientation.Horizontal, pointers: DragPointers.Touch),
                            Stack().Height(600)).AlignItems(Align.Stretch)).Height(200))
                        .Draggable(e => { if (e.Phase == DragPhase.Moved) pulled++; }, axis: Orientation.Vertical, pointers: DragPointers.Touch,
                            direction: DragDirection.Forward),
                    Stack().Height(400)))
                .Height(250),
            width: 200, height: 250);

        // At the list's start, a pull down over the item that swipes: the item does not take it, the pull around does.
        TouchDown(ui.Window, 100, 50);
        TouchMove(ui.Window, 100, 70);
        TouchMove(ui.Window, 100, 110);
        TouchUp(ui.Window, 100, 110);
        Assert.IsGreaterThan(0, pulled);
        Assert.AreEqual(0, swiped);

        // At the list's end, a push up is not the pull's: the page around scrolls.
        pulled = 0;
        list.ScrollTo(new Point(0, 10000));
        ui.Window.Settle();
        TouchDown(ui.Window, 100, 150);
        TouchMove(ui.Window, 100, 130);
        TouchMove(ui.Window, 100, 90);
        TouchUp(ui.Window, 100, 90);
        Assert.AreEqual(0, pulled);
        Assert.AreEqual(60, outer.ScrollOffset.Y, 1f);
    }
}
