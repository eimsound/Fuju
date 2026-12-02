namespace Fuju;

public abstract partial class Node
{
    /// <summary>What the node is to text selection, if anything (<c>.SelectionArea()</c>, <c>.SelectionParticipant(...)</c>).</summary>
    internal SelectionMarker? SelectionMarker
    {
        get => _extras?.Selection;
        set => Extras.Selection = value;
    }
}

/// <summary>
/// What a node is to text selection: an area, an excluded subtree, a participant, a container that supplies its own
/// content. Set by the selection modifiers; the node calls it through this abstract type when it enters and leaves its
/// window, so an application that selects nothing carries none of the code.
/// </summary>
internal abstract class SelectionMarker
{
    /// <summary>The node was mounted into a window's tree, before its children.</summary>
    public abstract void Mounted(Node node);

    /// <summary>The node is leaving its window's tree, after its children; it is still in its parent.</summary>
    public abstract void Unmounted(Node node);
}
