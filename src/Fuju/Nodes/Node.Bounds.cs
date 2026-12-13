using Fuju.Graphics;
using Fuju.Styling;

namespace Fuju;

public abstract partial class Node
{
    /// <summary>
    /// The smallest upright rectangle holding the node as it is drawn, in logical pixels of its window's content, as of the
    /// last layout: through its own transform and its ancestors' (<c>.Translate</c>, <c>.Scale</c>, <c>.Rotate</c>,
    /// <c>.Transform</c>), as they are shown, part of the way through a transition. Where to show something beside it. Not
    /// tracked; a node in a popup's content is measured in the popup's own content, and a node in no window has its place
    /// in the tree it is in.
    /// </summary>
    /// <remarks>
    /// A popup anchored to the node (<see cref="PopupOptions.AnchorRect"/>) is placed beside where the node settles
    /// (<see cref="SettledBoundsInWindow"/>).
    /// </remarks>
    public Rect BoundsInWindow => BoundsIn(null);

    /// <summary>
    /// The node's rectangle as in <see cref="BoundsInWindow"/>, through the transforms its and its ancestors' transitions
    /// end at: where it settles. The same as <see cref="BoundsInWindow"/> once nothing around it moves.
    /// </summary>
    public Rect SettledBoundsInWindow => SettledBoundsIn(null);

    /// <summary>
    /// A point in logical pixels of the window's content in the node's own coordinates (from its top-left corner, before
    /// its transform), as of the last layout: through the transforms of the node and its ancestors as they are shown,
    /// as hit testing takes the pointer. Under a turn, a move of the pointer to the right may be a move up in the node.
    /// </summary>
    public Point PointFromWindow(Point window)
    {
        Point p = Parent is { } parent ? parent.PointFromWindow(window) : window;
        return FromParent(p);
    }

    /// <summary>
    /// A point in the node's own coordinates in logical pixels of the window's content, where it is drawn: the inverse of
    /// <see cref="PointFromWindow"/>.
    /// </summary>
    public Point PointToWindow(Point local) => MapTo(null, settled: false).Map(local);

    /// <summary>
    /// The smallest upright rectangle holding the node as it is drawn, in the coordinates of <paramref name="ancestor"/>'s
    /// content (the window's when null): through the transforms of the node and the nodes between them, as they are shown,
    /// and the scales parents apply to their children (a <see cref="ViewboxNode"/>'s, a zoomed scroll view's).
    /// </summary>
    internal Rect BoundsIn(Node? ancestor) => MapTo(ancestor, settled: false).MapBounds(new Rect(0, 0, Size.Width, Size.Height));

    /// <summary>
    /// The node's rectangle as in <see cref="BoundsIn"/>, through the transforms the node's and its ancestors' transitions
    /// end at: where it settles. What a popup is anchored to and what scrolling into view reveals.
    /// </summary>
    internal Rect SettledBoundsIn(Node? ancestor) => MapTo(ancestor, settled: true).MapBounds(new Rect(0, 0, Size.Width, Size.Height));

    /// <summary>
    /// The map from the node's own coordinates to those of <paramref name="ancestor"/>'s content (the window's when null):
    /// what <see cref="ToParent"/> composes, from the node up.
    /// </summary>
    internal AffineTransform MapTo(Node? ancestor, bool settled)
    {
        AffineTransform map = AffineTransform.Identity;
        for (Node? n = this; n is not null && n != ancestor; n = n.Parent)
            map *= n.ToParent(settled);
        return map;
    }

    /// <summary>
    /// The map from the node's own coordinates to its parent's content coordinates: its transform about its origin (as
    /// shown, or where its transitions end when <paramref name="settled"/>), the scale its parent applies to it, and its
    /// position. Hit testing, pointer coordinates, bounds and accessibility all place a node through it.
    /// </summary>
    internal AffineTransform ToParent(bool settled = false)
    {
        float s = ScaleInParent(this);
        var place = new AffineTransform(s, 0, 0, s, Position.X, Position.Y);
        if (StyleDataOrNull is not { } style)
            return place;
        ref readonly ResolvedStyle r = ref settled ? ref style.Target : ref style.Current;
        return r.HasTransform ? r.MapIn(Size, keepZeroScale: true) * place : place;
    }

    /// <summary>
    /// A point in the parent's content coordinates in the node's own: <see cref="ToParent"/> undone. A node its transform
    /// flattens (a scale of zero) has no point of its own under any; the point is taken through a millionth instead.
    /// </summary>
    internal Point FromParent(Point p)
    {
        float s = ScaleInParent(this);
        var local = new Point((p.X - Position.X) / s, (p.Y - Position.Y) / s);
        if (StyleDataOrNull is { Current.HasTransform: true } style &&
            style.Current.MapIn(Size, keepZeroScale: false).TryInvert(out AffineTransform inverse))
        {
            local = inverse.Map(local);
        }

        return local;
    }

    /// <summary>
    /// The uniform scale this node paints and hit-tests <paramref name="child"/> at, around the child's position: one,
    /// except for a container that scales its content.
    /// </summary>
    internal virtual float ScaleOfChild(Node child) => 1f;

    /// <summary>The scale <paramref name="node"/>'s parent applies to it, looking through fragments.</summary>
    internal static float ScaleInParent(Node node)
    {
        for (Node? parent = node.Parent; parent is not null; parent = parent.Parent)
        {
            if (!parent.IsFragment)
                return parent.ScaleOfChild(node);
        }

        return 1f;
    }
}
