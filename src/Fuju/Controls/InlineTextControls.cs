using Fuju.Typography;

namespace Fuju;

public static partial class UI
{
    /// <summary>Shows a snapshot of text and tokens. Each token is an inline object with its own node.</summary>
    /// <param name="fragment">The text and tokens in reading order.</param>
    /// <param name="render">Creates a fresh node for each occurrence, even when the same token occurs twice.</param>
    public static TextNode Text(InlineFragment fragment, Func<InlineToken, Node> render)
    {
        ArgumentNullException.ThrowIfNull(fragment);
        ArgumentNullException.ThrowIfNull(render);
        var spans = new TextSpan[fragment.Segments.Count];
        for (int i = 0; i < spans.Length; i++)
        {
            InlineSegment part = fragment.Segments[i];
            spans[i] = part.Token is { } token ? InlineObject(render(token), token.AlternativeText) : Span(part.Text);
        }

        return Text(spans);
    }

    /// <summary>A single-line editor with interactive inline objects, such as the recipients of a message.</summary>
    /// <param name="document">A single-line document. Several editors can share it.</param>
    /// <param name="render">Creates a fresh node for each occurrence in this editor.</param>
    /// <exception cref="ArgumentException">The document allows line breaks.</exception>
    public static TextEditorNode TextField(InlineDocument document, Func<InlineTokenContext, Node> render) =>
        InlineField(document, render, multiline: false);

    /// <summary>A multi-line editor with interactive inline objects, such as mentions in a message.</summary>
    /// <param name="document">A multi-line document. Several editors can share it.</param>
    /// <param name="render">Creates a fresh node for each occurrence in this editor.</param>
    /// <exception cref="ArgumentException">The document is single-line.</exception>
    public static TextEditorNode TextArea(InlineDocument document, Func<InlineTokenContext, Node> render) =>
        InlineField(document, render, multiline: true);

    private static TextEditorNode InlineField(InlineDocument document, Func<InlineTokenContext, Node> render, bool multiline)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(render);
        if (document.IsSingleLine == multiline)
            throw new ArgumentException("Use TextField for a single-line document and TextArea for a multi-line one.", nameof(document));
        TextEditorNode node = CreateField(multiline, password: false, document.Store);
        node.InitializeInlineView(render);
        return node;
    }
}

public sealed partial class TextEditorNode
{
    /// <summary>
    /// Replaces a range in an inline editor with one token. For example, replace a typed mention with the
    /// person the user chose. Undo restores the typed text and the original selection.
    /// </summary>
    /// <param name="start">The first UTF-16 offset to replace.</param>
    /// <param name="end">The offset just after the range. Pass the same offset twice to insert.</param>
    /// <param name="token">The token to insert.</param>
    /// <returns>Whether the edit was made. The same conditions apply as for <see cref="TryReplace"/>.</returns>
    public bool TryReplaceToken(int start, int end, InlineToken token) =>
        TryReplace(start, end, new InlineFragment(InlineSegment.FromToken(token)));

    /// <summary>Replaces a range in an inline editor in one undo step. The caret goes just after the insertion.</summary>
    /// <param name="start">The first UTF-16 offset to replace. Each token counts as one.</param>
    /// <param name="end">The offset just after the range. Pass the same offset twice to insert.</param>
    /// <param name="fragment">The text and tokens to insert, or <see cref="InlineFragment.Empty"/> to delete.</param>
    /// <returns>False if disabled, read-only, blocked by a composition or the whole insertion would not fit.</returns>
    /// <exception cref="InvalidOperationException">The editor does not edit an <see cref="InlineDocument"/>.</exception>
    public bool TryReplace(int start, int end, InlineFragment fragment)
    {
        ArgumentNullException.ThrowIfNull(fragment);
        if (Document.Inlines is not { } inlines)
            throw new InvalidOperationException("Replacing a fragment requires an inline document.");
        inlines.CheckRange(start, end);
        if (!IsEffectivelyEnabled)
            return false;

        // A box out of the tree follows its document for the edit only.
        bool follow = !_following;
        FollowDocument(true);
        try
        {
            return _editor.TryReplace(start, end, fragment);
        }
        finally
        {
            if (follow && !IsMounted)
                FollowDocument(false);
        }
    }

    private void RequirePlainText()
    {
        if (Document.Inlines is not null)
            throw new InvalidOperationException("A string cannot carry inline tokens. Edit the document with a fragment.");
    }
}
