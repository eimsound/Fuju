using Fuju.HarfRust;
using Fuju.Typography;
using Fuju.Web.Typography;

namespace Fuju.Web.Tests.Typography;

[TestClass]
public sealed class WebFontCatalogTests
{
    [TestMethod]
    public void MatchesRegisteredFacesByWeightItalicAndCssGenericFamilies()
    {
        using var catalog = new WebFontCatalog();
        Assert.IsFalse(catalog.Match("Roboto", 400, italic: false, out _));

        catalog.AddFaceForTest(new FontFaceInfo(0, "Roboto", "Roboto", 400, Italic: false, IsVariable: false), "mem://roboto-reg.ttf");
        catalog.AddFaceForTest(new FontFaceInfo(0, "Roboto", "Roboto", 700, Italic: false, IsVariable: false), "mem://roboto-bold.ttf");
        catalog.AddFaceForTest(new FontFaceInfo(0, "Roboto", "Roboto", 400, Italic: true, IsVariable: false), "mem://roboto-italic.ttf");
        catalog.AddFaceForTest(new FontFaceInfo(0, "Georgia", "Georgia", 400, Italic: false, IsVariable: false), "mem://georgia.ttf");
        catalog.AddFaceForTest(new FontFaceInfo(0, "JetBrains Mono", "JetBrains Mono", 400, Italic: false, IsVariable: false), "mem://jbmono.ttf", isMonospace: true);
        catalog.AddFaceForTest(new FontFaceInfo(0, "Emoji", "Emoji", 400, Italic: false, IsVariable: false), "mem://emoji.ttf", hasColourGlyphs: true);

        Assert.IsTrue(catalog.Match("Roboto", 700, italic: false, out FaceMatch bold));
        Assert.AreEqual("mem://roboto-bold.ttf", bold.Path);
        Assert.AreEqual(700, bold.Weight);

        Assert.IsTrue(catalog.Match("Roboto", 400, italic: true, out FaceMatch italic));
        Assert.AreEqual("mem://roboto-italic.ttf", italic.Path);
        Assert.IsTrue(italic.Italic);

        Assert.IsTrue(catalog.Match("sans-serif", 400, italic: false, out FaceMatch sans));
        Assert.AreEqual("Roboto", sans.Family);

        Assert.IsTrue(catalog.Match("system-ui", 400, italic: false, out FaceMatch sys));
        Assert.AreEqual("Roboto", sys.Family);

        Assert.IsTrue(catalog.Match("serif", 400, italic: false, out FaceMatch serif));
        Assert.AreEqual("Georgia", serif.Family);

        Assert.IsTrue(catalog.Match("monospace", 400, italic: false, out FaceMatch mono));
        Assert.AreEqual("JetBrains Mono", mono.Family);

        Assert.IsTrue(catalog.Match("emoji", 400, italic: false, out FaceMatch emoji));
        Assert.AreEqual("Emoji", emoji.Family);

        // Unknown named font returns false so HarfRustTextSystem knows it is absent; null resolves to the default face.
        Assert.IsFalse(catalog.Match("MissingFontFamily", 400, italic: false, out _));
        Assert.IsTrue(catalog.Match(null, 400, italic: false, out FaceMatch fallback));
        Assert.AreEqual("Roboto", fallback.Family);
    }

    [TestMethod]
    public void SortOrdersMatchedFamilyBeforeFallbacksAndColorLastUnlessRequested()
    {
        using var catalog = new WebFontCatalog();
        catalog.AddFaceForTest(new FontFaceInfo(0, "Inter", "Inter", 400, Italic: false, IsVariable: false), "mem://inter.ttf");
        catalog.AddFaceForTest(new FontFaceInfo(0, "Fira Code", "Fira Code", 400, Italic: false, IsVariable: false), "mem://fira.ttf", isMonospace: true);
        catalog.AddFaceForTest(new FontFaceInfo(0, "Twemoji", "Twemoji", 400, Italic: false, IsVariable: false), "mem://twemoji.ttf", hasColourGlyphs: true);

        IFallbackList normal = catalog.Sort("Inter", 400, italic: false, language: null, colour: false);
        Assert.AreEqual(3, normal.Count);
        Assert.IsTrue(normal.Read(0, out FaceMatch f0));
        Assert.IsTrue(normal.Read(1, out FaceMatch f1));
        Assert.IsTrue(normal.Read(2, out FaceMatch f2));
        Assert.AreEqual("mem://inter.ttf", f0.Path);
        Assert.AreEqual("mem://fira.ttf", f1.Path);
        Assert.AreEqual("mem://twemoji.ttf", f2.Path);

        IFallbackList color = catalog.Sort("Inter", 400, italic: false, language: null, colour: true);
        Assert.IsTrue(color.Read(0, out FaceMatch c0));
        Assert.AreEqual("mem://twemoji.ttf", c0.Path);
    }
}
