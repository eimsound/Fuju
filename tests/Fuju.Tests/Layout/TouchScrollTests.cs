using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class TouchScrollTests
{
    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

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
    public void RightToLeftHorizontalTouchDragPansTowardsStartAndEnd()
    {
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() =>
            scroll = ScrollView(Stack().Width(600).Height(100), ScrollAxes.Horizontal).Width(200).Height(100)
                .Direction(LayoutDirection.RightToLeft),
            width: 200, height: 100);

        TouchDown(ui.Window, 50, 50);
        TouchMove(ui.Window, 110, 50); // Pulling right reveals content further towards the end (left edge).
        TouchUp(ui.Window, 110, 50);

        Assert.AreEqual(60, scroll.ScrollOffset.X, 0.01f);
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
    public void DraggableAndScrollBarThumbPreventOuterTouchScroll()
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

        Point thumb = UITest.CenterOf(scroll.VerticalBar!.Thumb);
        TouchDown(ui.Window, thumb.X, thumb.Y);
        TouchMove(ui.Window, thumb.X, thumb.Y + 30);
        TouchUp(ui.Window, thumb.X, thumb.Y + 30);
        Assert.IsGreaterThan(0, scroll.ScrollOffset.Y, "Dragging the thumb downward scrolls forward.");
    }

    [TestMethod]
    public void TouchDragAndFlingFramesAllocateNothing()
    {
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() =>
            scroll = ScrollView(Stack().Width(200).Height(20000)).Height(200),
            width: 200, height: 200);
        scroll.ScrollTo(0, 8000);
        ui.Settle();

        void Round(int index)
        {
            float dir = (index & 1) == 0 ? 1f : -1f;
            float y = 100f;
            TouchDown(ui.Window, 100, y);
            y -= dir * 20f;
            TouchMove(ui.Window, 100, y);
            ui.Window.Frame();
            y -= dir * 30f;
            TouchMove(ui.Window, 100, y);
            ui.Window.Frame();
            TouchUp(ui.Window, 100, y);
            ui.Window.Frame();
            ui.Window.Frame();
            TouchDown(ui.Window, 100, 100);
            TouchUp(ui.Window, 100, 100);
            ui.Settle();
        }

        for (int i = 0; i < 4; i++)
            Round(i);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 16; i++)
            Round(i);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.AreEqual(0, bytes);
    }
}
