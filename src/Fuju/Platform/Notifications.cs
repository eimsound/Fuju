namespace Fuju.Platform;

/// <summary>
/// Notifications shown by the system (<see cref="SystemNotification"/>). A platform implements it alongside
/// <see cref="IPlatform"/> where the system has a notification service; the core finds it by a type test, so an
/// application that never shows a notification keeps none of it.
/// </summary>
/// <remarks>
/// <para>
/// macOS implements it with the UserNotifications framework (Notification Centre), Windows with toast notifications
/// in the notification centre, Linux with the desktop notification service on the session bus
/// (<c>org.freedesktop.Notifications</c>) or, in a Flatpak sandbox, the desktop portal's
/// <c>org.freedesktop.portal.Notification</c>, iOS with the UserNotifications framework, Android with the
/// <c>NotificationManager</c> in a channel of the application's. The web does not implement it, and a notification does
/// nothing there.
/// </para>
/// <para>
/// Calls come on the UI thread. Activations are reported on the UI thread.
/// </para>
/// </remarks>
public interface IPlatformNotifications
{
    /// <summary>
    /// Whether the system can show this process's notifications: on macOS only in an application bundle, on Linux only
    /// with a session bus and a notification service on it. Read on the UI thread; a platform may ask the system the
    /// first time and keep the answer.
    /// </summary>
    bool CanShowNotifications { get; }

    /// <summary>
    /// Shows a notification, or returns <see langword="null"/> and shows nothing where
    /// <see cref="CanShowNotifications"/> is <see langword="false"/>. Where the system asks the user's permission first,
    /// the notification is shown once the user has allowed it, and never if the user does not.
    /// </summary>
    /// <param name="title">The notification's title.</param>
    /// <param name="body">Its text below the title; <see langword="null"/> for none.</param>
    /// <param name="events">Receives the user's activation, on the UI thread.</param>
    IPlatformNotification? ShowNotification(string title, string? body, INotificationEvents events);

    /// <summary>
    /// The platform's code for the permission to show notifications (<see cref="SystemPermission.Notifications"/>),
    /// where the system's notification framework asks for it and has no channel by name
    /// (<see cref="IPlatformPermissions"/>): the notification centre on macOS and iOS, the notifier's setting on
    /// Windows. <see langword="null"/>, the default, where the system asks nothing: the permission is then granted.
    /// Read once, on the UI thread, the first time the permission's status is read.
    /// </summary>
    PermissionSource? NotificationPermission => null;
}

/// <summary>A notification shown by <see cref="IPlatformNotifications.ShowNotification"/>.</summary>
public interface IPlatformNotification
{
    /// <summary>
    /// Removes the notification from the screen and from the system's list of notifications, if it is still there;
    /// nothing is reported for it afterwards. Calls after the first do nothing.
    /// </summary>
    void Withdraw();
}

/// <summary>What a notification reports to the core. Called on the UI thread.</summary>
public interface INotificationEvents
{
    /// <summary>The user activated the notification (clicked it, by the system's convention).</summary>
    void OnActivated();

    /// <summary>
    /// The system refused the notification and does not show it: on macOS the user has not allowed notifications or
    /// the system does not allow them for the process, on Windows they are turned off for the application, on Linux the
    /// notification service answered with an error, on iOS the user has not allowed notifications, on Android the user
    /// did not give the permission or turned the application's notifications off. Reported at most once, during
    /// <see cref="IPlatformNotifications.ShowNotification"/> (which then returns <see langword="null"/>) or later.
    /// </summary>
    /// <param name="reason">The system's reason in its own words where it gives one, else a description of the refusal.</param>
    void OnNotShown(string reason)
    {
    }
}
