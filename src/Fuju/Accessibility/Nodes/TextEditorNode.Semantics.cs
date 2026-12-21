using Fuju.Accessibility;
using Fuju.Editing;
using Fuju.Typography;

namespace Fuju;

// A text field: its text (not a password's), placeholder, selection and lines; setting its value or replacing its
// selection edits as typing does, so the change reaches the application's handler and the undo history. Under an output
// transformation it is read as it is shown: the text, the selection and the lines are the display's. Inline objects read
// as their alternative texts; words cannot say which object is meant, so a text that holds one takes no new value whole.
public sealed partial class TextEditorNode
{
    private EditorTextSource? _semanticSource;

    /// <inheritdoc/>
    protected internal override SemanticRole SemanticRoleHint =>
        IsPassword ? SemanticRole.PasswordInput : IsMultiline ? SemanticRole.MultilineTextInput : SemanticRole.TextInput;

    /// <inheritdoc/>
    protected internal override SemanticText? SemanticText => _semanticSource ??= new EditorTextSource(this);

    /// <inheritdoc/>
    protected internal override void DescribeSemantics(SemanticsBuilder semantics)
    {
        if (!IsPassword)
            semantics.Value(_editor.TransformsOutput ? _editor.Display.ParagraphText(0).ToString() : _editor.Document.Inlines?.ToPlainText() ?? Text);
        if (_placeholder.Length > 0)
            semantics.Placeholder(_placeholder);
        if (IsMultiline)
            semantics.Properties.Flags |= SemanticFlags.Multiline;
        if (_header is { IsVisible: true } header)
            semantics.LabelledBy(header); // As WinUI's Header names its TextBox; an application's .LabelledBy applies after.
        if (ValidationDescription() is { } described)
            semantics.Description(described); // The message first, then the help text (Fluent 2's aria-describedby order).
        else if (_description is { IsVisible: true } description)
            semantics.DescribedBy(description);
        if (_validation.State == ValidationState.Error)
            semantics.Invalid();
        int anchor = _editor.Anchor, caret = _editor.Caret;
        semantics.TextSelection(_editor.ToShown(anchor, end: anchor > caret), _editor.ToShown(caret, end: caret > anchor))
            .Actions(SemanticActions.SetTextSelection);
        if (IsReadOnly)
            semantics.ReadOnly();
        else
            semantics.Actions(HoldsObjects ? SemanticActions.ReplaceSelectedText : SemanticActions.SetValue | SemanticActions.ReplaceSelectedText);
    }

    // A composition can temporarily cover every token in the document.
    private bool HoldsObjects => _editor.Document.Inlines is { Occurrences.Count: > 0 } or { IsComposing: true };

    /// <inheritdoc/>
    protected internal override bool PerformSemanticAction(in SemanticActionRequest request)
    {
        switch (request.Action)
        {
            case SemanticAction.SetTextSelection:
            {
                int length = _editor.Document.Length;
                _editor.Select(Math.Clamp(_editor.ToValue(request.SelectionAnchor), 0, length), Math.Clamp(_editor.ToValue(request.SelectionFocus), 0, length));
                return true;
            }

            case SemanticAction.SetValue when request.Text is { } text && !IsReadOnly && !HoldsObjects:
                _editor.Replace(0, _editor.Document.Length, text, EditKind.Other);
                return true;

            case SemanticAction.ReplaceSelectedText when request.Text is { } text && !IsReadOnly:
                _editor.Insert(text, EditKind.Other);
                return true;

            default:
                return false;
        }
    }

    private sealed class EditorTextSource(TextEditorNode node) : TextLayoutSemanticText
    {
        protected override TextLayout? Layout => node._editor.Layout;

        protected override Point Origin
        {
            get
            {
                // A float: a document far taller than a float places exactly shows its bounds a pixel off down there.
                Edges padding = node.ResolvedPadding;
                return new Point(node.ViewportLeft(padding, node.IsRightToLeft) - node._scrollX, node.FrameTop + padding.Top - (float)node._scrollY);
            }
        }

        protected internal override (int First, int Last) ExposedParagraphs
        {
            get
            {
                if (node._editor.Layout is not { } layout)
                    return (0, 0);
                if (!layout.IsLazy)
                    return (0, layout.ParagraphCount);

                // A lazily shaped document exposes the lines of the chunks in view (as many as are nodes), not a million:
                // listing them all would shape them all. Moving the view moves the lines exposed.
                int count = layout.ParagraphCount;
                int first = count == 0 ? 0 : layout.ParagraphAtY(node._scrollY) / ChunkSize * ChunkSize;
                int last = count == 0 ? 0 : Math.Min(count, ((layout.ParagraphAtY(node._scrollY + node._contentSize.Height) / ChunkSize) + 1) * ChunkSize);
                return (first, last);
            }
        }

        internal override TextBreaker Breaker => node._editor.Breaker;

        internal override bool IsOneWord => node.IsPassword;

        protected internal override string? ObjectText(int index)
        {
            if (node._editor.Document.Inlines is not { } inlines)
                return null;
            int at = inlines.FirstOccurrence(index);
            return at < inlines.Occurrences.Count && inlines.Occurrences[at] is { } occurrence && occurrence.Index == index
                ? occurrence.Token.AlternativeText
                : null;
        }
    }
}
