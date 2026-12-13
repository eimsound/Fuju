using Fuju.Apple.Typography;
using Fuju.Tests.TestFonts;
using Fuju.Typography;

namespace Fuju.Apple.Tests.Typography;

/// <summary>Fonts an application loads, their features and axes, the generic families and the language of text, on Core Text (<see cref="AppFontChecks"/>).</summary>
[TestClass]
public sealed class AppFontTests
{
    [TestMethod]
    public void LoadedFacesResolveByNameWeightAndSlant()
    {
        using var text = new CoreTextSystem();
        AppFontChecks.LoadedFacesResolveByNameWeightAndSlant(text);
    }

    [TestMethod]
    public void FeaturesChooseTheFontsGlyphs()
    {
        using var text = new CoreTextSystem();
        AppFontChecks.FeaturesChooseTheFontsGlyphs(text);
    }

    [TestMethod]
    public void AxesAndTheOpticalSizeVaryTheFace()
    {
        using var text = new CoreTextSystem();
        AppFontChecks.AxesAndTheOpticalSizeVaryTheFace(text);
    }

    [TestMethod]
    public void StyleNamesNameFaces()
    {
        using var text = new CoreTextSystem();
        AppFontChecks.StyleNamesNameFaces(text, "Helvetica");
    }

    [TestMethod]
    public void GlyphOutlinesAreTheFacesInLogicalPixels()
    {
        using var text = new CoreTextSystem();
        AppFontChecks.GlyphOutlinesAreTheFacesInLogicalPixels(text);
    }

    [TestMethod]
    public void GenericFamiliesNameFacesOfTheirKind()
    {
        using var text = new CoreTextSystem();
        AppFontChecks.GenericFamiliesNameFacesOfTheirKind(text);
    }

    [TestMethod]
    public void HanIdeographsFollowTheLanguage()
    {
        using var text = new CoreTextSystem();
        AppFontChecks.HanIdeographsFollowTheLanguage(text, text.ResolveFont(new FontDescriptor(null, 400)));
    }
}
