using System.Text;
using Fuju.Graphics;
using Fuju.Editing;
using Fuju.Typography;

namespace Fuju.Accessibility;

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

    // The same for a run with inline objects: its text with their alternative texts, and its characters' lengths there.
    [ThreadStatic] private static char[]? t_text;
    [ThreadStatic] private static byte[]? t_textLengths;

    // The annotations of the paragraph being read, and, first among them after Covering, those over the run being read.
    [ThreadStatic] private static TextAnnotation[]? t_annotations;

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
        int annotations = Annotations(text, paragraph, paragraphStart, contentEnd);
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

                // A run ends where an annotation starts or ends, so that every annotation is over the whole of it.
                int limit = annotations == 0 ? end : NextEdge(source, text.Breaker, annotations, at, end, contentEnd);
                (int characters, int words, int stop, int expanded) = Read(text, source, paragraph, l, at, limit, contentEnd, bounds.X);
                int covering = annotations == 0 ? 0 : Covering(annotations, at, Math.Max(stop, at + 1));

                // A whole line is placed where the line is; a part of a long one where its characters are.
                float left = 0, width = bounds.Width;
                if (at != start || stop != end)
                    (left, width) = Extent(characters);

                ReadOnlySpan<char> shown = expanded >= 0
                    ? t_text.AsSpan(0, expanded)
                    : content.Slice(at - paragraphStart, Math.Max(0, Math.Min(stop, contentEnd) - at));
                int separatorHere = stop > contentEnd ? stop - contentEnd : 0;
                bool changed = run.Run is not { } previous || !Same(previous, at, shown, separatorHere, characters, words, rightToLeft, covering, expanded >= 0);
                if (changed)
                    run.Run = Make(paragraph, l, segment, at, shown, separatorHere, characters, words, rightToLeft, covering, expanded >= 0);

                var place = AffineTransform.CreateTranslation(bounds.X + left, bounds.Y);
                if (changed || run.Transform != place || run.Width != width || run.Height != bounds.Height || run.PreviousOnLine != before ||
                    !TextLanguage.Same(run.Properties.Language, record.Properties.Language))
                {
                    run.Transform = place;
                    run.Width = width;
                    run.Height = bounds.Height;
                    run.PreviousOnLine = before;
                    run.Properties.Role = SemanticRole.TextRun;
                    run.Properties.Value = run.Run!.Text;
                    run.Properties.Language = record.Properties.Language;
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

    /// <summary>
    /// Reads a paragraph's annotations into the buffer, keeping those that cover some of its text
    /// (<paramref name="start"/> to <paramref name="end"/>), and returns how many.
    /// </summary>
    private static int Annotations(SemanticText text, int paragraph, int start, int end)
    {
        TextAnnotation[] buffer = t_annotations ??= new TextAnnotation[16];
        int count = text.GetAnnotations(paragraph, buffer);
        if (count > buffer.Length)
        {
            buffer = t_annotations = new TextAnnotation[Math.Max(count, buffer.Length * 2)];
            count = Math.Min(text.GetAnnotations(paragraph, buffer), buffer.Length);
        }

        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            TextAnnotation annotation = buffer[i];
            if (annotation.End > annotation.Start && annotation.Start < end && annotation.End > start)
                buffer[kept++] = annotation;
        }

        return kept;
    }

    /// <summary>
    /// Where the run that starts at <paramref name="at"/> ends: the nearest start or end of an annotation after it,
    /// moved back to a character's (a grapheme cluster's) start, or <paramref name="end"/>. An edge at the end of the
    /// paragraph's text cuts nothing: the separator stays with the line's last characters.
    /// </summary>
    private static int NextEdge(TextSource source, TextBreaker breaker, int annotations, int at, int end, int contentEnd)
    {
        TextAnnotation[] buffer = t_annotations!;
        int limit = end;
        for (int i = 0; i < annotations; i++)
        {
            Consider(buffer[i].Start);
            Consider(buffer[i].End);
        }

        return limit;

        void Consider(int edge)
        {
            if (edge <= at || edge >= limit || edge >= contentEnd)
                return;
            edge = TextBoundaries.SnapToGrapheme(source, breaker, edge);
            if (edge > at)
                limit = edge;
        }
    }

    /// <summary>Moves the annotations over a run's text to the front of the buffer, in the order given, and returns how many.</summary>
    private static int Covering(int annotations, int start, int end)
    {
        TextAnnotation[] buffer = t_annotations!;
        int covering = 0;
        for (int i = 0; i < annotations; i++)
        {
            if (buffer[i].Start < end && buffer[i].End > start)
            {
                if (i != covering)
                    (buffer[covering], buffer[i]) = (buffer[i], buffer[covering]);
                covering++;
            }
        }

        return covering;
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
    /// of the line starts. An inline object is one character, or several of which only the first has a length in the
    /// text when its alternative text is longer than AccessKit counts (<see cref="MaxCharacterBytes"/>).
    /// <c>Expanded</c> gives the length without the separator in <see cref="t_text"/>, or -1 for plain text.
    /// </summary>
    private static (int Characters, int Words, int Stop, int Expanded) Read(SemanticText text, TextSource source, int paragraph, int line, int start, int end, int contentEnd, float left)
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
        bool objects = false;
        int i = start;
        // The last place is kept for the separator, which ends the run its line's last characters are in.
        while (i < end && (count < MaxCharacters - 1 || (i >= contentEnd && count < MaxCharacters)))
        {
            if (i < contentEnd && ObjectText(text, source, paragraph, i) is { } alternative)
            {
                int parts = CountParts(alternative);
                if (count > 0 && count + parts >= MaxCharacters)
                    break; // Starts the next run, whole.
                (float x, float width) = text.CharacterBounds(paragraph, line, i, i + 1);
                bool rightToLeft = text.IsRightToLeft(paragraph);
                wordStarts[words++] = (byte)count;
                for (int part = 0; part < Math.Min(parts, MaxCharacters - 1); part++)
                {
                    lengths[count] = (byte)(part == 0 ? 1 : 0);
                    positions[count] = x - left + (part == 0 || rightToLeft ? 0 : width);
                    widths[count] = part == 0 ? width : 0;
                    count++;
                }

                lastRight = x - left + width;
                objects = true;
                i++;
                continue;
            }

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

        return (count, words, i, objects ? Expand(text, source, paragraph, start, Math.Min(i, contentEnd), count) : -1);
    }

    /// <summary>The most UTF-8 bytes AccessKit counts for one character.</summary>
    private const int MaxCharacterBytes = byte.MaxValue;

    /// <summary>The alternative text of the inline object at <paramref name="index"/>, or null for a character of the text and an object without one.</summary>
    private static string? ObjectText(SemanticText text, TextSource source, int paragraph, int index) =>
        source.ParagraphText(paragraph)[index - source.ParagraphStart(paragraph)] == InlineObjectSpan.ObjectText[0] &&
        text.ObjectText(index) is { Length: > 0 } alternative ? alternative : null;

    /// <summary>Expands the objects in a run, records character lengths and returns the new text length.</summary>
    private static int Expand(SemanticText text, TextSource source, int paragraph, int start, int end, int characters)
    {
        byte[] lengths = t_lengths!;
        byte[] textLengths = Rent(ref t_textLengths, characters);
        int paragraphStart = source.ParagraphStart(paragraph);
        int written = 0;
        for (int i = start, c = 0; c < characters;)
        {
            if (i < end && ObjectText(text, source, paragraph, i) is { } alternative)
            {
                int from = 0;
                do
                {
                    int part = PartLength(alternative.AsSpan(from));
                    textLengths[c++] = (byte)part;
                    from += part;
                }
                while (c < characters && lengths[c] == 0);
                Append(alternative.AsSpan(0, from), ref written);
                i++;
                continue;
            }

            int length = lengths[c];
            textLengths[c++] = (byte)length;
            if (i < end)
                Append(source.ParagraphText(paragraph).Slice(i - paragraphStart, length), ref written);
            i += length;
        }

        return written;

        static void Append(ReadOnlySpan<char> piece, ref int written)
        {
            if (t_text is null || t_text.Length < written + piece.Length)
                Array.Resize(ref t_text, Math.Max(written + piece.Length, Math.Max(256, (t_text?.Length ?? 0) * 2)));
            piece.CopyTo(t_text.AsSpan(written));
            written += piece.Length;
        }
    }

    /// <summary>How many characters an alternative text is exposed as.</summary>
    private static int CountParts(ReadOnlySpan<char> text)
    {
        int parts = 0;
        for (; !text.IsEmpty; parts++)
            text = text[PartLength(text)..];
        return parts;
    }

    /// <summary>The length of the longest start of a text that is at most <see cref="MaxCharacterBytes"/> in UTF-8 and splits no surrogate pair.</summary>
    private static int PartLength(ReadOnlySpan<char> text)
    {
        int length = 0, bytes = 0;
        while (length < text.Length)
        {
            Rune.DecodeFromUtf16(text[length..], out Rune rune, out int units);
            bytes += rune.Utf8SequenceLength; // U+FFFD's for a lone surrogate, as it is encoded.
            if (bytes > MaxCharacterBytes)
                break;
            length += units;
        }

        return length;
    }

    private static T[] Rent<T>(ref T[]? buffer, int capacity)
    {
        if (buffer is null || buffer.Length < capacity)
            buffer = new T[Math.Max(capacity, Math.Max(256, (buffer?.Length ?? 0) * 2))];
        return buffer;
    }

    private static bool Same(TextRunData data, int start, ReadOnlySpan<char> shown, int separator, int characters, int words, bool rightToLeft, int annotations, bool expanded)
    {
        if (!data.Annotations.AsSpan().SequenceEqual(t_annotations.AsSpan(0, annotations)))
            return false;
        if (data.Start != start || data.CharacterCount != characters || data.WordCount != words || data.RightToLeft != rightToLeft ||
            data.Text.Length != shown.Length + separator || !data.Text.AsSpan(0, shown.Length).SequenceEqual(shown))
            return false;
        if (!data.TextLengths.AsSpan().SequenceEqual(expanded ? t_textLengths.AsSpan(0, characters) : default))
            return false;
        return data.Lengths.AsSpan(0, characters).SequenceEqual(t_lengths.AsSpan(0, characters)) &&
               data.Positions.AsSpan(0, characters).SequenceEqual(t_positions.AsSpan(0, characters)) &&
               data.Widths.AsSpan(0, characters).SequenceEqual(t_widths.AsSpan(0, characters)) &&
               data.WordStarts.AsSpan(0, words).SequenceEqual(t_words.AsSpan(0, words));
    }

    private static TextRunData Make(int paragraph, int line, int segment, int start, ReadOnlySpan<char> shown, int separator, int characters, int words, bool rightToLeft, int annotations, bool expanded)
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
            TextLengths = expanded ? t_textLengths.AsSpan(0, characters).ToArray() : null,
            Positions = t_positions.AsSpan(0, Math.Max(1, characters)).ToArray(),
            Widths = t_widths.AsSpan(0, Math.Max(1, characters)).ToArray(),
            WordStarts = t_words.AsSpan(0, Math.Max(1, words)).ToArray(),
            CharacterCount = characters,
            WordCount = words,
            Annotations = annotations == 0 ? [] : t_annotations.AsSpan(0, annotations).ToArray(),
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
