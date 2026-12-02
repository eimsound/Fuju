using Fuju;
using static Fuju.UI;

namespace DesktopIntegration;

// snippet: notification
public sealed partial class ExportPanel : Component
{
    private SystemNotification? _shown;

    [State] public partial int Opened { get; set; }

    protected override Node Build() => Column(
        Button("Export", () =>
        {
            // Runs in this component's scope when the user clicks the notification.
            _shown = SystemNotification.Show("Export finished", "report.pdf is ready.", () => Opened++);
        }),
        Button("Withdraw", () => _shown?.Withdraw()),
        Text(() => SystemNotification.IsSupported ? "Notifications appear in the system's list" : "No system notifications here"));
}
// endsnippet: notification

// snippet: notification-not-shown
public sealed partial class ReminderPanel : Component
{
    [State] public partial string Status { get; set; } = "";

    protected override Node Build() => Column(
        Button("Remind me", () =>
        {
            Status = "Sent";
            // Runs instead when the system does not show it, with the system's reason where it gives one.
            SystemNotification.Show("Stand up", "An hour has passed.", notShown: reason => Status = "Not shown: " + reason);
        }),
        Text(() => Status));
}
// endsnippet: notification-not-shown

// snippet: notification-brings-window
public sealed partial class DownloadPanel : Component
{
    protected override Node Build() => Button("Download", () =>
    {
        AppWindow window = AppWindow.Current;
        // A click on the notification brings this window forward: shown if it was hidden, restored, focused.
        SystemNotification.Show("Download finished", "report.pdf is in Downloads.", window.Activate);
    });
}
// endsnippet: notification-brings-window
