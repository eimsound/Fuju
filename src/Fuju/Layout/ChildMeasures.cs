namespace Fuju;

/// <summary>
/// The measurements of a container that gives some of its children a size only the others decide (a grid's Auto tracks, a
/// wrapping container's lines): each child's own size, and the size it took once one axis was settled. A child that has
/// not changed since is not measured again for them, so that a layout in which one child changed measures the others once
/// at most, and one that needs no new size measures none.
/// </summary>
internal sealed class ChildMeasures
{
    private struct Entry
    {
        public Node? Node;

        // The child's own size and the constraints it was measured under, then those of the axis settled first.
        public Constraints Natural;
        public Constraints Resized;
        public Size NaturalSize;
        public Size ResizedSize;
        public bool HasNatural;
        public bool HasResized;

        // This pass: what the child must be laid out under in the end, unless Fit gives it another size.
        public Constraints Last;
        public Size Size;
        public bool LastIsResized;
        public bool Settled;
    }

    // Reused across passes; they only grow.
    private Entry[] _entries = [];
    private Entry[] _previous = [];
    private int _count;
    private LayoutDirection _direction;
    private float _scale;

    /// <summary>Starts a pass, keeping the measurements of the children that have not changed since the last one.</summary>
    public void Begin(LayoutChildren children)
    {
        (_entries, _previous) = (_previous, _entries);
        int known = _direction == children.Direction && _scale == children.Grid.Scale ? _count : 0;
        int count = children.Count;
        if (_entries.Length < count)
            _entries = new Entry[Math.Max(count, _entries.Length * 2)];

        int next = 0; // Where the last child known was, plus one: children keep their order when others come and go.
        for (int i = 0; i < count; i++)
        {
            Node node = children[i].Node;
            ref Entry entry = ref _entries[i];
            entry = default;
            entry.Node = node;
            if (!node.HasCurrentLayout)
                continue; // New or changed: nothing measured before holds.
            int at = Find(node, next, known);
            if (at < 0)
                at = Find(node, 0, Math.Min(next, known));
            if (at < 0)
                continue;
            next = at + 1;
            ref Entry before = ref _previous[at];
            entry.Natural = before.Natural;
            entry.NaturalSize = before.NaturalSize;
            entry.HasNatural = before.HasNatural;
            entry.Resized = before.Resized;
            entry.ResizedSize = before.ResizedSize;
            entry.HasResized = before.HasResized;
        }

        Array.Clear(_previous, 0, _count); // Holds no node that has left.
        _count = count;
        _direction = children.Direction;
        _scale = children.Grid.Scale;
    }

    private int Find(Node node, int from, int to)
    {
        for (int i = from; i < to; i++)
        {
            if (ReferenceEquals(_previous[i].Node, node))
                return i;
        }

        return -1;
    }

    /// <summary>The child's size as of the last measurement of this pass.</summary>
    public Size SizeOf(int index) => _entries[index].Size;

    /// <summary>The constraints of the last measurement of this pass.</summary>
    public Constraints ConstraintsOf(int index) => _entries[index].Last;

    /// <summary>Measures a child for its own size.</summary>
    public Size Measure(LayoutChild child, int index, in Constraints constraints)
    {
        ref Entry entry = ref _entries[index];
        if (!entry.HasNatural || entry.Natural != constraints)
        {
            entry.NaturalSize = child.Measure(constraints);
            entry.Natural = constraints;
            entry.HasNatural = true;
            entry.Settled = true;
        }

        entry.Last = constraints;
        return entry.Size = entry.NaturalSize;
    }

    /// <summary>Measures a child again with one axis settled, for the size it takes along the other.</summary>
    public Size Resize(LayoutChild child, int index, in Constraints constraints)
    {
        ref Entry entry = ref _entries[index];
        if (!entry.HasResized || entry.Resized != constraints)
        {
            entry.ResizedSize = child.MeasureAgain(constraints);
            entry.Resized = constraints;
            entry.HasResized = true;
            entry.Settled = true;
        }
        else
        {
            entry.Settled = false;
        }

        entry.Last = constraints;
        entry.LastIsResized = true;
        return entry.Size = entry.ResizedSize;
    }

    /// <summary>Lays a child out under its last constraints, where its size was known without it.</summary>
    public void Settle(LayoutChild child, int index)
    {
        ref Entry entry = ref _entries[index];
        if (entry.Settled)
            return;
        entry.Settled = true;
        entry.Size = entry.LastIsResized ? child.MeasureAgain(entry.Last) : child.Measure(entry.Last);
    }

    /// <summary>Gives a child its final size.</summary>
    public void Fit(LayoutChild child, int index, in Constraints constraints)
    {
        ref Entry entry = ref _entries[index];
        entry.Settled = true;
        entry.Size = child.MeasureAgain(constraints);
    }

    /// <summary>
    /// Whether a child is given an extent it stretches to: not one with a size of its own there or an aspect ratio, which
    /// it keeps (as CSS does for the default alignment), nor one that draws nothing but itself and has the extent already.
    /// A container is laid out in it even then, because its own children may stretch to an extent that is settled.
    /// </summary>
    public bool Stretches(int index, bool horizontal, float extent)
    {
        Node node = _entries[index].Node!;
        if (!float.IsNaN(horizontal ? node.FixedWidth : node.FixedHeight) || node.FixedAspectRatio > 0)
            return false;
        Size size = _entries[index].Size;
        return node.Children.Length > 0 || (horizontal ? size.Width : size.Height) != extent;
    }
}
