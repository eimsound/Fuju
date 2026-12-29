using Fuju.Fluent;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class ExpanderChevronTests
{
    [TestMethod]
    public void AChevronWithNoHeaderTurnsOverWithItsState()
    {
        var open = new Signal<bool>(false);
        Node chevron = null!;
        using var ui = Harness.Open(() => Column(chevron = ExpanderChevron(() => open.Value)));
        var node = (ExpanderChevronNode)chevron;
        open.Value = true;
        Step(ui, 1);
        Assert.IsTrue(node.IsAnimating);
        Finish(ui);
        Assert.AreEqual((180f, 0f), node.Pose);
    }
}
