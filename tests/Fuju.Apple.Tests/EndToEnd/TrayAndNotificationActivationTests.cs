using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Apple.Tests.EndToEnd;

/// <summary>
/// The application that closes to the tray, run on AppKit: the window's close button hides it
/// (<see cref="Window.HidesOnClose"/>), and a tray icon's activation, its menu's "Show" and a notification's click
/// bring it back through <see cref="AppWindow.Activate"/>. The status items get no image, so nothing appears in the menu
/// bar; their click and their menu item's action are performed directly, and the notification is tracked without the
/// notification centre and clicked through its delegate. The application is never activated.
/// </summary>
[TestClass]
public sealed class TrayAndNotificationActivationTests
{
    private static class Sel
    {
        internal static readonly nint IsVisible = ObjC.Sel("isVisible"u8);
        internal static readonly nint PerformClose = ObjC.Sel("performClose:"u8);
        internal static readonly nint PerformActionForItemAtIndex = ObjC.Sel("performActionForItemAtIndex:"u8);
    }

    /// <summary>The Apple platform, recording the tray icons and notifications it creates for the core.</summary>
    private sealed class RecordingPlatform(ApplePlatform inner) : IPlatform, IPlatformTrayIcons, IPlatformNotifications
    {
        public readonly List<MacStatusItem> Icons = [];
        public readonly List<MacNotifications.Notification> Notifications = [];

        public ITextSystem TextSystem => inner.TextSystem;

        public IImageDecoder? ImageDecoder => inner.ImageDecoder;

        public KeyModifiers PrimaryModifier => inner.PrimaryModifier;

        public SystemAppearance Appearance => inner.Appearance;

        public PixelSize TrayIconPixelSize => inner.TrayIconPixelSize;

        public float TrayIconScale => inner.TrayIconScale;

        public bool CanShowNotifications => true;

        public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events) => inner.CreateWindow(options, events);

        public void Run(Action onReady) => inner.Run(onReady);

        public void Quit() => inner.Quit();

        public void Post(Action action) => inner.Post(action);

        public void ObserveAppearance(Action? changed) => inner.ObserveAppearance(changed);

        public void ObserveQuitRequests(Action? requested) => inner.ObserveQuitRequests(requested);

        public void ObserveReopenRequests(Func<bool>? requested) => inner.ObserveReopenRequests(requested);

        public bool RunsWithoutWindows => inner.RunsWithoutWindows;

        public bool HasDock => inner.HasDock;

        public void SetShowsInDock(bool shows) => inner.SetShowsInDock(shows);

        public IPlatformTrayIcon CreateTrayIcon(ITrayIconEvents events)
        {
            var icon = (MacStatusItem)((IPlatformTrayIcons)inner).CreateTrayIcon(events);
            Icons.Add(icon);
            return icon;
        }

        public IPlatformNotification? ShowNotification(string title, string? body, INotificationEvents events)
        {
            MacNotifications.Notification notification = MacNotifications.Track(title, body, events);
            Notifications.Add(notification);
            return notification;
        }
    }

    private sealed class TrayApp : App
    {
        public AppWindow Main { get; } = new();

        public TrayIcon? Plain { get; private set; }

        public TrayIcon? WithMenu { get; private set; }

        protected override Window MainWindow() => new("Tray", new Size(160, 90), () => Stack())
        {
            ShowInactive = true,
            HidesOnClose = true,
            Control = Main,
        };

        protected override void OnStarted()
        {
            Plain = new TrayIcon { Activated = Main.Activate, KeepsApplicationRunning = true };
            WithMenu = new TrayIcon { Menu = [MenuFlyoutItem("Show", Main.Activate), MenuFlyoutItem("Quit", () => Current.Quit())] };
        }
    }

    [TestMethod]
    public void TheWindowClosesToTheTrayAndTheTrayAndANotificationBringItBack()
    {
        using var apple = new ApplePlatform();
        var platform = new RecordingPlatform(apple);
        var app = new TrayApp();
        var steps = new List<string>();
        bool timedOut = false;

        nint Native() => app.Main.NativeHandle;
        bool Visible() => Msg.Bool(Native(), Sel.IsVisible) != 0;
        void Record(string step) => steps.Add(step + ": " + (Visible() ? "shown" : "hidden") + (app.Main.IsVisible ? "" : " (tracked hidden)") +
            (app.Main.IsOpen ? "" : " closed"));

        MainThread.Invoke(() =>
        {
            var timers = new List<IDisposable>
            {
                RunLoopTimer.After(10, () =>
                {
                    timedOut = true;
                    platform.Quit();
                }),
                RunLoopTimer.After(0.3, () =>
                {
                    Msg.Void(Native(), Sel.PerformClose, 0); // The close button.
                    Record("closed by the user");
                    platform.Icons[0].OnClicked(); // A click on the icon without a menu.
                    Record("icon clicked");

                    Msg.Void(Native(), Sel.PerformClose, 0);
                    Msg.Void(platform.Icons[1].NativeMenu, Sel.PerformActionForItemAtIndex, 0L); // "Show".
                    Record("Show chosen");

                    Msg.Void(Native(), Sel.PerformClose, 0);
                    Record("closed again");
                    SystemNotification.Show("Done", null, app.Main.Activate);
                    NotificationTests.Click(platform.Notifications[0].Identifier); // Reported through the main queue.
                }),
                RunLoopTimer.After(0.6, () =>
                {
                    Record("notification clicked");
                    platform.Quit();
                }),
            };
            try
            {
                App.Run(app, platform);
            }
            finally
            {
                foreach (IDisposable timer in timers)
                    timer.Dispose();
            }
        }, TimeSpan.FromSeconds(30));

        Assert.IsFalse(timedOut);
        Assert.AreEqual(string.Join("\n", new[]
        {
            "closed by the user: hidden (tracked hidden)",
            "icon clicked: shown",
            "Show chosen: shown",
            "closed again: hidden (tracked hidden)",
            "notification clicked: shown",
        }), string.Join("\n", steps));
    }

    /// <summary>An application of the menu bar: out of the Dock while it has no window, back in it with its window.</summary>
    private sealed class MenuBarApp : App
    {
        public readonly List<string> Steps = [];

        protected override Window MainWindow() => new("Menu bar", new Size(160, 90), () => Stack()) { ShowInactive = true };

        protected override void OnStarted() => _ = new TrayIcon { Activated = ShowMainWindow };

        protected override void OnLastWindowClosed() => ShowsInDock = false;

        protected override void OnWindowReopened() => ShowsInDock = true;
    }

    [TestMethod]
    public void OnMacOSTheApplicationRunsOnWithoutItsWindowLeavesTheDockAndTheTrayAndTheDockBringItBack()
    {
        using var apple = new ApplePlatform();
        var platform = new RecordingPlatform(apple);
        var app = new MenuBarApp();
        bool timedOut = false;
        int exit = -1;

        string State() => "windows " + MacApplication.Instance.Windows.Count + ", in the Dock " + MacApplication.Instance.ShowsInDock +
            ", has open windows " + app.HasOpenWindows;

        MainThread.Invoke(() =>
        {
            nint nsApp = MacApplication.Instance.NativeApplication;
            var timers = new List<IDisposable>
            {
                RunLoopTimer.After(10, () =>
                {
                    timedOut = true;
                    platform.Quit();
                }),
                RunLoopTimer.After(0.3, () =>
                {
                    Msg.Void(MacApplication.Instance.Windows[0].NativeWindow, Sel.PerformClose, 0); // The close button.
                    app.Steps.Add("closed: " + State());
                    platform.Icons[0].OnClicked();
                    app.Steps.Add("icon clicked: " + State());
                    Msg.Void(MacApplication.Instance.Windows[0].NativeWindow, Sel.PerformClose, 0);
                    app.ShowsInDock = true; // The Dock's click needs the Dock icon.
                    bool handled = MacApplication.Instance.OnReopenRequested();
                    app.Steps.Add("Dock icon clicked, handled " + handled + ": " + State());
                }),
                RunLoopTimer.After(0.6, () => Msg.Void(nsApp, AppKit.Sel.Terminate, 0)), // Cmd+Q.
            };
            try
            {
                exit = App.Run(app, platform);
            }
            finally
            {
                foreach (IDisposable timer in timers)
                    timer.Dispose();
                MacApplication.Instance.ShowsInDock = true;
            }
        }, TimeSpan.FromSeconds(30));

        Assert.IsFalse(timedOut, "Cmd+Q ended the application");
        Assert.AreEqual(0, exit);
        CollectionAssert.AreEqual(new[]
        {
            "closed: windows 0, in the Dock False, has open windows False",
            "icon clicked: windows 1, in the Dock True, has open windows True",
            "Dock icon clicked, handled True: windows 1, in the Dock True, has open windows True",
        }, app.Steps);
    }
}
