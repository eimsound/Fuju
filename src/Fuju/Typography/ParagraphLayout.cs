using System.Runtime.CompilerServices;
using Fuju.Typography.Unicode;

namespace Fuju.Typography;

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

    /// <summary>Where the text's box starts above its first line and ends below its last; read by <see cref="TextLayout"/>.</summary>
    public TextTopEdge TopEdge;

    public TextBottomEdge BottomEdge;

    /// <summary>The distance between tab stops in logical pixels, or NaN for four times the paragraph's first font size.</summary>
    public float TabWidth;

    /// <summary>
    /// The device pixels per logical pixel whose grid each line's extent above and below its baseline is rounded to, so
    /// that line heights and baselines are whole device pixels; 0 for none (text drawn at paint time, outside layout).
    /// </summary>
    public float Scale;

    /// <summary>
    /// Stretches wrapped lines to <see cref="MaxWidth"/> (<see cref="TextAlignment.Justify"/>), or null. Only code that
    /// justifies creates one (<see cref="ParagraphLayout.Justifier"/>), so that other programs carry none of it.
    /// </summary>
    public LineJustifier? Justifier;

    /// <summary>How much narrower the first line is than <see cref="MaxWidth"/> (<see cref="ParagraphOptions.FirstLineIndent"/>); negative for wider.</summary>
    public float FirstLineIndent;

    /// <summary>The space above the first line (<see cref="ParagraphOptions.SpaceBefore"/>), in logical pixels.</summary>
    public float SpaceBefore;

    /// <summary>The space below the last line (<see cref="ParagraphOptions.SpaceAfter"/>), in logical pixels.</summary>
    public float SpaceAfter;

    /// <summary>The width a line starting at a character index must fit: the first line's narrowed by its indent.</summary>
    public readonly float MaxWidthAt(int start) => start == 0 ? Math.Max(0, MaxWidth - FirstLineIndent) : MaxWidth;

    public readonly bool Equals(LineOptions other) =>
        MaxWidth.Equals(other.MaxWidth) && Wrapping == other.Wrapping && ReferenceEquals(Breaker, other.Breaker) && MaxLines == other.MaxLines &&
        Ellipsis == other.Ellipsis && MoreFollows == other.MoreFollows && LineHeight.Equals(other.LineHeight) && TabWidth.Equals(other.TabWidth) &&
        ReferenceEquals(Justifier, other.Justifier) && Scale.Equals(other.Scale) && FirstLineIndent.Equals(other.FirstLineIndent) &&
        SpaceBefore.Equals(other.SpaceBefore) && SpaceAfter.Equals(other.SpaceAfter) && TopEdge == other.TopEdge && BottomEdge == other.BottomEdge;

    public override readonly bool Equals(object? obj) => obj is LineOptions other && Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine(MaxWidth, (int)Wrapping, MaxLines, Ellipsis, LineHeight, TabWidth, Scale);
}

/// <summary>
/// One paragraph of a <see cref="TextLayout"/>, shaped and broken into lines (<see cref="TextLayout.Paragraph"/>):
/// bidirectional levels, runs of one style and level shaped through the text system, lines, their visual runs and
/// glyphs, and the geometry editing needs within the paragraph (caret positions, hit testing, range extents). Indices
/// are relative to the paragraph, x to a line's left end and y to the paragraph's top; the <see cref="TextLayout"/>
/// gives each paragraph's place.
/// </summary>
/// <remarks>
/// <para>
/// The layout shapes a paragraph when its text or styles change, and breaks it into lines when the width or the
/// options change, reusing the shaped glyphs: a run that a line takes whole is copied, a run a break cuts is sliced at
/// cluster boundaries, and reshaped only where a joining script (Arabic and its relatives) meets the cut, since its
/// letters change form there. Every array grows and is reused, so neither shaping nor breaking allocates once the
/// arrays are large enough.
/// </para>
/// <para>
/// An edit (<see cref="TextLayout.EditParagraphs"/>) keeps what it cannot have changed. The levels are resolved again
/// and compared; the items before the edit whose boundaries and shaping context lie before it keep their glyphs; the
/// items from there on are shaped again, and while the new glyphs of a left-to-right item equal the old ones the
/// earlier text counts as unchanged too. The lines before the first one the unchanged text cannot have decided are
/// kept, and breaking resumes there. With justification, every line is broken again.
/// </para>
/// <para>What a paragraph returns stays valid until its layout next changes. Not thread-safe: the UI thread's.</para>
/// </remarks>
public sealed partial class ParagraphLayout
{
    private const char Tab = '\t';
    private const char EllipsisChar = '\u2026';

    /// <summary>OBJECT REPLACEMENT CHARACTER, which stands for an inline object in the text.</summary>
    internal const char ObjectChar = '\ufffc';

    /// <summary>
    /// LINE SEPARATOR, which a source may keep inside a paragraph's text as a line break (<see cref="LayoutLine.EndsWithLineBreak"/>).
    /// </summary>
    internal const char LineSeparator = '\u2028';
    private const byte ClusterStartFlag = 1;

    /// <summary>
    /// A character that is not at a grapheme boundary (the rest of an emoji sequence, the second of a pair of regional
    /// indicators, a low surrogate): no caret stops before it. Inside a cluster it has no advance of its own.
    /// </summary>
    private const byte InsideGraphemeFlag = 2;

    /// <summary>
    /// A character whose glyph lies before the place the character takes: an opening mark that gave up the blank start
    /// of its square (<see cref="PunctuationTrim"/>). Set from <see cref="_trimmedStarts"/>, or from a piece shaped for
    /// a line, when advances are computed, which read it.
    /// </summary>
    private const byte StartTrimmedFlag = 4;

    /// <summary>
    /// The longest run sent to the text system at once. Shaping cost grows faster than the length on some systems,
    /// and Core Text declines to typeset some runs of ten thousand characters; longer runs are cut at a space.
    /// </summary>
    internal const int MaxItemLength = 1024;

    /// <summary>
    /// How far past a run a shaper may look (HarfBuzz and HarfRust take five code points of context on each side): a
    /// run that ends this close before an edit is shaped again.
    /// </summary>
    private const int ShapingContext = 16;

    private static BidiResolver? s_bidi;
    private static byte[] s_levelScratch = [];
    private static byte[] s_flagScratch = [];
    private static byte[] s_breakScratch = [];
    private static float[] s_advanceScratch = [];
    private static byte[] s_clusterScratch = [];
    private static float[] s_keptAdvances = [];
    private static byte[] s_keptFlags = [];
    private static Item[] s_oldItems = new Item[4];
    private static readonly GlyphBuffer s_buffer = new(256);
    private static byte[] s_lineLevels = new byte[256];
    private static BidiRun[] s_bidiRuns = new BidiRun[16];
    private static MetricsEntry[] s_metrics = new MetricsEntry[16];
    private static int s_metricsCount;
    private static ITextSystem? s_metricsSystem;

    private int _length;
    private float _spaceAfter;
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
    private FontFeatures? _defaultFeatures;
    private float _defaultLetterSpacing;
    private TextSpacingTrim _spacingTrim;

    // The characters of the shaped items whose start was trimmed, in order; null until there is one.
    private int[]? _trimmedStarts;
    private int _trimmedStartCount;
    private string? _language;
    private TextDirection _direction;
    private bool _rightToLeft;
    private bool _bidiFree;
    private ITextSystem? _shapedWith;
    private TextBreaker? _shapedBreaker;

    // Incremental layout: where the text changed since it was shaped, the line breaking resumes at, and the range of
    // characters whose advances a reshaped line piece replaced (outside it they are the shaped values).
    private int _editFrom = int.MaxValue;
    private int _restartLine;
    private int _dirtyFrom = int.MaxValue;
    private int _dirtyTo;
    private bool _lineReshaped;

    private LayoutLine[] _lines = new LayoutLine[1];
    private int _lineCount;
    private VisualRun[] _runs = new VisualRun[2];
    private int _runCount;
    private ShapedGlyph[] _lineGlyphs = [];
    private int _lineGlyphCount;
    private bool _truncated;
    private bool _broken;
    private LineOptions _brokenWith;

    /// <summary>Creates an empty paragraph; a <see cref="TextLayout"/> lays it out.</summary>
    internal ParagraphLayout()
    {
    }

    /// <summary>The paragraph's length in code units, without its separator.</summary>
    public int Length => _length;

    /// <summary>The paragraph embedding level: 0 left to right, 1 right to left.</summary>
    internal byte Level => _level;

    /// <summary>Whether the paragraph's base direction is right to left.</summary>
    public bool IsRightToLeft => (_level & 1) != 0;

    /// <summary>Whether the text has been shaped since it last changed.</summary>
    internal bool IsShaped => _shapedWith is not null && _editFrom == int.MaxValue;

    /// <summary>Whether lines are laid out for the current shaping.</summary>
    internal bool IsBroken => _broken;

    /// <summary>When a lazy <see cref="TextLayout"/> last handed the paragraph out, which keeps the most recent shaped.</summary>
    internal long LastUsed;

    /// <summary>How many characters the paragraph's buffers hold without growing.</summary>
    internal int CharacterCapacity => _advances.Length;

    /// <summary>Whether <see cref="Break"/> stopped before the end of the text (a line limit) or cut a line with an ellipsis.</summary>
    public bool IsTruncated => _truncated;

    /// <summary>The number of lines.</summary>
    public int LineCount => _lineCount;

    /// <summary>
    /// The height of all lines, with the space above and below the paragraph (<see cref="ParagraphOptions.SpaceBefore"/>,
    /// <see cref="ParagraphOptions.SpaceAfter"/>), which the first line's top and the last line's bottom leave.
    /// </summary>
    public float Height => _lineCount == 0 ? 0 : _lines[_lineCount - 1].Top + _lines[_lineCount - 1].Height + _spaceAfter;

    /// <summary>The paragraph's own formatting it was last laid out with (<see cref="TextSource.ParagraphOptions"/>), which <see cref="TextLayout.LineLeft"/> places its lines by.</summary>
    internal ParagraphOptions Options;

    /// <summary>The width of the widest line, without trailing white space.</summary>
    public float Width { get; private set; }

    /// <summary>The lines, top to bottom.</summary>
    public ReadOnlySpan<LayoutLine> Lines => new(_lines, 0, _lineCount);

    /// <summary>
    /// The top of the first line the last <see cref="Break"/> built, relative to the paragraph; the lines above it were
    /// kept as they were. Infinity when it kept every line.
    /// </summary>
    internal float ChangedTop { get; private set; } = float.PositiveInfinity;

    /// <summary>A line.</summary>
    /// <param name="index">The line, from 0 to <see cref="LineCount"/> - 1.</param>
    public ref readonly LayoutLine LineAt(int index) => ref _lines[index];

    /// <summary>A line's visual runs, in visual order from left to right.</summary>
    /// <param name="line">One of this paragraph's lines.</param>
    public ReadOnlySpan<VisualRun> RunsOf(in LayoutLine line) => new(_runs, line.RunStart, line.RunCount);

    /// <summary>
    /// A run's glyphs, positioned relative to the run's left edge on the baseline, each with the index of the character
    /// that starts its cluster (relative to the paragraph). Draw them with
    /// <see cref="Graphics.PaintContext.DrawGlyphs(ReadOnlySpan{ShapedGlyph}, Point, float, Color)"/> at the run's size.
    /// </summary>
    /// <param name="run">One of this paragraph's runs.</param>
    public ReadOnlySpan<ShapedGlyph> GlyphsOf(in VisualRun run) => new(_lineGlyphs, run.GlyphStart, run.GlyphCount);

    /// <summary>The advance of one character as last laid out (a ligature's advance is shared by its characters).</summary>
    internal float AdvanceAt(int index) => _advances[index];

    /// <summary>
    /// The number of characters from <paramref name="start"/> to <paramref name="end"/> that start a cluster: a
    /// grapheme cluster when the paragraph was shaped with a breaker, else one of the shaper's clusters, never the low
    /// half of a surrogate pair. Text effects number the clusters of a range by it.
    /// </summary>
    internal int CountClusters(int start, int end)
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

    /// <summary>Whether the character at <paramref name="index"/> starts a cluster, as <see cref="CountClusters"/> counts them.</summary>
    internal bool IsClusterStart(int index)
    {
        byte flags = _flags[index];
        return (flags & InsideGraphemeFlag) == 0 && (_shapedBreaker is not null || (flags & ClusterStartFlag) != 0);
    }

    /// <summary>Drops the shaping, so that the next <see cref="Shape"/> shapes again.</summary>
    internal void Invalidate()
    {
        _shapedWith = null;
        _broken = false;
    }

    /// <summary>Drops the lines, so that the next <see cref="Break"/> breaks again.</summary>
    internal void InvalidateLines()
    {
        _broken = false;
        _restartLine = 0;
    }

    /// <summary>
    /// The text or its styles changed from <paramref name="start"/> on: the next <see cref="Shape"/> is given the new
    /// text, the same before <paramref name="start"/>, and lays out again only what the change can have reached. Edits
    /// accumulate until then.
    /// </summary>
    internal void Edit(int start)
    {
        if (_shapedWith is not null)
            _editFrom = Math.Min(_editFrom, Math.Max(0, start));
    }

    /// <summary>
    /// Resolves the paragraph's levels and shapes it, unless it is already shaped with this text system. After an
    /// <see cref="Edit"/>, keeps what the edit cannot have changed.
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
    /// <param name="defaultFeatures">The feature settings of text no span covers, or null.</param>
    /// <param name="defaultLetterSpacing">The letter spacing of text no span covers, in logical pixels.</param>
    /// <param name="spacingTrim">Whether adjacent full-width punctuation marks give up the blank between them.</param>
    internal void Shape(ITextSystem textSystem, ReadOnlySpan<char> text, ReadOnlySpan<StyleSpan> styles, TextDirection direction, bool rightToLeft,
        FontId defaultFont, float defaultSize, int defaultStyle, TextBreaker? breaker = null, string? language = null,
        FontFeatures? defaultFeatures = null, float defaultLetterSpacing = 0, TextSpacingTrim spacingTrim = TextSpacingTrim.Normal)
    {
        if (ReferenceEquals(_shapedWith, textSystem) && ReferenceEquals(_shapedBreaker, breaker))
        {
            if (_editFrom == int.MaxValue)
                return;
            if (direction == _direction && rightToLeft == _rightToLeft && defaultFont == _defaultFont && defaultSize.Equals(_defaultSize) &&
                defaultStyle == _defaultStyle && TextLanguage.Same(language, _language) && FontFeatures.Same(defaultFeatures, _defaultFeatures) &&
                defaultLetterSpacing.Equals(_defaultLetterSpacing) && spacingTrim == _spacingTrim &&
                ShapeEdited(textSystem, text, styles, direction, rightToLeft, breaker))
                return;
        }

        _shapedBreaker = breaker;
        _brokenWith.Justifier = null; // The advances are measured again: no justified line's widening is left to undo.
        _widenedCount = 0;
        _length = text.Length;
        _defaultFont = defaultFont;
        _defaultSize = defaultSize;
        _defaultStyle = defaultStyle;
        _defaultFeatures = defaultFeatures;
        _defaultLetterSpacing = defaultLetterSpacing;
        _spacingTrim = spacingTrim;
        _language = language;
        _direction = direction;
        _rightToLeft = rightToLeft;
        _broken = false;
        _breaksValid = false;
        _editFrom = int.MaxValue;
        _restartLine = 0;
        _dirtyFrom = int.MaxValue;
        _dirtyTo = 0;
        EnsureCharCapacity(text.Length);
        bool rtl = BaseIsRightToLeft(text, direction, rightToLeft);
        _level = rtl ? (byte)1 : (byte)0;
        ResolveLevels(text, rtl, _levels.AsSpan(0, text.Length));
        MarkGraphemes(text, styles, breaker, 0);
        BuildItems(text, styles, 0, 0);
        ShapeItems(textSystem, text, 0, 0);
        ComputeItemAdvances(0, 0);
        _shapedWith = textSystem;
    }

    /// <summary>
    /// Lays out again what an edit since the last shaping can have changed, keeping the rest; false, having changed
    /// nothing, when the paragraph's base direction changed and everything is shaped again.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The steps and their cost: the levels are resolved again for the whole paragraph and compared (linear; skipped
    /// for left-to-right text whose new part needs no bidi); the grapheme interiors are marked again from a boundary
    /// before the change; the items whose boundaries (<see cref="Item.Reach"/>) and shaping context end before the
    /// change keep their glyphs, and the others are built and shaped again. While a new item matches the old one
    /// (same start, level and style) its glyphs are compared with the old ones: the clusters of a left-to-right item
    /// whose glyphs agree, or a right-to-left item that is the same whole, count as unchanged. With wrapping, the break
    /// opportunities are found again (linear) and compared.
    /// </para>
    /// <para>
    /// The lines before the first one whose <see cref="LayoutLine.Reach"/> passes the unchanged text are kept, and
    /// <see cref="Break"/> resumes there when it is given the options they were broken with. The kept lines'
    /// characters keep the advances their pieces left them; from the restart on the advances are the shaped ones.
    /// </para>
    /// </remarks>
    private bool ShapeEdited(ITextSystem textSystem, ReadOnlySpan<char> text, ReadOnlySpan<StyleSpan> styles, TextDirection direction,
        bool rightToLeft, TextBreaker? breaker)
    {
        bool rtl = BaseIsRightToLeft(text, direction, rightToLeft);
        if (rtl != IsRightToLeft)
            return false;
        int length = text.Length;
        int changed = Math.Min(_editFrom, Math.Min(_length, length));
        _editFrom = int.MaxValue;
        bool linesValid = _broken;
        if (_brokenWith.Justifier is { } justifier)
        {
            // Justified lines are all broken again: undo the widening so that the kept advances are the lines' own.
            justifier.Restore(this);
            _brokenWith.Justifier = null;
            linesValid = false;
        }

        _broken = false;
        _restartLine = 0;
        _length = length;
        EnsureCharCapacity(length);

        // Levels: a neutral before the change can take the direction of a strong character after it.
        if (!rtl && _bidiFree && !NeedsBidi(text[changed..]))
        {
            _levels.AsSpan(changed, length - changed).Clear();
        }
        else
        {
            Span<byte> levels = Scratch(ref s_levelScratch, length);
            ResolveLevels(text, rtl, levels);
            changed = Math.Min(changed, levels[..changed].CommonPrefixLength(_levels.AsSpan(0, changed)));
            levels.CopyTo(_levels);
        }

        changed = Math.Min(changed, MarkGraphemes(text, styles, breaker, changed));

        // Items: those whose boundaries and shaping context lie before the change keep their glyphs.
        int first = FirstItemReaching(changed);
        int saved = 0;
        for (int k = first; k < _itemCount && _items[k].Start < changed; k++)
        {
            if (saved == s_oldItems.Length)
                Array.Resize(ref s_oldItems, saved * 2);
            s_oldItems[saved++] = _items[k];
        }

        int from = first < _itemCount ? _items[first].Start : first > 0 ? _items[first - 1].End : 0;
        BuildItems(text, styles, first, from);
        int stable = Math.Min(changed, ShapeItems(textSystem, text, first, saved));

        // Break opportunities, found again and compared, for lines broken by wrapping.
        LineOptions old = _brokenWith;
        if (linesValid && old.Wrapping != TextWrapping.NoWrap && old.Breaker is not null && float.IsFinite(old.MaxWidth))
        {
            Span<byte> breaks = Scratch(ref s_breakScratch, length);
            FindBreaks(old.Breaker, old.Wrapping, text, _flags, breaks);
            stable = Math.Min(stable, breaks[..stable].CommonPrefixLength(_breaks.AsSpan(0, stable)));
            breaks.CopyTo(_breaks);
            _breaksValid = old.Wrapping == TextWrapping.Wrap;
        }
        else
        {
            _breaksValid = false;
        }


        // The lines that depend only on unchanged text are kept; breaking resumes at the first other.
        int restart = 0;
        if (linesValid)
        {
            while (restart < _lineCount - 1 && _lines[restart].Reach <= stable)
                restart++;
        }

        _restartLine = restart;
        int restartAt = restart > 0 ? _lines[restart].Start : 0;
        ComputeItemAdvances(first, restartAt);

        // From the restart on the advances are the shaped ones: those of kept items that a line piece replaced go back.
        if (_dirtyFrom < _dirtyTo)
        {
            int lo = Math.Max(restartAt, _dirtyFrom);
            int hi = Math.Min(_dirtyTo, from);
            if (lo < hi)
                RestoreShapedAdvances(lo, hi);
            ClipDirty(restartAt);
        }

        return true;
    }

    // ---- Levels and items ----

    private static bool BaseIsRightToLeft(ReadOnlySpan<char> text, TextDirection direction, bool rightToLeft) => direction switch
    {
        TextDirection.LeftToRight => false,
        TextDirection.RightToLeft => true,
        TextDirection.Inherit => rightToLeft,
        _ => FirstStrongIsRightToLeft(text) ?? rightToLeft,
    };

    private void ResolveLevels(ReadOnlySpan<char> text, bool rtl, Span<byte> levels)
    {
        _bidiFree = !rtl && !NeedsBidi(text);
        if (_bidiFree)
        {
            levels.Clear();
            return;
        }

        s_bidi ??= new BidiResolver();
        s_bidi.ResolveParagraph(text, rtl ? BidiParagraphDirection.RightToLeft : BidiParagraphDirection.LeftToRight, levels);
    }

    /// <summary>
    /// Whether left-to-right text holds anything that can have another level: right-to-left letters, Arabic digits or
    /// bidi controls. U+FFFC (an inline object), a neutral, takes level 0 in such text.
    /// </summary>
    private static bool NeedsBidi(ReadOnlySpan<char> text)
    {
        foreach (char c in text)
        {
            if (c >= '\u0590' && c != ObjectChar && c != LineSeparator)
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

    /// <summary>
    /// Marks the characters inside a grapheme (or, without a breaker, the low halves of surrogate pairs) from
    /// <paramref name="from"/> on, keeping the marks before it, which the text after cannot change: a grapheme boundary
    /// depends only on the text before it and the character at it. An inline object always has a boundary on each side.
    /// Returns the first character whose mark changed.
    /// </summary>
    private int MarkGraphemes(ReadOnlySpan<char> text, ReadOnlySpan<StyleSpan> styles, TextBreaker? breaker, int from)
    {
        int length = text.Length;
        if (breaker is null)
        {
            for (int i = from; i < length; i++)
            {
                bool inside = i > 0 && char.IsLowSurrogate(text[i]) && char.IsHighSurrogate(text[i - 1]);
                _flags[i] = (byte)((_flags[i] & ~InsideGraphemeFlag) | (inside ? InsideGraphemeFlag : 0));
            }

            return from;
        }

        // From a boundary two characters back: the second half of a surrogate pair decides the class of its first.
        int start = Math.Max(0, from - 2);
        while (start > 0 && (_flags[start] & InsideGraphemeFlag) != 0)
            start--;
        Span<byte> marks = Scratch(ref s_flagScratch, length - start);
        marks.Clear();
        breaker.MarkGraphemeInteriors(text[start..], marks, InsideGraphemeFlag);
        if (text[start..].Contains(ObjectChar))
        {
            foreach (ref readonly StyleSpan style in styles)
            {
                int at = style.Start - start;
                if (!style.IsObject || (uint)at >= (uint)marks.Length || text[style.Start] != ObjectChar)
                    continue;
                marks[at] = 0;
                if (at + 1 < marks.Length)
                    marks[at + 1] = 0;
            }
        }

        int changed = from;
        for (int i = start; i < length; i++)
        {
            byte value = (byte)((_flags[i] & ~InsideGraphemeFlag) | marks[i - start]);
            if (i < changed && value != _flags[i])
                changed = i;
            _flags[i] = value;
        }

        return changed;
    }

    /// <summary>The first item an edit at <paramref name="changed"/> can reach: by its boundaries, or by a shaper's context past its end.</summary>
    private int FirstItemReaching(int changed)
    {
        if (_itemCount == 0)
            return 0;
        int k = ItemAt(changed);
        while (k > 0 && (_items[k - 1].Reach > changed || (_items[k - 1].IsShaped && _items[k - 1].End + ShapingContext > changed)))
            k--;
        return k;
    }

    /// <summary>
    /// Cuts the text from <paramref name="from"/> on into items (runs of one style and one level without a tab, at
    /// most <see cref="MaxItemLength"/> long), after the first <paramref name="fromItem"/> items, which end there.
    /// </summary>
    private void BuildItems(ReadOnlySpan<char> text, ReadOnlySpan<StyleSpan> styles, int fromItem, int from)
    {
        _itemCount = fromItem;

        // The first span that ends after the start: the spans are in order.
        int spanIndex = 0;
        int high = styles.Length;
        while (spanIndex < high)
        {
            int mid = (spanIndex + high) >> 1;
            if (styles[mid].Start + styles[mid].Length <= from)
                spanIndex = mid + 1;
            else
                high = mid;
        }

        int i = from;
        while (i < text.Length)
        {
            while (spanIndex < styles.Length && styles[spanIndex].Start + styles[spanIndex].Length <= i)
                spanIndex++;
            StyleSpan span = spanIndex < styles.Length && styles[spanIndex].Start <= i
                ? styles[spanIndex]
                : new StyleSpan(i, text.Length - i, _defaultFont, _defaultSize, _defaultStyle) { Features = _defaultFeatures, LetterSpacing = _defaultLetterSpacing };
            int spanEnd = Math.Min(text.Length, span.Start + span.Length);
            if (spanIndex < styles.Length && styles[spanIndex].Start > i)
                spanEnd = Math.Min(spanEnd, styles[spanIndex].Start);

            byte level = _levels[i];
            bool tab = text[i] == Tab;
            bool lineBreak = text[i] == LineSeparator;
            byte inline = span.Object != 0 && text[i] == ObjectChar ? span.Object : (byte)0;
            int end = i + 1;
            int reach = i + 1;
            if (!tab && !lineBreak && inline == 0)
            {
                // Scan to one past the longest item, so that whether it is cut depends on nothing beyond that.
                int scanEnd = Math.Min(spanEnd, i + MaxItemLength + 1);
                while (end < scanEnd && _levels[end] == level && text[end] != Tab && text[end] != LineSeparator)
                    end++;
                reach = end + 1;
                if (end - i > MaxItemLength)
                {
                    end = SplitPoint(text, i, i + MaxItemLength);
                    reach = i + MaxItemLength + 2;
                }
            }

            if (_itemCount == _items.Length)
                Array.Resize(ref _items, _items.Length * 2);

            // Padding at the span's true ends only, and never on a tab, whose advance is its stop.
            float padStart = !tab && !lineBreak && i == span.Start ? span.PaddingStart : 0;
            float padEnd = !tab && !lineBreak && end == span.Start + span.Length ? span.PaddingEnd : 0;
            _items[_itemCount++] = new Item
            {
                Start = i,
                Length = end - i,
                Reach = reach,
                Level = level,
                Style = span.Style,
                Font = span.Font,
                Size = span.Size,
                Features = inline == 0 && span.LetterSpacing != 0 ? FontFeatures.WithoutOptionalLigatures(span.Features) : span.Features,
                LetterSpacing = tab || lineBreak || inline != 0 ? 0 : span.LetterSpacing,
                IsTab = tab,
                IsBreak = lineBreak,
                PadStart = padStart,
                PadEnd = padEnd,
                Object = inline,
                Width = inline != 0 ? span.ObjectWidth + padStart + padEnd : 0,
                ObjectHeight = inline != 0 ? span.ObjectHeight : 0,
                ObjectBaseline = inline != 0 ? span.ObjectBaseline : 0,
            };
            i = end;
        }
    }

    /// <summary>
    /// Where a run longer than <see cref="MaxItemLength"/> is cut for shaping: after the last space before the limit,
    /// so that nothing that kerns or joins across the cut is separated; failing a space, before the limit at a grapheme
    /// boundary (marked by <see cref="MarkGraphemes"/>) when the paragraph has a breaker, else at a character that
    /// starts a cluster (not a mark, a low surrogate, a joiner or what follows one).
    /// </summary>
    private int SplitPoint(ReadOnlySpan<char> text, int start, int limit)
    {
        for (int i = limit; i > limit - 256 && i > start + 1; i--)
        {
            if (text[i - 1] == ' ')
                return i;
        }

        for (int i = limit; i > start + 1; i--)
        {
            if (_shapedBreaker is not null)
            {
                if ((_flags[i] & InsideGraphemeFlag) == 0)
                    return i;
                continue;
            }

            char c = text[i];
            if (!char.IsLowSurrogate(c) && c != '\u200D' && text[i - 1] != '\u200D' && System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) is not
                (System.Globalization.UnicodeCategory.NonSpacingMark or System.Globalization.UnicodeCategory.SpacingCombiningMark or System.Globalization.UnicodeCategory.EnclosingMark))
                return i;
        }

        return limit;
    }

    /// <summary>
    /// Shapes the items from <paramref name="fromItem"/> on, keeping the glyphs of those before. The first
    /// <paramref name="saved"/> of them are compared with the old items saved in <see cref="s_oldItems"/>, whose glyphs
    /// stay in place while the new ones equal them. Returns the index before which the shaping is provably the old one.
    /// </summary>
    private int ShapeItems(ITextSystem textSystem, ReadOnlySpan<char> text, int fromItem, int saved)
    {
        _glyphCount = fromItem > 0 ? _items[fromItem - 1].GlyphStart + _items[fromItem - 1].GlyphCount : 0;
        int keptEnd = fromItem > 0 ? _items[fromItem - 1].End : 0;
        while (_trimmedStartCount > 0 && _trimmedStarts![_trimmedStartCount - 1] >= keptEnd)
            _trimmedStartCount--;
        int stable = fromItem < _itemCount ? _items[fromItem].Start : _length;
        bool matching = saved > 0;
        GlyphBuffer buffer = s_buffer;
        for (int k = fromItem; k < _itemCount; k++)
        {
            ref Item item = ref _items[k];
            item.GlyphStart = _glyphCount;
            Item old = default;
            if (matching)
            {
                matching = k - fromItem < saved && (old = s_oldItems[k - fromItem]).SameRun(item);
                if (!matching)
                    stable = item.Start;
            }

            if (item.IsTab || item.IsBreak)
            {
                item.GlyphCount = 0;
                item.Width = 0;
                if (matching)
                    stable = item.End;
                continue;
            }

            if (item.Object != 0)
            {
                // A box of the width it was given: nothing is shaped, and the shaper never sees its character.
                item.GlyphCount = 0;
                if (matching)
                {
                    if (item.Width.Equals(old.Width) && item.ObjectHeight.Equals(old.ObjectHeight) && item.ObjectBaseline.Equals(old.ObjectBaseline))
                    {
                        stable = item.End;
                    }
                    else
                    {
                        stable = item.Start;
                        matching = false;
                    }
                }

                continue;
            }

            buffer.Clear();
            float shaped = ShapePiece(textSystem, text, item.Start, item.Length, item, item.Level, buffer);
            if (PunctuationTrim.TrimmedStartCount > 0)
            {
                ReadOnlySpan<int> trimmed = PunctuationTrim.TrimmedStarts.AsSpan(0, PunctuationTrim.TrimmedStartCount);
                _trimmedStarts ??= new int[Math.Max(8, trimmed.Length)];
                if (_trimmedStartCount + trimmed.Length > _trimmedStarts.Length)
                    Array.Resize(ref _trimmedStarts, Math.Max(_trimmedStarts.Length * 2, _trimmedStartCount + trimmed.Length));
                trimmed.CopyTo(_trimmedStarts.AsSpan(_trimmedStartCount));
                _trimmedStartCount += trimmed.Length;
            }

            float shift = PaddingShift(item.Level, item.PadStart, item.PadEnd);
            if (shift != 0)
                ShiftGlyphs(buffer.GlyphsForWriting, shift);
            ReadOnlySpan<ShapedGlyph> glyphs = buffer.Glyphs;
            item.Width = shaped + item.PadStart + item.PadEnd;
            item.GlyphCount = glyphs.Length;
            if (matching)
            {
                ReadOnlySpan<ShapedGlyph> before = new(_glyphs, old.GlyphStart, old.GlyphCount);
                if (old.Length == item.Length && item.Width.Equals(old.Width) && before.Length == glyphs.Length &&
                    SamePrefix(before, glyphs, int.MaxValue) == glyphs.Length)
                {
                    stable = item.End;
                }
                else
                {
                    stable = (item.Level & 1) == 0 ? UnchangedClusters(before, glyphs, item.Start, old.End) : item.Start;
                    matching = false;
                }
            }

            EnsureGlyphCapacity(ref _glyphs, _glyphCount + glyphs.Length);
            glyphs.CopyTo(_glyphs.AsSpan(_glyphCount));
            _glyphCount += glyphs.Length;
        }

        return stable;
    }

    /// <summary>
    /// Shapes <paramref name="length"/> characters at <paramref name="start"/> in an item's style at a level, into an
    /// empty buffer: its features, then its punctuation's trimming (the characters whose start was trimmed are left in
    /// <see cref="PunctuationTrim.TrimmedStarts"/>), then its letter spacing. Returns the piece's advance.
    /// </summary>
    private float ShapePiece(ITextSystem textSystem, ReadOnlySpan<char> text, int start, int length, in Item item, byte level, GlyphBuffer buffer)
    {
        textSystem.ShapeRun(text, new ShapingRun(start, length, item.Font, item.Size, level, _language, item.Features), buffer);
        float width = buffer.RunCount > 0 ? buffer.RunWidths[0] : 0;
        PunctuationTrim.TrimmedStartCount = 0;
        if (_spacingTrim == TextSpacingTrim.Normal && (level & 1) == 0 && PunctuationTrim.MayApply(text.Slice(start, length)))
            width -= PunctuationTrim.Apply(textSystem, buffer.GlyphsForWriting, text, start, length, item.Size, width);
        if (item.LetterSpacing != 0)
            width += SpaceLetters(buffer.GlyphsForWriting, text, item.LetterSpacing, (level & 1) != 0);
        return width;
    }

    /// <summary>
    /// Adds letter spacing to shaped glyphs in visual order: after each character, a grapheme cluster or a shaped
    /// cluster (a ligature) being one, as CSS's <c>letter-spacing</c> adds it. In left-to-right text the space follows a
    /// character on its right, in right-to-left text on its left, so the run grows at its end side. Returns the space added.
    /// </summary>
    private float SpaceLetters(Span<ShapedGlyph> glyphs, ReadOnlySpan<char> text, float spacing, bool rightToLeft)
    {
        int units = 0;
        int previous = int.MinValue;
        for (int g = 0; g < glyphs.Length; g++)
        {
            int cluster = glyphs[g].Cluster;
            if (cluster != previous && (previous == int.MinValue || !ContinuesCharacter(text, cluster)))
                units++;
            previous = cluster;
            glyphs[g].X += spacing * (rightToLeft ? units : units - 1);
        }

        return spacing * units;
    }

    /// <summary>
    /// Whether the character at <paramref name="index"/> continues the one before it for letter spacing: it is inside a
    /// grapheme cluster (marked when the paragraph has a breaker), or, without the tables, a mark, a joiner, a variation
    /// selector, the second half of a surrogate pair or what follows a zero-width joiner.
    /// </summary>
    private bool ContinuesCharacter(ReadOnlySpan<char> text, int index)
    {
        if ((uint)index >= (uint)text.Length)
            return false;
        if (_shapedBreaker is not null)
            return (_flags[index] & InsideGraphemeFlag) != 0;
        char c = text[index];
        if (char.IsLowSurrogate(c) || c == '\u200D' || c is >= '\uFE00' and <= '\uFE0F' || (index > 0 && text[index - 1] == '\u200D'))
            return true;
        return System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.NonSpacingMark
            or System.Globalization.UnicodeCategory.SpacingCombiningMark or System.Globalization.UnicodeCategory.EnclosingMark;
    }

    private static bool SameGlyph(in ShapedGlyph a, in ShapedGlyph b) =>
        a.Glyph == b.Glyph && a.Font == b.Font && a.Cluster == b.Cluster && a.X.Equals(b.X) && a.Y.Equals(b.Y);

    /// <summary>The number of leading glyphs that are equal and whose clusters are before <paramref name="limit"/>.</summary>
    private static int SamePrefix(ReadOnlySpan<ShapedGlyph> a, ReadOnlySpan<ShapedGlyph> b, int limit)
    {
        int n = Math.Min(a.Length, b.Length);
        int g = 0;
        while (g < n && a[g].Cluster < limit && SameGlyph(a[g], b[g]))
            g++;
        return g;
    }

    /// <summary>
    /// For a left-to-right item shaped again, the index before which its characters' advances and clusters are
    /// provably the old ones: the glyphs agree up to some point, and a cluster's advance is known once the whole of
    /// the next cluster agrees too. The clusters must be in logical order; otherwise nothing is kept.
    /// </summary>
    private static int UnchangedClusters(ReadOnlySpan<ShapedGlyph> old, ReadOnlySpan<ShapedGlyph> now, int start, int limit)
    {
        int g = SamePrefix(old, now, limit);
        int current = int.MinValue;
        int previousValue = start;
        int currentValue = start;
        int runs = 0;
        for (int i = 0; i < g; i++)
        {
            int c = now[i].Cluster;
            if (c == current)
                continue;
            if (runs > 0 && c < current)
                return start;
            previousValue = currentValue;
            currentValue = c;
            current = c;
            runs++;
        }

        // The last cluster among the agreeing glyphs may go on past them; the one before it ends where it starts.
        int unchanged = runs >= 2 ? previousValue : start;
        if (HasClusterBefore(old[g..], unchanged) || HasClusterBefore(now[g..], unchanged))
            return start;
        return unchanged;

        static bool HasClusterBefore(ReadOnlySpan<ShapedGlyph> glyphs, int index)
        {
            for (int i = 0; i < glyphs.Length; i++)
            {
                if (glyphs[i].Cluster < index)
                    return true;
            }

            return false;
        }
    }

    /// <summary>
    /// Shares the advances of the items from <paramref name="fromItem"/> on among their characters; those before
    /// <paramref name="keepBefore"/> keep the advances and cluster marks their kept lines left them.
    /// </summary>
    private void ComputeItemAdvances(int fromItem, int keepBefore)
    {
        int from = fromItem < _itemCount ? _items[fromItem].Start : _length;
        int kept = Math.Max(0, keepBefore - from);
        if (kept > 0)
        {
            _advances.AsSpan(from, kept).CopyTo(Scratch(ref s_keptAdvances, kept));
            _flags.AsSpan(from, kept).CopyTo(Scratch(ref s_keptFlags, kept));
        }

        for (int k = fromItem; k < _itemCount; k++)
            ShapedAdvances(k, _advances.AsSpan(_items[k].Start, _items[k].Length), _flags.AsSpan(_items[k].Start, _items[k].Length));

        if (kept > 0)
        {
            s_keptAdvances.AsSpan(0, kept).CopyTo(_advances.AsSpan(from));
            s_keptFlags.AsSpan(0, kept).CopyTo(_flags.AsSpan(from));
        }
    }

    /// <summary>An item's advances and cluster marks as shaped, written to spans the length of the item.</summary>
    private void ShapedAdvances(int k, Span<float> advances, Span<byte> flags)
    {
        ref Item item = ref _items[k];
        if (item.IsTab || item.IsBreak)
        {
            advances[0] = 0; // A tab's advance is its stop, found when lines are broken; a line break has none.
            flags[0] = (byte)((flags[0] & InsideGraphemeFlag) | ClusterStartFlag);
            return;
        }

        if (item.Object != 0)
        {
            advances[0] = item.Width;
            flags[0] = (byte)((flags[0] & InsideGraphemeFlag) | ClusterStartFlag);
            return;
        }

        ReadOnlySpan<ShapedGlyph> glyphs = new(_glyphs, item.GlyphStart, item.GlyphCount);
        MarkTrimmedStarts(flags, item.Start, new ReadOnlySpan<int>(_trimmedStarts, 0, _trimmedStartCount));
        ComputeAdvances(glyphs, item.Start, item.Width - item.PadStart - item.PadEnd, advances, flags, PaddingShift(item.Level, item.PadStart, item.PadEnd));
        AddPadding(advances, item.PadStart, item.PadEnd);
    }

    /// <summary>Marks, among a run's characters from <paramref name="start"/>, those listed as trimmed at their start, and no others.</summary>
    private static void MarkTrimmedStarts(Span<byte> flags, int start, ReadOnlySpan<int> trimmed)
    {
        for (int i = 0; i < flags.Length; i++)
            flags[i] &= unchecked((byte)~StartTrimmedFlag);
        foreach (int at in trimmed)
        {
            if ((uint)(at - start) < (uint)flags.Length)
                flags[at - start] |= StartTrimmedFlag;
        }
    }

    /// <summary>
    /// How far a piece's glyphs are moved right for its padding: the padding on its visual left, which is the padding
    /// at its start in left-to-right text and at its end in right-to-left text.
    /// </summary>
    private static float PaddingShift(byte level, float padStart, float padEnd) => (level & 1) == 0 ? padStart : padEnd;

    private static void ShiftGlyphs(Span<ShapedGlyph> glyphs, float shift)
    {
        for (int g = 0; g < glyphs.Length; g++)
            glyphs[g].X += shift;
    }

    /// <summary>Lays a piece's padding out as part of its first and last characters' advances.</summary>
    private static void AddPadding(Span<float> advances, float padStart, float padEnd)
    {
        if (advances.IsEmpty)
            return;
        advances[0] += padStart;
        advances[^1] += padEnd;
    }

    /// <summary>Puts back the shaped advances and cluster marks of the characters from <paramref name="from"/> to <paramref name="to"/>.</summary>
    private void RestoreShapedAdvances(int from, int to)
    {
        for (int k = ItemAt(from); k < _itemCount && _items[k].Start < to; k++)
        {
            ref Item item = ref _items[k];
            int s = Math.Max(from, item.Start);
            int e = Math.Min(to, item.End);
            if (e <= s)
                continue;
            Span<float> advances = Scratch(ref s_advanceScratch, item.Length);
            Span<byte> flags = Scratch(ref s_clusterScratch, item.Length);
            _flags.AsSpan(item.Start, item.Length).CopyTo(flags);
            ShapedAdvances(k, advances, flags);
            advances[(s - item.Start)..(e - item.Start)].CopyTo(_advances.AsSpan(s));
            flags[(s - item.Start)..(e - item.Start)].CopyTo(_flags.AsSpan(s));
        }
    }

    /// <summary>Forgets the replaced advances from <paramref name="index"/> on, where they are the shaped ones again.</summary>
    private void ClipDirty(int index)
    {
        _dirtyTo = Math.Min(_dirtyTo, index);
        if (_dirtyFrom >= _dirtyTo)
        {
            _dirtyFrom = int.MaxValue;
            _dirtyTo = 0;
        }
    }

    private static Span<T> Scratch<T>(ref T[] array, int length)
    {
        if (array.Length < length)
            array = new T[Math.Max(length, Math.Max(64, array.Length * 2))];
        return array.AsSpan(0, length);
    }

    /// <summary>
    /// Shares a run's advance among its characters: each cluster (a run of glyphs with one cluster index, in visual
    /// order) spans from its first glyph's origin to the next cluster's, and its advance is divided equally among
    /// the graphemes it covers (the characters of a ligature, but not the parts of one emoji sequence), each share on
    /// the grapheme's first character. Records which characters start a cluster, and which are inside a grapheme.
    /// </summary>
    /// <param name="glyphs">The run's glyphs.</param>
    /// <param name="start">The run's first character in the paragraph, which the glyphs' clusters index.</param>
    /// <param name="width">The run's advance.</param>
    /// <param name="advances">The advances of the run's characters, written.</param>
    /// <param name="flags">The flags of the run's characters: the grapheme marks are read, the cluster marks written.</param>
    /// <param name="shift">How far the glyphs were moved right for padding, which is taken off their positions here.</param>
    private static void ComputeAdvances(ReadOnlySpan<ShapedGlyph> glyphs, int start, float width, Span<float> advances, Span<byte> flags, float shift = 0)
    {
        int length = advances.Length;
        advances.Clear();
        byte kept = 0;
        for (int i = 0; i < flags.Length; i++)
            kept |= flags[i] &= InsideGraphemeFlag | StartTrimmedFlag; // The grapheme boundaries stay, and the trimmed starts; the clusters are found again.
        bool trimmedStarts = (kept & StartTrimmedFlag) != 0;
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
                left = glyphs[g].X - shift;
                while (next < glyphs.Length && glyphs[next].Cluster == cluster)
                    left = Math.Min(left, glyphs[next++].X - shift);
                if (trimmedStarts)
                    left = PlaceOf(glyphs, g, start, width, shift, flags);
                left = previous >= 0 ? Math.Max(left, previousLeft) : 0; // The first cluster from the run's edge: no part of the advance is lost.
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

    /// <summary>
    /// Where the cluster whose glyphs start at <paramref name="g"/> starts: its leftmost glyph's origin, or, for a
    /// character trimmed at its start, the middle between that origin and where the next cluster starts. Such a glyph
    /// was moved back by the half of its advance it gave up, so its origin is as far before the character's place as
    /// the character is wide.
    /// </summary>
    private static float PlaceOf(ReadOnlySpan<ShapedGlyph> glyphs, int g, int start, float width, float shift, ReadOnlySpan<byte> flags)
    {
        int cluster = glyphs[g].Cluster;
        float left = glyphs[g].X - shift;
        int next = g;
        while (next < glyphs.Length && glyphs[next].Cluster == cluster)
            left = Math.Min(left, glyphs[next++].X - shift);
        if ((uint)(cluster - start) >= (uint)flags.Length || (flags[cluster - start] & StartTrimmedFlag) == 0)
            return left;
        float right = next < glyphs.Length ? PlaceOf(glyphs, next, start, width, shift, flags) : width;
        return (left + right) / 2;
    }

    // ---- Lines ----

    /// <summary>
    /// Breaks the shaped paragraph into lines, unless it is already broken with the same options. After an edit, the
    /// lines <see cref="Shape"/> found unaffected are kept when the options are those they were broken with.
    /// </summary>
    /// <param name="textSystem">The text system it was shaped with.</param>
    /// <param name="text">The same text as was shaped.</param>
    /// <param name="options">The options.</param>
    /// <returns>The number of lines.</returns>
    internal int Break(ITextSystem textSystem, ReadOnlySpan<char> text, in LineOptions options)
    {
        if (_broken && _brokenWith.Equals(options))
        {
            ChangedTop = float.PositiveInfinity;
            return _lineCount;
        }

        _brokenWith.Justifier?.Restore(this); // Undoes the last justification's widening of the advances.
        int restart = _restartLine > 0 && options.Justifier is null && _brokenWith.Equals(options) ? _restartLine : 0;
        _restartLine = 0;
        _brokenWith = options;
        _broken = true;
        _truncated = false;

        // The space above and below the paragraph, on the device pixel grid as the lines' heights are.
        var spacing = new PixelGrid(options.Scale);
        _spaceAfter = options.Scale > 0 ? spacing.Round(options.SpaceAfter) : options.SpaceAfter;
        float top = options.Scale > 0 ? spacing.Round(options.SpaceBefore) : options.SpaceBefore;
        int start = 0;
        Width = 0;
        if (restart > 0)
        {
            ref LayoutLine resume = ref _lines[restart];
            start = resume.Start;
            top = resume.Top;
            _runCount = resume.RunStart;
            _lineGlyphCount = GlyphEnd(restart);
            _lineCount = restart;
            for (int l = 0; l < restart; l++)
                Width = Math.Max(Width, _lines[l].Width);
        }
        else
        {
            _lineCount = 0;
            _runCount = 0;
            _lineGlyphCount = 0;
        }

        ChangedTop = top;

        // Lines are broken with the shaped advances: put back those a reshaped line piece replaced.
        if (_dirtyTo > start)
        {
            RestoreShapedAdvances(Math.Max(start, _dirtyFrom), _dirtyTo);
            ClipDirty(start);
        }

        bool wrap = options.Wrapping != TextWrapping.NoWrap && options.Breaker is not null && float.IsFinite(options.MaxWidth);
        if (wrap && !_breaksValid)
        {
            FindBreaks(options.Breaker!, options.Wrapping, text, _flags, _breaks.AsSpan(0, _length));
            _breaksValid = options.Wrapping == TextWrapping.Wrap;
        }

        float tabWidth = options.TabWidth > 0 ? options.TabWidth : 4 * (_itemCount > 0 ? _items[0].Size : _defaultSize);
        bool emptyLast;
        do
        {
            bool lastAllowed = options.MaxLines > 0 && _lineCount == options.MaxLines - 1;
            int end = FindLineEnd(text, start, options, wrap, tabWidth, out int reach);

            // A line break inside the paragraph ends the line, and one at the end is followed by an empty line.
            bool broken = end > start && text[end - 1] == LineSeparator;
            bool more = end < _length || broken;
            bool cut = lastAllowed && (more || options.MoreFollows);
            bool overflows = options.Ellipsis && float.IsFinite(options.MaxWidth) && LogicalWidth(text, start, end, tabWidth, out _) > options.MaxWidthAt(start);
            if ((cut || overflows) && options.Ellipsis)
            {
                BuildEllipsisLine(textSystem, text, start, end, options, tabWidth, ref top);
                _truncated = true;
                break;
            }

            BuildLine(textSystem, text, start, end, end, options, tabWidth, ref top, ellipsis: false, reach);
            _lines[_lineCount - 1].EndsWithLineBreak = broken;
            if (cut)
            {
                _truncated = true;
                break;
            }

            start = end;
            emptyLast = broken && end == _length;
        }
        while (start < _length || emptyLast);

        // The last line depends on where the text ends.
        _lines[_lineCount - 1].Reach = int.MaxValue;

        // After every line is built: slicing a run measures the advances before the cut with the shaped values.
        if (wrap)
            options.Justifier?.Justify(this, text, options.MaxWidth);
        return _lineCount;
    }

    /// <summary>Where the glyphs of the lines before <paramref name="line"/> end in the line glyph list.</summary>
    private int GlyphEnd(int line)
    {
        int end = 0;
        for (int r = _lines[line].RunStart - 1; r >= 0; r--)
        {
            end = Math.Max(end, _runs[r].GlyphStart + _runs[r].GlyphCount);
            if (r == _lines[line - 1].RunStart)
                break;
        }

        return end;
    }

    /// <summary>
    /// The break opportunities after each character: those of the line breaking rules, or for anywhere-wrapping every
    /// grapheme boundary (<see cref="MarkGraphemes"/>).
    /// </summary>
    private static void FindBreaks(TextBreaker breaker, TextWrapping wrapping, ReadOnlySpan<char> text, ReadOnlySpan<byte> flags, Span<byte> breaks)
    {
        if (wrapping == TextWrapping.Wrap)
        {
            breaker.GetLineBreaks(text, breaks);
            return;
        }

        for (int i = 0; i < text.Length; i++)
        {
            bool boundary = i + 1 == text.Length || (flags[i + 1] & InsideGraphemeFlag) == 0;
            breaks[i] = (byte)(boundary ? LineBreakOpportunity.Allowed : LineBreakOpportunity.None);
        }
    }

    /// <summary>
    /// The greedy choice: as much as fits, ending at the last break opportunity; trailing white space hangs.
    /// <paramref name="reach"/> is one past the last character the choice looked at.
    /// </summary>
    private int FindLineEnd(ReadOnlySpan<char> text, int start, in LineOptions options, bool wrap, float tabWidth, out int reach)
    {
        reach = int.MaxValue;
        if (!wrap)
        {
            // A line break inside the paragraph ends the line; the line read up to it.
            int at = text[start.._length].IndexOf(LineSeparator);
            if (at < 0)
                return _length;
            reach = start + at + 1;
            return reach;
        }

        float max = options.MaxWidthAt(start);
        float x = 0;
        int lastBreak = -1;
        for (int i = start; i < _length; i++)
        {
            char c = text[i];
            float advance = c == Tab ? TabAdvance(x, tabWidth) : _advances[i];
            if (c == Tab)
                SetTabAdvance(i, advance);
            bool space = IsHangingSpace(c);
            if (!space && x + advance > max && i > start)
            {
                // Overflow at i: break at the last opportunity, or, for a word wider than the line, before i.
                // Deciding read the character at i (and the next, for a surrogate pair).
                reach = i + 2;
                if (lastBreak > start)
                    return lastBreak;
                int at = EmergencyBreak(start, i);
                reach = Math.Max(reach, at + 2);
                return at;
            }

            // Spaces hang: they never make the line overflow.
            x += advance;
            if (c == LineSeparator)
            {
                reach = i + 1;
                return i + 1; // A line break inside the paragraph: the line ends after it, wherever it stands.
            }

            if (_breaks[i] != (byte)LineBreakOpportunity.None && i + 1 < _length)
                lastBreak = i + 1;
        }

        return _length;
    }

    /// <summary>A break between grapheme clusters at or before <paramref name="overflow"/>, keeping at least one cluster on the line.</summary>
    private int EmergencyBreak(int start, int overflow)
    {
        int at = overflow;
        while (at > start && (_flags[at] & InsideGraphemeFlag) != 0)
            at--;
        return at > start ? at : NextGraphemeStart(start, _length);
    }

    /// <summary>The first character after <paramref name="index"/> that is not inside a grapheme (<see cref="MarkGraphemes"/>), or <paramref name="end"/>.</summary>
    private int NextGraphemeStart(int index, int end)
    {
        int next = index + 1;
        while (next < end && (_flags[next] & InsideGraphemeFlag) != 0)
            next++;
        return next;
    }

    /// <summary>Gives a tab the advance to its stop on the line being broken; breaking again starts from the shaped zero.</summary>
    private void SetTabAdvance(int i, float advance)
    {
        _advances[i] = advance;
        _dirtyFrom = Math.Min(_dirtyFrom, i);
        _dirtyTo = Math.Max(_dirtyTo, i + 1);
    }

    private static float TabAdvance(float x, float tabWidth)
    {
        float next = (MathF.Floor(x / tabWidth) + 1) * tabWidth;
        return next - x;
    }

    /// <summary>White space that hangs at the end of a line (Bidi_Class WS or a tab is not; spaces and ideographic spaces are).</summary>
    private static bool IsHangingSpace(char c) =>
        c is ' ' or '\u3000' or '\u1680' or (>= '\u2000' and <= '\u200A' and not '\u2007') or '\u205F' or LineSeparator;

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
                SetTabAdvance(i, advance);
            x += advance;
            trailing = IsHangingSpace(c) ? trailing + advance : 0;
        }

        return x - trailing;
    }

    /// <summary>Shapes the ellipsis in an item's style, its features and letter spacing, at the paragraph's level.</summary>
    private float ShapeEllipsis(ITextSystem textSystem, ReadOnlySpan<char> ellipsis, in Item styleItem, GlyphBuffer buffer)
    {
        textSystem.ShapeRun(ellipsis, new ShapingRun(0, 1, styleItem.Font, styleItem.Size, _level, _language, styleItem.Features), buffer);
        float width = buffer.RunCount > 0 ? buffer.RunWidths[0] : 0;
        if (styleItem.LetterSpacing != 0)
        {
            ShiftGlyphs(buffer.GlyphsForWriting, (_level & 1) != 0 ? styleItem.LetterSpacing : 0);
            width += styleItem.LetterSpacing;
        }

        return width;
    }

    private void BuildEllipsisLine(ITextSystem textSystem, ReadOnlySpan<char> text, int start, int end, in LineOptions options, float tabWidth, ref float top)
    {
        // The ellipsis takes the style of the last character it follows.
        int styleAt = Math.Max(start, Math.Min(end, _length) - 1);
        ref Item styleItem = ref _items[ItemAt(styleAt)];
        GlyphBuffer buffer = s_buffer;
        buffer.Clear();
        ReadOnlySpan<char> ellipsis = [EllipsisChar];
        float ellipsisWidth = ShapeEllipsis(textSystem, ellipsis, styleItem, buffer);

        // As many whole clusters as fit before the ellipsis.
        float max = float.IsFinite(options.MaxWidth) ? options.MaxWidthAt(start) : float.PositiveInfinity;
        float x = 0;
        int cut = start;
        int i = start;
        while (i < end)
        {
            int next = NextClusterStart(options.Breaker, i, end);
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
        ShapeEllipsis(textSystem, ellipsis, styleItem, buffer);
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
            Features = styleItem.Features,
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

    private int NextClusterStart(TextBreaker? breaker, int i, int end)
    {
        if (breaker is not null)
            return NextGraphemeStart(i, end);
        int next = i + 1;
        while (next < end && (_flags[next] & ClusterStartFlag) == 0)
            next++;
        return next;
    }

    /// <summary>
    /// Lays out one line from <paramref name="start"/> to <paramref name="end"/>: levels, visual runs, glyphs, metrics.
    /// <paramref name="reach"/> is how far choosing its end looked (<see cref="LayoutLine.Reach"/>).
    /// </summary>
    private void BuildLine(ITextSystem textSystem, ReadOnlySpan<char> text, int start, int end, int contentEnd, in LineOptions options, float tabWidth, ref float top,
        bool ellipsis, int reach = int.MaxValue)
    {
        if (_lineCount == _lines.Length)
            Array.Resize(ref _lines, _lines.Length * 2);
        ref LayoutLine line = ref _lines[_lineCount++];
        line = default;
        line.Start = start;
        line.End = end;
        line.ContentEnd = contentEnd;
        line.RunStart = _runCount;
        _lineReshaped = false;

        int length = end - start;
        float x = 0;
        if (length > 0)
        {
            // Tabs advance to the next stop measured from the line's logical start.
            float logical = 0;
            for (int i = start; i < end; i++)
            {
                if (text[i] == Tab)
                    SetTabAdvance(i, TabAdvance(logical, tabWidth));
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

        // The line reads its own characters and the one after it (whether a piece is cut inside a joining script);
        // a piece shaped again reads the shaper's context past it.
        line.Reach = Math.Max(reach, _lineReshaped ? end + ShapingContext : end + 1);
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

        line.Ascent = ascent;
        line.Descent = descent;
        line.Top = top;

        // On the device pixel grid, the ascent, the descent, a fixed height and the half-leading are each whole device
        // pixels, so that the line's height and its baseline are too.
        bool snap = options.Scale > 0;
        var grid = new PixelGrid(options.Scale);
        if (snap)
        {
            ascent = grid.Round(ascent);
            descent = grid.Round(descent);
        }

        float natural = ascent + descent;
        float height = float.IsNaN(options.LineHeight) || !(options.LineHeight > 0) ? natural : options.LineHeight;
        if (snap)
            height = grid.Round(height);

        // The text's part of the line above and below the baseline; inline objects may make either larger.
        float halfLeading = (height - natural) / 2;
        float above = (snap ? grid.Round(halfLeading) : halfLeading) + ascent;
        float below = height - above;
        float boxTop = 0, boxBottom = 0;
        bool objects = false;
        for (int r = 0; r < runs.Length; r++)
        {
            if (!runs[r].IsObject)
                continue;
            objects = true;
            FitObject(textSystem, _items[ItemAt(runs[r].Start)], ref above, ref below, ref boxTop, ref boxBottom);
        }

        if (objects)
        {
            if (snap)
            {
                above = grid.RoundUp(above);
                below = grid.RoundUp(below);
            }

            if (above + below < boxTop)
                below = boxTop - above;
            if (above + below < boxBottom)
                above = boxBottom - below;
            height = Math.Max(height, above + below);
        }

        line.Height = height;
        line.Baseline = top + above;
        top += height;
    }

    /// <summary>
    /// Makes room on a line for an inline object: one on the baseline or centred extends the space above and below the
    /// baseline as far as it reaches; one at the line's top or bottom needs the line at least as tall as itself.
    /// </summary>
    private static void FitObject(ITextSystem textSystem, in Item item, ref float above, ref float below, ref float boxTop, ref float boxBottom)
    {
        float height = item.ObjectHeight;
        switch ((InlineAlignment)(item.Object - 1))
        {
            case InlineAlignment.Center:
            {
                float middle = MiddleAboveBaseline(textSystem, item.Font, item.Size);
                above = Math.Max(above, middle + (height / 2));
                below = Math.Max(below, (height / 2) - middle);
                break;
            }

            case InlineAlignment.Top:
                boxTop = Math.Max(boxTop, height);
                break;
            case InlineAlignment.Bottom:
                boxBottom = Math.Max(boxBottom, height);
                break;
            default:
                above = Math.Max(above, item.ObjectBaseline);
                below = Math.Max(below, height - item.ObjectBaseline);
                break;
        }
    }

    /// <summary>
    /// How much of a line lies outside the edges of its text's box, above and below: the distance from the line's top, or
    /// its bottom, to the edge, by the letters of the text's own font, on the device pixel grid. Negative where the line is
    /// lower than its font and the edge is the font's.
    /// </summary>
    internal static (float Above, float Below) Trim(ITextSystem textSystem, in LayoutLine line, FontId font, float size, in LineOptions options)
    {
        FontMetrics metrics = Metrics(textSystem, font, size);
        float above = line.Baseline - line.Top;
        float below = line.Height - above;
        float top = options.TopEdge switch
        {
            TextTopEdge.Text => metrics.Ascent,
            TextTopEdge.CapHeight => metrics.LetterHeight(size, capitals: true),
            TextTopEdge.XHeight => metrics.LetterHeight(size, capitals: false),
            _ => above,
        };
        float bottom = options.BottomEdge switch
        {
            TextBottomEdge.Text => metrics.Descent,
            TextBottomEdge.Baseline => 0,
            _ => below,
        };
        var grid = new PixelGrid(options.Scale);
        return options.Scale > 0 ? (above - grid.Round(top), below - grid.Round(bottom)) : (above - top, below - bottom);
    }

    /// <summary>
    /// The middle of a font's letters above the baseline (<see cref="FontMetrics.LetterMiddle"/>), where a centred
    /// object's middle goes: the line a row centres an icon on beside a text.
    /// </summary>
    internal static float MiddleAboveBaseline(ITextSystem textSystem, FontId font, float size) =>
        Metrics(textSystem, font, size).LetterMiddle(size);

    /// <summary>
    /// Where an inline object at a character index is drawn: its line, the left edge of its box relative to the line's
    /// left end (inside its padding), and its top relative to the paragraph's top. False when the object is not shown
    /// (a line limit or an ellipsis left it out).
    /// </summary>
    internal bool TryGetObjectBox(ITextSystem textSystem, int index, out int lineIndex, out float x, out float y) =>
        TryGetObjectBox(textSystem, index, out lineIndex, out x, out y, out _, out _);

    /// <summary>As the other overload, with the box's width and height.</summary>
    internal bool TryGetObjectBox(ITextSystem textSystem, int index, out int lineIndex, out float x, out float y, out float width, out float height)
    {
        x = y = width = height = 0;
        lineIndex = -1;
        if (index < 0 || index >= _length || _lineCount == 0)
            return false;
        int l = LineOf(index);
        ref LayoutLine line = ref _lines[l];
        if (index < line.Start || index >= line.End)
            return false;
        ReadOnlySpan<VisualRun> runs = RunsOf(line);
        for (int r = 0; r < runs.Length; r++)
        {
            ref readonly VisualRun run = ref runs[r];
            if (!run.IsObject || run.Start != index)
                continue;
            ref Item item = ref _items[ItemAt(index)];
            x = run.X + PaddingShift(run.Level, item.PadStart, item.PadEnd);
            width = item.Width - item.PadStart - item.PadEnd;
            height = item.ObjectHeight;
            float baseline = line.Baseline;
            y = (InlineAlignment)(item.Object - 1) switch
            {
                InlineAlignment.Center => baseline - MiddleAboveBaseline(textSystem, item.Font, item.Size) - (height / 2),
                InlineAlignment.Top => line.Top,
                InlineAlignment.Bottom => line.Top + line.Height - height,
                _ => baseline - item.ObjectBaseline,
            };
            lineIndex = l;
            return true;
        }

        return false;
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
            Features = item.Features,
            Size = item.Size,
            X = x,
            GlyphStart = _lineGlyphCount,
            IsTab = item.IsTab,
            IsObject = item.Object != 0,
        };

        if (item.IsTab || item.IsBreak || item.Object != 0)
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
            float shaped = ShapePiece(textSystem, text, ps, pe - ps, item, level, buffer);

            // The span's padding where the piece holds its ends, as for the whole item.
            float padStart = ps == item.Start ? item.PadStart : 0;
            float padEnd = pe == item.End ? item.PadEnd : 0;
            float shift = PaddingShift(level, padStart, padEnd);
            if (shift != 0)
                ShiftGlyphs(buffer.GlyphsForWriting, shift);
            ReadOnlySpan<ShapedGlyph> glyphs = buffer.Glyphs;
            EnsureGlyphCapacity(ref _lineGlyphs, _lineGlyphCount + glyphs.Length);
            glyphs.CopyTo(_lineGlyphs.AsSpan(_lineGlyphCount));
            _lineGlyphCount += glyphs.Length;
            run.GlyphCount = glyphs.Length;
            run.Width = shaped + padStart + padEnd;
            MarkTrimmedStarts(_flags.AsSpan(ps, pe - ps), ps, PunctuationTrim.TrimmedStarts.AsSpan(0, PunctuationTrim.TrimmedStartCount));
            ComputeAdvances(glyphs, ps, shaped, _advances.AsSpan(ps, pe - ps), _flags.AsSpan(ps, pe - ps), shift);
            AddPadding(_advances.AsSpan(ps, pe - ps), padStart, padEnd);

            // The piece's advances are no longer the item's shaped ones: breaking again puts those back first.
            _lineReshaped = true;
            _dirtyFrom = Math.Min(_dirtyFrom, ps);
            _dirtyTo = Math.Max(_dirtyTo, pe);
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

    /// <summary>
    /// The line holding a character index: an index where one line ends and the next starts belongs to the next line,
    /// unless its affinity is <see cref="TextAffinity.Upstream"/>.
    /// </summary>
    /// <param name="index">The index, relative to the paragraph.</param>
    /// <param name="affinity">The side the index belongs to where a line wraps.</param>
    public int LineOf(int index, TextAffinity affinity = TextAffinity.Downstream) => LineOf(index, affinity == TextAffinity.Upstream);

    /// <summary>The line holding a character index; an index at a line's end belongs to the next line unless <paramref name="upstream"/>.</summary>
    internal int LineOf(int index, bool upstream)
    {
        for (int l = 0; l < _lineCount; l++)
        {
            ref LayoutLine line = ref _lines[l];
            if (index < line.End || l == _lineCount - 1)
                return upstream && l > 0 && index == line.Start && !_lines[l - 1].EndsWithLineBreak ? l - 1 : l;
        }

        return 0;
    }

    /// <summary>
    /// The caret's x position for a character index on a line, relative to the line's left end: the leading edge of
    /// the character at the index, or the trailing edge of the one before it when the index ends the line.
    /// </summary>
    /// <param name="lineIndex">The line.</param>
    /// <param name="index">The index, relative to the paragraph, on that line.</param>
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

    /// <summary>
    /// The caret stop nearest to an x position on a line: a grapheme boundary, relative to the paragraph. A wrapped line's
    /// end does not count the space it broke after, so that a click past it stays on the line.
    /// </summary>
    /// <param name="lineIndex">The line.</param>
    /// <param name="x">The x, relative to the line's left end.</param>
    public int HitTest(int lineIndex, float x)
    {
        ref LayoutLine line = ref _lines[lineIndex];
        ReadOnlySpan<VisualRun> runs = RunsOf(line);
        int lineEnd = Math.Min(line.End, line.ContentEnd);
        bool lastLine = lineIndex == _lineCount - 1;

        // A line's end excludes the space it was broken after, except on the last line, so that a click past it stays on
        // this line; and the line break that ends it, after which the next line starts.
        int endCaret = line.EndsWithLineBreak && lineEnd == line.End ? lineEnd - 1
            : lastLine || lineEnd == line.Start || line.TrailingWidth <= 0 ? lineEnd : lineEnd - 1;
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
    /// The horizontal extents, on one line, covered by the characters from <paramref name="start"/> to
    /// <paramref name="end"/>, relative to the line's left end, left to right; adjacent extents are merged. A range in
    /// text of both directions covers several.
    /// </summary>
    /// <param name="lineIndex">The line.</param>
    /// <param name="start">The range's start, relative to the paragraph.</param>
    /// <param name="end">Its end.</param>
    /// <param name="extents">Pairs of left and right edges; it holds as many as fit.</param>
    /// <returns>The number of extents written (pairs).</returns>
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
    internal static void ClearMetrics()
    {
        s_metricsCount = 0;
        PunctuationTrim.Clear();
    }

    /// <summary>Grows the per-character arrays, keeping their contents (an edit keeps what lies before it), by doubling once they hold text.</summary>
    private void EnsureCharCapacity(int length)
    {
        if (_levels.Length >= length)
            return;
        int capacity = _levels.Length == 0 ? Math.Max(length, 8) : Math.Max(length, _levels.Length * 2);
        Array.Resize(ref _levels, capacity);
        Array.Resize(ref _advances, capacity);
        Array.Resize(ref _flags, capacity);
        Array.Resize(ref _breaks, capacity);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void EnsureGlyphCapacity(ref ShapedGlyph[] glyphs, int needed)
    {
        if (glyphs.Length < needed)
            Array.Resize(ref glyphs, Math.Max(needed, Math.Max(16, glyphs.Length * 2)));
    }

    /// <summary>A run of one style and one level, shaped in one call (or a tab, which is not shaped).</summary>
    private struct Item
    {
        public int Start;
        public int Length;

        /// <summary>One past the last character that decided where the item ends.</summary>
        public int Reach;

        public byte Level;
        public int Style;
        public FontId Font;
        public float Size;

        /// <summary>The feature settings shaped with: the span's, with the optional ligatures off under letter spacing.</summary>
        public FontFeatures? Features;

        /// <summary>The letter spacing, in logical pixels.</summary>
        public float LetterSpacing;
        public int GlyphStart;
        public int GlyphCount;
        /// <summary>The advance: the shaped glyphs' with the padding, or an inline object's box with its padding.</summary>
        public float Width;
        public bool IsTab;

        /// <summary>Whether the item is a line break inside the paragraph (<see cref="LineSeparator"/>): never shaped, no advance.</summary>
        public bool IsBreak;

        /// <summary>The padding before the item's first character and after its last (the span's, where the item holds its ends).</summary>
        public float PadStart;
        public float PadEnd;

        /// <summary>For an inline object, its alignment plus one; zero for text (see <see cref="StyleSpan.Object"/>).</summary>
        public byte Object;
        public float ObjectHeight;
        public float ObjectBaseline;

        public readonly int End => Start + Length;

        /// <summary>Whether the item is shaped text (not a tab or an inline object), which a shaper reads context around.</summary>
        public readonly bool IsShaped => !IsTab && !IsBreak && Object == 0;

        /// <summary>Whether another item starts at the same character with the same level and style, so that the shaper is asked the same of both up to where their texts differ.</summary>
        public readonly bool SameRun(in Item other) =>
            Start == other.Start && Level == other.Level && Style == other.Style && Font == other.Font && Size.Equals(other.Size) && IsTab == other.IsTab && IsBreak == other.IsBreak &&
            PadStart.Equals(other.PadStart) && Object == other.Object && LetterSpacing.Equals(other.LetterSpacing) &&
            FontFeatures.Same(Features, other.Features);
    }

    private struct MetricsEntry
    {
        public FontId Font;
        public float Size;
        public FontMetrics Metrics;
    }
}
