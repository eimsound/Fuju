using Fuju.Graphics;
using Fuju.Editing;
using Fuju.Typography;

namespace Fuju.Accessibility;

/// <summary>
/// Text that is exposed line by line, so that assistive technologies can read and move through it by character,
/// word and line and see the selection: a text field's, a text area's, a selectable text's.
/// </summary>
internal abstract class SemanticTextSource
{
    /// <summary>The laid-out text, or <see langword="null"/> before the first layout.</summary>
    public abstract TextLayout? Layout { get; }

    /// <summary>The text as shown (a password box's mask characters), in the layout's indices.</summary>
    public abstract string DisplayText { get; }

    /// <summary>Where the layout's origin is in the node's own coordinates (padding, and a field's own scrolling).</summary>
    public abstract Point Origin { get; }

    /// <summary>The selection's anchor and caret, in UTF-16 offsets.</summary>
    public abstract (int Anchor, int Caret) Selection { get; }

    /// <summary>
    /// The breaker that finds the characters (grapheme clusters), the one the control itself uses: taken from it, so
    /// that the Unicode tables are in a binary only when a control that needs them is.
    /// </summary>
    public abstract TextBreaker Breaker { get; }

    /// <summary>Whether the text moves as one word, as a password box's does.</summary>
    public virtual bool IsOneWord => false;

    /// <summary>Selects a range, as the pointer and the keyboard do.</summary>
    public abstract void Select(int anchor, int caret);

    /// <summary>The paragraphs whose lines are exposed: all of them, or a large lazily shaped document's in view.</summary>
    public virtual (int First, int Last) RunParagraphs(TextLayout layout) => (0, layout.ParagraphCount);
}

/// <summary>Builds and updates an element's text runs (AccessKit's model of text): one per laid-out line.</summary>
internal static class SemanticTextRuns
{
    public static void Update(SemanticTree tree, SemanticRecord record, Node node)
    {
        List<SemanticRecord> runs = tree.RentRecords();
        try
        {
            if (node.SemanticTextLayout is { Layout: { } layout } source && !node.IsSemanticallyOut)
            {
                string text = source.DisplayText;
                Point origin = source.Origin;
                var size = new Size(layout.Width, layout.Height);
                (int first, int last) = source.RunParagraphs(layout);
                if (record.RunsText is { } known && string.Equals(known, text, StringComparison.Ordinal) && record.RunsLayoutSize == size &&
                    record.RunsFirst == first && record.RunsLast == last)
                {
                    // The same text laid out the same: a caret move or a scroll. Only a scroll moves the lines.
                    if (origin != record.RunsOrigin)
                        Shift(tree, record, origin.X - record.RunsOrigin.X, origin.Y - record.RunsOrigin.Y);
                    record.RunsOrigin = origin;
                    return;
                }

                record.RunsText = text;
                record.RunsLayoutSize = size;
                record.RunsFirst = first;
                record.RunsLast = last;
                record.RunsOrigin = origin;
                Collect(tree, record, source, layout, runs);
            }
            else
            {
                record.RunsText = null;
            }

            tree.SetMadeChildren(record, runs);
        }
        finally
        {
            tree.ReturnRecords(runs);
        }
    }

    private static void Shift(SemanticTree tree, SemanticRecord record, float dx, float dy)
    {
        for (int i = 0; i < record.ChildCount; i++)
        {
            SemanticRecord run = record.Children[i];
            if (run.Kind != SemanticRecordKind.TextRun)
                continue;
            run.Transform *= AffineTransform.CreateTranslation(dx, dy);
            tree.Changed(run);
        }
    }

    private static void Collect(SemanticTree tree, SemanticRecord record, SemanticTextSource source, TextLayout layout, List<SemanticRecord> runs)
    {
        string text = record.RunsText!;
        Point origin = record.RunsOrigin;
        int existing = 0;
        Span<SemanticRecord> old = record.Children.AsSpan(0, record.ChildCount);
        for (int p = record.RunsFirst; p < record.RunsLast && p < layout.ParagraphCount; p++)
        {
            ParagraphLayout paragraph = layout.Paragraph(p);
            int paragraphStart = layout.ParagraphStart(p);
            float top = (float)layout.ParagraphTop(p);
            int separator = p < layout.ParagraphCount - 1 ? layout.Source.SeparatorLength(p) : 0;
            ReadOnlySpan<LayoutLine> lines = paragraph.Lines;
            for (int l = 0; l < lines.Length; l++)
            {
                ref readonly LayoutLine line = ref lines[l];
                int start = paragraphStart + line.Start;
                int end = paragraphStart + line.End + (l == lines.Length - 1 ? separator : 0);
                start = Math.Clamp(start, 0, text.Length);
                end = Math.Clamp(end, start, text.Length);
                float left = layout.LineLeft(paragraph, line);

                SemanticRecord run = NextRun(tree, record, old, ref existing);
                var data = new TextRunData();
                Fill(data, layout, source.Breaker, source.IsOneWord, text, start, end, left, paragraph.IsRightToLeft);
                bool changed = run.Run is not { } previous || !previous.SameAs(data);
                if (changed)
                    run.Run = data;
                float x = origin.X + left, y = origin.Y + top + line.Top, width = line.FullWidth, height = line.Height;
                var place = AffineTransform.CreateTranslation(x, y);
                if (changed || run.Transform != place || run.Width != width || run.Height != height)
                {
                    run.Transform = place;
                    run.Width = width;
                    run.Height = height;
                    run.Properties.Role = SemanticRole.TextRun;
                    run.Properties.Value = data.Text;
                    tree.Changed(run);
                }

                runs.Add(run);
            }
        }
    }

    /// <summary>The next of the element's existing runs, in order, or a new one.</summary>
    private static SemanticRecord NextRun(SemanticTree tree, SemanticRecord owner, Span<SemanticRecord> children, ref int index)
    {
        for (; index < children.Length; index++)
        {
            SemanticRecord child = children[index];
            if (child.Kind == SemanticRecordKind.TextRun && !child.Dropped)
            {
                index++;
                return child;
            }
        }

        return tree.CreateMade(owner, SemanticRecordKind.TextRun);
    }

    /// <summary>
    /// A line's text, characters (grapheme clusters), their positions and widths, and its word starts: where the
    /// editor's word movement stops (<see cref="TextBoundaries.NextWordStart(Typography.TextSource, int)"/>), so that a screen reader's next word
    /// is the caret's (<see cref="TextBoundaries.IsWordStart"/>).
    /// </summary>
    private static void Fill(TextRunData data, TextLayout layout, TextBreaker breaker, bool oneWord, string text, int start, int end, float left, bool rightToLeft)
    {
        data.Start = start;
        data.Text = text.Substring(start, end - start);
        data.RightToLeft = rightToLeft;
        int capacity = Math.Max(1, end - start);
        data.Lengths = new byte[capacity];
        data.Positions = new float[capacity];
        data.Widths = new float[capacity];
        data.WordStarts = new byte[capacity];
        int count = 0, words = 0;
        TextSource source = layout.Source;
        for (int i = start; i < end;)
        {
            int next = Math.Min(end, Math.Max(i + 1, breaker.NextGrapheme(text, i)));
            float x0 = layout.CaretRect(i, upstream: false).X;
            float x1 = next < end || next == text.Length ? layout.CaretRect(next, upstream: true).X : x0;
            data.Lengths[count] = (byte)Math.Min(255, next - i);
            data.Positions[count] = MathF.Min(x0, x1) - left;
            data.Widths[count] = MathF.Abs(x1 - x0);
            bool wordStart = oneWord ? i == 0 : TextBoundaries.IsWordStart(source, breaker, i);
            if (wordStart && words < 256 && count < 256)
                data.WordStarts[words++] = (byte)count;

            count++;
            i = next;
        }

        data.CharacterCount = count;
        data.WordCount = words;
    }

    /// <summary>A position in a run (its identifier and a character index) as an offset of the owner's text; -1 if the run is gone.</summary>
    public static int Resolve(SemanticTree tree, ulong run, int character)
    {
        if (tree.Find(run) is not { Run: { } data })
            return -1;
        int offset = data.Start;
        for (int i = 0; i < Math.Min(character, data.CharacterCount); i++)
            offset += data.Lengths[i];
        return offset;
    }
}
