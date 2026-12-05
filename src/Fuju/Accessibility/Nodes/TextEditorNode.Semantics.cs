using Fuju.Accessibility;
using Fuju.Editing;
using Fuju.Typography;

namespace Fuju;

// A text field: its text (not a password's), placeholder, selection and lines; setting its value or replacing its
// selection edits as typing does, so the change reaches the application's handler and the undo history.
public sealed partial class TextEditorNode
{
    private EditorTextSource? _semanticSource;

    /// <inheritdoc/>
    protected internal override SemanticRole SemanticRoleHint =>
        IsPassword ? SemanticRole.PasswordInput : IsMultiline ? SemanticRole.MultilineTextInput : SemanticRole.TextInput;

    internal override SemanticTextSource? SemanticTextLayout => _semanticSource ??= new EditorTextSource(this);

    /// <inheritdoc/>
    protected internal override void DescribeSemantics(SemanticsBuilder semantics)
    {
        if (!IsPassword)
            semantics.Value(Text);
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
        semantics.TextSelection(_editor.Anchor, _editor.Caret).Actions(SemanticActions.SetTextSelection);
        if (IsReadOnly)
            semantics.ReadOnly();
        else
            semantics.Actions(SemanticActions.SetValue | SemanticActions.ReplaceSelectedText);
    }

    /// <inheritdoc/>
    protected internal override bool PerformSemanticAction(in SemanticActionRequest request)
    {
        switch (request.Action)
        {
            case SemanticAction.SetTextSelection:
            {
                int length = _editor.Document.Length;
                _editor.Select(Math.Clamp(request.SelectionAnchor, 0, length), Math.Clamp(request.SelectionFocus, 0, length));
                return true;
            }

            case SemanticAction.SetValue when request.Text is { } text && !IsReadOnly:
                _editor.Replace(0, _editor.Document.Length, text, EditKind.Other);
                return true;

            case SemanticAction.ReplaceSelectedText when request.Text is { } text && !IsReadOnly:
                _editor.Insert(text, EditKind.Other);
                return true;

            default:
                return false;
        }
    }

    private sealed class EditorTextSource(TextEditorNode node) : SemanticTextSource
    {
        public override TextLayout? Layout => node._editor.Layout;

        public override string DisplayText
        {
            get
            {
                if (!node.IsPassword)
                    return node.Text;
                // The mask the field shows: one bullet per character, nothing for the second half of a surrogate pair.
                TextSource display = node._editor.Display;
                var text = new System.Text.StringBuilder(display.TotalLength);
                for (int p = 0; p < display.ParagraphCount; p++)
                {
                    text.Append(display.ParagraphText(p));
                    text.Append('\n', display.SeparatorLength(p));
                }

                return text.ToString();
            }
        }

        public override Point Origin
        {
            get
            {
                // A float: a document far taller than a float places exactly shows its bounds a pixel off down there.
                Edges padding = node.ResolvedPadding;
                return new Point(node.ViewportLeft(padding, node.IsRightToLeft) - node._scrollX, node.FrameTop + padding.Top - (float)node._scrollY);
            }
        }

        public override (int First, int Last) RunParagraphs(TextLayout layout)
        {
            if (!layout.IsLazy)
                return (0, layout.ParagraphCount);

            // A lazily shaped document exposes the lines of the chunks in view (as many as are nodes), not a million:
            // listing them all would shape them all. Moving the view moves the lines exposed.
            int count = layout.ParagraphCount;
            int first = count == 0 ? 0 : layout.ParagraphAtY(node._scrollY) / ChunkSize * ChunkSize;
            int last = count == 0 ? 0 : Math.Min(count, ((layout.ParagraphAtY(node._scrollY + node._contentSize.Height) / ChunkSize) + 1) * ChunkSize);
            return (first, last);
        }

        public override TextBreaker Breaker => node._editor.Breaker;

        public override bool IsOneWord => node.IsPassword;

        public override (int Anchor, int Caret) Selection => (node._editor.Anchor, node._editor.Caret);

        public override void Select(int anchor, int caret) => node._editor.Select(anchor, caret);
    }
}
