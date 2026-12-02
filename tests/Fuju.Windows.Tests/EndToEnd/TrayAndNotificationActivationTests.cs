using System.Runtime.Versioning;
using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Typography;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;
using static Fuju.UI;

namespace Fuju.Windows.Tests.EndToEnd;

/// <summary>
/// The application that closes to the tray, on Win32: <c>WM_CLOSE</c> hides the window (<see cref="Window.HidesOnClose"/>),
/// and a tray icon's click, its menu's "Show" and a toast's activation bring it back through
/// <see cref="AppWindow.Activate"/>. The tray icon gets no image, so nothing is added to the notification area; its click
/// is the notification area's callback message, handled by the icon's window, and its menu's choice is reported as the
/// icon reports it. No toast is shown: a tracked notification is activated through the activator's
/// <c>INotificationActivationCallback</c>, from another thread, as the notification centre does. The platform never
/// takes the foreground.
/// </summary>
[TestClass]
[SupportedOSPlatform("windows")]
public sealed unsafe class TrayAndNotificationActivationTests
{
    /// <summary>The Windows platform, recording the tray icons and notifications it creates for the core.</summary>
    private sealed class RecordingPlatform(WindowsPlatform inner) : IPlatform, IPlatformTrayIcons, IPlatformNotifications, IDisposable
    {
        private readonly Win32Notifications _notifications = new(inner);

        public readonly List<(Win32TrayIcon Icon, ITrayIconEvents Events)> Icons = [];

        public Win32Notifications Notifications => _notifications;

        public ITextSystem TextSystem => inner.TextSystem;

        public IImageDecoder? ImageDecoder => inner.ImageDecoder;

        public SystemAppearance Appearance => inner.Appearance;

        public PixelSize TrayIconPixelSize => inner.TrayIconPixelSize;

        public float TrayIconScale => inner.TrayIconScale;

        public bool CanShowNotifications => true;

        public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events) => inner.CreateWindow(options, events);

        public void Run(Action onReady) => inner.Run(onReady);

        public void Quit() => inner.Quit();

        public void Post(Action action) => inner.Post(action);

        public void ObserveAppearance(Action? changed) => inner.ObserveAppearance(changed);

        public IPlatformTrayIcon CreateTrayIcon(ITrayIconEvents events)
        {
            var icon = (Win32TrayIcon)((IPlatformTrayIcons)inner).CreateTrayIcon(events);
            Icons.Add((icon, events));
            return icon;
        }

        public IPlatformNotification? ShowNotification(string title, string? body, INotificationEvents events) => _notifications.Track(events);

        public void Dispose() => _notifications.Dispose();
    }

    private sealed class TrayApp(RecordingPlatform platform, List<string> steps) : App
    {
        private volatile bool _activated;

        public AppWindow Main { get; } = new();

        protected override Window MainWindow() => new("Tray", new Size(160, 90), () => Stack())
        {
            ShowInactive = true,
            HidesOnClose = true,
            Control = Main,
        };

        protected override void OnStarted()
        {
            MenuEntry show = MenuFlyoutItem("Show", Main.Activate);
            _ = new TrayIcon { Activated = Main.Activate, Menu = [show, MenuFlyoutItem("Quit", () => Current.Quit())] };
            platform.Post(() =>
            {
                nint window = Main.NativeHandle;
                (Win32TrayIcon icon, ITrayIconEvents events) = platform.Icons[0];

                User32.SendMessageW(window, User32.WM_CLOSE, 0, 0); // The close button, Alt+F4.
                Record("closed by the user");
                icon.HandleMessage(icon.Window, Win32TrayIcon.CallbackMessage, 0, (nint)Shell32.NIN_SELECT); // A click.
                Record("icon clicked");

                User32.SendMessageW(window, User32.WM_CLOSE, 0, 0);
                events.OnMenuEntryChosen(show);
                Record("Show chosen");

                User32.SendMessageW(window, User32.WM_CLOSE, 0, 0);
                SystemNotification.Show("Done", null, () =>
                {
                    Main.Activate();
                    _activated = true;
                });
                Record("notification shown");
                void* callback = Win32Notifications.ActivationServer.Callback;
                string launch = Win32Notifications.Launch(platform.Notifications.Group, "1");
                Task.Run(() =>
                {
                    var activate = (delegate* unmanaged[Stdcall]<void*, char*, char*, void*, uint, int>)Com.Slot(callback, NotificationSlots.INotificationActivationCallback_Activate);
                    fixed (char* args = launch)
                        activate(callback, null, args, null, 0);
                    bool activatedOnReturn = _activated;
                    platform.Post(() =>
                    {
                        steps.Add("activator returned: " + (activatedOnReturn ? "activated" : "not yet"));
                        Record("notification clicked");
                        platform.Quit();
                    });
                });
            });
        }

        private void Record(string step) =>
            steps.Add(step + ": " + (User32.IsWindowVisible(Main.NativeHandle) != 0 ? "shown" : "hidden") + (Main.IsVisible ? "" : " (tracked hidden)"));
    }

    [TestMethod]
    public void TheWindowClosesToTheTrayAndTheTrayAndANotificationBringItBack()
    {
        InteractiveSession.Require();
        var steps = new List<string>();
        UiThread.Run(() =>
        {
            using var windows = new WindowsPlatform { OpensWindowsInactive = true };
            using var platform = new RecordingPlatform(windows);
            bool timedOut = false;
            using (Loop.After(windows, Loop.WatchdogMilliseconds, () =>
            {
                timedOut = true;
                windows.Quit();
            }))
            {
                App.Run(new TrayApp(platform, steps), platform);
            }

            Assert.IsFalse(timedOut);
        });

        CollectionAssert.AreEqual(new[]
        {
            "closed by the user: hidden (tracked hidden)",
            "icon clicked: shown",
            "Show chosen: shown",
            "notification shown: hidden (tracked hidden)",
            "activator returned: activated",
            "notification clicked: shown",
        }, steps);
    }
}
