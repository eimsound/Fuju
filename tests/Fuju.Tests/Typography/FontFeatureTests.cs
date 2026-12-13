using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Typography;

/// <summary>
/// OpenType features, variable axes, optical sizing and letter spacing: how they inherit, what reaches the text system
/// (<see cref="ShapingRun.Features"/>, <see cref="FontDescriptor.Variations"/>) and where letter spacing puts glyphs.
/// </summary>
[TestClass]
public sealed class FontFeatureTests
{
    private const float Size = 14;
    private const float Advance = Size * TestTextSystem.AdvanceRatio;

    private static void Record(TestPlatform platform)
    {
        var text = (TestTextSystem)platform.TextSystem;
        text.Runs = [];
        text.Descriptors = [];
    }

    private static ShapingRun LastRunAt(Harness ui, int start) => ui.Text.Runs!.FindLast(r => r.Start == start);

    [TestMethod]
    public void FeatureSetsAreSortedByTagTheLaterSettingWinsAndTagsAreFourPrintableCharacters()
    {
        FontFeatures features = FontFeatures.Of(new FontFeature("zero"), new FontFeature("liga", 0), new FontFeature("zero", 0));
        CollectionAssert.AreEqual(new[] { "liga", "zero" }, features.Settings.ToArray().Select(s => s.TagName).ToArray());
        Assert.AreEqual(0, features.ValueOf("zero"), "the later setting of a tag wins");
        Assert.AreEqual(-1, features.ValueOf("tnum"), "unset");

        FontFeatures merged = FontFeatures.TabularFigures + FontFeatures.ProportionalFigures;
        Assert.AreEqual(0, merged.ValueOf("tnum"), "a preset sets both of an opposite pair, so the later one wins whole");
        Assert.AreEqual(1, merged.ValueOf("pnum"));
        Assert.AreEqual(FontFeatures.StylisticSet(3), FontFeatures.Of("ss03"));
        Assert.AreEqual(FontFeatures.Of("ss03").GetHashCode(), FontFeatures.StylisticSet(3).GetHashCode());
        Assert.AreSame(features.With(FontFeatures.TabularFigures), features.With(FontFeatures.TabularFigures), "a repeated merge makes no new set");
        FontVariations weight = FontVariations.Weight(450);
        FontVariations height = FontVariations.Of("XHGT", 0.5f);
        Assert.AreSame(weight.With(height), weight.With(height));

        Assert.ThrowsExactly<ArgumentException>(() => new FontFeature("lig"));
        Assert.ThrowsExactly<ArgumentException>(() => new FontFeature("liéa"));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new FontFeature("liga", -1));
    }

    [TestMethod]
    public void FeaturesMergeTagByTagFromAContainerToASpanAndTheNearestSettingWins()
    {
        using var ui = Harness.Open(() => Column(
                Text(Span("1"), Span("2").FontFeatures(FontFeatures.Of("zero", 0))).FontFeatures(FontFeatures.SlashedZero))
            .FontFeatures(FontFeatures.TabularFigures + FontFeatures.StylisticSet(1) + FontFeatures.Of("zero", 0)), configure: Record);

        FontFeatures first = LastRunAt(ui, 0).Features!;
        Assert.AreEqual(1, first.ValueOf("tnum"), "from the container");
        Assert.AreEqual(0, first.ValueOf("pnum"), "the preset's opposite");
        Assert.AreEqual(1, first.ValueOf("ss01"));
        Assert.AreEqual(1, first.ValueOf("zero"), "the text's setting is nearer than the container's");

        FontFeatures second = LastRunAt(ui, 1).Features!;
        Assert.AreEqual(0, second.ValueOf("zero"), "the span's setting is nearest");
        Assert.AreEqual(1, second.ValueOf("tnum"), "what the span does not set it inherits");
    }

    [TestMethod]
    public void AnEditorsTextTakesTheFeaturesAndLetterSpacingItInherits()
    {
        using var ui = Harness.Open(() => Column(TextField("12")).FontFeatures(FontFeatures.TabularFigures).LetterSpacing(0.1f), configure: Record);
        ShapingRun run = LastRunAt(ui, 0);
        Assert.AreEqual(1, run.Features!.ValueOf("tnum"));
        Assert.AreEqual(0, run.Features.ValueOf("liga"), "letter spacing turns the optional ligatures off");
    }

    [TestMethod]
    public void VariationsMergeFromTheTextToASpanAndReachTheFontsResolvedWithTheOpticalSizing()
    {
        using var ui = Harness.Open(() => Column(
                Text(Span("a"), Span("b").FontVariations(FontVariations.Of("XHGT", 0.5f))).FontVariations(FontVariations.Weight(450)))
            .OpticalSizing(OpticalSizing.None), configure: Record);

        List<FontDescriptor> resolved = ui.Text.Descriptors!;
        Assert.IsTrue(resolved.Exists(d => d.Variations?.ValueOf("wght") == 450 && d.Variations.ValueOf("XHGT") is null && d.OpticalSizing == OpticalSizing.None),
            "the text's own axes, at the optical sizing its container sets");
        Assert.IsTrue(resolved.Exists(d => d.Variations?.ValueOf("wght") == 450 && d.Variations.ValueOf("XHGT") == 0.5f && d.OpticalSizing == OpticalSizing.None),
            "the span's axes over the text's");
        Assert.AreNotEqual(new FontDescriptor("F", 400, false), new FontDescriptor("F", 400, false, FontVariations.Weight(450)), "axes are part of a face's identity");
        Assert.AreNotEqual(new FontDescriptor("F", 400, false), new FontDescriptor("F", 400, false, null, OpticalSizing.None));
        Assert.AreEqual(new FontDescriptor("F", 400, false), new FontDescriptor("F", 400, false, FontVariations.Empty), "no axes and an empty set are the same face");
    }

    [TestMethod]
    public void AStyleNameGivesTheWeightSlantAndWidthItsWordsName()
    {
        FontDescriptor boldItalic = FontDescriptor.FromStyleName("Roboto", "Bold Italic");
        Assert.AreEqual(700, boldItalic.Weight);
        Assert.IsTrue(boldItalic.Italic);
        Assert.IsNull(boldItalic.Variations);
        Assert.AreEqual("Bold Italic", boldItalic.StyleName);

        Assert.AreEqual(600, FontDescriptor.FromStyleName("F", "SemiBold").Weight, "not bold");
        Assert.AreEqual(800, FontDescriptor.FromStyleName("F", "extrabold-oblique").Weight);
        Assert.IsTrue(FontDescriptor.FromStyleName("F", "extrabold-oblique").Italic);
        FontDescriptor condensed = FontDescriptor.FromStyleName("F", "UltraCondensed Light");
        Assert.AreEqual(300, condensed.Weight);
        Assert.AreEqual(50, condensed.Variations!.ValueOf("wdth"));
        Assert.AreEqual(87.5f, FontDescriptor.FromStyleName("F", "SemiCondensed").Variations!.ValueOf("wdth"), "not condensed");
        Assert.AreEqual(400, FontDescriptor.FromStyleName("F", "Poster").Weight, "a name without known words is regular");

        Assert.AreEqual(FontDescriptor.FromStyleName("F", "Bold"), FontDescriptor.FromStyleName("F", "BOLD"), "style names are compared without case");
        Assert.AreNotEqual(FontDescriptor.FromStyleName("F", "Bold"), new FontDescriptor("F", 700), "the name is part of the face asked for");
    }

    private static readonly TextStyleToken FixedOpticalSize = TextStyleToken.Define(new TextStyle(null, Size, OpticalSizing: OpticalSizing.None));

    [TestMethod]
    public void ATextStylesOpticalSizingReachesTheFontsResolvedUnlessTheTextSetsItsOwn()
    {
        using (var ui = Harness.Open(() => Column(Text("a").TextStyle(FixedOpticalSize)), configure: Record))
            Assert.IsTrue(ui.Text.Descriptors!.Exists(d => d.OpticalSizing == OpticalSizing.None), "the style's optical sizing");

        using (var ui = Harness.Open(() => Column(Text("a").TextStyle(FixedOpticalSize).OpticalSizing(OpticalSizing.Auto)), configure: Record))
            Assert.IsFalse(ui.Text.Descriptors!.Exists(d => d.OpticalSizing == OpticalSizing.None), "the text's own over its style's");

        Assert.AreNotEqual(new TextStyle(null, Size), new TextStyle(null, Size, OpticalSizing: OpticalSizing.None));
    }

    private static TextLayout Lay(TestTextSystem system, string text, float letterSpacing, bool rightToLeft = false, FontFeatures? features = null)
    {
        var source = new StringTextSource();
        source.SetText(text);
        var layout = new TextLayout(source);
        layout.Layout(system, new TextLayoutParams
        {
            RightToLeft = rightToLeft,
            DefaultFont = new FontId(1),
            DefaultSize = Size,
            DefaultFeatures = features,
            DefaultLetterSpacing = letterSpacing,
            Lines = new LineOptions
            {
                MaxWidth = float.PositiveInfinity,
                Breaker = UnicodeTextBreaker.Instance,
                LineHeight = float.NaN,
                TabWidth = float.NaN,
            },
        });
        return layout;
    }

    private static float[] GlyphXs(TextLayout layout)
    {
        ParagraphLayout paragraph = layout.Paragraph(0);
        var xs = new List<float>();
        foreach (VisualRun run in paragraph.RunsOf(paragraph.LineAt(0)))
            foreach (ShapedGlyph glyph in paragraph.GlyphsOf(run))
                xs.Add(glyph.X);
        return xs.ToArray();
    }

    [TestMethod]
    public void LetterSpacingFollowsEachCharacterOnItsEndSideAndAGraphemeClusterIsOneCharacter()
    {
        var system = new TestTextSystem();
        const float spacing = 2;

        // a, e + combining acute, b: three characters, the mark on its base.
        TextLayout ltr = Lay(system, "aéb", spacing);
        CollectionAssert.AreEqual(new[] { 0, Advance + spacing, 2 * Advance + spacing, 3 * Advance + 2 * spacing }, GlyphXs(ltr));
        Assert.AreEqual(4 * Advance + 3 * spacing, ltr.Width, "the space after the last character counts too");

        // Hebrew alef, bet, gimel: drawn gimel, bet, alef, each with the space on its left.
        TextLayout rtl = Lay(system, "אבג", spacing, rightToLeft: true);
        CollectionAssert.AreEqual(new[] { spacing, Advance + 2 * spacing, 2 * Advance + 3 * spacing }, GlyphXs(rtl));
        Assert.AreEqual(3 * Advance + 3 * spacing, rtl.Width);
    }

    [TestMethod]
    public void LetterSpacingTurnsOffTheOptionalLigaturesUnlessTheTextSetsThem()
    {
        var system = new TestTextSystem { Runs = [] };
        Lay(system, "fi", 1, features: FontFeatures.Of("dlig"));
        FontFeatures spaced = system.Runs[^1].Features!;
        Assert.AreEqual(0, spaced.ValueOf("liga"));
        Assert.AreEqual(0, spaced.ValueOf("clig"));
        Assert.AreEqual(0, spaced.ValueOf("hlig"));
        Assert.AreEqual(1, spaced.ValueOf("dlig"), "set by the text, so kept");
        Assert.AreEqual(-1, spaced.ValueOf("calt"), "contextual alternates are not ligatures");

        system.Runs.Clear();
        Lay(system, "fi", 0);
        Assert.IsNull(system.Runs[^1].Features, "no spacing, nothing set");
    }
}
