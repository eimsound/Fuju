using System.Runtime.Versioning;
using Fuju.Platform;
using Fuju.Theming;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;
using Microsoft.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// <see cref="WindowsPlatform.Appearance"/> against the settings read independently, and the reporting of changes.
/// Reading runs in session 0 too (the registry and <c>SystemParametersInfo</c> are per user, not per window station);
/// the broadcast test needs a real window. Nothing here changes a setting of the user's.
/// </summary>
[TestClass]
[SupportedOSPlatform("windows")]
public sealed unsafe class AppearanceTests
{
    [TestMethod]
    public void TheAppearanceMatchesTheUsersSettings()
    {
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            SystemAppearance appearance = platform.Appearance;

            using RegistryKey? personalize = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            bool dark = personalize?.GetValue("AppsUseLightTheme") is int light && light == 0;
            Assert.AreEqual(dark, appearance.IsDark, "dark follows AppsUseLightTheme");

            using RegistryKey? accent = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent");
            if (accent?.GetValue("AccentPalette") is byte[] { Length: >= 16 } palette)
            {
                Assert.AreEqual(Color.Rgb(palette[12], palette[13], palette[14]), appearance.AccentColor, "the accent is the palette's base entry");
                Assert.IsNotNull(appearance.AccentPalette, "the whole palette is reported");
                Assert.AreEqual(Color.Rgb(palette[16], palette[17], palette[18]), appearance.AccentPalette.Value.Dark1);
                Assert.AreEqual(Color.Rgb(palette[4], palette[5], palette[6]), appearance.AccentPalette.Value.Light2);
            }
            else
                Assert.IsNotNull(appearance.AccentColor, "without a palette the colorization colour is the accent");

            HIGHCONTRASTW contrast = new() { Size = (uint)sizeof(HIGHCONTRASTW) };
            Assert.AreNotEqual(0, User32.SystemParametersInfoW(User32.SPI_GETHIGHCONTRAST, contrast.Size, &contrast, 0));
            bool highContrast = (contrast.Flags & User32.HCF_HIGHCONTRASTON) != 0;
            Assert.AreEqual(highContrast, appearance.IsHighContrast);
            Assert.AreEqual(highContrast, appearance.HighContrastColors.HasValue, "the palette is reported only in high contrast");

            int animation = 1;
            Assert.AreNotEqual(0, User32.SystemParametersInfoW(User32.SPI_GETCLIENTAREAANIMATION, 0, &animation, 0));
            Assert.AreEqual(animation == 0, appearance.ReducesMotion);

            Assert.AreEqual(ScrollBarMode.AutoHide, appearance.ScrollBars, "scroll bars stay auto-hiding until a scroll bar asks");
            ((IPlatformScrollBarWatch)platform).WatchScrollBars();
            using RegistryKey? accessibility = Registry.CurrentUser.OpenSubKey(@"Control Panel\Accessibility");
            bool always = accessibility?.GetValue("DynamicScrollbars") is int dynamic && dynamic == 0;
            Assert.AreEqual(always ? ScrollBarMode.AlwaysShown : ScrollBarMode.AutoHide, platform.Appearance.ScrollBars, "scroll bars follow DynamicScrollbars once asked");
        });
    }

    [TestMethod]
    public void OnlyAnActualChangeIsReportedAndOnlyOnce()
    {
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            SystemAppearance current = new(IsDark: false);
            platform.ReadAppearance = () => current;
            int reports = 0;
            platform.ObserveAppearance(() => reports++);
            Assert.IsFalse(RegistryWatcher.IsWatching(platform), "the accessibility key is not watched until a scroll bar asks");
            ((IPlatformScrollBarWatch)platform).WatchScrollBars();
            Assert.IsTrue(RegistryWatcher.IsWatching(platform), "the accessibility key is watched while observing, once asked");

            platform.OnSystemSettingsChanged();
            Assert.AreEqual(0, reports, "a broadcast that changes nothing is not reported");

            current = new SystemAppearance(IsDark: true);
            platform.OnSystemSettingsChanged();
            platform.OnSystemSettingsChanged(); // The same broadcast, received by a second window.
            Assert.AreEqual(1, reports);

            platform.ObserveAppearance(null);
            current = new SystemAppearance(IsDark: false);
            platform.OnSystemSettingsChanged();
            Assert.AreEqual(1, reports, "nothing is reported once observation stops");
            Assert.IsFalse(RegistryWatcher.IsWatching(platform));
        });
    }

    [TestMethod]
    public void WatchingScrollBarsReportsWhenTheSettingIsAlwaysShown()
    {
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            platform.ReadAppearance = () => RegistryWatcher.IsWatching(platform)
                ? new SystemAppearance(IsDark: false) { ScrollBars = ScrollBarMode.AlwaysShown }
                : new SystemAppearance(IsDark: false);
            int reports = 0;
            platform.ObserveAppearance(() => reports++);
            Assert.AreEqual(0, reports);

            ((IPlatformScrollBarWatch)platform).WatchScrollBars();
            Assert.AreEqual(1, reports, "WatchScrollBars re-reads the appearance so AlwaysShown takes effect at once");
        });
    }

    [TestMethod]
    public void EachOfTheSettingBroadcastsReachesTheObserverThroughAWindow()
    {
        InteractiveSession.Require();
        uint[] broadcasts = [User32.WM_SETTINGCHANGE, User32.WM_SYSCOLORCHANGE, User32.WM_THEMECHANGED, User32.WM_DWMCOLORIZATIONCOLORCHANGED];
        int reports = 0;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new() { OpensWindowsInactive = true };
            bool dark = false;
            platform.ReadAppearance = () => new SystemAppearance(dark);
            platform.ObserveAppearance(() => reports++);
            Loop.Run(platform, () =>
            {
                Recorder events = new();
                IPlatformWindow window = platform.CreateWindow(new WindowOptions("Appearance", new Size(120, 80)), events);
                nint handle = platform.Windows[0].NativeWindow;
                foreach (uint message in broadcasts)
                {
                    dark = !dark;
                    NativeWindows.SendMessageW(handle, message, 0, 0);
                }
                window.Close();
                window.Dispose();
            });
        });
        Assert.AreEqual(broadcasts.Length, reports);
    }
    [TestMethod]
    public void TheTextScaleIsTheUsersTextSize()
    {
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            float scale = platform.Appearance.TextScale;
            Assert.IsTrue(scale is >= 1 and <= 2.25f, "UISettings.TextScaleFactor is documented as 1 to 2.25; read " + scale);

            // Checked against the value Settings writes (undocumented, so only a cross-check): a percentage, missing at 100 %.
            using RegistryKey? accessibility = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility");
            int percent = accessibility?.GetValue("TextScaleFactor") is int value ? value : 100;
            Assert.AreEqual(percent / 100f, scale, 0.005f, "the Text size setting");
        });
    }

    [TestMethod]
    public void TheTextSizeEventRereadsTheSettingsOnTheUiThread()
    {
        int reports = 0;
        int uiThread = 0, reportThread = -1;
        bool raised = false;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            float scale = 1;
            platform.ReadAppearance = () => new SystemAppearance(false) { TextScale = scale };
            platform.ObserveAppearance(() =>
            {
                reports++;
                reportThread = Environment.CurrentManagedThreadId;
                platform.Quit();
            });
            uiThread = Environment.CurrentManagedThreadId;
            Loop.Run(platform, () =>
            {
                scale = 1.5f;
                // The system raises the event on a thread of its own: the handler only posts the re-read.
                var raiser = new Thread(() => raised = Win32TextScale.RaiseForTest());
                raiser.Start();
                raiser.Join();
            });
            Assert.IsTrue(raised, "the handler is registered while observing");
            Assert.AreEqual(1.5f, platform.Appearance.TextScale);
            platform.ObserveAppearance(null);
            Assert.IsFalse(Win32TextScale.RaiseForTest(), "the handler is removed when observation stops");
        });
        Assert.AreEqual(1, reports, "one report of the change");
        Assert.AreEqual(uiThread, reportThread, "reported on the UI thread");
    }
}
