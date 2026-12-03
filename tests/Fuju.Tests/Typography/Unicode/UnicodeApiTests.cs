using Fuju.Typography.Unicode;

namespace Fuju.Tests.Typography.Unicode;

/// <summary>The behaviour of the Unicode APIs beyond what the conformance files cover.</summary>
[TestClass]
public sealed class UnicodeApiTests
{
    // ---- Bidi ----

    [TestMethod]
    public void BothHalvesOfASurrogatePairShareALevel()
    {
        var resolver = new BidiResolver();
        string text = "a 𞤀𞤁 b";   // Adlam letters are R and take two code units each
        var levels = new byte[text.Length];
        resolver.ResolveParagraph(text, BidiParagraphDirection.LeftToRight, levels);
        CollectionAssert.AreEqual(new byte[] { 0, 0, 1, 1, 1, 1, 0, 0 }, levels);

        var runs = new BidiRun[text.Length];
        int count = BidiResolver.GetVisualRuns(levels, runs);
        CollectionAssert.AreEqual(new[] { new BidiRun(0, 2, 0), new BidiRun(2, 4, 1), new BidiRun(6, 2, 0) }, runs[..count]);
    }

    [TestMethod]
    public void TrailingWhiteSpaceOfALineTakesTheParagraphLevel()
    {
        var resolver = new BidiResolver();
        string text = "אבג def  ";
        var levels = new byte[text.Length];
        byte paragraph = resolver.ResolveParagraph(text, BidiParagraphDirection.Auto, levels).Level;
        Assert.AreEqual(1, paragraph);
        var line = new byte[text.Length];
        BidiResolver.ResolveLineLevels(text, levels, paragraph, line);
        CollectionAssert.AreEqual(new byte[] { 1, 1, 1, 1, 2, 2, 2, 1, 1 }, line);

        // Lines are resolved independently: the first word alone has no trailing space to reset.
        BidiResolver.ResolveLineLevels(text.AsSpan(0, 4), levels, paragraph, line);
        CollectionAssert.AreEqual(new byte[] { 1, 1, 1, 1 }, line[..4]);

        // In place.
        BidiResolver.ResolveLineLevels(text, levels, paragraph, levels);
        CollectionAssert.AreEqual(new byte[] { 1, 1, 1, 1, 2, 2, 2, 1, 1 }, levels);
    }

    [TestMethod]
    public void VisualRunsOfMixedText()
    {
        var resolver = new BidiResolver();
        string text = "car אבג 123 דה.";
        var levels = new byte[text.Length];
        byte paragraph = resolver.ResolveParagraph(text, BidiParagraphDirection.LeftToRight, levels).Level;
        BidiResolver.ResolveLineLevels(text, levels, paragraph, levels);
        var runs = new BidiRun[text.Length];
        int count = BidiResolver.GetVisualRuns(levels, runs);

        // "car " LTR, then the RTL span "אבג 123 דה" displayed right to left with the number inside it kept LTR, then ".".
        CollectionAssert.AreEqual(
            new[] { new BidiRun(0, 4, 0), new BidiRun(11, 3, 1), new BidiRun(8, 3, 2), new BidiRun(4, 4, 1), new BidiRun(14, 1, 0) },
            runs[..count]);
    }

    [TestMethod]
    public void DeepEmbeddingsAreCappedAtMaxDepth()
    {
        var resolver = new BidiResolver();
        string text = string.Concat(Enumerable.Repeat("‫", 200)) + "a" + string.Concat(Enumerable.Repeat("⁧", 200)) + "b";
        var levels = new byte[text.Length];
        resolver.ResolveParagraph(text, BidiParagraphDirection.LeftToRight, levels);
        foreach (byte level in levels)
        {
            Assert.IsTrue(level <= BidiResolver.MaxDepth + 1);
        }
    }

    // ---- Grapheme clusters ----

    [TestMethod]
    public void PositionsInsideClustersAndPairsMoveToTheirEdges()
    {
        string text = "x😀y";
        Assert.IsFalse(GraphemeClusters.IsBoundary(text, 2));
        Assert.AreEqual(3, GraphemeClusters.Next(text, 2));
        Assert.AreEqual(1, GraphemeClusters.Previous(text, 2));
        Assert.AreEqual(0, GraphemeClusters.Previous(text, 0));
        Assert.AreEqual(text.Length, GraphemeClusters.Next(text, text.Length));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => GraphemeClusters.Next(text, 5));
    }
}
