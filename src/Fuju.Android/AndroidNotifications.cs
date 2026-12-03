using Android.App;
using Android.Content;
using Android.Content.PM;
using Fuju.Platform;

// The permission a notification needs where the system asks the user for it; the Android build merges it into the
// application's manifest.
[assembly: UsesPermission(Fuju.Android.AndroidNotifications.PostNotifications)]

namespace Fuju.Android;

/// <summary>
/// Notifications through <see cref="NotificationManager"/>, for <see cref="IPlatformNotifications"/>. One per
/// <see cref="AndroidPlatform"/>: what it tracks ends with the activity's application session.
/// </summary>
/// <remarks>
/// <para>
/// <b>The channel.</b> Every notification goes to one channel whose identifier is the package name and whose name is
/// the application's label, at the default importance (in the shade and the status bar, with the default sound, without
/// a heads-up banner), created the first time a notification is shown. The user sets its importance and turns it off
/// in the application's notification settings.
/// </para>
/// <para>
/// <b>Permission.</b> Where the system has the <c>POST_NOTIFICATIONS</c> runtime permission and the application does
/// not hold it, the first notification asks for it through the activity, and the notifications wait for the answer
/// (<see cref="FujuActivity.OnRequestPermissionsResult"/>); they are posted if the user allows them and dropped if not.
/// Once the user has refused twice the system answers at once without asking. The assembly declares the permission, so
/// every application's manifest has it. A notification that is dropped, or shown while the user has turned the application's notifications or
/// its channel off, reports <see cref="INotificationEvents.OnNotShown"/>.
/// </para>
/// <para>
/// <b>Content and activation.</b> A notification has the title, the text (expandable when it is long), the
/// application's icon as its small icon, and a <see cref="PendingIntent"/> that starts the application's launcher
/// activity with <c>FLAG_ACTIVITY_SINGLE_TOP | FLAG_ACTIVITY_CLEAR_TOP</c>: a tap brings the running activity's task to the front and
/// delivers the intent to it (<see cref="FujuActivity.OnNewIntent"/>), which reports
/// <see cref="INotificationEvents.OnActivated"/>; the notification then goes away, as tapped notifications do. Each
/// notification is posted under this session's tag and a number of its own, which the intent carries, so a tap on a
/// notification of an earlier session (after the process or the activity ended) only starts the application.
/// </para>
/// </remarks>
internal sealed class AndroidNotifications
{
    /// <summary>The request code of the permission request, in the 16 bits an activity's request codes have.</summary>
    internal const int PermissionRequestCode = 0x4E54;

    internal const string PostNotifications = "android.permission.POST_NOTIFICATIONS";

    /// <summary>The reason a notification is not shown when the user has not given the permission.</summary>
    internal const string DeniedReason = "The user has not allowed this application's notifications.";

    /// <summary>The reason a notification is not shown while the user has turned them off.</summary>
    internal const string OffReason = "The user has turned this application's notifications off (Settings, Apps, Notifications).";

    private readonly Context _context;
    private readonly Func<Activity?> _activity;
    private readonly string _tag = "session." + Guid.NewGuid().ToString("N");
    private readonly Dictionary<int, Notification> _shown = [];
    private readonly List<Notification> _waiting = [];
    private NotificationManager? _manager;
    private int _next;
    private bool _asking;

    public AndroidNotifications(Context context, Func<Activity?> activity)
    {
        _context = context.ApplicationContext ?? context;
        _activity = activity;
    }

    private string ChannelId => _context.PackageName!;

    private string ExtraKey => _context.PackageName + ".notification";

    private NotificationManager Manager
    {
        get
        {
            if (_manager is not null)
                return _manager;
            _manager = (NotificationManager)_context.GetSystemService(Context.NotificationService)!;
            string name = _context.ApplicationInfo?.LoadLabel(_context.PackageManager!) ?? _context.PackageName!;
            using var channel = new NotificationChannel(ChannelId, name, NotificationImportance.Default);
            _manager.CreateNotificationChannel(channel); // Creating it again changes only its name.
            return _manager;
        }
    }

    /// <summary>Shows a notification, or asks for the permission first; null where it is refused at once.</summary>
    public IPlatformNotification? Show(string title, string? body, INotificationEvents events)
    {
        var notification = new Notification(this, ++_next, title, body, events);
        if (Manager.AreNotificationsEnabled())
            return Post(notification) ? notification : null;

        Activity? activity = null;
        if (!_asking && !CanAsk(out activity))
        {
            events.OnNotShown(OffReason);
            return null;
        }

        _shown[notification.Id] = notification;
        _waiting.Add(notification);
        if (!_asking)
        {
            _asking = true;
            activity!.RequestPermissions([PostNotifications], PermissionRequestCode);
        }

        return notification;
    }

    /// <summary>
    /// Whether the system has the runtime permission, the application does not hold it, and an activity can ask for
    /// it; otherwise notifications being off is the user's setting.
    /// </summary>
    private bool CanAsk(out Activity? activity)
    {
        activity = null;
        if (!OperatingSystem.IsAndroidVersionAtLeast(33))
            return false; // The system has no such permission: notifications are on or off in its settings only.
        if (_context.CheckSelfPermission(PostNotifications) == Permission.Granted)
            return false;
        activity = _activity();
        return activity is not null;
    }

    /// <summary>The answer to the permission request: the waiting notifications are posted or dropped.</summary>
    public void OnPermissionResult(bool granted)
    {
        if (!_asking)
            return;
        _asking = false;
        Notification[] waiting = [.. _waiting];
        _waiting.Clear();
        foreach (Notification notification in waiting)
        {
            if (granted && Manager.AreNotificationsEnabled())
            {
                Post(notification);
            }
            else
            {
                _shown.Remove(notification.Id);
                notification.Refuse(granted ? OffReason : DeniedReason);
            }
        }
    }

    /// <summary>An intent delivered to the activity: a tap on one of this session's notifications runs its activation.</summary>
    public void OnIntent(Intent intent)
    {
        string? extra = intent.GetStringExtra(ExtraKey);
        if (extra is null || !extra.StartsWith(_tag + ":", StringComparison.Ordinal))
            return;
        intent.RemoveExtra(ExtraKey); // The activity keeps the intent; it activates only once.
        if (int.TryParse(extra.AsSpan(_tag.Length + 1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int id)
            && _shown.Remove(id, out Notification? notification))
            notification.Activate();
    }

    /// <summary>Forgets this session's notifications without reporting anything: the session has ended.</summary>
    public void ForgetAll()
    {
        _shown.Clear();
        _waiting.Clear();
        _asking = false;
    }

    /// <summary>Posts a notification, or reports that it is not shown while its channel is off.</summary>
    private bool Post(Notification notification)
    {
        if (Manager.GetNotificationChannel(ChannelId) is { Importance: NotificationImportance.None })
        {
            notification.Refuse(OffReason);
            return false;
        }

        _shown[notification.Id] = notification;
        notification.Post();
        return true;
    }

    /// <summary>One notification of this session.</summary>
    private sealed class Notification(AndroidNotifications owner, int id, string title, string? body, INotificationEvents events) : IPlatformNotification
    {
        private bool _posted;
        private bool _done;

        public int Id => id;

        public void Post()
        {
            Context context = owner._context;
            // The launcher activity, whichever window is in front: an activity of another window is in a task of its
            // own, and a tap that reached its class would start another window.
            Intent intent = context.PackageManager!.GetLaunchIntentForPackage(context.PackageName!) ?? new Intent();
            intent.AddFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop | ActivityFlags.ClearTop);
            intent.PutExtra(owner.ExtraKey, owner._tag + ":" + id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            PendingIntent? tap = PendingIntent.GetActivity(context, id, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);

            int icon = context.ApplicationInfo?.Icon ?? 0;
            using var builder = new global::Android.App.Notification.Builder(context, owner.ChannelId)
                .SetSmallIcon(icon != 0 ? icon : global::Android.Resource.Drawable.SymDefAppIcon)!
                .SetContentTitle(title)!
                .SetContentIntent(tap)!
                .SetAutoCancel(true)!;
            if (body is not null)
                builder.SetContentText(body)!.SetStyle(new global::Android.App.Notification.BigTextStyle().BigText(body));
            owner.Manager.Notify(owner._tag, id, builder.Build());
            _posted = true;
        }

        public void Activate()
        {
            if (_done)
                return;
            _done = true;
            events.OnActivated();
        }

        /// <summary>The system does not show it: reported once, unless it was withdrawn first.</summary>
        public void Refuse(string reason)
        {
            if (_done)
                return;
            _done = true;
            events.OnNotShown(reason);
        }

        public void Withdraw()
        {
            if (_done)
                return;
            _done = true;
            owner._shown.Remove(id);
            owner._waiting.Remove(this);
            if (_posted)
                owner.Manager.Cancel(owner._tag, id);
        }
    }
}
