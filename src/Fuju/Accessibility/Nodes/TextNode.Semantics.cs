using Fuju.Accessibility;
using Fuju.Typography;

namespace Fuju;

// Text is a label whose value is its text; selectable text also exposes its lines and its selection.
public sealed partial class TextNode
{
    private SelectableTextSource? _semanticSource;

    /// <inheritdoc/>
    protected internal override SemanticRole SemanticRoleHint => SemanticRole.Label;

    internal override string? SemanticText => Content;

    internal override SemanticTextSource? SemanticTextLayout =>
        _behavior is SelectableText ? _semanticSource ??= new SelectableTextSource(this) : null;

    /// <inheritdoc/>
    protected internal override void DescribeSemantics(SemanticsBuilder semantics)
    {
        semantics.Value(Content);
        if (_behavior is SelectableText selectable)
        {
            semantics.TextSelection(selectable.Anchor, selectable.Caret).Actions(SemanticActions.SetTextSelection);
            semantics.TextDirection(ResolvedDirectionIsRightToLeft());
        }
    }

    /// <inheritdoc/>
    protected internal override bool PerformSemanticAction(in SemanticActionRequest request)
    {
        if (request.Action != SemanticAction.SetTextSelection || _behavior is not SelectableText selectable)
            return false;
        int length = Content.Length;
        selectable.Select(Math.Clamp(request.SelectionAnchor, 0, length), Math.Clamp(request.SelectionFocus, 0, length));
        return true;
    }

    private bool ResolvedDirectionIsRightToLeft() => _layout is { ParagraphCount: > 0 } layout ? layout.Paragraph(0).IsRightToLeft : IsRightToLeft;

    private sealed class SelectableTextSource(TextNode node) : SemanticTextSource
    {
        public override TextLayout? Layout => node._layout;

        public override string DisplayText => node.Content;

        public override TextBreaker Breaker => node._behavior!.Breaker!;

        public override Point Origin
        {
            get
            {
                Edges padding = node.ResolvedPadding;
                return new Point(padding.Left, padding.Top);
            }
        }

        public override (int Anchor, int Caret) Selection => node._behavior is SelectableText s ? (s.Anchor, s.Caret) : (0, 0);

        public override void Select(int anchor, int caret) => (node._behavior as SelectableText)?.Select(anchor, caret);
    }
}
