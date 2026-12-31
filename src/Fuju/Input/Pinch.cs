using Fuju.Platform;

namespace Fuju.Input;

/// <summary>Where a pinch is.</summary>
public enum PinchPhase : byte
{
    /// <summary>
    /// Two fingers moved enough to be a pinch (apart, together, round each other, or both the same way), or a trackpad's pinch began: <see cref="PinchEventArgs.Scale"/> is 1 and
    /// <see cref="PinchEventArgs.Rotation"/> 0.
    /// </summary>
    Started,

    /// <summary>The fingers moved.</summary>
    Changed,

    /// <summary>
    /// A finger lifted, or the trackpad's pinch ended: the last <see cref="PinchEventArgs.Scale"/> and
    /// <see cref="PinchEventArgs.Rotation"/> stand.
    /// </summary>
    Ended,

    /// <summary>The system took the fingers away (they became a system gesture): undo what the pinch did, if anything.</summary>
    Cancelled,
}

/// <summary>
/// A pinch on its way to the node that takes it (<c>.OnPinch(...)</c>): two fingers on a touch screen, or a trackpad's
/// pinch or rotation where the system reports one. The fingers spread or come together (<see cref="Scale"/>), turn
/// (<see cref="Rotation"/>) and move (<see cref="Centre"/>) at once; a handler uses what it needs.
/// </summary>
/// <remarks>
/// A window reuses one instance for every event, so the object is only valid during the handler call.
/// </remarks>
public sealed class PinchEventArgs
{
    internal PinchEventArgs()
    {
    }

    /// <summary>Whether the pinch started, changed or is over.</summary>
    public PinchPhase Phase { get; private set; }

    /// <summary>
    /// How far the fingers are apart now over how far they were when the pinch started: above 1 they spread (zoom in),
    /// below 1 they came together (zoom out). For a trackpad, the system's magnification since the start, in the same terms.
    /// </summary>
    public float Scale { get; private set; }

    /// <summary>
    /// How far the fingers have turned since the pinch started, in radians, clockwise on the screen (as a rotation in CSS):
    /// the line between them for two fingers, the system's rotation for a trackpad. It keeps counting past a whole turn.
    /// </summary>
    public float Rotation { get; private set; }

    /// <summary>The point between the fingers (for a trackpad, the pointer) in logical window coordinates.</summary>
    public Point WindowCentre { get; private set; }

    /// <summary>
    /// The point between the fingers (for a trackpad, the pointer) relative to the top-left corner of the node whose
    /// handler is running, as of its last layout, in logical pixels. As it moves, two fingers pan.
    /// </summary>
    public Point Centre { get; private set; }

    /// <summary>
    /// When the event that moved the pinch happened, on the clock of frame timestamps
    /// (<see cref="Animation.AnimationClock.Now"/>), as a drag's <see cref="DragEventArgs.Timestamp"/> is.
    /// </summary>
    public TimeSpan Timestamp { get; private set; }

    internal void Reset(Node node, PinchPhase phase, float scale, float rotation, Point centre)
    {
        Timestamp = new TimeSpan(node.Host?.InputNow ?? 0);
        Phase = phase;
        Scale = scale;
        Rotation = rotation;
        WindowCentre = centre;
        Centre = PointerTracking.ToLocal(node, centre);
    }
}

/// <summary>
/// A node that two fingers can pinch: a scroll view that zooms, a semantic zoom. The nearest one around both fingers
/// takes the pinch.
/// </summary>
internal interface IPinchTarget
{
    /// <summary>Whether the node takes a pinch now (it is enabled and has something to change).</summary>
    bool CanPinch { get; }

    /// <summary>Two fingers started to pinch; <paramref name="centre"/> is the point between them, in window coordinates.</summary>
    void PinchStarted(Point centre);

    /// <summary>
    /// The fingers moved: <paramref name="scale"/> is their distance now over their distance when the pinch started, and
    /// <paramref name="centre"/> the point between them now, in window coordinates.
    /// </summary>
    void PinchChanged(float scale, Point centre);

    /// <summary>A finger lifted, or the system took the fingers away (<paramref name="cancelled"/>): the pinch is over.</summary>
    void PinchEnded(bool cancelled);
}

/// <summary>
/// Turns a second finger over a <see cref="IPinchTarget"/> into a pinch. Installed by the first pinch target, so an
/// application without one keeps none of it; one instance serves every window.
/// </summary>
internal abstract class PinchRouting
{
    /// <summary>The routing, once any pinch target has been created.</summary>
    internal static PinchRouting? Installed;

    /// <summary>Observes a pointer event before press, long press and touch scrolling; returns whether a pinch took it.</summary>
    public abstract bool OnPointer(WindowHost host, in PointerEvent pointerEvent);

    /// <summary>Gives a trackpad's pinch to the nearest node under the pointer that takes one.</summary>
    public abstract void OnTrackpadPinch(WindowHost host, in PinchEvent pinchEvent);
}

/// <summary>
/// What takes a pinch: a node's own pinch behaviour (<see cref="IPinchTarget"/>) or the application's handler on it
/// (<c>.OnPinch(...)</c>), the nearest one around both fingers, or under a trackpad's pointer.
/// </summary>
internal static class PinchTargets
{
    private static PinchEventArgs? s_args;

    /// <summary>Whether a node takes a pinch now.</summary>
    public static bool Takes(Node node)
    {
        if (!node.IsEffectivelyEnabled)
            return false;
        return node is IPinchTarget { CanPinch: true } || node.InteractionState?.Input?.Pinch is not null;
    }

    public static void Raise(Node node, PinchPhase phase, float scale, float rotation, Point centre)
    {
        if (node.InteractionState?.Input?.Pinch is { } handler)
        {
            PinchEventArgs args = s_args ?? new PinchEventArgs();
            s_args = null; // A handler that pinches again (it should not) gets an instance of its own.
            try
            {
                args.Reset(node, phase, scale, rotation, centre);
                Handlers.Invoke(node, handler, args);
            }
            finally
            {
                s_args = args;
            }

            return;
        }

        if (node is not IPinchTarget target)
            return;
        switch (phase)
        {
            case PinchPhase.Started:
                target.PinchStarted(centre);
                break;
            case PinchPhase.Changed:
                target.PinchChanged(scale, centre);
                break;
            default:
                target.PinchEnded(phase == PinchPhase.Cancelled);
                break;
        }
    }
}

/// <summary>The one implementation of <see cref="PinchRouting"/>.</summary>
internal sealed class PinchRecognizer : PinchRouting
{
    /// <summary>
    /// How far, in logical pixels, the distance between two fingers must change before they are a pinch. Source: AOSP
    /// ScaleGestureDetector, <c>mSpanSlop</c>, twice the touch slop; UIKit's pinch begins "when the user moves the two
    /// fingers enough to create a pinch gesture", without saying how far.
    /// </summary>
    private static float SpanSlopOf(Node target) => 2 * TouchScroll.SlopOf(target);

    public static void Install() => Installed ??= new PinchRecognizer();

    public override void OnTrackpadPinch(WindowHost host, in PinchEvent pinchEvent)
    {
        HostState state = HostState.Of(host);
        if (pinchEvent.Phase == PinchPhase.Started)
        {
            state.EndTrackpad(cancelled: true);
            for (Node? node = host.HitTest(pinchEvent.Position); node is not null; node = node.Parent)
            {
                if (PinchTargets.Takes(node))
                {
                    state.Trackpad = node;
                    state.TrackpadScale = 1;
                    state.TrackpadRotation = 0;
                    state.TrackpadAt = pinchEvent.Position;
                    PinchTargets.Raise(node, PinchPhase.Started, 1, 0, pinchEvent.Position);
                    break;
                }
            }

            return;
        }

        if (state.Trackpad is not { } target)
            return;
        if (pinchEvent.Phase == PinchPhase.Changed && target.IsMounted)
        {
            state.TrackpadScale = pinchEvent.Scale;
            state.TrackpadRotation = pinchEvent.Rotation;
            state.TrackpadAt = pinchEvent.Position;
            PinchTargets.Raise(target, PinchPhase.Changed, pinchEvent.Scale, pinchEvent.Rotation, pinchEvent.Position);
        }
        else
        {
            state.EndTrackpad(pinchEvent.Phase == PinchPhase.Cancelled || !target.IsMounted);
        }
    }

    public override bool OnPointer(WindowHost host, in PointerEvent pointerEvent)
    {
        if (pointerEvent.PointerType != PointerType.Touch)
            return false;
        HostState? state = HostState.Find(host);
        switch (pointerEvent.Kind)
        {
            case PointerEventKind.Down when pointerEvent.Button == PointerButton.Primary:
                return HostState.Of(host).Down(host, pointerEvent.PointerId, pointerEvent.Position);
            case PointerEventKind.Move when state is not null:
                return state.Move(pointerEvent.PointerId, pointerEvent.Position);
            case PointerEventKind.Up when state is not null:
                return state.Lift(pointerEvent.PointerId, cancelled: false);
            case PointerEventKind.Cancel when state is not null:
                return state.Lift(pointerEvent.PointerId, cancelled: true);
            default:
                return false;
        }
    }

    /// <summary>A window's fingers: the first one down, and a pinch while two are.</summary>
    private sealed class HostState : WindowExtension
    {
        private static readonly WindowExtensionSlot<HostState> s_slot = new();

        private bool _hasFirst;
        private uint _firstId;
        private Point _first;
        private Node? _firstHit;

        private Node? _target;
        private uint _secondId;
        private Point _second;
        private float _startSpread;
        private Point _startCentre;
        private float _scale;
        private float _angle; // The line from the first finger to the second, as of the last move.
        private float _rotation; // How far it has turned: since the fingers landed, then since the pinch started.
        private bool _started; // The fingers have moved enough to be a pinch: Started was raised.

        // A finger of an ended pinch that is still down: its moves and its lift belong to nothing.
        private bool _hasLeftover;
        private uint _leftoverId;

        // A trackpad's pinch in progress: the node that took it and its last scale.
        public Node? Trackpad;
        public float TrackpadScale;
        public float TrackpadRotation;
        public Point TrackpadAt;

        public static HostState? Find(WindowHost host) => host.GetExtension(s_slot);

        public void EndTrackpad(bool cancelled)
        {
            if (Trackpad is not { } target)
                return;
            Trackpad = null;
            if (target.IsMounted)
                PinchTargets.Raise(target, cancelled ? PinchPhase.Cancelled : PinchPhase.Ended, TrackpadScale, TrackpadRotation, TrackpadAt);
        }

        public static HostState Of(WindowHost host) => host.GetOrCreateExtension(s_slot, static _ => new HostState());

        public override void OnClosed()
        {
            _hasFirst = _hasLeftover = false;
            _firstHit = _target = Trackpad = null;
        }

        public bool Down(WindowHost host, uint id, Point position)
        {
            if (_target is not null)
                return true; // A third finger during a pinch belongs to the pinch: it presses nothing.
            if (!_hasFirst || _firstId == id)
            {
                if (_hasLeftover)
                    return false;
                _hasFirst = true;
                _firstId = id;
                _first = position;
                _firstHit = host.HitTest(position);
                return false;
            }

            Node? secondHit = host.HitTest(position);
            if (FindTarget(_firstHit, secondHit) is not { } target)
                return false;

            _target = target;
            _secondId = id;
            _second = position;
            _startSpread = Distance(_first, position);
            _startCentre = Centre(_first, position);
            _scale = 1;
            _angle = Angle(_first, position);
            _rotation = 0;
            _started = false;

            // The first finger's press, long press and pan end: the two fingers are the pinch's, which starts once they
            // have moved enough.
            host.CancelPress();
            ContextRouting.Installed?.CancelHold(host);
            TouchScrollRouting.Installed?.CancelTouch(host);
            return true;
        }

        public bool Move(uint id, Point position)
        {
            if (_target is null)
            {
                if (_hasFirst && id == _firstId)
                    _first = position;
                return _hasLeftover && id == _leftoverId;
            }

            if (id == _firstId)
                _first = position;
            else if (id == _secondId)
                _second = position;
            else
                return true;

            if (!_target.IsMounted)
            {
                End(cancelled: true, liftedId: id);
                return true;
            }

            float spread = Distance(_first, _second);
            if (spread > 0)
            {
                // The turn since the last move, the shorter way round: the fingers cannot turn half round between moves.
                float angle = Angle(_first, _second);
                float turn = angle - _angle;
                if (turn > MathF.PI)
                    turn -= 2 * MathF.PI;
                else if (turn < -MathF.PI)
                    turn += 2 * MathF.PI;
                _angle = angle;
                _rotation += turn;
            }

            if (!_started)
            {
                // Moved enough to be a pinch: apart or together by the slop, round each other by as much (Ours: the
                // turn's distance along the circle measured as the spread's is), or the same way, the point between them
                // by a pan's slop, as Compose's detectTransformGestures and Flutter's ScaleGestureRecognizer start on
                // the centroid's movement too: two fingers pan what they zoom.
                float slop = SpanSlopOf(_target);
                bool spreads = MathF.Abs(spread - _startSpread) > slop;
                bool turns = _startSpread * MathF.Abs(_rotation) > slop;
                Point centre = Centre(_first, _second);
                bool pans = Distance(_startCentre, centre) > TouchScroll.SlopOf(_target);
                if ((!spreads && !turns && !pans) || spread <= 0)
                    return true;
                _started = true; // The scale and the turn count from here, as UIKit's and Android's do.
                _startSpread = spread;
                _rotation = 0;
                PinchTargets.Raise(_target, PinchPhase.Started, 1, 0, centre);
                return true;
            }

            _scale = spread / _startSpread;
            PinchTargets.Raise(_target, PinchPhase.Changed, _scale, _rotation, Centre(_first, _second));
            return true;
        }

        public bool Lift(uint id, bool cancelled)
        {
            if (_target is not null)
            {
                if (id != _firstId && id != _secondId)
                    return true;
                End(cancelled, liftedId: id);
                if (cancelled)
                    _hasLeftover = false; // The system took every finger.
                return true;
            }

            if (_hasLeftover && (id == _leftoverId || cancelled))
            {
                _hasLeftover = false;
                if (id == _firstId || cancelled)
                    ClearFirst();
                return true;
            }

            if (_hasFirst && (id == _firstId || cancelled))
                ClearFirst();
            return false;
        }

        private void End(bool cancelled, uint liftedId)
        {
            Node target = _target!;
            Point centre = Centre(_first, _second);
            _hasLeftover = true;
            _leftoverId = liftedId == _firstId ? _secondId : _firstId;
            _target = null;
            ClearFirst();
            if (_started && target.IsMounted)
                PinchTargets.Raise(target, cancelled ? PinchPhase.Cancelled : PinchPhase.Ended, _scale, _rotation, centre);
        }

        private void ClearFirst()
        {
            _hasFirst = false;
            _firstHit = null;
        }

        /// <summary>The nearest node that holds both fingers' nodes and takes a pinch now.</summary>
        private static Node? FindTarget(Node? first, Node? second)
        {
            if (second is null)
                return null;
            for (Node? node = first; node is not null; node = node.Parent)
            {
                if (node.IsAncestorOrSelf(second) && PinchTargets.Takes(node))
                    return node;
            }

            return null;
        }

        private static float Distance(Point a, Point b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            return MathF.Sqrt((dx * dx) + (dy * dy));
        }

        /// <summary>The direction from one point to another, in radians, clockwise on the screen from the right.</summary>
        private static float Angle(Point from, Point to) => MathF.Atan2(to.Y - from.Y, to.X - from.X);

        private static Point Centre(Point a, Point b) => new((a.X + b.X) / 2, (a.Y + b.Y) / 2);
    }
}
