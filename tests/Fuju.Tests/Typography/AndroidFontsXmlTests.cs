using Fuju.Android.Typography;

namespace Fuju.Tests.Typography;

[TestClass]
public sealed class AndroidFontsXmlTests
{
    private static AndroidFontsXml Parse(string xml, params string[] existingFiles)
    {
        var existing = new HashSet<string>(existingFiles, StringComparer.Ordinal);
        var catalog = new AndroidFontsXml(existing.Contains, ["/system/fonts", "/product/fonts"]);
        catalog.ParseXml(xml);
        return catalog;
    }

    [TestMethod]
    public void ParsesLegacyFontsXmlWithAliasesAndWeights()
    {
        const string xml = """
            <?xml version="1.0" encoding="utf-8"?>
            <!-- AOSP fonts.xml sample -->
            <familyset version="23">
                <family name="sans-serif">
                    <font weight="300" style="normal">Roboto-Light.ttf</font>
                    <font weight="400" style="normal">Roboto-Regular.ttf</font>
                    <font weight="400" style="italic">Roboto-Italic.ttf</font>
                    <font weight="700" style="normal">Roboto-Bold.ttf</font>
                    <font weight="400" style="normal" fallbackFor="serif">RobotoFallback.ttf</font>
                </family>
                <alias name="sans-serif-light" to="sans-serif" weight="300" />
                <alias name="roboto-flex" to="sans-serif" />
                <family name="serif">
                    <font weight="400" style="normal">NotoSerif-Regular.ttf</font>
                </family>
                <family lang="ja">
                    <font weight="400" style="normal" index="2">NotoSansCJK-Regular.ttc</font>
                </family>
                <family lang="und-Zsye">
                    <font weight="400" style="normal">NotoColorEmoji.ttf</font>
                </family>
            </familyset>
            """;

        AndroidFontsXml catalog = Parse(
            xml,
            "/system/fonts/Roboto-Light.ttf",
            "/system/fonts/Roboto-Regular.ttf",
            "/system/fonts/Roboto-Italic.ttf",
            "/system/fonts/Roboto-Bold.ttf",
            "/system/fonts/NotoSerif-Regular.ttf",
            "/product/fonts/NotoSansCJK-Regular.ttc",
            "/system/fonts/NotoColorEmoji.ttf");

        Assert.AreEqual(4, catalog.FamilyCount);

        Assert.IsTrue(catalog.Match(null, 400, false, out AndroidFontsXml.FontEntry defaultMatch));
        Assert.AreEqual("/system/fonts/Roboto-Regular.ttf", defaultMatch.Path);

        Assert.IsTrue(catalog.Match("sans-serif-light", 400, false, out AndroidFontsXml.FontEntry lightAlias));
        Assert.AreEqual("/system/fonts/Roboto-Light.ttf", lightAlias.Path);
        Assert.AreEqual(300, lightAlias.Weight);

        Assert.IsTrue(catalog.Match("roboto-flex", 700, false, out AndroidFontsXml.FontEntry boldAlias));
        Assert.AreEqual("/system/fonts/Roboto-Bold.ttf", boldAlias.Path);

        Assert.IsTrue(catalog.Match("sans-serif", 400, true, out AndroidFontsXml.FontEntry italicMatch));
        Assert.AreEqual("/system/fonts/Roboto-Italic.ttf", italicMatch.Path);
        Assert.IsTrue(italicMatch.Italic);

        Assert.IsFalse(catalog.Match("does-not-exist", 400, false, out _));

        // Colour emoji precedes script fallback when colour = true; for text presentation it trails other fallbacks.
        List<AndroidFontsXml.FontEntry> chainColor = catalog.BuildFallbackChain("sans-serif", 400, false, "ja", colour: true);
        CollectionAssert.AreEqual(
            new[]
            {
                "/system/fonts/Roboto-Regular.ttf",
                "/system/fonts/NotoColorEmoji.ttf",
                "/product/fonts/NotoSansCJK-Regular.ttc",
                "/system/fonts/NotoSerif-Regular.ttf",
            },
            chainColor.ConvertAll(static e => e.Path));
        Assert.AreEqual(2, chainColor[2].Index);

        List<AndroidFontsXml.FontEntry> chainText = catalog.BuildFallbackChain("sans-serif", 400, false, "ja", colour: false);
        CollectionAssert.AreEqual(
            new[]
            {
                "/system/fonts/Roboto-Regular.ttf",
                "/product/fonts/NotoSansCJK-Regular.ttc",
                "/system/fonts/NotoSerif-Regular.ttf",
                "/system/fonts/NotoColorEmoji.ttf",
            },
            chainText.ConvertAll(static e => e.Path));
    }

    [TestMethod]
    public void ParsesFontFallbackXmlVariableAxesAndFiltersMissingFiles()
    {
        const string xml = """
            <familyset>
                <family name="sans-serif">
                    <font weight="400" style="normal">
                        RobotoFlex.ttf
                        <axis tag="wght" stylevalue="400" />
                    </font>
                    <font weight="700" style="normal">
                        MissingBold.ttf
                    </font>
                </family>
                <family lang="zh-Hans">
                    <font weight="400" style="normal">NotoSansSC.otf</font>
                </family>
                <family lang="zh-Hant,zh-Bopo">
                    <font weight="400" style="normal">NotoSansTC.otf</font>
                </family>
            </familyset>
            """;

        AndroidFontsXml catalog = Parse(
            xml,
            "/system/fonts/RobotoFlex.ttf",
            "/system/fonts/NotoSansSC.otf",
            "/system/fonts/NotoSansTC.otf");

        Assert.IsTrue(catalog.Match("sans-serif", 700, false, out AndroidFontsXml.FontEntry match));
        Assert.AreEqual("/system/fonts/RobotoFlex.ttf", match.Path);

        List<AndroidFontsXml.FontEntry> chain = catalog.BuildFallbackChain("sans-serif", 400, false, "zh-CN", colour: false);
        CollectionAssert.AreEqual(
            new[]
            {
                "/system/fonts/RobotoFlex.ttf",
                "/system/fonts/NotoSansSC.otf",
                "/system/fonts/NotoSansTC.otf",
            },
            chain.ConvertAll(static e => e.Path));
    }

    [TestMethod]
    public void EmptyOrMissingCatalogDoesNotCrash()
    {
        AndroidFontsXml catalog = Parse("<familyset><family><font>None.ttf</font></family></familyset>");
        Assert.IsFalse(catalog.Match(null, 400, false, out _));
        Assert.AreEqual(0, catalog.BuildFallbackChain("sans-serif", 400, false, null, colour: true).Count);
    }
}
