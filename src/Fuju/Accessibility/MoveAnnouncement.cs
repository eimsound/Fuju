namespace Fuju.Accessibility;

/// <summary>
/// Tells a screen reader that the user moved an item among its siblings, by keyboard or by dragging: the item's name and
/// its new place, "Revenue, Moved to position 2 of 5" (<see cref="ControlStrings.MovedToPosition"/>). The focus stays
/// where it was, so nothing else says that the key did anything. Every control that reorders announces through here, once
/// the order has changed, so that a move the application refused is not announced.
/// </summary>
internal static class MoveAnnouncement
{
    /// <summary>Announces a move, politely; nothing where the window has no accessibility.</summary>
    /// <param name="owner">The control the item is in: its window announces, in the language at the control.</param>
    /// <param name="name">What the item is called, or null or empty to take the text inside <paramref name="item"/>.</param>
    /// <param name="item">The node that shows the item, if there is one.</param>
    /// <param name="index">The item's new index, from 0.</param>
    /// <param name="count">The number of items it is among.</param>
    public static void Announce(Node owner, string? name, Node? item, int index, int count)
    {
        if (!SemanticTree.IsSupported || owner.Host is not { Semantics: not null } host)
            return;
        if (string.IsNullOrEmpty(name) && item is not null)
            name = SemanticTree.PlainText(item);
        string place = Reactive.Untracked(() => ControlStrings.At(owner)).MovedToPosition(index + 1, count);
        host.Announce(string.IsNullOrEmpty(name) ? place : string.Concat(name, ", ", place));
    }
}
