using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Fuju.Imaging;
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
/// (the process's queue of questions, <see cref="AndroidPermissions"/>); they are posted if the user allows them and dropped if not.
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
/// <para>
/// <b>Picture and buttons.</b> The picture shows large in the expanded notification (<c>BigPictureStyle</c>) and as the
/// large icon beside the text while it is collapsed. A button is an action whose intent carries its index after the
/// notification's number. One that opens the application starts the launcher activity, as a tap on the notification does;
/// another broadcasts to a receiver registered while the session lasts, so its action runs with the application where it
/// is, and nothing happens once the session has ended. The system removes a notification only for a tap on it, so one
/// answered with a button is cancelled here.
/// </para>
/// </remarks>
internal sealed class AndroidNotifications
{
    internal const string PostNotifications = "android.permission.POST_NOTIFICATIONS";

    /// <summary>The reason a notification is not shown when the user has not given the permission.</summary>
    internal const string DeniedReason = "The user has not allowed this application's notifications.";

    /// <summary>The reason a notification is not shown while the user has turned them off.</summary>
    internal const string OffReason = "The user has turned this application's notifications off (Settings, Apps, Notifications).";

    /// <summary>The most buttons a notification has.</summary>
    internal const int MaximumButtons = 3; // Source: Notification.Builder.addAction's documentation: up to three actions are shown.

    /// <summary>The size a picture is fitted into. Ours: the 450 dp the system shows a big picture at, on a display of density 2.</summary>
    internal const int ImagePixels = 900;

    private readonly Context _context;
    private readonly Func<FujuActivity?> _activity;
    private readonly string _tag = "session." + Guid.NewGuid().ToString("N");
    private readonly Dictionary<int, Notification> _shown = [];
    private readonly List<Notification> _waiting = [];
    private NotificationManager? _manager;
    private int _next;
    private bool _asking;
    private ButtonReceiver? _receiver;

    public AndroidNotifications(Context context, Func<FujuActivity?> activity)
    {
        _context = context.ApplicationContext ?? context;
        _activity = activity;
    }

    private string ChannelId => _context.PackageName!;

    private string ExtraKey => _context.PackageName + ".notification";

    /// <summary>The action of the broadcast a button sends.</summary>
    private string ButtonAction => _context.PackageName + ".NOTIFICATION_BUTTON";

    /// <summary>A picture as the bitmap a notification takes. Off the UI thread.</summary>
    internal static Bitmap CreateBitmap(DecodedImage image)
    {
        Bitmap bitmap = Bitmap.CreateBitmap(image.Width, image.Height, Bitmap.Config.Argb8888!)!;
        using Java.Nio.ByteBuffer pixels = Java.Nio.ByteBuffer.Wrap(image.Frames[0].Pixels)!; // Premultiplied RGBA, as the bitmap holds them.
        bitmap.CopyPixelsFromBuffer(pixels);
        return bitmap;
    }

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
    public IPlatformNotification? Show(NotificationRequest request, INotificationEvents events)
    {
        var notification = new Notification(this, ++_next, request, events);
        if (Manager.AreNotificationsEnabled())
            return Post(notification) ? notification : null;

        if (!_asking && !CanAsk())
        {
            events.OnNotShown(OffReason);
            return null;
        }

        _shown[notification.Id] = notification;
        _waiting.Add(notification);
        if (!_asking)
        {
            _asking = true;
            AndroidPermissions.Ask([PostNotifications], _activity).ContinueWith(
                _ => OnPermissionResult(_context.CheckSelfPermission(PostNotifications) == Permission.Granted),
                CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        return notification;
    }

    /// <summary>
    /// Whether the system has the runtime permission, the application does not hold it, and an activity can ask for
    /// it; otherwise notifications being off is the user's setting.
    /// </summary>
    private bool CanAsk()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(33))
            return false; // The system has no such permission: notifications are on or off in its settings only.
        if (_context.CheckSelfPermission(PostNotifications) == Permission.Granted)
            return false;
        return _activity() is not null;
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
        Answer(extra.AsSpan(_tag.Length + 1));
    }

    /// <summary>The user answered a notification of this session: its number, then a button's index after a colon for a button.</summary>
    private void Answer(ReadOnlySpan<char> answer)
    {
        int button = -1;
        int colon = answer.IndexOf(':');
        if (colon >= 0)
        {
            if (!int.TryParse(answer[(colon + 1)..], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out button))
                return;
            answer = answer[..colon];
        }

        if (!int.TryParse(answer, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int id)
            || !_shown.Remove(id, out Notification? notification))
            return;
        if (button >= 0)
            Manager.Cancel(_tag, id);
        notification.Activate(button);
    }

    /// <summary>Registers the receiver of the buttons' broadcasts, once.</summary>
    private void ReceiveButtons()
    {
        if (_receiver is not null)
            return;
        _receiver = new ButtonReceiver(this);
        using var filter = new IntentFilter(ButtonAction);
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
            _context.RegisterReceiver(_receiver, filter, ReceiverFlags.NotExported); // The application's own broadcasts only.
        else
            _context.RegisterReceiver(_receiver, filter);
    }

    /// <summary>Receives the broadcasts of buttons that do not open the application, on the main thread.</summary>
    private sealed class ButtonReceiver(AndroidNotifications owner) : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent)
        {
            if (intent is not null)
                owner.OnIntent(intent);
        }
    }

    /// <summary>Forgets this session's notifications without reporting anything: the session has ended.</summary>
    public void ForgetAll()
    {
        _shown.Clear();
        _waiting.Clear();
        _asking = false;
        if (_receiver is not null)
            _context.UnregisterReceiver(_receiver);
        _receiver = null;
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
    private sealed class Notification(AndroidNotifications owner, int id, NotificationRequest request, INotificationEvents events) : IPlatformNotification
    {
        private bool _posted;
        private bool _done;

        public int Id => id;

        public void Post()
        {
            Context context = owner._context;
            string answer = owner._tag + ":" + id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            PendingIntent? tap = OpenApplication(context, id * (MaximumButtons + 1), answer);

            int icon = context.ApplicationInfo?.Icon ?? 0;
            using var builder = new global::Android.App.Notification.Builder(context, owner.ChannelId)
                .SetSmallIcon(icon != 0 ? icon : global::Android.Resource.Drawable.SymDefAppIcon)!
                .SetContentTitle(request.Title)!
                .SetContentIntent(tap)!
                .SetAutoCancel(true)!;
            if (request.Body is { } body)
                builder.SetContentText(body);
            if (request.Image is Bitmap picture)
            {
                var style = new global::Android.App.Notification.BigPictureStyle().BigPicture(picture)!.BigLargeIcon((Bitmap?)null)!;
                if (request.Body is { } summary)
                    style.SetSummaryText(summary);
                if (request.ImageDescription is { } description && OperatingSystem.IsAndroidVersionAtLeast(31))
                    style.SetContentDescription(description);
                builder.SetLargeIcon(picture)!.SetStyle(style);
            }
            else if (request.Body is { } text)
            {
                builder.SetStyle(new global::Android.App.Notification.BigTextStyle().BigText(text));
            }

            int buttons = Math.Min(request.Buttons.Length, MaximumButtons);
            for (int i = 0; i < buttons; i++)
            {
                NotificationButton button = request.Buttons[i];
                string pressed = answer + ":" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
                int code = (id * (MaximumButtons + 1)) + 1 + i;
                PendingIntent? press = button.OpensApplication ? OpenApplication(context, code, pressed) : Broadcast(context, code, pressed);
                using var action = new global::Android.App.Notification.Action.Builder((global::Android.Graphics.Drawables.Icon?)null, button.Text, press);
                builder.AddAction(action.Build());
            }

            owner.Manager.Notify(owner._tag, id, builder.Build());
            _posted = true;
        }

        /// <summary>An intent that brings the application's task to the front and carries an answer to it.</summary>
        private PendingIntent? OpenApplication(Context context, int code, string answer)
        {
            // The launcher activity, whichever window is in front: an activity of another window is in a task of its
            // own, and a tap that reached its class would start another window.
            Intent intent = context.PackageManager!.GetLaunchIntentForPackage(context.PackageName!) ?? new Intent();
            intent.AddFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop | ActivityFlags.ClearTop);
            intent.PutExtra(owner.ExtraKey, answer);
            return PendingIntent.GetActivity(context, code, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);
        }

        /// <summary>An intent that carries an answer to the application where it is.</summary>
        private PendingIntent? Broadcast(Context context, int code, string answer)
        {
            owner.ReceiveButtons();
            using var intent = new Intent(owner.ButtonAction);
            intent.SetPackage(context.PackageName);
            intent.PutExtra(owner.ExtraKey, answer);
            return PendingIntent.GetBroadcast(context, code, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);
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
