namespace Fuju;

/// <summary>Where a drag is.</summary>
public enum DragPhase : byte
{
    /// <summary>
    /// The drag began: at the press, or once the pointer has moved past the drag's threshold from where it was
    /// pressed.
    /// </summary>
    Started,

    /// <summary>The pointer moved during the drag.</summary>
    Moved,

    /// <summary>The primary button was released: the drag is over.</summary>
    Ended,

    /// <summary>The drag was cancelled: the platform cancelled the press, or the node left the tree.</summary>
    Cancelled,
}

/// <summary>The kinds of pointer a drag starts from: <c>.Draggable(..., pointers: DragPointers.Touch | DragPointers.Pen)</c>.</summary>
[Flags]
public enum DragPointers : byte
{
    /// <summary>A mouse or a trackpad's click.</summary>
    Mouse = 1,

    /// <summary>A finger on a touch screen.</summary>
    Touch = 2,

    /// <summary>A pen or stylus.</summary>
    Pen = 4,

    /// <summary>
    /// A finger held still for the system's long-press time first, as WinUI's list items and tabs are lifted: a finger
    /// that moves at once leaves the scroll views around to pan, and one held still half a second longer asks for the
    /// context menu instead. Without <see cref="Touch"/>.
    /// </summary>
    HeldTouch = 8,

    /// <summary>Any pointer.</summary>
    All = Mouse | Touch | Pen,
}

/// <summary>
/// Which way along its axis a drag starts: <c>.Draggable(..., axis: Orientation.Vertical, direction: DragDirection.Forward)</c>.
/// Physical, as a drag's positions are: x grows to the right in either layout direction.
/// </summary>
public enum DragDirection : byte
{
    /// <summary>Either way.</summary>
    Both,

    /// <summary>
    /// Right along a horizontal axis, down along a vertical one: a pull to refresh from the top takes only a pull down,
    /// and leaves a push up to the scroll views around.
    /// </summary>
    Forward,

    /// <summary>Left along a horizontal axis, up along a vertical one.</summary>
    Backward,
}

/// <summary>
/// One step of a drag that started on a node with <c>.Draggable(...)</c>. A node reuses one instance for every
/// step, so the object is only valid during the handler call.
/// </summary>
/// <remarks>
/// Positions are in logical pixels and physical: x grows to the right in either layout direction, so a handler that
/// moves something along the start-to-end axis negates x in right-to-left layout.
/// </remarks>
public sealed class DragEventArgs
{
    internal DragEventArgs(Node node)
    {
        Node = node;
    }

    /// <summary>The node being dragged.</summary>
    public Node Node { get; }

    /// <summary>Which step this is.</summary>
    public DragPhase Phase { get; private set; }

    /// <summary>The pointer, relative to the node's top-left corner as of its last layout.</summary>
    public Point Position { get; private set; }

    /// <summary>Where the press started, relative to the node's top-left corner as it was then.</summary>
    public Point StartPosition { get; private set; }

    /// <summary>How far the pointer has moved since the press, in window coordinates (unaffected by the node moving).</summary>
    public Point Total { get; private set; }

    /// <summary>How far the pointer moved since the previous step.</summary>
    public Point Delta { get; private set; }

    /// <summary>The pointer in logical window coordinates.</summary>
    public Point WindowPosition { get; private set; }

    /// <summary>The kind of pointer dragging.</summary>
    public Platform.PointerType PointerType { get; private set; }

    /// <summary>
    /// When the pointer's event happened, on the clock of frame timestamps (<see cref="Animation.AnimationClock.Now"/>),
    /// which a test's window advances: the system's own time for the event where the platform gives it
    /// (<see cref="Platform.PointerEvent.Time"/>), else the moment the window handled it. The time between two steps is how
    /// long the pointer took between them.
    /// </summary>
    public TimeSpan Timestamp { get; private set; }

    /// <summary>
    /// How fast the pointer has been moving, in logical pixels a second along each axis (positive to the right and down),
    /// over its last 150 milliseconds: as a scroll view measures a finger's fling, so a flick here feels like a flick
    /// there. At <see cref="DragPhase.Ended"/>, the speed the pointer left at; zero after it was held still.
    /// </summary>
    public Point Velocity { get; private set; }

    /// <summary>Which press of a series this one is: 2 for that of a double click.</summary>
    internal int ClickCount { get; set; } = 1;

    internal void Set(DragPhase phase, Point window, Point windowStart, Point startLocal, Point previous, Platform.PointerType pointerType,
        long ticks, Point velocity)
    {
        Phase = phase;
        Timestamp = new TimeSpan(ticks);
        Velocity = velocity;
        PointerType = pointerType;
        WindowPosition = window;
        Position = PointerTracking.ToLocal(Node, window);
        StartPosition = startLocal;
        Total = new Point(window.X - windowStart.X, window.Y - windowStart.Y);
        Delta = new Point(window.X - previous.X, window.Y - previous.Y);
    }
}

/// <summary>The drag behaviour: <c>.Draggable(...)</c>.</summary>
internal sealed class DragBehaviour(
    Node node, Action<DragEventArgs> handler, float threshold, Orientation? axis, DragPointers pointers, DragDirection direction = DragDirection.Both)
    : IPointerTracker
{
    private readonly DragEventArgs _args = new(node);
    private readonly Input.PointerVelocity _velocity = new();
    private Point _start;
    private Point _startLocal;
    private Point _last;
    private Platform.PointerType _pointerType;
    private bool _pressed;
    private bool _dragging;
    private bool _heldOnly;     // This finger drags only once held still.
    private bool _strayed;      // The pointer moved as far as a drag needs without starting one: its release is no tap.
    private long _pressedTicks;

    /// <summary>Whether a drag is in progress.</summary>
    public bool IsDragging => _dragging;

    /// <summary>
    /// When positive, the threshold is this multiple of the platform's drag threshold
    /// (<see cref="Platform.IPlatformDragDrop.DragThreshold"/>, Windows' <c>SM_CXDRAG</c>) instead of the fixed one, read
    /// when the press starts: WinUI's mouse drags start at twice it.
    /// </summary>
    public float SystemMultiple { get; init; }

    private float Threshold => SystemMultiple > 0 && node.Host?.Window is Platform.IPlatformDragDrop platform
        ? platform.DragThreshold * SystemMultiple : threshold;

    /// <summary>
    /// How far the pointer moves before the drag decides whether it starts: its threshold, and with an axis, for a finger,
    /// at least the distance after which a scroll view around would pan, so that both decide on the same movement.
    /// </summary>
    private float StartDistance => (axis is not null || _heldOnly) && TouchScroll.Pans(_pointerType)
        ? MathF.Max(Threshold, TouchScroll.SlopOf(node)) : Threshold;

    // Without an axis, a drag that a finger can start claims every touch drag over it; with one, only those along it. A
    // drag for held fingers claims a finger once it has been held. A pen's tip pans as a finger does, and a drag that
    // takes pens claims it the same way.
    bool IPointerTracker.PreventsPan(Platform.PointerType pointer) => axis is null && (pointers & KindOf(pointer)) != 0;

    bool IPointerTracker.ClaimsPan(Platform.PointerType pointer, Point moved) =>
        ((pointers & KindOf(pointer)) != 0 || IsHeld) && IsAlongAxis(moved);

    private static DragPointers KindOf(Platform.PointerType pointer) => pointer switch
    {
        Platform.PointerType.Touch => DragPointers.Touch,
        Platform.PointerType.Pen => DragPointers.Pen,
        _ => DragPointers.Mouse,
    };

    bool IPointerTracker.LiftsOnHold => IsHeld;

    private bool IsHeld =>
        _pressed && _heldOnly && node.Host is { } host &&
        host.InputNow - _pressedTicks >= host.SystemAppearance.LongPressOrDefault * TimeSpan.TicksPerMillisecond;

    private bool IsAlongAxis(Point moved)
    {
        (float along, float across) = axis switch
        {
            Orientation.Horizontal => (moved.X, moved.Y),
            Orientation.Vertical => (moved.Y, moved.X),
            _ => (0f, 0f),
        };
        if (axis is null)
            return true;
        return MathF.Abs(along) > MathF.Abs(across) && IsInDirection(along);
    }

    private bool IsInDirection(float along) => direction switch
    {
        DragDirection.Forward => along > 0,
        DragDirection.Backward => along < 0,
        _ => true,
    };

    /// <summary>
    /// Whether a pointer that moved this far, and that nothing around took, drags: it goes along the axis, or it began
    /// across and has since gone a finger's slop along it. Flutter's HorizontalDragGestureRecognizer and Compose's
    /// horizontal drags count the movement along the axis alone, and never give up for movement across it.
    /// </summary>
    private bool Starts(Point moved)
    {
        if (IsAlongAxis(moved))
            return true;
        float along = axis == Orientation.Horizontal ? moved.X : moved.Y;
        return MathF.Abs(along) >= MathF.Max(Threshold, TouchScroll.SlopOf(node)) && IsInDirection(along);
    }

    private long Now => node.Host?.InputNow ?? 0;

    void IPointerTracker.PointerPressed(Point position) => Press(position, Platform.PointerType.Mouse);

    void IPointerTracker.PointerPressed(in Platform.PointerEvent pointerEvent)
    {
        _args.ClickCount = pointerEvent.ClickCount;
        Press(pointerEvent.Position, pointerEvent.PointerType);
    }

    private void Press(Point position, Platform.PointerType pointerType)
    {
        _dragging = _strayed = false;
        _pointerType = pointerType;
        DragPointers kind = KindOf(pointerType);
        _heldOnly = kind == DragPointers.Touch && (pointers & DragPointers.Touch) == 0 && (pointers & DragPointers.HeldTouch) != 0;
        _pressed = (pointers & kind) != 0 || _heldOnly; // A press from another kind of pointer is not followed: it clicks as usual.
        if (!_pressed)
            return;
        _pressedTicks = Now;
        _velocity.Clear();
        _velocity.Add(_pressedTicks, position);
        _start = _last = position;
        _startLocal = PointerTracking.ToLocal(node, position);

        // A drag that starts at the press starts there, except for a finger or a pen on one with an axis: that one waits
        // to see which way it goes, as a scroll view around may take it.
        if (Threshold <= 0 && (axis is null || !TouchScroll.Pans(pointerType)) && !_heldOnly)
            Begin(position);
    }

    void IPointerTracker.PointerMoved(Point position)
    {
        if (!_pressed)
            return;
        _velocity.Add(Now, position);
        if (!_dragging)
        {
            float dx = position.X - _start.X;
            float dy = position.Y - _start.Y;
            float distance = StartDistance;
            if ((dx * dx) + (dy * dy) < distance * distance || (dx == 0 && dy == 0))
                return;
            if (_heldOnly && !IsHeld)
            {
                _pressed = false; // Moved before it was held: a scroll view around pans, or the finger does nothing.
                return;
            }

            if (!Starts(new Point(dx, dy)))
            {
                _strayed = true; // Not along the axis so far. A scroll view that takes a finger cancels the press itself.
                return;
            }

            Begin(position);
            return;
        }

        Raise(DragPhase.Moved, position);
    }

    bool IPointerTracker.PointerReleased(Point position)
    {
        bool dragged = _dragging;
        if (!dragged && _pressed && !_strayed && TouchScroll.Pans(_pointerType) && Threshold <= 0 && axis is not null)
        {
            // A finger that waited to see its direction and lifted where it landed: the drag a mouse would have made by
            // pressing there (a slider's value jumps to a tap), started and ended at once.
            _pressed = false;
            Begin(_start);
            Raise(DragPhase.Ended, position);
            return false;
        }

        _pressed = false;
        if (dragged)
        {
            _dragging = false;
            Raise(DragPhase.Ended, position);
        }

        // A drag with a threshold or an axis replaces the click; one that starts at the press (a slider) does not
        // suppress a click behaviour of the same node, which then also sees the release.
        return dragged && (Threshold > 0 || axis is not null);
    }

    void IPointerTracker.PointerCancelled()
    {
        bool dragged = _dragging;
        _pressed = _dragging = false;
        if (dragged)
            Raise(DragPhase.Cancelled, _last);
    }

    private void Begin(Point position)
    {
        _dragging = true;
        Raise(DragPhase.Started, position);
    }

    private void Raise(DragPhase phase, Point position)
    {
        long now = Now;
        _velocity.Add(now, position);
        _args.Set(phase, position, _start, _startLocal, _last, _pointerType, now, _velocity.Velocity(now));
        _last = position;
        handler(_args);
    }
}
