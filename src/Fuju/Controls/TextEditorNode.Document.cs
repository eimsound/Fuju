namespace Fuju;

public sealed partial class TextEditorNode
{
    private readonly bool _external;
    private bool _following = true;
    private int _seenVersion;

    /// <summary>
    /// The document the text box edits: the one it was given (<c>TextArea(document)</c>), or its own for a text box
    /// bound to a string or holding its text. Internal: a single-line field's own document must not be handed line
    /// breaks from code, and an application that wants the document form holds the document it gave.
    /// </summary>
    internal TextDocument Document => _editor.Owner;

    /// <summary>
    /// A text area over an application's document stops following it while it is out of the tree (the document drops it
    /// from its list of editors to update), and catches up when it comes back. Undo steps it made still name it, for the
    /// selection they restore, until they leave the history.
    /// </summary>
    private void FollowDocument(bool follow)
    {
        if (!_external || follow == _following)
            return;
        _following = follow;
        if (follow)
        {
            _editor.Reattach(_seenVersion);
        }
        else
        {
            _seenVersion = _editor.Owner.CurrentVersion;
            _editor.Detach();
        }
    }

    /// <summary>Scrolls the text inside the box, in layout coordinates.</summary>
    private void ScrollTo(float x, double y)
    {
        _scrollX = x;
        _scrollY = y;
        InvalidateLayout();
    }
}

public static partial class UI
{
    /// <summary>
    /// A multi-line text box that edits a <see cref="TextDocument"/> in place, for large documents: a keystroke changes
    /// one line of the document and nothing is rebuilt as a string. The document reports each change
    /// (<see cref="TextDocument.TextChanged"/>) and is tracked state; its undo history is shared by every text area showing
    /// it. <c>TextArea(() => Notes, v => Notes = v)</c> remains the simple form for text of ordinary size.
    /// </summary>
    /// <param name="document">The document; several text areas may show the same one.</param>
    /// <example><c>TextArea(notes).Height(400)</c>, with <c>var notes = new TextDocument(File.ReadAllText(path))</c></example>
    /// <remarks>
    /// A text area whose height is bounded shapes only the lines in view (and those the caret and the selection reach);
    /// the others count at an estimated height until they scroll into view, so opening a document of a million lines
    /// shapes a screenful.
    /// </remarks>
    public static TextEditorNode TextArea(TextDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var node = new TextEditorNode(multiline: true, password: false, document);
        node.Style(node.Look.Field);
        node.MinimumHeight = node.Look.MinHeight;
        node.MinimumWidth = node.Look.MinWidth;
        return node;
    }
}
