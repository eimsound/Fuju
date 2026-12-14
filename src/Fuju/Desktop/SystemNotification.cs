using Fuju.Platform;

namespace Fuju;

/// <summary>
/// A notification shown by the system: in Notification Centre on macOS, as a toast in the notification centre on
/// Windows, by the desktop's notification service on Linux, in the notification centre on iOS and the notification shade
/// on Android. It has a title, a text, and an action that runs when the user activates it.
/// </summary>
/// <remarks>
/// <para>
/// <c>var shown = SystemNotification.Show("Export finished", "report.pdf is ready.", () => Open(file));</c>
/// </para>
/// <para>
/// The system decides how the notification looks, how long it stays on the screen and whether it stays in its list
/// afterwards, as for its other applications' notifications; the user's settings for the application apply.
/// <see cref="Withdraw"/> removes it from both.
/// </para>
/// <para>
/// What each system requires:
/// <list type="bullet">
/// <item>On macOS the application runs from an application bundle with a bundle identifier (a published
/// <c>.app</c>; <c>dotnet publish -p:FujuPackage=true</c> makes one). The first notification asks the user's
/// permission, and notifications appear once the user has allowed them; they also appear while the application is
/// in front. A program started outside a bundle (<c>dotnet run</c>) cannot use Notification Centre: there
/// <see cref="IsSupported"/> is <see langword="false"/> and <see cref="Show"/> shows nothing.</item>
/// <item>On Windows the notification carries the application's name (the executable's file description, which the
/// build sets to <c>FujuAppName</c>) and icon. The first notification registers the application with the notification
/// centre for the current user under its identifier (<c>FujuApplicationId</c>, else <c>FujuBundleIdentifier</c>, else
/// the executable's name): a key under <c>HKEY_CURRENT_USER\Software\Classes\AppUserModelId</c> and a copy of the
/// icon as <c>%LOCALAPPDATA%\&lt;id&gt;\NotificationIcon.png</c>. Both are removed when the application ends with none of its
/// notifications left in the notification centre.</item>
/// <item>On Linux the desktop's notification service shows it (<c>org.freedesktop.Notifications</c> on the
/// session bus), and in a Flatpak sandbox the desktop portal. Without a session bus or a notification service,
/// <see cref="IsSupported"/> is <see langword="false"/> and <see cref="Show"/> shows nothing.</item>
/// <item>On iOS the first notification asks the user's permission, and notifications appear once the user has allowed
/// them, also while the application is in front.</item>
/// <item>On Android the first notification asks the user's permission where the system has one
/// (<c>POST_NOTIFICATIONS</c>, which Fuju.Android declares in the manifest), and notifications appear once the user has
/// allowed them, in a channel named after the application.</item>
/// <item>On the web nothing is shown and <see cref="IsSupported"/> is <see langword="false"/>.</item>
/// </list>
/// Where nothing can be shown, <see cref="Show"/> still returns a notification, which does nothing and raises no
/// error.
/// </para>
/// <para>
/// <see cref="SystemPermission.Notifications"/> is the permission those systems ask for: read its status to know
/// whether notifications will appear, and ask with its <see cref="SystemPermission.RequestAsync"/> at a moment of the
/// application's choosing instead of leaving the question to the first notification.
/// </para>
/// <para>
/// <see cref="NotShown"/> learns that a notification was not shown, with the reason: where the system cannot show the
/// application's notifications at all (<see cref="IsSupported"/> is <see langword="false"/>), and where it refuses
/// this one. On macOS the system refuses when the user has not allowed the application's notifications, or does not
/// allow them for the process at all (an application run from a temporary directory, for example); its answer comes
/// back after <see cref="Show"/> has returned. On Windows it refuses when notifications are turned off for the
/// application or for the user, or by policy. On Linux the notification service may answer with an error. On iOS the
/// system refuses when the user has not allowed the application's notifications, after <see cref="Show"/> has
/// returned. On Android it refuses when the user does not give the permission (after <see cref="Show"/> has returned)
/// or has turned the application's notifications off. The reason is the system's own message where it gives one.
/// </para>
/// <para>
/// Show it on the UI thread while the application runs: in <see cref="App"/>'s <c>OnStarted</c>, or from any
/// component's code. <see cref="Activated"/> runs on the UI thread in the scope of the code that showed the
/// notification, as a <see cref="TrayIcon"/>'s and the <see cref="SystemMenuBar"/>'s actions do. Once that scope has
/// gone, it runs outside every window's code. It runs only while the application that showed the notification runs.
/// </para>
/// <para>
/// Shown from a window on another platform than the application's (<see cref="App.OpenMainWindow(IPlatform)"/>), the
/// notification goes to that window's platform where the platform shows notifications, and otherwise to the
/// application's.
/// </para>
/// </remarks>
public sealed class SystemNotification
{
    private readonly IPlatformNotification? _native;
    private readonly Scope? _scope;
    private bool _withdrawn;
    private bool _notShown;

    private SystemNotification(string title, string? body, Action? activated, Action<string>? notShown, IPlatformNotifications? notifications)
    {
        Title = title;
        Body = body;
        Activated = activated;
        NotShown = notShown;
        _scope = Scope.Current;
        if (notifications is not null)
        {
            _native = notifications.ShowNotification(title, body, new Events(this));
            if (_native is null)
                OnNotShown(notifications.CanShowNotifications ? NotTakenReason : UnsupportedReason);
        }
        else
        {
            OnNotShown(UnsupportedReason);
        }
    }

    private const string UnsupportedReason = "The system cannot show this application's notifications (SystemNotification.IsSupported is false).";
    private const string NotTakenReason = "The system did not take the notification.";

    /// <summary>
    /// Whether the system can show the running application's notifications: on macOS when it runs from an application
    /// bundle, on Windows, iOS and Android always, on Linux when the session bus has a notification service.
    /// </summary>
    /// <remarks><see langword="false"/> while no application runs.</remarks>
    public static bool IsSupported => App.WindowService<IPlatformNotifications>() is { CanShowNotifications: true };

    /// <summary>The title.</summary>
    public string Title { get; }

    /// <summary>The text below the title, or <see langword="null"/>.</summary>
    public string? Body { get; }

    /// <summary>What runs when the user activates the notification; <see langword="null"/> for nothing.</summary>
    public Action? Activated { get; }

    /// <summary>
    /// What runs when the notification is not shown, with the reason; <see langword="null"/> for nothing. See the
    /// remarks of <see cref="SystemNotification"/> for when each system refuses.
    /// </summary>
    public Action<string>? NotShown { get; }

    /// <summary>Whether <see cref="Withdraw"/> has been called.</summary>
    public bool IsWithdrawn => _withdrawn;

    /// <summary>Whether the system was given the notification; for tests.</summary>
    internal bool IsDelivered => _native is not null;

    /// <summary>Asks the system to show a notification.</summary>
    /// <param name="title">The title, a line the system shows in bold or larger.</param>
    /// <param name="body">The text below the title; <see langword="null"/> or empty for none.</param>
    /// <param name="activated">
    /// What runs when the user activates (clicks) the notification, on the UI thread in the scope of the calling code;
    /// <see langword="null"/> for nothing.
    /// </param>
    /// <param name="notShown">
    /// What runs when the notification is not shown, with the reason: the system's own message where it gives one.
    /// It runs once at most, on the UI thread in the scope of the calling code, before <see cref="Show"/> returns where
    /// the refusal is known at once and later where the system answers later (macOS, iOS, Android's permission); not
    /// after <see cref="Withdraw"/>.
    /// <see langword="null"/> for nothing.
    /// </param>
    /// <returns>The notification, to withdraw it later.</returns>
    /// <exception cref="InvalidOperationException">No application is running and no window's code is running.</exception>
    public static SystemNotification Show(string title, string? body = null, Action? activated = null, Action<string>? notShown = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        if (App.WindowService<IPlatform>() is null)
            throw new InvalidOperationException("A SystemNotification is shown while the application runs, on the UI thread.");
        return new SystemNotification(title, string.IsNullOrEmpty(body) ? null : body, activated, notShown, App.WindowService<IPlatformNotifications>());
    }

    /// <summary>
    /// Removes the notification from the screen and from the system's list of notifications, if it is still there.
    /// <see cref="Activated"/> does not run afterwards.
    /// </summary>
    public void Withdraw()
    {
        if (_withdrawn)
            return;
        _withdrawn = true;
        _native?.Withdraw();
    }

    /// <summary>Runs <see cref="Activated"/> in the scope of the code that showed the notification.</summary>
    private void OnActivated()
    {
        if (_withdrawn || Activated is not { } activated)
            return;
        Scope.Activation activation = _scope is { IsDisposed: false } live ? live.Enter() : Scope.EnterNone();
        try
        {
            activated();
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    /// <summary>Runs <see cref="NotShown"/> once, in the scope of the code that showed the notification.</summary>
    private void OnNotShown(string reason)
    {
        if (_withdrawn || _notShown)
            return;
        _notShown = true;
        if (NotShown is not { } notShown)
            return;
        Scope.Activation activation = _scope is { IsDisposed: false } live ? live.Enter() : Scope.EnterNone();
        try
        {
            notShown(reason);
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    /// <summary>What the platform's notification reports, passed on to the notification.</summary>
    private sealed class Events(SystemNotification notification) : INotificationEvents
    {
        public void OnActivated() => notification.OnActivated();

        public void OnNotShown(string reason) => notification.OnNotShown(reason);
    }
}
