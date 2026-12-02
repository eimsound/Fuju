namespace Fuju;

// What a selection copies as: each participant's part in order, a line break between two participants, and a
// container that supplies its own content answering for everything inside it.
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
            if (length == 0)
                return;
            int start = onFrom ? Math.Clamp(_start.Offset, 0, length) : 0;
            int end = onTo ? Math.Clamp(_end.Offset, start, length) : length;
            if (_emitted)
                content.Append("\n");
            _emitted = true;
            if (node is TextNode text)
                content.Append(text.TextIn(start, end));
            else if (end > start)
                ParticipantOf(node)!.GetContent(start, end, content);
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

    /// <summary>Asks a container for the content of its part; true if it wrote it.</summary>
    private bool Ask(Node container, Func<SelectionPart, SelectionContent, bool> provider, bool onFrom, bool onTo, SelectionContent content)
    {
        Node? firstInside = FirstParticipant(container, forward: true);
        Node? lastInside = FirstParticipant(container, forward: false);
        Node? first = onFrom ? _start.Node : firstInside;
        Node? last = onTo ? _end.Node : lastInside;
        if (first is null || last is null)
            return false;
        int startOffset = onFrom ? Math.Clamp(_start.Offset, 0, LengthOf(first)) : 0;
        int endOffset = onTo ? Math.Clamp(_end.Offset, 0, LengthOf(last)) : LengthOf(last);
        bool whole = first == firstInside && startOffset == 0 && last == lastInside && endOffset == LengthOf(last);
        int mark = content.Length;
        if (_emitted)
            content.Append("\n");
        int before = content.Length;
        if (!provider(new SelectionPart(container, whole, first, startOffset, last, endOffset), content))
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
