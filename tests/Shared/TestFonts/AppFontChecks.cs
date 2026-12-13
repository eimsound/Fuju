using System.Numerics;
using Fuju.Typography;
using Fuju.Typography.Rasterization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fuju.Tests.TestFonts;

/// <summary>
/// The checks of <see cref="ITextSystem.AddFont"/>, <see cref="ShapingRun.Language"/>, <see cref="ShapingRun.Features"/>,
/// <see cref="FontDescriptor.Variations"/> and the generic families that every system's text system must pass, run by
/// each platform's tests against its own text system.
/// </summary>
internal static class AppFontChecks
{
    private const float Size = 20;

    private static int s_unique;

    /// <summary>A family name no system has installed, different on each call.</summary>
    public static string NewFamily() => "Fuju Test Face " + Interlocked.Increment(ref s_unique).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The advance of a run of text in a face, in logical pixels.</summary>
    public static float Width(ITextSystem text, FontId font, string s, string? language = null, FontFeatures? features = null, float size = Size)
    {
        var buffer = new GlyphBuffer();
        text.ShapeRun(s, new ShapingRun(0, s.Length, font, size, 0, language, features), buffer);
        return buffer.RunWidths[0];
    }

    /// <summary>The faces the glyphs of a run came from.</summary>
    public static FontId[] Faces(ITextSystem text, FontId font, string s, string? language)
    {
        var buffer = new GlyphBuffer();
        text.ShapeRun(s, new ShapingRun(0, s.Length, font, Size, 0, language), buffer);
        var faces = new FontId[buffer.Count];
        for (int i = 0; i < faces.Length; i++)
            faces[i] = buffer.Glyphs[i].Font;
        return faces;
    }

    /// <summary>
    /// A family that was missing resolves to the interface font; once its faces are added it resolves to them, by name in
    /// any case, nearest weight and slant.
    /// </summary>
    public static void LoadedFacesResolveByNameWeightAndSlant(ITextSystem text)
    {
        string family = NewFamily();
        FontId system = text.ResolveFont(new FontDescriptor(null, 400));
        Assert.AreEqual(system, text.ResolveFont(new FontDescriptor(family, 400)), "a family not yet loaded is the interface font");

        text.AddFont(TestFontBuilder.Face(family, 400, false, advance: 500));
        text.AddFont(TestFontBuilder.Face(family, 700, false, advance: 700));
        text.AddFont(TestFontBuilder.Face(family, 400, true, advance: 600));

        FontId regular = text.ResolveFont(new FontDescriptor(family, 400));
        Assert.AreNotEqual(system, regular, "the loaded family is found");
        Assert.AreEqual(2 * 0.5f * Size, Width(text, regular, "Ab"), 0.05f, "regular face: advance 500");
        Assert.AreEqual(2 * 0.7f * Size, Width(text, text.ResolveFont(new FontDescriptor(family, 700)), "Ab"), 0.05f, "bold face: advance 700");
        Assert.AreEqual(2 * 0.7f * Size, Width(text, text.ResolveFont(new FontDescriptor(family, 600)), "Ab"), 0.05f, "600 takes the bold face");
        Assert.AreEqual(2 * 0.6f * Size, Width(text, text.ResolveFont(new FontDescriptor(family, 400, true)), "Ab"), 0.05f, "italic face: advance 600");
        Assert.AreEqual(regular, text.ResolveFont(new FontDescriptor(family.ToUpperInvariant(), 400)), "family names ignore case");
    }

    /// <summary>Every face of a collection is added.</summary>
    public static void ACollectionAddsEveryFace(ITextSystem text)
    {
        string a = NewFamily(), b = NewFamily();
        text.AddFont(TestFontBuilder.Collection(new(a, 400, false, 400), new(b, 400, false, 800)));
        Assert.AreEqual(2 * 0.4f * Size, Width(text, text.ResolveFont(new FontDescriptor(a, 400)), "Ab"), 0.05f, "first face");
        Assert.AreEqual(2 * 0.8f * Size, Width(text, text.ResolveFont(new FontDescriptor(b, 400)), "Ab"), 0.05f, "second face");
    }

    /// <summary>Characters the loaded font lacks come from the system's fallback, not from its empty glyph.</summary>
    public static void CharactersTheFontLacksFallBack(ITextSystem text)
    {
        string family = NewFamily();
        text.AddFont(TestFontBuilder.Face(family));
        FontId face = text.ResolveFont(new FontDescriptor(family, 400));
        FontId[] faces = Faces(text, face, "Aé", null);
        Assert.AreEqual(face, faces[0], "A is the font's own");
        Assert.AreNotEqual(face, faces[^1], "é is not in the test font and comes from another face");
    }

    /// <summary>
    /// The run's language decides which face Han ideographs come from: Japanese and Simplified Chinese take different
    /// faces (or faces of different index in one collection), and any tag is accepted.
    /// The text is set in <paramref name="latin"/>, a face without ideographs, so that they come from fallback (a face
    /// that has them, such as the interface font of a Chinese Windows, draws them its own way whatever the language).
    /// </summary>
    public static void HanIdeographsFollowTheLanguage(ITextSystem text, FontId latin)
    {
        FontId system = latin;
        const string han = "直骨"; // 直骨: drawn differently in Japanese and Chinese.
        FontId japanese = Faces(text, system, han, "ja")[0];
        FontId chinese = Faces(text, system, han, "zh-Hans")[0];
        FontId korean = Faces(text, system, han, "ko")[0];
        Assert.AreNotEqual(japanese, chinese, "Japanese and Simplified Chinese ideographs come from different faces");
        Assert.AreNotEqual(japanese, korean, "Japanese and Korean ideographs come from different faces");
        _ = Faces(text, system, han, "x-unknown-tag"); // Any tag is accepted.
    }

    /// <summary>
    /// A run's features choose the font's glyphs: one off by default turned on (<c>ss01</c>), and ligatures and kerning,
    /// on by default, turned off.
    /// </summary>
    public static void FeaturesChooseTheFontsGlyphs(ITextSystem text)
    {
        string family = NewFamily();
        text.AddFont(TestFontBuilder.TypographyFace(family));
        FontId face = text.ResolveFont(new FontDescriptor(family, 400, false, null, OpticalSizing.None));
        const float unit = Size / TestFontBuilder.UnitsPerEm;
        Assert.AreEqual(500 * unit, Width(text, face, "1"), 0.05f, "1 as it is");
        Assert.AreEqual(TestFontBuilder.AlternateOneAdvance * unit, Width(text, face, "1", features: FontFeatures.StylisticSet(1)), 0.05f, "ss01's 1");
        Assert.AreEqual(TestFontBuilder.LigatureAdvance * unit, Width(text, face, "fi"), 0.05f, "the fi ligature, on by default");
        Assert.AreEqual(1000 * unit, Width(text, face, "fi", features: FontFeatures.NoCommonLigatures), 0.05f, "f and i, ligatures off");
        Assert.AreEqual((1000 + TestFontBuilder.KernAV) * unit, Width(text, face, "AV"), 0.05f, "kerned by default");
        Assert.AreEqual(1000 * unit, Width(text, face, "AV", features: FontFeatures.NoKerning), 0.05f, "kerning off");
    }

    /// <summary>
    /// A description's variation axes and optical sizing make faces of their own: a custom axis at its value, the optical
    /// size following the size when automatic, at the axis's default when off, and at the description's own value when
    /// it sets <c>opsz</c>.
    /// </summary>
    public static void AxesAndTheOpticalSizeVaryTheFace(ITextSystem text)
    {
        string family = NewFamily();
        text.AddFont(TestFontBuilder.TypographyFace(family));
        const float unit = Size / TestFontBuilder.UnitsPerEm;
        FontId plain = text.ResolveFont(new FontDescriptor(family, 400, false, null, OpticalSizing.None));
        FontId tested = text.ResolveFont(new FontDescriptor(family, 400, false, FontVariations.Of("TEST", 100), OpticalSizing.None));
        FontId auto = text.ResolveFont(new FontDescriptor(family, 400));
        FontId set = text.ResolveFont(new FontDescriptor(family, 400, false, FontVariations.OpticalSize(TestFontBuilder.MaxOpticalSize)));
        Assert.AreEqual(500 * unit, Width(text, plain, "A"), 0.05f, "the axes' defaults");
        Assert.AreEqual((500 + TestFontBuilder.TestAxisAdvance) * unit, Width(text, tested, "A"), 0.05f, "TEST at 100");

        float Optical(float size) => 500 + (TestFontBuilder.OpticalSizeAdvance * (size - TestFontBuilder.MinOpticalSize)
            / (TestFontBuilder.MaxOpticalSize - TestFontBuilder.MinOpticalSize));
        Assert.AreEqual(Optical(Size) * unit, Width(text, auto, "A"), 0.05f, "opsz follows the size");
        Assert.AreEqual(Optical(40) * 40 / TestFontBuilder.UnitsPerEm, Width(text, auto, "A", size: 40), 0.1f, "and at another size");
        Assert.AreEqual(Optical(TestFontBuilder.MaxOpticalSize) * unit, Width(text, set, "A"), 0.05f, "a set opsz wins over the size");
    }

    /// <summary>
    /// A style name names a face: a face of the family whose own style name it is (one whose words say nothing, so that
    /// only the name can find it), a variable face's named instance, and otherwise the weight its words give. A family
    /// the system lacks is reported missing, and an installed one found, the interface font's own family too, which
    /// resolves to the face a description without a family does.
    /// </summary>
    /// <param name="text">The text system.</param>
    /// <param name="installedFamily">An installed family: the interface font's, where the system names it.</param>
    public static void StyleNamesNameFaces(ITextSystem text, string installedFamily)
    {
        string family = NewFamily();
        text.AddFont(TestFontBuilder.Face(family, 400, false, advance: 500));
        text.AddFont(TestFontBuilder.Face(family, 300, false, advance: 300)); // Its style name is "W300".
        text.AddFont(TestFontBuilder.Face(family, 700, false, advance: 700));
        Assert.IsTrue(text.TryResolveFont(FontDescriptor.FromStyleName(family, "W300"), out FontId light), "the loaded family is found");
        Assert.AreEqual(2 * 0.3f * Size, Width(text, light, "Ab"), 0.05f, "the face named W300, whose words give 400");
        Assert.AreEqual(2 * 0.7f * Size, Width(text, text.ResolveFont(FontDescriptor.FromStyleName(family, "bold")), "Ab"), 0.05f, "Bold, in any case");

        string variable = NewFamily();
        text.AddFont(TestFontBuilder.TypographyFace(variable));
        FontId wide = text.ResolveFont(FontDescriptor.FromStyleName(variable, TestFontBuilder.WideInstanceName) with { OpticalSizing = OpticalSizing.None });
        const float unit = Size / TestFontBuilder.UnitsPerEm;
        Assert.AreEqual((500 + TestFontBuilder.TestAxisAdvance) * unit, Width(text, wide, "A"), 0.05f, "the named instance's axes");

        Assert.IsFalse(text.TryResolveFont(FontDescriptor.FromStyleName(NewFamily(), "Bold"), out FontId missing), "a family not loaded is missing");
        Assert.AreEqual(text.ResolveFont(new FontDescriptor(null, 700)), missing, "and resolves to the interface font at the name's weight");
        Assert.IsTrue(text.TryResolveFont(new FontDescriptor(installedFamily), out _), "an installed family is found");
    }

    /// <summary>
    /// A glyph's outline is its face's, in logical pixels at the size, y down from the baseline, through the transform,
    /// every contour closed; a space has no ink and appends nothing.
    /// </summary>
    public static void GlyphOutlinesAreTheFacesInLogicalPixels(ITextSystem text)
    {
        string family = NewFamily();
        text.AddFont(TestFontBuilder.Face(family, 400, false, advance: 500));
        FontId font = text.ResolveFont(new FontDescriptor(family));
        var buffer = new GlyphBuffer();
        text.ShapeRun("A ", new ShapingRun(0, 2, font, Size, 0), buffer);
        ShapedGlyph letter = buffer.Glyphs[0], space = buffer.Glyphs[1];

        var path = new PathBuilder();
        Assert.IsTrue(text.AppendGlyphOutline(letter.Font, letter.Glyph, Size, path, Matrix3x2.CreateTranslation(100, 50)), "a letter has an outline");
        VectorPath outline = path.ToPath();
        // The face's box runs from 50 to 450 units across and 0 to 700 up, of a 1000-unit em.
        Rect bounds = outline.Bounds;
        const float unit = Size / TestFontBuilder.UnitsPerEm;
        Assert.AreEqual(100 + (50 * unit), bounds.X, 0.01f, "left");
        Assert.AreEqual(50 - (700 * unit), bounds.Y, 0.01f, "top, above the baseline");
        Assert.AreEqual(400 * unit, bounds.Width, 0.01f, "width");
        Assert.AreEqual(700 * unit, bounds.Height, 0.01f, "height");
        ReadOnlySpan<byte> commands = outline.Commands;
        Assert.AreEqual((byte)OutlineVerb.MoveTo, commands[0], "one contour");
        Assert.AreEqual((byte)OutlineVerb.Close, commands[^1], "closed");

        path.Clear();
        Assert.IsTrue(text.AppendGlyphOutline(space.Font, space.Glyph, Size, path, Matrix3x2.Identity), "a space has an outline");
        Assert.IsTrue(path.ToPath().IsEmpty, "with nothing in it");
    }

    /// <summary>
    /// The generic families name faces of their kind: <c>monospace</c> gives every letter one advance, and <c>serif</c>
    /// and <c>sans-serif</c> are faces of their own.
    /// </summary>
    public static void GenericFamiliesNameFacesOfTheirKind(ITextSystem text)
    {
        FontId mono = text.ResolveFont(new FontDescriptor("monospace", 400));
        FontId sans = text.ResolveFont(new FontDescriptor("sans-serif", 400));
        FontId serif = text.ResolveFont(new FontDescriptor("serif", 400));
        Assert.AreEqual(Width(text, mono, "iiii"), Width(text, mono, "WWWW"), 0.05f, "monospace");
        Assert.AreNotEqual(Width(text, sans, "iiii"), Width(text, sans, "WWWW"), "sans-serif is proportional");
        Assert.AreNotEqual(sans, serif, "serif is not the sans-serif face");
        Assert.AreNotEqual(mono, serif, "nor the monospace one");
    }
}
