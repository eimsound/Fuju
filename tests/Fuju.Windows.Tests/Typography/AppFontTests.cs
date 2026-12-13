using Fuju.Tests.TestFonts;
using Fuju.Windows.Typography;

namespace Fuju.Windows.Tests.Typography;

/// <summary>Fonts an application loads, their features and axes and the generic families on DirectWrite (<see cref="AppFontChecks"/>).</summary>
[TestClass]
public sealed class AppFontTests
{
    [TestMethod]
    public void LoadedFacesResolveByNameWeightAndSlant()
    {
        using var text = new DirectWriteTextSystem();
        AppFontChecks.LoadedFacesResolveByNameWeightAndSlant(text);
    }

    [TestMethod]
    public void FeaturesChooseTheFontsGlyphs()
    {
        using var text = new DirectWriteTextSystem();
        AppFontChecks.FeaturesChooseTheFontsGlyphs(text);
    }

    [TestMethod]
    public void AxesAndTheOpticalSizeVaryTheFace()
    {
        using var text = new DirectWriteTextSystem();
        AppFontChecks.AxesAndTheOpticalSizeVaryTheFace(text);
    }

    [TestMethod]
    public void StyleNamesNameFaces()
    {
        using var text = new DirectWriteTextSystem();
        AppFontChecks.StyleNamesNameFaces(text, text.SystemFamilyName);
    }

    [TestMethod]
    public void GlyphOutlinesAreTheFacesInLogicalPixels()
    {
        using var text = new DirectWriteTextSystem();
        AppFontChecks.GlyphOutlinesAreTheFacesInLogicalPixels(text);
    }

    [TestMethod]
    public void GenericFamiliesNameFacesOfTheirKind()
    {
        using var text = new DirectWriteTextSystem();
        AppFontChecks.GenericFamiliesNameFacesOfTheirKind(text);
    }
}
