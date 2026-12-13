using Fuju.Typography.Unicode;

namespace Fuju.Typography;

/// <summary>
/// Stretches a paragraph's wrapped lines to the width they were broken at, for <see cref="TextAlignment.Justify"/>.
/// The only implementation is <see cref="ParagraphLayout.Justifier"/>; it is a class of its own so that the code is
/// compiled only into programs that create it, which only setting <see cref="TextAlignment.Justify"/> does.
/// </summary>
internal abstract class LineJustifier
{
    /// <summary>Widens the expansion opportunities of every line that is justified, after the paragraph is broken.</summary>
    public abstract void Justify(ParagraphLayout paragraph, ReadOnlySpan<char> text, float width);

    /// <summary>Undoes <see cref="Justify"/>'s widening of the character advances, before the paragraph is broken again.</summary>
    public abstract void Restore(ParagraphLayout paragraph);
}

public sealed partial class ParagraphLayout
{
    private static LineJustifier? s_justifier;

    /// <summary>The justifier; reached only from code that justifies.</summary>
    internal static LineJustifier Justifier => s_justifier ??= new Justification();

    // The advances Justify widened and their shaped values, so that breaking again starts from the shaped advances.
    private int[] _widenedAt = [];
    private float[] _widenedFrom = [];
    private int _widenedCount;

    /// <summary>
    /// CSS Text Level 3 <c>text-align: justify</c> with <c>text-justify: auto</c>, as a layout-time adjustment of the
    /// shaped advances (the shaper is not asked again).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Which lines.</b> Every line except the paragraph's last (which a hard break or the end of the text ends) and
    /// a line cut short with an ellipsis, and one a line break inside the paragraph (U+2028) ends; those stay at the start, as <c>text-align-last: auto</c> puts them. A line
    /// without an expansion opportunity, or one already as wide as the space (an overflowing word), is left as it is.
    /// </para>
    /// <para>
    /// <b>Where space is added</b> (the justification opportunities): after each word separator (U+0020 SPACE, U+00A0
    /// NO-BREAK SPACE, U+1361 ETHIOPIC WORDSPACE, U+10100 and U+10101 AEGEAN WORD SEPARATORs, U+1039F UGARITIC WORD
    /// DIVIDER, U+1091F PHOENICIAN WORD SEPARATOR), and between two typographic character units where either belongs
    /// to one of CSS's block scripts (appendix D: Bopomofo, Han, Hangul, Hiragana, Katakana and Yi, with the CJK
    /// symbols, punctuation and full-width forms), so that Chinese, Japanese and Korean lines are spaced out character
    /// by character. The clustered scripts of South-East Asia (Thai, Lao, Khmer, Myanmar), which CSS lets a user agent
    /// space out too, are stretched at their spaces only. DirectWrite's <c>DWRITE_TEXT_ALIGNMENT_JUSTIFIED</c> and Core
    /// Text's <c>kCTTextAlignmentJustified</c> document only that lines are filled and (Core Text) that the last line is
    /// naturally aligned, not where the space goes.
    /// The space is shared equally among the opportunities. Never inside a grapheme cluster or a shaped cluster (an
    /// emoji sequence, a ligature, a base with its marks), never at the line's ends, never in the trailing white space
    /// (which hangs), and only after a line's last tab, so that every tab keeps its stop.
    /// </para>
    /// <para>
    /// <b>How.</b> The opportunity's advance grows (the space after it, in the line's own direction), and the glyphs,
    /// runs and line widths move accordingly, so caret positions, hit testing, selection extents and decorations all
    /// follow the stretched line. The widened advances are put back before the paragraph is broken again.
    /// </para>
    /// </remarks>
    private sealed class Justification : LineJustifier
    {
        private static float[] s_prefix = new float[64];

        public override void Restore(ParagraphLayout paragraph)
        {
            float[] advances = paragraph._advances;
            for (int k = 0; k < paragraph._widenedCount; k++)
                advances[paragraph._widenedAt[k]] = paragraph._widenedFrom[k];
            paragraph._widenedCount = 0;
        }

        public override void Justify(ParagraphLayout paragraph, ReadOnlySpan<char> text, float width)
        {
            if (!float.IsFinite(width))
                return;
            for (int l = 0; l < paragraph._lineCount; l++)
            {
                ref LayoutLine line = ref paragraph._lines[l];
                if (line.End >= paragraph._length || line.EndsWithLineBreak || line.End != line.ContentEnd || EndsWithEllipsis(paragraph, line))
                    continue; // The paragraph's last line, one a line break ends, or one cut short with an ellipsis.
                JustifyLine(paragraph, text, ref line, paragraph._brokenWith.MaxWidthAt(line.Start));
            }
        }

        private static bool EndsWithEllipsis(ParagraphLayout p, in LayoutLine line)
        {
            ReadOnlySpan<VisualRun> runs = p.RunsOf(line);
            for (int r = 0; r < runs.Length; r++)
            {
                if (runs[r].IsEllipsis)
                    return true;
            }

            return false;
        }

        private static void JustifyLine(ParagraphLayout p, ReadOnlySpan<char> text, ref LayoutLine line, float width)
        {
            float extra = width - line.Width;
            if (!(extra > 0.01f))
                return;

            // The content without the trailing white space, which hangs.
            int end = line.End;
            while (end > line.Start && IsHangingSpace(text[end - 1]))
                end--;

            // Find the opportunities, recording each widened advance's character and shaped value.
            // After the line's last tab only, so that every tab keeps its stop.
            int i = line.Start;
            for (int t = end - 1; t >= line.Start; t--)
            {
                if (text[t] == Tab)
                {
                    i = t + 1;
                    break;
                }
            }

            int first = p._widenedCount;
            byte[] flags = p._flags;
            while (i < end)
            {
                int next = i + 1;
                while (next < end && (flags[next] & InsideGraphemeFlag) != 0)
                    next++;
                if (next < end && (flags[next] & ClusterStartFlag) != 0 && IsOpportunity(text, i, next))
                {
                    if (p._widenedCount == p._widenedAt.Length)
                    {
                        Array.Resize(ref p._widenedAt, Math.Max(16, p._widenedAt.Length * 2));
                        Array.Resize(ref p._widenedFrom, p._widenedAt.Length);
                    }

                    p._widenedAt[p._widenedCount] = i;
                    p._widenedFrom[p._widenedCount++] = p._advances[i];
                }

                i = next;
            }

            int count = p._widenedCount - first;
            if (count == 0)
                return;

            // Widen them, keeping the running total of the widening by character for the glyphs below.
            float share = extra / count;
            int length = line.End - line.Start;
            if (s_prefix.Length < length + 1)
                s_prefix = new float[Math.Max(length + 1, s_prefix.Length * 2)];
            Span<float> prefix = s_prefix.AsSpan(0, length + 1);
            prefix.Clear();
            for (int k = first; k < p._widenedCount; k++)
            {
                int at = p._widenedAt[k];
                p._advances[at] += share;
                prefix[at - line.Start + 1] = share;
            }

            for (int k = 1; k < prefix.Length; k++)
                prefix[k] += prefix[k - 1];

            // Move each run by the widening before it and each glyph by the widening before it inside its run: in a
            // left-to-right run that of the characters before the glyph's cluster, in a right-to-left run that of the
            // characters from the cluster on (they stand left of it).
            Span<VisualRun> runs = p._runs.AsSpan(line.RunStart, line.RunCount);
            float shift = 0;
            for (int r = 0; r < runs.Length; r++)
            {
                ref VisualRun run = ref runs[r];
                run.X += shift;
                if (run.IsEllipsis || run.Length == 0)
                    continue;
                int s = Math.Clamp(run.Start - line.Start, 0, length);
                int e = Math.Clamp(run.End - line.Start, s, length);
                float before = prefix[s];
                float total = prefix[e] - before;
                if (total == 0)
                    continue;
                Span<ShapedGlyph> glyphs = p._lineGlyphs.AsSpan(run.GlyphStart, run.GlyphCount);
                bool rtl = run.IsRightToLeft;
                for (int g = 0; g < glyphs.Length; g++)
                {
                    int c = Math.Clamp(glyphs[g].Cluster - line.Start, s, e);
                    glyphs[g].X += rtl ? prefix[e] - prefix[c] : prefix[c] - before;
                }

                run.Width += total;
                shift += total;
            }

            line.FullWidth += shift;
            p.Width = Math.Max(p.Width, line.Width);
        }

        /// <summary>Whether space may be added after the unit from <paramref name="i"/> to <paramref name="next"/>, which another unit follows.</summary>
        private static bool IsOpportunity(ReadOnlySpan<char> text, int i, int next)
        {
            int cp = CodePoints.DecodeAt(text, i, out _);
            if (IsWordSeparator(cp))
                return true;
            return IsInterCharacter(cp) || IsInterCharacter(CodePoints.DecodeAt(text, next, out _));
        }

        /// <summary>The word-separator characters of CSS Text Level 3, section 7.</summary>
        private static bool IsWordSeparator(int cp) =>
            cp is 0x20 or 0xA0 or 0x1361 or 0x10100 or 0x10101 or 0x1039F or 0x1091F;

        /// <summary>
        /// A character of a CSS block script, which justification spaces out character by character: Han (with its
        /// radicals, strokes and compatibility forms), Hiragana, Katakana, Bopomofo, Hangul, Yi, and the CJK symbols,
        /// punctuation and full-width forms.
        /// </summary>
        private static bool IsInterCharacter(int cp) =>
            cp is (>= 0x1100 and <= 0x11FF) // Hangul Jamo
                or (>= 0x2E80 and <= 0x2FDF) // CJK Radicals Supplement, Kangxi Radicals
                or (>= 0x3000 and <= 0x30FF) // CJK Symbols and Punctuation, Hiragana, Katakana
                or (>= 0x3100 and <= 0x318F) // Bopomofo, Hangul Compatibility Jamo
                or (>= 0x31A0 and <= 0x31FF) // Bopomofo Extended, CJK Strokes, Katakana Phonetic Extensions
                or (>= 0x3200 and <= 0x4DBF) // Enclosed CJK, CJK Compatibility, CJK Extension A
                or (>= 0x4E00 and <= 0x9FFF) // CJK Unified Ideographs
                or (>= 0xA000 and <= 0xA4CF) // Yi Syllables and Radicals
                or (>= 0xA960 and <= 0xA97F) // Hangul Jamo Extended-A
                or (>= 0xAC00 and <= 0xD7FF) // Hangul Syllables, Hangul Jamo Extended-B
                or (>= 0xF900 and <= 0xFAFF) // CJK Compatibility Ideographs
                or (>= 0xFE30 and <= 0xFE4F) // CJK Compatibility Forms
                or (>= 0xFF00 and <= 0xFFEF) // Half-width and Full-width Forms
                or (>= 0x1B000 and <= 0x1B16F) // Kana Supplement, Extended-A, Small Kana Extension
                or (>= 0x20000 and <= 0x3FFFF); // CJK Extensions B onwards, Compatibility Supplement
    }
}
