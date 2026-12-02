using Fuju.Testing;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The flyout and what it needs from the popup contract: attachment, focus, Tab, dismissal, margin pass-through.</summary>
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
        Assert.IsNull(Surface(ui));

        ui.Window.Click(button);
        ui.Pump();
        TestPopup popup = Surface(ui)!;
        Assert.AreEqual(1, clicks, "the button's own click still runs");
        Assert.AreEqual(PopupSide.Above, popup.Placement.Side, popup.Request.Anchor + " " + popup.Request.Size + " " + popup.Placement.Bounds);
        Assert.IsTrue(popup.IsShown);
        WindowHost host = ui.Host.OpenPopupHosts[0];
        Assert.AreEqual(first, host.FocusedNode, "focus goes to the first stop");
        Assert.AreEqual(button, ui.Host.FocusedNode, "the window keeps its own focus on the target");
        Assert.IsTrue(ui.Window.IsFocused);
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
        Assert.IsFalse(((FlyoutBehaviour)button.InteractionState!.Semantics!).IsOpen);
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

    [TestMethod]
    public void APressOutsideDismissesAndDoesNothingElse()
    {
        StackLayout button = null!, other = null!;
        int otherClicks = 0;
        using var ui = Harness.Open(() => Column(Spacer().Height(150),
            button = Button("Open").Flyout(() => Text("Hi")),
            other = Button("Other", () => otherClicks++)));
        ui.Window.Click(button);
        ui.Pump();
        ui.Window.Click(other);
        ui.Pump();
        Assert.IsNull(Surface(ui));
        Assert.AreEqual(0, otherClicks, "the dismissing press is swallowed, as in WinUI");
    }

    [TestMethod]
    public void BelowStartPlacementAndMirroring()
    {
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(Row(Spacer().Width(100),
            button = Button("Open").Flyout(() => Text("Hi").Width(150), FlyoutPlacement.BottomStart))).Direction(LayoutDirection.RightToLeft));
        ui.Window.Click(button);
        ui.Pump();
        TestPopup popup = Surface(ui)!;
        Assert.AreEqual(PopupSide.Below, popup.Placement.Side);
        Rect anchor = popup.Request.Anchor;
        Assert.AreEqual(anchor.Right, popup.Placement.Bounds.Right, 0.5f, anchor + " " + popup.Placement.Bounds + "start-aligned is right-aligned when mirrored");
    }

    [TestMethod]
    public void TheContentEntersFromTheTarget()
    {
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(Spacer().Height(150), button = Button("Open").Flyout(() => Text("Hi"))));
        ui.Window.Click(button);
        ui.Platform.DrainPosted();
        Reactive.Flush();
        ui.Window.Frame();
        TestPopup popup = Surface(ui)!;
        popup.Frame();
        WindowHost host = ui.Host.OpenPopupHosts[0];
        Node presenter = host.Root!;
        Assert.IsGreaterThan(0f, presenter.StyleDataOrNull!.Current.Translation.Y, "the first frame shows it shifted towards the target (it opens above)");

        // Windows' TAS_SHOWPOPUP: the fade starts 83 ms in and lasts 83 ms; the slide lasts 367 ms.
        for (int i = 0; i < 4; i++)
            popup.Frame(); // 64 ms
        Assert.AreEqual(0f, presenter.StyleDataOrNull!.Current.Opacity, 0.001f, "still transparent before 83 ms");
        for (int i = 0; i < 4; i++)
            popup.Frame(); // 128 ms
        Assert.IsGreaterThan(0f, presenter.StyleDataOrNull!.Current.Opacity, "fading in");
        for (int i = 0; i < 4; i++)
            popup.Frame(); // 192 ms
        Assert.AreEqual(1f, presenter.StyleDataOrNull!.Current.Opacity, 0.001f, "opaque after 166 ms");
        Assert.IsGreaterThan(0f, presenter.StyleDataOrNull!.Current.Translation.Y, "still sliding");
        ui.Settle();
        Assert.AreEqual(0f, presenter.StyleDataOrNull!.Current.Translation.Y);
        Assert.AreEqual(1f, presenter.StyleDataOrNull!.Current.Opacity);
    }
}
