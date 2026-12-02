using Fuju.Imaging;
using Fuju.Linux.Tests.Windowing;
using Fuju.Linux.Wayland;
using static Fuju.UI;

namespace Fuju.Linux.Tests.EndToEnd;

/// <summary>
/// An application in the tray, run with <see cref="App.Run"/> on headless sway with <see cref="StatusNotifierStandIn"/>
/// as the desktop's watcher and host on a private bus: the window closes to hidden and the icon's activation brings it
/// back with the host's activation token; and an application kept running by its icon
/// (<see cref="TrayIcon.KeepsApplicationRunning"/>) runs on after its window closed while a host shows the icon, and
/// ends once none has shown it for the grace, or at once when its window closes with no host.
/// </summary>
[TestClass]
public sealed class TrayActivationTests
{
    private static readonly SvgSource Dot = SvgSource.FromText(
        """<svg xmlns="http://www.w3.org/2000/svg" width="16" height="16"><circle cx="8" cy="8" r="7" fill="#0078D4"/></svg>""");

    private sealed class TrayApp(bool hidesOnClose, bool keepsRunning) : App
    {
        public AppWindow Main { get; } = new();

        public volatile bool Started;

        public TrayIcon? Icon { get; private set; }

        protected override Window MainWindow() => new("Tray", new Size(300, 200), () => Stack())
        {
            HidesOnClose = hidesOnClose,
            Control = Main,
        };

        protected override void OnStarted()
        {
            Icon = new TrayIcon
            {
                Icon = Dot,
                ToolTip = "Tray",
                Activated = Main.Activate,
                Menu = [MenuFlyoutItem("Show", Main.Activate), MenuFlyoutItem("Quit", () => App.Current.Quit())],
                KeepsApplicationRunning = keepsRunning,
            };
            Started = true;
        }
    }

    private static void Until(Func<bool> condition, string what, int milliseconds = 5000)
    {
        long deadline = Environment.TickCount64 + milliseconds;
        while (!condition())
        {
            if (Environment.TickCount64 > deadline)
                throw new TimeoutException(what);
            Thread.Sleep(20);
        }
    }

    private static bool OnUi(LinuxPlatform platform, Func<bool> check)
    {
        bool result = false;
        var done = new ManualResetEventSlim(); // Not disposed: after a timeout the posted check still sets it.
        platform.Post(() =>
        {
            try
            {
                result = check();
            }
            finally
            {
                done.Set();
            }
        });
        return done.Wait(5000) && result;
    }

    /// <summary>Runs the application on the test thread and <paramref name="script"/> beside it; the script's failure, if any.</summary>
    private static string? Run(LinuxPlatform platform, App app, Action<Func<bool>> script)
    {
        bool ended = false;
        string? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                script(() => Volatile.Read(ref ended));
            }
            catch (Exception e)
            {
                failure = e.Message;
            }
            finally
            {
                if (!Volatile.Read(ref ended))
                    platform.Post(platform.Quit);
            }
        });
        thread.Start();
        using (platform)
            App.Run(app, platform);
        Volatile.Write(ref ended, true);
        thread.Join();
        return failure;
    }

    [TestMethod]
    public void TheIconsActivationBringsTheHiddenWindowBackWithTheHostsToken()
    {
        using Sway sway = new();
        using PortalBus bus = new();
        using StatusNotifierStandIn tray = new(bus.Address, host: true);
        var platform = new LinuxPlatform(null, LinuxBackend.Wayland, sway.ConnectionName) { SessionBusAddress = bus.Address };
        var app = new TrayApp(hidesOnClose: true, keepsRunning: false);
        string? failure = Run(platform, app, _ =>
        {
            Until(() => app.Started && sway.View("Tray") is not null && tray.Items.Length == 1, "the window and the icon did not show");
            Until(() => OnUi(platform, () => app.Icon!.IsShown), "the icon is not shown");
            sway.Message("[title=\"Tray\"] kill"); // The compositor's close request.
            Until(() => OnUi(platform, () => !app.Main.IsVisible) && sway.View("Tray") is null, "the close request did not hide the window");

            string name = tray.Items[0].Split('/')[0];
            tray.Call(name, "/StatusNotifierItem", "org.kde.StatusNotifierItem", "ProvideXdgActivationToken", "s", b => b.String("host-token")).Wait(5000);
            tray.Call(name, "/StatusNotifierItem", "org.kde.StatusNotifierItem", "Activate", "ii", b => { b.Int32(0); b.Int32(0); }).Wait(5000);
            Until(() => sway.View("Tray") is not null, "the activation did not bring the window back");
            Until(() => OnUi(platform, () => ((WaylandWindow)app.Main.OpenHost.PlatformWindow!).LastActivationToken == "host-token"),
                "the window did not activate with the host's token");
        });
        Assert.IsNull(failure, failure);
    }

    [TestMethod]
    public void AnIconThatKeepsTheApplicationRunningDoesSoOnlyWhileAHostShowsIt()
    {
        using Sway sway = new();
        using PortalBus bus = new();
        StatusNotifierStandIn tray = new(bus.Address, host: true);
        var platform = new LinuxPlatform(null, LinuxBackend.Wayland, sway.ConnectionName) { SessionBusAddress = bus.Address, TrayIconGraceMilliseconds = 500 };
        var app = new TrayApp(hidesOnClose: false, keepsRunning: true);
        long hostLeft = 0;
        string? failure = Run(platform, app, ended =>
        {
            Until(() => app.Started && sway.View("Tray") is not null, "the window did not show");
            Until(() => OnUi(platform, () => app.Icon!.IsShown), "the icon is not shown");
            sway.Message("[title=\"Tray\"] kill");
            Until(() => sway.View("Tray") is null, "the window did not close");
            Thread.Sleep(300);
            if (ended())
                throw new InvalidOperationException("the application ended although a host shows its icon");

            tray.SetHost(false);
            hostLeft = Environment.TickCount64;
            Thread.Sleep(200);
            if (ended())
                throw new InvalidOperationException("the application ended within the grace");
            Until(ended, "the application did not end once no host showed its icon");
        });
        tray.Dispose();
        Assert.IsNull(failure, failure);
        Assert.IsGreaterThanOrEqualTo(450L, Environment.TickCount64 - hostLeft, "not before the grace had passed");

        using StatusNotifierStandIn noHost = new(bus.Address, host: false);
        platform = new LinuxPlatform(null, LinuxBackend.Wayland, sway.ConnectionName) { SessionBusAddress = bus.Address };
        app = new TrayApp(hidesOnClose: false, keepsRunning: true);
        failure = Run(platform, app, ended =>
        {
            Until(() => app.Started && sway.View("Tray") is not null && noHost.Items.Length == 1, "the window and the icon's registration");
            sway.Message("[title=\"Tray\"] kill");
            Until(ended, "an icon no host shows kept the application running");
        });
        Assert.IsNull(failure, failure);
    }
}
