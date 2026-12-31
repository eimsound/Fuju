using Fuju.Imaging;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("notifications", "System notifications", PageGroup.Desktop, Icon = nameof(FluentIcons.Alert20Regular),
    Description = "A notification shown by the system: in Notification Centre on macOS, as a toast in the notification centre on Windows, by the desktop's notification service on Linux, in the notification centre on iOS and the notification shade on Android, with an action that runs when it is clicked.",
    Keywords = "notification toast notification centre center action center unusernotificationcenter freedesktop notificationmanager shade alert banner withdraw")]
public sealed partial class NotificationPage : Component
{
    protected override Node Build() => Column(
            Example<NotificationExample>("notifications-shown", "A notification from the system",
                "Show asks the system to show a notification; click it, on the screen or in the system's list, and the gallery comes forward and the activation shows below with the time. A notification the system does not show says why below. Hide the gallery and notify puts this window away and shows one whose click brings it back. Withdraw takes the last one away again."),
            Example<NotificationContentExample>("notifications-content", "A picture and buttons",
                "A NotificationContent adds a picture and buttons, in the system's own form: a toast's image and actions on Windows, an attachment and a category's actions on macOS and iOS, a big picture and actions on Android, and what the notification service has on Linux. Yes brings the gallery forward; Later runs its action where the gallery is. What the system does not show is left out."),
            SystemNote("macOS, Windows, Linux, iOS and Android", SystemNotification.IsSupported,
                "On macOS notifications need the application to run from a bundle (the published Fuju Gallery.app) and the user's permission, which the first one asks for; under dotnet run nothing is shown. On Windows the toast carries the application's name and icon, and the first one registers the application with the notification centre for the current user. On Linux the desktop's notification service shows it. On iOS and Android the first one asks the user's permission. Where none of this is available, the buttons do nothing."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class NotificationExample : Component
    {
        private SystemNotification? _last;
        private int _lastNumber;

        [State] public partial int Shown { get; set; }

        [State] public partial int Withdrawn { get; set; }

        [State] public partial string LastEvent { get; set; } = "none yet";

        [State] public partial string WindowEvent { get; set; } = "The gallery is shown.";

        [State] public partial string Status { get; set; } = "No notification yet.";

        private void Show(bool withText)
        {
            int number = Shown + 1;
            Shown = number;
            AppWindow window = AppWindow.Current;
            Status = "Asked the system to show notification " + number + ".";
            _lastNumber = number;
            _last = SystemNotification.Show(
                "Fuju Gallery",
                withText ? "Notification " + number + ". Click it to bring the gallery forward." : null,
                () =>
                {
                    LastEvent = "notification " + number + ", at " + DateTime.Now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
                    window.Activate(); // Shown if hidden, restored, in front.
                    WindowEvent = "The gallery was activated by notification " + number + ".";
                },
                notShown: reason => Status = "Notification " + number + " was not shown: " + reason);
        }

        /// <summary>
        /// Hides the gallery and shows a notification whose click brings it back. Where no notification can be shown it
        /// comes back by itself after five seconds, and after a minute in any case, so that it is never left hidden.
        /// </summary>
        private async Task HideAndNotify(CancellationToken cancellationToken)
        {
            AppWindow window = AppWindow.Current;
            bool notifies = SystemNotification.IsSupported;
            Show(withText: true);
            window.Hide();
            WindowEvent = notifies ? "The gallery is hidden: click the notification to bring it back." : "The gallery is hidden: back by itself in five seconds.";
            await Delay(notifies ? 60_000 : 5000, cancellationToken);
            if (!window.IsVisible)
            {
                window.Activate();
                WindowEvent = "The gallery came back by itself.";
            }
        }

        private void Withdraw()
        {
            if (_last is null)
            {
                Status = "There was no notification to withdraw: none has been shown.";
                return;
            }

            if (_last.IsWithdrawn)
            {
                Status = "There was no notification to withdraw: notification " + _lastNumber + " is withdrawn already.";
                return;
            }

            _last.Withdraw();
            Withdrawn++;
            Status = "Withdrew notification " + _lastNumber + ".";
        }

        protected override Node Build() => Column(
                Text(SystemNotification.IsSupported
                        ? "This system shows the gallery's notifications: SystemNotification.IsSupported is true."
                        : "This system cannot show the gallery's notifications: SystemNotification.IsSupported is false, and nothing is shown.")
                    .Wrap()
                    .TestId("notification-supported"),
                Row(
                    Button("Show a notification", () => Show(withText: true)).TestId("notification-show"),
                    Button("Show one with a title only", () => Show(withText: false)).TestId("notification-show-title"),
                    Button("Withdraw the last", Withdraw).TestId("notification-withdraw"))
                .Gap(8),
                Button("Hide the gallery and notify", HideAndNotify).TestId("notification-hide"),
                Text(() => Status).Wrap().TestId("notification-status"),
                Text(() => WindowEvent).Wrap().TestId("notification-window"),
                Text(() => "Shown: " + Shown + ", withdrawn: " + Withdrawn + ".").TestId("notification-state"),
                Text(() => "Last activation: " + LastEvent).TestId("notification-last"))
            .Gap(12);
    }

    [Example]
    public sealed partial class NotificationContentExample : Component
    {
        [State] public partial string Answer { get; set; } = "none yet";

        private void Show()
        {
            AppWindow window = AppWindow.Current;
            Answer = "waiting";
            SystemNotification.Show(new NotificationContent("Walk in the hills?")
            {
                Body = "Dry until the evening.",
                Image = ImageSource.FromResource(typeof(NotificationContentExample).Assembly, "Gallery.Images.landscape.png"),
                ImageDescription = "A painted landscape",
                Activated = () =>
                {
                    Answer = "the notification itself";
                    window.Activate();
                },
                Buttons =
                [
                    new NotificationButton("Yes", () =>
                    {
                        Answer = "Yes";
                        window.Activate();
                    }) { OpensApplication = true },
                    new NotificationButton("Later", () => Answer = "Later"),
                ],
                NotShown = reason => Answer = "not shown: " + reason,
            });
        }

        protected override Node Build() => Column(
                Button("Ask with a picture and buttons", Show).TestId("notification-content-show"),
                Text("Pictures: " + (SystemNotification.SupportsImages ? "yes" : "no") + ". Buttons: "
                    + (SystemNotification.MaximumButtons is > 0 and var most ? "up to " + most : "none") + ".").TestId("notification-content-support"),
                Text(() => "Answer: " + Answer).Wrap().TestId("notification-content-answer"))
            .Gap(12);
    }
}
