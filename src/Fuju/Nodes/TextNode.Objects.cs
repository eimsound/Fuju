using System.Text;
using Fuju.Graphics;
using Fuju.Typography;

namespace Fuju;

// Inline objects (InlineObjectSpan): nodes placed in the text, each one U+FFFC laid out as a box of the node's size.
public sealed partial class TextNode
{
    // The number of inline object spans among the spans.
    private int _objectCount;

    /// <summary>Whether the node holds inline objects.</summary>
    internal bool HasObjects => _objectCount > 0;

    /// <summary>
    /// An object's node took another size or baseline at this measure: its box is laid out again from its character
    /// on. Called while the node measures, before its layout is brought up to date, so nothing is invalidated.
    /// </summary>
    internal void OnObjectResized(InlineObjectSpan span)
    {
        int index = span.Index;
        _stylesFrom = Math.Min(_stylesFrom, index);
        MarkEdited(_spanStarts[index], 1, 1);
        _contentDirty = true;
    }

    /// <summary>The style span the layout lays an inline object out with: its alignment, its node's size and baseline.</summary>
    private static void DescribeObject(InlineObjectSpan span, ref StyleSpan style)
    {
        Size size = span.MeasuredSize;
        float width = float.IsFinite(size.Width) ? size.Width : 0;
        float height = float.IsFinite(size.Height) ? size.Height : 0;
        style = style with
        {
            Object = (byte)((byte)span.VerticalAlignment + 1),
            ObjectWidth = width,
            ObjectHeight = height,
            ObjectBaseline = span.MeasuredBaseline + span.BaselineShift,
        };
    }
}

/// <summary>
/// Measures, places and copies inline objects. Created by the first <see cref="InlineObjectSpan"/>, so that an
/// application whose text holds none carries none of this code.
/// </summary>
internal abstract class InlineObjects
{
    public static InlineObjects? Instance { get; private set; }

    public static void Ensure() => Instance ??= new Support();

    /// <summary>Measures every object's node with the text's width and no limit on its height, before the text is laid out.</summary>
    public abstract void Measure(TextNode node, LayoutPass pass, in Constraints constraints);

    /// <summary>Places every object's node on its line, or hides it where a line limit left its character out.</summary>
    public abstract void Arrange(TextNode node, LayoutPass pass, in Edges padding);

    /// <summary>The text from <paramref name="start"/> to <paramref name="end"/> as copied: each object as its alternative text.</summary>
    public abstract string TextIn(TextNode node, int start, int end);

    /// <summary>The index of the first object character from <paramref name="start"/> to <paramref name="end"/>, or -1.</summary>
    public abstract int NextObject(TextNode node, int start, int end);

    private sealed class Support : InlineObjects
    {
        public override void Measure(TextNode node, LayoutPass pass, in Constraints constraints)
        {
            var own = new Constraints(0, constraints.MaxWidth, 0, float.PositiveInfinity);
            ReadOnlySpan<TextSpan> spans = node.Spans;
            for (int i = 0; i < spans.Length; i++)
            {
                if (spans[i] is not InlineObjectSpan { Holder: { } holder } span)
                    continue;
                Size size = holder.Measure(pass, own);
                TextLine line = holder.FirstLine; // The object's text, any node's: an inline button sits on its label.
                float baseline = line.IsNone ? size.Height : line.Baseline;
                if (size != span.MeasuredSize || !baseline.Equals(span.MeasuredBaseline))
                {
                    span.MeasuredSize = size;
                    span.MeasuredBaseline = baseline;
                    node.OnObjectResized(span);
                }
            }
        }

        public override void Arrange(TextNode node, LayoutPass pass, in Edges padding)
        {
            TextLayout layout = node.Layout!;
            ITextSystem textSystem = pass.TextSystem;
            ReadOnlySpan<TextSpan> spans = node.Spans;
            for (int i = 0; i < spans.Length; i++)
            {
                if (spans[i] is not InlineObjectSpan { Holder: { } holder })
                    continue;
                int index = node.SpanStart(i);
                int p = layout.ParagraphOf(index);
                bool shown = false;
                if (p < layout.ParagraphCount)
                {
                    ParagraphLayout paragraph = layout.Paragraph(p);
                    if (paragraph.TryGetObjectBox(textSystem, index - layout.ParagraphStart(p), out int line, out float x, out float y))
                    {
                        float left = layout.LineLeft(paragraph, paragraph.LineAt(line));
                        holder.SetPosition(new Point(padding.Left + left + x, padding.Top + (float)layout.ParagraphTop(p) + y));
                        shown = true;
                    }
                }

                holder.IsCut = !shown;
            }
        }

        public override string TextIn(TextNode node, int start, int end)
        {
            string content = node.Content;
            var builder = new StringBuilder(end - start);
            ReadOnlySpan<TextSpan> spans = node.Spans;
            int at = start;
            for (int i = 0; i < spans.Length; i++)
            {
                if (spans[i] is not InlineObjectSpan span)
                    continue;
                int index = node.SpanStart(i);
                if (index < start)
                    continue;
                if (index >= end)
                    break;
                builder.Append(content, at, index - at).Append(span.AlternativeText);
                at = index + 1;
            }

            return builder.Append(content, at, end - at).ToString();
        }

        public override int NextObject(TextNode node, int start, int end)
        {
            ReadOnlySpan<TextSpan> spans = node.Spans;
            for (int i = 0; i < spans.Length; i++)
            {
                if (spans[i] is not InlineObjectSpan)
                    continue;
                int index = node.SpanStart(i);
                if (index >= end)
                    break;
                if (index >= start)
                    return index;
            }

            return -1;
        }
    }
}

/// <summary>
/// The node that holds an inline object's node inside its text node, at its box on its line. It is never hit itself
/// (a press on it, past what its node takes, is a press on the text), and draws nothing of its own; where a line limit
/// left its character out it neither draws nor is hit (<see cref="InlineHolderNode.IsCut"/>).
/// </summary>
internal sealed class InlineObjectNode(InlineObjectSpan span) : InlineHolderNode(span.ObjectNode)
{
    public InlineObjectSpan Span { get; } = span;

    /// <inheritdoc/>
    protected internal override bool HitsContent(float x, float y) => false;
}

/// <summary>Holds a node placed in a text, which neither draws nor is hit while its place is not in the text shown.</summary>
internal abstract class InlineHolderNode : Node
{
    private bool _cut;

    protected InlineHolderNode(Node content) => AddChild(content);

    /// <summary>Whether the object lies outside the displayed text and is excluded from painting and hit testing.</summary>
    public bool IsCut
    {
        get => _cut;
        set
        {
            if (value == _cut)
                return;
            _cut = value;
            InvalidateOwnPaint();
        }
    }

    /// <inheritdoc/>
    protected internal override Node? HitTestChildren(float lx, float ly) => _cut ? null : base.HitTestChildren(lx, ly);

    /// <inheritdoc/>
    protected internal override void PaintChildren(PaintContext context)
    {
        if (!_cut)
            base.PaintChildren(context);
    }
}
