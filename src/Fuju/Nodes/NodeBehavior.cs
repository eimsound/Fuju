namespace Fuju;

/// <summary>
/// A behaviour attached to a node that must know when the node enters and leaves its window. Hangs off
/// <see cref="Interaction.Behavior"/>; drag and drop is the one implementation. (What follows the pointer during a
/// press is <see cref="Interaction.Tracker"/>.)
/// </summary>
/// <remarks>
/// The node calls it through virtual methods of this abstract type, so an application that never attaches a behaviour
/// constructs no subclass and carries no code of one: the calls in <see cref="Node"/> stay null checks.
/// </remarks>
internal abstract class NodeBehavior
{
    /// <summary>The node was mounted into a window's tree, before its children.</summary>
    public abstract void Mounted(Node node, WindowHost host);

    /// <summary>The node is leaving its window's tree, after its children.</summary>
    public abstract void Unmounted(Node node);
}
