using Fuju.Typography.Unicode;

namespace Fuju.Tests.Typography.Unicode;

/// <summary>The behaviour of the Unicode APIs beyond what the conformance files cover.</summary>
[TestClass]
public sealed class UnicodeApiTests
{
    // ---- Bidi ----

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
