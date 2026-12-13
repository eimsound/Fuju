using System.Numerics;
using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Platform;

namespace Fuju;

// A finger's drag past an edge, where the platform shows one (IPlatform.TouchOverscroll): the offset stays at the edge
// and the finger pulls the content past it, which a spring takes back to nothing once the finger lifts. A fling that
// reaches an edge hands its speed to the same spring. Only the finger's pan (TouchScroll) pulls; a pinch's pan, the
// wheel and code scroll to the edge and stop there. Where the platform bounces, the content is shown moved by the pull,
// which the finger makes ever harder to lengthen; where it stretches, the content is shown stretched along the axis
// from the edge it is pulled past, as Android's EdgeEffect stretches it.
public abstract partial class Scroller
{
    // Source: UIKit's UIScrollView, _rubberBandOffsetForOffset:maxOffset:minOffset:range:outside: and its
    // _currentRubberBandCoefficient, 0.55: shown = (1 − 1 / (pull · 0.55 / extent + 1)) · extent, the extent being the
    // viewport's along the axis.
    private const float RubberBandFactor = 0.55f;

    // Source: UIKit's UIScrollView, _getBouncingDecelerationOffset:forTimeInterval:…: past an edge, the content goes back
    // as x′ = v − x / 100 ms, while its speed v slows at the deceleration rate and by 1 / 100 ms besides, so that
    // x(t) = e^(−t/100 ms)·(x₀ + v₀·(1 − rateᵗ) / −ln rate), t in milliseconds; it stops within half a point of the edge.
    private const float BounceReturn = 10f; // 1 / 100 ms, a second.
    private const float BounceRest = 0.5f;

    // Source: UIScrollView.DecelerationRate.normal, UIKit's default: 0.998 a millisecond, −ln 0.998 · 1000 a second.
    private static readonly float BounceDeceleration = -MathF.Log(0.998f) * 1000;

    // Source: AOSP EdgeEffect.java (android14-release), NATURAL_FREQUENCY and DAMPING_RATIO: the stretch's spring, just
    // short of critically damped.
    private const float StretchFrequency = 24.657f;
    private const float StretchDamping = 0.98f;

    // Source: EdgeEffect.java, ON_ABSORB_VELOCITY_ADJUSTMENT: a fling that meets the edge starts the spring at 13 times
    // its speed.
    private const float AbsorbFactor = 13f;

    // Source: EdgeEffect.java, LINEAR_STRETCH_INTENSITY, EXP_STRETCH_INTENSITY and SCROLL_DIST_AFFECTED_BY_EXP_STRETCH
    // (dampStretchVector): how much a pull of a fraction of the extent stretches.
    private const float LinearStretch = 0.016f;
    private const float ExpStretch = 0.016f;
    private const float ExpStretchDistance = 0.33f;

    // Source: EdgeEffect.java, LINEAR_VELOCITY_TAKE_OVER and LINEAR_DISTANCE_TAKE_OVER: within 8 device pixels of the
    // edge and slower than 200 a second on its way back, the spring goes the rest of the way at that speed.
    private const float LinearSpeed = 200f;
    private const float LinearDistance = 8f;

    // Source: EdgeEffect.java, VELOCITY_THRESHOLD and VALUE_THRESHOLD, in device pixels: the stretch's spring at rest.
    private const float StretchRestSpeed = 0.01f;
    private const float StretchRestPull = 0.001f;

    private Vector2 _pull; // Past the edges, before the resistance, in content terms: negative past the start.
    private Vector2 _bounceFrom;
    private Vector2 _bounceVelocity;
    private long _bounceTicks;
    private bool _bouncing;
    private Vector2 _stretchSide; // The edges a stretch springs back to: −1 the start, 1 the end, 0 none.
    private Vector2 _stretch; // How much more than its size the content is shown, along each axis: negative past the start.

    private Point _overscroll; // Overscroll's value.

    /// <summary>
    /// How far a finger has pulled the content past its edges, as it is shown, in logical pixels along each axis: negative
    /// past the start (x from the start edge, y from the top), positive past the end, zero within them. Where the platform
    /// bounces (<see cref="TouchOverscroll.Bounce"/>), it is how far the content has moved, after the resistance, as UIKit's
    /// content offset is; where it stretches, how far the finger has pulled, which the stretch shows much less of, as
    /// Android's pull to refresh measures. It goes back to zero as the content springs back. Tracked: a pull to refresh
    /// around a list reads it to show its indicator while the list's own finger pulls the list past its start.
    /// </summary>
    public Point Overscroll => Get(ref _overscroll);

    /// <summary>How far the content is shown moved by a pull past an edge, in the container's coordinates, where it bounces.</summary>
    internal Point OverscrollShift { get; private set; }

    /// <summary>
    /// Whether a pull past an edge shows now: the content is to be painted moved or stretched
    /// (<see cref="PushOverscroll"/>) and hit where that puts it (<see cref="FromOverscroll"/>).
    /// </summary>
    protected internal bool IsOverscrolled => OverscrollShift != default || _stretch != Vector2.Zero;

    /// <summary>
    /// Where a pull past an edge shows the content, in the container's coordinates: moved where it bounces, stretched from
    /// the edge it is pulled past where it stretches.
    /// </summary>
    internal AffineTransform OverscrollMap
    {
        get
        {
            if (_stretch == Vector2.Zero)
                return AffineTransform.CreateTranslation(OverscrollShift.X, OverscrollShift.Y);
            // Source: AOSP hwui StretchEffect.h, makeLinearStretch: a scale of 1 + |stretch| along each axis, about the
            // start where the content is pulled past it and the end where it is pulled past that.
            Point origin = ViewportOrigin;
            Size viewport = _viewport;
            float x = (_stretch.X < 0) != IsRightToLeft ? origin.X : origin.X + viewport.Width;
            float y = _stretch.Y < 0 ? origin.Y : origin.Y + viewport.Height;
            return AffineTransform.CreateScale(1 + MathF.Abs(_stretch.X), 1 + MathF.Abs(_stretch.Y), new Point(x, y));
        }
    }

    /// <summary>
    /// Where the viewport starts in the scroller's coordinates: the edges a stretch is anchored at, with the viewport's
    /// size from <see cref="SetMetrics"/>. The scroller's own corner unless overridden; a scroller with padding around
    /// its viewport gives the padded corner.
    /// </summary>
    protected virtual Point ViewportOrigin => default;

    /// <summary>Whether the content is pulled past its start: what pins to the start moves with it.</summary>
    internal bool PulledPastStart => _pull.X < 0 || _pull.Y < 0;

    private TouchOverscroll OverscrollMode => Host is { } host ? host.Platform.TouchOverscroll : TouchOverscroll.None;

    private bool OverscrollsOnTouch => OverscrollMode != TouchOverscroll.None;

    /// <summary>Whether a finger's drag by this much (in content terms) pulls the content past an edge it is at.</summary>
    private bool CanOverscrollTouch(float scrollDx, float scrollDy)
    {
        if (!OverscrollsOnTouch)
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
        TouchOverscroll overscroll = OverscrollMode;
        if (overscroll != TouchOverscroll.None)
        {
            _pull.X += Beyond(sx, _offset.X - before.X, vertical: false);
            _pull.Y += Beyond(sy, _offset.Y - before.Y, vertical: true);
            if (overscroll == TouchOverscroll.Stretch)
            {
                // Source: EdgeEffect.java, onPull: a pull of the whole extent stretches the most ("Don't allow stretch
                // beyond 1"), and the finger going back takes from it at once.
                float width = MathF.Max(1, _viewport.Width);
                float height = MathF.Max(1, _viewport.Height);
                _pull = new Vector2(Math.Clamp(_pull.X, -width, width), Math.Clamp(_pull.Y, -height, height));
            }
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

        if (OverscrollMode == TouchOverscroll.Stretch)
        {
            // Source: EdgeEffect.java, onAbsorb: a fling that meets the edge starts the spring at its speed times 13.
            velocity *= AbsorbFactor;
            _stretchSide = new Vector2(SideOf(_pull.X, velocity.X), SideOf(_pull.Y, velocity.Y));
            _bounceFrom = _pull;
        }
        else
        {
            // The bounce moves what is shown, from where the pull shows the content.
            _bounceFrom = new Vector2(Resist(_pull.X, _viewport.Width), Resist(_pull.Y, _viewport.Height));
        }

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

        if (OverscrollMode == TouchOverscroll.Stretch)
            return AdvanceStretch(now);

        float t = MathF.Max(0, (now.Ticks - _bounceTicks) / (float)TimeSpan.TicksPerSecond);
        float inX = 0, inY = 0;
        bool x = StepBounce(ref _pull.X, ref inX, _bounceFrom.X, _bounceVelocity.X, _viewport.Width, t);
        bool y = StepBounce(ref _pull.Y, ref inY, _bounceFrom.Y, _bounceVelocity.Y, _viewport.Height, t);
        if (!x && !y)
        {
            EndPull();
            // Back past the edge with speed to spare: the content goes on scrolling with it, as UIKit's does.
            if ((inX != 0 || inY != 0) && Host is { } host)
                _fling.Start(inX, inY, host.Clock.Now.Ticks);
            return false;
        }

        ShowPull();
        return true;
    }

    /// <summary>
    /// The bounce along an axis at a time since it began from <paramref name="from"/> (as shown) at
    /// <paramref name="velocity"/>, in content terms; false once it is over, with the speed it crossed the edge at, if it did.
    /// </summary>
    private static bool StepBounce(ref float pull, ref float crossing, float from, float velocity, float extent, float t)
    {
        if (from == 0 && velocity == 0)
        {
            pull = 0;
            return false;
        }

        float side = from != 0 ? MathF.Sign(from) : MathF.Sign(velocity);
        float back = MathF.Exp(-BounceReturn * t);
        float slowing = MathF.Exp(-BounceDeceleration * t);
        float shown = back * (from + (velocity * (1 - slowing) / BounceDeceleration));
        float speed = velocity * back * slowing;
        if (MathF.Sign(shown) == -side)
        {
            pull = 0;
            crossing = speed; // Inward, past the edge.
            return false;
        }

        if (t > 0 && MathF.Abs(shown) < BounceRest && (speed - (BounceReturn * shown)) * side <= 0)
        {
            pull = 0;
            return false;
        }

        pull = Unresist(shown, extent);
        return true;
    }

    private static float SideOf(float pull, float velocity) => pull != 0 ? MathF.Sign(pull) : MathF.Sign(velocity);

    /// <summary>Moves the stretch's spring on to a time, as EdgeEffect.updateSpring does; false once the stretch is gone.</summary>
    private bool AdvanceStretch(TimeSpan now)
    {
        float dt = (now.Ticks - _bounceTicks) / (float)TimeSpan.TicksPerSecond;
        if (dt < 0.001f)
            return true; // Source: EdgeEffect.java, updateSpring: "Must have at least 1 ms difference".
        _bounceTicks = now.Ticks;
        float pixel = Host is { Scale: > 0 } host ? 1 / host.Scale : 1;
        bool x = StepStretch(ref _pull.X, ref _bounceVelocity.X, _stretchSide.X, _viewport.Width, dt, pixel);
        bool y = StepStretch(ref _pull.Y, ref _bounceVelocity.Y, _stretchSide.Y, _viewport.Height, dt, pixel);
        if (!x && !y)
        {
            EndPull();
            return false;
        }

        ShowPull();
        return true;
    }

    /// <summary>
    /// One step of the stretch's spring along an axis, from EdgeEffect.updateSpring: the pull past the edge on
    /// <paramref name="side"/> and its speed, in content terms; false once both are nothing.
    /// </summary>
    private static bool StepStretch(ref float pull, ref float velocity, float side, float extent, float dt, float pixel)
    {
        if (side == 0)
        {
            pull = 0;
            velocity = 0;
            return false;
        }

        // The distance past the edge, which the spring takes to nothing, and its speed: positive away from the edge.
        double d = side * pull;
        double v = side * velocity;
        double linearSpeed = LinearSpeed * pixel;
        if (Math.Abs(v) <= linearSpeed && Math.Abs(d) < LinearDistance * pixel && Math.Sign(v) == -Math.Sign(d))
        {
            // Close, and on its way back: the rest of the way at a steady speed, not the spring's slowing one.
            v = Math.Sign(v) * linearSpeed;
            double next = d + (v * dt);
            if (Math.Sign(next) != Math.Sign(d))
            {
                d = 0;
                v = 0;
            }
            else
            {
                d = next;
            }
        }
        else
        {
            // Underdamped: x(t) = e^(−ζωt)(x₀·cos ω_d t + (ζωx₀ + v₀)/ω_d · sin ω_d t), ω_d = ω√(1 − ζ²).
            const double zeta = StretchDamping;
            const double omega = StretchFrequency;
            double damped = omega * Math.Sqrt(1 - (zeta * zeta));
            double cosine = d;
            double sine = ((zeta * omega * d) + v) / damped;
            double decay = Math.Exp(-zeta * omega * dt);
            double c = Math.Cos(damped * dt);
            double s = Math.Sin(damped * dt);
            d = decay * ((cosine * c) + (sine * s));
            v = (d * -omega * zeta) + (decay * ((-damped * cosine * s) + (damped * sine * c)));
            if (d > MathF.Max(1, extent))
            {
                d = MathF.Max(1, extent);
                v = 0;
            }

            // Never stretched the other way: a spring that passes the edge, or comes to rest on it, is done.
            if (d < 0 || (Math.Abs(v) < StretchRestSpeed * pixel && d < StretchRestPull * pixel))
            {
                d = 0;
                v = 0;
            }
        }

        pull = (float)(side * d);
        velocity = (float)(side * v);
        return d != 0 || v != 0;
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
        if (OverscrollMode == TouchOverscroll.Stretch)
        {
            Vector2 stretch = new(Stretch(_pull.X, viewport.Width), Stretch(_pull.Y, viewport.Height));
            Set(ref _overscroll, new Point(_pull.X, _pull.Y));
            if (stretch == _stretch && OverscrollShift == default)
                return;
            _stretch = stretch;
            OverscrollShift = default;
            InvalidatePaint();
            return;
        }

        if (_stretch != Vector2.Zero)
        {
            _stretch = Vector2.Zero;
            InvalidatePaint();
        }

        float x = Resist(_pull.X, viewport.Width);
        float y = Resist(_pull.Y, viewport.Height);
        Set(ref _overscroll, new Point(x, y));
        float step = Host is { Scale: > 0 } host ? 1 / host.Scale : 1;
        // Whole device pixels, so that what is inside replays moved instead of painting again.
        Point shift = new(MathF.Round((IsRightToLeft ? x : -x) / step) * step, MathF.Round(-y / step) * step);
        if (shift == OverscrollShift)
            return;
        OverscrollShift = shift;
        InvalidatePaint();
    }

    /// <summary>How much more than its size a pull stretches the content: EdgeEffect.dampStretchVector of the pull's fraction of the extent.</summary>
    private static float Stretch(float pull, float extent)
    {
        if (pull == 0)
            return 0;
        float distance = MathF.Min(1, MathF.Abs(pull) / MathF.Max(1, extent));
        float linear = LinearStretch * distance;
        float exponential = ExpStretch * (1 - MathF.Exp(-distance * MathF.E / ExpStretchDistance));
        return MathF.CopySign(linear + exponential, pull);
    }

    /// <summary>How fast what is shown moves for a finger moving at a speed with this pull: the resistance's slope.</summary>
    private static float ResistedSpeed(float pull, float speed, float extent)
    {
        float k = (MathF.Abs(pull) * RubberBandFactor / MathF.Max(1, extent)) + 1;
        return speed * RubberBandFactor / (k * k);
    }

    /// <summary>The pull that shows as much (the resistance undone), short of the whole extent no pull reaches.</summary>
    private static float Unresist(float shown, float extent)
    {
        if (shown == 0)
            return 0;
        extent = MathF.Max(1, extent);
        float part = MathF.Min(MathF.Abs(shown) / extent, 0.99f);
        return MathF.CopySign(part * extent / (RubberBandFactor * (1 - part)), shown);
    }

    private static float Resist(float pull, float extent)
    {
        if (pull == 0)
            return 0;
        extent = MathF.Max(1, extent);
        float shown = (1 - (1 / ((MathF.Abs(pull) * RubberBandFactor / extent) + 1))) * extent;
        return MathF.CopySign(shown, pull);
    }

    /// <summary>
    /// Shows what is painted from here on where a finger's pull past an edge puts it: moved where the platform bounces,
    /// stretched from the edge where it stretches (<see cref="TouchOverscroll"/>); undo with
    /// <see cref="PaintContext.PopTransform"/>. A scroller that paints its own content or its children itself paints what
    /// scrolls between the two, inside its clip, and its bars outside them; without a pull it changes nothing. The base
    /// repaints the scroller whenever the pull changes.
    /// </summary>
    /// <param name="context">The context the scroller paints with.</param>
    /// <returns>What <see cref="PaintContext.PopTransform"/> takes.</returns>
    protected PaintContext.TransformState PushOverscroll(PaintContext context)
    {
        if (_stretch != Vector2.Zero)
            return context.PushTransform(AffineTransform.Identity, OverscrollMap); // Painted as it is, so that it replays stretched.
        Point shift = OverscrollShift;
        return context.PushTransform(shift.X, shift.Y, 1, 0, 0);
    }

    /// <summary>
    /// Where a point of the scroller's coordinates is in the content a pull moved or stretched
    /// (<see cref="PushOverscroll"/>): what a scroller hit-tests its content with, so that a press lands on what is shown
    /// under it. The point itself without a pull.
    /// </summary>
    /// <param name="x">The point's x, in the scroller's coordinates.</param>
    /// <param name="y">The point's y, in the scroller's coordinates.</param>
    protected Point FromOverscroll(float x, float y)
    {
        if (_stretch == Vector2.Zero)
            return new Point(x - OverscrollShift.X, y - OverscrollShift.Y);
        return OverscrollMap.TryInvert(out AffineTransform inverse) ? inverse.Map(new Point(x, y)) : new Point(x, y);
    }
}
