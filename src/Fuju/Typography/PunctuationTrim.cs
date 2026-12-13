using System.Numerics;

namespace Fuju.Typography;

/// <summary>
/// Takes the blank half out of full-width punctuation where two marks meet (<see cref="TextSpacingTrim.Normal"/>),
/// in the glyphs of a shaped piece of left-to-right text.
/// </summary>
internal static class PunctuationTrim
{
    private enum Mark : byte
    {
        None,

        /// <summary>An opening bracket or quotation mark: its ink is in the end half of its square.</summary>
        Opening,

        /// <summary>A closing bracket or quotation mark, a comma, a full stop, a colon: its ink is in the start half.</summary>
        Closing,

        /// <summary>The katakana middle dot, centred in its square: beside it a mark gives up its blank half.</summary>
        MiddleDot,

        /// <summary>The ideographic space.</summary>
        Space,
    }

    // A full-width glyph advances by an em, give or take what a font rounds; a narrower one is proportional or was
    // compressed by the font's own features, and is left alone.
    private const float FullWidthMin = 0.9f, FullWidthMax = 1.1f;

    // How far past the middle of its square a glyph's ink may reach and still count as in one half, in ems.
    private const float InkTolerance = 0.03f;

    // The size outlines are read at.
    private const float InkSize = 64;

    private static readonly Dictionary<uint, (float Left, float Right)> s_ink = [];
    private static ITextSystem? s_inkSystem;
    private static PathBuilder? s_outline;

    /// <summary>The characters whose start half was trimmed by the last <see cref="Apply"/>, in order.</summary>
    internal static int[] TrimmedStarts = new int[8];

    /// <summary>How many <see cref="TrimmedStarts"/> holds.</summary>
    internal static int TrimmedStartCount;

    /// <summary>Whether a piece of text has a character that could be trimmed: text without one runs none of this.</summary>
    internal static bool MayApply(ReadOnlySpan<char> text) => text.IndexOfAnyInRange('‘', '｠') >= 0 && HasMark(text);

    private static bool HasMark(ReadOnlySpan<char> text)
    {
        foreach (char c in text)
        {
            if (c >= '‘' && Classify(c) is Mark.Opening or Mark.Closing)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Trims the glyphs of the piece of <paramref name="text"/> from <paramref name="start"/>, as shaped left to right
    /// from 0 to <paramref name="width"/>: a closing mark's blank end before a mark, an opening mark's blank start
    /// after one. Returns how much narrower the piece became, and lists the characters whose start was trimmed
    /// (<see cref="TrimmedStarts"/>), whose glyph now lies before the place the character takes.
    /// </summary>
    /// <remarks>
    /// What is beside a mark is read from the text, across the piece's ends too, so that a piece shaped alone is set as
    /// it is inside its paragraph. A neighbour inside the piece must be full width itself; one outside it is taken to
    /// be, unless it is a quotation mark, which a Latin font sets narrow.
    /// </remarks>
    internal static float Apply(ITextSystem textSystem, Span<ShapedGlyph> glyphs, ReadOnlySpan<char> text, int start, int length, float size, float width)
    {
        TrimmedStartCount = 0;
        int end = start + length;
        float removed = 0;
        float previousAdvance = 0;
        bool previousTrimmedEnd = false;
        for (int g = 0; g < glyphs.Length; g++)
        {
            ref ShapedGlyph glyph = ref glyphs[g];
            float advance = (g + 1 < glyphs.Length ? glyphs[g + 1].X : width) - glyph.X; // the next glyph is not moved yet
            glyph.X -= removed;
            int at = glyph.Cluster;
            bool trimmedEnd = false;
            Mark mark = (uint)at < (uint)text.Length && text[at] >= '‘' ? Classify(text[at]) : Mark.None;
            if (mark is Mark.Opening or Mark.Closing && IsFullWidth(advance, size) && IsOneCharacter(glyphs, g, at, end))
            {
                if (mark == Mark.Closing)
                {
                    Mark next = at + 1 < text.Length ? Classify(text[at + 1]) : Mark.None;
                    if (next != Mark.None && NeighbourIsFullWidth(text, at + 1, next, at + 1 < end, at + 1 < end ? AdvanceOf(glyphs, g + 1, at + 1, width) : 0, size) &&
                        Ink(textSystem, glyph).Right * size <= (advance / 2) + (InkTolerance * size))
                    {
                        removed += advance / 2;
                        trimmedEnd = true;
                    }
                }
                else
                {
                    Mark previous = at > 0 ? Classify(text[at - 1]) : Mark.None;
                    bool inside = at - 1 >= start && g > 0 && glyphs[g - 1].Cluster == at - 1;

                    // After a closing mark the blank between the two is the closing mark's to give up; the opening
                    // mark gives up its own only when that one could not (a comma centred in its square).
                    bool beside = previous switch
                    {
                        Mark.None => false,
                        Mark.Closing => inside && !previousTrimmedEnd && IsFullWidth(previousAdvance, size),
                        _ => NeighbourIsFullWidth(text, at - 1, previous, inside, previousAdvance, size),
                    };
                    if (beside && Ink(textSystem, glyph).Left * size >= (advance / 2) - (InkTolerance * size))
                    {
                        glyph.X -= advance / 2;
                        removed += advance / 2;
                        if (TrimmedStartCount == TrimmedStarts.Length)
                            Array.Resize(ref TrimmedStarts, TrimmedStarts.Length * 2);
                        TrimmedStarts[TrimmedStartCount++] = at;
                    }
                }
            }

            previousAdvance = advance;
            previousTrimmedEnd = trimmedEnd;
        }

        return removed;
    }

    private static bool IsFullWidth(float advance, float size) => advance >= FullWidthMin * size && advance <= FullWidthMax * size;

    /// <summary>Whether a glyph is all of one character and nothing else: not a ligature, a mark's base or a part of a cluster.</summary>
    private static bool IsOneCharacter(ReadOnlySpan<ShapedGlyph> glyphs, int g, int at, int end) =>
        (g == 0 || glyphs[g - 1].Cluster != at) && (g + 1 < glyphs.Length ? glyphs[g + 1].Cluster == at + 1 : at + 1 == end);

    private static float AdvanceOf(ReadOnlySpan<ShapedGlyph> glyphs, int g, int at, float width) =>
        g < glyphs.Length && glyphs[g].Cluster == at ? (g + 1 < glyphs.Length ? glyphs[g + 1].X : width) - glyphs[g].X : 0;

    private static bool NeighbourIsFullWidth(ReadOnlySpan<char> text, int at, Mark mark, bool inside, float advance, float size) =>
        mark == Mark.Space || (inside ? IsFullWidth(advance, size) : text[at] is not (>= '‘' and <= '”'));

    /// <summary>Where a glyph's ink starts and ends across its square, in ems; nothing for a glyph without an outline.</summary>
    private static (float Left, float Right) Ink(ITextSystem textSystem, in ShapedGlyph glyph)
    {
        if (!ReferenceEquals(s_inkSystem, textSystem))
        {
            s_inkSystem = textSystem;
            s_ink.Clear();
        }

        uint key = ((uint)glyph.Font.Value << 16) | glyph.Glyph;
        if ((uint)glyph.Font.Value <= ushort.MaxValue && s_ink.TryGetValue(key, out (float Left, float Right) ink))
            return ink;

        // Without ink to read, the glyph is in neither half: it is never trimmed.
        ink = (float.NegativeInfinity, float.PositiveInfinity);
        PathBuilder outline = s_outline ??= new PathBuilder();
        outline.Clear();
        if (textSystem.AppendGlyphOutline(glyph.Font, glyph.Glyph, InkSize, outline, Matrix3x2.Identity))
        {
            // The outline's points, control points included: they hold the ink.
            ReadOnlySpan<float> points = outline.Coordinates;
            float left = float.PositiveInfinity, right = float.NegativeInfinity;
            for (int i = 0; i + 1 < points.Length; i += 2)
            {
                left = MathF.Min(left, points[i]);
                right = MathF.Max(right, points[i]);
            }

            if (left <= right)
                ink = (left / InkSize, right / InkSize);
        }

        outline.Clear();
        if ((uint)glyph.Font.Value <= ushort.MaxValue)
        {
            if (s_ink.Count >= 4096)
                s_ink.Clear();
            s_ink[key] = ink;
        }

        return ink;
    }

    /// <summary>Forgets the glyphs' ink, when the fonts behind the identifiers change.</summary>
    internal static void Clear() => s_ink.Clear();

    private static Mark Classify(char c) => c switch
    {
        '　' => Mark.Space,
        '・' => Mark.MiddleDot,
        '‘' or '“' or '〈' or '《' or '「' or '『' or '【' or '〔' or '〖' or '〘' or '〚' or '〝' or
            '（' or '［' or '｛' or '｟' => Mark.Opening,
        '’' or '”' or '〉' or '》' or '」' or '』' or '】' or '〕' or '〗' or '〙' or '〛' or '〞' or
            '〟' or '）' or '］' or '｝' or '｠' or '、' or '。' or '，' or '．' or '：' or '；' => Mark.Closing,
        _ => Mark.None,
    };
}
