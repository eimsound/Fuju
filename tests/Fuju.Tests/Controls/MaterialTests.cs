using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// System materials behind popups: what the core asks the platform for, how the shape follows the content as it enters,
/// and what the content paints when the platform draws the whole material, only a blur, or the solid fallback colour.
/// </summary>
[TestClass]
public sealed class MaterialTests
{
    private static Color LightFallback => Theme.Light.Get(FlyoutStyles.Background);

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

    [TestMethod]
    public void AFlyoutAsksForItsMaterialBehindTheContentInsideItsBorder()
    {
        using Harness ui = OpenFlyout(MaterialSupport.Full, out _);
        TestPopup popup = ui.Window.Popups[0];
        Node root = ui.Host.OpenPopupHosts[0].Root!;
        MaterialRequest m = popup.Material;
        Assert.AreEqual(FlyoutStyles.FlyoutBackdrop, m.Backdrop);
        float margin = FlyoutStyles.SurfaceMargin;
        float radius = Theme.Light.Get(FluentMetrics.OverlayCornerRadius) - 1;
        Assert.AreEqual(new Rect(margin + 1, margin + 1, root.Size.Width - 2, root.Size.Height - 2), m.Bounds, "the content inside its 1 px border, not the shadow margin");
        Assert.AreEqual(new CornerRadii(radius), m.Radii, "the fill's radii inside the border");
        Assert.AreEqual(1f, m.Opacity);
        Assert.IsFalse(m.IsDark);
        Assert.AreEqual(FluentAcrylic.Tint(dark: false), m.Tint, "AcrylicInAppFillColorDefaultBrush, light");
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
    public void WhenSupportGoesAwayTheMaterialIsTakenAwayAndTheFallbackPaintedAndBack()
    {
        using Harness ui = OpenFlyout(MaterialSupport.Full, out _);
        TestPopup popup = ui.Window.Popups[0];
        WindowHost host = ui.Host.OpenPopupHosts[0];
        AssertSameAsFullRepaint(popup, host, "with the material");

        ui.Platform.MaterialSupport = MaterialSupport.None; // Transparency effects turned off.
        ui.Pump();
        Assert.IsFalse(popup.Material.ShowsMaterial, "taken away");
        Assert.IsTrue(Paints(popup.TestRenderer.LastScene!, LightFallback));
        AssertSameAsFullRepaint(popup, host, "with the fallback");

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
        MaterialTint lightTint = FluentAcrylic.Tint(dark: false);
        Assert.IsTrue(Paints(popup.TestRenderer.LastScene!, lightTint.TintColor.WithAlpha(lightTint.LuminosityOpacity)), "light tint at the luminosity opacity");
        Assert.IsFalse(Paints(popup.TestRenderer.LastScene!, LightFallback));
        AssertSameAsFullRepaint(popup, ui.Host.OpenPopupHosts[0], "over a blur");
    }
}
