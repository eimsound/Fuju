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

    internal void Set(DragPhase phase, Point window, Point windowStart, Point startLocal, Point previous)
    {
        Phase = phase;
        WindowPosition = window;
        Position = PointerTracking.ToLocal(Node, window);
        StartPosition = startLocal;
        Total = new Point(window.X - windowStart.X, window.Y - windowStart.Y);
        Delta = new Point(window.X - previous.X, window.Y - previous.Y);
    }
}

/// <summary>The drag behaviour: <c>.Draggable(...)</c>.</summary>
internal sealed class DragBehaviour(Node node, Action<DragEventArgs> handler, float threshold) : IPointerTracker
{
    private readonly DragEventArgs _args = new(node);
    private Point _start;
    private Point _startLocal;
    private Point _last;
    private bool _pressed;
    private bool _dragging;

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

    bool IPointerTracker.PreventsTouchScroll => true;

    void IPointerTracker.PointerPressed(Point position)
    {
        _pressed = true;
        _dragging = false;
        _start = _last = position;
        _startLocal = PointerTracking.ToLocal(node, position);
        if (Threshold <= 0)
            Begin(position);
    }

    void IPointerTracker.PointerMoved(Point position)
    {
        if (!_pressed)
            return;
        if (!_dragging)
        {
            float dx = position.X - _start.X;
            float dy = position.Y - _start.Y;
            if ((dx * dx) + (dy * dy) < Threshold * Threshold)
                return;
            Begin(position);
            return;
        }

        Raise(DragPhase.Moved, position);
    }

    bool IPointerTracker.PointerReleased(Point position)
    {
        bool dragged = _dragging;
        _pressed = false;
        if (dragged)
        {
            _dragging = false;
            Raise(DragPhase.Ended, position);
        }

        // A drag with a threshold replaces the click; one that starts at the press (a slider) does not suppress
        // a click behaviour of the same node, which then also sees the release.
        return dragged && Threshold > 0;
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
        _args.Set(phase, position, _start, _startLocal, _last);
        _last = position;
        handler(_args);
    }
}
