using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Input;

/// <summary>A node kept alive only to play its exit animation is out of reach of Tab and of shortcuts.</summary>
[TestClass]
public sealed class ExitingInputTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static StackLayout Item() => Stack().Width(20).Height(20).Focusable();

    [TestMethod]
    public void TabSkipsAnExitingNode()
    {
        var shown = new Signal<bool>(true);
        StackLayout a = Item(), c = Item();
        StackLayout leaving = null!;
        using var ui = Harness.Open(() => Column(a, Show(() => shown.Value, () => leaving = Item()
            .Exit(s => s.Opacity(0), FluentMotion.ControlFaster)), c));
        a.Focus();
        ui.Window.Tab();
        Assert.AreSame(leaving, ui.Host.FocusedNode);

        shown.Value = false;
        ui.Window.Frame();
        Assert.IsTrue(leaving.IsExiting);

        a.Focus();
        ui.Window.Tab();
        Assert.AreSame(c, ui.Host.FocusedNode, "Tab passes the exiting node.");
    }

    [TestMethod]
    public void AShortcutOnAnExitingNodeOrInsideOneDoesNotFire()
    {
        var shown = new Signal<bool>(true);
        int own = 0, nested = 0;
        StackLayout leaving = null!;
        using var ui = Harness.Open(() => Column(Item(), Show(() => shown.Value, () => leaving = Stack(
                Stack().Shortcut(new KeyChord('n', KeyModifiers.Control), () => nested++))
            .Shortcut(new KeyChord('o', KeyModifiers.Control), () => own++)
            .Exit(s => s.Opacity(0), FluentMotion.ControlFaster))));
        Assert.IsTrue(ui.Window.KeyDown('o', KeyModifiers.Control));
        Assert.IsTrue(ui.Window.KeyDown('n', KeyModifiers.Control));

        shown.Value = false;
        ui.Window.Frame();
        Assert.IsTrue(leaving.IsExiting);
        Assert.IsFalse(ui.Window.KeyDown('o', KeyModifiers.Control), "the exiting node's own shortcut");
        Assert.IsFalse(ui.Window.KeyDown('n', KeyModifiers.Control), "a shortcut inside the exiting node");
        Assert.AreEqual(1, own);
        Assert.AreEqual(1, nested);
    }

    [TestMethod]
    public void ARemovedOverlayWithAnExitStaysPassiveUntilItEnds()
    {
        int under = 0, over = 0;
        StackLayout behind = null!;
        using var ui = Harness.Open(() => behind = Stack().Width(100).Height(100).Focusable().Clickable(() => under++));
        behind.Focus();
        StackLayout overlay = Stack().Focusable().Clickable(() => over++).Exit(s => s.Opacity(0), FluentMotion.ControlFaster);
        ui.Host.ShowOverlay(overlay, modal: true);
        ui.Window.Frame();
        overlay.Focus();

        ui.Host.RemoveOverlay(overlay);
        ui.Window.Frame();
        Assert.IsTrue(overlay.IsMounted && overlay.IsExiting, "still painted");
        Assert.AreSame(behind, ui.Host.FocusedNode);
        ui.Window.Click(10, 10);
        Assert.AreEqual((1, 0), (under, over), "input goes to what is behind it");

        ui.Settle();
        Assert.IsFalse(overlay.IsMounted);
        Assert.AreEqual(0, ui.Host.OverlayRoots.Length);
    }
}
