using Fuju.Apple.Typography;
using Fuju.Apple.Typography.Interop;
using Fuju.Typography;

namespace Fuju.Apple.Tests.Typography;

[TestClass]
public sealed unsafe class FontResolutionTests
{
    [TestMethod]
    public void DefaultDescriptorResolvesToTheSystemFont()
    {
        using var text = new CoreTextSystem();
        FontId id = text.ResolveFont(new FontDescriptor());

        Assert.AreEqual(default, id, "The regular system font is face 0, so default(FontId) is usable.");
        StringAssert.StartsWith(text.GetPostScriptName(id), ".SFNS");
    }

    [TestMethod]
    public void SameDescriptorReturnsSameId()
    {
        using var text = new CoreTextSystem();
        FontId a = text.ResolveFont(new FontDescriptor("Helvetica Neue", 700));
        FontId b = text.ResolveFont(new FontDescriptor(new string("Helvetica Neue".AsSpan()), 700));
        FontId c = text.ResolveFont(new FontDescriptor("Helvetica Neue", 700));

        Assert.AreEqual(a, b);
        Assert.AreEqual(a, c);
        Assert.IsTrue(a.Value < text.FontCount, "Ids index the text system's font table.");
    }

    /// <summary>
    /// <c>new FontDescriptor()</c> on a record struct is <c>default</c>: its weight is 0, not the declared 400.
    /// It must still mean the regular system font.
    /// </summary>
    [TestMethod]
    public void DefaultStructDescriptorMeansRegular()
    {
        using var text = new CoreTextSystem();
        Assert.AreEqual(0, default(FontDescriptor).Weight);
        Assert.AreEqual(text.ResolveFont(new FontDescriptor(null, 400)), text.ResolveFont(default(FontDescriptor)));
        Assert.AreEqual(text.ResolveFont(new FontDescriptor("Menlo", 400)), text.ResolveFont(new FontDescriptor("Menlo", 0)));
    }

    [TestMethod]
    public void NullAndEmptyFamilyMeanTheSystemFont()
    {
        using var text = new CoreTextSystem();
        Assert.AreEqual(text.ResolveFont(new FontDescriptor(null)), text.ResolveFont(new FontDescriptor("")));
    }

    [TestMethod]
    public void UnknownFamilyFallsBackToTheSystemFont()
    {
        using var text = new CoreTextSystem();
        FontId system = text.ResolveFont(new FontDescriptor());
        FontId systemBold = text.ResolveFont(new FontDescriptor(null, 700));

        Assert.AreEqual(system, text.ResolveFont(new FontDescriptor("No Such Family Fuju")));
        Assert.AreEqual(systemBold, text.ResolveFont(new FontDescriptor("No Such Family Fuju", 700)), "The weight is kept on fallback.");
    }

    [TestMethod]
    public void BoldAndItalicResolveToDifferentSystemFaces()
    {
        using var text = new CoreTextSystem();
        FontId regular = text.ResolveFont(new FontDescriptor());
        FontId bold = text.ResolveFont(new FontDescriptor(null, 700));
        FontId italic = text.ResolveFont(new FontDescriptor(null, 400, Italic: true));
        FontId boldItalic = text.ResolveFont(new FontDescriptor(null, 700, Italic: true));

        Assert.AreEqual(4, new HashSet<FontId> { regular, bold, italic, boldItalic }.Count);
        StringAssert.Contains(text.GetPostScriptName(bold), "Bold");
        StringAssert.Contains(text.GetPostScriptName(italic), "Italic");
        StringAssert.Contains(text.GetPostScriptName(boldItalic), "BoldItalic");
    }

    [TestMethod]
    public void NamedFamilyHonoursWeightAndItalic()
    {
        using var text = new CoreTextSystem();
        Assert.AreEqual("HelveticaNeue", text.GetPostScriptName(text.ResolveFont(new FontDescriptor("Helvetica Neue"))));
        Assert.AreEqual("HelveticaNeue-Bold", text.GetPostScriptName(text.ResolveFont(new FontDescriptor("Helvetica Neue", 700))));
        Assert.AreEqual("HelveticaNeue-Italic", text.GetPostScriptName(text.ResolveFont(new FontDescriptor("Helvetica Neue", 400, true))));
        Assert.AreEqual("Menlo-Regular", text.GetPostScriptName(text.ResolveFont(new FontDescriptor("Menlo"))));
    }

    [TestMethod]
    public void HeavierWeightsShapeWider()
    {
        using var text = new CoreTextSystem();
        float previous = 0;
        foreach (int weight in (int[])[100, 300, 400, 500, 700, 900])
        {
            float width = text.ShapeLine("Hello, World", text.ResolveFont(new FontDescriptor(null, weight)), 24).Width;
            Assert.IsTrue(width > previous, $"Weight {weight} should be wider than the previous weight ({width} <= {previous}).");
            previous = width;
        }
    }

    [TestMethod]
    public void DescriptorsSelectingTheSameFaceShareAnId()
    {
        using var text = new CoreTextSystem();
        int before = text.FontCount;
        FontId a = text.ResolveFont(new FontDescriptor("Unknown A"));
        FontId b = text.ResolveFont(new FontDescriptor("Unknown B"));

        Assert.AreEqual(a, b);
        Assert.AreEqual(before, text.FontCount);
    }

    [TestMethod]
    public void WeightTraitMapsNamedWeights()
    {
        Assert.AreEqual(0.0, FontTable.WeightTrait(400));
        Assert.AreEqual(0.4, FontTable.WeightTrait(700));
        Assert.AreEqual(-0.8, FontTable.WeightTrait(1));
        Assert.AreEqual(0.62, FontTable.WeightTrait(5000));
        Assert.AreEqual(0.35, FontTable.WeightTrait(650), 1e-12);
    }

    /// <summary>
    /// The system font is stored at one size and recreated at others. This checks that the recreated font
    /// shapes exactly like the interface font Core Text creates directly at that size (optical size, tracking).
    /// </summary>
    [TestMethod]
    public void ResizedSystemFontMatchesNativeInterfaceFont()
    {
        using var text = new CoreTextSystem();
        foreach (float size in (float[])[9, 13, 24, 40])
        {
            void* native = CoreText.CTFontCreateUIFontForLanguage(CoreText.kCTFontUIFontSystem, size, null);
            void* key = DataSymbols.kCTFontAttributeName;
            void* attributes = CF.CFDictionaryCreate(null, &key, &native, 1, DataSymbols.kCFTypeDictionaryKeyCallBacks, DataSymbols.kCFTypeDictionaryValueCallBacks);
            void* str = CF.CreateString("Hello, World! Typography");
            void* attributed = CF.CFAttributedStringCreate(null, str, attributes);
            void* line = CoreText.CTLineCreateWithAttributedString(attributed);
            double nativeWidth = CoreText.CTLineGetTypographicBounds(line, null, null, null);
            CF.Release(line);
            CF.Release(attributed);
            CF.Release(str);
            CF.Release(attributes);
            CF.Release(native);

            float width = text.ShapeLine("Hello, World! Typography", default, size).Width;
            Assert.AreEqual(nativeWidth, width, 1e-3, $"size {size}");
        }
    }
}
