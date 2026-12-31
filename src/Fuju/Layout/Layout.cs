namespace Fuju;

/// <summary>
/// The base class of containers. A container decides how its children are sized and placed by
/// implementing <see cref="Arrange"/>.
/// </summary>
/// <remarks>
/// <para>
/// Hidden children are not passed to <see cref="Arrange"/>, and the children of <c>Show</c> and
/// <c>For</c> are passed as if they were the container's own.
/// </para>
/// <para>
/// <b>Direction.</b> <see cref="Arrange"/> works in flow-relative coordinates: the x a child is placed
/// at is its distance from the content's <i>start</i> edge. In left-to-right layout that is the left
/// edge and positions are used as they are; in right-to-left layout the container mirrors every
/// placement afterwards, so a child placed at <c>x</c> ends up with its right edge <c>x</c> from the
/// content's right edge. A container written once is therefore correct in both directions, and
/// painting and hit testing, which use the physical positions, need nothing more.
/// <see cref="LayoutChildren.Direction"/> tells a container which direction applies, for the rare
/// arrangement that is not symmetric.
/// </para>
/// </remarks>
public abstract class Layout : Node
{
    /// <summary>Creates a container.</summary>
    protected Layout()
    {
    }

    /// <summary>
    /// Measures and places the children. Each child must be measured at most once; a Debug build of Fuju
    /// throws if one is measured twice (the published packages are Release builds, which do not check).
    /// </summary>
    /// <param name="children">The children to lay out, in paint order.</param>
    /// <param name="constraints">The constraints for the content, already reduced by the padding.</param>
    /// <returns>The size of the content, without padding. It is clamped to the constraints afterwards.</returns>
    protected abstract Size Arrange(LayoutChildren children, Constraints constraints);

    /// <inheritdoc/>
    protected internal sealed override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        int start = pass.Gather(this, out int count);
        try
        {
            bool rtl = pass.RightToLeft;
            // Rounded up to the grid here, not only by Measure, so that mirroring measures from the edge the node will have.
            Size content = pass.Grid.RoundUp(Arrange(new LayoutChildren(pass, start, count, new Point(padding.Left, padding.Top), rtl), constraints));
            if (rtl)
                pass.Mirror(start, count, padding.Left, constraints.Constrain(content).Width);
            return content;
        }
        finally
        {
            pass.Release(start);
        }
    }
}

/// <summary>The children a container lays out during one call of <c>Arrange</c>.</summary>
public readonly ref struct LayoutChildren
{
    private readonly LayoutPass _pass;
    private readonly int _start;
    private readonly Point _origin;

    internal LayoutChildren(LayoutPass pass, int start, int count, Point origin, bool rightToLeft)
    {
        _pass = pass;
        _start = start;
        Count = count;
        _origin = origin;
        Direction = rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight;
    }

    internal LayoutPass Pass => _pass;

    /// <summary>The number of children.</summary>
    public int Count { get; }

    /// <summary>
    /// The direction the container lays out in. Placements are mirrored for
    /// <see cref="LayoutDirection.RightToLeft"/> after <c>Arrange</c> returns.
    /// </summary>
    public LayoutDirection Direction { get; }

    /// <summary>
    /// The window's device pixel grid, which the children's sizes and positions lie on: <see cref="LayoutChild.Measure"/>
    /// and <see cref="LayoutChild.Place(float, float)"/> round to it. Use it to divide space between children
    /// (<see cref="PixelGrid.Share"/>) so that the parts still add up to the whole.
    /// </summary>
    public PixelGrid Grid => _pass.Grid;

    /// <summary>
    /// Lets the container measure its children once more in this pass, for one that sizes itself to what a child
    /// wants: it measures the child unbounded to learn its natural size, then under the size it settles on. See
    /// <see cref="LayoutPass.AllowRemeasure"/>.
    /// </summary>
    public void AllowRemeasure() => _pass.AllowRemeasure();

    /// <summary>The child at an index.</summary>
    public LayoutChild this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)Count, nameof(index));
            return new LayoutChild(_pass, _pass.ChildAt(_start + index), _origin);
        }
    }
}

/// <summary>One child being laid out by its container.</summary>
public readonly ref struct LayoutChild
{
    private readonly LayoutPass _pass;
    private readonly Point _origin;

    internal LayoutChild(LayoutPass pass, Node node, Point origin)
    {
        _pass = pass;
        Node = node;
        _origin = origin;
    }

    /// <summary>The child node, for reading the properties that concern its parent's layout.</summary>
    public Node Node { get; }

    /// <summary>The child's grow factor.</summary>
    public float Grow => Node.GrowFactor;

    /// <summary>The child's size as of its last measurement.</summary>
    public Size Size => Node.Size;

    /// <summary>
    /// The child's first line of text as of its measurement, from its top edge, or <see cref="TextLine.None"/>: what to
    /// align it by. Read it after <see cref="Measure"/>; the container is then laid out again whenever the line can
    /// have moved (see <see cref="Fuju.Node.FirstLine"/>).
    /// </summary>
    public TextLine FirstLine => Node.FirstLine;

    /// <summary>The child's last line of text, as <see cref="FirstLine"/> gives its first (see <see cref="Fuju.Node.LastLine"/>).</summary>
    public TextLine LastLine => Node.LastLine;

    /// <summary>
    /// Measures the child under constraints, laying out its subtree, and returns its size, which is on the device pixel
    /// grid (<see cref="LayoutChildren.Grid"/>); the constraints are rounded to it first.
    /// </summary>
    public Size Measure(Constraints constraints) => Node.Measure(_pass, constraints);

    /// <summary>
    /// Measures the child to learn the size it takes under some constraints, before <see cref="Measure"/> lays it out
    /// under the ones the container settles on: a container that hugs its content asks for the natural width so. What
    /// scrolls inside the child (a scroll view, a list, a text box) keeps the place it is scrolled to, which the trial's
    /// other width, and so other length of content, could not hold.
    /// </summary>
    /// <remarks>It includes <see cref="LayoutChildren.AllowRemeasure"/>. <see cref="Measure"/> must follow in the same pass.</remarks>
    /// <param name="constraints">The constraints to try.</param>
    /// <returns>The size the child takes under them.</returns>
    public Size MeasureTrial(Constraints constraints)
    {
        List<Action>? places = null;
        Scroller.HoldPlaces(Node, ref places);
        Size size = Node.Measure(_pass, constraints);
        if (places is not null)
        {
            foreach (Action restore in places)
                restore();
        }

        _pass.AllowRemeasure();
        return size;
    }

    /// <summary>
    /// Places the child's start-top corner relative to the content's start-top corner: <paramref name="x"/>
    /// is the distance from the start edge (see <see cref="Layout"/> on direction). The position is rounded to the
    /// nearest device pixel (<see cref="LayoutChildren.Grid"/>).
    /// </summary>
    public void Place(float x, float y) => Node.SetPosition(new Point(_origin.X + x, _origin.Y + y));

    /// <inheritdoc cref="Place(float, float)"/>
    public void Place(Point position) => Place(position.X, position.Y);
}
