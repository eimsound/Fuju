using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Tests.Controls;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Typography;

/// <summary>
/// Text effects (<see cref="TextNode.Reveal"/>): what a frame draws during and after an effect, read from the scene; the
/// numbering of clusters; how ranges join, replace one another, follow edits and end; reduced motion; selectable text
/// and links; retained paint; and frames without allocation. The test text system draws a letter as a filled box half
/// the font size wide, so each glyph is one sprite at a known place.
/// </summary>
[TestClass]
public sealed class TextEffectTests
{
    private const string Grin = "\U0001F600";
    private static readonly Motion Linear160 = new(TimeSpan.FromMilliseconds(160));

    public TestContext TestContext { get; set; } = null!;

    private static Harness Open(Func<Node> content, float width = 400, bool colorGlyphs = false) =>
        Harness.Open(content, width, 200, configure: colorGlyphs ? p => ((TestTextSystem)p.TextSystem).ColorGlyphs = true : null);

    /// <summary>The text's glyph sprites, left to right.</summary>
    private static MonoSprite[] Sprites(Harness ui) => ui.Scene.MonoSprites.ToArray().OrderBy(s => s.Bounds.Y).ThenBy(s => s.Bounds.X).ToArray();

    private static void Frame(Harness ui, int milliseconds) => Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(milliseconds)), "a frame was asked for");

    private static void AssertAlphas(Harness ui, string what, params float[] alphas)
    {
        MonoSprite[] sprites = Sprites(ui);
        Assert.HasCount(alphas.Length, sprites, what + ": sprites");
        for (int i = 0; i < alphas.Length; i++)
            Assert.AreEqual(alphas[i], sprites[i].Color.A, 0.01f, what + ": glyph " + i);
    }

    // ---- What a frame draws ----

    [TestMethod]
    public void HalfwayThroughAFadeAGlyphsAlphaLiesHalfwayAndAtTheEndTheTextIsItsOwn()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("ab").FontSize(20).Color(Color.Black)));
        Rect[] rest = Sprites(ui).Select(s => s.Bounds).ToArray();
        text.Reveal(0, 2, TextEffects.Fade(Linear160));
        Assert.IsTrue(text.HasActiveEffects);
        Frame(ui, 16);
        Assert.IsEmpty(Sprites(ui), "the first frame shows the start: transparent");
        Frame(ui, 80);
        AssertAlphas(ui, "halfway", 0.5f, 0.5f);
        CollectionAssert.AreEqual(rest, Sprites(ui).Select(s => s.Bounds).ToArray(), "a fade does not move the glyphs");
        Frame(ui, 80);
        Assert.IsFalse(text.HasActiveEffects, "the range is dropped at its end");
        Assert.IsFalse(ui.Host.Clock.IsRunning, "and its animator with it");
        AssertAlphas(ui, "the end", 1, 1);
        ui.Settle();
        Assert.IsFalse(ui.Window.FramePending, "no further frame is asked for");
    }

    [TestMethod]
    public void ARiseMovesTheGlyphsAndTheirUnderlineButNotWhatIsHit()
    {
        TextNode text = null!;
        int clicks = 0;
        using Harness ui = Open(() => Column(text = Text(Span("ab").Underline(), Hyperlink("cd", () => clicks++)).FontSize(20).Color(Color.Black)));
        Rect[] rest = Sprites(ui).Select(s => s.Bounds).ToArray();
        float underline = ui.Scene.Underlines[0].Bounds.Y;
        Rect link = ui.One<HyperlinkNode>().Bounds;
        text.Reveal(0, 4, TextEffects.FadeAndRise(Linear160, 10));
        Frame(ui, 16);
        Frame(ui, 80);
        MonoSprite[] sprites = Sprites(ui);
        Assert.HasCount(4, sprites);
        for (int i = 0; i < 4; i++)
        {
            Assert.AreEqual(rest[i].X, sprites[i].Bounds.X, "glyph " + i + " keeps its x");
            Assert.AreEqual(rest[i].Y + 5, sprites[i].Bounds.Y, "glyph " + i + " is half the distance below its place");
        }

        Underline[] underlines = ui.Scene.Underlines.ToArray();
        Assert.IsTrue(underlines.Length >= 2, "the underline is drawn under each cluster");
        foreach (Underline u in underlines)
        {
            Assert.AreEqual(underline + 5, u.Bounds.Y, "the underline moves with its glyphs");
            Assert.AreEqual(0.5f, u.Color.A, 0.01f, "and fades with them");
        }

        Assert.AreEqual(link, ui.One<HyperlinkNode>().Bounds, "the link stays where the text is laid out");
        ui.Window.Click(new Point(link.X + 2, link.Y + 2));
        ui.Settle();
        Assert.AreEqual(1, clicks, "and is hit there");
        CollectionAssert.AreEqual(rest, Sprites(ui).Select(s => s.Bounds).ToArray(), "every glyph is in its place at the end");
    }

    [TestMethod]
    public void AnEffectsOpacityFadesAColourGlyphThroughItsTint()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("a" + Grin).FontSize(20).Color(new Color(0, 0, 0, 0.5f))), colorGlyphs: true);
        Assert.AreEqual(new Color(1, 1, 1, 1), ui.Scene.PolySprites[0].Tint, "the text colour's alpha does not reach the emoji");
        text.Reveal(0, text.Content.Length, TextEffects.Fade(Linear160));
        Frame(ui, 16);
        Assert.AreEqual(0, ui.Scene.PolySprites.Length, "transparent at the start");
        Frame(ui, 40);
        Assert.AreEqual(0.25f, ui.Scene.PolySprites[0].Tint.A, 0.01f, "the emoji at the effect's opacity");
        Assert.AreEqual(new Color(1, 1, 1, 0.25f), ui.Scene.PolySprites[0].Tint, "and in its own colours");
        Assert.AreEqual(0.125f, ui.Scene.MonoSprites[0].Color.A, 0.01f, "the letter at the effect's opacity times its colour's alpha");
        ui.Settle();
        Assert.AreEqual(new Color(1, 1, 1, 1), ui.Scene.PolySprites[0].Tint, "opaque again at the end");
    }

    [TestMethod]
    public void AScaledClusterIsDrawnAboutItsCentreOnTheBaseline()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("ab" + Grin).FontSize(20).Color(Color.Black)), colorGlyphs: true);
        Rect a = Sprites(ui)[0].Bounds;
        Rect emoji = ui.Scene.PolySprites[0].Bounds;
        text.Reveal(0, text.Content.Length, new Grow());
        Frame(ui, 16);
        Rect half = Sprites(ui)[0].Bounds;
        Assert.AreEqual(a.Width / 2, half.Width, 1, "half as wide");
        Assert.AreEqual(a.X + (a.Width / 2), half.X + (half.Width / 2), 1, "about the centre of its advance");
        Assert.AreEqual(a.Bottom, half.Bottom, 1, "standing on the baseline");
        Rect smallEmoji = ui.Scene.PolySprites[0].Bounds;
        Assert.AreEqual(emoji.Width / 2, smallEmoji.Width, 1.5f, "a colour glyph scales too");
        Assert.AreEqual(emoji.X + (emoji.Width / 2), smallEmoji.X + (smallEmoji.Width / 2), 1.5f);
        ui.Settle();
        Assert.AreEqual(a, Sprites(ui)[0].Bounds);
        Assert.AreEqual(emoji, ui.Scene.PolySprites[0].Bounds);
    }

    /// <summary>Half the size for its first frame, then its own.</summary>
    private sealed class Grow : TextEffect
    {
        public override TimeSpan GetDuration(in TextEffectCounts counts) => TimeSpan.FromMilliseconds(100);

        public override void Apply(in TextEffectContext context, ref TextEffectState state) => state.Scale = context.Elapsed == TimeSpan.Zero ? 0.5f : 1;
    }

    // ---- Numbering ----

    [TestMethod]
    public void AStaggerOrdersTheClustersInReadingOrder()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("abcd").FontSize(20).Color(Color.Black)));
        text.Reveal(0, 4, TextEffects.Fade(Linear160, TimeSpan.FromMilliseconds(32)));
        Frame(ui, 16);
        Frame(ui, 80);
        AssertAlphas(ui, "80 ms in", 0.5f, 0.3f, 0.1f);
        Frame(ui, 160);
        AssertAlphas(ui, "240 ms in", 1, 1, 1, 0.9f);
        Assert.IsTrue(text.HasActiveEffects, "the range lasts 160 ms plus three staggers");
        Frame(ui, 16 + 32);
        Assert.IsFalse(text.HasActiveEffects);
    }

    [TestMethod]
    public void AGraphemeIsOneClusterAndItsGlyphsMoveTogether()
    {
        // Without colour glyphs the test text system draws each UTF-16 unit as a glyph: a surrogate pair is two glyphs
        // and a letter with a combining accent two; each pair is one cluster.
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("a" + Grin + "éb").FontSize(20).Color(Color.Black)));
        text.Reveal(0, text.Content.Length, TextEffects.Fade(Linear160, TimeSpan.FromMilliseconds(32)));
        Frame(ui, 16);
        Frame(ui, 80);
        AssertAlphas(ui, "80 ms in", 0.5f, 0.3f, 0.3f, 0.1f, 0.1f);
    }

    [TestMethod]
    public void RightToLeftTextIsNumberedFromItsRightEnd()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("אבג").FontSize(20).Color(Color.Black)));
        text.Reveal(0, 3, TextEffects.Fade(Linear160, TimeSpan.FromMilliseconds(32)));
        Frame(ui, 16);
        Frame(ui, 80);
        AssertAlphas(ui, "left to right on the screen", 0.1f, 0.3f, 0.5f);
    }

    [TestMethod]
    public void AWrappedRangeIsNumberedOnAcrossItsLines()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("ab cd").Wrap().FontSize(20).Color(Color.Black).Width(40)));
        Assert.AreEqual(2, text.LineCount);
        text.Reveal(0, 5, TextEffects.Fade(Linear160, TimeSpan.FromMilliseconds(16)));
        Frame(ui, 16);
        Frame(ui, 96);
        // a b on the first line, then (after the space, which draws nothing) c d on the second.
        AssertAlphas(ui, "96 ms in", 0.6f, 0.5f, 0.3f, 0.2f);
    }

    // ---- Words and lines ----

    [TestMethod]
    public void WordsAndLinesAreNumberedFromWhereTheRangeStartsByTheLayoutsLines()
    {
        // Lines "ab " / "cd, " / "ef". The range starts mid-word and mid-line, at d: d is word 0 on line 0 with the
        // comma and the space after it, ef the next word on the next line.
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("ab cd, ef").Wrap().FontSize(20).Color(Color.Black).Width(40)));
        Assert.AreEqual(3, text.LineCount);
        var probe = new Probe();
        text.Reveal(4, 9, probe);
        Frame(ui, 16);
        Assert.AreEqual(new TextEffectCounts(5, 2, 2), probe.Counted);
        AssertPlace(probe, 0, word: 0, line: 0); // d
        AssertPlace(probe, 1, word: 0, line: 0); // ,
        AssertPlace(probe, 3, word: 1, line: 1); // e
        AssertPlace(probe, 4, word: 1, line: 1); // f
    }

    [TestMethod]
    public void PunctuationStaysWithItsWordAndTextWithoutSpacesStartsAWordAfterIt()
    {
        const string Content = "don't (go) 3.5, 你好，世界。ok";
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text(Content).FontSize(20).Color(Color.Black)));
        var probe = new Probe();
        text.Reveal(0, Content.Length, probe);
        Frame(ui, 16);
        // don't | (go) | 3.5, | 你好， | 世界。 | ok
        Assert.AreEqual(6, probe.Counted.Words);
        int[] starts = [0, 6, 11, 16, 19, 22];
        for (int word = 0; word < starts.Length; word++)
        {
            int end = word + 1 < starts.Length ? starts[word + 1] : Content.Length;
            for (int i = starts[word]; i < end; i++)
            {
                if (Content[i] != ' ')
                    AssertPlace(probe, i, word, line: 0);
            }
        }
    }

    [TestMethod]
    public void WordsAreNumberedAcrossSpansLinksEmojiAndParagraphs()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text(Span("ab "), Span("cd"), Hyperlink(" ef", () => { }), Span(" " + Grin + "\ngh")).FontSize(20).Color(Color.Black)),
            colorGlyphs: true);
        var probe = new Probe();
        text.Reveal(0, text.Content.Length, probe);
        Frame(ui, 16);
        // Clusters: a b _ c d _ e f _ 😀 g h (the paragraph break is none).
        Assert.AreEqual(new TextEffectCounts(12, 5, 2), probe.Counted);
        int[] words = [0, 0, -1, 1, 1, -1, 2, 2, -1, 3, 4, 4];
        int[] lines = [0, 0, -1, 0, 0, -1, 0, 0, -1, 0, 1, 1];
        for (int i = 0; i < words.Length; i++)
        {
            if (words[i] >= 0)
                AssertPlace(probe, i, words[i], lines[i]);
        }
    }

    [TestMethod]
    public void AWordStaggerRevealsWordAfterWord()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("ab cd ef").FontSize(20).Color(Color.Black)));
        text.Reveal(0, 8, TextEffects.Fade(Linear160, TimeSpan.FromMilliseconds(32), TextEffectUnit.Word));
        Frame(ui, 16);
        Frame(ui, 80);
        AssertAlphas(ui, "80 ms in", 0.5f, 0.5f, 0.3f, 0.3f, 0.1f, 0.1f);
        Frame(ui, 160);
        Assert.IsFalse(text.HasActiveEffects, "the range lasts 160 ms plus two staggers, one per word after the first");
    }

    [TestMethod]
    public void RightToLeftWordsAreRevealedFromTheRight()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("אב גד").FontSize(20).Color(Color.Black)));
        text.Reveal(0, 5, TextEffects.Fade(Linear160, TimeSpan.FromMilliseconds(32), TextEffectUnit.Word));
        Frame(ui, 16);
        Frame(ui, 80);
        AssertAlphas(ui, "left to right on the screen: the second word, then the first", 0.3f, 0.3f, 0.5f, 0.5f);
    }

    [TestMethod]
    public void ALineStaggerRevealsLineAfterLine()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("ab cd ef").Wrap().FontSize(20).Color(Color.Black).Width(40)));
        Assert.AreEqual(3, text.LineCount);
        text.Reveal(0, 8, TextEffects.FadeAndRise(Linear160, 10, TimeSpan.FromMilliseconds(32), TextEffectUnit.Line));
        Frame(ui, 16);
        Frame(ui, 80);
        AssertAlphas(ui, "80 ms in, top to bottom", 0.5f, 0.5f, 0.3f, 0.3f, 0.1f, 0.1f);
        Frame(ui, 160);
        Assert.IsFalse(text.HasActiveEffects, "the range lasts 160 ms plus two staggers, one per line after the first");
    }

    [TestMethod]
    public void WhenTheTextWrapsAgainWhileARangeRunsItsLinesAreNumberedAnew()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("ab cd ef").Wrap().FontSize(20).Color(Color.Black)), width: 60);
        Assert.AreEqual(2, text.LineCount);
        text.Reveal(0, 8, TextEffects.Fade(Linear160, TimeSpan.FromMilliseconds(32), TextEffectUnit.Line));
        Frame(ui, 16);
        Frame(ui, 80);
        AssertAlphas(ui, "two lines", 0.5f, 0.5f, 0.5f, 0.5f, 0.3f, 0.3f);

        ui.Window.Resize(new Size(400, 200), 1);
        Frame(ui, 16);
        Assert.AreEqual(1, text.LineCount);
        AssertAlphas(ui, "one line: every cluster on line 0", 0.6f, 0.6f, 0.6f, 0.6f, 0.6f, 0.6f);
        Frame(ui, 64);
        Assert.IsFalse(text.HasActiveEffects, "and the range's duration is one line's");
    }

    [TestMethod]
    public void AnEditInsideARangeNumbersItsWordsAgain()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("ab cd").FontSize(20).Color(Color.Black)));
        text.Reveal(0, 5, TextEffects.Fade(Linear160, TimeSpan.FromMilliseconds(32), TextEffectUnit.Word));
        Frame(ui, 16);
        text.Content = "ab xy cd";
        Frame(ui, 80);
        AssertAlphas(ui, "the inserted word is the second", 0.5f, 0.5f, 0.3f, 0.3f, 0.1f, 0.1f);
    }

    [TestMethod]
    public void AnEffectThatUsesNeitherWordsNorLinesIsGivenNone()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("ab cd").Wrap().FontSize(20).Color(Color.Black).Width(30)));
        var probe = new Probe(words: false, lines: false);
        text.Reveal(0, 5, probe);
        Frame(ui, 16);
        Assert.AreEqual(new TextEffectCounts(5, 0, 0), probe.Counted);
        AssertPlace(probe, 4, word: 0, line: 0);
    }

    private static void AssertPlace(Probe probe, int index, int word, int line)
    {
        Assert.IsTrue(probe.Seen.TryGetValue(index, out TextEffectContext context), "cluster " + index + " is drawn");
        Assert.AreEqual(word, context.WordIndex, "cluster " + index + "'s word");
        Assert.AreEqual(line, context.LineIndex, "cluster " + index + "'s line");
        Assert.AreEqual(probe.Counted, context.Counts, "cluster " + index + "'s counts");
    }

    /// <summary>Draws the text as it is and keeps what it was given, cluster by cluster.</summary>
    private sealed class Probe(bool words = true, bool lines = true) : TextEffect
    {
        public Dictionary<int, TextEffectContext> Seen { get; } = [];

        public TextEffectCounts Counted { get; private set; }

        public override bool UsesWords => words;

        public override bool UsesLines => lines;

        public override TimeSpan GetDuration(in TextEffectCounts counts)
        {
            Counted = counts;
            return TimeSpan.FromMilliseconds(100);
        }

        public override void Apply(in TextEffectContext context, ref TextEffectState state) => Seen[context.Index] = context;
    }

    // ---- Ranges ----

    [TestMethod]
    public void RangesOfOneFrameJoinAndANewRangeTakesTheOverlappedPartOfAnOlderOne()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("abcdef").FontSize(20).Color(Color.Black)));
        TextEffect fade = TextEffects.Fade(Linear160, TimeSpan.FromMilliseconds(32));
        text.Reveal(0, 2, fade);
        text.Reveal(2, 4, fade);
        Assert.AreEqual(1, text.EffectRangeCount, "adjacent, same effect, same frame: one range");
        Frame(ui, 16);
        Frame(ui, 80);
        AssertAlphas(ui, "numbered on across the joined range", 0.5f, 0.3f, 0.1f, 1, 1);

        text.Reveal(4, 6, fade);
        Assert.AreEqual(2, text.EffectRangeCount, "revealed later: a range of its own");
        text.Reveal(1, 3, TextEffects.Fade(Linear160));
        Assert.AreEqual(4, text.EffectRangeCount, "the older range keeps the parts on either side");
        Frame(ui, 16);
        // a: the older range's first cluster; b and c: transparent again, at the new range's start; d: the first cluster
        // of the older range's right part, counted afresh; e and f: not yet started.
        AssertAlphas(ui, "after the overlap", 0.6f, 0.6f);
        ui.Settle();
        Assert.AreEqual(0, text.EffectRangeCount);
        AssertAlphas(ui, "all ended", 1, 1, 1, 1, 1, 1);
    }

    [TestMethod]
    [DataRow(TextEffectUnit.Cluster)]
    [DataRow(TextEffectUnit.Word)]
    [DataRow(TextEffectUnit.Line)]
    public void OneRangePerFrameKeepsTheLiveRangesBoundedByTheDuration(TextEffectUnit unit)
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("").Wrap().FontSize(10).Color(Color.Black)), width: 600);
        TextEffect fade = TextEffects.FadeAndRise(Linear160, 4, TimeSpan.FromMilliseconds(4), unit);
        int most = 0;
        for (int frame = 0; frame < 120; frame++)
        {
            int start = text.Content.Length;
            text.Content += frame % 7 == 0 ? "word word " : "w ";
            text.Reveal(start, text.Content.Length, fade);
            most = Math.Max(most, text.EffectRangeCount);
            Frame(ui, 16);
        }

        // A range of n clusters runs 160 ms plus (n - 1) staggers, at most 196 ms here (fewer by words or lines): it is
        // dropped at the 13th frame after its first, so ranges of 14 frames at most are alive at once.
        TestContext.WriteLine($"most ranges alive: {most}");
        Assert.IsLessThanOrEqualTo((int)Math.Ceiling(196 / 16.0) + 1, most);
        ui.Settle();
        Assert.IsFalse(text.HasActiveEffects);
    }

    [TestMethod]
    public void RangesFollowEditsBeforeInsideAndAfterThem()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("abc").FontSize(20).Color(Color.Black)));
        TextEffect fade = TextEffects.Fade(Linear160);
        text.Reveal(1, 3, fade);
        Frame(ui, 16);
        Frame(ui, 80);
        AssertAlphas(ui, "b and c fading", 1, 0.5f, 0.5f);

        text.Content = "abcde";
        Frame(ui, 16);
        AssertAlphas(ui, "appended text is not in the range", 1, 0.6f, 0.6f, 1, 1);

        text.Content = "xyabcde";
        Frame(ui, 16);
        AssertAlphas(ui, "text inserted before moves the range", 1, 1, 1, 0.7f, 0.7f, 1, 1);

        text.Content = "xyabQcde";
        Frame(ui, 16);
        AssertAlphas(ui, "text inserted inside joins it", 1, 1, 1, 0.8f, 0.8f, 0.8f, 1, 1);

        text.Content = "xyab";
        Frame(ui, 16);
        AssertAlphas(ui, "text removed from it is dropped", 1, 1, 1, 0.9f);

        text.Content = "xy";
        Assert.IsFalse(text.HasActiveEffects, "a range whose text is all removed is dropped");
        ui.Settle();
        AssertAlphas(ui, "plain text", 1, 1);
    }

    [TestMethod]
    public void ADelayShowsTheStartUntilItPasses()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("ab").FontSize(20).Color(Color.Black)));
        text.Reveal(0, 2, TextEffects.Fade(Linear160), TimeSpan.FromMilliseconds(64));
        Frame(ui, 16);
        Frame(ui, 64);
        Assert.IsEmpty(Sprites(ui), "still the start at the end of the delay");
        Frame(ui, 80);
        AssertAlphas(ui, "halfway after the delay", 0.5f, 0.5f);
    }

    [TestMethod]
    public void ClearingEffectsShowsTheFinalLookAndStopsTheFrames()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("ab").FontSize(20).Color(Color.Black)));
        text.Reveal(0, 2, TextEffects.Fade(Linear160));
        Frame(ui, 16);
        text.ClearEffects();
        Assert.IsFalse(ui.Host.Clock.IsRunning);
        ui.Settle();
        AssertAlphas(ui, "cleared", 1, 1);
    }

    [TestMethod]
    public void ANodeRevealedBeforeItIsMountedStartsAtItsFirstFrameAndOneThatLeavesDropsWhatHasPassed()
    {
        var text = new TextNode { Content = "ab", TextSize = 20, TextColor = Color.Black };
        text.Reveal(0, 2, TextEffects.Fade(Linear160));
        var shown = new Signal<bool>(true);
        using Harness ui = Harness.Open(() => Column(Show(() => shown.Value, () => text)), 400, 200, 1, 8192, settle: false);
        Assert.IsEmpty(Sprites(ui), "the first frame in a window shows the start");
        Frame(ui, 80);
        AssertAlphas(ui, "halfway", 0.5f, 0.5f);

        shown.Value = false;
        ui.Settle();
        Assert.IsFalse(ui.Host.Clock.IsRunning, "out of the window: no animator");
        ui.Window.Wait(TimeSpan.FromMilliseconds(200));
        shown.Value = true;
        ui.Settle();
        Assert.IsFalse(text.HasActiveEffects, "back in it, a range whose time has passed is dropped");
        AssertAlphas(ui, "shown as it is", 1, 1);
    }

    // ---- Reduced motion ----

    [TestMethod]
    public void UnderReducedMotionARunningRangeEndsAtTheNextFrameAndANewOneNeverShowsItsStart()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("ab").FontSize(20).Color(Color.Black)));
        text.Reveal(0, 2, TextEffects.Fade(Linear160));
        Frame(ui, 16);
        Frame(ui, 40);
        ui.Host.Clock.ReducesMotion = true;
        Frame(ui, 16);
        Assert.IsFalse(text.HasActiveEffects);
        AssertAlphas(ui, "at once", 1, 1);

        text.Content = "abcd";
        text.Reveal(2, 4, TextEffects.Fade(Linear160));
        Assert.IsFalse(text.HasActiveEffects, "not even registered");
        Frame(ui, 16);
        AssertAlphas(ui, "the new text at once", 1, 1, 1, 1);
        Assert.IsFalse(ui.Host.Clock.IsRunning);
    }

    // ---- Selection and links ----

    [TestMethod]
    public void SelectableTextAndItsLinksAndSelectionFollowTheEffect()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text(Span("ab"), Hyperlink("cd", () => { })).Selectable().FontSize(20).Color(Color.Black)));
        Color selected = ui.Host.Theme.Get(ThemeColors.SelectionForeground);
        Color link = ui.Host.Theme.Get(ThemeColors.Link);
        ((SelectableText)text.Behavior!).Select(1, 3);
        ui.Settle();
        Rect[] rest = Sprites(ui).Select(s => s.Bounds).Distinct().ToArray();
        Assert.HasCount(4, rest);

        text.Reveal(0, 4, TextEffects.FadeAndRise(Linear160, 10));
        Frame(ui, 16);
        Frame(ui, 80);
        MonoSprite[] sprites = Sprites(ui);
        foreach (MonoSprite sprite in sprites)
        {
            int glyph = Array.FindIndex(rest, r => r.X == sprite.Bounds.X);
            Assert.IsGreaterThanOrEqualTo(0, glyph, "every sprite is over one of the glyphs");
            Assert.AreEqual(rest[glyph].Y + 5, sprite.Bounds.Y, "glyph " + glyph + " risen half way, in every pass");
        }

        // The glyph layer: a and b in the text colour, c and d (the link) in the link's; the selection pass: b and c again.
        Assert.IsTrue(sprites.Any(s => s.Bounds.X == rest[1].X && s.Color == selected.WithAlpha(selected.A * 0.5f)), "selected b in the selection colour at half opacity");
        Assert.IsTrue(sprites.Any(s => s.Bounds.X == rest[2].X && s.Color == selected.WithAlpha(selected.A * 0.5f)), "selected c too");
        Assert.IsTrue(sprites.Any(s => s.Bounds.X == rest[3].X && s.Color == link.WithAlpha(link.A * 0.5f)), "the link's d in the link colour at half opacity");
        Assert.IsTrue(sprites.Any(s => s.Bounds.X == rest[0].X && s.Color == new Color(0, 0, 0, 0.5f)), "a in the text colour at half opacity");

        Rect highlight = ui.Scene.Quads.ToArray().Single(q => q.Background == ui.Host.Theme.Get(ThemeColors.SelectionBackground)).Bounds;
        Assert.AreEqual(rest[1].X, highlight.X, "the highlight stays where the text is laid out");
        ui.Settle();
        Assert.IsFalse(text.HasActiveEffects);
    }

    // ---- Retained paint ----

    [TestMethod]
    public void EveryFrameOfAnEffectIsWhatAFullRepaintDraws()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(
            Text("before").FontSize(14),
            text = Text(Span("ab "), Span("cd").Underline(), Hyperlink(" link", () => { }), Span(" " + Grin + " אבג")).Selectable().Wrap().FontSize(20),
            Text("after").FontSize(14)).Width(160), colorGlyphs: true);
        ((SelectableText)text.Behavior!).Select(2, 9);
        ui.Settle();
        text.Reveal(0, text.Content.Length, TextEffects.FadeAndRise(new Motion(TimeSpan.FromMilliseconds(120), Easing.FastOutSlowIn), 6, TimeSpan.FromMilliseconds(8)));
        int frames = ControlTestSupport.SettleComparing(ui, "an effect");
        Assert.IsGreaterThan(5, frames);
        Assert.IsFalse(text.HasActiveEffects);
        ControlTestSupport.AssertSameAsFullRepaint(ui, "after the effect");
    }

    // ---- Allocation ----

    [TestMethod]
    [DataRow(TextEffectUnit.Cluster)]
    [DataRow(TextEffectUnit.Word)]
    [DataRow(TextEffectUnit.Line)]
    public void FramesOfARunningEffectAllocateNothing(TextEffectUnit unit)
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text(Span("Hello "), Span("world").Underline(), Span(" " + Grin + " שלום")).Selectable().Wrap().FontSize(20)).Width(200),
            colorGlyphs: true);
        TextEffect effect = TextEffects.FadeAndRise(Linear160, 8, TimeSpan.FromMilliseconds(8), unit);
        text.Reveal(0, text.Content.Length, effect);
        ui.Settle(); // A whole cycle, warming every call site.

        text.Reveal(0, text.Content.Length, effect);
        long before = GC.GetAllocatedBytesForCurrentThread();
        int frames = ui.Settle();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        TestContext.WriteLine($"{frames} frames of an effect: {bytes} bytes");
        Assert.IsGreaterThan(10, frames);
        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void SteadyFramesOfTextThatWasRevealedAllocateNothingAndAskForNoFrame()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("Hello " + Grin).FontSize(20)), colorGlyphs: true);
        text.Reveal(0, text.Content.Length, TextEffects.Fade(Linear160));
        ui.Settle();
        Assert.IsFalse(ui.Window.FramePending);
        for (int i = 0; i < 3; i++)
        {
            text.InvalidatePaint();
            ui.Settle();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            text.InvalidatePaint();
            ui.Settle();
        }

        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.AreEqual(0, bytes);
    }
}
