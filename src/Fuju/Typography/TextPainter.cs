using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Typography;

/// <summary>Resolves the inherited text style of a node that is not a <see cref="TextNode"/> (an editor).</summary>
internal static class TextFonts
{
    /// <summary>The language a node's text inherits (see <see cref="Node.LanguageAt"/>).</summary>
    public static string? Language(Node node) => TextLanguage.Resolver?.Invoke(node);

    /// <summary>The font, size, line height, features and letter spacing a node inherits, as a text node without its own settings would.</summary>
    public static InheritedFont Resolve(Node node, ITextSystem textSystem)
    {
        Theme theme = node.ThemeAt();
        var text = default(TextInheritance);
        text.Collect(node, theme);
        float textScale = node.Host?.TextScale ?? 1; // SystemAppearance.TextScale, as text nodes apply it.
        float size = (text.Size > 0 ? text.Size : TextNode.DefaultFontSize) * textScale;
        FontId font = FontFallback.Resolve(textSystem, text.Family, text.Weight, text.Italic, text.Variations, text.OpticalSizing);
        return new InheritedFont(font, size, text.LineHeight * textScale, text.Features, text.LetterSpacing * size);
    }
}

/// <summary>What a node's text inherits, resolved: see <see cref="TextFonts.Resolve"/>.</summary>
internal readonly struct InheritedFont(FontId font, float size, float lineHeight, FontFeatures? features, float letterSpacing)
{
    public FontId Font { get; } = font;

    /// <summary>The size, in logical pixels.</summary>
    public float Size { get; } = size;

    /// <summary>The line height, in logical pixels, or NaN for the font's own.</summary>
    public float LineHeight { get; } = lineHeight;

    public FontFeatures? Features { get; } = features;

    /// <summary>The letter spacing, in logical pixels.</summary>
    public float LetterSpacing { get; } = letterSpacing;
}

/// <summary>
/// Paints a <see cref="TextLayout"/> in one colour with an optional selection (highlight, and the selected glyphs in
/// their own colour) and composition (a thin underline, thick under the input method's target clause), through the
/// layout's public painting: what a text box paints is what an editor outside the core can.
/// </summary>
internal static class TextPainter
{
    /// <param name="context">The paint context.</param>
    /// <param name="layout">The layout.</param>
    /// <param name="origin">Where the layout's origin falls, relative to the painting node.</param>
    /// <param name="text">The text colour.</param>
    /// <param name="selectionBackground">The selection highlight.</param>
    /// <param name="selectionStart">The selection's start in whole-text indices, or -1 for none.</param>
    /// <param name="selectionEnd">Its end.</param>
    /// <param name="selectedText">The colour of selected glyphs.</param>
    /// <param name="compositionStart">The composition's start, or -1 for none.</param>
    /// <param name="compositionEnd">Its end.</param>
    /// <param name="targetStart">The input method's target clause, or -1.</param>
    /// <param name="targetLength">Its length.</param>
    /// <param name="firstParagraph">The first paragraph painted.</param>
    /// <param name="lastParagraph">One past the last paragraph painted.</param>
    /// <param name="clauses">The input method's clauses, relative to the composition; empty to derive them from the target.</param>
    /// <param name="originY">Added to the paragraph tops in double precision before <paramref name="origin"/>, for a layout taller than a float places exactly.</param>
    public static void Paint(PaintContext context, TextLayout layout, Point origin, Color text, Color selectionBackground,
        int selectionStart, int selectionEnd, Color selectedText, int compositionStart, int compositionEnd, int targetStart, int targetLength,
        int firstParagraph = 0, int lastParagraph = int.MaxValue, double originY = 0, ReadOnlySpan<Platform.CompositionClause> clauses = default)
    {
        int first = Math.Max(0, firstParagraph);
        int last = Math.Min(lastParagraph, layout.ParagraphCount);
        if (first >= last)
            return;
        double top = -originY;
        bool selection = selectionStart >= 0 && selectionEnd > selectionStart;
        if (selection)
            layout.PaintHighlight(context, origin, selectionBackground, selectionStart, selectionEnd, first, last, top);
        layout.PaintText(context, origin, text, 0, int.MaxValue, first, last, top);
        if (selection)
            layout.PaintSelected(context, origin, selectedText, selectionStart, selectionEnd, first, last, top);
        if (compositionStart >= 0 && compositionEnd > compositionStart)
            layout.PaintUnderlines(context, origin, text, compositionStart, compositionEnd, targetStart, targetLength, clauses, first, last, top);
    }
}
