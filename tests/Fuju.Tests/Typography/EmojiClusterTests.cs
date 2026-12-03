using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Typography;

/// <summary>
/// An emoji sequence is one cluster everywhere text is measured or edited: hit testing, the caret, selection extents,
/// wrapping, the ellipsis, right-to-left paragraphs, text fields and input-method composition. The text system is
/// Fuju.Testing's with colour glyphs: a sequence is one glyph as wide as the font size (14 px), a letter 7 px.
/// </summary>
[TestClass]
public sealed class EmojiClusterTests
{
    private const float Size = 14;
    private const float Advance = 7;
    private const string Grin = "\U0001F600";
    private const string Family = "\U0001F469‍\U0001F469‍\U0001F467‍\U0001F466";
    private const string Astronaut = "\U0001F9D1\U0001F3FF‍\U0001F680";
    private const string Flag = "\U0001F1EF\U0001F1F5";
    private const string Keycap = "#️⃣";
    private const string Heart = "❤️";
    private const string RainbowFlag = "\U0001F3F3️‍\U0001F308";

    private static readonly string[] Sequences = [Grin, Family, Astronaut, Flag, Keycap, Heart, RainbowFlag];

    private static readonly TestTextSystem Text = new() { ColorGlyphs = true };

    private static TextLayout Lay(string text, float width = float.PositiveInfinity, int maxLines = 0, TextDirection direction = TextDirection.Auto)
    {
        var source = new StringTextSource();
        source.SetText(text);
        var layout = new TextLayout(source);
        layout.Layout(Text, new TextLayoutParams
        {
            Direction = direction,
            DefaultFont = new FontId(1),
            DefaultSize = Size,
            Lines = new LineOptions
            {
                MaxWidth = width,
                Wrapping = float.IsFinite(width) ? TextWrapping.Wrap : TextWrapping.NoWrap,
                Breaker = UnicodeTextBreaker.Instance,
                MaxLines = maxLines,
                Ellipsis = maxLines > 0,
                LineHeight = float.NaN,
                TabWidth = float.NaN,
            },
        });
        layout.AlignWidth = float.IsFinite(width) ? width : layout.Width;
        return layout;
    }

    [TestMethod]
    public void EverySequenceIsOneColourGlyph()
    {
        foreach (string sequence in Sequences)
        {
            TextLayout layout = Lay("a" + sequence + "b");
            ParagraphLayout p = layout.Paragraph(0);
            Assert.AreEqual(Advance + Size + Advance, layout.Width, sequence);
            int colour = 0;
            foreach (VisualRun run in p.RunsOf(p.LineAt(0)))
            {
                foreach (ShapedGlyph glyph in p.GlyphsOf(run))
                    colour += glyph.Font == TestTextSystem.ColorFont ? 1 : 0;
            }

            Assert.AreEqual(1, colour, sequence);
        }

        Assert.AreEqual(3 * Advance, Lay("❤︎").Width + Advance, "a heart with the text selector stays text");
    }

    [TestMethod]
    public void ABreakerGivenAfterShapingStillKeepsCaretStopsOutOfSequences()
    {
        // A label shaped without a breaker (no grapheme tables) that later becomes selectable: its paragraphs are
        // shaped again with the breaker, on the eager and the lazy paths.
        foreach (bool lazy in new[] { false, true })
        {
            string text = "a" + Family + "b";
            var source = new StringTextSource();
            source.SetText(lazy ? string.Join('\n', Enumerable.Repeat(text, 400)) : text);
            var layout = new TextLayout(source);
            TextLayoutParams Parameters(TextBreaker? breaker) => new()
            {
                DefaultFont = new FontId(1),
                DefaultSize = Size,
                Lines = new LineOptions { MaxWidth = float.PositiveInfinity, Breaker = breaker, LineHeight = float.NaN, TabWidth = float.NaN },
            };
            if (lazy)
                layout.SetViewRange(0, 100);
            layout.Layout(Text, Parameters(null));
            layout.Layout(Text, Parameters(UnicodeTextBreaker.Instance));
            layout.AlignWidth = layout.Width;
            int end = 1 + Family.Length;
            for (float x = Advance; x <= Advance + Size; x += 0.5f)
            {
                int index = layout.HitTest(new Point(x, 5), out _);
                Assert.IsTrue(index == 1 || index == end, $"lazy {lazy}: x {x} hit {index}");
            }
        }
    }

    [TestMethod]
    public void WrappingAndTheEllipsisNeverCutASequence()
    {
        string text = string.Concat(Enumerable.Repeat(Grin + Family + Flag + Keycap + Astronaut, 6));
        for (float width = 20; width <= 200; width += 3)
        {
            TextLayout wrapped = Lay(text, width);
            ParagraphLayout p = wrapped.Paragraph(0);
            for (int l = 0; l < p.LineCount; l++)
                Assert.IsTrue(UnicodeTextBreaker.Instance.IsGraphemeBoundary(text, p.LineAt(l).Start), $"width {width}: line {l} starts inside a sequence");

            TextLayout cut = Lay(text, width, maxLines: 1);
            LayoutLine line = cut.Paragraph(0).LineAt(0);
            Assert.IsTrue(UnicodeTextBreaker.Instance.IsGraphemeBoundary(text, line.ContentEnd), $"width {width}: the ellipsis cuts at {line.ContentEnd}");
            Assert.IsLessThanOrEqualTo(width, cut.Paragraph(0).LineAt(0).FullWidth, $"width {width}");
        }
    }

    [TestMethod]
    public void ATextFieldsCaretStepsOverWholeSequencesAndBackspaceDeletesOne()
    {
        string text = "a" + Family + Flag + Keycap + "b";
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(() => Column(field = TextField(text)), configure: p => ((TestTextSystem)p.TextSystem).ColorGlyphs = true);
        ui.Window.Click(field);
        field.Select(0, 0);
        int[] stops = [1, 1 + Family.Length, 1 + Family.Length + Flag.Length, text.Length - 1, text.Length];
        foreach (int stop in stops)
        {
            Assert.IsTrue(ui.Window.KeyDown(NamedKey.ArrowRight));
            Assert.AreEqual((stop, stop), field.Selection);
        }

        for (int i = stops.Length - 2; i >= 0; i--)
        {
            Assert.IsTrue(ui.Window.KeyDown(NamedKey.ArrowLeft));
            Assert.AreEqual((stops[i], stops[i]), field.Selection);
        }

        field.Select(1 + Family.Length, 1 + Family.Length);
        Assert.IsTrue(ui.Window.KeyDown(NamedKey.Backspace));
        Assert.AreEqual("a" + Flag + Keycap + "b", field.Text, "the whole family goes");

        // Clicking in the middle of the flag puts the caret before or after it, never between its two letters.
        ui.Settle();
        PolySprite flag = ui.Scene.PolySprites[0];
        ui.Window.Click(flag.Bounds.X + 3, flag.Bounds.Y + 4);
        Assert.AreEqual((1, 1), field.Selection);
        ui.Window.Click(flag.Bounds.Right - 3, flag.Bounds.Y + 4);
        Assert.AreEqual((1 + Flag.Length, 1 + Flag.Length), field.Selection);
    }
}
