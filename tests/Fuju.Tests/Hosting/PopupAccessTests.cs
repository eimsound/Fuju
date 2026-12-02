using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>Popups that their content closes, tracked anchors and sides, and nodes' bounds in their window.</summary>
[TestClass]
public sealed class PopupAccessTests
{
    [TestMethod]
    public void AFlyoutsContentClosesItsOwnFlyoutAndAButtonOpensItWithoutAnAction()
    {
        StackLayout options = null!;
        PopupNode? current = null;
        using var ui = UITest.Mount(() => Column(
            options = Button("Options").Flyout(() => Button("Done", () =>
            {
                current = PopupNode.Current;
                current?.Close();
            }))), new Size(400, 400));

        ui.Click(options);
        FlyoutBehaviour flyout = FlyoutBehaviour.Of(options)!;
        Assert.IsTrue(flyout.IsOpen);
        ui.Click(ui.FindByText("Done"));
        ui.RunUntilIdle();
        Assert.IsNotNull(current);
        Assert.IsFalse(flyout.IsOpen, "the flyout heard of the dismissal");
        Assert.IsFalse(current.IsOpen);

        ui.Click(options);
        Assert.IsTrue(flyout.IsOpen, "and opens again");
    }

    [TestMethod]
    public void ClosingAShownPopupFromCodeCallsDismissed()
    {
        var open = new Signal<bool>(true);
        PopupNode popup = null!;
        Node inside = null!;
        using var ui = UITest.Mount(() => Column(popup = ShowPopup(() => open.Value, () => inside = Stack().Width(20).Height(20),
            new PopupOptions { Dismissed = () => open.Value = false })), new Size(200, 200));

        Assert.IsTrue(popup.IsOpen);
        Assert.AreSame(popup, PopupNode.Of(inside));
        popup.Close();
        ui.RunUntilIdle();
        Assert.IsFalse(open.Value);
        Assert.IsFalse(popup.IsOpen);
    }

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

    [TestMethod]
    public void BoundsInWindowFollowScrollingAndRightToLeftLayout()
    {
        StackLayout item = null!;
        ScrollViewNode scroll = null!;
        using var ui = UITest.Mount(() => Column(
            Stack().Height(10),
            scroll = ScrollView(Column(Stack().Height(200), item = Stack().Width(40).Height(20))).Height(100)), new Size(300, 300));

        Assert.AreEqual(new Rect(0, 210, 40, 20), item.BoundsInWindow);
        Assert.AreEqual(UITest.BoundsOf(item), item.BoundsInWindow);
        scroll.ScrollTo(0, 100);
        ui.RunUntilIdle();
        Assert.AreEqual(110, item.BoundsInWindow.Y, "scrolled up by 100");

        ui.Host.AppWindow.Direction = LayoutDirection.RightToLeft;
        ui.RunUntilIdle();
        Assert.AreEqual(300 - 40, item.BoundsInWindow.X, "mirrored: at the right edge");
    }
}
