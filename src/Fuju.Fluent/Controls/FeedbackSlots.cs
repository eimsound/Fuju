using Fuju.Accessibility;

namespace Fuju.Fluent;

/// <summary>The slots of dialogs, info bars, teaching tips and toasts.</summary>
internal static class FeedbackSlots
{
    /// <summary>Whether there is nothing to show: no slot, or an empty text.</summary>
    public static bool IsBlank(ContentSlot? slot) => slot is null || (slot.IsText && slot.Name is "");

    /// <summary>
    /// Names a node that does not take its name from its content (a dialog, a status) by a slot: its text or given name,
    /// or else the text inside the node that shows it.
    /// </summary>
    public static void NameBy(Node node, ContentSlot? slot, Node? shown)
    {
        if (slot is null || shown is null)
            return;
        if (slot.IsText || slot.Name is not null)
            node.AccessibleName(slot);
        else
            node.LabelledBy(shown);
    }
}
