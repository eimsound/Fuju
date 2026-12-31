using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

/// <summary>
/// Turns a finger's and a pen's drags over a <see cref="Scroller"/> into direct panning and inertial flings. Installed by the first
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

/// <summary>The one implementation of <see cref="TouchScrollRouting"/>.</summary>
internal sealed class TouchScroll : TouchScrollRouting
{
    // Where the system reports none (SystemAppearance.TouchSlop, MinimumFlingVelocity).
    internal const float DefaultSlop = 8f; // Source: AOSP ViewConfiguration, config_viewConfigurationTouchSlop (8 dp).
    internal const float DefaultMinFlingVelocity = 50f; // Source: ViewConfiguration, config_viewMinFlingVelocity (50 dp/s).

    public static void Install() => Installed ??= new TouchScroll();

    /// <summary>How far a finger or a pen moves over a node before it pans or drags: the system's touch slop.</summary>
    internal static float SlopOf(Node node) => node.Host is { } host ? host.SystemAppearance.TouchSlopOrDefault : DefaultSlop;

    /// <summary>
    /// Whether a kind of pointer pans what it drags: a finger, and a pen's tip. Source: Windows, ScrollViewer: "Starting
    /// with Windows 10, version 1709 (SDK 16299), the default behavior of an active pen in a UWP app is to scroll/pan
    /// (just like touch, touchpad, and passive pen)"; UIKit, UIGestureRecognizer.allowedTouchTypes: "The default value of
    /// this property contains all touch types", the pencil's among them, for a scroll view's pan; AOSP's ScrollView and
    /// RecyclerView take a stylus's touch events as a finger's; Pointer Events, touch-action: it "does in fact apply to
    /// all forms of pointer inputs that allow direct manipulation for panning and zooming", "such as touch or stylus on a
    /// touchscreen". A pen pressed with its barrel button is a secondary press and pans nothing. A system where a stylus
    /// is the mouse (GTK: "Kinetic scrolling only applies to devices with source GDK_SOURCE_TOUCHSCREEN") reports it as
    /// one.
    /// </summary>
    internal static bool Pans(PointerType pointer) => pointer != PointerType.Mouse;

    public override bool OnPointer(WindowHost host, in PointerEvent pointerEvent)
    {
        if (!Pans(pointerEvent.PointerType))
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
                if (!MayPassOn(hit, pointerEvent.PointerType))
                    return false;
                HostState.Of(host).Begin(pointerEvent.PointerId, pointerEvent.PointerType, pointerEvent.Position, host.InputNow, hit);
                return false;
            }

            case PointerEventKind.Move when existing is { Active: true } && existing.Is(pointerEvent):
                return existing.Move(host, pointerEvent.Position);

            case PointerEventKind.Up when pointerEvent.Button == PointerButton.Primary &&
                                          existing is { Active: true } && existing.Is(pointerEvent):
                return existing.Up(host, pointerEvent.Position);

            case PointerEventKind.Cancel when existing is { Active: true } &&
                                              (pointerEvent.PointerId == 0 || existing.Is(pointerEvent)):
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
            if (node is Scroller scrollable)
                scrollable.StopTouchAnimation();
        }
    }

    /// <summary>
    /// Whether a finger's drag from <paramref name="hit"/> may go to something other than the press's own tracker: a
    /// scroller around it, or a tracker around the press's (a pull to refresh around a list whose item swipes).
    /// </summary>
    private static bool MayPassOn(Node? hit, PointerType pointer)
    {
        bool tracked = false;
        for (Node? node = hit; node is not null; node = node.Parent)
        {
            if (IsBlockingTracker(node, pointer))
                return tracked; // It claims every drag: as the press's, it keeps them; around it, it may take one.
            if (PressTrackerOf(node) is not null)
            {
                if (tracked)
                    return true;
                tracked = true;
            }

            if (node is Scroller { IsUserScrollEnabled: true } && node.IsEffectivelyVisible && node.IsEffectivelyEnabled)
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

    private static bool IsBlockingTracker(Node node, PointerType pointer)
    {
        if (node is IPointerTracker { TracksPointer: true } own && own.PreventsPan(pointer) && node.IsEffectivelyEnabled)
            return true;
        return node.InteractionState?.Tracker is { TracksPointer: true } attached && attached.PreventsPan(pointer) && node.IsEffectivelyEnabled;
    }

    /// <summary>
    /// Who takes a finger's drag by this much (in content terms), asked from the node it pressed outwards: a tracker that
    /// claims it (one that claims every touch drag, or a drag along its own axis and direction), or the nearest scroller
    /// on the drag's axis that can move itself or pass movement to a connection or, where it shares its pan with one
    /// (<see cref="Scroller.SharesPanWith"/>), to another viewport. Failing both,
    /// the nearest scroller pulled past an edge along the drag, else the nearest that moves at all. A tracker that is not the press's own takes the press from it (<see cref="WindowHost.HandPressTo"/>).
    /// </summary>
    private static (Scroller? Scroller, Node? Owner, IPointerTracker? Tracker) FindTaker(Node? target, PointerType pointer, float totalDx, float totalDy)
    {
        Scroller? atEdge = null;
        ScrollAxes axis = MathF.Abs(totalDy) >= MathF.Abs(totalDx) ? ScrollAxes.Vertical : ScrollAxes.Horizontal;
        Scroller? fallback = null;
        Scroller? overscroll = null;
        var moved = new Point(-totalDx, -totalDy);
        for (Node? node = target; node is not null; node = node.Parent)
        {
            // A connection above a viewport can use the very first move at an edge. Keep the
            // viewport as the source so that a reversal can scroll it in the same gesture.
            if (atEdge is not null && node.InteractionState?.Input?.NestedScroll is not null)
                return (atEdge, null, null);
            if (PressTrackerOf(node) is { } tracker && (IsBlockingTracker(node, pointer) || tracker.ClaimsPan(pointer, moved)))
                return (null, node, tracker);

            if (node is Scroller { IsUserScrollEnabled: true } scroller && node.IsEffectivelyVisible && node.IsEffectivelyEnabled)
            {
                if (scroller.CanScrollTouch(totalDx, totalDy, requirePrimaryAxis: true))
                    return (atEdge is not null && atEdge.SharesPanWith(scroller) ? atEdge : scroller, null, null);
                if ((scroller.Axes & axis) != 0 && (atEdge is null || !atEdge.SharesPanWith(scroller)))
                {
                    atEdge = scroller;
                    if (node.InteractionState?.Input?.NestedScroll is not null)
                        return (scroller, null, null);
                }
                if (fallback is null && scroller.CanScrollTouch(totalDx, totalDy, requirePrimaryAxis: false))
                    fallback = scroller;
                if (overscroll is null && scroller.CanOverscrollTouch(totalDx, totalDy))
                    overscroll = scroller;
            }
        }

        // At an edge, a scroller that bounces or stretches along the drag is pulled past it rather than another panned
        // across it.
        return (overscroll ?? fallback, null, null);
    }

    private sealed class HostState : WindowExtension
    {
        private static readonly WindowExtensionSlot<HostState> s_slot = new();

        private readonly PointerVelocity _velocity = new();
        private Point _start;
        private Point _last;
        private Node? _target;
        private Scroller? _scroller;
        private bool _dragging;
        private bool _shared; // The pan is shared (Scroller.IsPanShared): what it is shared with is told when it is cut short.
        private PointerType _pointerType;

        public bool Active { get; private set; }

        public uint PointerId { get; private set; }

        /// <summary>Whether an event is of the pointer that may pan.</summary>
        public bool Is(in PointerEvent pointerEvent) =>
            pointerEvent.PointerId == PointerId && pointerEvent.PointerType == _pointerType;

        public static HostState? Find(WindowHost host) => host.GetExtension(s_slot);

        public static HostState Of(WindowHost host) => host.GetOrCreateExtension(s_slot, static _ => new HostState());

        public override void OnClosed()
        {
            _scroller?.CancelPan();
            Reset();
        }

        public void Begin(uint pointerId, PointerType pointerType, Point position, long nowTicks, Node? hit)
        {
            Active = true;
            PointerId = pointerId;
            _pointerType = pointerType;
            _dragging = false;
            _start = _last = position;
            _target = hit;
            _scroller = null;
            _velocity.Clear();
            _velocity.Add(nowTicks, position);
        }

        public bool Move(WindowHost host, Point position)
        {
            long nowTicks = host.InputNow;
            bool first = !_dragging;
            if (first)
            {
                float totalDx = _start.X - position.X;
                float totalDy = _start.Y - position.Y;
                float slop = host.SystemAppearance.TouchSlopOrDefault;
                if ((totalDx * totalDx) + (totalDy * totalDy) < slop * slop)
                {
                    _velocity.Add(nowTicks, position);
                    return false;
                }

                (Scroller? scroller, Node? owner, IPointerTracker? tracker) = FindTaker(_target, _pointerType, totalDx, totalDy);
                if (scroller is null)
                {
                    // A tracker takes the drag: the press's own keeps it, one around it takes the press, and the
                    // window's own handling of this move moves it on.
                    if (tracker is not null && host.PressTracker(out _) != tracker)
                        host.HandPressTo(owner!, tracker, _start);
                    Reset();
                    return false;
                }

                _dragging = true;
                _scroller = scroller;
                host.CancelPress();
                ContextRouting.Installed?.CancelHold(host);
            }

            if (_scroller is { IsUserScrollEnabled: false })
                return Cancel(host); // Turned off under the finger: the pan ends where it is.

            if (!_shared && _scroller is not { IsMounted: true })
            {
                Reset();
                return false;
            }

            if (_shared && _scroller is not { IsMounted: true, IsEffectivelyEnabled: true, IsEffectivelyVisible: true, IsPanning: true })
                return Cancel(host);

            _velocity.Add(nowTicks, position);
            float dx = _last.X - position.X;
            float dy = _last.Y - position.Y;
            _last = position;
            Scroller panned = _scroller!;
            panned.Pan(dx, dy, first);
            if (first && _scroller == panned)
                _shared = panned.IsPanShared;
            return true;
        }

        public bool Up(WindowHost host, Point position)
        {
            if (!_dragging)
            {
                Reset();
                return false;
            }

            Scroller? scroller = _scroller;
            bool shared = _shared;
            long nowTicks = host.InputNow;
            _velocity.Add(nowTicks, position);
            Point velocity = _velocity.Velocity(nowTicks);
            Reset();
            host.EndHover();
            if (scroller is { IsMounted: true } && (!shared || scroller is { IsPanning: true, IsEffectivelyEnabled: true, IsEffectivelyVisible: true }))
                scroller.EndPan(velocity);
            else
                scroller?.CancelPan();
            return true;
        }

        public bool Cancel(WindowHost host)
        {
            bool wasDragging = _dragging;
            Scroller? scroller = _scroller;
            Reset();
            scroller?.CancelPan();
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
            _shared = false;
            _target = null;
            _scroller = null;
            _velocity.Clear();
        }
    }
}
