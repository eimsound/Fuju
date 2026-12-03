using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>Popups that their content closes, tracked anchors and sides, and nodes' bounds in their window.</summary>
[TestClass]
public sealed class PopupAccessTests
{
    [TestMethod]
    public void TheAnchorNodeAndTheSideAreTracked()
    {
        var anchor = new Signal<int>(0);
        var above = new Signal<bool>(false);
        StackLayout first = null!, second = null!;
        PopupNode popup = null!;
        using var ui = UITest.Mount(() => Column(
            first = Stack().Width(50).Height(20),
            Stack().Height(100),
            second = Stack().Width(50).Height(20),
            popup = ShowPopup(() => true, () => Stack().Width(30).Height(30), new PopupOptions
            {
                AnchorNode = () => anchor.Value == 0 ? first : second,
                UseAlternatePlacement = () => above.Value,
                AlternateDirection = PopupDirection.Above,
            })), new Size(300, 400));

        TestPopup platformPopup = ui.Window.Popups.Single();
        Assert.AreEqual(first.BoundsInWindow, platformPopup.Request.Anchor);
        Assert.AreEqual(PopupSide.Below, popup.Side);

        anchor.Value = 1;
        ui.RunUntilIdle();
        Assert.AreEqual(second.BoundsInWindow, platformPopup.Request.Anchor);

        above.Value = true;
        ui.RunUntilIdle();
        Assert.AreEqual(PopupSide.Above, platformPopup.Request.Side);
        Assert.AreEqual(PopupSide.Above, popup.Side);
    }
}
