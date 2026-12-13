using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

/// <summary>
/// Turns touch drags over a <see cref="Scroller"/> into direct panning and inertial flings. Installed by the first
/// <see cref="Scroller"/>, so an application without scrolling containers keeps none of it; one instance serves every window.
/// </summary>
internal abstract class TouchScrollRouting
{
    /// <summary>The routing, once any <see cref="Scroller"/> has been created.</summary>
    internal static TouchScrollRouting? Installed;

    /// <summary>Observes or consumes a pointer event before normal press and click handling.</summary>
    public abstract bool OnPointer(WindowHost host, in PointerEvent pointerEvent);

    /// <summary>Forgets the finger that may pan on <paramref name="host"/>, without a fling: another gesture took it.</summary>
    public abstract void CancelTouch(WindowHost host);
}

/// <summary>What a finger's drag scrolls: a <see cref="Scroller"/>, or a text box's own text.</summary>
internal interface ITouchScrollable
{
    /// <summary>The node that scrolls.</summary>
    Node TouchScrollNode { get; }

    /// <summary>Whether a drag by this much (in content terms: positive scrolls toward the end) moves anything; with <paramref name="requirePrimaryAxis"/>, only along the axis it scrolls on.</summary>
    bool CanScrollTouch(float scrollDx, float scrollDy, bool requirePrimaryAxis);

    /// <summary>Scrolls by a drag's step.</summary>
    void ApplyTouchDrag(float scrollDx, float scrollDy);

    /// <summary>Goes on scrolling, slowing down, after the finger lifted at a velocity.</summary>
    void StartTouchFling(float velocityX, float velocityY);

    /// <summary>Stops a fling: a finger landed.</summary>
    void StopTouchAnimation();

    /// <summary>
    /// Whether a drag by this much (in content terms) pulls the content past an edge it is at, where the platform
    /// bounces or stretches it (<see cref="IPlatform.TouchOverscroll"/>).
    /// </summary>
    bool CanOverscrollTouch(float scrollDx, float scrollDy) => false;

    /// <summary>The finger that panned left without a fling (it was cancelled, or another gesture took it): what it pulled past an edge goes back.</summary>
    void ReleaseTouch()
    {
    }
}

/// <summary>The one implementation of <see cref="TouchScrollRouting"/>.</summary>
internal sealed class TouchScroll : TouchScrollRouting
{
    internal const float TouchSlop = 8f; // Source: AOSP ViewConfiguration, config_viewConfigurationTouchSlop (8 dp).
    internal const float MinFlingVelocity = 50f; // Source: ViewConfiguration, config_viewMinFlingVelocity (50 dp/s).
    internal const float MaxFlingVelocity = 8000f; // Source: ViewConfiguration, config_viewMaxFlingVelocity (8000 dp/s).
    // Ours: 150 ms sampling window bounds touch fling velocity estimation to recent motion before release.
    internal const long MaxSampleGapTicks = 150 * TimeSpan.TicksPerMillisecond;

    private const int SampleCapacity = 6;

    public static void Install() => Installed ??= new TouchScroll();

    public override bool OnPointer(WindowHost host, in PointerEvent pointerEvent)
    {
        if (pointerEvent.PointerType != PointerType.Touch)
            return false;

        HostState? existing = HostState.Find(host);
        switch (pointerEvent.Kind)
        {
            case PointerEventKind.Down when pointerEvent.Button == PointerButton.Primary:
            {
                if (existing is { Active: true })
                    return false;
                Node? hit = host.HitTest(pointerEvent.Position);
                StopAncestorFlings(hit);
                if (!HasEnabledScroller(hit))
                    return false;
                HostState.Of(host).Begin(pointerEvent.PointerId, pointerEvent.Position, host.Clock.Now.Ticks, hit);
                return false;
            }

            case PointerEventKind.Move when existing is { Active: true } && pointerEvent.PointerId == existing.PointerId:
                return existing.Move(host, pointerEvent.Position);

            case PointerEventKind.Up when pointerEvent.Button == PointerButton.Primary &&
                                          existing is { Active: true } && pointerEvent.PointerId == existing.PointerId:
                return existing.Up(host, pointerEvent.Position);

            case PointerEventKind.Cancel when existing is { Active: true } &&
                                              (pointerEvent.PointerId == 0 || pointerEvent.PointerId == existing.PointerId):
                return existing.Cancel(host);

            default:
                return false;
        }
    }

    public override void CancelTouch(WindowHost host) => HostState.Find(host)?.Cancel(host);

    private static void StopAncestorFlings(Node? hit)
    {
        for (Node? node = hit; node is not null; node = node.Parent)
        {
            if (node is ITouchScrollable scrollable)
                scrollable.StopTouchAnimation();
        }
    }

    private static bool HasEnabledScroller(Node? hit)
    {
        for (Node? node = hit; node is not null; node = node.Parent)
        {
            if (IsBlockingTracker(node))
                return false;
            if (node is ITouchScrollable && node.IsEffectivelyVisible && node.IsEffectivelyEnabled)
                return true;
        }

        return false;
    }

    private static IPointerTracker? PressTrackerOf(Node node)
    {
        if (!node.IsEffectivelyEnabled)
            return null;
        if (node is IPointerTracker { TracksPointer: true } own)
            return own;
        return node.InteractionState?.Tracker is { TracksPointer: true } attached ? attached : null;
    }

    private static bool IsBlockingTracker(Node node)
    {
        if (node is IPointerTracker { TracksPointer: true, PreventsTouchScroll: true } && node.IsEffectivelyEnabled)
            return true;
        return node.InteractionState?.Tracker is { TracksPointer: true, PreventsTouchScroll: true } && node.IsEffectivelyEnabled;
    }

    /// <summary>
    /// What a finger's drag by this much (in content terms) pans: the nearest scroller that moves along its axis, else
    /// the nearest that moves at all. The press's tracker, the nearest below them, keeps the drag instead if it claims
    /// every touch drag or this one (a drag along its own axis): then nothing pans.
    /// </summary>
    private static ITouchScrollable? FindScroller(Node? target, float totalDx, float totalDy)
    {
        ITouchScrollable? fallback = null;
        ITouchScrollable? overscroll = null;
        bool trackerAsked = false;
        for (Node? node = target; node is not null; node = node.Parent)
        {
            if (IsBlockingTracker(node))
                return null;
            if (!trackerAsked && PressTrackerOf(node) is { } tracker)
            {
                trackerAsked = true; // Only the press's tracker, the nearest one, has the press to keep.
                if (tracker.ClaimsTouchDrag(new Point(-totalDx, -totalDy)))
                    return null;
            }

            if (node is ITouchScrollable scroller && node.IsEffectivelyVisible && node.IsEffectivelyEnabled)
            {
                if (scroller.CanScrollTouch(totalDx, totalDy, requirePrimaryAxis: true))
                    return scroller;
                if (fallback is null && scroller.CanScrollTouch(totalDx, totalDy, requirePrimaryAxis: false))
                    fallback = scroller;
                if (overscroll is null && scroller.CanOverscrollTouch(totalDx, totalDy))
                    overscroll = scroller;
            }
        }

        // At an edge, a scroller that bounces or stretches along the drag is pulled past it rather than another panned
        // across it.
        return overscroll ?? fallback;
    }

    private struct TouchSample
    {
        public long Ticks;
        public float X;
        public float Y;
    }

    private sealed class HostState : WindowExtension
    {
        private static readonly WindowExtensionSlot<HostState> s_slot = new();

        private readonly TouchSample[] _samples = new TouchSample[SampleCapacity];
        private int _sampleCount;
        private int _sampleHead;
        private Point _start;
        private Point _last;
        private Node? _target;
        private ITouchScrollable? _scroller;
        private bool _dragging;

        public bool Active { get; private set; }

        public uint PointerId { get; private set; }

        public static HostState? Find(WindowHost host) => host.GetExtension(s_slot);

        public static HostState Of(WindowHost host) => host.GetOrCreateExtension(s_slot, static _ => new HostState());

        public override void OnClosed() => Reset();

        public void Begin(uint pointerId, Point position, long nowTicks, Node? hit)
        {
            Active = true;
            PointerId = pointerId;
            _dragging = false;
            _start = _last = position;
            _target = hit;
            _scroller = null;
            _sampleCount = 0;
            _sampleHead = 0;
            RecordSample(nowTicks, position);
        }

        public bool Move(WindowHost host, Point position)
        {
            long nowTicks = host.Clock.Now.Ticks;
            if (!_dragging)
            {
                float totalDx = _start.X - position.X;
                float totalDy = _start.Y - position.Y;
                if ((totalDx * totalDx) + (totalDy * totalDy) < TouchSlop * TouchSlop)
                {
                    RecordSample(nowTicks, position);
                    return false;
                }

                ITouchScrollable? scroller = FindScroller(_target, totalDx, totalDy);
                if (scroller is null)
                {
                    Reset();
                    return false;
                }

                _dragging = true;
                _scroller = scroller;
                host.CancelPress();
                ContextRouting.Installed?.CancelHold(host);
            }
            else if (_scroller is null || !_scroller.TouchScrollNode.IsMounted)
            {
                Reset();
                return false;
            }

            RecordSample(nowTicks, position);
            float dx = _last.X - position.X;
            float dy = _last.Y - position.Y;
            _last = position;
            _scroller.ApplyTouchDrag(dx, dy);
            return true;
        }

        public bool Up(WindowHost host, Point position)
        {
            if (!_dragging)
            {
                Reset();
                return false;
            }

            ITouchScrollable? scroller = _scroller;
            EstimateVelocity(host.Clock.Now.Ticks, position, out float vx, out float vy);
            Reset();
            host.EndHover();
            if (scroller is { TouchScrollNode.IsMounted: true } && ((vx * vx) + (vy * vy)) >= MinFlingVelocity * MinFlingVelocity)
                scroller.StartTouchFling(vx, vy);
            else
                scroller?.ReleaseTouch();
            return true;
        }

        public bool Cancel(WindowHost host)
        {
            bool wasDragging = _dragging;
            if (wasDragging)
                _scroller?.ReleaseTouch();
            Reset();
            if (!wasDragging)
                return false;
            host.EndHover();
            return true;
        }

        private void Reset()
        {
            Active = false;
            PointerId = 0;
            _dragging = false;
            _target = null;
            _scroller = null;
            _sampleCount = 0;
            _sampleHead = 0;
        }

        private void RecordSample(long ticks, Point position)
        {
            if (_sampleCount > 0)
            {
                int lastIdx = (_sampleHead + SampleCapacity - 1) % SampleCapacity;
                if (_samples[lastIdx].Ticks == ticks &&
                    _samples[lastIdx].X == position.X &&
                    _samples[lastIdx].Y == position.Y)
                {
                    return;
                }
            }

            _samples[_sampleHead] = new TouchSample { Ticks = ticks, X = position.X, Y = position.Y };
            _sampleHead = (_sampleHead + 1) % SampleCapacity;
            if (_sampleCount < SampleCapacity)
                _sampleCount++;
        }

        private void EstimateVelocity(long nowTicks, Point upPosition, out float vx, out float vy)
        {
            RecordSample(nowTicks, upPosition);
            vx = 0;
            vy = 0;
            if (_sampleCount < 2)
                return;

            int newestIdx = (_sampleHead + SampleCapacity - 1) % SampleCapacity;
            TouchSample newest = _samples[newestIdx];
            int oldestIdx = (_sampleHead - _sampleCount + SampleCapacity) % SampleCapacity;

            bool found = false;
            TouchSample oldest = default;
            for (int i = 0; i < _sampleCount; i++)
            {
                int idx = (oldestIdx + i) % SampleCapacity;
                TouchSample sample = _samples[idx];
                if (nowTicks - sample.Ticks <= MaxSampleGapTicks)
                {
                    oldest = sample;
                    found = true;
                    break;
                }
            }

            if (!found)
                return;
            long dtTicks = newest.Ticks - oldest.Ticks;
            if (dtTicks <= 0)
                return;
            float dt = dtTicks / (float)TimeSpan.TicksPerSecond;
            vx = Math.Clamp((oldest.X - newest.X) / dt, -MaxFlingVelocity, MaxFlingVelocity);
            vy = Math.Clamp((oldest.Y - newest.Y) / dt, -MaxFlingVelocity, MaxFlingVelocity);
        }
    }
}
