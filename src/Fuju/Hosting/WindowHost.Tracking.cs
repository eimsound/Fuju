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
