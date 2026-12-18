namespace Fuju.Input;

/// <summary>What is moving a nested scrolling container.</summary>
public enum NestedScrollSource : byte
{
    /// <summary>A finger or pen is dragging the content.</summary>
    Drag,

    /// <summary>The content is coasting after the pointer lifted.</summary>
    Fling,

    /// <summary>
    /// A mouse wheel or a trackpad moved the content: each delta, or each frame of a wheel notch's glide, once the
    /// content has moved. It is offered to <see cref="NestedScrollConnection.OnPostScroll"/> only, never to
    /// <see cref="NestedScrollConnection.OnPreScroll"/>, and is followed by no fling: a trackpad's momentum arrives as
    /// more deltas.
    /// </summary>
    Wheel,
}

/// <summary>
/// Shares the movement of a finger or pen, and what a wheel or a trackpad leaves, with a scrolling container. Attach with
/// <see cref="InputModifiers.NestedScroll{T}"/> to the scroller or an ancestor.
/// </summary>
/// <remarks>
/// The units are logical window pixels, positive to the right and down as in <see cref="DragEventArgs.Delta"/>,
/// even in right-to-left layout. Velocities are in the same directions, in logical pixels per second.
/// Return the part of the available movement or velocity this connection used. Each axis is limited to
/// the amount and direction offered. Returning zero observes the movement without taking any of it.
/// </remarks>
public abstract class NestedScrollConnection
{
    /// <summary>Before the content moves, from the outermost connection inwards. A collapsing header can move first.</summary>
    public virtual Point OnPreScroll(Point available, NestedScrollSource source) => default;

    /// <summary>
    /// After the content moves, from the innermost connection outwards. A refresh indicator can use
    /// the movement remaining at the top of a list.
    /// </summary>
    /// <param name="consumed">What the content and connections below this one used after the pre-scroll pass.</param>
    /// <param name="available">What they left for this connection and its ancestors.</param>
    /// <param name="source">
    /// Whether the pointer is still down, or the movement is a wheel's or a trackpad's. A wheel's delta reaches the
    /// connections on its container and on the ancestors up to the next container that scrolls along the same axis.
    /// Where the container is at its edge, the whole delta is offered; an event a connection uses any of is its own and
    /// goes no further, as one the container moves by is.
    /// </param>
    public virtual Point OnPostScroll(Point consumed, Point available, NestedScrollSource source) => default;

    /// <summary>On release, from the outside in, even when the velocity is zero. A pull can settle here.</summary>
    public virtual Point OnPreFling(Point available) => default;

    /// <summary>When coasting ends, or at once if it never started, from the inside out.</summary>
    /// <param name="consumed">The velocity spent after the pre-fling pass.</param>
    /// <param name="available">The velocity remaining at the edge, or zero after coming to rest.</param>
    public virtual Point OnPostFling(Point consumed, Point available) => default;

    /// <summary>A drag or fling was interrupted. Restore any transient state without committing a pull.</summary>
    public virtual void OnCancel() { }
}
