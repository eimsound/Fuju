using Fuju.Input;
using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Input;

/// <summary>Two fingers as one pinch: who takes it, what the first finger's press becomes, how it ends.</summary>
[TestClass]
public sealed class PinchTests
{
    [TestMethod]
    public void TwoFingersZoomAScrollViewAboutThePointBetweenThemAndClickNothing()
    {
        int clicks = 0;
        StackLayout button = null!;
        ScrollViewNode scroll = null!;
        using var ui = UITest.Mount(
            () => scroll = ScrollView(
                    Column(button = Button("Under the finger", () => clicks++).Width(120).Height(40), Stack().Width(600).Height(800)),
                    ScrollAxes.Both)
                .ZoomMode(ScrollZoomMode.Enabled)
                .Width(300).Height(200),
            new Size(300, 200));

        // The first finger lands on the button and presses it; the second, 100 px to its right, makes the two a pinch's.
        Point first = UITest.CenterOf(button);
        var second = new Point(first.X + 100, first.Y);
        ui.Window.TouchDown(first, id: 1);
        Assert.IsTrue(button.IsPressed);
        ui.Window.TouchDown(second, id: 2);
        Assert.IsFalse(button.IsPressed, "the pinch ends the first finger's press");

        // Spread to 120 px apart, past the slop: the pinch starts there; then to 240 px about the same centre, twice the
        // zoom, and the content under the centre stays there.
        float cx = (first.X + second.X) / 2;
        ui.Window.TouchMove(new Point(cx - 60, first.Y), id: 1);
        ui.Window.TouchMove(new Point(cx + 60, first.Y), id: 2);
        Assert.AreEqual(1f, scroll.ZoomFactor);
        ui.Window.TouchMove(new Point(cx - 120, first.Y), id: 1);
        ui.Window.TouchMove(new Point(cx + 120, first.Y), id: 2);
        ui.RunUntilIdle();
        Assert.AreEqual(2f, scroll.ZoomFactor, 0.001f);
        Assert.AreEqual(cx, scroll.ScrollOffset.X, 0.5f, "zoomed about the point between the fingers");
        Assert.AreEqual(first.Y, scroll.ScrollOffset.Y, 0.5f);

        // Both fingers move up together: the content pans with them.
        ui.Window.TouchMove(new Point(cx - 120, first.Y - 30), id: 1);
        ui.Window.TouchMove(new Point(cx + 120, first.Y - 30), id: 2);
        ui.RunUntilIdle();
        Assert.AreEqual(2f, scroll.ZoomFactor, 0.001f);
        Assert.AreEqual(first.Y + 30, scroll.ScrollOffset.Y, 0.5f);

        // One finger lifts: the pinch is over, and the other one lifting later clicks nothing and pans nothing.
        Point offset = scroll.ScrollOffset;
        ui.Window.TouchUp(new Point(cx + 120, first.Y - 30), id: 2);
        ui.Window.TouchMove(new Point(cx - 120, first.Y - 60), id: 1);
        ui.Window.TouchUp(new Point(cx - 120, first.Y - 60), id: 1);
        ui.RunUntilIdle();
        Assert.AreEqual(offset, scroll.ScrollOffset);
        Assert.AreEqual(0, clicks);

        // A tap afterwards is a tap again.
        scroll.ResetZoom();
        scroll.ScrollTo(new Point(0, 0));
        ui.Tap(button);
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void TwoFingersMovingTogetherPanAScrollViewThatZooms()
    {
        ScrollViewNode scroll = null!;
        using var ui = UITest.Mount(
            () => scroll = ScrollView(Stack().Width(600).Height(800), ScrollAxes.Both)
                .ZoomMode(ScrollZoomMode.Enabled)
                .Width(300).Height(200),
            new Size(300, 200));

        ui.Window.TouchDown(new Point(100, 180), id: 1);
        ui.Window.TouchDown(new Point(200, 180), id: 2);
        for (int y = 170; y >= 20; y -= 10)
        {
            ui.Window.TouchMove(new Point(100, y), id: 1);
            ui.Window.TouchMove(new Point(200, y), id: 2);
        }

        ui.RunUntilIdle();
        Assert.AreEqual(150, scroll.ScrollOffset.Y, 2 * Fuju.TouchScroll.DefaultSlop, "the content goes with the fingers, less the slop");
        Assert.AreEqual(1f, scroll.ZoomFactor, 0.001f);
    }

    [TestMethod]
    public void TheNearestHandlerTakesThePinchAndACancelledOneSaysSo()
    {
        var phases = new List<PinchPhase>();
        var scales = new List<float>();
        int outer = 0;
        using var ui = UITest.Mount(
            () => Column(Stack().Width(300).Height(200)
                    .OnPinch(e =>
                    {
                        phases.Add(e.Phase);
                        scales.Add(e.Scale);
                    }))
                .OnPinch(_ => outer++),
            new Size(300, 200));

        ui.Window.TouchDown(new Point(100, 100), id: 1);
        ui.Window.TouchDown(new Point(200, 100), id: 2);
        ui.Window.TouchDown(new Point(150, 150), id: 3); // A third finger belongs to the pinch and changes nothing.
        ui.Window.TouchMove(new Point(90, 100), id: 1);
        Assert.IsEmpty(phases, "fingers whose spread changed by less than the slop are not a pinch yet");
        ui.Window.TouchMove(new Point(80, 100), id: 1); // 120 apart: it starts.
        ui.Window.TouchMove(new Point(20, 100), id: 1); // 180 apart.
        ui.Window.TouchMove(new Point(140, 150), id: 3);
        ui.Window.TouchCancel(new Point(20, 100), id: 1);
        ui.RunUntilIdle();

        CollectionAssert.AreEqual(new[] { PinchPhase.Started, PinchPhase.Changed, PinchPhase.Cancelled }, phases);
        CollectionAssert.AreEqual(new[] { 1f, 1.5f, 1.5f }, scales);
        Assert.AreEqual(0, outer, "only the nearest node takes the pinch");
    }

    [TestMethod]
    public void FingersTurningRoundEachOtherAreAPinchThatCountsTheTurnClockwiseInRadians()
    {
        var phases = new List<PinchPhase>();
        var rotations = new List<float>();
        Node pad = null!;
        using var ui = UITest.Mount(
            () => pad = Stack().Width(400).Height(400).OnPinch(e =>
            {
                phases.Add(e.Phase);
                rotations.Add(e.Rotation);
            }),
            new Size(400, 400));

        // The second finger circles the first, 100 px away: the spread never changes, only the turn.
        var first = new Point(200, 200);
        void TurnTo(float angle) => ui.Window.TouchMove(new Point(first.X + (100 * MathF.Cos(angle)), first.Y + (100 * MathF.Sin(angle))), id: 2);
        ui.Window.TouchDown(first, id: 1);
        ui.Window.TouchDown(new Point(300, 200), id: 2);
        TurnTo(0.1f);
        Assert.IsEmpty(phases, "a turn whose arc is within the slop is not a pinch yet");
        TurnTo(0.2f); // A 20 px arc: it starts, and the turn counts from here.
        TurnTo(0.2f + (MathF.PI / 2)); // Down the screen from the right: clockwise.
        TurnTo(0.2f + (MathF.PI * 5 / 4)); // On past half a turn.
        ui.Window.TouchUp(first, id: 1);
        ui.RunUntilIdle();
        CollectionAssert.AreEqual(new[] { PinchPhase.Started, PinchPhase.Changed, PinchPhase.Changed, PinchPhase.Ended }, phases);
        Assert.AreEqual(0f, rotations[0]);
        Assert.AreEqual(MathF.PI / 2, rotations[1], 1e-4f);
        Assert.AreEqual(MathF.PI * 5 / 4, rotations[2], 1e-4f);
        Assert.AreEqual(MathF.PI * 5 / 4, rotations[3], 1e-4f);

        // A trackpad's rotation, as its platform reports it, reaches the handler as it is.
        rotations.Clear();
        ui.Window.Pinch(new PinchEvent(PinchPhase.Started, first, 1));
        ui.Window.Pinch(new PinchEvent(PinchPhase.Changed, first, 1, -0.5f));
        ui.Window.Pinch(new PinchEvent(PinchPhase.Ended, first, 1, -0.5f));
        CollectionAssert.AreEqual(new[] { 0f, -0.5f, -0.5f }, rotations);
    }

    [TestMethod]
    [DataRow(1f, 0f)]
    [DataRow(2f, 10f)]
    public void PinchAndWheelZoomKeepTheContentUnderThePointerThroughTransforms(float scale, float padding)
    {
        ScrollViewNode scroll = null!;
        using var ui = UITest.Mount(
            () => Viewbox(scroll = ScrollView(Stack().Width(600).Height(800), ScrollAxes.Both)
                .ZoomMode(ScrollZoomMode.Enabled).Width(300).Height(200).Padding(padding).Translate(25, 0)),
            new Size(300 * scale, 200 * scale));

        // The viewport point (100, 50) goes through the scroll view's padding and translation, then the viewbox.
        var at = new Point((100 + padding + 25) * scale, (50 + padding) * scale);
        ui.Window.Pinch(new PinchEvent(PinchPhase.Started, at, 1));
        ui.Window.Pinch(new PinchEvent(PinchPhase.Changed, at, 1.5f));
        ui.Window.Pinch(new PinchEvent(PinchPhase.Changed, at, 3));
        ui.RunUntilIdle();
        Assert.AreEqual(3f, scroll.ZoomFactor, 0.001f);
        Assert.AreEqual(new Point(200, 100), scroll.ScrollOffset, "what was under the pointer stays under it");

        // Pan to (90, 30) while zooming further. The same content point follows the pointer.
        Point moved = at.Offset(-10 * scale, -20 * scale);
        ui.Window.Pinch(new PinchEvent(PinchPhase.Changed, moved, 4));
        ui.Window.Pinch(new PinchEvent(PinchPhase.Ended, moved, 4));
        ui.RunUntilIdle();
        Assert.AreEqual(new Point(310, 170), scroll.ScrollOffset);

        ui.Window.Scroll(new ScrollEvent(moved, 0, 160) { Modifiers = KeyModifiers.Control });
        ui.RunUntilIdle();
        Assert.IsLessThan(4f, scroll.ZoomFactor);
        Assert.AreEqual((100 * scroll.ZoomFactor) - 90, scroll.ScrollOffset.X, 0.001f);
        Assert.AreEqual((50 * scroll.ZoomFactor) - 30, scroll.ScrollOffset.Y, 0.001f);
    }
}
