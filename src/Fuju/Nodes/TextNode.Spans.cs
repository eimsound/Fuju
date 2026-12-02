using Fuju.Typography;

namespace Fuju;

// The spans of a rich text node: who owns them, their joined text and the style spans the layout is given.
public sealed partial class TextNode
{
    /// <summary>Makes the node's content these spans; called once, by <c>UI.Text(params TextSpan[])</c>.</summary>
    internal void SetSpans(TextSpan[] spans)
    {
        _spans = spans;
        for (int i = 0; i < spans.Length; i++)
        {
            TextSpan span = spans[i];
            if (span.Owner is not null)
                throw new ArgumentException("A span belongs to one text node; create a new one for each.", nameof(spans));
            span.Owner = this;
            if (span is HyperlinkSpan link)
            {
                var node = new HyperlinkNode(this, link, i + 1);
                link.Node = node;
                AddChild(node);
            }
        }

        int removed = _content.Length;
        _content = JoinSpans();
        DropFont();
        OnTextEdited(0, removed, _content.Length);
    }

    private void DetachSpans()
    {
        TextSpan[] spans = _spans!;
        _spans = null;
        for (int i = spans.Length - 1; i >= 0; i--)
        {
            spans[i].Owner = null;
            if (spans[i] is HyperlinkSpan { Node: { } node } link)
            {
                int index = IndexOfChild(node);
                if (index >= 0)
                    RemoveChildAt(index);
                link.Node = null;
            }
        }

        DropFont();
    }

    internal void OnSpanTextChanged()
    {
        int removed = _content.Length;
        _content = JoinSpans();
        OnTextEdited(0, removed, _content.Length);
    }

    internal void OnSpanFontChanged() => DropFont();

    internal void OnSpanPaintChanged() => InvalidateTextPaint();

    private string JoinSpans()
    {
        TextSpan[] spans = _spans!;
        if (spans.Length == 1)
            return spans[0].Text;
        int length = 0;
        for (int i = 0; i < spans.Length; i++)
            length += spans[i].Text.Length;
        return string.Create(length, spans, static (destination, spans) =>
        {
            int at = 0;
            for (int i = 0; i < spans.Length; i++)
            {
                spans[i].Text.AsSpan().CopyTo(destination[at..]);
                at += spans[i].Text.Length;
            }
        });
    }

    private ReadOnlySpan<StyleSpan> BuildSpans()
    {
        TextSpan[]? spans = _spans;
        if (spans is null)
            return default;
        if (_spanScratch.Length < spans.Length)
            _spanScratch = new StyleSpan[spans.Length];
        int at = 0;
        int n = 0;
        for (int i = 0; i < spans.Length; i++)
        {
            int length = spans[i].Text.Length;
            if (length > 0)
            {
                ref ResolvedRunStyle style = ref _styles[i + 1];
                _spanScratch[n++] = new StyleSpan(at, length, style.Font, style.Size, i + 1);
            }

            at += length;
        }

        return new ReadOnlySpan<StyleSpan>(_spanScratch, 0, n);
    }
}
