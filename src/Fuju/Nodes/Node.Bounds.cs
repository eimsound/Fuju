namespace Fuju;

public abstract partial class Node
{
    /// <summary>
    /// The node's rectangle in logical pixels of its window's content, as of the last layout: where a popup anchored to it
    /// opens (<see cref="PopupOptions.AnchorRect"/>), where to show something beside it. Not tracked, and it does not
    /// include a paint-time transform (<c>.Translate</c>, <c>.Scale</c>); a node in a popup's content is measured in
    /// the popup's own content, and a node in no window has its position in the tree it is in.
    /// </summary>
    public Rect BoundsInWindow => BoundsIn(null);

    /// <summary>
    /// The node's rectangle in the coordinates of <paramref name="ancestor"/>'s content (the window's when null), through
    /// the scales the parents between them apply to their children: a <see cref="ViewboxNode"/>'s, a zoomed scroll
    /// view's. What scrolling a node into view, pointer coordinates and accessibility bounds all go through.
    /// </summary>
    internal Rect BoundsIn(Node? ancestor)
    {
        float scale = 1f;
        float x = 0, y = 0;
        for (Node? n = this; n is not null && n != ancestor; n = n.Parent)
        {
            float s = ScaleInParent(n);
            x = n.Position.X + (x * s);
            y = n.Position.Y + (y * s);
            scale *= s;
        }

        return new Rect(x, y, Size.Width * scale, Size.Height * scale);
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
