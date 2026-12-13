using Fuju.Graphics;
using Fuju.Editing;
using Fuju.Typography;

namespace Fuju.Accessibility;

/// <summary>
/// The core's own text, laid out by a <see cref="TextLayout"/> (a text field's, a text area's, a selectable text's),
/// exposed through the same public model an editor outside the core uses.
/// </summary>
internal abstract class LayoutSemanticText : SemanticText
{
    /// <summary>The laid-out text, or <see langword="null"/> before the first layout.</summary>
    public abstract TextLayout? Layout { get; }

    /// <summary>Where the layout's origin is in the node's own coordinates (padding, and a field's own scrolling).</summary>
    public abstract Point Origin { get; }

    /// <summary>The paragraphs whose lines are exposed: all of them, or a large lazily shaped document's in view.</summary>
    public virtual (int First, int Last) RunParagraphs(TextLayout layout) => (0, layout.ParagraphCount);

    // Nothing while the layout is behind its source (a text changed since): the layout that follows reads the lines
    // again. A text a line limit cut short has fewer paragraphs laid out than its source, and exposes those.
    public sealed override TextSource? Source =>
        Layout is { ParagraphCount: > 0 } layout &&
        (layout.ParagraphCount == layout.Source.ParagraphCount || (layout.IsTruncated && layout.ParagraphCount < layout.Source.ParagraphCount))
            ? layout.Source
            : null;

    protected internal sealed override (int First, int Last) ExposedParagraphs => Layout is { } layout ? RunParagraphs(layout) : (0, 0);

    protected internal sealed override int LineCount(int paragraph) => Math.Max(1, Layout!.Paragraph(paragraph).Lines.Length);

    // A paragraph not broken into lines yet (inserted since the layout) is read as one line at its start.
    protected internal sealed override int LineStart(int paragraph, int line) =>
        Layout!.Paragraph(paragraph).Lines is { Length: > 0 } lines ? lines[Math.Min(line, lines.Length - 1)].Start : 0;

    protected internal sealed override bool IsRightToLeft(int paragraph) => Layout!.Paragraph(paragraph).IsRightToLeft;

    protected internal sealed override Rect LineBounds(int paragraph, int line)
    {
        TextLayout layout = Layout!;
        ParagraphLayout laid = layout.Paragraph(paragraph);
        if (laid.Lines.IsEmpty)
            return new Rect(Origin.X, Origin.Y + (float)layout.ParagraphTop(paragraph), 0, 0);
        ref readonly LayoutLine row = ref laid.Lines[Math.Min(line, laid.Lines.Length - 1)];
        Point origin = Origin;
        return new Rect(origin.X + layout.LineLeft(laid, row), origin.Y + (float)layout.ParagraphTop(paragraph) + row.Top, row.FullWidth, row.Height);
    }

    protected internal sealed override (float Left, float Width) CharacterBounds(int paragraph, int line, int start, int end)
    {
        TextLayout layout = Layout!;
        float x0 = layout.CaretRect(start, upstream: false).X;
        float x1 = layout.CaretRect(end, upstream: true).X; // the end of this line's last character, not the next line's start
        return (Origin.X + MathF.Min(x0, x1), MathF.Abs(x1 - x0));
    }
}

/// <summary>
/// Builds and updates an element's text runs (AccessKit's model of text): one per exposed line, or several chained
/// along a line longer than a run can be.
/// </summary>
internal static class SemanticTextRuns
{
    /// <summary>
    /// The most characters a run holds: AccessKit indexes a run's characters by a byte where it finds word starts, so a
    /// longer line is cut, at a word start where there is one, into runs linked as one line.
    /// </summary>
    internal const int MaxCharacters = 255;

    // What a line is read into before it is compared with what its run holds: a run is made again only when it changed.
    [ThreadStatic] private static byte[]? t_lengths;
    [ThreadStatic] private static float[]? t_positions;
    [ThreadStatic] private static float[]? t_widths;
    [ThreadStatic] private static byte[]? t_words;

    public static void Update(SemanticTree tree, SemanticRecord record, Node node)
    {
        List<SemanticRecord> runs = tree.RentRecords();
        try
        {
            if (node.SemanticText is { } text && !node.IsSemanticallyOut)
            {
                text.Attach(node);
                if (text.Source is { ParagraphCount: > 0 } source)
                    Collect(tree, record, text, source, runs);
            }

            tree.SetMadeChildren(record, runs);
        }
        finally
        {
            tree.ReturnRecords(runs);
        }
    }

    private static void Collect(SemanticTree tree, SemanticRecord record, SemanticText text, TextSource source, List<SemanticRecord> runs)
    {
        int count = source.ParagraphCount;
        (int first, int last) = text.ExposedParagraphs;
        first = Math.Clamp(first, 0, count);
        last = Math.Clamp(last, first, count);

        // The paragraphs of the selection's ends, wherever they are: the caret is always in a line the system knows.
        SemanticProperties p = record.Properties;
        int extraA = -1, extraB = -1;
        if (p.SelectionFocus >= 0)
        {
            int total = source.TotalLength;
            int focus = source.ParagraphOf(Math.Clamp(p.SelectionFocus, 0, total));
            int anchor = source.ParagraphOf(Math.Clamp(p.SelectionAnchor, 0, total));
            if (focus < first || focus >= last)
                extraA = focus;
            if ((anchor < first || anchor >= last) && anchor != focus)
                extraB = anchor;
            if (extraA > extraB)
                (extraA, extraB) = (extraB, extraA);
        }

        // Existing runs are in key order, as new ones are made: matched by (paragraph, line) in one pass.
        Span<SemanticRecord> old = record.Children.AsSpan(0, record.ChildCount);
        int existing = 0;
        if (extraA >= 0 && extraA < first)
            Paragraph(tree, record, text, source, extraA, old, ref existing, runs);
        if (extraB >= 0 && extraB < first)
            Paragraph(tree, record, text, source, extraB, old, ref existing, runs);
        for (int i = first; i < last; i++)
            Paragraph(tree, record, text, source, i, old, ref existing, runs);
        if (extraA >= last)
            Paragraph(tree, record, text, source, extraA, old, ref existing, runs);
        if (extraB >= last)
            Paragraph(tree, record, text, source, extraB, old, ref existing, runs);
    }

    private static void Paragraph(SemanticTree tree, SemanticRecord record, SemanticText text, TextSource source, int paragraph,
        Span<SemanticRecord> old, ref int existing, List<SemanticRecord> runs)
    {
        int paragraphStart = source.ParagraphStart(paragraph);
        ReadOnlySpan<char> content = source.ParagraphText(paragraph);
        int contentEnd = paragraphStart + content.Length;
        int separator = paragraph < source.ParagraphCount - 1 ? source.SeparatorLength(paragraph) : 0;
        int lines = Math.Max(1, text.LineCount(paragraph));
        bool rightToLeft = text.IsRightToLeft(paragraph);
        for (int l = 0; l < lines; l++)
        {
            int start = paragraphStart + Math.Clamp(text.LineStart(paragraph, l), 0, content.Length);
            int end = l + 1 < lines ? paragraphStart + Math.Clamp(text.LineStart(paragraph, l + 1), 0, content.Length) : contentEnd + separator;
            end = Math.Max(start, end);
            Rect bounds = text.LineBounds(paragraph, l);
            SemanticRecord? before = null;
            for (int segment = 0, at = start; ; segment++)
            {
                SemanticRecord run = Match(tree, record, old, ref existing, paragraph, l, segment);
                (int characters, int words, int stop) = Read(text, source, paragraph, l, at, end, contentEnd, bounds.X);

                // A whole line is placed where the line is; a part of a long one where its characters are.
                float left = 0, width = bounds.Width;
                if (at != start || stop != end)
                    (left, width) = Extent(characters);

                ReadOnlySpan<char> shown = content.Slice(at - paragraphStart, Math.Max(0, Math.Min(stop, contentEnd) - at));
                int separatorHere = stop > contentEnd ? stop - contentEnd : 0;
                bool changed = run.Run is not { } previous || !Same(previous, at, shown, separatorHere, characters, words, rightToLeft);
                if (changed)
                    run.Run = Make(paragraph, l, segment, at, shown, separatorHere, characters, words, rightToLeft);

                var place = AffineTransform.CreateTranslation(bounds.X + left, bounds.Y);
                if (changed || run.Transform != place || run.Width != width || run.Height != bounds.Height || run.PreviousOnLine != before)
                {
                    run.Transform = place;
                    run.Width = width;
                    run.Height = bounds.Height;
                    run.PreviousOnLine = before;
                    run.Properties.Role = SemanticRole.TextRun;
                    run.Properties.Value = run.Run!.Text;
                    tree.Changed(run);
                }

                if (before is not null && before.NextOnLine != run)
                {
                    before.NextOnLine = run;
                    tree.Changed(before);
                }

                runs.Add(run);
                before = run;
                if (stop >= end)
                    break;
                at = stop;
            }

            if (before!.NextOnLine is not null)
            {
                before.NextOnLine = null; // the line got shorter: its last run ends it
                tree.Changed(before);
            }
        }
    }

    /// <summary>Where the characters read are across the line, made relative to their own left edge.</summary>
    private static (float Left, float Width) Extent(int characters)
    {
        float[] positions = t_positions!, widths = t_widths!;
        float left = float.PositiveInfinity, right = float.NegativeInfinity;
        for (int i = 0; i < characters; i++)
        {
            left = MathF.Min(left, positions[i]);
            right = MathF.Max(right, positions[i] + widths[i]);
        }

        if (characters == 0 || float.IsInfinity(left))
            return (0, 0);
        for (int i = 0; i < characters; i++)
            positions[i] -= left;
        return (left, right - left);
    }

    /// <summary>The existing run of a line, passing over (and so dropping) those of lines no longer exposed, or a new one.</summary>
    private static SemanticRecord Match(SemanticTree tree, SemanticRecord owner, Span<SemanticRecord> children, ref int index, int paragraph, int line, int segment)
    {
        for (; index < children.Length; index++)
        {
            SemanticRecord child = children[index];
            if (child.Kind != SemanticRecordKind.TextRun || child.Dropped || child.Run is not { } data)
                continue;
            int order = data.Paragraph != paragraph ? data.Paragraph.CompareTo(paragraph)
                : data.Line != line ? data.Line.CompareTo(line)
                : data.Segment.CompareTo(segment);
            if (order > 0)
                break; // this line comes before the next existing one: it is new
            if (order == 0)
            {
                index++;
                return child;
            }
        }

        return tree.CreateMade(owner, SemanticRecordKind.TextRun);
    }

    /// <summary>
    /// Reads a line's characters (grapheme clusters) from <paramref name="start"/>, their positions and widths along the
    /// line and its word starts (where the editor's word movement stops, so that a screen reader's next word is the
    /// caret's) into the buffers: up to <paramref name="end"/>, or to the last word start before
    /// <see cref="MaxCharacters"/> characters (to <see cref="MaxCharacters"/> in a word that long), where the next run
    /// of the line starts.
    /// </summary>
    private static (int Characters, int Words, int Stop) Read(SemanticText text, TextSource source, int paragraph, int line, int start, int end, int contentEnd, float left)
    {
        int capacity = Math.Max(1, end - start);
        byte[] lengths = Rent(ref t_lengths, capacity);
        float[] positions = Rent(ref t_positions, capacity);
        float[] widths = Rent(ref t_widths, capacity);
        byte[] wordStarts = Rent(ref t_words, capacity);
        TextBreaker breaker = text.Breaker;
        bool oneWord = text.IsOneWord;
        int count = 0, words = 0;
        float lastRight = 0;
        int i = start;
        // The last place is kept for the separator, which ends the run its line's last characters are in.
        while (i < end && (count < MaxCharacters - 1 || (i >= contentEnd && count < MaxCharacters)))
        {
            int next = Math.Min(end, Math.Min(i + 255, Math.Max(i + 1, TextBoundaries.NextGrapheme(source, breaker, i))));
            if (i < contentEnd)
            {
                (float x, float width) = text.CharacterBounds(paragraph, line, i, Math.Min(next, contentEnd));
                positions[count] = x - left;
                widths[count] = width;
                lastRight = x - left + width;
            }
            else
            {
                positions[count] = lastRight; // the separator: no room, at the end of the line
                widths[count] = 0;
            }

            lengths[count] = (byte)(next - i);
            bool wordStart = oneWord ? i == 0 : TextBoundaries.IsWordStart(source, breaker, i);
            if (wordStart)
                wordStarts[words++] = (byte)count;
            count++;
            i = next;
        }

        // Cut short: the next run starts at the last word start, so that no word is split between two runs.
        if (i < end && words > 0 && wordStarts[words - 1] > 0)
        {
            int cut = wordStarts[--words];
            i = start;
            for (int k = 0; k < cut; k++)
                i += lengths[k];
            count = cut;
        }

        return (count, words, i);
    }

    private static T[] Rent<T>(ref T[]? buffer, int capacity)
    {
        if (buffer is null || buffer.Length < capacity)
            buffer = new T[Math.Max(capacity, Math.Max(256, (buffer?.Length ?? 0) * 2))];
        return buffer;
    }

    private static bool Same(TextRunData data, int start, ReadOnlySpan<char> shown, int separator, int characters, int words, bool rightToLeft)
    {
        if (data.Start != start || data.CharacterCount != characters || data.WordCount != words || data.RightToLeft != rightToLeft ||
            data.Text.Length != shown.Length + separator || !data.Text.AsSpan(0, shown.Length).SequenceEqual(shown))
            return false;
        return data.Lengths.AsSpan(0, characters).SequenceEqual(t_lengths.AsSpan(0, characters)) &&
               data.Positions.AsSpan(0, characters).SequenceEqual(t_positions.AsSpan(0, characters)) &&
               data.Widths.AsSpan(0, characters).SequenceEqual(t_widths.AsSpan(0, characters)) &&
               data.WordStarts.AsSpan(0, words).SequenceEqual(t_words.AsSpan(0, words));
    }

    private static TextRunData Make(int paragraph, int line, int segment, int start, ReadOnlySpan<char> shown, int separator, int characters, int words, bool rightToLeft)
    {
        // A separator is read as a line break: CR LF for two characters, LF for one.
        string text = separator switch
        {
            0 => shown.ToString(),
            1 => string.Concat(shown, "\n"),
            2 => string.Concat(shown, "\r\n"),
            _ => string.Concat(shown, new string('\n', separator)),
        };
        return new TextRunData
        {
            Paragraph = paragraph,
            Line = line,
            Segment = segment,
            Start = start,
            Text = text,
            RightToLeft = rightToLeft,
            Lengths = t_lengths.AsSpan(0, Math.Max(1, characters)).ToArray(),
            Positions = t_positions.AsSpan(0, Math.Max(1, characters)).ToArray(),
            Widths = t_widths.AsSpan(0, Math.Max(1, characters)).ToArray(),
            WordStarts = t_words.AsSpan(0, Math.Max(1, words)).ToArray(),
            CharacterCount = characters,
            WordCount = words,
        };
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
