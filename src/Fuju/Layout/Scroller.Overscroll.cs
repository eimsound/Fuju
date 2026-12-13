using System.Numerics;
using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Platform;

namespace Fuju;

// A finger's drag past an edge, where the platform bounces (IPlatform.TouchOverscroll): the offset stays at the edge and
// the content is shown moved past it, by a pull the finger makes ever harder to lengthen, which a spring takes back to
// nothing once the finger lifts. A fling that reaches an edge hands its speed to the same spring. Only the finger's
// pan (TouchScroll) pulls; a pinch's pan, the wheel and code scroll to the edge and stop there.
public abstract partial class Scroller
{
    // Ours: the resistance, shown = (1 − 1 / (pull · 0.55 / extent + 1)) · extent: half the extent's pull shows as a
    // fifth of it, and no pull, however long, shows as the whole extent.
    private const float RubberBandFactor = 0.55f;

    // Ours: a critically damped spring of 12 rad/s brings a pull back in about 0.4 s and never past the edge, as
    // UIScrollView's does.
    private const float BounceFrequency = 12f;

    private const float RestPull = 0.5f;
    private const float RestSpeed = 5f;

    private Vector2 _pull; // Past the edges, before the resistance, in content terms: negative past the start.
    private Vector2 _bounceFrom;
    private Vector2 _bounceVelocity;
    private long _bounceTicks;
    private bool _bouncing;

    /// <summary>How far the content is shown moved by a pull past an edge, in the container's coordinates.</summary>
    internal Point OverscrollShift { get; private set; }

    /// <summary>Whether the content is pulled past its start: what pins to the start moves with it.</summary>
    internal bool PulledPastStart => _pull.X < 0 || _pull.Y < 0;

    private bool BouncesOnTouch => Host is { } host && host.Platform.TouchOverscroll == TouchOverscroll.Bounce;

    /// <summary>Whether a finger's drag by this much (in content terms) pulls the content past an edge it is at.</summary>
    private bool CanOverscrollTouch(float scrollDx, float scrollDy)
    {
        if (!BouncesOnTouch)
            return false;
        // Along the drag's own axis only: a sideways swipe does not pull a list down.
        bool vertical = MathF.Abs(scrollDy) >= MathF.Abs(scrollDx);
        return (_axes & (vertical ? ScrollAxes.Vertical : ScrollAxes.Horizontal)) != 0 && Overflows(vertical);
    }

    private bool Overflows(bool vertical)
    {
        Point max = MaxScrollOffsetUntracked;
        return (vertical ? max.Y : max.X) > 0.5f;
    }

    /// <summary>A finger's pan by a step (in content terms, adjusted): scrolls, and pulls past an edge what goes beyond it.</summary>
    private void PanByFinger(float dx, float dy)
    {
        _bouncing = false; // The finger catches a pull on its way back.
        float sx = PanAxis(ref _pull.X, dx);
        float sy = PanAxis(ref _pull.Y, dy);
        Point before = _offset;
        Apply(sx, sy);
        if (BouncesOnTouch)
        {
            _pull.X += Beyond(sx, _offset.X - before.X, vertical: false);
            _pull.Y += Beyond(sy, _offset.Y - before.Y, vertical: true);
        }

        ShowPull();
    }

    /// <summary>Takes a step from a pull along one axis, returning what scrolls instead.</summary>
    private static float PanAxis(ref float pull, float delta)
    {
        if (pull == 0 || delta == 0)
            return delta;
        float next = pull + delta;
        if (MathF.Sign(next) == MathF.Sign(pull))
        {
            pull = next;
            return 0;
        }

        pull = 0;
        return next; // Back past the edge: the rest scrolls.
    }

    /// <summary>What of a step that scrolled this much went beyond the edge the content is now at.</summary>
    private float Beyond(float step, float moved, bool vertical) =>
        step == 0 || !Overflows(vertical) || CanScroll(vertical, step > 0) || MathF.Abs(step) <= MathF.Abs(moved)
            ? 0
            : step - moved;

    /// <summary>Lets a pull go, the spring starting at a speed (in content terms); without one, nothing happens.</summary>
    private void ReleasePull(Vector2 velocity)
    {
        if (_pull == Vector2.Zero && velocity == Vector2.Zero)
            return;
        AnimationClock? clock = Host is { IsShowing: true } host ? host.Clock : null;
        if (clock is null || clock.ReducesMotion)
        {
            EndPull();
            return;
        }

        _bounceFrom = _pull;
        _bounceVelocity = velocity;
        _bounceTicks = clock.Now.Ticks;
        _bouncing = true;
        _clock = clock;
        clock.Add(this);
    }

    /// <summary>Moves the spring on; false once the pull is gone.</summary>
    private bool AdvanceBounce(TimeSpan now, bool reduceMotion)
    {
        if (reduceMotion)
        {
            EndPull();
            return false;
        }

        // x(t) = (x₀ + (v₀ + ωx₀)t)·e^(−ωt): critically damped, so a pull returns without crossing the edge.
        float t = MathF.Max(0, (now.Ticks - _bounceTicks) / (float)TimeSpan.TicksPerSecond);
        float decay = MathF.Exp(-BounceFrequency * t);
        Vector2 b = _bounceVelocity + (BounceFrequency * _bounceFrom);
        Vector2 pull = (_bounceFrom + (b * t)) * decay;
        Vector2 velocity = (_bounceVelocity - (BounceFrequency * t * b)) * decay;
        if (t > 0 && pull.LengthSquared() < RestPull * RestPull && velocity.LengthSquared() < RestSpeed * RestSpeed)
        {
            EndPull();
            return false;
        }

        _pull = pull;
        ShowPull();
        return true;
    }

    private void EndPull()
    {
        _bouncing = false;
        _pull = Vector2.Zero;
        ShowPull();
    }

    private void ShowPull()
    {
        Size viewport = _viewport;
        float x = Resist(_pull.X, viewport.Width);
        float y = Resist(_pull.Y, viewport.Height);
        float step = Host is { Scale: > 0 } host ? 1 / host.Scale : 1;
        // Whole device pixels, so that what is inside replays moved instead of painting again.
        Point shift = new(MathF.Round((IsRightToLeft ? x : -x) / step) * step, MathF.Round(-y / step) * step);
        if (shift == OverscrollShift)
            return;
        OverscrollShift = shift;
        InvalidatePaint();
    }

    private static float Resist(float pull, float extent)
    {
        if (pull == 0)
            return 0;
        extent = MathF.Max(1, extent);
        float shown = (1 - (1 / ((MathF.Abs(pull) * RubberBandFactor / extent) + 1))) * extent;
        return MathF.CopySign(shown, pull);
    }

    /// <summary>Moves what paints into the pull's shift; undo with <see cref="PaintContext.PopTransform"/>.</summary>
    private protected PaintContext.TransformState PushOverscroll(PaintContext context)
    {
        Point shift = OverscrollShift;
        return context.PushTransform(shift.X, shift.Y, 1, 0, 0);
    }
}
