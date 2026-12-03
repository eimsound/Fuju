using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// <see cref="WindowsPlatform.Appearance"/> against the settings read independently, and the reporting of changes.
/// Reading runs in session 0 too (the registry and <c>SystemParametersInfo</c> are per user, not per window station);
/// the broadcast test needs a real window. Nothing here changes a setting of the user's.
/// </summary>
[TestClass]
public sealed unsafe class AppearanceTests
{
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
