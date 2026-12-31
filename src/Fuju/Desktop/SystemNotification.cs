using Fuju.Platform;

namespace Fuju;

/// <summary>
/// A notification shown by the system: in Notification Centre on macOS, as a toast in the notification centre on
/// Windows, by the desktop's notification service on Linux, in the notification centre on iOS and the notification shade
/// on Android. It has a title, a text, a picture, buttons, and an action that runs when the user activates it.
/// </summary>
/// <remarks>
/// <para>
/// <c>var shown = SystemNotification.Show("Export finished", "report.pdf is ready.", () => Open(file));</c>
/// </para>
/// <para>
/// A picture and buttons are described with a <see cref="NotificationContent"/>:
/// <c>SystemNotification.Show(new NotificationContent("Export finished") { Image = ImageSource.File(preview), Buttons = [new NotificationButton("Show in folder", ShowInFolder)] });</c>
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
/// <see cref="IsSupported"/> is <see langword="false"/> and <c>Show</c> shows nothing.</item>
/// <item>On Windows the notification carries the application's name (the executable's file description, which the
/// build sets to <c>FujuAppName</c>) and icon. The first notification registers the application with the notification
/// centre for the current user under its identifier (<c>FujuApplicationId</c>, else <c>FujuBundleIdentifier</c>, else
/// the executable's name): a key under <c>HKEY_CURRENT_USER\Software\Classes\AppUserModelId</c> and a copy of the
/// icon as <c>%LOCALAPPDATA%\&lt;id&gt;\NotificationIcon.png</c>. Both are removed when the application ends with none of its
/// notifications left in the notification centre.</item>
/// <item>On Linux the desktop's notification service shows it (<c>org.freedesktop.Notifications</c> on the
/// session bus), and in a Flatpak sandbox the desktop portal. Without a session bus or a notification service,
/// <see cref="IsSupported"/> is <see langword="false"/> and <c>Show</c> shows nothing.</item>
/// <item>On iOS the first notification asks the user's permission, and notifications appear once the user has allowed
/// them, also while the application is in front.</item>
/// <item>On Android the first notification asks the user's permission where the system has one
/// (<c>POST_NOTIFICATIONS</c>, which Fuju.Android declares in the manifest), and notifications appear once the user has
/// allowed them, in a channel named after the application.</item>
/// <item>On the web nothing is shown and <see cref="IsSupported"/> is <see langword="false"/>.</item>
/// </list>
/// Where nothing can be shown, <c>Show</c> still returns a notification, which does nothing and raises no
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
/// back after <c>Show</c> has returned. On Windows it refuses when notifications are turned off for the
/// application or for the user, or by policy. On Linux the notification service may answer with an error. On iOS the
/// system refuses when the user has not allowed the application's notifications, after <c>Show</c> has
/// returned. On Android it refuses when the user does not give the permission (after <c>Show</c> has returned)
/// or has turned the application's notifications off. The reason is the system's own message where it gives one.
/// </para>
/// <para>
/// Show it on the UI thread while the application runs: in <see cref="App"/>'s <c>OnStarted</c>, or from any
/// component's code. <see cref="Activated"/> runs on the UI thread in the scope of the code that showed the
/// notification, as a <see cref="TrayIcon"/>'s and the <see cref="SystemMenuBar"/>'s actions do. Once that scope has
/// gone, it runs outside every window's code. A button's action (<see cref="NotificationButton.Invoked"/>) runs the same
/// way. A notification is answered once: a click on it or on a button takes it away.
/// </para>
/// <para>
/// The actions run only while the application that showed the notification runs. The system keeps a notification in its
/// list after the application has ended; answering it then runs no action, in this run or a later one. A click on it, and
/// on macOS and iOS any button, starts the application again on macOS and iOS; on Android a click and a button with
/// <see cref="NotificationButton.OpensApplication"/> do, and another button does nothing; on Windows and Linux the answer
/// only dismisses the notification. What must survive the application's end belongs in the state it saves, which it reads when it starts.
/// </para>
/// <para>
/// Shown from a window on another platform than the application's (<see cref="App.OpenMainWindow(IPlatform)"/>), the
/// notification goes to that window's platform where the platform shows notifications, and otherwise to the
/// application's.
/// </para>
/// </remarks>
public sealed class SystemNotification
{
    private readonly Scope? _scope;
    private IPlatformNotification? _native;
    private bool _withdrawn;
    private bool _notShown;

    private SystemNotification(NotificationContent content, IPlatform platform, IPlatformNotifications? notifications)
    {
        Content = content;
        _scope = Scope.Current;
        if (notifications is null)
            OnNotShown(UnsupportedReason);
        else if (content.ImageLoader is { } loader && notifications is { CanShowNotifications: true, ShowsNotificationImages: true })
            ShowWithImage(loader, platform, notifications);
        else
            Deliver(notifications, null);
    }

    /// <summary>Gives the notification to the platform, or reports that it is not shown.</summary>
    private void Deliver(IPlatformNotifications notifications, object? image)
    {
        string? body = string.IsNullOrEmpty(Content.Body) ? null : Content.Body;
        NotificationButton[] buttons = Content.Buttons;
        if (buttons.Length > 0)
        {
            int most = notifications.CanShowNotifications ? Math.Max(notifications.MaximumNotificationButtons, 0) : 0;
            if (buttons.Length > most)
                buttons = buttons.AsSpan(0, most).ToArray();
        }

        _native = notifications.ShowNotification(
            new NotificationRequest(Content.Title) { Body = body, Image = image, ImageDescription = Content.ImageDescription, Buttons = buttons },
            new Events(this));
        if (_native is null)
            OnNotShown(notifications.CanShowNotifications ? NotTakenReason : UnsupportedReason);
    }

    /// <summary>Loads the picture off the UI thread, then shows the notification, with it or without.</summary>
    private void ShowWithImage(NotificationImageLoader loader, IPlatform platform, IPlatformNotifications notifications)
    {
        // Resumes on the UI thread whether or not the scope that showed the notification lasts.
        Scope.Activation activation = Scope.EnterNone();
        try
        {
            _ = Load();
        }
        finally
        {
            Scope.Exit(activation);
        }

        async Task Load()
        {
            object? image = await loader.Load(platform, notifications).ConfigureAwait(true);
            if (_withdrawn)
                (image as IDisposable)?.Dispose();
            else
                Deliver(notifications, image);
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

    /// <summary>
    /// Whether the system shows a notification's picture (<see cref="NotificationContent.Image"/>): on Windows, macOS, iOS
    /// and Android always, on Linux when the notification service says so. A notification with a picture is shown without it
    /// elsewhere.
    /// </summary>
    /// <remarks><see langword="false"/> where <see cref="IsSupported"/> is.</remarks>
    public static bool SupportsImages =>
        App.WindowService<IPlatformNotifications>() is { CanShowNotifications: true, ShowsNotificationImages: true };

    /// <summary>
    /// How many of a notification's buttons (<see cref="NotificationContent.Buttons"/>) the system takes: five on Windows,
    /// ten on macOS and iOS, three on Android, and three on Linux where the notification service has buttons. Zero where a
    /// notification has none. The first ones are shown and the rest left out.
    /// </summary>
    /// <remarks>
    /// The system may show fewer of them until the user opens the notification: macOS puts more than one in a menu, iOS shows
    /// them when the notification is held or pulled down, and Android and Windows when it is expanded.
    /// Zero where <see cref="IsSupported"/> is <see langword="false"/>.
    /// </remarks>
    public static int MaximumButtons =>
        App.WindowService<IPlatformNotifications>() is { CanShowNotifications: true } notifications
            ? Math.Max(notifications.MaximumNotificationButtons, 0) : 0;

    /// <summary>What the notification shows and does.</summary>
    public NotificationContent Content { get; }

    /// <summary>The title.</summary>
    public string Title => Content.Title;

    /// <summary>The text below the title, or <see langword="null"/>.</summary>
    public string? Body => string.IsNullOrEmpty(Content.Body) ? null : Content.Body;

    /// <summary>What runs when the user activates the notification; <see langword="null"/> for nothing.</summary>
    public Action? Activated => Content.Activated;

    /// <summary>
    /// What runs when the notification is not shown, with the reason; <see langword="null"/> for nothing. See the
    /// remarks of <see cref="SystemNotification"/> for when each system refuses.
    /// </summary>
    public Action<string>? NotShown => Content.NotShown;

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
    /// It runs once at most, on the UI thread in the scope of the calling code, before <c>Show</c> returns where
    /// the refusal is known at once and later where the system answers later (macOS, iOS, Android's permission); not
    /// after <see cref="Withdraw"/>.
    /// <see langword="null"/> for nothing.
    /// </param>
    /// <returns>The notification, to withdraw it later.</returns>
    /// <exception cref="InvalidOperationException">No application is running and no window's code is running.</exception>
    public static SystemNotification Show(string title, string? body = null, Action? activated = null, Action<string>? notShown = null) =>
        Show(new NotificationContent(title) { Body = body, Activated = activated, NotShown = notShown });

    /// <summary>Asks the system to show a notification, with a picture and buttons where the system has them.</summary>
    /// <param name="content">What it shows and does.</param>
    /// <returns>The notification, to withdraw it later.</returns>
    /// <exception cref="InvalidOperationException">No application is running and no window's code is running.</exception>
    public static SystemNotification Show(NotificationContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        IPlatform platform = App.WindowService<IPlatform>() ??
            throw new InvalidOperationException("A SystemNotification is shown while the application runs, on the UI thread.");
        return new SystemNotification(content, platform, App.WindowService<IPlatformNotifications>());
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

    /// <summary>Runs an answer's action in the scope of the code that showed the notification.</summary>
    private void Run(Action? action)
    {
        if (_withdrawn || action is null)
            return;
        Scope.Activation activation = _scope is { IsDisposed: false } live ? live.Enter() : Scope.EnterNone();
        try
        {
            action();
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
        public void OnActivated() => notification.Run(notification.Content.Activated);

        public void OnButtonInvoked(int index)
        {
            NotificationButton[] buttons = notification.Content.Buttons;
            if ((uint)index < (uint)buttons.Length)
                notification.Run(buttons[index].Invoked);
        }

        public void OnNotShown(string reason) => notification.OnNotShown(reason);
    }
}
