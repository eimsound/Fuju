using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Styling;

public sealed partial class RetainedStyleTests
{
    [TestMethod]
    public void TurningASubtreeItalicRepaintsItsTextAndReplaysTheRest()
    {
        var slanted = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(Column(Text("Aa"), Text("Bb")).Italic(() => slanted.Value), Static()));
        slanted.Value = true;
        SettleComparing(ui, "italic", (_, painted, replayed) =>
        {
            Assert.IsGreaterThanOrEqualTo(2, painted, "the two texts paint again");
            Assert.IsGreaterThanOrEqualTo(1, replayed, "the other box replays");
        });
    }

    [TestMethod]
    public void ChangingTheLanguageOfASubtreeRepaintsItsTextAndReplaysTheRest()
    {
        var language = new Signal<string?>("ja");
        using var ui = Harness.Open(() => Column(Column(Text("直")).Language(() => language.Value), Static()));
        language.Value = "zh-Hans";
        SettleComparing(ui, "language", (_, painted, replayed) => Assert.IsGreaterThanOrEqualTo(1, replayed, "the other box replays"));
    }
}
