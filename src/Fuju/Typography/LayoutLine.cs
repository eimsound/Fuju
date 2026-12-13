namespace Fuju.Typography;

/// <summary>
/// One line of a laid-out paragraph (<see cref="ParagraphLayout.Lines"/>): the characters it shows and its metrics.
/// Indices are relative to the paragraph; x is relative to the line's left end (<see cref="TextLayout.LineLeft"/>), y to
/// the paragraph's top.
/// </summary>
public struct LayoutLine
{
    /// <summary>The first character.</summary>
    public int Start { get; internal set; }

    /// <summary>One past the last character shown, trailing white space included (before an ellipsis, where the line was cut).</summary>
    public int End { get; internal set; }

    /// <summary>One past the last character that belongs to the line; equals <see cref="End"/> unless an ellipsis cut it short.</summary>
    public int ContentEnd { get; internal set; }

    /// <summary>
    /// Whether a line break inside the paragraph ends the line: U+2028 LINE SEPARATOR, which a
    /// <see cref="TextSource"/> may keep in a paragraph's text, as its last character (before <see cref="End"/>). It
    /// has no advance and draws nothing, and the caret stops before it, at the line's end, and after it, at the next
    /// line's start; never after it on this line, as at a wrap.
    /// </summary>
    public bool EndsWithLineBreak { get; internal set; }

    /// <summary>The visual runs, in <see cref="ParagraphLayout"/>'s run list.</summary>
    internal int RunStart { get; set; }

    internal int RunCount { get; set; }

    /// <summary>The advance of everything on the line, trailing white space and ellipsis included.</summary>
    public float FullWidth { get; internal set; }

    /// <summary>The advance of the trailing white space, which hangs past the aligned edge and is not aligned.</summary>
    public float TrailingWidth { get; internal set; }

    /// <summary>The line's top, relative to the paragraph's top.</summary>
    public float Top { get; internal set; }

    /// <summary>The line's height: its ascent and descent, or the line height asked for.</summary>
    public float Height { get; internal set; }

    /// <summary>The baseline, relative to the paragraph's top.</summary>
    public float Baseline { get; internal set; }

    /// <summary>How far the line's tallest run reaches above the baseline.</summary>
    public float Ascent { get; internal set; }

    /// <summary>How far the line's deepest run reaches below the baseline.</summary>
    public float Descent { get; internal set; }

    /// <summary>
    /// One past the last character the line depends on: the characters whose advances, break opportunities and
    /// shaping decided where it ends and how it is drawn. While nothing before it changes, the line comes out the same.
    /// <see cref="int.MaxValue"/> for a paragraph's last line, which depends on where the text ends.
    /// </summary>
    internal int Reach { get; set; }

    /// <summary>The width that counts for alignment and measuring: without the trailing white space.</summary>
    public readonly float Width => FullWidth - TrailingWidth;

    /// <summary>The line's bottom, relative to the paragraph's top.</summary>
    public readonly float Bottom => Top + Height;
}

/// <summary>
/// A visual run of a line (<see cref="ParagraphLayout.RunsOf"/>): characters of one style and one bidirectional level,
/// with their glyphs (<see cref="ParagraphLayout.GlyphsOf"/>). A line's runs are in visual order, left to right.
/// </summary>
public struct VisualRun
{
    /// <summary>The first character, relative to the paragraph; for an ellipsis, where it stands in for the rest.</summary>
    public int Start { get; internal set; }

    /// <summary>The number of characters, in UTF-16 code units.</summary>
    public int Length { get; internal set; }

    /// <summary>The bidirectional embedding level (UAX #9): even for left to right, odd for right to left.</summary>
    public byte Level { get; internal set; }

    /// <summary>The caller's style index (<see cref="StyleSpan.Style"/>), or the layout's own for text no span covers.</summary>
    public int Style { get; internal set; }

    /// <summary>The font the glyphs are in: the span's, or the one fallback found for characters it lacks.</summary>
    public FontId Font { get; internal set; }

    /// <summary>
    /// The OpenType feature settings the glyphs were shaped with (<see cref="ShapingRun.Features"/>), or
    /// <see langword="null"/> for the font's defaults.
    /// </summary>
    public FontFeatures? Features { get; internal set; }

    /// <summary>The size the glyphs were shaped at, in logical pixels.</summary>
    public float Size { get; internal set; }

    /// <summary>The run's left edge, relative to the line's left end.</summary>
    public float X { get; internal set; }

    /// <summary>The run's advance.</summary>
    public float Width { get; internal set; }

    /// <summary>The glyphs, in <see cref="ParagraphLayout"/>'s line glyph list; X relative to the run's left edge.</summary>
    internal int GlyphStart { get; set; }

    internal int GlyphCount { get; set; }

    /// <summary>Whether the run is a tab: no glyphs, its advance to the next tab stop.</summary>
    public bool IsTab { get; internal set; }

    /// <summary>Whether the run is an inline object's box: no glyphs, its advance the object's width and padding.</summary>
    public bool IsObject { get; internal set; }

    /// <summary>Whether the run is the ellipsis that ends a line cut short.</summary>
    public bool IsEllipsis { get; internal set; }

    /// <summary>Whether the run goes right to left (its level is odd).</summary>
    public readonly bool IsRightToLeft => (Level & 1) != 0;

    /// <summary>One past the run's last character.</summary>
    public readonly int End => Start + Length;
}
