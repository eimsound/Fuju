namespace Fuju.Typography;

/// <summary>
/// Whether the blank half of full-width Chinese and Japanese punctuation is taken out where two marks meet, as
/// CSS's <c>text-spacing-trim</c> says it: set on a node (<c>.TextSpacingTrim(...)</c>) for its text and the text
/// inside it, or in a <see cref="TextLayoutOptions"/>.
/// </summary>
/// <remarks>
/// <para>
/// A full-width bracket, comma or full stop fills half of its square and leaves the other half blank, so two in a row
/// (<c>」「</c>, <c>。」</c>, <c>）、</c>) stand a whole character apart. With <see cref="Normal"/> a closing mark (a
/// closing bracket or quotation mark, <c>、 。 ， ． ： ；</c>) gives up its blank end before another closing mark, an
/// opening mark, a middle dot (<c>・</c>) or an ideographic space, and an opening mark gives up its blank start after
/// another opening mark, a middle dot or an ideographic space. Only the marks themselves decide: a mark at a line's
/// start or end is set as it would be in the middle of one.
/// </para>
/// <para>
/// A mark is trimmed only when its glyph is a full-width one whose ink lies in the half that stays, which the
/// layout reads from the glyph's outline (<see cref="ITextSystem.AppendGlyphOutline"/>). So a font that centres its
/// commas (Traditional Chinese), a proportional font, a font whose own features already compress its punctuation
/// (<c>chws</c>, <c>halt</c>, <c>palt</c>; the Apple systems' interface font) and a glyph without an outline are left
/// as the font set them. Text that reads right to left is not trimmed.
/// </para>
/// </remarks>
public enum TextSpacingTrim : byte
{
    /// <summary>The blank between two adjacent marks is taken out. The default.</summary>
    Normal,

    /// <summary>Every mark keeps its full width: for text set on a grid of squares.</summary>
    SpaceAll,
}
