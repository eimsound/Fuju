using Fuju.Platform;
using Fuju.Testing;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>
/// What the platform draws for a window itself (its frame and the material behind the content) follows the window's
/// theme, not the system's appearance: an application in dark on a light system gets a dark frame and material, so its
/// light text is not drawn on a light material.
/// </summary>
[TestClass]
public sealed class WindowAppearanceTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static readonly Backdrop Mica = new() { Windows = WindowsBackdrop.Mica, MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.WindowBackground) };

    [TestMethod]
    public void ADarkApplicationOnALightSystemAsksForADarkFrameAndMaterial()
    {
        AppTheme.Mode = ThemeMode.Dark;
        var platform = new TestPlatform { MaterialSupport = MaterialSupport.Full, Appearance = new SystemAppearance(IsDark: false) };
        WindowHost host = WindowHost.Open(platform, new Window("Dark", () => Text("x")) { Backdrop = Mica });
        platform.Windows[0].Settle();
        Assert.IsTrue(platform.Windows[0].IsDarkAppearance, "told before its first frame");
        host.Close();
    }

    [TestMethod]
    public void TheAppearanceFollowsTheApplicationsThemeAsItChanges()
    {
        var platform = new TestPlatform { Appearance = new SystemAppearance(IsDark: true) };
        WindowHost host = WindowHost.Open(platform, new Window("Follows", () => Text("x")) { Backdrop = Mica });
        TestWindow window = platform.Windows[0];
        window.Settle();
        Assert.IsTrue(window.IsDarkAppearance, "the system's, while the application follows it");

        AppTheme.Mode = ThemeMode.Light;
        window.Settle(60);
        Assert.IsFalse(window.IsDarkAppearance);

        platform.Appearance = new SystemAppearance(IsDark: false);
        AppTheme.Mode = ThemeMode.Dark;
        window.Settle(60);
        Assert.IsTrue(window.IsDarkAppearance);
        host.Close();
    }

    [TestMethod]
    public void TheSystemFlippingUnderAForcedThemeTellsThePlatformAgain()
    {
        // macOS follows the system where the two agree, so it must hear of a system change even if the theme's darkness
        // stays: forced dark on a dark system, then the system turns light.
        AppTheme.Mode = ThemeMode.Dark;
        var platform = new TestPlatform { Appearance = new SystemAppearance(IsDark: true) };
        WindowHost host = WindowHost.Open(platform, new Window("Forced", () => Text("x")) { Backdrop = Mica });
        TestWindow window = platform.Windows[0];
        window.Settle();
        int told = window.AppearanceRequests;
        platform.Appearance = new SystemAppearance(IsDark: false);
        window.Settle(60);
        Assert.IsGreaterThan(told, window.AppearanceRequests);
        Assert.IsTrue(window.IsDarkAppearance);
        host.Close();
    }

    [TestMethod]
    public void UITestSeesTheAppearanceOfItsWindow()
    {
        AppTheme.Mode = ThemeMode.Dark;
        using UITest ui = UITest.Mount(() => Text("x"), new Size(200, 100));
        Assert.IsTrue(ui.Window.IsDarkAppearance);
        AppTheme.Mode = ThemeMode.Light;
        ui.RunUntilIdle();
        Assert.IsFalse(ui.Window.IsDarkAppearance);
    }

    [TestMethod]
    public void ABareBlurBehindAWindowGetsTheTintOfItsTheme()
    {
        // A compositor's blur has no appearance of its own: the core clears to the acrylic tint of the window's theme.
        var blur = new Backdrop { Linux = LinuxBackdrop.Blur };
        AppTheme.Mode = ThemeMode.Dark;
        var platform = new TestPlatform { MaterialSupport = MaterialSupport.Blur };
        WindowHost host = WindowHost.Open(platform, new Window("Blur", () => Text("x")) { Backdrop = blur });
        TestWindow window = platform.Windows[0];
        window.Settle();
        Assert.AreEqual(Color.Rgb(0x2C, 0x2C, 0x2C).WithAlpha(0.96f), window.TestRenderer.LastClear, "dark: #2C2C2C at 0.96");

        AppTheme.Mode = ThemeMode.Light;
        window.Settle(60);
        Assert.AreEqual(Color.Rgb(0xFC, 0xFC, 0xFC).WithAlpha(0.85f), window.TestRenderer.LastClear, "light: #FCFCFC at 0.85");
        host.Close();
    }

    [TestMethod]
    public void APopupIsNotToldItsWindowsAppearance()
    {
        AppTheme.Mode = ThemeMode.Dark;
        StackLayout button = null!;
        using UITest ui = UITest.Mount(() => button = Button("Open", () => { }).Flyout(() => Text("Hello")), new Size(300, 200));
        ui.Click(button);
        Assert.IsTrue(ui.Window.IsDarkAppearance);
        Assert.IsNull(ui.Window.Popups[0].IsDarkAppearance, "its material request carries the theme");
    }
}
