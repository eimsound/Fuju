using Fuju.Typography;

namespace Fuju;

/// <summary>
/// One window's layout, as a node that measures itself sees it (<see cref="Node.MeasureContent"/>): it passes the pass to
/// its children's <see cref="Node.Measure"/> and reads the direction it lays out in and the device pixel grid its results
/// lie on (<see cref="Grid"/>).
/// </summary>
/// <remarks>
/// Internally it holds the pass number used to catch double measurement, the direction inherited by the node being
/// measured and a scratch stack of the children each container is arranging.
/// </remarks>
public sealed class LayoutPass
{
    private static uint s_nextId;

    private Node[] _scratch = new Node[64];
    private int _top;

    private readonly WindowHost? _host;

    internal LayoutPass(ITextSystem textSystem, WindowHost? host)
    {
        TextSystem = textSystem;
        _host = host;
    }

    /// <summary>
    /// The window's device pixel grid, which every size and position this pass produces lies on (see
    /// <see cref="PixelGrid"/>). Inside a <see cref="ViewboxNode"/> it is the same grid, in the scaled content's own
    /// coordinates.
    /// </summary>
    public PixelGrid Grid => new(_host?.Scale ?? 1);

    /// <summary>The current pass number. Every node is measured at most once per number.</summary>
    internal uint Id { get; private set; }

    /// <summary>The number of the layout run in progress: the pass number it started with.</summary>
    internal uint RunId { get; private set; }

    /// <summary>
    /// The text system the window's text is laid out with: its platform's, or in a test the one the test platform was
    /// given. A node that lays text out in <see cref="Node.MeasureContent"/> uses this one, never a global, so that the
    /// text of each window is measured by the system that draws it.
    /// </summary>
    public ITextSystem TextSystem { get; }

    /// <summary>
    /// Whether the node being measured lays out right to left. A node's measurement sets it for its
    /// content and restores the parent's value afterwards.
    /// </summary>
    internal bool RightToLeft;

    /// <summary>Whether the node being measured lays out right to left: start is on the right.</summary>
    public bool IsRightToLeft => RightToLeft;

    /// <summary>
    /// Whether a container is measuring a child again of which it keeps the size under other constraints, such as one it
    /// stretches to a size that came from its children's own (a grid's Auto track, a wrapping container's line). A node
    /// whose size is fixed only now is no relayout boundary: a change inside it can change the size it had then, so it must
    /// reach the container. One that was a boundary under the other constraints too stays one.
    /// </summary>
    internal bool IsMeasuringAgain;

    /// <summary>
    /// Whether a container is measuring a child only for its size, to measure it once more in the end. A container that
    /// gives its children a final size in a second measurement leaves that out then (<see cref="ChildMeasures"/>).
    /// </summary>
    internal bool IsSizing;

    /// <summary>Whether something was left out inside the node being measured, which must then be measured again even under the same constraints.</summary>
    internal bool LeavesUnsettled;

    /// <summary>Lays out a subtree from its root under the given constraints, as one pass.</summary>
    /// <remarks>The root inherits the direction its ancestors (or its window) had at their last layout.</remarks>
    internal void Run(Node root, in Constraints constraints)
    {
        Id = RunId = ++s_nextId;
        _top = 0;
        IsMeasuringAgain = IsSizing = LeavesUnsettled = false;
        RightToLeft = Node.InheritedRightToLeft(root);
        root.Measure(this, constraints);
        _host?.ContentMoved();
    }

    /// <summary>
    /// Lets a container measure its children once more in this pass: the one sanctioned exception to measuring each
    /// child at most once, for a scrolling container whose scroll bars take space from the content
    /// (<see cref="ScrollBarMode.AlwaysBeside"/>) and so learns only from the content's size whether it needs
    /// the space. It measures at most three times, and only while that decision changes.
    /// </summary>
    public void AllowRemeasure() => Id = ++s_nextId;

    /// <summary>
    /// Pushes the visible children of a node onto the scratch stack, flattening fragments
    /// (<c>Show</c>, <c>For</c>) so that their children are laid out as the node's own.
    /// </summary>
    /// <returns>The index of the first pushed child; release it with <see cref="Release"/>.</returns>
    internal int Gather(Node parent, out int count)
    {
        int start = _top;
        Push(parent, parent.Size);
        count = _top - start;
        return start;
    }

    internal Node ChildAt(int index) => _scratch[index];

    internal void Release(int start)
    {
        for (int i = start; i < _top; i++)
            _scratch[i] = null!;
        _top = start;
    }

    /// <summary>
    /// Turns the start-relative horizontal positions of gathered children into physical ones for
    /// right-to-left layout: a child placed <c>x</c> from the start edge of a content box
    /// <paramref name="width"/> wide ends up <c>x</c> from its right edge.
    /// </summary>
    /// <param name="start">The first gathered child.</param>
    /// <param name="count">The number of children.</param>
    /// <param name="originX">The content box's left edge in the container (its physical left padding).</param>
    /// <param name="width">The content box's width.</param>
    internal void Mirror(int start, int count, float originX, float width)
    {
        for (int i = start; i < start + count; i++)
        {
            Node child = _scratch[i];
            Point position = child.Position;
            float flow = position.X - originX;
            child.SetPosition(new Point(originX + width - flow - child.Size.Width, position.Y));
        }
    }

    private void Push(Node parent, Size size)
    {
        ReadOnlySpan<Node> children = parent.Children;
        for (int i = 0; i < children.Length; i++)
        {
            Node child = children[i];
            if (!child.IsVisible)
                continue;
            if (child.IsFragment)
            {
                child.ClearFragmentLayout(size, RightToLeft);
                Push(child, size);
                continue;
            }

            if (_top == _scratch.Length)
                Array.Resize(ref _scratch, _scratch.Length * 2);
            _scratch[_top++] = child;
        }
    }
}
