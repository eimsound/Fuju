using Fuju.Apple.Typography;
using Fuju.Typography;

namespace Fuju.Apple.Tests.Typography;

/// <summary>
/// The core's paragraph layout on Core Text: runs shaped in the level the core resolved, including very long runs.
/// </summary>
[TestClass]
public sealed class ParagraphLayoutTests
{
    private static CoreTextSystem s_text = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context) => s_text = new CoreTextSystem();

    [ClassCleanup]
    public static void Cleanup() => s_text.Dispose();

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
