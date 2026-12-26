namespace Fuju;

// What a selection copies as: each participant's part in order, a line break between two participants, and a
// container that supplies its own content answering for everything inside it. A lazy list's items are read whether or
// not they are on screen: through the list's .SelectionText(...) or .SelectionItemContent(...) when all of an item is selected and the list has it,
// otherwise from the item's nodes, built from the template for the copy when they do not exist.
public sealed partial class SelectionArea
{
    private bool _emitted;

    /// <summary>
    /// Appends the selection's content: the selected part of each participant in order (a text's characters, a custom
    /// participant's <see cref="ISelectionParticipant.GetContent"/>), with a line break (<c>\n</c>) between two
    /// participants. A participant with nothing in it (empty text) adds neither. A container with
    /// <c>.SelectionContent(...)</c> that answers writes the content of its whole part instead.
    /// </summary>
    /// <param name="content">What to append to.</param>
    /// <remarks>
    /// The items of a lazy <c>List</c> that the selection runs through are all included, on screen or not. One that is
    /// not on screen is built from the list's template for the copy (not mounted, laid out or shown) and dropped after;
    /// a list with <c>.SelectionText(...)</c> or <c>.SelectionItemContent(...)</c> gives a wholly selected item from
    /// its data instead.
    /// </remarks>
    public void GetContent(SelectionContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!HasSelection || !BuildPath(_start.Node!, _from) || !BuildPath(_end.Node!, _to))
            return;
        _emitted = false;
        Emit(_node, 0, onFrom: true, onTo: true, content);
    }

    private void Emit(Node node, int depth, bool onFrom, bool onTo, SelectionContent content)
    {
        if (node.SelectionMarker is NodeSelection { Provider: { } provider } && Ask(node, provider, onFrom, onTo, content))
            return;

        if (IsParticipant(node))
        {
            int length = LengthOf(node);
            int start = onFrom ? Math.Clamp(_start.Offset, 0, length) : 0;
            int end = onTo ? Math.Clamp(_end.Offset, start, length) : length;
            EmitPart(node, start, end, content);
            return;
        }

        if (node is ListNode list)
        {
            EmitList(list, 0, onFrom && node == _start.Node && _start.InList, onTo && node == _end.Node && _end.InList, content);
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
            Emit(child, depth + 1, onChildFrom, onChildTo, content);
        }
    }

    /// <summary>Appends part of one participant, after a line break if something came before.</summary>
    private void EmitPart(Node participant, int start, int end, SelectionContent content)
    {
        if (LengthOf(participant) == 0)
            return;
        if (_emitted)
            content.Append("\n");
        _emitted = true;
        if (participant is TextNode text)
            content.Append(text.TextIn(start, end));
        else if (end > start)
            ParticipantOf(participant)!.GetContent(start, end, content);
    }

    /// <summary>
    /// Appends the selected items of a list (at <paramref name="level"/> of the lists the ends are in): from the start's
    /// item if the start is in it, to the end's item if the end is.
    /// </summary>
    private void EmitList(ListNode list, int level, bool fromStart, bool toEnd, SelectionContent content)
    {
        object[]? away = (fromStart ? _start.AwayAt(level) : null) ?? (toEnd ? _end.AwayAt(level) : null);
        if (away is null || list.IsMounted)
        {
            EmitItems(list, level, fromStart, toEnd, content);
            return;
        }

        // A nested list built for the copy while it is out of the tree: the ends follow what its source did meanwhile,
        // as they will when it is built again, for this copy only. An end that moves out of the list leaves nothing of it
        // selected; the item around it goes on from the list's slot.
        SelectionEndpoint start = _start, end = _end;
        try
        {
            if (FollowEnds(list, level, NewIndices(list, away), fromStart, toEnd, ref _start, ref _end, out _) &&
                (!fromStart || _start.Depth > level) && (!toEnd || _end.Depth > level))
                EmitItems(list, level, fromStart, toEnd, content);
        }
        finally
        {
            _start = start;
            _end = end;
        }
    }

    private void EmitItems(ListNode list, int level, bool fromStart, bool toEnd, SelectionContent content)
    {
        int count = list.Count;
        if (count == 0)
            return;
        int first = fromStart ? _start.IndexAt(level) : 0;
        int last = toEnd ? _end.IndexAt(level) : count - 1;
        first = Math.Max(first, 0);
        last = Math.Min(last, count - 1);
        for (int index = first; index <= last; index++)
        {
            bool startsHere = fromStart && index == _start.IndexAt(level);
            bool endsHere = toEnd && index == _end.IndexAt(level);
            bool whole = (!startsHere || AtItemStart(_start, level)) && (!endsHere || AtItemEnd(_end, level));
            if (whole)
            {
                // The line break before the item's text is taken back if the item gives none.
                int mark = content.Length;
                if (_emitted)
                    content.Append("\n");
                int at = content.Length;
                if (list.AppendSelectionOf(index, content))
                {
                    if (content.Length > at)
                        _emitted = true;
                    else
                        content.Truncate(mark);
                    continue;
                }

                content.Truncate(mark);
            }

            Node? item = list.LiveItemNode(index);
            Scope? built = null;
            item ??= list.BuildDetached(index, out built);
            try
            {
                int slot = 0;
                EmitInItem(item, ref slot, level, startsHere && !whole, endsHere && !whole, content);
            }
            finally
            {
                built?.Dispose();
            }
        }
    }

    private static bool AtItemStart(in SelectionEndpoint at, int level) =>
        at.Depth == level + 1 && at.SlotAt(level) == 0 && at.Offset == 0;

    private static bool AtItemEnd(in SelectionEndpoint at, int level) =>
        at.Depth == level + 1 && at.SlotAt(level) == SelectionEndpoint.ItemEnd;

    /// <summary>
    /// Appends the units of an item's subtree, numbered by <paramref name="slot"/> in tree order, that lie in the
    /// selection: from the start's slot if the start is in this item, to the end's if the end is.
    /// </summary>
    private void EmitInItem(Node node, ref int slot, int level, bool fromStart, bool toEnd, SelectionContent content)
    {
        int low = fromStart ? _start.SlotAt(level) : int.MinValue;
        int high = toEnd ? _end.SlotAt(level) : int.MaxValue;
        if (slot > high || IsBlocked(node))
            return;

        if (node.SelectionMarker is NodeSelection { Provider: { } provider } && CountUnits(node) is var units and > 0)
        {
            if (slot + units - 1 < low)
            {
                slot += units; // All of it before the start.
                return;
            }

            if (AskInItem(node, provider, slot, units, level, fromStart, toEnd, content))
            {
                slot += units;
                return;
            }
        }

        if (IsUnit(node))
        {
            int at = slot++;
            if (at < low || at > high)
                return;
            bool startsHere = fromStart && at == low, endsHere = toEnd && at == high;
            if (node is ListNode nested)
            {
                bool deeperStart = startsHere && _start.Depth > level + 1, deeperEnd = endsHere && _end.Depth > level + 1;
                if (endsHere && !deeperEnd)
                    return; // The end is just before the nested list.
                EmitList(nested, level + 1, deeperStart, deeperEnd, content);
                return;
            }

            int length = LengthOf(node);
            int start = startsHere && _start.Depth == level + 1 ? Math.Clamp(_start.Offset, 0, length) : 0;
            int end = endsHere && _end.Depth == level + 1 ? Math.Clamp(_end.Offset, start, length) : length;
            EmitPart(node, start, end, content);
            return;
        }

        foreach (Node child in node.Children)
            EmitInItem(child, ref slot, level, fromStart, toEnd, content);
    }

    /// <summary>Asks a container in an item, whose units are slots <paramref name="first"/> on, for the content of its part.</summary>
    private bool AskInItem(Node container, Func<SelectionPart, SelectionContent, bool> provider, int first, int units, int level, bool fromStart, bool toEnd, SelectionContent content)
    {
        int low = fromStart ? _start.SlotAt(level) : int.MinValue;
        int high = toEnd ? _end.SlotAt(level) : int.MaxValue;
        int lastSlot = first + units - 1;
        int from = Math.Max(first, low), to = Math.Min(lastSlot, high);
        if (from > to)
            return false;
        Node? startNode = UnitAt(container, from - first), endNode = UnitAt(container, to - first);
        if (startNode is null || endNode is null)
            return false;
        int startOffset = fromStart && from == low && _start.Depth == level + 1 ? Math.Clamp(_start.Offset, 0, LengthOf(startNode)) : 0;
        int endOffset = toEnd && to == high && _end.Depth == level + 1 ? Math.Clamp(_end.Offset, 0, LengthOf(endNode)) : LengthOf(endNode);
        bool whole = from == first && startOffset == 0 && !(fromStart && from == low && _start.Depth > level + 1) &&
            to == lastSlot && endOffset == LengthOf(endNode) && !(toEnd && to == high && _end.Depth > level + 1);
        return Answer(provider, new SelectionPart(container, whole, startNode, startOffset, endNode, endOffset), content);
    }

    /// <summary>Asks a container for the content of its part; true if it wrote it.</summary>
    private bool Ask(Node container, Func<SelectionPart, SelectionContent, bool> provider, bool onFrom, bool onTo, SelectionContent content)
    {
        Node? firstInside = FirstUnit(container, forward: true);
        Node? lastInside = FirstUnit(container, forward: false);
        if (firstInside is null || lastInside is null)
            return false;
        bool whole = (!onFrom || Compare(_start, EdgeOf(firstInside, forward: true)) <= 0) &&
            (!onTo || Compare(_end, EdgeOf(lastInside, forward: false)) >= 0);

        // An end in a list item is given as the participant there if it exists, else as the list.
        Node first = firstInside, last = lastInside;
        int startOffset = 0, endOffset = LengthOf(lastInside);
        if (onFrom)
        {
            if (ResolveLive(_start, out Node node, out int offset))
                (first, startOffset) = (node, offset);
            else
                (first, startOffset) = (_start.Node!, 0);
        }

        if (onTo)
        {
            if (ResolveLive(_end, out Node node, out int offset))
                (last, endOffset) = (node, offset);
            else
                (last, endOffset) = (_end.Node!, 0);
        }

        return Answer(provider, new SelectionPart(container, whole, first, startOffset, last, endOffset), content);
    }

    private bool Answer(Func<SelectionPart, SelectionContent, bool> provider, in SelectionPart part, SelectionContent content)
    {
        int mark = content.Length;
        if (_emitted)
            content.Append("\n");
        int before = content.Length;
        if (!provider(part, content))
        {
            content.Truncate(mark);
            return false;
        }

        if (content.Length == before)
            content.Truncate(mark); // It set other formats only: no separator for nothing.
        else
            _emitted = true;
        return true;
    }
}
