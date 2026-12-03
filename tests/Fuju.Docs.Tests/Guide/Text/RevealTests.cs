using Fuju;
using Fuju.Testing;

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
}
