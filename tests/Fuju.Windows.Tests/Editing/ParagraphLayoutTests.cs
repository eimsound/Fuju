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
    private const string Hebrew = "\u05E9\u05DC\u05D5\u05DD"; // Shalom.
    private const string Arabic = "\u0645\u0631\u062D\u0628\u0627"; // Marhaba.

    private static DirectWriteTextSystem s_text = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context) => s_text = new DirectWriteTextSystem();

    [ClassCleanup]
    public static void Cleanup() => s_text.Dispose();

    private static TextLayout Lay(string text, float width = float.PositiveInfinity, TextDirection direction = TextDirection.Auto)
    {
        var source = new StringTextSource();
        source.SetText(text);
        var layout = new TextLayout(source);
        layout.Layout(s_text, new TextLayoutParams
        {
            Direction = direction,
            DefaultFont = s_text.ResolveFont(default),
            DefaultSize = 16,
            Lines = new LineOptions
            {
                MaxWidth = width,
                Wrapping = float.IsFinite(width) ? TextWrapping.Wrap : TextWrapping.NoWrap,
                Breaker = UnicodeTextBreaker.Instance,
                LineHeight = float.NaN,
                TabWidth = float.NaN,
            },
        });
        layout.AlignWidth = float.IsFinite(width) ? width : layout.Width;
        return layout;
    }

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
    public void HebrewInLatinIsPlacedBetweenTheWords()
    {
        TextLayout layout = Lay("one " + Hebrew + " two");
        ParagraphLayout p = layout.Paragraph(0);
        ReadOnlySpan<VisualRun> runs = p.RunsOf(p.LineAt(0));
        Assert.AreEqual(3, runs.Length);
        Assert.IsTrue(runs[1].IsRightToLeft);
        Assert.IsGreaterThan(runs[0].X, runs[1].X);
        Assert.IsGreaterThan(runs[1].X, runs[2].X);

        // The caret before the first Hebrew letter is at the right end of the Hebrew run.
        Rect caret = layout.CaretRect(4, false);
        Assert.AreEqual(runs[1].X + runs[1].Width, caret.X, 0.5f);
    }

    [TestMethod]
    public void FontMetricsArePositiveAndPlaceTheUnderlineBelowTheBaseline()
    {
        FontMetrics metrics = s_text.GetFontMetrics(s_text.ResolveFont(default), 16);
        Assert.IsGreaterThan(10, metrics.Ascent);
        Assert.IsGreaterThan(2, metrics.Descent);
        Assert.IsGreaterThan(0, metrics.UnderlineOffset);
        Assert.IsGreaterThan(0, metrics.StrikethroughOffset);
        Assert.IsGreaterThan(0, metrics.UnderlineThickness);
    }
}
