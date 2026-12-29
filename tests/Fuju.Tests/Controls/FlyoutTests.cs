using Fuju.Testing;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The flyout and what it needs from the popup contract: attachment, focus, Tab, dismissal.</summary>
[TestClass]
public sealed class FlyoutTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static TestPopup? Surface(Harness ui) => ui.Window.Popups.Count > 0 ? ui.Window.Popups[^1] : null;

    [TestMethod]
    public void AClickOpensTheFlyoutAboveItsTargetWithFocusInsideAndEscapeClosesIt()
    {
        StackLayout button = null!, first = null!;
        int clicks = 0;
        using var ui = Harness.Open(() => Column(
            Spacer().Height(150),
            button = Button("Open", () => clicks++).Flyout(() => Column(Text("Hello"), first = Button("First", () => { }), Button("Second", () => { })))));

        ui.Window.Click(button);
        ui.Pump();
        TestPopup popup = Surface(ui)!;
        Assert.AreEqual(1, clicks, "the button's own click still runs");
        Assert.AreEqual(PopupSide.Above, popup.Placement.Side, popup.Request.Anchor + " " + popup.Request.Size + " " + popup.Placement.Bounds);
        WindowHost host = ui.Host.OpenPopupHosts[0];
        Assert.AreEqual(first, host.FocusedNode, "focus goes to the first stop");
        Assert.AreEqual(button, ui.Host.FocusedNode, "the window keeps its own focus on the target");
        Assert.AreEqual(FlyoutStyles.SurfaceMargin, popup.Request.Margin);
        Assert.AreEqual(FlyoutStyles.TargetGap, popup.Request.Gap);

        // Tab stays inside.
        ui.Window.Tab();
        Assert.AreNotEqual(first, host.FocusedNode);
        ui.Window.Tab();
        Assert.AreEqual(first, host.FocusedNode, "Tab wraps inside the flyout");

        ui.Window.Press(Key.Escape);
        ui.Pump();
        Assert.IsNull(Surface(ui));
        Assert.AreEqual(button, ui.Host.FocusedNode, "the keyboard is back on the target");
        Assert.IsFalse(FlyoutBehaviour.Of(button)!.IsOpen);
    }

    [TestMethod]
    public void AFlyoutsOwnOptionsSetItsEdgeItsPaddingAndItsBounds()
    {
        StackLayout button = null!, content = null!;
        using var ui = Harness.Open(() => Column(
            Spacer().Height(150),
            button = Button("Open").Flyout(() => content = Stack().Width(600).Height(20),
                new FlyoutOptions { Placement = FlyoutPlacement.BottomEnd, Padding = new Insets(0), MaxWidth = 700, MinHeight = 200 })), 900, 600);
        ui.Window.Click(button);
        ui.Pump();
        TestPopup popup = Surface(ui)!;
        Assert.AreEqual(PopupSide.Below, popup.Request.Side);
        Assert.AreEqual(PopupAlignment.Trailing, popup.Request.Alignment);
        Node surface = ui.Host.OpenPopupHosts[0].Root!;
        Assert.AreEqual(600, content.BoundsInWindow.Width, "wider than the design's 456");
        Assert.AreEqual(200, surface.Size.Height);
        Assert.IsLessThanOrEqualTo(1, content.BoundsInWindow.X - surface.BoundsInWindow.X, "no padding inside the border");
    }

    [TestMethod]
    public void AFlyoutOpenedFromTheKeyboardShowsKeyboardFocusAndOneFromAPressDoesNot()
    {
        StackLayout button = null!, first = null!;
        using var ui = Harness.Open(() => Column(Spacer().Height(150),
            button = Button("Open").Flyout(() => Column(first = Button("First", () => { })))));
        ui.Window.Click(button);
        ui.Pump();
        Assert.IsFalse(first.InteractionState!.IsFocusVisible, "a press shows no focus visual");
        ui.Window.Press(Key.Escape);
        ui.Pump();

        ui.Window.Press(Key.Enter);
        ui.Pump();
        Assert.IsNotNull(Surface(ui));
        Assert.IsTrue(first.InteractionState!.IsFocusVisible, "the keyboard's modality carries into the popup");
    }
}
