using Fuju.Accessibility;
using Fuju.Typography;

namespace Fuju;

// Text is a label whose value is its text; text in a selection area (or selectable on its own) also exposes its lines
// and its part of the selection, and takes a selection inside it.
public sealed partial class TextNode
{
    private SelectableTextSource? _semanticSource;

    /// <inheritdoc/>
    protected internal override SemanticRole SemanticRoleHint => SemanticRole.Label;

    // An inline object reads as its alternative text, in the value and in the lines of a selectable text, where it is
    // one character; the object's node is an element of its own at its place among the children.
    internal override string? SemanticLabelText => _objectCount > 0 ? TextIn(0, TextLength) : Content;

    /// <inheritdoc/>
    protected internal override SemanticText? SemanticText =>
        SelectionBehavior is not null ? _semanticSource ??= new SelectableTextSource(this) : base.SemanticText;

    /// <summary>The text's part in selection, created for text inside a selection area that has none yet; null outside one.</summary>
    private SelectableText? SelectionBehavior => (_behavior ?? TextMembership.Installed?.Join(this)) as SelectableText;

    /// <inheritdoc/>
    protected internal override void DescribeSemantics(SemanticsBuilder semantics)
    {
        semantics.Value(SemanticLabelText);
        if (SelectionBehavior is { } selectable)
        {
            semantics.TextSelection(selectable.Anchor, selectable.Caret).Actions(SemanticActions.SetTextSelection);
            semantics.TextDirection(ResolvedDirectionIsRightToLeft());
        }
    }

    /// <inheritdoc/>
    protected internal override bool PerformSemanticAction(in SemanticActionRequest request)
    {
        if (request.Action != SemanticAction.SetTextSelection || SelectionBehavior is not { } selectable)
            return false;
        int length = TextLength;
        selectable.Select(Math.Clamp(request.SelectionAnchor, 0, length), Math.Clamp(request.SelectionFocus, 0, length));
        return true;
    }

    private bool ResolvedDirectionIsRightToLeft() => _layout is { ParagraphCount: > 0 } layout ? layout.Paragraph(0).IsRightToLeft : IsRightToLeft;

    private sealed class SelectableTextSource(TextNode node) : TextLayoutSemanticText
    {
        protected override TextLayout? Layout => node._layout;

        internal override TextBreaker Breaker => node._behavior!.Breaker!;

        protected internal override string? ObjectText(int index)
        {
            if (!node.HasObjects)
                return null;
            ReadOnlySpan<TextSpan> spans = node.Spans;
            for (int i = 0; i < spans.Length; i++)
            {
                if (spans[i] is InlineObjectSpan span && node.SpanStart(i) == index)
                    return span.AlternativeText;
            }

            return null;
        }

        protected override Point Origin
        {
            get
            {
                Edges padding = node.ResolvedPadding;
                return new Point(padding.Left, padding.Top);
            }
        }
    }
}
