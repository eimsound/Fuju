using Fuju.Typography;

namespace Fuju;

/// <summary>
/// A part of the tree with one text selection across all the text in it (<c>.SelectionArea()</c>), or a text node that
/// is a selection of its own (<c>.Selectable()</c>): what code and tests use to read, change and copy the selection.
/// </summary>
/// <remarks>
/// <para>
/// Every <see cref="TextNode"/> in the area's subtree takes part, and so does any node with a
/// <see cref="ISelectionParticipant"/> attached, except inside a subtree marked <c>.SelectionArea(false)</c>, inside a
/// control that takes presses (a button, a link, a check box, a menu item, a tab, a list row with a click handler,
/// anything dragged) or a text box, and inside a nested <c>.SelectionArea()</c>, which is an area of its own. Hidden
/// subtrees are left out. The order of the selection is the order of the tree.
/// </para>
/// <para>
/// The selection runs from an anchor, where it started, to a focus, where it ends; either may come first. Positions
/// are a participant and an index in it (for text, an index of its <see cref="TextNode.Content"/>). The end of one
/// participant and the start of the next are two positions, and the selection between them is the line break that
/// copying puts between participants.
/// </para>
/// <para>
/// Inside a lazy <c>List</c>, a position belongs to an item, not to its nodes: the item's index (which follows its key
/// when the source changes), the participant's place among the item's participants, and the index in it. The selection
/// therefore survives the item's nodes being destroyed by scrolling, its highlight comes back when they are built again,
/// and copying reads the items that are not on screen from the list's template.
/// </para>
/// </remarks>
public sealed partial class SelectionArea
{
    private readonly Node _node;
    private bool _joins;

    // The selection: where it started and where it ends, and the two in document order. No node: no selection.
    private SelectionEndpoint _anchor;
    private SelectionEndpoint _focus;
    private SelectionEndpoint _start;
    private SelectionEndpoint _end;
    private bool _forward = true;
    private bool _incomplete;

    internal SelectionArea(Node node, bool joins)
    {
        _node = node;
        _joins = joins;
        TextMembership.Installed ??= AreaMembership.Instance;
        ListSelection.Installed ??= AreaLists.Instance;
    }

    /// <summary>The selection area a node is in (the one on the node itself, if it has one), or <see langword="null"/>.</summary>
    /// <param name="node">The node: a text, a container or the area's own node.</param>
    /// <remarks>
    /// Text made selectable with <c>.Selectable()</c> and a container with
    /// <c>.SelectionArea(SelectionAreaMode.Joined)</c> are part of the area around them, which is what this returns for
    /// them and for what is inside them.
    /// </remarks>
    public static SelectionArea? Of(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return FindArea(node);
    }

    /// <summary>The node the area is on.</summary>
    public Node Container => _node;

    /// <summary>Whether something is selected (not merely a caret).</summary>
    public bool HasSelection => _focus.Node is not null && !_anchor.Equals(_focus);

    /// <summary>The logical selection, or <see langword="null"/> for a caret or no selection. Reading it builds no list items.</summary>
    public SelectionRange? Selection => HasSelection
        ? new SelectionRange(Snapshot(_anchor), Snapshot(_focus), !_forward, _incomplete)
        : null;

    /// <summary>Raised after the selection changes. Read <see cref="Selection"/> for the remaining range, if any.</summary>
    /// <remarks>Scrolling, shifts of item indices alone and text edits that leave both ends in place raise no event.</remarks>
    public event Action<SelectionChange>? SelectionChanged;

    private SelectionPosition Snapshot(in SelectionEndpoint at)
    {
        int unit = 0;
        if (at.Node != _node)
        {
            foreach (Node child in _node.Children)
            {
                if (CountTo(child, at.Node!, ref unit))
                    break;
            }
        }

        object? key = at.InList ? ((ListNode)at.Node!).SelectionKeyAt(at.Index) : null;
        return new SelectionPosition(unit, key, at.Slot, at.Nested, at.Offset);
    }

    /// <summary>
    /// Whether the area makes way for an area around it, of which its content is then part: one made by
    /// <c>.Selectable()</c> on a text or by <c>.SelectionArea(SelectionAreaMode.Joined)</c>.
    /// </summary>
    internal bool Joins => _joins;

    /// <summary>The area that acts for this one: a joining area inside another area is part of that area.</summary>
    internal SelectionArea Effective => _joins ? FindArea(_node) ?? this : this;

    internal SelectionEndpoint Anchor => _anchor;

    internal SelectionEndpoint Focus => _focus;

    /// <summary>The selected text as it is copied, with a line break between participants; empty when nothing is selected.</summary>
    /// <remarks>Items of a lazy list that are not on screen are read from the list (see <see cref="GetContent"/>).</remarks>
    public string GetText()
    {
        if (!HasSelection)
            return "";
        var content = new SelectionContent();
        GetContent(content);
        return content.GetText();
    }

    /// <summary>Selects everything in the area.</summary>
    /// <remarks>A lazy list in the area is selected from its first item to its last without building any of them.</remarks>
    public void SelectAll() => SelectAll(SelectionChangeReason.Programmatic);

    private void SelectAll(SelectionChangeReason reason)
    {
        if (FirstUnit(_node, forward: true) is not { } first || FirstUnit(_node, forward: false) is not { } last)
            return;
        SetEndpoints(EdgeOf(first, forward: true), EdgeOf(last, forward: false), reason);
    }

    /// <summary>Selects nothing.</summary>
    public void Clear() => Clear(SelectionChangeReason.Cleared);

    private void Clear(SelectionChangeReason reason)
    {
        if (_focus.Node is null)
            return;
        bool selected = HasSelection;
        CancelDrag();
        HideHandles();
        _incomplete = false;
        SelectionEndpoint start = _start, end = _end;
        _anchor = _focus = _start = _end = default;
        _forward = true;
        ApplyBetween(start, end);
        if (selected)
            SelectionChanged?.Invoke(new SelectionChange(reason));
    }

    /// <summary>Selects from <paramref name="anchor"/> to <paramref name="focus"/> inside one participant of the area.</summary>
    internal void SelectIn(Node participant, int anchor, int focus)
    {
        int length = LengthOf(participant);
        if (!PositionOf(participant, Math.Clamp(anchor, 0, length), out SelectionEndpoint from) ||
            !PositionOf(participant, Math.Clamp(focus, 0, length), out SelectionEndpoint to))
        {
            return;
        }

        SetEndpoints(from, to, SelectionChangeReason.User);
    }

    /// <summary>
    /// Moves the selection to new ends and tells the participants whose part changed: those between the old and the
    /// new start, and between the old and the new end. Everything else keeps its part.
    /// </summary>
    private void SetEndpoints(SelectionEndpoint anchor, SelectionEndpoint focus, SelectionChangeReason reason)
    {
        if (anchor.Node is null || focus.Node is null)
        {
            Clear(reason);
            return;
        }

        if (anchor.Equals(_anchor) && focus.Equals(_focus) && !_incomplete)
            return;
        bool selected = HasSelection;
        _incomplete = false;
        if (!_byFinger)
            HideHandles(); // A mouse, a key or the program changed it; a finger's command shows them again.
        bool had = _focus.Node is not null;
        SelectionEndpoint oldStart = _start, oldEnd = _end;
        bool oldValid = had && Contains(oldStart.Node!) && Contains(oldEnd.Node!);
        _anchor = anchor;
        _focus = focus;
        _forward = Compare(anchor, focus) <= 0;
        _start = _forward ? anchor : focus;
        _end = _forward ? focus : anchor;
        if (!had)
            ApplyBetween(_start, _end);
        else if (!oldValid)
            ApplyAll();
        else
        {
            // An end that did not move is told again all the same: which end is the caret may have changed.
            ApplyRegion(oldStart, _start);
            ApplyRegion(oldEnd, _end);
        }

        if (selected || HasSelection)
            SelectionChanged?.Invoke(new SelectionChange(reason));
    }

    /// <summary>Tells the participants between where an end was and where it is now their part.</summary>
    private void ApplyRegion(in SelectionEndpoint was, in SelectionEndpoint now)
    {
        bool before = Compare(was, now) <= 0;
        ApplyBetween(before ? was : now, before ? now : was);
    }

    /// <summary>The start of the area's first participant: where a caret is when nothing was selected.</summary>
    private SelectionEndpoint AreaStart() =>
        FirstUnit(_node, forward: true) is { } first && FirstPositionIn(first, forward: true, out SelectionEndpoint at) ? at : default;

    // ---- Following the tree ----

    /// <summary>A participant's text changed: an end in it follows the edit, and its part is worked out again.</summary>
    internal void OnTextEdited(TextNode text, int start, int removed, int inserted)
    {
        if (!PositionOf(text, 0, out SelectionEndpoint at))
            return;
        SelectionEndpoint oldAnchor = _anchor, oldFocus = _focus;
        bool selected = HasSelection;
        bool holdsAnchor = _anchor.Node is not null && CompareUnits(at, _anchor) == 0;
        bool holdsFocus = _focus.Node is not null && CompareUnits(at, _focus) == 0;
        if (holdsAnchor && holdsFocus && start == 0 && removed > 0 && Math.Max(_anchor.Offset, _focus.Offset) <= removed)
        {
            _anchor = _focus = at; // Everything selected was replaced.
        }
        else
        {
            if (holdsAnchor)
                _anchor = at.WithOffset(SelectableText.Follow(_anchor.Offset, start, removed, inserted));
            if (holdsFocus)
                _focus = at.WithOffset(SelectableText.Follow(_focus.Offset, start, removed, inserted));
        }

        if (holdsAnchor || holdsFocus)
        {
            if (holdsAnchor && holdsFocus)
                _forward = _anchor.Offset <= _focus.Offset;
            _start = _forward ? _anchor : _focus;
            _end = _forward ? _focus : _anchor;
        }

        ApplyTo(text, at);
        if (!HasSelection)
            _incomplete = false;
        if ((selected || HasSelection) && (oldAnchor != _anchor || oldFocus != _focus))
            SelectionChanged?.Invoke(new SelectionChange(SelectionChangeReason.ContentChanged));
    }

    /// <summary>
    /// A participant is leaving the tree: a selection that ends in it is dropped, since the end is gone. Positions in a
    /// lazy list's items do not hold their nodes, so an item scrolled away keeps the selection.
    /// </summary>
    internal void OnParticipantUnmounted(Node participant)
    {
        if (_anchor.Node == participant || _focus.Node == participant || _dragStart.Node == participant || _dragEnd.Node == participant)
            Clear(SelectionChangeReason.ContentChanged);
    }

    private void CancelDrag()
    {
        _dragging = false;
        _dragStart = _dragEnd = default;
        StopEdgeScrolling();
        _byFinger = false;
    }

    /// <summary>The area's own node is leaving the tree: everything it points into is leaving with it.</summary>
    internal void OnUnmounted()
    {
        _anchor = _focus = _start = _end = default;
        _forward = true;
        _incomplete = false;
        CancelDrag();
    }

    /// <summary>A participant entered the tree inside the area (a list item built again, say): it takes its part of the selection.</summary>
    internal void Restore(Node participant)
    {
        if (_start.Node is null || !PositionOf(participant, 0, out SelectionEndpoint at))
            return;
        ApplyTo(participant, at);
    }

    // ---- A lazy list's source changing ----

    /// <summary>
    /// A list in the area installed a new version of its source: the positions in its items follow their keys. An end
    /// whose item went moves to the nearest surviving item in the direction that shrinks the selection, or out of the
    /// list if none is left on its side; the selection goes if nothing is left between the ends.
    /// </summary>
    private void OnListChanged(ListNode list, ReadOnlySpan<int> newOf)
    {
        if (_focus.Node is null || !FramesOf(list, out Node top, out _))
            return;
        SelectionEndpoint position = MakePosition(top, 0);
        int level = position.Depth;
        bool startsHere = InChangedList(_start, position);
        bool endsHere = InChangedList(_end, position);
        if (!startsHere && !endsHere && (Compare(_start, position) > 0 || Compare(_end, position) < 0))
            return;

        int first = startsHere ? _start.IndexAt(level) : 0;
        int last = endsHere ? _end.IndexAt(level) : newOf.Length - 1;
        ReadOnlySpan<int> selected = newOf.Slice(first, last - first + 1);
        bool had = HasSelection;
        bool evicted = selected.Contains(-1);
        bool reordered = !InOrder(newOf);
        SelectionEndpoint start = _start, end = _end;
        bool lost = !FollowEnds(list, level, newOf, startsHere, endsHere, ref start, ref end, out bool relocated);
        if (lost)
        {
            CancelDrag();
            HideHandles();
            _anchor = _focus = _start = _end = default;
            _forward = true;
            _incomplete = false;
        }
        else
        {
            _anchor = _forward ? start : end;
            _focus = _forward ? end : start;
            _forward = Compare(_anchor, _focus) <= 0;
            _start = _forward ? _anchor : _focus;
            _end = _forward ? _focus : _anchor;
            _incomplete |= evicted;

            if (_dragging)
            {
                // A drag cannot continue from a row that no longer exists.
                if (!FollowDrag(ref _dragStart, position, newOf) || !FollowDrag(ref _dragEnd, position, newOf))
                    CancelDrag();
            }
        }

        // Items that stayed in order keep their parts. Added ones take theirs when they are built.
        if (lost || relocated || reordered)
            ApplyAll();
        if (!had)
            return;
        if (evicted)
            SelectionChanged?.Invoke(new SelectionChange(SelectionChangeReason.Evicted));
        else
        {
            int from = startsHere ? start.IndexAt(level) : 0;
            int to = endsHere ? end.IndexAt(level) + 1 : list.Count;
            if (to - from != selected.Length || (reordered && !InOrder(selected)))
                SelectionChanged?.Invoke(new SelectionChange(SelectionChangeReason.ContentChanged));
        }
    }

    /// <summary>
    /// Moves the ends that are in a list (at <paramref name="level"/>) to their items' new indices: an end whose item
    /// went moves to the nearest surviving item in the direction that shrinks the selection. Only old items inside the
    /// range can replace a lost end; in particular, a reorder in the same change must never make the neighbours of a
    /// wholly removed selection its new ends. An end with no item left on its side of the list moves out of it
    /// (<see cref="Beside"/>), so that what is selected outside the list stays selected.
    /// </summary>
    /// <returns>False if nothing is left between the ends.</returns>
    private bool FollowEnds(ListNode list, int level, ReadOnlySpan<int> newOf, bool startsHere, bool endsHere,
        ref SelectionEndpoint start, ref SelectionEndpoint end, out bool relocated)
    {
        int first = startsHere ? start.IndexAt(level) : 0;
        int last = endsHere ? end.IndexAt(level) : newOf.Length - 1;
        relocated = false;
        if (startsHere && !Follow(ref start, list, level, newOf, last, 1, ref relocated))
            start = Beside(list, level, start, after: true);
        if (endsHere && !Follow(ref end, list, level, newOf, first, -1, ref relocated))
            end = Beside(list, level, end, after: false);
        if (start.Node is null || end.Node is null || (relocated && Compare(start, end) >= 0))
            return false;

        // The last participant's end and the synthetic item end have different slots but no text
        // between them. Losing the next row also loses the line break leading into it.
        return !(relocated && startsHere && endsHere && start.Depth == level + 1 && start.AtLastOffset &&
            start.IndexAt(level) == end.IndexAt(level) && end.SlotAt(level) == SelectionEndpoint.ItemEnd);
    }

    private static bool InOrder(ReadOnlySpan<int> newOf)
    {
        int last = -1;
        foreach (int index in newOf)
        {
            if (index < 0)
                continue;
            if (index < last)
                return false;
            last = index;
        }

        return true;
    }

    private static bool InChangedList(in SelectionEndpoint at, in SelectionEndpoint position)
    {
        int level = position.Depth;
        if (at.Node != position.Node || at.Depth <= level)
            return false;
        for (int k = 0; k < level; k++)
        {
            if (at.IndexAt(k) != position.IndexAt(k) || at.SlotAt(k) != position.SlotAt(k))
                return false;
        }

        return true;
    }

    private static bool FollowDrag(ref SelectionEndpoint at, in SelectionEndpoint position, ReadOnlySpan<int> newOf)
    {
        if (!InChangedList(at, position))
            return true;
        int level = position.Depth;
        int old = at.IndexAt(level);
        if (old >= newOf.Length || newOf[old] < 0)
            return false;
        if (newOf[old] != old)
            at = at.WithIndex(level, newOf[old]);
        return true;
    }

    /// <returns>False if no item is left from the end's to <paramref name="limit"/>; the end is then left as it was.</returns>
    private static bool Follow(ref SelectionEndpoint at, ListNode list, int level, ReadOnlySpan<int> newOf, int limit, int step, ref bool relocated)
    {
        int old = at.IndexAt(level);
        if (newOf[old] >= 0)
        {
            if (newOf[old] != old)
                at = at.WithIndex(level, newOf[old]);
            return true;
        }

        relocated = true;
        int i = old;
        while (i != limit)
        {
            i += step;
            if (newOf[i] < 0)
                continue;
            at = at.Truncated(list, level, newOf[i], step > 0 ? 0 : SelectionEndpoint.ItemEnd);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Where an end in a list goes when the list has no item left on its side: just after the list for a start, just
    /// before it for an end. For a nested list that is in the item around it: the start of the next slot, or the item's
    /// end if the list is its last; the end of the previous slot if that is a participant, otherwise the position at
    /// the list's own slot, before its items. For an outermost list it is the next (or previous) position in the area,
    /// or none at its edge.
    /// </summary>
    private SelectionEndpoint Beside(ListNode list, int level, in SelectionEndpoint at, bool after)
    {
        if (level == 0)
            return NextPosition(list, after, out SelectionEndpoint next) ? next : default;
        int parent = level - 1, slot = at.SlotAt(parent);
        Node item = ItemOf(list);
        if (after)
        {
            if (UnitAt(item, slot + 1) is not { } following)
                return at.InItem(parent, SelectionEndpoint.ItemEnd, 0);
            return at.InItem(parent, slot + 1, 0, IsParticipant(following) && LastUnit(item) == following ? LengthOf(following) : -1);
        }

        return slot > 0 && UnitAt(item, slot - 1) is { } previous && IsParticipant(previous)
            ? at.InItem(parent, slot - 1, LengthOf(previous))
            : at.InItem(parent, slot, 0);
    }

    /// <summary>The root of the item a nested list is in, whether the item is built in its list or for a copy.</summary>
    private static Node ItemOf(ListNode list)
    {
        Node child = list;
        for (Node? n = list.Parent; n is not null; child = n, n = n.Parent)
        {
            if (n is ListNode outer && outer.IndexOfNode(child) >= 0)
                break;
        }

        return child;
    }

    /// <summary>
    /// A list is leaving the tree. The outermost list holding an end of the selection takes the selection with it. A
    /// nested list goes with its item (scrolled out of view, say) and an end in it keeps the list's keys, so that it can
    /// follow, by key, what its source does while the list is away.
    /// </summary>
    private void OnListUnmounted(ListNode list)
    {
        if (_anchor.Node == list || _focus.Node == list || _dragStart.Node == list || _dragEnd.Node == list)
        {
            Clear(SelectionChangeReason.ContentChanged);
            return;
        }

        if (_focus.Node is null || !FramesOf(list, out _, out _))
            return;
        int level = _frames.Count;
        bool anchor = PassesThrough(_anchor), focus = PassesThrough(_focus);
        _frames.Clear();
        if (!anchor && !focus)
            return;
        var keys = new object[list.Count];
        for (int i = 0; i < keys.Length; i++)
            keys[i] = list.SelectionKeyAt(i);
        KeepAway(anchor, focus, level, keys);
    }

    /// <summary>
    /// A list entered the tree. A nested list that an end of the selection is in comes back with its item: the end follows
    /// the changes its source made while it was away, from the keys it kept, as it follows a change of a list in the tree.
    /// </summary>
    private void OnListMounted(ListNode list)
    {
        if ((!_anchor.IsAway && !_focus.IsAway) || !FramesOf(list, out _, out _))
            return;
        int level = _frames.Count;
        bool anchor = PassesThrough(_anchor), focus = PassesThrough(_focus);
        _frames.Clear();
        object[]? keys = (anchor ? _anchor.AwayAt(level) : null) ?? (focus ? _focus.AwayAt(level) : null);
        if (keys is null)
            return;
        KeepAway(anchor, focus, level, null);
        OnListChanged(list, NewIndices(list, keys));
    }

    /// <summary>Whether a position is in an item of the list whose path <see cref="FramesOf"/> left in <see cref="_frames"/>.</summary>
    private bool PassesThrough(in SelectionEndpoint at)
    {
        int level = _frames.Count;
        if (level == 0 || at.Node != _frames[0].List || at.Depth <= level)
            return false;
        for (int k = 0; k < level; k++)
        {
            if (at.IndexAt(k) != _frames[k].Index || at.SlotAt(k) != _frames[k].Slot)
                return false;
        }

        return true;
    }

    /// <summary>Gives the ends that are in the list at a level the keys it had when it left the tree, or takes them back (null).</summary>
    private void KeepAway(bool anchor, bool focus, int level, object[]? keys)
    {
        if (anchor)
            _anchor = _anchor.WithAway(level, keys);
        if (focus)
            _focus = _focus.WithAway(level, keys);
        _start = _forward ? _anchor : _focus;
        _end = _forward ? _focus : _anchor;
    }

    /// <summary>Where the items a list had (by their keys) are in it now: as for a change of its source, -1 for those gone.</summary>
    private static int[] NewIndices(ListNode list, object[] keys)
    {
        var newOf = new int[keys.Length];
        for (int i = 0; i < keys.Length; i++)
            newOf[i] = list.SelectionIndexOf(keys[i]);
        return newOf;
    }

    // ---- Telling participants their part ----

    private SelectionEndpoint _visitFrom;
    private SelectionEndpoint _visitTo;

    /// <summary>
    /// Tells the participants that exist from <paramref name="from"/> to <paramref name="to"/> (in order) their part of
    /// the selection: a list's items outside the range are passed over, those not built get theirs when they are.
    /// </summary>
    private void ApplyBetween(in SelectionEndpoint from, in SelectionEndpoint to)
    {
        if (!BuildPath(from.Node!, _from) || !BuildPath(to.Node!, _to))
        {
            ApplyAll();
            return;
        }

        _visitFrom = from;
        _visitTo = to;
        Visit(_node, 0, onFrom: true, onTo: true);
        _visitFrom = _visitTo = default;
    }

    /// <summary>Tells every participant in the area its part: after the tree changed under the selection's ends.</summary>
    private void ApplyAll()
    {
        if ((_start.Node is { } start && !Contains(start)) || (_end.Node is { } end && !Contains(end)))
            _anchor = _focus = _start = _end = default;
        _from.Clear();
        _to.Clear();
        Visit(_node, 0, onFrom: false, onTo: false);
    }

    private void Visit(Node node, int depth, bool onFrom, bool onTo)
    {
        if (IsParticipant(node))
        {
            ApplyTo(node);
            return;
        }

        if (node is ListNode list)
        {
            // The range's ends bound the items when they are in this list; inside an item, everything is visited.
            int low = onFrom && node == _visitFrom.Node && _visitFrom.InList ? _visitFrom.Index : int.MinValue;
            int high = onTo && node == _visitTo.Node && _visitTo.InList ? _visitTo.Index : int.MaxValue;
            for (int k = 0; k < list.LiveItemCount; k++)
            {
                Node item = list.LiveItemAt(k, out int index);
                if (index < low || index > high || IsBlocked(item))
                    continue;
                Visit(item, depth + 1, onFrom: false, onTo: false);
            }

            return;
        }

        ReadOnlySpan<Node> children = node.Children;
        Node? fromChild = onFrom && depth + 1 < _from.Count ? _from[depth + 1] : null;
        Node? toChild = onTo && depth + 1 < _to.Count ? _to[depth + 1] : null;
        int first = fromChild is null ? 0 : node.IndexOfChild(fromChild);
        int last = toChild is null ? children.Length - 1 : node.IndexOfChild(toChild);
        if (first < 0 || last < 0)
            return;
        for (int i = first; i <= last; i++)
        {
            Node child = children[i];
            bool onChildFrom = child == fromChild, onChildTo = child == toChild;
            if (!onChildFrom && !onChildTo && IsBlocked(child))
                continue;
            Visit(child, depth + 1, onChildFrom, onChildTo);
        }
    }

    private void ApplyTo(Node participant)
    {
        if (PositionOf(participant, 0, out SelectionEndpoint at))
            ApplyTo(participant, at);
    }

    /// <summary>Tells a participant at a position its part: all of it between the ends, from or to an end in it.</summary>
    private void ApplyTo(Node participant, in SelectionEndpoint at)
    {
        int length = LengthOf(participant);
        int start = 0, end = 0;
        if (_start.Node is not null)
        {
            int fromStart = CompareUnits(at, _start), toEnd = CompareUnits(at, _end);
            if (fromStart >= 0 && toEnd <= 0)
            {
                start = fromStart == 0 ? Math.Clamp(_start.Offset, 0, length) : 0;
                end = toEnd == 0 ? Math.Clamp(_end.Offset, 0, length) : length;
            }
        }

        if (participant is TextNode text)
        {
            bool holdsAnchor = _anchor.Node is not null && CompareUnits(at, _anchor) == 0;
            bool holdsFocus = _focus.Node is not null && CompareUnits(at, _focus) == 0;
            SelectableText? part = text.Behavior as SelectableText;
            if (part is null)
            {
                if (end <= start && !holdsAnchor && !holdsFocus)
                    return; // Text never selected stays without layers.
                part = Join(text);
            }

            int caret = holdsFocus ? Math.Clamp(_focus.Offset, 0, length) : _forward ? end : start;
            int anchor = holdsAnchor ? Math.Clamp(_anchor.Offset, 0, length) : _forward ? start : end;
            part.Area = end > start || holdsAnchor || holdsFocus ? this : null;
            part.SetRange(start, Math.Max(start, end), anchor, caret);
            return;
        }

        ParticipantOf(participant)?.SetSelection(start, Math.Max(start, end));
    }

    /// <summary>The part of a text in the selection, created the first time it is needed.</summary>
    internal static SelectableText Join(TextNode text)
    {
        if (text.Behavior is SelectableText part)
            return part;
        part = new SelectableText();
        text.Behavior = part;
        return part;
    }

    /// <summary>How text learns that it is in a selection area; see <see cref="TextMembership"/>.</summary>
    private sealed class AreaMembership : TextMembership
    {
        public static readonly AreaMembership Instance = new();

        public override void Mounted(TextNode text) => FindArea(text)?.Restore(text);

        public override TextBehavior? Join(TextNode text) => FindArea(text) is null ? null : SelectionArea.Join(text);
    }

    /// <summary>How a lazy list tells the area it is in about its source and its leaving; see <see cref="ListSelection"/>.</summary>
    private sealed class AreaLists : ListSelection
    {
        public static readonly AreaLists Instance = new();

        public override void SourceChanged(ListNode list, ReadOnlySpan<int> newOf, int count) => FindArea(list)?.OnListChanged(list, newOf);

        public override void Mounted(ListNode list) => FindArea(list)?.OnListMounted(list);

        public override void Unmounted(ListNode list) => FindArea(list)?.OnListUnmounted(list);
    }
}

/// <summary>
/// An end of a selection. Outside lazy lists: a participant and a position in it. Inside one: the outermost list, then
/// for each list on the way down the item's index and the participant's (or nested list's) place among the item's
/// participants and lists in tree order (its slot), and the position in the participant; the nodes may not exist.
/// </summary>
internal readonly struct SelectionEndpoint : IEquatable<SelectionEndpoint>
{
    /// <summary>A slot after every participant of an item: the end of the item.</summary>
    public const int ItemEnd = int.MaxValue;

    internal (int Index, int Slot, object Key, object[]? Away)[]? Nested { get; }
    private readonly int _lastLength; // Length of the final participant if this position is in it, otherwise -1.
    private readonly int _indexAfter; // The index plus one, so that the default is outside lists.

    public SelectionEndpoint(Node? node, int offset)
    {
        Node = node;
        Offset = offset;
    }

    public SelectionEndpoint(ListNode list, int index, int slot, (int Index, int Slot, object Key, object[]? Away)[]? nested, int offset, int lastLength = -1)
    {
        Node = list;
        _indexAfter = index + 1;
        Slot = slot;
        Nested = nested;
        _lastLength = lastLength;
        Offset = offset;
    }

    /// <summary>The participant, or the outermost list the position is in; null for no selection.</summary>
    public Node? Node { get; }

    /// <summary>The item's index in the outermost list, or -1 outside lists.</summary>
    public int Index => _indexAfter - 1;

    /// <summary>The slot in that item.</summary>
    public int Slot { get; }

    /// <summary>The position in the participant.</summary>
    public int Offset { get; }

    /// <summary>Whether the position is in a lazy list's item.</summary>
    public bool InList => Index >= 0;

    /// <summary>How many lists the position is in.</summary>
    public int Depth => Index < 0 ? 0 : 1 + (Nested?.Length ?? 0);

    public int IndexAt(int level) => level == 0 ? Index : Nested![level - 1].Index;

    public int SlotAt(int level) => level == 0 ? Slot : Nested![level - 1].Slot;

    public bool AtLastOffset => InList && Offset == _lastLength;

    /// <summary>Whether a nested list the position is in is out of the tree, its keys kept (<see cref="AwayAt"/>).</summary>
    public bool IsAway
    {
        get
        {
            if (Nested is not { } nested)
                return false;
            foreach (var level in nested)
            {
                if (level.Away is not null)
                    return true;
            }

            return false;
        }
    }

    /// <summary>The keys the nested list at a level had when it left the tree, while it is out of it; null otherwise.</summary>
    public object[]? AwayAt(int level) => level > 0 && level < Depth ? Nested![level - 1].Away : null;

    /// <summary>The same position with the keys of the nested list at a level kept, or dropped (null).</summary>
    public SelectionEndpoint WithAway(int level, object[]? keys)
    {
        var nested = ((int Index, int Slot, object Key, object[]? Away)[])Nested!.Clone();
        nested[level - 1].Away = keys;
        return new SelectionEndpoint((ListNode)Node!, Index, Slot, nested, Offset, _lastLength);
    }

    public SelectionEndpoint WithOffset(int offset) =>
        Index < 0 ? new SelectionEndpoint(Node, offset) : new SelectionEndpoint((ListNode)Node!, Index, Slot, Nested, offset, _lastLength);

    /// <summary>The same position with the item's index in the list at <paramref name="level"/> replaced.</summary>
    public SelectionEndpoint WithIndex(int level, int index)
    {
        if (level == 0)
            return new SelectionEndpoint((ListNode)Node!, index, Slot, Nested, Offset, _lastLength);
        var nested = ((int Index, int Slot, object Key, object[]? Away)[])Nested!.Clone();
        nested[level - 1].Index = index;
        return new SelectionEndpoint((ListNode)Node!, Index, Slot, nested, Offset, _lastLength);
    }

    /// <summary>
    /// A position in the item this one is in at <paramref name="level"/>, at one of its slots (or its end), keeping the
    /// path through its parents: where an end goes when it leaves a nested list in that item.
    /// </summary>
    public SelectionEndpoint InItem(int level, int slot, int offset, int lastLength = -1)
    {
        if (level == 0)
            return new SelectionEndpoint((ListNode)Node!, Index, slot, null, offset, lastLength);
        var nested = new (int Index, int Slot, object Key, object[]? Away)[level];
        Array.Copy(Nested!, nested, level);
        nested[level - 1].Slot = slot;
        return new SelectionEndpoint((ListNode)Node!, Index, Slot, nested, offset, lastLength);
    }

    /// <summary>The boundary of a surviving item, keeping the path through its parents.</summary>
    public SelectionEndpoint Truncated(ListNode list, int level, int index, int slot)
    {
        if (level == 0)
            return new SelectionEndpoint(list, index, slot, null, 0);
        var nested = new (int, int, object, object[]?)[level];
        Array.Copy(Nested!, nested, level - 1);
        nested[level - 1] = (index, slot, list.SelectionKeyAt(index), null);
        return new SelectionEndpoint((ListNode)Node!, Index, Slot, nested, 0);
    }

    public bool Equals(SelectionEndpoint other)
    {
        if (!ReferenceEquals(Node, other.Node) || Index != other.Index || Slot != other.Slot || Offset != other.Offset)
            return false;
        if (Depth != other.Depth)
            return false;
        for (int i = 1; i < Depth; i++)
        {
            if (IndexAt(i) != other.IndexAt(i) || SlotAt(i) != other.SlotAt(i))
                return false;
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is SelectionEndpoint other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Node, Index, Slot, Offset);

    public static bool operator ==(SelectionEndpoint left, SelectionEndpoint right) => left.Equals(right);

    public static bool operator !=(SelectionEndpoint left, SelectionEndpoint right) => !left.Equals(right);
}
