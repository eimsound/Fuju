using Fuju.Platform;

namespace Fuju.Testing;

// Acting with fingers: each action reaches its node as Click does (scrolled into view, not covered), delivers the
// touches a touch screen would, one frame apart where a finger moves, and runs until idle.
public sealed partial class UITest
{
    /// <summary>Taps a node with a finger: lands on its centre and lifts there at once, then runs until idle.</summary>
    public void Tap(Node node)
    {
        Point point = ReachableCenter(node);
        PointerWindow.TouchDown(point);
        PointerWindow.TouchUp(point);
        RunUntilIdle();
    }

    /// <summary>Taps a node twice in quick succession (tap counts 1 and 2), then runs until idle.</summary>
    public void DoubleTap(Node node)
    {
        Point point = ReachableCenter(node);
        PointerWindow.TouchDown(point);
        PointerWindow.TouchUp(point);
        PointerWindow.TouchDown(point, tapCount: 2);
        PointerWindow.TouchUp(point, tapCount: 2);
        RunUntilIdle();
    }

    /// <summary>
    /// Presses and holds a node with a finger: lands on its centre, stays still for the system's long-press time
    /// (<see cref="SystemAppearance.LongPressMilliseconds"/>, 500 ms where unreported) and one frame more, as time moves
    /// (<see cref="AdvanceTime"/>), then lifts; runs until idle. What a held finger asks for (a context menu, a
    /// tooltip) is shown by the time it lifts.
    /// </summary>
    public void LongPress(Node node)
    {
        Point point = ReachableCenter(node);
        PointerWindow.TouchDown(point);
        RunUntilIdle();
        AdvanceTime(LongPressTime + _options.FrameInterval);
        PointerWindow.TouchUp(point);
        RunUntilIdle();
    }

    /// <summary>
    /// Swipes a finger from a node's centre by a distance in logical pixels: lands, moves in <paramref name="steps"/>
    /// equal steps one frame apart, and lifts at the end; then runs until idle. A swipe over a scrolling container pans it
    /// with the finger (a swipe up moves the content up), and one fast enough flings it on afterwards, as time moves
    /// (<see cref="RunAnimations"/> lets it come to rest).
    /// </summary>
    public void Swipe(Node from, float deltaX, float deltaY, int steps = 8)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(steps);
        Point start = ReachableCenter(from);
        PointerWindow.TouchDown(start);
        RunUntilIdle();
        Point end = start;
        for (int i = 1; i <= steps; i++)
        {
            float t = (float)i / steps;
            end = new Point(start.X + (deltaX * t), start.Y + (deltaY * t));
            AdvanceTime(_options.FrameInterval);
            PointerWindow.TouchMove(end);
            RunUntilIdle();
        }

        PointerWindow.TouchUp(end);
        RunUntilIdle();
    }

    /// <summary>
    /// Pinches over a node with two fingers: they land on either side of its centre, <paramref name="spread"/> logical
    /// pixels apart along the horizontal, move apart (or together) one frame later just far enough to be a pinch, move on
    /// in <paramref name="steps"/> steps one frame apart until they are <paramref name="scale"/> times as far apart as
    /// when the pinch started (above 1 spreads them, a zoom in; below 1 brings them together, a zoom out) and have turned
    /// <paramref name="rotation"/> radians round their centre (above 0 clockwise), and lift; then runs until idle. The
    /// pinch's last scale is <paramref name="scale"/> and its last rotation <paramref name="rotation"/>.
    /// </summary>
    public void Pinch(Node node, float scale, float spread = 100, int steps = 8, float rotation = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(spread);
        if (scale < 1)
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(spread, 2 * PinchStartReach);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(steps);
        if (!(MathF.Abs(rotation) < MathF.PI * steps))
            throw new ArgumentOutOfRangeException(nameof(rotation), rotation, "Each step must turn the fingers less than half round.");
        Point centre = ReachableCenter(node);
        float half = spread / 2;
        Touch((at, id) => PointerWindow.TouchDown(at, id), half, 0);
        RunUntilIdle();
        // Just past the distance the fingers' spread must change by before they are a pinch, from where the scale counts.
        float start = half + (scale >= 1 ? PinchStartReach : -PinchStartReach);
        float reach = start;
        float angle = 0;
        AdvanceTime(_options.FrameInterval);
        Touch((at, id) => PointerWindow.TouchMove(at, id), reach, angle);
        RunUntilIdle();
        for (int i = 1; i <= steps; i++)
        {
            reach = start * (1 + ((scale - 1) * i / steps));
            angle = rotation * i / steps;
            AdvanceTime(_options.FrameInterval);
            Touch((at, id) => PointerWindow.TouchMove(at, id), reach, angle);
            RunUntilIdle();
        }

        Touch((at, id) => PointerWindow.TouchUp(at, id), reach, angle);
        RunUntilIdle();

        // Both fingers, distance from the centre on either side, the second turned clockwise from the right by turn.
        void Touch(Action<Point, uint> touch, float distance, float turn)
        {
            var offset = new Point(distance * MathF.Cos(turn), distance * MathF.Sin(turn));
            touch(new Point(centre.X - offset.X, centre.Y - offset.Y), 1);
            touch(new Point(centre.X + offset.X, centre.Y + offset.Y), 2);
        }
    }

    // Source: the core's pinch slop, AOSP ScaleGestureDetector's mSpanSlop (twice the 8 dp touch slop), split between the
    // two fingers, and half a pixel more.
    private float PinchStartReach => (Platform.Appearance.TouchSlop > 0 ? Platform.Appearance.TouchSlop : 8) + 0.5f;

    // Source: SystemAppearance.LongPressMilliseconds, and the core's 500 ms where the platform reports none.
    private TimeSpan LongPressTime =>
        TimeSpan.FromMilliseconds(Platform.Appearance.LongPressMilliseconds > 0 ? Platform.Appearance.LongPressMilliseconds : 500);
}
