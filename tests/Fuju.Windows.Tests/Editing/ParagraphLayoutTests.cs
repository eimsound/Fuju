using Fuju.Windows.Typography;
using Fuju.Typography;

namespace Fuju.Windows.Tests.Editing;

/// <summary>
/// The core's paragraph layout on DirectWrite: runs shaped in the level the core resolved, bidi reordering, wrapping in
/// Latin, CJK and Thai, fallback faces, and the caret geometry that comes from the shaped clusters.
/// </summary>
[TestClass]
public sealed class ParagraphLayoutTests
{
    private static DirectWriteTextSystem s_text = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context) => s_text = new DirectWriteTextSystem();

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
}
