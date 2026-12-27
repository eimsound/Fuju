using Fuju.Input;

namespace Fuju;

// Membership and order, read from the tree: which nodes take part, which area a node is in, and which of two
// positions comes first. Nothing is registered anywhere; every answer walks the parent chain or the children.
public sealed partial class SelectionArea
{
    // Paths from the area's node down to a node: two for comparing, two for walking between the ends.
    private readonly List<Node> _pathA = [];
    private readonly List<Node> _pathB = [];
    private readonly List<Node> _from = [];
    private readonly List<Node> _to = [];

    // Scratch space only. MakePosition drops the list references once it has the nested keys.
    private readonly List<(ListNode List, int Index, int Slot)> _frames = [];

    /// <summary>Whether a node holds selectable content: text, or a node with a participant attached.</summary>
    internal static bool IsParticipant(Node node) => node is TextNode || node.SelectionMarker is NodeSelection { Participant: not null };

    /// <summary>
    /// Whether a node is a unit of an item's content: a participant, or a lazy list, whose items hold positions of
    /// their own.
    /// </summary>
    private static bool IsUnit(Node node) => IsParticipant(node) || node is ListNode;

    /// <summary>The participant attached to a node, if any.</summary>
    internal static ISelectionParticipant? ParticipantOf(Node node) => (node.SelectionMarker as NodeSelection)?.Participant;

    /// <summary>
    /// Whether a node is a control that takes presses, whose text is not selected: a button, a link, a check box, a
    /// menu item, a tab, a row with a click handler (anything clickable), anything dragged or following the pointer
    /// (a slider, a scroll bar), or a text box (its header and help text too).
    /// </summary>
    internal static bool TakesPresses(Node node) =>
        node is ITextInputTarget || node is IPointerTracker { TracksPointer: true } ||
        (node.InteractionState is { } interaction && (interaction.Click is not null || interaction.Tracker is { } tracker && tracker is not SelectionArea));

    /// <summary>
    /// Whether an area does not look into a node: hidden or leaving, excluded (<c>.SelectionArea(false)</c>), an area of
    /// its own, a control that takes presses, a list whose rows are such controls (a table's, a tree's), or an inline
    /// object, which is one character of its text.
    /// </summary>
    internal static bool IsBlocked(Node node) =>
        !node.IsVisible || node.IsExiting || node is InlineObjectNode ||
        node.SelectionMarker is NodeSelection { Excluded: true } or NodeSelection { Area.Joins: false } ||
        node is ListNode { ItemsTakePresses: true } ||
        TakesPresses(node);

    /// <summary>
    /// The area a node is in: the nearest area at or above it, stopping at an excluded subtree, a control that takes
    /// presses or a list of such controls. A joining area (<c>.Selectable()</c>, <c>SelectionAreaMode.Joined</c>) makes
    /// way for an area around it: the outermost of the joining areas is the area when none that stands alone is above.
    /// </summary>
    internal static SelectionArea? FindArea(Node node)
    {
        SelectionArea? joining = null;
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (n.SelectionMarker is NodeSelection marker)
            {
                if (marker.Excluded)
                    return joining;
                if (marker.Area is { } area)
                {
                    if (!area._joins)
                        return area;
                    joining = area;
                }
            }

            if (n != node && (TakesPresses(n) || n is ListNode { ItemsTakePresses: true } || n is InlineObjectNode))
                return joining;
        }

        return joining;
    }

    /// <summary>The number of positions after the first in a participant.</summary>
    internal static int LengthOf(Node participant) =>
        participant is TextNode text ? text.TextLength : Math.Max(0, ParticipantOf(participant)?.Length ?? 0);

    /// <summary>The first participant at or inside a node, going forward or back, among the nodes that exist; null if there is none.</summary>
    internal static Node? FirstParticipant(Node node, bool forward)
    {
        if (IsParticipant(node))
            return node;
        ReadOnlySpan<Node> children = node.Children;
        for (int k = 0; k < children.Length; k++)
        {
            Node child = children[forward ? k : children.Length - 1 - k];
            if (IsBlocked(child))
                continue;
            if (FirstParticipant(child, forward) is { } found)
                return found;
        }

        return null;
    }

    /// <summary>The first unit at or inside a node, going forward or back: a participant, or a list with items; null if there is none.</summary>
    internal static Node? FirstUnit(Node node, bool forward)
    {
        if (IsParticipant(node))
            return node;
        if (node is ListNode list)
            return list.Count > 0 ? list : null;
        ReadOnlySpan<Node> children = node.Children;
        for (int k = 0; k < children.Length; k++)
        {
            Node child = children[forward ? k : children.Length - 1 - k];
            if (!IsBlocked(child) && FirstUnit(child, forward) is { } found)
                return found;
        }

        return null;
    }

    // ---- The units of an item, by slot ----

    /// <summary>The slot of a unit among the units of a subtree (an item), in tree order; -1 if it is not one of them.</summary>
    internal static int SlotOf(Node root, Node unit)
    {
        int count = 0;
        return CountTo(root, unit, ref count) ? count : -1;
    }

    private static bool CountTo(Node node, Node target, ref int count)
    {
        if (node == target)
            return true;
        if (IsBlocked(node))
            return false;
        if (IsUnit(node))
        {
            count++;
            return false;
        }

        foreach (Node child in node.Children)
        {
            if (CountTo(child, target, ref count))
                return true;
        }

        return false;
    }

    /// <summary>The number of units in a subtree.</summary>
    internal static int CountUnits(Node node)
    {
        if (IsBlocked(node))
            return 0;
        if (IsUnit(node))
            return 1;
        int count = 0;
        foreach (Node child in node.Children)
            count += CountUnits(child);
        return count;
    }

    /// <summary>The unit at a slot of a subtree, or null if it has fewer.</summary>
    internal static Node? UnitAt(Node root, int slot)
    {
        int count = 0;
        return FindUnit(root, slot, ref count);
    }

    private static Node? FindUnit(Node node, int slot, ref int count)
    {
        if (IsBlocked(node))
            return null;
        if (IsUnit(node))
            return count++ == slot ? node : null;
        foreach (Node child in node.Children)
        {
            if (FindUnit(child, slot, ref count) is { } found)
                return found;
        }

        return null;
    }

    /// <summary>The last unit of a subtree, or null if it has none.</summary>
    internal static Node? LastUnit(Node node)
    {
        if (IsBlocked(node))
            return null;
        if (IsUnit(node))
            return node;
        ReadOnlySpan<Node> children = node.Children;
        for (int k = children.Length - 1; k >= 0; k--)
        {
            if (LastUnit(children[k]) is { } found)
                return found;
        }

        return null;
    }

    // ---- Positions ----

    /// <summary>
    /// Fills <see cref="_frames"/> with the (item index, slot) pairs of the lazy lists between the area's node and a
    /// unit, outermost first, and gives the top of the position: the outermost list, or the unit itself outside lists.
    /// </summary>
    /// <returns>Whether the unit is in the area.</returns>
    private bool FramesOf(Node unit, out Node top, out int lastLength)
    {
        lastLength = -1;
        _frames.Clear();
        top = unit;
        if (unit == _node)
            return true;
        Node child = unit, current = unit;
        for (Node? n = unit.Parent; n is not null; n = n.Parent)
        {
            if (n is ListNode list && list.IndexOfNode(child) is var index and >= 0)
            {
                int slot = SlotOf(child, current);
                if (slot < 0)
                    break;
                // If a trim removes the next row, its preceding line break goes too. Remember
                // where this item's last participant ends even if the item scrolls out of view.
                if (current == unit && IsParticipant(unit) && LastUnit(child) == unit)
                    lastLength = LengthOf(unit);
                _frames.Add((list, index, slot));
                current = list;
            }

            if (n == _node)
            {
                _frames.Reverse();
                top = current;
                return true;
            }

            child = n;
        }

        _frames.Clear();
        return false;
    }

    /// <summary>A position from <see cref="_frames"/> and its top, with an index in the last unit.</summary>
    private SelectionEndpoint MakePosition(Node top, int offset, int lastLength = -1)
    {
        int n = _frames.Count;
        if (n == 0)
            return new SelectionEndpoint(top, offset);
        (int Index, int Slot, object Key, object[]? Away)[]? nested = null;
        if (n > 1)
        {
            // Unlike the outer list, these lists can disappear when their parent item scrolls away.
            nested = new (int, int, object, object[]?)[n - 1];
            for (int i = 1; i < n; i++)
            {
                (ListNode list, int index, int slot) = _frames[i];
                nested[i - 1] = (index, slot, list.SelectionKeyAt(index), null);
            }
        }

        var outer = _frames[0];
        _frames.Clear();
        return new SelectionEndpoint(outer.List, outer.Index, outer.Slot, nested, offset, lastLength);
    }

    /// <summary>The position of an index in a participant of the area that exists.</summary>
    internal bool PositionOf(Node participant, int offset, out SelectionEndpoint at)
    {
        if (!FramesOf(participant, out Node top, out int lastLength))
        {
            at = default;
            return false;
        }

        at = MakePosition(top, offset, lastLength);
        return true;
    }

    /// <summary>A position at a slot of an item of a list of the area, whether or not the item is built.</summary>
    private bool PositionInItem(ListNode list, int index, int slot, out SelectionEndpoint at)
    {
        if (!FramesOf(list, out Node top, out _))
        {
            at = default;
            return false;
        }

        _frames.Add((list, index, slot));
        at = MakePosition(top, 0);
        return true;
    }

    /// <summary>
    /// The first (or last) position in a unit: in a participant its start (or end); in a list the start of its first
    /// item (or the end of its last), looking into the item when it is built.
    /// </summary>
    private bool FirstPositionIn(Node unit, bool forward, out SelectionEndpoint at)
    {
        for (int depth = 0; depth < 64; depth++)
        {
            if (unit is not ListNode list)
                return PositionOf(unit, forward ? 0 : LengthOf(unit), out at);
            if (list.Count == 0)
                break;
            // A start can reach the next nested list before that list mounts. Stay at its slot until the
            // end has followed its key. The list's new first row need not be its old first row.
            if (forward && !list.IsMounted && PositionOf(list, 0, out at) &&
                _end.AwayAt(at.Depth) is not null && InChangedList(_end, at))
            {
                at = at with { WaitingForMount = true };
                return true;
            }

            int index = forward ? 0 : list.Count - 1;
            if (list.LiveItemNode(index) is { } item && (forward ? UnitAt(item, 0) : LastUnit(item)) is { } inner)
            {
                unit = inner;
                continue;
            }

            return PositionInItem(list, index, forward ? 0 : SelectionEndpoint.ItemEnd, out at);
        }

        at = default;
        return false;
    }

    /// <summary>The first or last position in a unit, without looking into a list's items: what select-all takes.</summary>
    private SelectionEndpoint EdgeOf(Node unit, bool forward)
    {
        if (unit is ListNode list)
            return PositionInItem(list, forward ? 0 : list.Count - 1, forward ? 0 : SelectionEndpoint.ItemEnd, out SelectionEndpoint at) ? at : default;
        return PositionOf(unit, forward ? 0 : LengthOf(unit), out SelectionEndpoint position) ? position : default;
    }

    /// <summary>
    /// The participant that exists at a position and the index in it: an item's end is its last participant's end, and
    /// a slot that is a list is its first item's start. False if the nodes do not exist (an item out of view).
    /// </summary>
    private bool ResolveLive(in SelectionEndpoint at, out Node participant, out int offset)
    {
        participant = null!;
        offset = 0;
        if (at.Node is not { } top || !Contains(top))
            return false;
        if (!at.InList)
        {
            participant = top;
            offset = Math.Clamp(at.Offset, 0, LengthOf(top));
            return true;
        }

        var list = (ListNode)top;
        int depth = at.Depth, level = 0;
        int index = at.Index, slot = at.Slot;
        bool exact = true;
        for (int guard = 0; guard < 64; guard++)
        {
            if (list.LiveItemNode(index) is not { } item)
                return false;
            Node? unit = slot == SelectionEndpoint.ItemEnd ? null : UnitAt(item, slot);
            bool atEnd = unit is null;
            if (atEnd)
            {
                exact = false;
                unit = LastUnit(item);
                if (unit is null)
                    return false; // An item with nothing to select.
            }

            if (unit is ListNode nested)
            {
                if (nested.Count == 0)
                    return false;
                if (exact && level + 1 < depth)
                {
                    level++;
                    index = at.IndexAt(level);
                    slot = at.SlotAt(level);
                }
                else
                {
                    exact = false;
                    index = atEnd ? nested.Count - 1 : 0;
                    slot = atEnd ? SelectionEndpoint.ItemEnd : 0;
                }

                list = nested;
                continue;
            }

            participant = unit!;
            int length = LengthOf(unit!);
            offset = atEnd ? length : exact ? Math.Clamp(at.Offset, 0, length) : 0;
            return true;
        }

        return false;
    }

    /// <summary>
    /// The position after (or before) a participant that exists, in the area's order: the next participant's start
    /// (or the previous one's end), or the start of the next item of a list (or the end of the previous), built or not.
    /// </summary>
    /// <returns>False at the area's edge.</returns>
    private bool NextPosition(Node participant, bool forward, out SelectionEndpoint at)
    {
        Node child = participant;
        for (Node? parent = participant.Parent; parent is not null; child = parent, parent = parent.Parent)
        {
            if (parent is ListNode list && list.IndexOfNode(child) is var index and >= 0)
            {
                // At the edge of an item: the next item of its list; past the last, what follows the list.
                int next = index + (forward ? 1 : -1);
                if (next >= 0 && next < list.Count)
                {
                    if (list.LiveItemNode(next) is { } item && FirstUnit(item, forward) is { } inner && FirstPositionIn(inner, forward, out at))
                        return true;
                    return PositionInItem(list, next, forward ? 0 : SelectionEndpoint.ItemEnd, out at);
                }
            }
            else
            {
                ReadOnlySpan<Node> children = parent.Children;
                int position = parent.IndexOfChild(child);
                for (int i = forward ? position + 1 : position - 1; position >= 0 && i >= 0 && i < children.Length; i += forward ? 1 : -1)
                {
                    Node sibling = children[i];
                    if (!IsBlocked(sibling) && FirstUnit(sibling, forward) is { } found && FirstPositionIn(found, forward, out at))
                        return true;
                }
            }

            if (parent == _node)
                break;
        }

        at = default;
        return false;
    }

    /// <summary>Whether a node is in the area's subtree.</summary>
    private bool Contains(Node node) => node.IsMounted && _node.IsAncestorOrSelf(node);

    /// <summary>Fills <paramref name="path"/> with the nodes from the area's node down to <paramref name="node"/>.</summary>
    /// <returns>Whether the node is in the area's subtree.</returns>
    private bool BuildPath(Node node, List<Node> path)
    {
        path.Clear();
        for (Node? n = node; n is not null; n = n.Parent)
        {
            path.Add(n);
            if (n == _node)
            {
                path.Reverse();
                return true;
            }
        }

        path.Clear();
        return false;
    }

    /// <summary>The order of two positions: negative if <paramref name="a"/> comes first.</summary>
    private int Compare(in SelectionEndpoint a, in SelectionEndpoint b)
    {
        int order = CompareUnits(a, b);
        return order != 0 ? order : a.Offset.CompareTo(b.Offset);
    }

    /// <summary>
    /// The order of the units two positions are in, ignoring the index in them: by the tree outside lists, by item index
    /// then slot inside one; a position at a slot that is a list comes before the positions in its items.
    /// </summary>
    private int CompareUnits(in SelectionEndpoint a, in SelectionEndpoint b)
    {
        if (a.Node != b.Node)
            return CompareNodes(a.Node!, b.Node!);
        int depthA = a.Depth, depthB = b.Depth;
        int shared = Math.Min(depthA, depthB);
        for (int level = 0; level < shared; level++)
        {
            int order = a.IndexAt(level).CompareTo(b.IndexAt(level));
            if (order != 0)
                return order;
            order = a.SlotAt(level).CompareTo(b.SlotAt(level));
            if (order != 0)
                return order;
        }

        return depthA.CompareTo(depthB);
    }

    /// <summary>The order of two nodes in the tree: negative if <paramref name="a"/> comes first; an ancestor comes before what it contains.</summary>
    private int CompareNodes(Node a, Node b)
    {
        if (a == b || !BuildPath(a, _pathA) || !BuildPath(b, _pathB))
            return 0;
        int depth = Math.Min(_pathA.Count, _pathB.Count);
        for (int d = 1; d < depth; d++)
        {
            if (_pathA[d] == _pathB[d])
                continue;
            Node parent = _pathA[d - 1];
            return parent.IndexOfChild(_pathA[d]).CompareTo(parent.IndexOfChild(_pathB[d]));
        }

        return _pathA.Count.CompareTo(_pathB.Count);
    }
}

/// <summary>What a node is to text selection; one per node, made by the selection modifiers.</summary>
internal sealed class NodeSelection : SelectionMarker
{
    /// <summary>The area on the node (<c>.SelectionArea()</c> in either mode, or <c>.Selectable()</c> on a text).</summary>
    public SelectionArea? Area;

    /// <summary>Whether the node's subtree is out of every area around it (<c>.SelectionArea(false)</c>).</summary>
    public bool Excluded;

    /// <summary>The selectable content attached to the node (<c>.SelectionParticipant(...)</c>).</summary>
    public ISelectionParticipant? Participant;

    /// <summary>What supplies the content of the part of a selection inside the node (<c>.SelectionContent(...)</c>).</summary>
    public Func<SelectionPart, SelectionContent, bool>? Provider;

    /// <summary>The node's marker, created if it has none.</summary>
    public static NodeSelection Of(Node node)
    {
        if (node.SelectionMarker is NodeSelection marker)
            return marker;
        marker = new NodeSelection();
        node.SelectionMarker = marker;
        return marker;
    }

    public override void Mounted(Node node)
    {
        if (Participant is not null)
            SelectionArea.FindArea(node)?.Restore(node);
    }

    public override void Unmounted(Node node)
    {
        if (Participant is { } participant && SelectionArea.FindArea(node) is { } area)
        {
            area.OnParticipantUnmounted(node);
            participant.SetSelection(0, 0);
        }

        Area?.OnUnmounted();
    }
}
