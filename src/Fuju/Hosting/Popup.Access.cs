namespace Fuju;

public sealed partial class PopupNode
{
    /// <summary>
    /// The innermost popup whose content's code is running: a handler in it (a click on a button inside a flyout, say),
    /// its content's <c>Build</c>, a binding in it or an <c>await</c> continuation in its scope; <see langword="null"/> when
    /// the code does not run for a popup's content.
    /// </summary>
    /// <example><c>Button("Done", () =&gt; PopupNode.Current?.Close())</c> inside <c>.Flyout(...)</c>.</example>
    public static PopupNode? Current => WindowHost.Handling?.PopupNode ?? Scope.Current?.Host?.PopupNode;

    /// <summary>The popup whose content a node is in (the innermost one), or <see langword="null"/> when it is in none or not mounted.</summary>
    public static PopupNode? Of(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.Host?.PopupNode;
    }

    /// <summary>
    /// Closes the popup as the user dismissing it would: it closes now, stays closed until its condition stops holding,
    /// and <see cref="PopupOptions.Dismissed"/> is called so that the application updates the condition's state (a
    /// flyout or a menu does that itself). Does nothing while it is not open.
    /// </summary>
    public void Close()
    {
        if (Opened is { IsClosed: false } popup && popup.Owner is { } owner)
            owner.Popups.Dismiss(popup);
    }
}
