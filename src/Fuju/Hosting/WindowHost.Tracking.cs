using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

/// <summary>What follows the pointer during a press (a slider's thumb, <c>.Draggable</c>), called as every handler is.</summary>
public sealed partial class WindowHost
{
    private void TrackerPressed(IPointerTracker tracker, Node owner, in PointerEvent pointerEvent)
    {
        Handlers.Entered entered = Handlers.Enter(owner);
        try
        {
            tracker.PointerPressed(pointerEvent);
        }
        finally
        {
            Handlers.Exit(entered);
        }
    }

    /// <summary>What follows the pointer during the current press, and its node; null when nothing does.</summary>
    internal IPointerTracker? PressTracker(out Node? owner)
    {
        owner = _trackerNode;
        return owner is null ? null : _tracker;
    }

    /// <summary>
    /// Gives the current press to a tracker around the press's own that took the finger's drag (a pull to refresh around a
    /// list whose item swipes across it): the press's tracker is cancelled, the pressed node is pressed no more and will
    /// not be clicked or focused, and <paramref name="tracker"/> is pressed where the finger landed, at
    /// <paramref name="start"/>, and follows it from there.
    /// </summary>
    internal void HandPressTo(Node owner, IPointerTracker tracker, Point start)
    {
        if (_captured is null || !TouchScroll.Pans((PointerType)_capturedPointerType))
            return;
        _touchFocusPending = false;
        _touchFocusTarget = null;
        ContextRouting.Installed?.CancelHold(this);
        UpdatePressed(null);
        CancelTracker();
        _captured = owner;
        _tracker = tracker;
        _trackerNode = owner;
        var press = new PointerEvent(PointerEventKind.Down, start, PointerButton.Primary)
        {
            PointerType = (PointerType)_capturedPointerType,
            PointerId = _capturedPointerId,
            Modifiers = _pressModifiers,
            ClickCount = _pressClickCount,
        };
        TrackerPressed(tracker, owner, press);
    }

    /// <summary>Runs <paramref name="action"/> as a handler of <paramref name="owner"/> is run, in its scope and window.</summary>
    internal void RunAsHandler(Node owner, Action action)
    {
        Handlers.Entered entered = Handlers.Enter(owner);
        try
        {
            action();
        }
        finally
        {
            Handlers.Exit(entered);
        }
    }

    private void TrackerMoved(Point position)
    {
        if (_tracker is not { } tracker || _trackerNode is not { } owner)
            return;
        Handlers.Entered entered = Handlers.Enter(owner);
        try
        {
            tracker.PointerMoved(position);
        }
        finally
        {
            Handlers.Exit(entered);
        }
    }

    private static bool TrackerReleased(IPointerTracker tracker, Node owner, Point position)
    {
        Handlers.Entered entered = Handlers.Enter(owner);
        try
        {
            return tracker.PointerReleased(position);
        }
        finally
        {
            Handlers.Exit(entered);
        }
    }
}
