using System.Numerics;
using Fuju.Animation;
using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

public abstract partial class Scroller
{
    private NestedPan? _nested;
    private Scroller? _coastingChild;

    internal bool IsPanning { get; private set; }

    // The same transform takes a window delta to content coordinates and back. Each pane
    // decides its own reading direction, regardless of the one the drag started in.
    private Point Flip(Point delta) => new(IsRightToLeft ? delta.X : -delta.X, -delta.Y);

    /// <summary>Whether the pan is shared with a connection or a container around, rather than this container's alone.</summary>
    internal bool IsPanShared => _nested is { Active: true };

    // A finger's pan can pull past an edge, and pass it where it is shared. A pinch's pan stays in its own view.
    internal void Pan(float dx, float dy, bool first)
    {
        IsPanning = true;
        if (first)
            SharePan();
        StopAnimation();
        AdjustTouchDelta(ref dx, ref dy);
        PanByFinger(dx, dy);
    }

    // A connection from here up shares the pan with itself and every container on the axis; without one, only a container
    // that chains passes it on, to the next.
    private void SharePan()
    {
        bool linked = IsLinked;
        if (!linked && !ChainsPan)
            return;
        Scroller last = this;
        for (Node? node = this; node is not null; node = node.Parent)
        {
            Scroller? parent = node != this && node is Scroller { _userScroll: true } scroller && (scroller.Axes & Axes) != 0 ? scroller : null;
            if (parent is not null && !linked && !last.ChainsPan)
                return;
            List<NestedScrollConnection>? links = node.InteractionState?.Input?.NestedScroll;
            if (links is null && parent is null)
                continue;

            NestedPan pan = _nested ??= new NestedPan();
            if (!pan.Active)
                pan.Add(this);
            if (parent is not null)
                pan.Add(last = parent);
            if (links is not null)
            {
                for (int i = links.Count - 1; i >= 0; i--)
                    pan.Add(links[i]);
            }
        }
    }

    private bool IsLinked
    {
        get
        {
            for (Node? node = this; node is not null; node = node.Parent)
            {
                if (node.InteractionState?.Input?.NestedScroll is not null)
                    return true;
            }

            return false;
        }
    }

    /// <summary>Whether a pan this container takes reaches a container around it on the same axis (<see cref="SharePan"/>).</summary>
    internal bool SharesPanWith(Scroller outer)
    {
        if (IsLinked)
            return true;
        Scroller last = this;
        for (Node? node = Parent; node is not null && last.ChainsPan; node = node.Parent)
        {
            if (node == outer)
                return true;
            if (node is Scroller { _userScroll: true } scroller && (scroller.Axes & Axes) != 0)
                last = scroller;
        }

        return false;
    }

    // Alone, the content takes the whole step, and what went beyond the edge it is now at is left for a pull: a lazy
    // list finds its edge when it lays out, not from an estimate.
    private Point PanContent(float dx, float dy)
    {
        if (_nested is not { Active: true } pan)
        {
            Point before = _offset;
            if (dx != 0 || dy != 0)
                ScrollByCore(dx, dy);
            return new Point(Beyond(dx, _offset.X - before.X, vertical: false), Beyond(dy, _offset.Y - before.Y, vertical: true));
        }

        return Flip(pan.Scroll(Flip(new Point(dx, dy)), NestedScrollSource.Drag));
    }

    /// <summary>What of a step that scrolled this much went beyond the edge the content is now at.</summary>
    private float Beyond(float step, float moved, bool vertical) =>
        step == 0 || !Overflows(vertical) || CanScroll(vertical, step > 0) || MathF.Abs(step) <= MathF.Abs(moved)
            ? 0
            : step - moved;

    // A wheel's or a trackpad's delta has no pre-scroll pass and no fling: the container applies it as before, and what
    // it moved and what it left are offered to the connections on it and its ancestors, up to the next container that
    // scrolls along one of its axes (the event bubbles there, and that container offers its own). Returns what they left.
    private Point OfferWheel(Point offered, Point available)
    {
        Point given = Flip(offered), left = Flip(available);
        for (Node? node = this; node is not null; node = node.Parent)
        {
            if (node != this && node is Scroller { _userScroll: true } outer && (outer.Axes & Axes) != 0)
                break;
            List<NestedScrollConnection>? links = node.InteractionState?.Input?.NestedScroll;
            if (links is null)
                continue;
            for (int i = links.Count - 1; i >= 0 && i < links.Count; i--)
            {
                Point consumed = given.Offset(-left.X, -left.Y);
                left = After(left, links[i].OnPostScroll(consumed, left, NestedScrollSource.Wheel));
            }
        }
        return Flip(left);
    }

    /// <summary>Scrolls by a wheel's or a trackpad's delta at once and offers what the content left.</summary>
    private void ApplyWheel(float dx, float dy)
    {
        StopAnimation();
        if (dx == 0 && dy == 0)
            return;
        ScrollByWheel(dx, dy);
    }

    // With no connection to offer the rest to, the content takes the whole step (PanContent). With one, each step tells
    // what it moved, and the one that reaches an edge what it could not move.
    private void ScrollByWheel(float dx, float dy)
    {
        if (OffersWheel)
            OfferWheel(new Point(dx, dy), ScrollStep(dx, dy));
        else
            ScrollByCore(dx, dy);
    }

    /// <summary>Whether a connection is where <see cref="OfferWheel"/> looks for one.</summary>
    private bool OffersWheel
    {
        get
        {
            for (Node? node = this; node is not null; node = node.Parent)
            {
                if (node != this && node is Scroller { _userScroll: true } outer && (outer.Axes & Axes) != 0)
                    return false;
                if (node.InteractionState?.Input?.NestedScroll is not null)
                    return true;
            }

            return false;
        }
    }

    /// <summary>Offers a delta the container cannot move by at all; returns whether a connection used some of it.</summary>
    private bool OfferWheelAtEdge(float dx, float dy)
    {
        var delta = new Point(dx, dy);
        return (dx != 0 || dy != 0) && OfferWheel(delta, delta) != delta;
    }

    internal void CancelPan()
    {
        if (!IsPanning)
            return;
        IsPanning = false;
        _nested?.Cancel();
        ReleasePull(Vector2.Zero);
    }

    internal void EndPan(Point velocity)
    {
        IsPanning = false;
        if (_nested is not { Active: true } pan)
        {
            if (Flings(velocity))
                StartTouchFling(-velocity.X, -velocity.Y);
            else
                ReleasePull(Vector2.Zero);
            return;
        }

        velocity = new Point((_axes & ScrollAxes.Horizontal) != 0 ? velocity.X : 0,
            (_axes & ScrollAxes.Vertical) != 0 ? velocity.Y : 0);
        if (!Flings(velocity))
            velocity = default;

        Point available = pan.Pre(velocity, source: null);
        if (!pan.Active)
            return;
        AnimationClock? clock = Host is { IsShowing: true } host ? host.Clock : null;
        if (available != default && clock is { ReducesMotion: false } && pan.CanMove(available) &&
            (_pull == Vector2.Zero || OverscrollMode == TouchOverscroll.Stretch))
        {
            ReleasePull(Vector2.Zero);
            _fling.Start(available.X, available.Y, clock.Now.Ticks);
            if (_fling.Active)
            {
                pan.Start(this, available);
                _clock = clock;
                clock.Add(this);
                return;
            }
        }

        Point left = pan.Finish(available, available);
        if (_pull != Vector2.Zero)
            StartTouchFling(-left.X, -left.Y);
    }

    private bool Flings(Point velocity)
    {
        float least = Host is { } host ? host.SystemAppearance.MinimumFlingVelocityOrDefault : TouchScroll.DefaultMinFlingVelocity;
        return (velocity.X * velocity.X) + (velocity.Y * velocity.Y) >= least * least;
    }

    private bool AdvancePan(NestedPan pan, TimeSpan now, bool reduceMotion)
    {
        if (!IsEffectivelyVisible || !IsEffectivelyEnabled)
        {
            StopFling();
            return false;
        }

        _fling.Advance(now, reduceMotion, out Vector2 step);
        if (step != Vector2.Zero)
        {
            Point left = pan.Scroll(new Point(step.X, step.Y), NestedScrollSource.Fling);
            if (!pan.Coasting)
                return false;
            if (left.X != 0)
                pan.Remaining = new Point(_fling.StopAxis(vertical: false, left.X), pan.Remaining.Y);
            if (left.Y != 0)
                pan.Remaining = new Point(pan.Remaining.X, _fling.StopAxis(vertical: true, left.Y));
        }
        if (_fling.Active)
            return true;

        Point velocity = Flip(pan.Finish(pan.Initial, pan.Remaining));
        if (velocity != default && OverscrollsOnTouch)
            ReleasePull(new Vector2(Overflows(vertical: false) ? velocity.X : 0, Overflows(vertical: true) ? velocity.Y : 0));
        return false;
    }

    private void StopFling()
    {
        _coastingChild?.StopAnimation();
        _fling.Stop();
        if (_nested is { Coasting: true } pan)
            pan.Cancel();
    }

    // Freeze the participants for one gesture, innermost first. A child can scroll out of the
    // hit area or be recycled during a drag. No hit tests or allocations are needed on each move.
    private sealed class NestedPan
    {
        private readonly List<(Scroller? View, NestedScrollConnection? Link)> _path = [];
        private bool _ending;

        public bool Active => _path.Count != 0 && !_ending;
        public bool Coasting => Initial != default;
        public Point Initial { get; private set; }
        public Point Remaining;

        public void Add(Scroller view) => _path.Add((view, null));
        public void Add(NestedScrollConnection link) => _path.Add((null, link));

        public bool CanMove(Point velocity)
        {
            for (int i = 0; i < _path.Count; i++)
            {
                if (_path[i].View is { } view && view.CanScrollTouch(-velocity.X, -velocity.Y, requirePrimaryAxis: false))
                    return true;
            }
            return false;
        }

        public void Start(Scroller driver, Point velocity)
        {
            Initial = velocity;
            Remaining = default;
            // A new touch anywhere in an enclosing viewport stops the same fling.
            for (int i = 1; i < _path.Count; i++)
            {
                if (_path[i].View is { } parent)
                    parent._coastingChild = driver;
            }
        }

        public Point Scroll(Point delta, NestedScrollSource source)
        {
            Point offered = Pre(delta, source);
            return Post(offered, offered, source);
        }

        // A null source is the velocity pass on release. A callback may synchronously
        // remove the viewport, which cancels the gesture and clears the path.
        public Point Pre(Point available, NestedScrollSource? source)
        {
            for (int i = _path.Count - 1; i >= 0 && i < _path.Count; i--)
            {
                if (_path[i].Link is { } link)
                    available = After(available, source.HasValue
                        ? link.OnPreScroll(available, source.Value)
                        : link.OnPreFling(available));
            }
            return available;
        }

        private Point Post(Point offered, Point available, NestedScrollSource? source)
        {
            for (int i = 0; i < _path.Count; i++)
            {
                (Scroller? view, NestedScrollConnection? link) = _path[i];
                if (link is not null)
                {
                    Point consumed = offered.Offset(-available.X, -available.Y);
                    available = After(available, source.HasValue
                        ? link.OnPostScroll(consumed, available, source.Value)
                        : link.OnPostFling(consumed, available));
                }
                else if (view is { _userScroll: true } && source.HasValue && available != default)
                {
                    Point step = view.Flip(available);
                    available = view.Flip(view.ScrollStep(step.X, step.Y));
                }
            }
            return available;
        }

        public void Cancel()
        {
            if (!Active)
                return;
            End();
            try
            {
                for (int i = 0; i < _path.Count; i++)
                    _path[i].Link?.OnCancel();
            }
            finally
            {
                Clear();
            }
        }

        public Point Finish(Point initial, Point remaining)
        {
            End();
            try
            {
                return Post(initial, remaining, source: null);
            }
            finally
            {
                Clear();
            }
        }

        private void End()
        {
            _ending = true;
            if (!Coasting)
                return;
            Initial = default;
            for (int i = 1; i < _path.Count; i++)
            {
                if (_path[i].View is { } parent)
                    parent._coastingChild = null;
            }
        }

        private void Clear()
        {
            _path.Clear();
            _ending = false;
        }
    }

    // An observer must not inject a scroll, reverse it or poison the rest of the chain with NaN.
    private static Point After(Point available, Point used) =>
        new(Left(available.X, used.X), Left(available.Y, used.Y));

    private static float Left(float available, float used) =>
        !float.IsFinite(used) ? available :
        available > 0 ? available - Math.Clamp(used, 0, available) : available - Math.Clamp(used, available, 0);

    // Return the unused part only at an edge. In a very long document the two offsets can
    // round to the same float even though the content moved.
    private protected virtual Point ScrollStep(float dx, float dy)
    {
        Point before = _offset;
        float x = (_axes & ScrollAxes.Horizontal) != 0 ? dx : 0;
        float y = (_axes & ScrollAxes.Vertical) != 0 ? dy : 0;
        if (x != 0 || y != 0)
            ScrollByCore(x, y);
        return new Point(
            x == 0 ? dx : Remainder(x, _offset.X - before.X, vertical: false),
            y == 0 ? dy : Remainder(y, _offset.Y - before.Y, vertical: true));
    }

    private float Remainder(float step, float moved, bool vertical) =>
        CanScroll(vertical, step > 0) || MathF.Abs(step) <= MathF.Abs(moved) ? 0 : Left(step, moved);
}
