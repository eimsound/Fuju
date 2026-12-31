extern alias ios;

using System.Globalization;
using Fuju.Apple.Interop;
using Fuju.Platform;
using ios::Foundation;
using ios::UserNotifications;

namespace Fuju.iOS;

/// <summary>
/// Notifications through the UserNotifications framework (<c>UNUserNotificationCenter</c>), for
/// <see cref="IPlatformNotifications"/>. One per process, as the notification centre is.
/// </summary>
/// <remarks>
/// <para>
/// <b>Permission.</b> Each notification first asks for authorisation (alerts and sounds): the first time the system asks
/// the user, afterwards it answers at once with the user's current choice, which the user can change in Settings at any
/// time. Notifications wait until the answer comes back to the main thread; then they are added if the user allows
/// notifications and dropped if not, as the system drops them for an application the user has not allowed. A dropped
/// notification reports <see cref="INotificationEvents.OnNotShown"/> with the error's description where the answer
/// carries one, else <see cref="DeniedReason"/>.
/// </para>
/// <para>
/// <b>The delegate.</b> A <see cref="CenterDelegate"/> is the centre's delegate from the first notification on. It lets
/// a notification show as a banner, in the list and with its sound while the application is in front (the system shows
/// none for the application in front unless its delegate says so), and it reports a tap on a notification (the default
/// action) as <see cref="INotificationEvents.OnActivated"/>. The system brings the application to the front for the tap
/// by itself. A tap on a notification of an earlier run opens the application and reports nothing.
/// </para>
/// <para>
/// <b>Content.</b> A notification is a <c>UNNotificationRequest</c> with no trigger, so it is delivered at once, whose
/// content has the title, the body and the default sound. Its identifier names this process
/// (<c>notification.&lt;process id&gt;.&lt;n&gt;</c>), so that a notification left in the list by an earlier run is never
/// taken for one of this run's.
/// </para>
/// <para>
/// <b>Picture and buttons.</b> The picture is a <c>UNNotificationAttachment</c> made from a PNG, which the framework moves
/// into a store of its own when the request is added. Buttons are the actions of a category, which a notification names and
/// the centre knows: notifications with the same buttons share a category, and the centre is given all of this run's each
/// time there is a new one, because it keeps only the last set. An action that opens the application is a foreground
/// action; the others run in the background.
/// </para>
/// </remarks>
internal static class iOSNotifications
{
    /// <summary>The reason a notification is not shown when the system refuses without an error of its own.</summary>
    internal const string DeniedReason = "The user has not allowed this application's notifications (Settings, Notifications).";

    /// <summary>The value of <c>UNNotificationDefaultActionIdentifier</c>: the user tapped the notification.</summary>
    private const string DefaultActionIdentifier = "com.apple.UNNotificationDefaultActionIdentifier";

    /// <summary>The most buttons a notification has.</summary>
    internal const int MaximumButtons = 10; // Source: UNNotificationCategory's documentation: up to ten actions.

    /// <summary>The size a picture is fitted into. Ours: an opened notification is about as wide as a phone, at three times the pixels.</summary>
    internal const int ImagePixels = 1200;

    private const string ButtonPrefix = "button.";

    private static readonly Dictionary<string, UNNotificationCategory> s_categories = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Notification> s_shown = new(StringComparer.Ordinal);
    private static readonly List<Notification> s_waiting = [];
    private static CenterDelegate? s_delegate;
    private static int s_next;
    private static bool s_asking;

    private static UNUserNotificationCenter Center
    {
        get
        {
            UNUserNotificationCenter center = UNUserNotificationCenter.Current;
            if (s_delegate is null)
            {
                s_delegate = new CenterDelegate(); // The centre keeps a weak reference; this one lives as long as the process.
                center.Delegate = s_delegate;
            }

            return center;
        }
    }

    /// <summary>Shows a notification once the user has allowed them.</summary>
    internal static IPlatformNotification Show(NotificationRequest request, INotificationEvents events)
    {
        string identifier = "notification." + Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + "."
            + (++s_next).ToString(CultureInfo.InvariantCulture);
        var notification = new Notification(identifier, request, events);
        s_shown[identifier] = notification;
        s_waiting.Add(notification);
        if (!s_asking)
        {
            s_asking = true;
            Center.RequestAuthorization(UNAuthorizationOptions.Alert | UNAuthorizationOptions.Sound, OnAuthorized);
        }

        return notification;
    }

    /// <summary>Forgets this run's notifications without reporting anything: the application has ended.</summary>
    internal static void ForgetAll()
    {
        s_shown.Clear();
        s_waiting.Clear();
    }

    /// <summary>The answer to the authorisation request, on a queue of the framework's: handled on the main thread.</summary>
    private static void OnAuthorized(bool granted, NSError? error)
    {
        if (granted)
        {
            MainThreadQueue.Post(AddWaiting);
            return;
        }

        string? description = error?.LocalizedDescription;
        string reason = string.IsNullOrWhiteSpace(description) ? DeniedReason : description;
        MainThreadQueue.Post(() => DropWaiting(reason));
    }

    private static void AddWaiting()
    {
        s_asking = false;
        Notification[] waiting = [.. s_waiting];
        s_waiting.Clear();
        foreach (Notification notification in waiting)
            notification.Add();
    }

    private static void DropWaiting(string reason)
    {
        s_asking = false;
        Notification[] waiting = [.. s_waiting];
        s_waiting.Clear();
        foreach (Notification notification in waiting)
        {
            s_shown.Remove(notification.Identifier);
            notification.Refuse(reason);
        }
    }

    /// <summary>The identifier of the category with these buttons, which the centre knows from here on.</summary>
    private static string CategoryFor(NotificationButton[] buttons)
    {
        var key = new System.Text.StringBuilder();
        foreach (NotificationButton button in buttons)
            key.Append(button.OpensApplication ? '1' : '0').Append(button.Text).Append('\0');
        string signature = key.ToString();
        if (s_categories.TryGetValue(signature, out UNNotificationCategory? known))
            return known.Identifier;

        var actions = new UNNotificationAction[buttons.Length];
        for (int i = 0; i < buttons.Length; i++)
        {
            actions[i] = UNNotificationAction.FromIdentifier(ButtonPrefix + i.ToString(CultureInfo.InvariantCulture), buttons[i].Text,
                buttons[i].OpensApplication ? UNNotificationActionOptions.Foreground : UNNotificationActionOptions.None);
        }

        string identifier = "buttons." + s_categories.Count.ToString(CultureInfo.InvariantCulture);
        s_categories[signature] = UNNotificationCategory.FromIdentifier(identifier, actions, [], UNNotificationCategoryOptions.None);
        using var all = new NSSet<UNNotificationCategory>(s_categories.Values.ToArray());
        Center.SetNotificationCategories(all);
        return identifier;
    }

    /// <summary>A tap on one of this run's notifications or on one of its buttons runs what it stands for, once.</summary>
    private static void OnResponse(string identifier, string actionIdentifier)
    {
        int button = -1;
        if (actionIdentifier != DefaultActionIdentifier
            && !(actionIdentifier.StartsWith(ButtonPrefix, StringComparison.Ordinal)
                && int.TryParse(actionIdentifier.AsSpan(ButtonPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out button)))
            return;
        if (s_shown.Remove(identifier, out Notification? notification))
            notification.Activate(button);
    }

    /// <summary>The centre's delegate: shows notifications while the application is in front and reports taps.</summary>
    private sealed class CenterDelegate : UNUserNotificationCenterDelegate
    {
        public override void WillPresentNotification(UNUserNotificationCenter center, UNNotification notification, Action<UNNotificationPresentationOptions> completionHandler) =>
            completionHandler(UNNotificationPresentationOptions.Banner | UNNotificationPresentationOptions.List | UNNotificationPresentationOptions.Sound);

        public override void DidReceiveNotificationResponse(UNUserNotificationCenter center, UNNotificationResponse response, Action completionHandler)
        {
            string identifier = response.Notification.Request.Identifier;
            string action = response.ActionIdentifier;
            try
            {
                if (NSThread.IsMain)
                    OnResponse(identifier, action);
                else
                    MainThreadQueue.Post(() => OnResponse(identifier, action));
            }
            finally
            {
                completionHandler();
            }
        }
    }

    /// <summary>One notification of this run.</summary>
    private sealed class Notification(string identifier, NotificationRequest request, INotificationEvents events) : IPlatformNotification
    {
        private bool _added;
        private bool _done;

        public string Identifier => identifier;

        /// <summary>Gives the notification to the centre, which delivers it at once.</summary>
        public void Add()
        {
            if (_done)
                return;
            _added = true;
            using var content = new UNMutableNotificationContent
            {
                Title = request.Title,
                Sound = UNNotificationSound.Default,
            };
            if (request.Body is { } body)
                content.Body = body;
            if (request.Image is NotificationImageFile image)
            {
                using var url = NSUrl.CreateFileUrl(image.Path, null);
                if (UNNotificationAttachment.FromIdentifier("", url, (NSDictionary?)null, out _) is { } attachment) // Left out if the framework does not take it.
                    content.Attachments = [attachment];
            }

            if (request.Buttons.Length > 0)
                content.CategoryIdentifier = CategoryFor(request.Buttons);
            using var native = UNNotificationRequest.FromIdentifier(identifier, content, null);
            Center.AddNotificationRequest(native, null);
        }

        /// <summary>The user answered it: with a button, or with the notification itself (-1).</summary>
        public void Activate(int button)
        {
            if (_done)
                return;
            _done = true;
            if (button >= 0)
                events.OnButtonInvoked(button);
            else
                events.OnActivated();
        }

        /// <summary>The system refused it: reported once, unless it was withdrawn first.</summary>
        public void Refuse(string reason)
        {
            if (_done)
                return;
            _done = true;
            (request.Image as NotificationImageFile)?.Dispose();
            events.OnNotShown(reason);
        }

        public void Withdraw()
        {
            if (_done)
                return;
            _done = true;
            s_shown.Remove(identifier);
            s_waiting.Remove(this);
            if (!_added)
            {
                (request.Image as NotificationImageFile)?.Dispose();
                return;
            }

            string[] identifiers = [identifier];
            Center.RemovePendingNotificationRequests(identifiers);
            Center.RemoveDeliveredNotifications(identifiers);
        }
    }
}
