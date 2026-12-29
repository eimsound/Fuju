namespace Fuju;

/// <summary>
/// Something that follows the pointer while it holds a primary press that started on its node: a scroll
/// bar's thumb, or the drag behaviour (<c>.Draggable(...)</c>). The window calls it after its own press,
/// hover and focus handling, with positions in logical window coordinates.
/// </summary>
/// <remarks>
/// A node is tracked if it implements the interface itself (the scroll bars) or carries a tracker in its
/// interaction data (the behaviours); the nearest such node at or above the one pressed receives the press.
/// </remarks>
internal interface IPointerTracker
{
    /// <summary>Whether the node follows the pointer now; one that does not is passed over by <see cref="PointerTracking.Find"/>.</summary>
    bool TracksPointer => true;

    /// <summary>
    /// Whether a press on this tracker by a pointer that pans (a finger, or a pen: <see cref="TouchScroll.Pans"/>) claims
    /// every drag of it instead of letting an outer <see cref="Scroller"/> pan.
    /// </summary>
    bool PreventsPan(Platform.PointerType pointer) => false;

    /// <summary>
    /// Whether a finger's or a pen's drag that has moved by <paramref name="moved"/> (in window coordinates) from where it
    /// pressed is this tracker's rather than a <see cref="Scroller"/>'s above it: asked once, when the pointer passes the
    /// touch slop, of a tracker that does not claim every such drag.
    /// </summary>
    bool ClaimsPan(Platform.PointerType pointer, Point moved) => PreventsPan(pointer);

    /// <summary>
    /// Whether a finger held still on this tracker has just made it ready to lift what it presses (a drag source): the
    /// held finger then asks for a context menu only if it stays still longer, as WinUI waits on a draggable element.
    /// </summary>
    bool LiftsOnHold => false;

    /// <summary>The primary button went down over the node.</summary>
    void PointerPressed(Point position);

    /// <summary>
    /// The primary button went down over the node, with the whole event: its click count (for double and triple
    /// clicks) and modifiers. The default passes the position on.
    /// </summary>
    void PointerPressed(in Platform.PointerEvent pointerEvent) => PointerPressed(pointerEvent.Position);

    /// <summary>The pointer moved while the press lasts, wherever it is.</summary>
    void PointerMoved(Point position);

    /// <summary>The primary button was released.</summary>
    /// <returns>
    /// Whether the press became something other than a click (a drag): then the release clicks nothing.
    /// </returns>
    bool PointerReleased(Point position);

    /// <summary>The press was cancelled by the platform or the node left the tree.</summary>
    void PointerCancelled();
}

/// <summary>
/// A control's own press on a node, which a drag source on the same node (<c>.DragSource(...)</c>) leaves in place: a press
/// that does not become a drag is still the control's.
/// </summary>
internal interface IItemPress : IPointerTracker;

/// <summary>Helpers for <see cref="IPointerTracker"/>.</summary>
internal static class PointerTracking
{
    /// <summary>The nearest node at or above <paramref name="hit"/> that tracks the pointer, if any, and its tracker.</summary>
    public static IPointerTracker? Find(Node? hit, out Node? owner)
    {
        for (Node? node = hit; node is not null; node = node.Parent)
        {
            if (node is IPointerTracker { TracksPointer: true } tracker)
            {
                owner = node;
                return tracker;
            }

            if (node.InteractionState?.Tracker is { } attached)
            {
                // A behaviour ignores presses while its node or an ancestor is disabled, as clicks do.
                owner = node;
                return node.IsEffectivelyEnabled ? attached : null;
            }
        }

        owner = null;
        return null;
    }

    /// <summary>
    /// A point in logical window coordinates in a node's own coordinates (relative to its top-left corner, before its
    /// transform), as of the last layout: through the transforms of the node and its ancestors as they are shown, as hit
    /// testing takes it.
    /// </summary>
    public static Point ToLocal(Node node, Point window) => node.PointFromWindow(window);
}
