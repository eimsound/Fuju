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
    public void ASyntheticBoldIsTheOutlineItselfMadeHeavier()
    {
        // A family with a regular face only, asked for bold: the face's box, 50 to 450 units across and 0 to 700 up of
        // a 1000-unit em, grows by a 24th of an em to the right and upwards, as one contour that a stroke follows.
        using var text = new LinuxTextSystem();
        string family = AppFontChecks.NewFamily();
        text.AddFont(TestFontBuilder.Face(family, 400, false, advance: 500));
        FontId bold = text.ResolveFont(new FontDescriptor(family, 700));
        Assert.IsTrue(text.Describe(bold).SyntheticBold);
        var buffer = new GlyphBuffer();
        text.ShapeRun("A", new ShapingRun(0, 1, bold, 20, 0), buffer);
        var path = new PathBuilder();
        Assert.IsTrue(text.AppendGlyphOutline(bold, buffer.Glyphs[0].Glyph, 20, path, System.Numerics.Matrix3x2.Identity));
        VectorPath outline = path.ToPath();
        const float unit = 20f / TestFontBuilder.UnitsPerEm, heavier = 20f / 24;
        Assert.AreEqual(50 * unit, outline.Bounds.X, 0.01f, "left");
        Assert.AreEqual((400 * unit) + heavier, outline.Bounds.Width, 0.01f, "width");
        Assert.AreEqual(0, outline.Bounds.Bottom, 0.01f, "the baseline");
        Assert.AreEqual((700 * unit) + heavier, outline.Bounds.Height, 0.01f, "height");
        int contours = 0;
        foreach (byte command in outline.Commands)
            contours += command == (byte)Fuju.Typography.Rasterization.OutlineVerb.MoveTo ? 1 : 0;
        Assert.AreEqual(1, contours, "one contour, not the outline twice");

        // The mask is that outline filled: as wide as it, to the pixel.
        GlyphBitmap mask = text.RasterizeGlyph(bold, buffer.Glyphs[0].Glyph, 20, 1, 0, 0, 0);
        Assert.AreEqual(MathF.Ceiling((450 * unit) + heavier) - MathF.Floor(50 * unit), mask.Width, 1f);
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
