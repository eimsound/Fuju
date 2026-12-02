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

    /// <summary>Whether a node holds selectable content: text, or a node with a participant attached.</summary>
    internal static bool IsParticipant(Node node) => node is TextNode || node.SelectionMarker is NodeSelection { Participant: not null };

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
    /// its own, or a control that takes presses.
    /// </summary>
    internal static bool IsBlocked(Node node) =>
        !node.IsVisible || node.IsExiting ||
        node.SelectionMarker is NodeSelection { Excluded: true } or NodeSelection { Area.IsOfOne: false } ||
        TakesPresses(node);

    /// <summary>
    /// The area a node is in: the nearest area at or above it, stopping at an excluded subtree or a control that takes
    /// presses. An area of one (<c>.Selectable()</c>) makes way for an area around it.
    /// </summary>
    internal static SelectionArea? FindArea(Node node)
    {
        SelectionArea? ofOne = null;
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (n.SelectionMarker is NodeSelection marker)
            {
                if (marker.Excluded)
                    return ofOne;
                if (marker.Area is { } area)
                {
                    if (!area._ofOne)
                        return area;
                    ofOne ??= area;
                }
            }

            if (n != node && TakesPresses(n))
                return ofOne;
        }

        return ofOne;
    }

    /// <summary>The number of positions after the first in a participant.</summary>
    internal static int LengthOf(Node participant) =>
        participant is TextNode text ? text.Content.Length : Math.Max(0, ParticipantOf(participant)?.Length ?? 0);

    /// <summary>The first participant at or inside a node, going forward or back; null if there is none.</summary>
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

    /// <summary>The participant after (or before) one, in the area's order; null at the area's end.</summary>
    private Node? NextParticipant(Node participant, bool forward)
    {
        if (!BuildPath(participant, _pathA))
            return null;
        for (int d = _pathA.Count - 2; d >= 0; d--)
        {
            Node parent = _pathA[d];
            ReadOnlySpan<Node> children = parent.Children;
            int index = parent.IndexOfChild(_pathA[d + 1]);
            if (index < 0)
                return null;
            for (int i = forward ? index + 1 : index - 1; i >= 0 && i < children.Length; i += forward ? 1 : -1)
            {
                Node child = children[i];
                if (!IsBlocked(child) && FirstParticipant(child, forward) is { } found)
                    return found;
            }
        }

        return null;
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
    private int Compare(in SelectionEndpoint a, in SelectionEndpoint b) =>
        a.Node == b.Node ? a.Offset.CompareTo(b.Offset) : CompareNodes(a.Node!, b.Node!);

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
    /// <summary>The area on the node (<c>.SelectionArea()</c>, or <c>.Selectable()</c> on a text).</summary>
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
