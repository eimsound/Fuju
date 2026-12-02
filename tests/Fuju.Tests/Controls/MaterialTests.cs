using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// System materials behind popups: what the core asks the platform for (which material, behind which shape), how the
/// shape follows the content as it enters and resizes, and what the content paints when the platform draws the whole
/// material, only a blur, or nothing (the solid fallback colour), in light, dark and high contrast.
/// </summary>
[TestClass]
public sealed class MaterialTests
{
    private static readonly Color LightFallback = Color.Rgb(0xF9, 0xF9, 0xF9);

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static Harness OpenFlyout(MaterialSupport support, out StackLayout button, Func<Node>? content = null, float scale = 1)
    {
        StackLayout target = null!;
        Harness ui = Harness.Open(() => Column(Spacer().Height(200), target = Button("Open").Flyout(content ?? (() => Text("Hello"))).Width(120)),
            400, 400, scale, 8192, settle: true, configure: p => p.MaterialSupport = support);
        button = target;
        ui.Window.Click(button);
        ui.Pump();
        return ui;
    }

    private static bool Paints(Scene scene, Color color)
    {
        foreach (Quad quad in scene.Quads)
        {
            if (quad.Background == color)
                return true;
        }

        return false;
    }

    private static void AssertReplayEqualsRepaint(TestWindow window, WindowHost host, string what)
    {
        Scene scene = window.TestRenderer.LastScene!;
        Quad[] quads = scene.Quads.ToArray();
        Fuju.Graphics.ShadowPrimitive[] shadows = scene.Shadows.ToArray();
        host.InvalidatePaint();
        Assert.IsTrue(window.FrameAtSameTime(), what);
        Scene full = window.TestRenderer.LastScene!;
        CollectionAssert.AreEqual(full.Quads.ToArray(), quads, what + ": quads");
        CollectionAssert.AreEqual(full.Shadows.ToArray(), shadows, what + ": shadows");
    }

    [TestMethod]
    public void AFlyoutAsksForItsMaterialBehindTheContentInsideItsBorder()
    {
        using Harness ui = OpenFlyout(MaterialSupport.Full, out _);
        TestPopup popup = ui.Window.Popups[0];
        Node root = ui.Host.OpenPopupHosts[0].Root!;
        MaterialRequest m = popup.Material;
        Assert.AreEqual(FlyoutStyles.FlyoutBackdrop, m.Backdrop);
        float margin = FlyoutStyles.SurfaceMargin;
        Assert.AreEqual(new Rect(margin + 1, margin + 1, root.Size.Width - 2, root.Size.Height - 2), m.Bounds, "the content inside its 1 px border, not the shadow margin");
        Assert.AreEqual(new CornerRadii(8 - 1), m.Radii, "the fill's radii inside the border");
        Assert.AreEqual(1f, m.Opacity);
        Assert.IsFalse(m.IsDark);
        Assert.AreEqual(new MaterialTint(Color.Rgb(0xFC, 0xFC, 0xFC), 0, 0.85f), m.Tint, "AcrylicInAppFillColorDefaultBrush, light");
        Assert.IsFalse(Paints(popup.TestRenderer.LastScene!, LightFallback), "the material replaces the fallback fill");
        Assert.IsTrue(Paints(popup.TestRenderer.LastScene!, default) || popup.TestRenderer.LastScene!.Quads.Length > 0);
    }

    [TestMethod]
    public void WithoutSupportNothingIsAskedAndTheFallbackColourIsPainted()
    {
        using Harness ui = OpenFlyout(MaterialSupport.None, out _);
        TestPopup popup = ui.Window.Popups[0];
        Assert.AreEqual(0, popup.MaterialRequests);
        Assert.IsFalse(popup.Material.ShowsMaterial);
        Assert.IsTrue(Paints(popup.TestRenderer.LastScene!, LightFallback), "#F9F9F9, AcrylicInAppFillColorDefaultBrush's fallback");
    }

    [TestMethod]
    public void TheMaterialFollowsTheContentAsItSlidesAndFadesIn()
    {
        StackLayout button = null!;
        using Harness ui = Harness.Open(() => Column(Spacer().Height(200), button = Button("Open").Flyout(() => Text("Hello"))),
            400, 400, configure: p => p.MaterialSupport = MaterialSupport.Full);
        ui.Window.Click(button);
        ui.Platform.DrainPosted();
        ui.Window.Frame();
        TestPopup popup = ui.Window.Popups[0];
        popup.Frame();
        popup.Frame();
        MaterialRequest early = popup.Material;
        Assert.AreEqual(FlyoutStyles.FlyoutBackdrop, early.Backdrop);
        Assert.AreEqual(0f, early.Opacity, "TAS_SHOWPOPUP: the content is transparent for its first 83 ms, and so is the material");
        for (int i = 0; i < 6; i++)
            popup.Frame();
        Assert.IsGreaterThan(0f, popup.Material.Opacity, "then it fades in with the content");
        Assert.IsLessThan(1f, popup.Material.Opacity);
        ui.Pump();
        MaterialRequest rest = popup.Material;
        Assert.AreEqual(1f, rest.Opacity);
        Assert.IsGreaterThan(rest.Bounds.Y, early.Bounds.Y, "a flyout above its target enters from below, towards the target");
        Assert.IsGreaterThan(2, popup.MaterialRequests, "one request per frame of the entrance");

        int requests = popup.MaterialRequests;
        ui.Settle();
        Assert.AreEqual(requests, popup.MaterialRequests, "nothing is sent again while nothing changes");
    }

    [TestMethod]
    public void AMenusMaterialSlidesInAtFullStrengthAndADropDownsIsThereAtOnce()
    {
        StackLayout menu = null!;
        ComboBoxNode<string, string> box = null!;
        using Harness ui = Harness.Open(() => Column(menu = Button("Menu").MenuFlyout(MenuFlyoutItem("One", () => { }), MenuFlyoutItem("Two", () => { })),
            box = ComboBox(() => "A", _ => { }, ["A", "B"])), 400, 400, configure: p => p.MaterialSupport = MaterialSupport.Full);
        ui.Window.Click(menu);
        ui.Platform.DrainPosted();
        ui.Window.Frame();
        TestPopup popup = ui.Window.Popups[0];
        popup.Frame();
        popup.Frame();
        MaterialRequest sliding = popup.Material;
        Assert.AreEqual(1f, sliding.Opacity, "MenuPopupThemeTransition slides without a fade");
        ui.Pump();
        Assert.AreNotEqual(sliding.Bounds.Y, popup.Material.Bounds.Y, "and the material slides with the menu");
        ui.Window.Press(Key.Escape);
        ui.Pump();

        ui.Window.Click(box);
        ui.Platform.DrainPosted();
        ui.Window.Frame();
        TestPopup list = ui.Window.Popups[0];
        list.Frame();
        Assert.AreEqual(1f, list.Material.Opacity, "a drop-down's list is opaque at once (SplitOpenThemeAnimation)");
    }

    [TestMethod]
    public void TheMaterialFollowsTheContentWhenItResizes()
    {
        var text = new Signal<string>("Short");
        using Harness ui = OpenFlyout(MaterialSupport.Full, out _, () => Text(() => text.Value));
        TestPopup popup = ui.Window.Popups[0];
        float before = popup.Material.Bounds.Width;
        text.Value = "A much longer line of text";
        ui.Pump();
        Node root = ui.Host.OpenPopupHosts[0].Root!;
        Assert.IsGreaterThan(before, popup.Material.Bounds.Width);
        Assert.AreEqual(root.Size.Width - 2, popup.Material.Bounds.Width);
    }

    [TestMethod]
    public void WhenSupportGoesAwayTheMaterialIsTakenAwayAndTheFallbackPaintedAndBack()
    {
        using Harness ui = OpenFlyout(MaterialSupport.Full, out _);
        TestPopup popup = ui.Window.Popups[0];
        WindowHost host = ui.Host.OpenPopupHosts[0];
        AssertReplayEqualsRepaint(popup, host, "with the material");

        ui.Platform.MaterialSupport = MaterialSupport.None; // Transparency effects turned off.
        ui.Pump();
        Assert.IsFalse(popup.Material.ShowsMaterial, "taken away");
        Assert.IsTrue(Paints(popup.TestRenderer.LastScene!, LightFallback));
        AssertReplayEqualsRepaint(popup, host, "with the fallback");

        ui.Platform.MaterialSupport = MaterialSupport.Full;
        ui.Pump();
        Assert.AreEqual(FlyoutStyles.FlyoutBackdrop, popup.Material.Backdrop, "back");
        Assert.IsFalse(Paints(popup.TestRenderer.LastScene!, LightFallback));
    }

    [TestMethod]
    public void ABareBlurGetsTheAcrylicTintPaintedOverItByTheCore()
    {
        using Harness ui = OpenFlyout(MaterialSupport.Blur, out _);
        TestPopup popup = ui.Window.Popups[0];
        Assert.AreEqual(FlyoutStyles.FlyoutBackdrop, popup.Material.Backdrop);
        Assert.IsTrue(Paints(popup.TestRenderer.LastScene!, Color.Rgb(0xFC, 0xFC, 0xFC).WithAlpha(0.85f)), "#FCFCFC at the luminosity opacity");
        Assert.IsFalse(Paints(popup.TestRenderer.LastScene!, LightFallback));
        AssertReplayEqualsRepaint(popup, ui.Host.OpenPopupHosts[0], "over a blur");
    }

    [TestMethod]
    public void InDarkThemesTheRequestCarriesTheDarkTint()
    {
        AppTheme.Mode = ThemeMode.Dark;
        using Harness ui = OpenFlyout(MaterialSupport.Full, out _);
        MaterialRequest m = ui.Window.Popups[0].Material;
        Assert.IsTrue(m.IsDark);
        Assert.AreEqual(new MaterialTint(Color.Rgb(0x2C, 0x2C, 0x2C), 0.15f, 0.96f), m.Tint, "AcrylicInAppFillColorDefaultBrush, dark");
    }

    [TestMethod]
    public void InHighContrastThereIsNoMaterialButTheWindowColour()
    {
        StackLayout button = null!;
        using Harness ui = Harness.Open(() => Column(Spacer().Height(200), button = Button("Open").Flyout(() => Text("Hello"))),
            400, 400, configure: p =>
            {
                p.MaterialSupport = MaterialSupport.Full;
                p.Appearance = new SystemAppearance(IsDark: true, IsHighContrast: true);
            });
        ui.Window.Click(button);
        ui.Pump();
        TestPopup popup = ui.Window.Popups[0];
        WindowHost host = ui.Host.OpenPopupHosts[0];
        Assert.AreEqual(ThemeVariant.HighContrast, host.Theme.Variant);
        Assert.AreEqual(0, popup.MaterialRequests);
        Assert.IsTrue(Paints(popup.TestRenderer.LastScene!, host.Theme.HighContrastColors.Window), "solid system Window colour");
    }

    [TestMethod]
    public void MenusSubmenusDropDownsAndTooltipsAskForTheirMaterials()
    {
        StackLayout menu = null!, tip = null!;
        ComboBoxNode<string, string> box = null!;
        using Harness ui = Harness.Open(() => Column(
            menu = Button("Menu").MenuFlyout(MenuFlyoutItem("One", () => { }), MenuFlyoutSubItem("More", MenuFlyoutItem("Two", () => { }))),
            box = ComboBox(() => "A", _ => { }, ["A", "B"]),
            tip = Button("Tip", () => { }).ToolTip("Help")), 500, 500, configure: p => p.MaterialSupport = MaterialSupport.Full);

        ui.Window.Click(menu);
        ui.Pump();
        Assert.AreEqual(FlyoutStyles.MenuBackdrop, ui.Window.Popups[0].Material.Backdrop);
        ((MenuLevel)ui.Host.OpenPopupHosts[0].Root!.InteractionState!.Semantics!).Items[1].Focus(); // "More".
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Pump();
        TestPopup sub = ui.Window.Popups[0].Popups[0];
        Assert.AreEqual(FlyoutStyles.MenuBackdrop, sub.Material.Backdrop, "a submenu as its menu");
        ui.Window.Press(Key.Escape);
        ui.Pump();
        ui.Window.Press(Key.Escape);
        ui.Pump();
        Assert.IsEmpty(ui.Window.Popups);

        ui.Window.Click(box);
        ui.Pump();
        Assert.AreEqual(FlyoutStyles.FlyoutBackdrop, ui.Window.Popups[0].Material.Backdrop, "a drop-down's list");
        ui.Window.Press(Key.Escape);
        ui.Pump();

        Assert.AreEqual(ToolTipStyles.Backdrop, ToolTipBehaviour.Of(tip)!.Popup.Options.Backdrop, "WinUI's ToolTip has acrylic (ToolTipBackgroundBrush)");
        Assert.AreEqual(WindowsMaterial.Acrylic, ToolTipStyles.Backdrop.Windows.Material);
        Assert.AreEqual(MacVisualEffectMaterial.ToolTip, ToolTipStyles.Backdrop.MacOS.Material);
    }

    [TestMethod]
    public void AnOpaquePopupHasNoMaterial()
    {
        using Harness ui = Harness.Open(() => Column(ShowPopup(() => true, () => Text("x").Background(Color.Rgb(1, 2, 3)),
            new PopupOptions { Opaque = true, Backdrop = FlyoutStyles.FlyoutBackdrop })), 300, 300, configure: p => p.MaterialSupport = MaterialSupport.Full);
        ui.Pump();
        Assert.AreEqual(0, ui.Window.Popups[0].MaterialRequests);
    }

    [TestMethod]
    public void MirroredTheShapeIsTheSame()
    {
        StackLayout button = null!;
        using Harness ui = Harness.Open(() => Column(Spacer().Height(200), button = Button("Open").Flyout(() => Text("Hello"))).Direction(LayoutDirection.RightToLeft),
            400, 400, configure: p => p.MaterialSupport = MaterialSupport.Full);
        ui.Window.Click(button);
        ui.Pump();
        Node root = ui.Host.OpenPopupHosts[0].Root!;
        float margin = FlyoutStyles.SurfaceMargin;
        Assert.AreEqual(new Rect(margin + 1, margin + 1, root.Size.Width - 2, root.Size.Height - 2), ui.Window.Popups[0].Material.Bounds);
    }

    [TestMethod]
    public void StartAndEndRadiiAreResolvedInTheContentsDirection()
    {
        using Harness ui = Harness.Open(() => Column(ShowPopup(() => true,
            () => Text("x").Width(80).Height(40).Background(Color.Rgb(1, 2, 3)).CornerRadius(new RelativeCornerRadii(8, 0, 0, 2)),
            new PopupOptions { Backdrop = FlyoutStyles.FlyoutBackdrop, Margin = 10 })).Direction(LayoutDirection.RightToLeft),
            300, 300, configure: p => p.MaterialSupport = MaterialSupport.Full);
        ui.Pump();
        CornerRadii radii = ui.Window.Popups[0].Material.Radii;
        Assert.AreEqual(new CornerRadii(0, 8, 2, 0), radii, "top-start is top-right and bottom-start bottom-right in right-to-left content");
    }

    [TestMethod]
    public void HoveringAMenuWithAMaterialAllocatesNothingAndSendsNothing()
    {
        StackLayout button = null!;
        using Harness ui = Harness.Open(() => Column(button = Button("Menu").MenuFlyout(
            MenuFlyoutItem("One", () => { }), MenuFlyoutItem("Two", () => { }), MenuFlyoutItem("Three", () => { }))), 400, 400, configure: p => p.MaterialSupport = MaterialSupport.Full);
        ui.Window.Click(button);
        ui.Pump();
        TestPopup popup = ui.Window.Popups[0];
        WindowHost host = ui.Host.OpenPopupHosts[0];
        var level = (MenuLevel)host.Root!.InteractionState!.Semantics!;
        Point a = UITest.CenterOf(level.Items[0]), b = UITest.CenterOf(level.Items[2]);
        int requests = popup.MaterialRequests;
        long bytes = 0;
        for (int pass = 0; pass < 3; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++)
            {
                popup.Move(a.X, a.Y);
                popup.Settle(60);
                popup.Move(b.X, b.Y);
                popup.Settle(60);
            }

            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.AreEqual(0, bytes, "hover frames over a material");
        Assert.AreEqual(requests, popup.MaterialRequests, "the shape did not change");
        AssertReplayEqualsRepaint(popup, host, "an item under the pointer over the material");
    }

    [TestMethod]
    public void AnApplicationAssertsTheMaterialThroughUITest()
    {
        using UITest ui = UITest.Mount(() => Column(Button("Edit").MenuFlyout(MenuFlyoutItem("Copy", () => { }))),
            new TestOptions { MaterialSupport = MaterialSupport.Full });
        ui.Click(ui.FindByText("Edit"));
        PopupNode popup = MenuBehaviour.Of(ui.FindByText("Edit").Parent!)!.Popup;
        Assert.AreEqual(FlyoutStyles.MenuBackdrop, ui.MaterialOf(popup).Backdrop);
        ui.MaterialSupport = MaterialSupport.None;
        Assert.IsFalse(ui.MaterialOf(popup).ShowsMaterial, "transparency effects off: the fallback colour");
    }
}
