using Fuju.Typography;

namespace Fuju.Tests.Typography;

/// <summary>
/// Full-width punctuation gives up the blank half of its square where two marks meet
/// (<see cref="TextSpacingTrim.Normal"/>), on the shaper of <see cref="TextLayoutEditTests"/>, whose marks are 14 px
/// squares with ink in one half and whose other characters are 7 px wide.
/// </summary>
[TestClass]
public sealed class PunctuationTrimTests
{
    private const float Size = 14;

    private static TextLayout LayOut(string text, TextSpacingTrim trim = TextSpacingTrim.Normal, float width = float.PositiveInfinity, StyleSpan[]? styles = null)
    {
        var source = new StringTextSource();
        source.SetText(text);
        if (styles is not null)
            source.SetStyles(styles);
        var layout = new TextLayout(source);
        layout.Layout(new TextLayoutEditTests.ShapingTextSystem(), new TextLayoutOptions(new FontId(1), Size)
        {
            SpacingTrim = trim,
            MaxWidth = width,
            Wrapping = float.IsFinite(width) ? TextWrapping.Wrap : TextWrapping.NoWrap,
        });
        return layout;
    }

    private static float[] Advances(TextLayout layout)
    {
        ParagraphLayout paragraph = layout.Paragraph(0);
        var advances = new float[paragraph.Length];
        for (int i = 0; i < advances.Length; i++)
            advances[i] = paragraph.AdvanceAt(i);
        return advances;
    }

    /// <summary>Where each glyph of a line is drawn from, by its character.</summary>
    private static float[] Origins(TextLayout layout, int line = 0)
    {
        ParagraphLayout paragraph = layout.Paragraph(0);
        var origins = new SortedDictionary<int, float>();
        foreach (VisualRun run in paragraph.RunsOf(paragraph.LineAt(line)))
        {
            foreach (ShapedGlyph glyph in paragraph.GlyphsOf(run))
                origins[glyph.Cluster] = run.X + glyph.X;
        }

        return [.. origins.Values];
    }

    [TestMethod]
    public void AMarkGivesUpItsBlankHalfBesideAnotherAndNowhereElse()
    {
        // A closing mark's blank is its end: it goes before a closing mark, an opening mark, a middle dot and an
        // ideographic space. The opening mark after it keeps its square: the blank between the two is taken out once.
        CollectionAssert.AreEqual(new float[] { 7, 14 }, Advances(LayOut("」「")));
        CollectionAssert.AreEqual(new float[] { 0, 7 }, Origins(LayOut("」「")));
        CollectionAssert.AreEqual(new float[] { 7, 7, 14 }, Advances(LayOut("。』）")));
        CollectionAssert.AreEqual(new float[] { 7, 14, 7, 14 }, Advances(LayOut("」・、　")));

        // An opening mark's blank is its start: it goes after an opening mark, a middle dot and an ideographic space,
        // and its glyph is drawn from half a square before the place the character takes, its ink at that place.
        TextLayout nested = LayOut("「『（中");
        CollectionAssert.AreEqual(new float[] { 14, 7, 7, 7 }, Advances(nested));
        CollectionAssert.AreEqual(new float[] { 0, 7, 14, 28 }, Origins(nested));
        Assert.AreEqual(14f, nested.CaretRect(new TextPosition(1)).X, "the caret between the two is where the second one's ink starts");
        Assert.AreEqual(21f, nested.CaretRect(new TextPosition(2)).X);
        Assert.AreEqual(35f, nested.Width);
        Assert.AreEqual(new TextPosition(1), nested.HitTest(new Point(15, 5)));
        CollectionAssert.AreEqual(new float[] { 14, 7, 14, 7 }, Advances(LayOut("・「　『")));

        // Beside anything else a mark keeps its square, and so does every mark when the text asks for it.
        CollectionAssert.AreEqual(new float[] { 7, 14, 7, 14, 7, 14, 14 }, Advances(LayOut("a」b「c「」")));
        CollectionAssert.AreEqual(new float[] { 14, 14, 14, 14 }, Advances(LayOut("」「「『", TextSpacingTrim.SpaceAll)));

        // A mark that is not full width (a Latin font's quotation mark) is not trimmed, and nothing is trimmed beside it.
        CollectionAssert.AreEqual(new float[] { 14, 7, 14 }, Advances(LayOut("」”「")));
    }

    [TestMethod]
    public void WhatIsBesideAMarkIsReadAcrossSpansAndLines()
    {
        // The two marks are in two spans, shaped apart: the first still gives up its end.
        StyleSpan[] spans = [new StyleSpan(0, 2, new FontId(1), Size, 1), new StyleSpan(2, 2, new FontId(1), Size, 2)];
        CollectionAssert.AreEqual(new float[] { 7, 7, 14, 7 }, Advances(LayOut("a」「b", styles: spans)));

        // And on two lines: a mark is set at a line's end or start as it is in the middle of one, so what the breaker
        // measured is what is drawn. The line breaks after the closing mark; the opening mark starts the next whole.
        TextLayout wrapped = LayOut("ab」「cd", width: 28);
        ParagraphLayout paragraph = wrapped.Paragraph(0);
        Assert.AreEqual(2, paragraph.LineCount);
        Assert.AreEqual((0, 3, 21f), (paragraph.LineAt(0).Start, paragraph.LineAt(0).End, paragraph.LineAt(0).FullWidth));
        Assert.AreEqual(28f, paragraph.LineAt(1).FullWidth);
        CollectionAssert.AreEqual(new float[] { 0, 14, 21 }, Origins(wrapped, 1));

        // An opening mark trimmed after a middle dot on the line before starts its line with its ink at the line's start.
        TextLayout started = LayOut("abc・「d", width: 36);
        paragraph = started.Paragraph(0);
        Assert.AreEqual(2, paragraph.LineCount);
        Assert.AreEqual(4, paragraph.LineAt(1).Start);
        Assert.AreEqual(14f, paragraph.LineAt(1).FullWidth);
        CollectionAssert.AreEqual(new float[] { -7, 7 }, Origins(started, 1));
        Assert.AreEqual(0f, started.CaretRect(new TextPosition(4)).X);
    }
}
