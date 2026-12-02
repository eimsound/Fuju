using Fuju;
using Fuju.Testing;
using static Fuju.UI;

namespace TextGuide.Tests;

[TestClass]
public sealed class RevealTests
{
    private static Pixel FirstLetter(UITest ui)
    {
        Rect bounds = UITest.BoundsOf(ui.FindByTestId("answer"));
        return ui.Capture()[(int)bounds.X + 3, (int)bounds.Y + 8];
    }

    // snippet: test-reveal
    [TestMethod]
    public void NewTextFadesInAndTheEffectEnds()
    {
        using var ui = UITest.Mount(() => new StreamedAnswer());
        Pixel blank = FirstLetter(ui);
        var answer = ui.FindByTestId<TextNode>("answer");

        ui.Find<StreamedAnswer>().Append("Hello");
        ui.AdvanceTime(TimeSpan.FromMilliseconds(64));
        Pixel fading = FirstLetter(ui);
        Assert.IsTrue(answer.HasActiveEffects);

        ui.RunAnimations(); // Returns when the effect has ended.
        Pixel shown = FirstLetter(ui);
        Assert.IsFalse(answer.HasActiveEffects);
        Assert.IsTrue(fading.R < blank.R && fading.R > shown.R, "part of the way in");
    }
    // endsnippet: test-reveal

    [TestMethod]
    public void AWordStaggerTakesOneStaggerPerWordAndALineStaggerOnePerLine()
    {
        TextNode text = null!;
        using var ui = UITest.Mount(() => Column(text = Text("Words appear one by one").Wrap().Width(80)));
        text.Reveal(0, text.Content.Length, Staggers.WordByWord);
        TimeSpan took = ui.RunAnimations();
        Assert.IsTrue(took >= TimeSpan.FromMilliseconds(300 + (4 * 60)) && took < TimeSpan.FromMilliseconds(300 + (5 * 60)), "five words: " + took);

        int lines = text.LineCount;
        Assert.IsGreaterThan(1, lines);
        text.Reveal(0, text.Content.Length, Staggers.LineByLine);
        took = ui.RunAnimations();
        Assert.IsTrue(took >= TimeSpan.FromMilliseconds(400 + ((lines - 1) * 150)) && took < TimeSpan.FromMilliseconds(400 + (lines * 150)), lines + " lines: " + took);
        Assert.IsFalse(text.HasActiveEffects);
    }

    [TestMethod]
    public void TheCustomEffectEndsInTheTextsOwnLook()
    {
        TextNode text = null!;
        using var ui = UITest.Mount(() => text = Text("Hi 😀"));
        Pixel before = ui.Capture()[3, 8];
        text.Reveal(0, text.Content.Length, new DropIn());
        ui.AdvanceTime(TimeSpan.FromMilliseconds(16));
        Assert.AreNotEqual(before, ui.Capture()[3, 8], "the first frame shows the start");
        TimeSpan took = ui.RunAnimations();
        Assert.IsTrue(took >= TimeSpan.FromMilliseconds(300) && took < TimeSpan.FromMilliseconds(500), took.ToString());
        Assert.AreEqual(before, ui.Capture()[3, 8]);
        Assert.IsFalse(text.HasActiveEffects);
    }
}
