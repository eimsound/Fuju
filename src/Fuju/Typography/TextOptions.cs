namespace Fuju;

/// <summary>How text that is wider than its space continues: see <c>.Wrap(...)</c>.</summary>
public enum TextWrapping : byte
{
    /// <summary>
    /// Lines break only at hard line breaks, and a line wider than the space overflows it (or is cut short with an
    /// ellipsis under <c>.MaxLines(...)</c>). The default, as for a WinUI <c>TextBlock</c>.
    /// </summary>
    NoWrap,

    /// <summary>
    /// Lines break between words, where the Unicode line breaking rules (UAX #14) allow; a word wider than the
    /// space is broken between grapheme clusters.
    /// </summary>
    Wrap,

    /// <summary>Lines break between any two grapheme clusters, as needed to fill each line.</summary>
    WrapAnywhere,
}

/// <summary>How lines are placed across the width of their text: see <c>.TextAlign(...)</c>.</summary>
/// <remarks>
/// Start and end are those of the node's layout direction, as for every other kind of content, so that a mirrored
/// interface keeps its labels at its start edge whatever language they are in; the order of the text within a line
/// follows each paragraph's own direction (<see cref="TextDirection"/>).
/// </remarks>
public enum TextAlignment : byte
{
    /// <summary>At the start edge of the node: the left in a left-to-right layout.</summary>
    Start,

    /// <summary>Centred.</summary>
    Center,

    /// <summary>At the end edge of the node: the right in a left-to-right layout.</summary>
    End,

    /// <summary>
    /// Justified: every wrapped line is stretched from the start edge to the end edge, except a paragraph's last line
    /// (the one a hard line break or the end of the text ends) and a line cut short with an ellipsis, which are placed
    /// at the start. Applies to text that wraps (<c>.Wrap()</c>); unwrapped text has only last lines.
    /// </summary>
    /// <remarks>
    /// <para>
    /// As CSS Text Level 3 <c>text-align: justify</c> with <c>text-justify: auto</c>: the space is added at the word
    /// separators (the space, the no-break space and the word separators of Ethiopic, Aegean, Ugaritic and Phoenician)
    /// and, in the scripts CSS calls block scripts (Chinese, Japanese, Korean, Yi), between characters; it is shared
    /// equally among them. It is never added inside a grapheme cluster (an emoji sequence, a base and its marks) or a
    /// shaped cluster (a ligature), at a tab, or in the white space that ends a line, and a line without anywhere to add
    /// it stays at the start. The text is not shaped again: the glyphs of each line are moved apart, and caret
    /// positions, hit testing, selections and underlines follow them.
    /// </para>
    /// <para>
    /// Arabic and the other joining scripts are justified at their spaces only: lengthening their letters with kashida
    /// (U+0640 TATWEEL) is not done. A justified text measures as wide as the space it was given wherever a line is
    /// stretched.
    /// </para>
    /// </remarks>
    Justify,
}

/// <summary>How the base direction of each paragraph of a text is chosen: see <c>.TextDirection(...)</c>.</summary>
public enum TextDirection : byte
{
    /// <summary>
    /// From the paragraph's first strong character (UAX #9 rules P2 and P3); a paragraph without one takes the
    /// node's layout direction. The default.
    /// </summary>
    Auto,

    /// <summary>The node's layout direction, whatever the text.</summary>
    Inherit,

    /// <summary>Left to right.</summary>
    LeftToRight,

    /// <summary>Right to left.</summary>
    RightToLeft,
}
