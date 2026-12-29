namespace Fuju;

public static partial class Modifiers
{
    /// <summary>
    /// Names the node by a slot: its text, or the name given with its content, following it if it is tracked. Content
    /// without a name leaves the node as it is, named by the text inside it.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="slot">The slot.</param>
    public static T AccessibleName<T>(this T node, ContentSlot slot)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(slot);
        if (slot.TrackedName is { } read)
            return node.AccessibleName(read);
        return slot.Name is { } name ? node.AccessibleName(name) : node;
    }
}
