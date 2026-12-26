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

/// <summary>
/// How a lazy list tells the selection that its items changed or that it left its window: positions in a list are its
/// items' indices, which follow the list's source. Installed by the first selection area, so an application that
/// selects nothing carries none of the code.
/// </summary>
internal abstract class ListSelection
{
    public static ListSelection? Installed { get; set; }

    /// <summary>
    /// The list installed a new version of its source: old item <c>i</c> is now <c>newOf[i]</c>, or gone if that is negative.
    /// </summary>
    public abstract void SourceChanged(ListNode list, ReadOnlySpan<int> newOf, int count);

    /// <summary>The list entered a window's tree, before its items are built.</summary>
    public abstract void Mounted(ListNode list);

    /// <summary>The list is leaving its window's tree; an item of another list it is in is still that list's item.</summary>
    public abstract void Unmounted(ListNode list);
}
