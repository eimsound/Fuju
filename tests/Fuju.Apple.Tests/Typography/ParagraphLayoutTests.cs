using Fuju.Apple.Typography;
using Fuju.Typography;

namespace Fuju.Apple.Tests.Typography;

/// <summary>
/// The core's paragraph layout on Core Text: runs shaped in the level the core resolved, bidi reordering, wrapping in
/// Latin, CJK and Thai, fallback faces, and the caret geometry that comes from the shaped clusters.
/// </summary>
[TestClass]
public sealed class ParagraphLayoutTests
{
    private const string Arabic = "\u0645\u0631\u062D\u0628\u0627"; // Marhaba.

    private static CoreTextSystem s_text = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context) => s_text = new CoreTextSystem();

    [ClassCleanup]
    public static void Cleanup() => s_text.Dispose();

    [TestMethod]
    public void ARunShapedRightToLeftComesInVisualOrder()
    {
        var buffer = new GlyphBuffer();
        FontId font = s_text.ResolveFont(default);
        s_text.ShapeRun(Arabic, new ShapingRun(0, Arabic.Length, font, 16, 1), buffer);
        ReadOnlySpan<ShapedGlyph> glyphs = buffer.Glyphs;
        Assert.IsGreaterThan(0, glyphs.Length);
        Assert.IsGreaterThan(0, buffer.RunWidths[0]);
        // Within a cluster a mark or ligature part may sit left of the base; cluster by cluster, x increases.
        float clusterX = float.NegativeInfinity;
        for (int i = 0; i < glyphs.Length; i++)
        {
            if (i > 0)
                Assert.IsLessThanOrEqualTo(glyphs[i - 1].Cluster, glyphs[i].Cluster, "clusters decrease left to right");
            if (i == 0 || glyphs[i].Cluster != glyphs[i - 1].Cluster)
            {
                Assert.IsGreaterThanOrEqualTo(clusterX, glyphs[i].X, "each cluster starts right of the one before");
                clusterX = glyphs[i].X;
            }
        }
    }

    [TestMethod]
    public void ARunsLevelIsHonouredWhateverItsText()
    {
        // Latin forced right to left (as at level 1) comes out reversed; the text system does not re-run bidi.
        var buffer = new GlyphBuffer();
        FontId font = s_text.ResolveFont(default);
        s_text.ShapeRun("ab", new ShapingRun(0, 2, font, 16, 1), buffer);
        Assert.AreEqual(1, buffer.Glyphs[0].Cluster);
        buffer.Clear();
        s_text.ShapeRun("xab", new ShapingRun(1, 2, font, 16, 0), buffer);
        Assert.AreEqual(1, buffer.Glyphs[0].Cluster, "clusters are indices into the whole text");
    }

    [TestMethod]
    public void AVeryLongRunShapesWithoutFailing()
    {
        // Core Text declined to typeset this run (a null line) before runs were cut; called directly, the text system
        // must still not fail.
        string text = string.Concat(Enumerable.Repeat("The quick brown fox jumps over the lazy dog while the five boxing wizards jump quickly. ", 120));
        var buffer = new GlyphBuffer();
        s_text.ShapeRun(text, new ShapingRun(0, text.Length, s_text.ResolveFont(default), 14, 0), buffer);
        Assert.AreEqual(1, buffer.RunCount);
    }
}
