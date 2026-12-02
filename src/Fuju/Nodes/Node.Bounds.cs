namespace Fuju;

public abstract partial class Node
{
    /// <summary>
    /// The node's rectangle in logical pixels of its window's content, as of the last layout: where a popup anchored to it
    /// opens (<see cref="PopupOptions.AnchorRect"/>), where to show something beside it. Not tracked, and it does not
    /// include a paint-time transform (<c>.Translate</c>, <c>.Scale</c>); a node in a popup's content is measured in
    /// the popup's own content, and a node in no window has its position in the tree it is in.
    /// </summary>
    public Rect BoundsInWindow
    {
        get
        {
            float x = 0, y = 0;
            for (Node? n = this; n is not null; n = n.Parent)
            {
                x += n.Position.X;
                y += n.Position.Y;
            }

            return new Rect(x, y, Size.Width, Size.Height);
        }
    }
}
