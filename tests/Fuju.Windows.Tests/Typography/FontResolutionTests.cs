using Fuju.Typography;
using Fuju.Windows.Typography;
using Fuju.Windows.Interop;
using Fuju.Windows.Typography.Interop;

namespace Fuju.Windows.Tests.Typography;

[TestClass]
public sealed unsafe class FontResolutionTests
{
    [TestMethod]
    public void DefaultDescriptorResolvesToTheSystemMessageFont()
    {
        using var text = new DirectWriteTextSystem();
        FontId id = text.ResolveFont(new FontDescriptor());

        Assert.AreEqual(default, id, "The regular system font is face 0, so default(FontId) is usable.");
        Assert.AreEqual(0, text.GetSimulations(id));

        // The family is the one the system reports for message boxes (lfMessageFont), not a hard-coded name.
        NONCLIENTMETRICSW metrics = default;
        metrics.Size = (uint)sizeof(NONCLIENTMETRICSW);
        Assert.AreNotEqual(0, User32.SystemParametersInfoW(DW.SPI_GETNONCLIENTMETRICS, metrics.Size, &metrics, 0));
        string messageFont = new(metrics.MessageFont.FaceName);
        Assert.AreEqual(messageFont, text.SystemFamilyName);
        TextTestSupport.AppendMeasurement($"system interface font: lfMessageFont \"{messageFont}\", face {text.GetPostScriptName(id)}");
    }

    [TestMethod]
    public void SameDescriptorReturnsSameId()
    {
        using var text = new DirectWriteTextSystem();
        FontId a = text.ResolveFont(new FontDescriptor("Segoe UI", 700));
        FontId b = text.ResolveFont(new FontDescriptor(new string("Segoe UI".AsSpan()), 700));
        FontId c = text.ResolveFont(new FontDescriptor("Segoe UI", 700));

        Assert.AreEqual(a, b);
        Assert.AreEqual(a, c);
        Assert.IsTrue(a.Value < text.FontCount, "Ids index the text system's font table.");
    }

    /// <summary><c>new FontDescriptor()</c> on a struct is <c>default</c>: its weight is 0, not the declared 400. It must still mean regular.</summary>
    [TestMethod]
    public void DefaultStructDescriptorMeansRegular()
    {
        using var text = new DirectWriteTextSystem();
        Assert.AreEqual(0, default(FontDescriptor).Weight);
        Assert.AreEqual(text.ResolveFont(new FontDescriptor(null, 400)), text.ResolveFont(default(FontDescriptor)));
        Assert.AreEqual(text.ResolveFont(new FontDescriptor("Consolas", 400)), text.ResolveFont(new FontDescriptor("Consolas", 0)));
    }

    [TestMethod]
    public void NullAndEmptyFamilyMeanTheSystemFont()
    {
        using var text = new DirectWriteTextSystem();
        Assert.AreEqual(text.ResolveFont(new FontDescriptor(null)), text.ResolveFont(new FontDescriptor("")));
    }

    [TestMethod]
    public void UnknownFamilyFallsBackToTheSystemFont()
    {
        using var text = new DirectWriteTextSystem();
        FontId system = text.ResolveFont(new FontDescriptor());
        FontId systemBold = text.ResolveFont(new FontDescriptor(null, 700));

        Assert.AreEqual(system, text.ResolveFont(new FontDescriptor("No Such Family Fuju")));
        Assert.AreEqual(systemBold, text.ResolveFont(new FontDescriptor("No Such Family Fuju", 700)), "The weight is kept on fallback.");
    }

    [TestMethod]
    public void BoldAndItalicResolveToDifferentSystemFaces()
    {
        using var text = new DirectWriteTextSystem();
        FontId regular = text.ResolveFont(new FontDescriptor());
        FontId bold = text.ResolveFont(new FontDescriptor(null, 700));
        FontId italic = text.ResolveFont(new FontDescriptor(null, 400, Italic: true));
        FontId boldItalic = text.ResolveFont(new FontDescriptor(null, 700, Italic: true));

        Assert.AreEqual(4, new HashSet<FontId> { regular, bold, italic, boldItalic }.Count);
        StringAssert.Contains(text.GetPostScriptName(bold), "Bold");
        Assert.IsTrue(IsItalic(text, italic), $"{text.GetPostScriptName(italic)} is not italic");
        Assert.IsTrue(IsItalic(text, boldItalic), $"{text.GetPostScriptName(boldItalic)} is not italic");
        StringAssert.Contains(text.GetPostScriptName(boldItalic), "Bold");
    }

    [TestMethod]
    public void NamedFamilyHonoursWeightAndItalic()
    {
        using var text = new DirectWriteTextSystem();
        Assert.AreEqual("SegoeUI", text.GetPostScriptName(text.ResolveFont(new FontDescriptor("Segoe UI"))));
        Assert.AreEqual("SegoeUI-Bold", text.GetPostScriptName(text.ResolveFont(new FontDescriptor("Segoe UI", 700))));
        Assert.AreEqual("SegoeUI-Italic", text.GetPostScriptName(text.ResolveFont(new FontDescriptor("Segoe UI", 400, true))));
        Assert.AreEqual("SegoeUI-BoldItalic", text.GetPostScriptName(text.ResolveFont(new FontDescriptor("Segoe UI", 700, true))));
        Assert.AreEqual("SegoeUI-Light", text.GetPostScriptName(text.ResolveFont(new FontDescriptor("Segoe UI", 300))));
        Assert.AreEqual("SegoeUI-Semibold", text.GetPostScriptName(text.ResolveFont(new FontDescriptor("Segoe UI", 600))));
        Assert.AreEqual("Consolas", text.GetPostScriptName(text.ResolveFont(new FontDescriptor("Consolas"))));
        Assert.AreEqual(0, text.GetSimulations(text.ResolveFont(new FontDescriptor("Segoe UI", 700, true))), "A real face exists, so nothing is synthesised.");
    }

    /// <summary>Family names match case-insensitively, as everywhere on Windows.</summary>
    [TestMethod]
    public void FamilyNamesMatchCaseInsensitively()
    {
        using var text = new DirectWriteTextSystem();
        Assert.AreEqual(text.ResolveFont(new FontDescriptor("Segoe UI")), text.ResolveFont(new FontDescriptor("segoe ui")));
    }

    /// <summary>Where a family has no italic, DirectWrite synthesises an oblique, as GDI and every DirectWrite application do.</summary>
    [TestMethod]
    public void MissingItalicIsSynthesised()
    {
        using var text = new DirectWriteTextSystem();
        FontId regular = text.ResolveFont(new FontDescriptor("Microsoft YaHei UI"));
        FontId italic = text.ResolveFont(new FontDescriptor("Microsoft YaHei UI", 400, true));

        Assert.AreNotEqual(regular, italic);
        Assert.AreEqual(text.GetPostScriptName(regular), text.GetPostScriptName(italic), "The same font file...");
        Assert.AreEqual(DW.DWRITE_FONT_SIMULATIONS_OBLIQUE, text.GetSimulations(italic), "...with an oblique simulation.");
    }

    [TestMethod]
    public void HeavierWeightsShapeWider()
    {
        using var text = new DirectWriteTextSystem();
        float previous = 0;
        foreach (int weight in (int[])[300, 350, 400, 600, 700, 900])
        {
            float width = text.ShapeLine("Hello, World", text.ResolveFont(new FontDescriptor("Segoe UI", weight)), 24).Width;
            Assert.IsTrue(width > previous, $"Weight {weight} should be wider than the previous weight ({width} <= {previous}).");
            previous = width;
        }
    }

    [TestMethod]
    public void DescriptorsSelectingTheSameFaceShareAnId()
    {
        using var text = new DirectWriteTextSystem();
        int before = text.FontCount;
        FontId a = text.ResolveFont(new FontDescriptor("Unknown A"));
        FontId b = text.ResolveFont(new FontDescriptor("Unknown B"));

        Assert.AreEqual(a, b);
        Assert.AreEqual(before, text.FontCount);

        // Weights that select the same face of a family share it too.
        Assert.AreEqual(text.ResolveFont(new FontDescriptor("Consolas", 400)), text.ResolveFont(new FontDescriptor("Consolas", 450)));
    }

    [TestMethod]
    public void WeightsAreNormalised()
    {
        Assert.AreEqual(400, FontTable.Normalize(new FontDescriptor("x", 0)).Weight);
        Assert.AreEqual(400, FontTable.Normalize(new FontDescriptor("x", -5)).Weight);
        Assert.AreEqual(999, FontTable.Normalize(new FontDescriptor("x", 5000)).Weight);
        Assert.IsNull(FontTable.Normalize(new FontDescriptor("")).Family);
    }

    /// <summary>
    /// The shaped width agrees with DirectWrite's own measurement of the same layout, which checks that the run
    /// collection loses nothing and that the requested face is the one the layout used.
    /// </summary>
    [TestMethod]
    public void ShapedWidthMatchesTheLayoutsOwnMetrics()
    {
        using var text = new DirectWriteTextSystem();
        foreach (float size in (float[])[9, 13, 24, 40])
        {
            const string str = "Hello, World! Typography ";
            ShapedLine line = text.ShapeLine(str, default, size);
            Assert.AreEqual(LayoutWidth(text, str, size), line.Width, 1e-3, $"size {size}");
            foreach (ShapedGlyph g in line.Glyphs)
            {
                Assert.AreEqual(default, g.Font, "Latin text in the system font needs no fallback.");
            }
        }
    }

    internal static bool IsItalic(DirectWriteTextSystem text, FontId font) =>
        (text.GetSimulations(font) & DW.DWRITE_FONT_SIMULATIONS_OBLIQUE) != 0 || text.GetFontFace(font)->GetStyle() != DW.DWRITE_FONT_STYLE_NORMAL;

    /// <summary><c>widthIncludingTrailingWhitespace</c> of a plain layout of the text in the system font.</summary>
    private static float LayoutWidth(DirectWriteTextSystem text, string str, float size)
    {
        DWriteFactory* factory;
        Guid iid = Iids.IDWriteFactory8;
        Com.Check(DWrite.DWriteCreateFactory(DW.DWRITE_FACTORY_TYPE_SHARED, &iid, (void**)&factory), "DWriteCreateFactory");
        IDWriteTextFormat* format;
        IDWriteTextLayout* layout;
        fixed (char* family = text.SystemFamilyName)
        fixed (char* locale = "en-us")
        fixed (char* p = str)
        {
            Com.Check(factory->CreateTextFormat(family, null, 400, 0, 5, size, locale, &format), "CreateTextFormat");
            Com.Check(format->SetWordWrapping(DW.DWRITE_WORD_WRAPPING_NO_WRAP), "SetWordWrapping");
            Com.Check(factory->CreateTextLayout(p, (uint)str.Length, format, 0, 0, &layout), "CreateTextLayout");
        }

        DWRITE_TEXT_METRICS metrics;
        Com.Check(layout->GetMetrics(&metrics), "GetMetrics");
        Com.Release(layout);
        Com.Release(format);
        Com.Release(factory);
        return metrics.WidthIncludingTrailingWhitespace;
    }
}
