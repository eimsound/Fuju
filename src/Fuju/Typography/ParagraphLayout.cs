using System.Runtime.CompilerServices;
using Fuju.Typography.Unicode;

namespace Fuju.Typography;

/// <summary>A stretch of a paragraph in one requested font and size, with the caller's style index.</summary>
internal struct StyleSpan
{
    public int Start;
    public int Length;
    public FontId Font;
    public float Size;

    /// <summary>The caller's index for colour and decorations; the layout only carries it through.</summary>
    public int Style;

    public StyleSpan(int start, int length, FontId font, float size, int style)
    {
        Start = start;
        Length = length;
        Font = font;
        Size = size;
        Style = style;
    }
}

/// <summary>What a paragraph is broken into lines with.</summary>
internal struct LineOptions : IEquatable<LineOptions>
{
    /// <summary>The width lines must fit, or infinity.</summary>
    public float MaxWidth;

    public TextWrapping Wrapping;

    /// <summary>The breaker for wrapping and for clean ellipsis cuts; null when not wrapping.</summary>
    public TextBreaker? Breaker;

    /// <summary>The most lines to produce; 0 for no limit.</summary>
    public int MaxLines;

    /// <summary>Whether a paragraph cut short by <see cref="MaxLines"/>, or a line wider than the space, ends with an ellipsis.</summary>
    public bool Ellipsis;

    /// <summary>Whether more text follows this paragraph, so that its last allowed line is cut short too.</summary>
    public bool MoreFollows;

    /// <summary>The line height in logical pixels, or NaN for each line's natural height.</summary>
    public float LineHeight;

    /// <summary>The distance between tab stops in logical pixels, or NaN for four times the paragraph's first font size.</summary>
    public float TabWidth;

    /// <summary>
    /// Stretches wrapped lines to <see cref="MaxWidth"/> (<see cref="TextAlignment.Justify"/>), or null. Only code that
    /// justifies creates one (<see cref="ParagraphLayout.Justifier"/>), so that other programs carry none of it.
    /// </summary>
    public LineJustifier? Justifier;

    public readonly bool Equals(LineOptions other) =>
        MaxWidth.Equals(other.MaxWidth) && Wrapping == other.Wrapping && ReferenceEquals(Breaker, other.Breaker) && MaxLines == other.MaxLines &&
        Ellipsis == other.Ellipsis && MoreFollows == other.MoreFollows && LineHeight.Equals(other.LineHeight) && TabWidth.Equals(other.TabWidth) &&
        ReferenceEquals(Justifier, other.Justifier);

    public override readonly bool Equals(object? obj) => obj is LineOptions other && Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine(MaxWidth, (int)Wrapping, MaxLines, Ellipsis, LineHeight, TabWidth);
}

/// <summary>One laid-out line of a paragraph. Indices are relative to the paragraph.</summary>
internal struct LayoutLine
{
    /// <summary>The first character.</summary>
    public int Start;

    /// <summary>One past the last character shown, trailing white space included (before an ellipsis, where the line was cut).</summary>
    public int End;

    /// <summary>One past the last character that belongs to the line; equals <see cref="End"/> unless an ellipsis cut it short.</summary>
    public int ContentEnd;

    /// <summary>The visual runs, in <see cref="ParagraphLayout"/>'s run list.</summary>
    public int RunStart;

    public int RunCount;

    /// <summary>The advance of everything on the line, trailing white space and ellipsis included.</summary>
    public float FullWidth;

    /// <summary>The advance of the trailing white space, which hangs and is not aligned.</summary>
    public float TrailingWidth;

    /// <summary>The line's top, relative to the paragraph's top.</summary>
    public float Top;

    public float Height;

    /// <summary>The baseline, relative to the paragraph's top.</summary>
    public float Baseline;

    public float Ascent;

    public float Descent;

    /// <summary>The width that counts for alignment and measuring: without the trailing white space.</summary>
    public readonly float Width => FullWidth - TrailingWidth;
}

/// <summary>A visual run of a line: one style and one level, with its glyphs.</summary>
internal struct VisualRun
{
    /// <summary>The first character, relative to the paragraph; for an ellipsis, where it stands in for the rest.</summary>
    public int Start;

    public int Length;

    public byte Level;

    /// <summary>The caller's style index.</summary>
    public int Style;

    public FontId Font;

    public float Size;

    /// <summary>The run's left edge, relative to the line's left end.</summary>
    public float X;

    public float Width;

    /// <summary>The glyphs, in <see cref="ParagraphLayout"/>'s line glyph list; X relative to the run's left edge.</summary>
    public int GlyphStart;

    public int GlyphCount;

    public bool IsTab;

    public bool IsEllipsis;

    public readonly bool IsRightToLeft => (Level & 1) != 0;

    public readonly int End => Start + Length;
}

/// <summary>
/// One paragraph shaped and broken into lines: bidirectional levels, runs of one style and level shaped through the
/// text system, lines, their visual runs and glyphs, and the geometry queries editing needs (caret positions, hit
/// testing, selection ranges). Text between hard line breaks only; the caller splits paragraphs.
/// </summary>
/// <remarks>
/// <para>
/// Shaping (<see cref="Shape"/>) runs when the text or its styles change; breaking (<see cref="Break"/>) when the
/// width or the options change, and reuses the shaped glyphs: a run that a line takes whole is copied, a run a
/// break cuts is sliced at cluster boundaries, and reshaped only where a joining script (Arabic and its relatives)
/// meets the cut, since its letters change form there. Every array grows and is reused, so neither shaping nor
/// breaking allocates once the arrays are large enough.
/// </para>
/// <para>Not thread-safe; the shared scratch state belongs to the UI thread.</para>
/// </remarks>
internal sealed partial class ParagraphLayout
{
    private const char Tab = '\t';
    private const char EllipsisChar = '\u2026';
    private const byte ClusterStartFlag = 1;

    /// <summary>
    /// A character that is not at a grapheme boundary (the rest of an emoji sequence, the second of a pair of regional
    /// indicators, a low surrogate): no caret stops before it. Inside a cluster it has no advance of its own.
    /// </summary>
    private const byte InsideGraphemeFlag = 2;

    /// <summary>
    /// The longest run sent to the text system at once. Shaping cost grows faster than the length on some systems,
    /// and Core Text declines to typeset some runs of ten thousand characters; longer runs are cut at a space.
    /// </summary>
    internal const int MaxItemLength = 1024;

    private static BidiResolver? s_bidi;
    private static readonly GlyphBuffer s_buffer = new(256);
    private static byte[] s_lineLevels = new byte[256];
    private static BidiRun[] s_bidiRuns = new BidiRun[16];
    private static MetricsEntry[] s_metrics = new MetricsEntry[16];
    private static int s_metricsCount;
    private static ITextSystem? s_metricsSystem;

    private int _length;
    private byte _level;
    private byte[] _levels = [];
    private float[] _advances = [];
    private byte[] _flags = [];
    private byte[] _breaks = [];
    private bool _breaksValid;
    private Item[] _items = new Item[2];
    private int _itemCount;
    private ShapedGlyph[] _glyphs = [];
    private int _glyphCount;
    private FontId _defaultFont;
    private float _defaultSize;
    private int _defaultStyle;
    private string? _language;
    private ITextSystem? _shapedWith;
    private TextBreaker? _shapedBreaker;

    private LayoutLine[] _lines = new LayoutLine[1];
    private int _lineCount;
    private VisualRun[] _runs = new VisualRun[2];
    private int _runCount;
    private ShapedGlyph[] _lineGlyphs = [];
    private int _lineGlyphCount;
    private bool _truncated;
    private bool _broken;
    private LineOptions _brokenWith;

    /// <summary>The paragraph's length in code units, without its separator.</summary>
    public int Length => _length;

    /// <summary>The paragraph embedding level: 0 left to right, 1 right to left.</summary>
    public byte Level => _level;

    public bool IsRightToLeft => (_level & 1) != 0;

    /// <summary>Whether the text has been shaped since it last changed.</summary>
    public bool IsShaped => _shapedWith is not null;

    /// <summary>Whether lines are laid out for the current shaping.</summary>
    public bool IsBroken => _broken;

    /// <summary>Whether <see cref="Break"/> stopped before the end of the text (a line limit) or cut a line with an ellipsis.</summary>
    public bool IsTruncated => _truncated;

    public int LineCount => _lineCount;

    /// <summary>The height of all lines.</summary>
    public float Height => _lineCount == 0 ? 0 : _lines[_lineCount - 1].Top + _lines[_lineCount - 1].Height;

    /// <summary>The width of the widest line, without trailing white space.</summary>
    public float Width { get; private set; }

    public ReadOnlySpan<LayoutLine> Lines => new(_lines, 0, _lineCount);

    public ref readonly LayoutLine LineAt(int index) => ref _lines[index];

    public ReadOnlySpan<VisualRun> RunsOf(in LayoutLine line) => new(_runs, line.RunStart, line.RunCount);

    public ReadOnlySpan<ShapedGlyph> GlyphsOf(in VisualRun run) => new(_lineGlyphs, run.GlyphStart, run.GlyphCount);

    /// <summary>The advance of one character as last laid out (a ligature's advance is shared by its characters).</summary>
    public float AdvanceAt(int index) => _advances[index];

    /// <summary>
    /// The number of characters from <paramref name="start"/> to <paramref name="end"/> that start a cluster: a
    /// grapheme cluster when the paragraph was shaped with a breaker, else one of the shaper's clusters, never the low
    /// half of a surrogate pair. Text effects number the clusters of a range by it.
    /// </summary>
    public int CountClusters(int start, int end)
    {
        int count = 0;
        bool graphemes = _shapedBreaker is not null;
        for (int i = start; i < end; i++)
        {
            byte flags = _flags[i];
            if ((flags & InsideGraphemeFlag) == 0 && (graphemes || (flags & ClusterStartFlag) != 0))
                count++;
        }

        return count;
    }

    /// <summary>Drops the shaping, so that the next <see cref="Shape"/> shapes again.</summary>
    public void Invalidate()
    {
        _shapedWith = null;
        _broken = false;
    }

    /// <summary>Drops the lines, so that the next <see cref="Break"/> breaks again.</summary>
    public void InvalidateLines() => _broken = false;

    /// <summary>
    /// Resolves the paragraph's levels and shapes it, unless it is already shaped with this text system.
    /// </summary>
    /// <param name="textSystem">The text system.</param>
    /// <param name="text">The paragraph, without its separator.</param>
    /// <param name="styles">Spans covering the text in order, relative to the paragraph; may be empty for empty text.</param>
    /// <param name="direction">How the base direction is chosen.</param>
    /// <param name="rightToLeft">The node's direction: the base for <see cref="TextDirection.Inherit"/> and for a paragraph without strong characters.</param>
    /// <param name="defaultFont">The font for an empty paragraph's metrics, and for text no span covers.</param>
    /// <param name="defaultSize">Its size.</param>
    /// <param name="defaultStyle">Its style index.</param>
    /// <param name="breaker">
    /// The breaker the paragraph is broken with, if any: with one, the caret stops are the grapheme boundaries; without
    /// (unwrapped text that is not edited or selected, which carries no grapheme tables) they are the clusters' characters.
    /// </param>
    /// <param name="language">The language of the text (<see cref="ShapingRun.Language"/>), or null.</param>
    public void Shape(ITextSystem textSystem, ReadOnlySpan<char> text, ReadOnlySpan<StyleSpan> styles, TextDirection direction, bool rightToLeft,
        FontId defaultFont, float defaultSize, int defaultStyle, TextBreaker? breaker = null, string? language = null)
    {
        if (ReferenceEquals(_shapedWith, textSystem) && ReferenceEquals(_shapedBreaker, breaker))
            return;
        _shapedBreaker = breaker;
        _brokenWith.Justifier = null; // The advances are measured again: no justified line's widening is left to undo.
        _widenedCount = 0;
        _length = text.Length;
        _defaultFont = defaultFont;
        _defaultSize = defaultSize;
        _defaultStyle = defaultStyle;
        _language = language;
        _broken = false;
        _breaksValid = false;
        EnsureCharCapacity(text.Length);
        ResolveLevels(text, direction, rightToLeft);
        BuildItems(text, styles);
        ShapeItems(textSystem, text, breaker);
        _shapedWith = textSystem;
    }

    // ---- Levels and items ----

    private void ResolveLevels(ReadOnlySpan<char> text, TextDirection direction, bool rightToLeft)
    {
        bool rtl = direction switch
        {
            TextDirection.LeftToRight => false,
            TextDirection.RightToLeft => true,
            TextDirection.Inherit => rightToLeft,
            _ => FirstStrongIsRightToLeft(text) ?? rightToLeft,
        };
        _level = rtl ? (byte)1 : (byte)0;
        Span<byte> levels = _levels.AsSpan(0, text.Length);
        if (!rtl && !NeedsBidi(text))
        {
            levels.Clear();
            return;
        }

        s_bidi ??= new BidiResolver();
        s_bidi.ResolveParagraph(text, rtl ? BidiParagraphDirection.RightToLeft : BidiParagraphDirection.LeftToRight, levels);
    }

    /// <summary>Whether left-to-right text holds anything that can have another level: right-to-left letters, Arabic digits or bidi controls.</summary>
    private static bool NeedsBidi(ReadOnlySpan<char> text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] >= '\u0590')
                return true;
        }

        return false;
    }

    /// <summary>Rules P2 and P3, skipping isolates: the direction of the first strong character, or null.</summary>
    internal static bool? FirstStrongIsRightToLeft(ReadOnlySpan<char> text)
    {
        int isolates = 0;
        for (int i = 0; i < text.Length;)
        {
            int cp = CodePoints.DecodeAt(text, i, out int size);
            i += size;
            if (cp < 0x80)
            {
                if ((uint)((cp | 0x20) - 'a') <= 'z' - 'a' && isolates == 0)
                    return false;
                continue;
            }

            switch (UnicodeProperties.GetBidiClass(cp))
            {
                case BidiClass.LeftToRight when isolates == 0:
                    return false;
                case BidiClass.RightToLeft or BidiClass.ArabicLetter when isolates == 0:
                    return true;
                case BidiClass.LeftToRightIsolate or BidiClass.RightToLeftIsolate or BidiClass.FirstStrongIsolate:
                    isolates++;
                    break;
                case BidiClass.PopDirectionalIsolate when isolates > 0:
                    isolates--;
                    break;
            }
        }

        return null;
    }

    private void BuildItems(ReadOnlySpan<char> text, ReadOnlySpan<StyleSpan> styles)
    {
        _itemCount = 0;
        int spanIndex = 0;
        int i = 0;
        while (i < text.Length)
        {
            while (spanIndex < styles.Length && styles[spanIndex].Start + styles[spanIndex].Length <= i)
                spanIndex++;
            StyleSpan span = spanIndex < styles.Length && styles[spanIndex].Start <= i
                ? styles[spanIndex]
                : new StyleSpan(i, text.Length - i, _defaultFont, _defaultSize, _defaultStyle);
            int spanEnd = Math.Min(text.Length, span.Start + span.Length);
            if (spanIndex < styles.Length && styles[spanIndex].Start > i)
                spanEnd = Math.Min(spanEnd, styles[spanIndex].Start);

            byte level = _levels[i];
            bool tab = text[i] == Tab;
            int end = i + 1;
            if (!tab)
            {
                while (end < spanEnd && _levels[end] == level && text[end] != Tab)
                    end++;
                if (end - i > MaxItemLength)
                    end = SplitPoint(text, i, i + MaxItemLength);
            }

            if (_itemCount == _items.Length)
                Array.Resize(ref _items, _items.Length * 2);
            _items[_itemCount++] = new Item
            {
                Start = i,
                Length = end - i,
                Level = level,
                Style = span.Style,
                Font = span.Font,
                Size = span.Size,
                IsTab = tab,
            };
            i = end;
        }
    }

    /// <summary>
    /// Where a run longer than <see cref="MaxItemLength"/> is cut for shaping: after the last space before the limit,
    /// so that nothing that kerns or joins across the cut is separated; failing a space, before the limit at a
    /// character that starts a cluster (not a mark, a low surrogate or a joiner).
    /// </summary>
    private static int SplitPoint(ReadOnlySpan<char> text, int start, int limit)
    {
        for (int i = limit; i > limit - 256 && i > start + 1; i--)
        {
            if (text[i - 1] == ' ')
                return i;
        }

        for (int i = limit; i > start + 1; i--)
        {
            char c = text[i];
            if (!char.IsLowSurrogate(c) && c != '‍' && System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) is not
                (System.Globalization.UnicodeCategory.NonSpacingMark or System.Globalization.UnicodeCategory.SpacingCombiningMark or System.Globalization.UnicodeCategory.EnclosingMark))
                return i;
        }

        return limit;
    }

    private void ShapeItems(ITextSystem textSystem, ReadOnlySpan<char> text, TextBreaker? breaker)
    {
        _glyphCount = 0;
        GlyphBuffer buffer = s_buffer;
        Span<byte> flags = _flags.AsSpan(0, _length);
        flags.Clear();
        if (breaker is not null)
        {
            breaker.MarkGraphemeInteriors(text[.._length], flags, InsideGraphemeFlag);
        }
        else
        {
            for (int i = 1; i < flags.Length; i++)
            {
                if (char.IsLowSurrogate(text[i]) && char.IsHighSurrogate(text[i - 1]))
                    flags[i] = InsideGraphemeFlag;
            }
        }
        for (int k = 0; k < _itemCount; k++)
        {
            ref Item item = ref _items[k];
            item.GlyphStart = _glyphCount;
            if (item.IsTab)
            {
                item.GlyphCount = 0;
                item.Width = 0;
                _advances[item.Start] = 0;
                _flags[item.Start] |= ClusterStartFlag;
                continue;
            }

            buffer.Clear();
            textSystem.ShapeRun(text, new ShapingRun(item.Start, item.Length, item.Font, item.Size, item.Level, _language), buffer);
            ReadOnlySpan<ShapedGlyph> glyphs = buffer.Glyphs;
            item.Width = buffer.RunCount > 0 ? buffer.RunWidths[0] : 0;
            item.GlyphCount = glyphs.Length;
            EnsureGlyphCapacity(ref _glyphs, _glyphCount + glyphs.Length);
            glyphs.CopyTo(_glyphs.AsSpan(_glyphCount));
            _glyphCount += glyphs.Length;
            ComputeAdvances(text, glyphs, item.Start, item.Length, item.Width);
        }
    }

    /// <summary>
    /// Shares a run's advance among its characters: each cluster (a run of glyphs with one cluster index, in visual
    /// order) spans from its first glyph's origin to the next cluster's, and its advance is divided equally among
    /// the graphemes it covers (the characters of a ligature, but not the parts of one emoji sequence), each share on
    /// the grapheme's first character. Records which characters start a cluster, and which are inside a grapheme.
    /// </summary>
    private void ComputeAdvances(ReadOnlySpan<char> text, ReadOnlySpan<ShapedGlyph> glyphs, int start, int length, float width)
    {
        Span<float> advances = _advances.AsSpan(start, length);
        Span<byte> flags = _flags.AsSpan(start, length);
        advances.Clear();
        for (int i = 0; i < flags.Length; i++)
            flags[i] &= InsideGraphemeFlag; // The grapheme boundaries stay; the clusters are found again.
        if (glyphs.IsEmpty)
        {
            if (length > 0)
            {
                flags[0] |= ClusterStartFlag;
                advances[0] = width;
            }

            return;
        }

        // A cluster's left edge is the leftmost origin of its glyphs (a mark or a ligature part may sit left of the
        // first), clamped so that edges never go backwards; its right edge is the next cluster's left edge.
        int g = 0;
        int previous = -1;
        float previousLeft = 0;
        while (g <= glyphs.Length)
        {
            int cluster = g < glyphs.Length ? glyphs[g].Cluster : -1;
            float left = width;
            int next = g;
            if (g < glyphs.Length)
            {
                left = glyphs[g].X;
                while (next < glyphs.Length && glyphs[next].Cluster == cluster)
                    left = Math.Min(left, glyphs[next++].X);
                left = Math.Max(left, previous >= 0 ? previousLeft : 0);
            }

            if (previous >= 0)
            {
                int local = previous - start;
                if ((uint)local < (uint)length)
                {
                    advances[local] += Math.Max(0, left - previousLeft);
                    flags[local] |= ClusterStartFlag;
                }
            }

            if (g == glyphs.Length)
                break;
            previous = cluster;
            previousLeft = left;
            g = next;
        }

        flags[0] |= ClusterStartFlag;

        // Divide each cluster's advance among the graphemes up to the next cluster.
        int c = 0;
        while (c < length)
        {
            int e = c + 1;
            while (e < length && (flags[e] & ClusterStartFlag) == 0)
                e++;
            if (e - c > 1)
            {
                int stops = 1;
                for (int j = c + 1; j < e; j++)
                    stops += (flags[j] & InsideGraphemeFlag) == 0 ? 1 : 0;
                float share = advances[c] / stops;
                for (int j = c + 1; j < e; j++)
                    advances[j] = (flags[j] & InsideGraphemeFlag) == 0 ? share : 0;
                advances[c] = share;
            }

            c = e;
        }
    }

    // ---- Lines ----

    /// <summary>Breaks the shaped paragraph into lines, unless it is already broken with the same options.</summary>
    /// <param name="textSystem">The text system it was shaped with.</param>
    /// <param name="text">The same text as was shaped.</param>
    /// <param name="options">The options.</param>
    /// <returns>The number of lines.</returns>
    public int Break(ITextSystem textSystem, ReadOnlySpan<char> text, in LineOptions options)
    {
        if (_broken && _brokenWith.Equals(options))
            return _lineCount;
        _brokenWith.Justifier?.Restore(this); // Undoes the last justification's widening of the advances.
        _brokenWith = options;
        _broken = true;
        _lineCount = 0;
        _runCount = 0;
        _lineGlyphCount = 0;
        _truncated = false;
        Width = 0;

        bool wrap = options.Wrapping != TextWrapping.NoWrap && options.Breaker is not null && float.IsFinite(options.MaxWidth);
        if (wrap && !_breaksValid)
        {
            if (options.Wrapping == TextWrapping.Wrap)
                options.Breaker!.GetLineBreaks(text, _breaks.AsSpan(0, _length));
            else
                FillGraphemeBreaks(options.Breaker!, text);
            _breaksValid = options.Wrapping == TextWrapping.Wrap;
        }

        float tabWidth = options.TabWidth > 0 ? options.TabWidth : 4 * (_itemCount > 0 ? _items[0].Size : _defaultSize);
        float top = 0;
        int start = 0;
        do
        {
            bool lastAllowed = options.MaxLines > 0 && _lineCount == options.MaxLines - 1;
            int end = FindLineEnd(text, start, options, wrap, tabWidth);
            bool more = end < _length;
            bool cut = lastAllowed && (more || options.MoreFollows);
            bool overflows = options.Ellipsis && float.IsFinite(options.MaxWidth) && LogicalWidth(text, start, end, tabWidth, out _) > options.MaxWidth;
            if ((cut || overflows) && options.Ellipsis)
            {
                BuildEllipsisLine(textSystem, text, start, end, options, tabWidth, ref top);
                _truncated = true;
                break;
            }

            BuildLine(textSystem, text, start, end, end, options, tabWidth, ref top, ellipsis: false);
            if (cut)
            {
                _truncated = true;
                break;
            }

            start = end;
        }
        while (start < _length);

        // After every line is built: slicing a run measures the advances before the cut with the shaped values.
        if (wrap)
            options.Justifier?.Justify(this, text, options.MaxWidth);
        return _lineCount;
    }

    /// <summary>For anywhere-wrapping: a break is allowed at every grapheme boundary.</summary>
    private void FillGraphemeBreaks(TextBreaker breaker, ReadOnlySpan<char> text)
    {
        Span<byte> breaks = _breaks.AsSpan(0, _length);
        breaks.Clear();
        int i = 0;
        while (i < _length)
        {
            int next = breaker.NextGrapheme(text, i);
            if (next <= i)
                next = i + 1;
            breaks[next - 1] = (byte)LineBreakOpportunity.Allowed;
            i = next;
        }
    }

    /// <summary>The greedy choice: as much as fits, ending at the last break opportunity; trailing white space hangs.</summary>
    private int FindLineEnd(ReadOnlySpan<char> text, int start, in LineOptions options, bool wrap, float tabWidth)
    {
        if (!wrap)
            return _length;
        float max = options.MaxWidth;
        float x = 0;
        int lastBreak = -1;
        for (int i = start; i < _length; i++)
        {
            char c = text[i];
            float advance = c == Tab ? TabAdvance(x, tabWidth) : _advances[i];
            if (c == Tab)
                _advances[i] = advance;
            bool space = IsHangingSpace(c);
            if (!space && x + advance > max && i > start)
            {
                // Overflow at i: break at the last opportunity, or, for a word wider than the line, before i.
                if (lastBreak > start)
                    return lastBreak;
                return EmergencyBreak(options.Breaker!, text, start, i);
            }

            // Spaces hang: they never make the line overflow.
            x += advance;
            if (_breaks[i] != (byte)LineBreakOpportunity.None && i + 1 < _length)
                lastBreak = i + 1;
        }

        return _length;
    }

    /// <summary>A break between grapheme clusters at or before <paramref name="overflow"/>, keeping at least one cluster on the line.</summary>
    private int EmergencyBreak(TextBreaker breaker, ReadOnlySpan<char> text, int start, int overflow)
    {
        int at = overflow;
        if (!breaker.IsGraphemeBoundary(text, at))
            at = breaker.PreviousGrapheme(text, at);
        if (at <= start)
            at = breaker.NextGrapheme(text, start);
        return Math.Clamp(at, start + 1, _length);
    }

    private static float TabAdvance(float x, float tabWidth)
    {
        float next = (MathF.Floor(x / tabWidth) + 1) * tabWidth;
        return next - x;
    }

    /// <summary>White space that hangs at the end of a line (Bidi_Class WS or a tab is not; spaces and ideographic spaces are).</summary>
    private static bool IsHangingSpace(char c) => c is ' ' or '\u3000' or '\u1680' or (>= '\u2000' and <= '\u200A' and not '\u2007') or '\u205F';

    /// <summary>The logical advance of a range, with tabs placed; and the trailing white space's share.</summary>
    private float LogicalWidth(ReadOnlySpan<char> text, int start, int end, float tabWidth, out float trailing)
    {
        float x = 0;
        trailing = 0;
        for (int i = start; i < end; i++)
        {
            char c = text[i];
            float advance = c == Tab ? TabAdvance(x, tabWidth) : _advances[i];
            if (c == Tab)
                _advances[i] = advance;
            x += advance;
            trailing = IsHangingSpace(c) ? trailing + advance : 0;
        }

        return x - trailing;
    }

    private void BuildEllipsisLine(ITextSystem textSystem, ReadOnlySpan<char> text, int start, int end, in LineOptions options, float tabWidth, ref float top)
    {
        // The ellipsis takes the style of the last character it follows.
        int styleAt = Math.Max(start, Math.Min(end, _length) - 1);
        ref Item styleItem = ref _items[ItemAt(styleAt)];
        GlyphBuffer buffer = s_buffer;
        buffer.Clear();
        ReadOnlySpan<char> ellipsis = [EllipsisChar];
        textSystem.ShapeRun(ellipsis, new ShapingRun(0, 1, styleItem.Font, styleItem.Size, _level, _language), buffer);
        float ellipsisWidth = buffer.RunCount > 0 ? buffer.RunWidths[0] : 0;

        // As many whole clusters as fit before the ellipsis.
        float max = float.IsFinite(options.MaxWidth) ? options.MaxWidth : float.PositiveInfinity;
        float x = 0;
        int cut = start;
        int i = start;
        while (i < end)
        {
            int next = NextClusterStart(options.Breaker, text, i, end);
            float advance = 0;
            for (int j = i; j < next; j++)
                advance += text[j] == Tab ? TabAdvance(x + advance, tabWidth) : _advances[j];
            if (x + advance + ellipsisWidth > max)
                break;
            x += advance;
            i = next;
            if (!IsHangingSpace(text[next - 1]))
                cut = next;
        }

        BuildLine(textSystem, text, start, cut, end, options, tabWidth, ref top, ellipsis: true);

        // Building the line may have reshaped through the buffer: shape the ellipsis again, then append it at the
        // paragraph's end side.
        buffer.Clear();
        textSystem.ShapeRun(ellipsis, new ShapingRun(0, 1, styleItem.Font, styleItem.Size, _level, _language), buffer);
        ref LayoutLine line = ref _lines[_lineCount - 1];
        EnsureGlyphCapacity(ref _lineGlyphs, _lineGlyphCount + buffer.Count);
        buffer.Glyphs.CopyTo(_lineGlyphs.AsSpan(_lineGlyphCount));
        var run = new VisualRun
        {
            Start = cut,
            Length = 0,
            Level = _level,
            Style = styleItem.Style,
            Font = styleItem.Font,
            Size = styleItem.Size,
            Width = ellipsisWidth,
            GlyphStart = _lineGlyphCount,
            GlyphCount = buffer.Count,
            IsEllipsis = true,
        };
        _lineGlyphCount += buffer.Count;
        AddRun(run);
        line.RunCount++;
        float contentWidth = line.FullWidth - line.TrailingWidth;
        if (IsRightToLeft)
        {
            // Visually first: shift the line's runs right and put the ellipsis at the left.
            Span<VisualRun> runs = _runs.AsSpan(line.RunStart, line.RunCount);
            VisualRun last = runs[^1];
            for (int r = runs.Length - 1; r > 0; r--)
            {
                runs[r] = runs[r - 1];
                runs[r].X += ellipsisWidth - line.TrailingWidth;
            }

            last.X = 0;
            runs[0] = last;
        }
        else
        {
            _runs[line.RunStart + line.RunCount - 1].X = contentWidth;
        }

        line.TrailingWidth = 0;
        line.FullWidth = contentWidth + ellipsisWidth;
        Width = Math.Max(Width, line.FullWidth);
        UpdateLineMetrics(textSystem, ref line, styleItem.Font, styleItem.Size, options, ref top, refit: true);
    }

    private int NextClusterStart(TextBreaker? breaker, ReadOnlySpan<char> text, int i, int end)
    {
        if (breaker is not null)
            return Math.Min(end, Math.Max(i + 1, breaker.NextGrapheme(text, i)));
        int next = i + 1;
        while (next < end && (_flags[next] & ClusterStartFlag) == 0)
            next++;
        return next;
    }

    /// <summary>Lays out one line from <paramref name="start"/> to <paramref name="end"/>: levels, visual runs, glyphs, metrics.</summary>
    private void BuildLine(ITextSystem textSystem, ReadOnlySpan<char> text, int start, int end, int contentEnd, in LineOptions options, float tabWidth, ref float top, bool ellipsis)
    {
        if (_lineCount == _lines.Length)
            Array.Resize(ref _lines, _lines.Length * 2);
        ref LayoutLine line = ref _lines[_lineCount++];
        line = default;
        line.Start = start;
        line.End = end;
        line.ContentEnd = contentEnd;
        line.RunStart = _runCount;

        int length = end - start;
        float x = 0;
        if (length > 0)
        {
            // Tabs advance to the next stop measured from the line's logical start.
            float logical = 0;
            for (int i = start; i < end; i++)
            {
                if (text[i] == Tab)
                    _advances[i] = TabAdvance(logical, tabWidth);
                logical += _advances[i];
            }

            if (s_lineLevels.Length < length)
                s_lineLevels = new byte[Math.Max(length, s_lineLevels.Length * 2)];
            Span<byte> lineLevels = s_lineLevels.AsSpan(0, length);
            if (_level == 0 && AllZero(_levels.AsSpan(start, length)))
            {
                lineLevels.Clear();
            }
            else
            {
                BidiResolver.ResolveLineLevels(text.Slice(start, length), _levels.AsSpan(start, length), _level, lineLevels);
            }

            if (s_bidiRuns.Length < length)
                s_bidiRuns = new BidiRun[Math.Max(length, s_bidiRuns.Length * 2)];
            int bidiCount;
            if (_level == 0 && AllZero(lineLevels))
            {
                s_bidiRuns[0] = new BidiRun(0, length, 0);
                bidiCount = 1;
            }
            else
            {
                bidiCount = BidiResolver.GetVisualRuns(lineLevels, s_bidiRuns);
            }
            for (int b = 0; b < bidiCount; b++)
            {
                BidiRun bidi = s_bidiRuns[b];
                int runStart = start + bidi.Start;
                int runEnd = runStart + bidi.Length;
                int first = ItemAt(runStart);
                int last = ItemAt(runEnd - 1);
                if ((bidi.Level & 1) == 0)
                {
                    for (int k = first; k <= last; k++)
                        x = AddPiece(textSystem, text, k, runStart, runEnd, bidi.Level, x);
                }
                else
                {
                    for (int k = last; k >= first; k--)
                        x = AddPiece(textSystem, text, k, runStart, runEnd, bidi.Level, x);
                }
            }
        }

        line.RunCount = _runCount - line.RunStart;
        line.FullWidth = x;
        float trailing = 0;
        for (int i = end - 1; i >= start && IsHangingSpace(text[i]); i--)
            trailing += _advances[i];
        line.TrailingWidth = Math.Min(trailing, x);
        if (!ellipsis)
            Width = Math.Max(Width, line.Width);

        int styleIndex = length > 0 ? ItemAt(start) : (_itemCount > 0 ? Math.Min(ItemAt(Math.Max(0, start - 1)), _itemCount - 1) : -1);
        FontId font = styleIndex >= 0 ? _items[styleIndex].Font : _defaultFont;
        float size = styleIndex >= 0 ? _items[styleIndex].Size : _defaultSize;
        UpdateLineMetrics(textSystem, ref line, font, size, options, ref top, refit: false);
    }

    private static bool AllZero(ReadOnlySpan<byte> levels) => levels.IndexOfAnyExcept((byte)0) < 0;

    /// <summary>The line's ascent and descent from every face it uses (at least the given one), its height and baseline.</summary>
    private void UpdateLineMetrics(ITextSystem textSystem, ref LayoutLine line, FontId font, float size, in LineOptions options, ref float top, bool refit)
    {
        if (refit)
            top = line.Top;
        FontMetrics metrics = Metrics(textSystem, font, size);
        float ascent = metrics.Ascent;
        float descent = metrics.Descent;
        ReadOnlySpan<VisualRun> runs = RunsOf(line);
        for (int r = 0; r < runs.Length; r++)
        {
            ref readonly VisualRun run = ref runs[r];
            if (run.Font != font || run.Size != size)
            {
                FontMetrics m = Metrics(textSystem, run.Font, run.Size);
                ascent = Math.Max(ascent, m.Ascent);
                descent = Math.Max(descent, m.Descent);
            }

            // Fallback faces chosen inside the run.
            FontId seen = run.Font;
            ReadOnlySpan<ShapedGlyph> glyphs = GlyphsOf(run);
            for (int g = 0; g < glyphs.Length; g++)
            {
                if (glyphs[g].Font == seen)
                    continue;
                seen = glyphs[g].Font;
                FontMetrics m = Metrics(textSystem, seen, run.Size);
                ascent = Math.Max(ascent, m.Ascent);
                descent = Math.Max(descent, m.Descent);
            }
        }

        float natural = ascent + descent;
        float height = float.IsNaN(options.LineHeight) || !(options.LineHeight > 0) ? natural : options.LineHeight;
        line.Ascent = ascent;
        line.Descent = descent;
        line.Top = top;
        line.Height = height;
        line.Baseline = top + (height - natural) / 2 + ascent;
        top += height;
    }

    /// <summary>Adds the part of item <paramref name="k"/> inside a level run as a visual run, at <paramref name="x"/>.</summary>
    private float AddPiece(ITextSystem textSystem, ReadOnlySpan<char> text, int k, int runStart, int runEnd, byte level, float x)
    {
        ref Item item = ref _items[k];
        int ps = Math.Max(item.Start, runStart);
        int pe = Math.Min(item.Start + item.Length, runEnd);
        if (pe <= ps)
            return x;

        var run = new VisualRun
        {
            Start = ps,
            Length = pe - ps,
            Level = level,
            Style = item.Style,
            Font = item.Font,
            Size = item.Size,
            X = x,
            GlyphStart = _lineGlyphCount,
            IsTab = item.IsTab,
        };

        if (item.IsTab)
        {
            run.Width = _advances[ps];
            AddRun(run);
            return x + run.Width;
        }

        bool whole = ps == item.Start && pe == item.Start + item.Length;
        if (whole && level == item.Level)
        {
            ReadOnlySpan<ShapedGlyph> glyphs = new(_glyphs, item.GlyphStart, item.GlyphCount);
            EnsureGlyphCapacity(ref _lineGlyphs, _lineGlyphCount + glyphs.Length);
            glyphs.CopyTo(_lineGlyphs.AsSpan(_lineGlyphCount));
            _lineGlyphCount += glyphs.Length;
            run.GlyphCount = glyphs.Length;
            run.Width = item.Width;
        }
        else if (level != item.Level || NeedsReshape(text, item, ps, pe))
        {
            GlyphBuffer buffer = s_buffer;
            buffer.Clear();
            textSystem.ShapeRun(text, new ShapingRun(ps, pe - ps, item.Font, item.Size, level, _language), buffer);
            ReadOnlySpan<ShapedGlyph> glyphs = buffer.Glyphs;
            EnsureGlyphCapacity(ref _lineGlyphs, _lineGlyphCount + glyphs.Length);
            glyphs.CopyTo(_lineGlyphs.AsSpan(_lineGlyphCount));
            _lineGlyphCount += glyphs.Length;
            run.GlyphCount = glyphs.Length;
            run.Width = buffer.RunCount > 0 ? buffer.RunWidths[0] : 0;
            ComputeAdvances(text, glyphs, ps, pe - ps, run.Width);
        }
        else
        {
            // A slice at cluster boundaries: the glyphs whose cluster lies in the piece, moved to its left edge.
            float before = 0;
            float width = 0;
            for (int i = item.Start; i < item.Start + item.Length; i++)
            {
                if (i < ps)
                    before += _advances[i];
                else if (i < pe)
                    width += _advances[i];
            }

            float after = item.Width - before - width;
            float left = (item.Level & 1) == 0 ? before : after;
            ReadOnlySpan<ShapedGlyph> glyphs = new(_glyphs, item.GlyphStart, item.GlyphCount);
            EnsureGlyphCapacity(ref _lineGlyphs, _lineGlyphCount + glyphs.Length);
            int count = 0;
            for (int g = 0; g < glyphs.Length; g++)
            {
                ShapedGlyph glyph = glyphs[g];
                if (glyph.Cluster < ps || glyph.Cluster >= pe)
                    continue;
                glyph.X -= left;
                _lineGlyphs[_lineGlyphCount + count++] = glyph;
            }

            _lineGlyphCount += count;
            run.GlyphCount = count;
            run.Width = width;
        }

        AddRun(run);
        return x + run.Width;
    }

    /// <summary>Whether a cut at either end of a piece falls inside a joining script, whose letters change form at the cut.</summary>
    private static bool NeedsReshape(ReadOnlySpan<char> text, in Item item, int ps, int pe)
    {
        return (ps > item.Start && (IsJoining(text[ps - 1]) || IsJoining(text[ps]))) ||
               (pe < item.Start + item.Length && (IsJoining(text[pe - 1]) || IsJoining(text[pe])));
    }

    /// <summary>Arabic, Syriac, Thaana, N'Ko, Mandaic, Arabic supplements and presentation forms, Mongolian, Phags-pa.</summary>
    private static bool IsJoining(char c) =>
        c is (>= '\u0600' and <= '\u08FF') or (>= '\u1800' and <= '\u18AF') or (>= '\uA840' and <= '\uA87F') or
            (>= '\uFB50' and <= '\uFDFF') or (>= '\uFE70' and <= '\uFEFF');

    private void AddRun(in VisualRun run)
    {
        if (_runCount == _runs.Length)
            Array.Resize(ref _runs, _runs.Length * 2);
        _runs[_runCount++] = run;
    }

    private int ItemAt(int index)
    {
        // Binary search over items by start.
        int lo = 0;
        int hi = _itemCount - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (_items[mid].Start <= index)
                lo = mid;
            else
                hi = mid - 1;
        }

        return lo;
    }

    // ---- Geometry ----

    /// <summary>The line holding a character index; an index at a line's end belongs to the next line unless <paramref name="upstream"/>.</summary>
    public int LineOf(int index, bool upstream = false)
    {
        for (int l = 0; l < _lineCount; l++)
        {
            ref LayoutLine line = ref _lines[l];
            if (index < line.End || l == _lineCount - 1)
                return upstream && l > 0 && index == line.Start ? l - 1 : l;
        }

        return 0;
    }

    /// <summary>
    /// The caret's x position for a character index on a line, relative to the line's left end: the leading edge of
    /// the character at the index, or the trailing edge of the one before it when the index ends the line.
    /// </summary>
    public float CaretX(int lineIndex, int index)
    {
        ref LayoutLine line = ref _lines[lineIndex];
        ReadOnlySpan<VisualRun> runs = RunsOf(line);
        if (runs.IsEmpty)
            return IsRightToLeft ? line.FullWidth : 0;
        bool atEnd = index >= line.End || index >= line.ContentEnd;
        int target = atEnd ? Math.Max(line.Start, Math.Min(line.End, line.ContentEnd) - 1) : index;
        for (int r = 0; r < runs.Length; r++)
        {
            ref readonly VisualRun run = ref runs[r];
            if (run.IsEllipsis || target < run.Start || target >= run.End)
                continue;
            float before = 0;
            int stop = atEnd ? target + 1 : target;
            for (int i = run.Start; i < stop; i++)
                before += _advances[i];
            return run.IsRightToLeft ? run.X + run.Width - before : run.X + before;
        }

        return IsRightToLeft ? 0 : line.FullWidth;
    }

    /// <summary>The character boundary nearest to an x position on a line (relative to the line's left end).</summary>
    public int HitTest(int lineIndex, float x)
    {
        ref LayoutLine line = ref _lines[lineIndex];
        ReadOnlySpan<VisualRun> runs = RunsOf(line);
        int lineEnd = Math.Min(line.End, line.ContentEnd);
        bool lastLine = lineIndex == _lineCount - 1;

        // A line's end excludes the space it was broken after, except on the last line, so that a click past it stays on this line.
        int endCaret = lastLine || lineEnd == line.Start || line.TrailingWidth <= 0 ? lineEnd : lineEnd - 1;
        if (runs.IsEmpty)
            return line.Start;
        if (x <= runs[0].X)
            return VisualEdge(runs[0], left: true, endCaret);
        for (int r = 0; r < runs.Length; r++)
        {
            ref readonly VisualRun run = ref runs[r];
            if (x > run.X + run.Width && r < runs.Length - 1)
                continue;
            if (run.IsEllipsis)
                return run.Start;
            if (x >= run.X + run.Width)
                return VisualEdge(run, left: false, endCaret);
            float local = run.IsRightToLeft ? run.X + run.Width - x : x - run.X;
            float pos = 0;
            for (int i = run.Start; i < run.End;)
            {
                // A caret stop at each grapheme boundary, never inside an emoji sequence, a flag or a surrogate pair.
                float advance = _advances[i];
                int next = i + 1;
                while (next < run.End && (_flags[next] & InsideGraphemeFlag) != 0)
                    advance += _advances[next++];
                if (local < pos + advance / 2)
                    return Math.Min(i, endCaret);
                pos += advance;
                i = next;
            }

            return Math.Min(run.End, endCaret);
        }

        return endCaret;
    }

    private static int VisualEdge(in VisualRun run, bool left, int endCaret)
    {
        int index = left == run.IsRightToLeft ? run.End : run.Start;
        return Math.Min(index, endCaret);
    }

    /// <summary>
    /// Calls back with the horizontal extents, on one line, covered by the characters from <paramref name="start"/>
    /// to <paramref name="end"/>, relative to the line's left end; adjacent extents are merged.
    /// </summary>
    public int GetRangeExtents(int lineIndex, int start, int end, Span<float> extents)
    {
        ref LayoutLine line = ref _lines[lineIndex];
        ReadOnlySpan<VisualRun> runs = RunsOf(line);
        int count = 0;
        for (int r = 0; r < runs.Length; r++)
        {
            ref readonly VisualRun run = ref runs[r];
            if (run.IsEllipsis)
                continue;
            int s = Math.Max(start, run.Start);
            int e = Math.Min(end, run.End);
            if (e <= s)
                continue;
            float before = 0;
            float inside = 0;
            for (int i = run.Start; i < e; i++)
            {
                if (i < s)
                    before += _advances[i];
                else
                    inside += _advances[i];
            }

            float x0 = run.IsRightToLeft ? run.X + run.Width - before - inside : run.X + before;
            float x1 = x0 + inside;
            if (count > 0 && Math.Abs(extents[count - 1] - x0) < 0.01f)
            {
                extents[count - 1] = x1;
                continue;
            }

            if (count + 2 > extents.Length)
                break;
            extents[count++] = x0;
            extents[count++] = x1;
        }

        return count / 2;
    }

    // ---- Helpers ----

    private static FontMetrics Metrics(ITextSystem textSystem, FontId font, float size)
    {
        if (!ReferenceEquals(s_metricsSystem, textSystem))
        {
            s_metricsSystem = textSystem;
            s_metricsCount = 0;
        }

        for (int i = 0; i < s_metricsCount; i++)
        {
            ref MetricsEntry entry = ref s_metrics[i];
            if (entry.Font == font && entry.Size == size)
                return entry.Metrics;
        }

        FontMetrics metrics = textSystem.GetFontMetrics(font, size);
        if (s_metricsCount == s_metrics.Length)
        {
            if (s_metrics.Length >= 256)
                s_metricsCount = 0; // A simple bound: start over rather than grow without limit.
            else
                Array.Resize(ref s_metrics, s_metrics.Length * 2);
        }

        s_metrics[s_metricsCount++] = new MetricsEntry { Font = font, Size = size, Metrics = metrics };
        return metrics;
    }

    /// <summary>Forgets cached font metrics, for a text system whose fonts changed.</summary>
    internal static void ClearMetrics() => s_metricsCount = 0;

    private void EnsureCharCapacity(int length)
    {
        if (_levels.Length >= length)
            return;
        int capacity = Math.Max(length, 8);
        _levels = new byte[capacity];
        _advances = new float[capacity];
        _flags = new byte[capacity];
        _breaks = new byte[capacity];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void EnsureGlyphCapacity(ref ShapedGlyph[] glyphs, int needed)
    {
        if (glyphs.Length < needed)
            Array.Resize(ref glyphs, Math.Max(needed, Math.Max(16, glyphs.Length * 2)));
    }

    private struct Item
    {
        public int Start;
        public int Length;
        public byte Level;
        public int Style;
        public FontId Font;
        public float Size;
        public int GlyphStart;
        public int GlyphCount;
        public float Width;
        public bool IsTab;
    }

    private struct MetricsEntry
    {
        public FontId Font;
        public float Size;
        public FontMetrics Metrics;
    }
}
