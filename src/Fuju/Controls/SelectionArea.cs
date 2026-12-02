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
/// </remarks>
public sealed partial class SelectionArea
{
    private readonly Node _node;
    private bool _ofOne;

    // The selection: where it started and where it ends, and the two in document order. No node: no selection.
    private SelectionEndpoint _anchor;
    private SelectionEndpoint _focus;
    private SelectionEndpoint _start;
    private SelectionEndpoint _end;
    private bool _forward = true;

    internal SelectionArea(Node node, bool ofOne)
    {
        _node = node;
        _ofOne = ofOne;
        TextMembership.Installed ??= AreaMembership.Instance;
    }

    /// <summary>The selection area a node is in (the one on the node itself, if it has one), or <see langword="null"/>.</summary>
    /// <param name="node">The node: a text, a container or the area's own node.</param>
    /// <remarks>
    /// Text made selectable with <c>.Selectable()</c> inside a <c>.SelectionArea()</c> is part of that area, which is
    /// what this returns for it.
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

    /// <summary>Whether the area was made by <c>.Selectable()</c>, which makes way for an area around it.</summary>
    internal bool IsOfOne => _ofOne;

    /// <summary>The area that acts for this one: an area of one inside a <c>.SelectionArea()</c> is part of that area.</summary>
    internal SelectionArea Effective => _ofOne ? FindArea(_node) ?? this : this;

    internal SelectionEndpoint Anchor => _anchor;

    internal SelectionEndpoint Focus => _focus;

    /// <summary>The selected text as it is copied, with a line break between participants; empty when nothing is selected.</summary>
    public string GetText()
    {
        if (!HasSelection)
            return "";
        var content = new SelectionContent();
        GetContent(content);
        return content.GetText();
    }

    /// <summary>Selects everything in the area.</summary>
    public void SelectAll()
    {
        if (FirstParticipant(_node, forward: true) is not { } first || FirstParticipant(_node, forward: false) is not { } last)
            return;
        SetEndpoints(new SelectionEndpoint(first, 0), new SelectionEndpoint(last, LengthOf(last)));
    }

    /// <summary>Selects nothing.</summary>
    public void Clear()
    {
        if (_focus.Node is null)
            return;
        SelectionEndpoint start = _start, end = _end;
        _anchor = _focus = _start = _end = default;
        _forward = true;
        ApplyBetween(start, end);
    }

    /// <summary>Puts the selection on the clipboard, with the formats participants and containers supplied.</summary>
    /// <returns>Whether there was a selection to copy and a clipboard to put it on.</returns>
    public bool Copy()
    {
        if (!HasSelection || _node.Host?.Clipboard is not { } clipboard)
            return false;
        var content = new SelectionContent();
        GetContent(content);
        _ = clipboard.SetContentAsync(content.ToClipboard());
        return true;
    }

    /// <summary>Selects from <paramref name="anchor"/> to <paramref name="focus"/> inside one participant of the area.</summary>
    internal void SelectIn(Node participant, int anchor, int focus)
    {
        int length = LengthOf(participant);
        SetEndpoints(new SelectionEndpoint(participant, Math.Clamp(anchor, 0, length)), new SelectionEndpoint(participant, Math.Clamp(focus, 0, length)));
    }

    /// <summary>
    /// Moves the selection to new ends and tells the participants whose part changed: those between the old and the
    /// new start, and between the old and the new end. Everything else keeps its part.
    /// </summary>
    internal void SetEndpoints(SelectionEndpoint anchor, SelectionEndpoint focus)
    {
        if (anchor.Node is null || focus.Node is null)
        {
            Clear();
            return;
        }

        if (anchor.Equals(_anchor) && focus.Equals(_focus))
            return;
        bool had = _focus.Node is not null;
        SelectionEndpoint oldStart = _start, oldEnd = _end;
        bool oldValid = had && Contains(oldStart.Node!) && Contains(oldEnd.Node!);
        _anchor = anchor;
        _focus = focus;
        _forward = Compare(anchor, focus) <= 0;
        _start = _forward ? anchor : focus;
        _end = _forward ? focus : anchor;
        if (!had)
        {
            ApplyBetween(_start, _end);
            return;
        }

        if (!oldValid)
        {
            ApplyAll();
            return;
        }

        // An end that did not move is told again all the same: which end is the caret may have changed.
        ApplyRegion(oldStart, _start);
        ApplyRegion(oldEnd, _end);
    }

    /// <summary>Tells the participants between where an end was and where it is now their part.</summary>
    private void ApplyRegion(in SelectionEndpoint was, in SelectionEndpoint now)
    {
        if (was.Equals(now))
        {
            ApplyTo(now.Node!, inside: false);
            return;
        }

        bool before = Compare(was, now) <= 0;
        ApplyBetween(before ? was : now, before ? now : was);
    }

    /// <summary>The start of the area's first participant: where a caret is when nothing was selected.</summary>
    private SelectionEndpoint AreaStart() => FirstParticipant(_node, forward: true) is { } first ? new SelectionEndpoint(first, 0) : default;

    // ---- Following the tree ----

    /// <summary>A participant's text changed: an end in it follows the edit, and its part is worked out again.</summary>
    internal void OnTextEdited(TextNode text, int start, int removed, int inserted)
    {
        bool holdsAnchor = _anchor.Node == text, holdsFocus = _focus.Node == text;
        bool wasInside = !holdsAnchor && !holdsFocus && Inside(text);
        if (holdsAnchor && holdsFocus && start == 0 && removed > 0 && Math.Max(_anchor.Offset, _focus.Offset) <= removed)
        {
            _anchor = _focus = new SelectionEndpoint(text, 0); // Everything selected was replaced.
        }
        else
        {
            if (holdsAnchor)
                _anchor = new SelectionEndpoint(text, SelectableText.Follow(_anchor.Offset, start, removed, inserted));
            if (holdsFocus)
                _focus = new SelectionEndpoint(text, SelectableText.Follow(_focus.Offset, start, removed, inserted));
        }

        if (holdsAnchor || holdsFocus)
        {
            if (holdsAnchor && holdsFocus)
                _forward = _anchor.Offset <= _focus.Offset;
            _start = _forward ? _anchor : _focus;
            _end = _forward ? _focus : _anchor;
        }

        ApplyTo(text, wasInside);
    }

    /// <summary>A participant is leaving the tree: a selection that ends in it is dropped, since the end is gone.</summary>
    internal void OnParticipantUnmounted(Node participant)
    {
        if (_anchor.Node == participant || _focus.Node == participant || _dragStart.Node == participant || _dragEnd.Node == participant)
        {
            _dragging = false;
            _dragStart = _dragEnd = default;
            Clear();
        }
    }

    /// <summary>The area's own node is leaving the tree: everything it points into is leaving with it.</summary>
    internal void OnUnmounted()
    {
        _anchor = _focus = _start = _end = _dragStart = _dragEnd = default;
        _forward = true;
        _dragging = false;
        StopEdgeScrolling();
    }

    /// <summary>A participant entered the tree inside the area: it takes the part of the selection where it now is.</summary>
    internal void Restore(Node participant)
    {
        if (_start.Node is null || !Contains(participant))
            return;
        ApplyTo(participant, Inside(participant));
    }

    /// <summary>Whether a participant other than the selection's ends lies between them.</summary>
    private bool Inside(Node participant) =>
        _start.Node is { } start && participant != start && participant != _end.Node &&
        CompareNodes(participant, start) > 0 && CompareNodes(participant, _end.Node!) < 0;

    // ---- Telling participants their part ----

    private bool _inside;

    /// <summary>Tells every participant from <paramref name="from"/> to <paramref name="to"/> (in order) its part of the selection.</summary>
    private void ApplyBetween(in SelectionEndpoint from, in SelectionEndpoint to)
    {
        if (!BuildPath(from.Node!, _from) || !BuildPath(to.Node!, _to))
        {
            ApplyAll();
            return;
        }

        _inside = Inside(from.Node!);
        Visit(_node, 0, onFrom: true, onTo: true);
    }

    /// <summary>Tells every participant in the area its part: after the tree changed under the selection's ends.</summary>
    private void ApplyAll()
    {
        if ((_start.Node is { } start && !Contains(start)) || (_end.Node is { } end && !Contains(end)))
            _anchor = _focus = _start = _end = default;
        _from.Clear();
        _to.Clear();
        _inside = false;
        Visit(_node, 0, onFrom: false, onTo: false);
    }

    private void Visit(Node node, int depth, bool onFrom, bool onTo)
    {
        if (IsParticipant(node))
        {
            Apply(node);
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

    /// <summary>Tells a participant its part, the walk having worked out whether it lies between the ends.</summary>
    private void Apply(Node participant)
    {
        bool isStart = participant == _start.Node, isEnd = participant == _end.Node;
        ApplyTo(participant, _inside);
        if (isStart)
            _inside = true;
        if (isEnd)
            _inside = false;
    }

    private void ApplyTo(Node participant, bool inside)
    {
        int length = LengthOf(participant);
        bool isStart = participant == _start.Node, isEnd = participant == _end.Node;
        int start, end;
        if (isStart || isEnd)
        {
            start = isStart ? Math.Clamp(_start.Offset, 0, length) : 0;
            end = isEnd ? Math.Clamp(_end.Offset, 0, length) : length;
        }
        else
        {
            start = 0;
            end = inside ? length : 0;
        }

        if (participant is TextNode text)
        {
            bool holdsAnchor = participant == _anchor.Node, holdsFocus = participant == _focus.Node;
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
}

/// <summary>An end of a selection: a participant node and a position in it.</summary>
internal readonly struct SelectionEndpoint : IEquatable<SelectionEndpoint>
{
    public SelectionEndpoint(Node? node, int offset)
    {
        Node = node;
        Offset = offset;
    }

    /// <summary>The participant, or null for no selection.</summary>
    public Node? Node { get; }

    /// <summary>The position in it.</summary>
    public int Offset { get; }

    public bool Equals(SelectionEndpoint other) => ReferenceEquals(Node, other.Node) && Offset == other.Offset;

    public override bool Equals(object? obj) => obj is SelectionEndpoint other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Node, Offset);

    public static bool operator ==(SelectionEndpoint left, SelectionEndpoint right) => left.Equals(right);

    public static bool operator !=(SelectionEndpoint left, SelectionEndpoint right) => !left.Equals(right);
}
