using Fuju.Linux.Typography;
using Fuju.Tests.TestFonts;
using Fuju.Typography;

namespace Fuju.Linux.Tests.Typography;

/// <summary>Fonts an application loads, their features and axes, the generic families and the language of text, on the Linux text system (<see cref="AppFontChecks"/>).</summary>
[TestClass]
public sealed class AppFontTests
{
    [TestMethod]
    public void LoadedFacesResolveByNameWeightAndSlant()
    {
        using var text = new LinuxTextSystem();
        AppFontChecks.LoadedFacesResolveByNameWeightAndSlant(text);
    }

    [TestMethod]
    public void FeaturesChooseTheFontsGlyphs()
    {
        using var text = new LinuxTextSystem();
        AppFontChecks.FeaturesChooseTheFontsGlyphs(text);
    }

    [TestMethod]
    public void AxesAndTheOpticalSizeVaryTheFace()
    {
        using var text = new LinuxTextSystem();
        AppFontChecks.AxesAndTheOpticalSizeVaryTheFace(text);
    }

    [TestMethod]
    public void StyleNamesNameFaces()
    {
        using var text = new LinuxTextSystem();
        AppFontChecks.StyleNamesNameFaces(text, text.FamilyOf(text.ResolveFont(default)));
    }

    [TestMethod]
    public void GlyphOutlinesAreTheFacesInLogicalPixels()
    {
        using var text = new LinuxTextSystem();
        AppFontChecks.GlyphOutlinesAreTheFacesInLogicalPixels(text);
    }

    [TestMethod]
    public void GenericFamiliesNameFacesOfTheirKind()
    {
        using var text = new LinuxTextSystem();
        AppFontChecks.GenericFamiliesNameFacesOfTheirKind(text);
    }

    [TestMethod]
    public void TheLanguageNamesTheFaceForHan()
    {
        using var text = new LinuxTextSystem();
        FontId system = text.ResolveFont(new FontDescriptor(null, 400));
        string japanese = text.FamilyOf(AppFontChecks.Faces(text, system, "直", "ja")[0]);
        string chinese = text.FamilyOf(AppFontChecks.Faces(text, system, "直", "zh-Hans")[0]);
        StringAssert.Contains(japanese, "JP", "Japanese: " + japanese);
        StringAssert.Contains(chinese, "SC", "Simplified Chinese: " + chinese);
    }
}
