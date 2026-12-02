using Fuju.Linux.Tests.Windowing;
using Fuju.Linux.Wayland;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Linux.Tests.EndToEnd;

/// <summary>
/// The application whose window closes to hidden and comes forward when its notification is clicked, run with
/// <see cref="App.Run"/> on headless sway with a stand-in notification service on a private bus: sway's own close
/// request hides the window (<see cref="Window.HidesOnClose"/>), and the service's <c>ActivationToken</c> and
/// <c>ActionInvoked</c> bring it back through <see cref="AppWindow.Activate"/>, with the service's token. The tray's
/// half of the use is in <see cref="TrayActivationTests"/>.
/// </summary>
[TestClass]
public sealed class NotificationActivationTests
{
    private sealed class NotifiedApp : App
    {
        public AppWindow Main { get; } = new();

        public volatile bool Started;

        protected override Window MainWindow() => new("Notified", new Size(300, 200), () => Stack())
        {
            HidesOnClose = true,
            Control = Main,
        };

        protected override void OnStarted() => Started = true;
    }

    [TestMethod]
    public void TheCompositorsCloseHidesTheWindowAndTheNotificationsClickBringsItBackWithTheServicesToken()
    {
        using Sway sway = new();
        using PrivateBus bus = new();
        using NotificationStandIn service = new(bus.Address);
        var platform = new LinuxPlatform(null, LinuxBackend.Wayland, sway.ConnectionName) { SessionBusAddress = bus.Address, NotificationsThroughPortal = false };
        var app = new NotifiedApp();
        var steps = new List<string>();
        string? failure = null;

        bool OnUi(Func<bool> check)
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

        void Until(Func<bool> condition, string what)
        {
            for (int i = 0; i < 250; i++)
            {
                if (condition())
                    return;
                Thread.Sleep(20);
            }

            throw new TimeoutException(what);
        }

        var script = new Thread(() =>
        {
            try
            {
                Until(() => app.Started && sway.View("Notified") is not null, "the window did not show");
                sway.Message("[title=\"Notified\"] kill"); // The compositor's close request.
                Until(() => OnUi(() => !app.Main.IsVisible) && sway.View("Notified") is null, "the close request did not hide the window");
                steps.Add("closed by the compositor: hidden, open " + OnUi(() => app.Main.IsOpen));

                OnUi(() =>
                {
                    SystemNotification.Show("Done", null, app.Main.Activate);
                    return true;
                });
                Until(() => service.Calls.Count == 1, "the service was not called");
                uint id = service.Calls.ToArray()[0].Id;
                Until(() => OnUi(() => platform.Notifications.Tracked == 1), "the service's id did not arrive");
                service.EmitActivationToken(id, "service-token");
                service.InvokeAction(id, "default");
                Until(() => sway.View("Notified") is not null, "the notification did not bring the window back");
                Until(() => OnUi(() => ((WaylandWindow)app.Main.OpenHost.PlatformWindow!).LastActivationToken == "service-token"),
                    "the window did not activate with the service's token");
                steps.Add("notification clicked: shown " + OnUi(() => app.Main.IsVisible) + ", activated with the service's token");
            }
            catch (Exception e)
            {
                failure = e.Message;
            }
            finally
            {
                platform.Post(platform.Quit);
            }
        });
        script.Start();
        using (platform)
            App.Run(app, platform);
        script.Join();

        Assert.IsNull(failure, failure);
        CollectionAssert.AreEqual(new[]
        {
            "closed by the compositor: hidden, open True",
            "notification clicked: shown True, activated with the service's token",
        }, steps);
    }
}
