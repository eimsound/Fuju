using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Theming;

namespace Fuju;

public static partial class UI
{
    /// <summary>
    /// Lets what is dragged over a container be dropped between its children: a board's column of cards, a wall of photos,
    /// or a list that takes items from another one. A line marks the place, as in a list view that reorders, and what
    /// scrolls around it (or the list itself) does so while the drag is held near an end.
    /// </summary>
    /// <param name="content">
    /// The container: a column, a row, a wrap or a grid, or a <c>List</c> or <c>ListView</c>, whose items count as its
    /// children, those that are not on screen too.
    /// </param>
    /// <param name="format">The format a drag must offer to be dropped here (<see cref="DragContent.Add(DataFormat, Func{object}, Func{object, byte[]}?)"/>).</param>
    /// <param name="drop">Called on a drop, with the place; the application puts the items there in its state.</param>
    /// <param name="canDrop">Whether a drop is allowed at a place; everywhere if not given.</param>
    /// <param name="effects">What a drop here can do with the data.</param>
    /// <remarks>
    /// The children start their drags themselves, with <c>.DragSource(...)</c> or a list's <c>.DragItems(...)</c>. The line is
    /// drawn by <see cref="ListPresenter.PaintInsertionLine"/>. A drag another target inside takes is that target's.
    /// Accessibility: dragging has no equivalent for the keyboard here; give the items commands that move them as well.
    /// </remarks>
    public static DropBetweenNode DropBetween(Node content, DataFormat format, Action<DropBetweenEventArgs> drop,
        Func<DropBetweenEventArgs, bool>? canDrop = null, DragEffects effects = DragEffects.Move)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(drop);
        return new DropBetweenNode(content, format, drop, canDrop, effects);
    }
}

/// <summary>A drop between the children of a container; see <see cref="UI.DropBetween"/>.</summary>
public sealed class DropBetweenEventArgs
{
    internal DropBetweenEventArgs(DropEventArgs drop, int index)
    {
        Drop = drop;
        Index = index;
    }

    /// <summary>The drag: its data, whose contents can be read once it is dropped, and what the drop does.</summary>
    public DropEventArgs Drop { get; }

    /// <summary>
    /// The number of visible children before the place, from 0 to all of them. One that is dragged within its own container
    /// still counts: taking it out first moves every later place down by one.
    /// </summary>
    public int Index { get; }
}

/// <summary>A container that takes drops between its children; see <see cref="UI.DropBetween"/>.</summary>
public sealed class DropBetweenNode : Layout
{
    private const float LineThickness = 2; // Ours: as a list view's insertion line.

    private readonly Node _content;
    private readonly Action<DropBetweenEventArgs> _drop;
    private readonly Func<DropBetweenEventArgs, bool>? _canDrop;
    private readonly List<(int Index, Rect Bounds)> _places = [];
    private DragScroller? _down;   // What scrolls along each axis, found when a drag comes in.
    private DragScroller? _across;
    private DropEventArgs? _over;
    private Rect _line;
    private Orientation _flow;

    internal DropBetweenNode(Node content, DataFormat format, Action<DropBetweenEventArgs> drop, Func<DropBetweenEventArgs, bool>? canDrop, DragEffects effects)
    {
        _content = content;
        _drop = drop;
        _canDrop = canDrop;
        AddChild(content);
        this.DropTarget(effects, format).OnDragEnter(OnEnter).OnDragOver(OnOver).OnDragLeave(Stop).OnDrop(OnDropped);
    }

    /// <summary>The insertion line shown now, in the node's coordinates; empty without one.</summary>
    internal Rect Line => _line;

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (children.Count == 0)
            return constraints.Constrain(default);
        Size size = children[0].Measure(constraints);
        children[0].Place(0, 0);
        return constraints.Constrain(size);
    }

    /// <inheritdoc/>
    protected internal override void PaintChildren(PaintContext context)
    {
        base.PaintChildren(context);
        if (_line != default)
            AppTheme.Design.Lists.PaintInsertionLine(context, Host!.PaintEnvironment.Theme, _line, _flow, IsRightToLeft);
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        Stop();
        base.OnUnmount();
    }

    private void OnEnter(DropEventArgs e)
    {
        _down = _across = null;
        Node? innermost = _content is ListViewNode view ? view.Body : _content;
        for (Node? node = innermost; node is not null; node = node.Parent)
        {
            if (node is not Scroller scroller)
                continue;
            if ((scroller.Axes & ScrollAxes.Vertical) != 0)
                _down ??= new DragScroller(scroller, vertical: true) { Scrolled = Refresh };
            if ((scroller.Axes & ScrollAxes.Horizontal) != 0)
                _across ??= new DragScroller(scroller, vertical: false) { Scrolled = Refresh };
        }

        Follow(e); // Refused at this place, the container is still the target: another place in it may do.
    }

    private void OnOver(DropEventArgs e)
    {
        if (!Follow(e))
            e.Effect = DragEffects.None;
    }

    private bool Follow(DropEventArgs e)
    {
        _over = e;
        _down?.TrackWindow(e.Position);
        _across?.TrackWindow(e.Position);
        return Mark(e);
    }

    /// <summary>The pointer rests while the children move under it.</summary>
    private void Refresh()
    {
        if (_over is { } over)
            Mark(over);
    }

    private bool Mark(DropEventArgs e)
    {
        int index = Find(PointFromWindow(e.Position), out Rect line, out Orientation flow);
        bool allowed = _canDrop is null || _canDrop(new DropBetweenEventArgs(e, index));
        Show(allowed ? line : default, flow);
        return allowed;
    }

    private void OnDropped(DropEventArgs e)
    {
        Stop();
        var args = new DropBetweenEventArgs(e, Find(PointFromWindow(e.Position), out _, out _));
        if (_canDrop is null || _canDrop(args))
            _drop(args);
        else
            e.Effect = DragEffects.None;
    }

    private void Stop()
    {
        _over = null;
        _down?.Stop();
        _across?.Stop();
        Show(default, _flow);
    }

    private void Show(in Rect line, Orientation flow)
    {
        if (_line == line && _flow == flow)
            return;
        _line = line;
        _flow = flow;
        InvalidatePaint();
    }

    /// <summary>The place nearest to a point, and the line that marks it.</summary>
    private int Find(Point at, out Rect line, out Orientation flow)
    {
        line = default;
        flow = Orientation.Vertical;
        Collect();
        if (_places.Count == 0)
            return 0;

        // Children beside one another flow across, on one line or on several.
        for (int i = 1; i < _places.Count && flow == Orientation.Vertical; i++)
        {
            if (Beside(_places[i - 1].Bounds, _places[i].Bounds))
                flow = Orientation.Horizontal;
        }

        bool vertical = flow == Orientation.Vertical;
        int nearest = Nearest(at, vertical);
        (int index, Rect item) = _places[nearest];
        bool rtl = !vertical && IsRightToLeft;
        bool towardsEnd = vertical ? at.Y > item.Y + (item.Height / 2) : at.X > item.X + (item.Width / 2);
        bool after = towardsEnd != rtl;

        // In the middle of the gap to the neighbour on that side, or at the child's own edge.
        float edge = vertical ? (towardsEnd ? item.Bottom : item.Y) : towardsEnd ? item.Right : item.X;
        int beyond = after ? nearest + 1 : nearest - 1;
        if ((uint)beyond < (uint)_places.Count && (vertical || Beside(item, _places[beyond].Bounds)))
        {
            Rect other = _places[beyond].Bounds;
            edge = (edge + (vertical ? (towardsEnd ? other.Y : other.Bottom) : towardsEnd ? other.X : other.Right)) / 2;
        }

        float place = Math.Clamp(edge - (LineThickness / 2), 0, MathF.Max(0, (vertical ? Size.Height : Size.Width) - LineThickness));
        line = vertical ? new Rect(item.X, place, item.Width, LineThickness) : new Rect(place, item.Y, LineThickness, item.Height);
        return after ? index + 1 : index;
    }

    /// <summary>The child nearest to a point: along a column, or on the nearest line of a row or a wrap.</summary>
    private int Nearest(Point at, bool vertical)
    {
        int nearest = 0;
        (float Line, float Along) best = (float.PositiveInfinity, float.PositiveInfinity);
        for (int start = 0, end; start < _places.Count; start = end)
        {
            (float top, float bottom) = (_places[start].Bounds.Y, _places[start].Bounds.Bottom);
            for (end = start + 1; !vertical && end < _places.Count && Beside(_places[end - 1].Bounds, _places[end].Bounds); end++)
                (top, bottom) = (MathF.Min(top, _places[end].Bounds.Y), MathF.Max(bottom, _places[end].Bounds.Bottom));
            float across = Beyond(at.Y, top, bottom);
            for (int i = start; i < end; i++)
            {
                Rect bounds = _places[i].Bounds;
                (float, float) distance = (across, Beyond(at.X, bounds.X, bounds.Right));
                if (distance.CompareTo(best) >= 0)
                    continue;
                best = distance;
                nearest = i;
            }
        }

        return nearest;
    }

    private static float Beyond(float at, float start, float end) => MathF.Max(0, MathF.Max(start - at, at - end));

    /// <summary>Whether one lies beside the other, on the same line of a row or a wrap.</summary>
    private static bool Beside(in Rect a, in Rect b) =>
        MathF.Min(a.Bottom, b.Bottom) - MathF.Max(a.Y, b.Y) > MathF.Min(a.Height, b.Height) / 2;

    private void Collect()
    {
        _places.Clear();
        ListNode? list = _content as ListNode ?? (_content as ListViewNode)?.Body;
        if (list is null)
        {
            int index = 0;
            Collect(_content, ref index);
            return;
        }

        foreach ((int at, Node node) in list.Materialized)
        {
            if (node.IsVisible)
                _places.Add((at, BoundsOf(node)));
        }
    }

    private void Collect(Node parent, ref int index)
    {
        foreach (Node child in parent.Children)
        {
            if (!child.IsVisible || child.IsExiting)
                continue;
            if (child.IsFragment)
                Collect(child, ref index);
            else
                _places.Add((index++, BoundsOf(child)));
        }
    }

    private Rect BoundsOf(Node node)
    {
        Rect window = node.BoundsInWindow;
        Point start = PointFromWindow(new Point(window.X, window.Y));
        return new Rect(start.X, start.Y, window.Width, window.Height);
    }
}
