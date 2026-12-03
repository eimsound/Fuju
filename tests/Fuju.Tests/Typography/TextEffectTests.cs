using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Typography;

/// <summary>
/// Text effects (<see cref="TextNode.Reveal"/>): what a frame draws during and after an effect, read from the scene; the
/// numbering of clusters; and how ranges join, replace one another and follow edits.
/// </summary>
[TestClass]
public sealed class TextEffectTests
{
    private const string Grin = "\U0001F600";
    private static readonly Motion Linear160 = new(TimeSpan.FromMilliseconds(160));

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
}
