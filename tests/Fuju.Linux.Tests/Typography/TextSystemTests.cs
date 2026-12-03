using Fuju.Linux.Typography;
using Fuju.Typography;

namespace Fuju.Linux.Tests.Typography;

/// <summary>
/// Cross-run Arabic shaping of <see cref="LinuxTextSystem"/>.
/// </summary>
[TestClass]
public sealed class TextSystemTests
{
    private static LinuxTextSystem s_text = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context)
    {
        s_text = new LinuxTextSystem();
        Assert.IsNull(s_text.UnavailableReason, "fontconfig is installed in the test images");
    }

    [ClassCleanup]
    public static void Cleanup() => s_text.Dispose();

    internal static GlyphBuffer Shape(LinuxTextSystem text, string value, FontId font, float size = 16, byte level = 0)
    {
        var buffer = new GlyphBuffer();
        text.ShapeRun(value, new ShapingRun(0, value.Length, font, size, level), buffer);
        return buffer;
    }

    // ---- Fonts ----

    [TestMethod]
    public void ArabicJoinsAcrossAChangeOfStyle()
    {
        // سلام: seen, lam, alef, meem. Cut after the seen, as a change of weight would cut it.
        const string word = "سلام";
        FontId regular = s_text.ResolveFont(new FontDescriptor(null, 400));
        FontId bold = s_text.ResolveFont(new FontDescriptor(null, 700));

        var context = new GlyphBuffer();
        s_text.ShapeRun(word, new ShapingRun(0, 1, regular, 16, 1), context);
        s_text.ShapeRun(word, new ShapingRun(1, 3, bold, 16, 1), context);
        ushort seenInWord = context.Glyphs[0].Glyph;
        ushort lamInWord = Glyph(context.Glyphs, 1);

        ushort seenAlone = Shape(s_text, "س", regular, 16, 1).Glyphs[0].Glyph;
        ushort lamAlone = Glyph(Shape(s_text, "لام", bold, 16, 1).Glyphs, 0);
        Assert.AreNotEqual(seenAlone, seenInWord, "the seen takes its initial form, joined to the lam in the next run");
        Assert.AreNotEqual(lamAlone, lamInWord, "the lam takes a medial form, joined to the seen in the previous run");
    }

    private static ushort Glyph(ReadOnlySpan<ShapedGlyph> glyphs, int cluster)
    {
        foreach (ShapedGlyph glyph in glyphs)
        {
            if (glyph.Cluster == cluster)
                return glyph.Glyph;
        }

        Assert.Fail($"no glyph for cluster {cluster}");
        return 0;
    }
}
