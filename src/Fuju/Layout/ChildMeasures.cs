namespace Fuju;

/// <summary>
/// The measurements of a container that gives some of its children a size only the others decide (a grid's Auto tracks, a
/// wrapping container's lines). Such a container measures a child several times: for its own size, for the size it takes
/// once one axis is settled, and in its final size.
/// </summary>
/// <remarks>
/// Two things keep the cost from multiplying with every container of this kind nested in another. The size a child
/// had under each constraints is kept while the child does not change, so asking again measures nothing, nor does offering
/// it less than before where it had left room; and a child
/// measured only for its size (<see cref="LayoutPass.IsSizing"/>) leaves out the final sizes of its own children. The
/// different constraints one level passes to the next are few and do not grow with the depth, because they are made
/// from the same few extents: what the container was offered, and what its tracks or lines came to.
/// </remarks>
internal sealed class ChildMeasures
{
    // Ours: a container is asked about up to three pairs of largest extents (offered, the settled width, both settled),
    // each asked of a child for its own size and at its settled width; two more for what changed since the last pass.
    private const int MostSizes = 8;

    private struct Entry
    {
        public Node? Node;
        public byte Sizes; // How many of the child's places in _sizes are taken.
        public byte Next; // The place the next size takes once all are.

        // This pass: what the child is laid out under in the end, unless Fit gives it another size.
        public Constraints Last;
        public Size Size;
        public bool IsMeasured;
        public bool IsSettled;
    }

    private struct SizeUnder
    {
        public Constraints Constraints;
        public Size Size;
        public uint Run; // The layout it was last asked for in.

        /// <summary>
        /// Whether the size also holds under constraints that offer less: the child took less than it was offered, and
        /// that still fits. A child that fills what it is offered took all of it, so its size is not used again; nor is
        /// one an unbounded extent gave, which such a child does not fill.
        /// </summary>
        public readonly bool HoldsUnder(in Constraints less) =>
            Holds(Constraints.MinWidth, Constraints.MaxWidth, less.MinWidth, less.MaxWidth, Size.Width) &&
            Holds(Constraints.MinHeight, Constraints.MaxHeight, less.MinHeight, less.MaxHeight, Size.Height);

        private static bool Holds(float min, float max, float newMin, float newMax, float size) =>
            min == newMin && (max == newMax || (float.IsFinite(max) && size < max && size <= newMax && newMax < max));
    }

    // Reused across passes; they only grow. Child i's sizes start at i * _sizesPerChild.
    private Entry[] _entries = [];
    private SizeUnder[] _sizes = [];
    private int _sizesPerChild = 2;
    private Entry[] _previousEntries = [];
    private SizeUnder[] _previousSizes = [];
    private int _count;
    private LayoutDirection _direction;
    private float _scale;
    private LayoutPass _pass = null!;

    /// <summary>Starts a layout, keeping the sizes of the children that have not changed since the last one.</summary>
    public void Begin(LayoutChildren children)
    {
        _pass = children.Pass;
        int count = children.Count;
        bool comparable = _direction == children.Direction && _scale == children.Grid.Scale;
        _direction = children.Direction;
        _scale = children.Grid.Scale;

        bool same = count == _count;
        for (int i = 0; same && i < count; i++)
            same = ReferenceEquals(_entries[i].Node, children[i].Node);
        if (!same)
            Rearrange(children);

        for (int i = 0; i < count; i++)
        {
            ref Entry entry = ref _entries[i];
            if (!comparable || !entry.Node!.HasCurrentLayout)
                entry.Sizes = entry.Next = 0; // New or changed: nothing measured before holds.
            entry.IsMeasured = entry.IsSettled = false;
        }
    }

    /// <summary>Moves what is known about each child to its new index.</summary>
    private void Rearrange(LayoutChildren children)
    {
        int count = children.Count;
        int known = _count;
        (_entries, _previousEntries) = (_previousEntries, _entries);
        (_sizes, _previousSizes) = (_previousSizes, _sizes);
        if (_entries.Length < count)
            _entries = new Entry[Math.Max(count, _entries.Length * 2)];
        if (_sizes.Length < count * _sizesPerChild)
            _sizes = new SizeUnder[Math.Max(count * _sizesPerChild, _sizes.Length * 2)];

        int next = 0; // Where the last child known was, plus one: children keep their order when others come and go.
        for (int i = 0; i < count; i++)
        {
            Node node = children[i].Node;
            ref Entry entry = ref _entries[i];
            entry = default;
            entry.Node = node;
            if (!node.HasCurrentLayout)
                continue;
            int at = Find(node, next, known);
            if (at < 0)
                at = Find(node, 0, Math.Min(next, known));
            if (at < 0)
                continue;
            next = at + 1;
            entry.Sizes = _previousEntries[at].Sizes;
            entry.Next = _previousEntries[at].Next;
            _previousSizes.AsSpan(at * _sizesPerChild, entry.Sizes).CopyTo(_sizes.AsSpan(i * _sizesPerChild));
        }

        Array.Clear(_previousEntries, 0, known); // Holds no node that has left.
        _count = count;
    }

    private int Find(Node node, int from, int to)
    {
        for (int i = from; i < to; i++)
        {
            if (ReferenceEquals(_previousEntries[i].Node, node))
                return i;
        }

        return -1;
    }

    /// <summary>The child's size as of the last measurement of this layout.</summary>
    public Size SizeOf(int index) => _entries[index].Size;

    /// <summary>The constraints of the last measurement of this layout.</summary>
    public Constraints ConstraintsOf(int index) => _entries[index].Last;

    /// <summary>The child's size under constraints, known or measured.</summary>
    /// <param name="child">The child.</param>
    /// <param name="index">Its index.</param>
    /// <param name="constraints">The constraints.</param>
    /// <param name="isLast">Whether the child keeps this size: it is then laid out at once, if its container is.</param>
    public Size Measure(LayoutChild child, int index, in Constraints constraints, bool isLast)
    {
        ref Entry entry = ref _entries[index];
        entry.Last = constraints;
        if (isLast && !_pass.IsSizing)
        {
            entry.IsSettled = true;
            return entry.Size = MeasureNode(child.Node, ref entry, constraints);
        }

        entry.IsSettled = false;
        Span<SizeUnder> known = _sizes.AsSpan(index * _sizesPerChild, entry.Sizes);
        for (int i = 0; i < known.Length; i++)
        {
            if (known[i].Constraints != constraints)
                continue;
            known[i].Run = _pass.RunId;
            return entry.Size = known[i].Size;
        }

        // Only a size asked for in this layout: which of the offers a child is asked first must not depend on the past.
        for (int i = 0; i < known.Length; i++)
        {
            if (known[i].Run == _pass.RunId && known[i].HoldsUnder(constraints))
                return entry.Size = known[i].Size;
        }

        bool sizing = _pass.IsSizing;
        bool unsettled = _pass.LeavesUnsettled;
        _pass.IsSizing = true;
        entry.Size = MeasureNode(child.Node, ref entry, constraints);
        _pass.IsSizing = sizing;
        _pass.LeavesUnsettled = unsettled; // The child keeps that itself; Finish passes it on.
        Remember(index, ref entry, constraints);
        return entry.Size;
    }

    /// <summary>Lays a child out in the size it was last measured to, after which its first line can be read.</summary>
    public void Settle(LayoutChild child, int index)
    {
        ref Entry entry = ref _entries[index];
        if (entry.IsSettled)
            return;
        bool sizing = _pass.IsSizing;
        _pass.IsSizing = false;
        entry.Size = MeasureNode(child.Node, ref entry, entry.Last);
        _pass.IsSizing = sizing;
        entry.IsSettled = true;
    }

    /// <summary>Ends a child's layout in the size it was last measured to.</summary>
    public void Finish(LayoutChild child, int index)
    {
        if (!_entries[index].IsSettled)
            Fit(child, index, _entries[index].Last);
    }

    /// <summary>
    /// Ends a child's layout in a final size. While the container itself is only being sized this is left out: its size does
    /// not depend on it, and the container is laid out again.
    /// </summary>
    public void Fit(LayoutChild child, int index, in Constraints constraints)
    {
        if (_pass.IsSizing)
        {
            _pass.LeavesUnsettled |= !child.Node.IsLaidOutUnder(constraints);
            return;
        }

        ref Entry entry = ref _entries[index];
        entry.IsSettled = true;
        entry.Size = MeasureNode(child.Node, ref entry, constraints);
    }

    /// <summary>
    /// Whether a child can be given an extent it stretches to: not one with a size of its own there or an aspect ratio,
    /// which it keeps (as CSS does for the default alignment).
    /// </summary>
    public static bool CanStretch(Node node, bool horizontal) =>
        float.IsNaN(horizontal ? node.FixedWidth : node.FixedHeight) && !(node.FixedAspectRatio > 0);

    /// <summary>
    /// Whether a child that stretches must be measured in an extent: not one that draws nothing but itself and has the
    /// extent already. A container is laid out in it even then, because its own children may stretch to an extent that is
    /// settled.
    /// </summary>
    public bool Stretches(int index, bool horizontal, float extent)
    {
        Node node = _entries[index].Node!;
        if (!CanStretch(node, horizontal))
            return false;
        Size size = _entries[index].Size;
        return node.Children.Length > 0 || (horizontal ? size.Width : size.Height) != extent;
    }

    private Size MeasureNode(Node node, ref Entry entry, in Constraints constraints)
    {
        if (entry.IsMeasured)
            _pass.AllowRemeasure();
        entry.IsMeasured = true;
        bool again = _pass.IsMeasuringAgain;
        _pass.IsMeasuringAgain = again || entry.Sizes > 0;
        Size size = node.Measure(_pass, constraints);
        _pass.IsMeasuringAgain = again;
        return size;
    }

    private void Remember(int index, ref Entry entry, in Constraints constraints)
    {
        if (entry.Sizes == _sizesPerChild && _sizesPerChild < MostSizes)
            Widen();
        int at = entry.Sizes < _sizesPerChild ? entry.Sizes++ : entry.Next++;
        if (entry.Next == _sizesPerChild)
            entry.Next = 0;
        _sizes[(index * _sizesPerChild) + at] = new SizeUnder { Constraints = constraints, Size = entry.Size, Run = _pass.RunId };
    }

    /// <summary>Makes room for twice as many sizes per child, once a container nested in another needs them.</summary>
    private void Widen()
    {
        int wider = _sizesPerChild * 2;
        var sizes = new SizeUnder[Math.Max(_entries.Length, _count) * wider];
        for (int i = 0; i < _count; i++)
            _sizes.AsSpan(i * _sizesPerChild, _entries[i].Sizes).CopyTo(sizes.AsSpan(i * wider));
        _sizes = sizes;
        _previousSizes = [];
        _sizesPerChild = wider;
    }
}
