using Fuju.Typography;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fuju.Tests.TestFonts;

/// <summary>
/// The checks of <see cref="ITextSystem.AddFont"/> and <see cref="ShapingRun.Language"/> that every system's text system
/// must pass, run by each platform's tests against its own text system.
/// </summary>
internal static class AppFontChecks
{
    private const float Size = 20;

    private static int s_unique;

    /// <summary>A family name no system has installed, different on each call.</summary>
    public static string NewFamily() => "Fuju Test Face " + Interlocked.Increment(ref s_unique).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The advance of a run of text in a face, in logical pixels.</summary>
    public static float Width(ITextSystem text, FontId font, string s, string? language = null)
    {
        var buffer = new GlyphBuffer();
        text.ShapeRun(s, new ShapingRun(0, s.Length, font, Size, 0, language), buffer);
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
}
