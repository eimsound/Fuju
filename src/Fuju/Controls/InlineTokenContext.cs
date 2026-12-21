using Fuju.Editing;

namespace Fuju;

/// <summary>
/// The token and removal action for one occurrence in one editor. The editor passes this context to the
/// function that creates the node for that occurrence.
/// </summary>
/// <remarks>
/// Removing the occurrence or unmounting the editor invalidates this context permanently.
/// Undoing a deletion creates a fresh context for the restored occurrence.
/// </remarks>
public sealed class InlineTokenContext : Observable
{
    private readonly InlineOccurrence _occurrence;
    private TextEditorNode.InlineTokenView? _view;

    internal InlineTokenContext(TextEditorNode.InlineTokenView view, InlineOccurrence occurrence)
    {
        _view = view;
        _occurrence = occurrence;
    }

    /// <summary>The token.</summary>
    public InlineToken Token => _occurrence.Token;

    /// <summary>
    /// Whether this context is still attached and its editor allows changes outside composition.
    /// Bind a remove button with <c>.Enabled(() => item.CanRemove)</c>. A disabled editor also disables
    /// its children independently of this property.
    /// </summary>
    public bool CanRemove => Get(ref _view) is { CanEdit: true };

    /// <summary>
    /// Removes only this occurrence in one undo step. The selection moves with the text.
    /// </summary>
    /// <returns>False if the context is stale or the editor cannot make the change.</returns>
    public bool TryRemove() => _view is { } view && view.TryRemove(_occurrence);

    /// <summary>Makes callbacks retained by the application harmless after removal.</summary>
    internal void Unbind() => Set(ref _view, null);
}
