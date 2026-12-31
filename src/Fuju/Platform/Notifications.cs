using Fuju.Imaging;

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
    /// Shows a notification with a picture and buttons, as <see cref="ShowNotification(string, string?, INotificationEvents)"/>
    /// shows one without. The core calls this one; the default shows the title and the text only.
    /// </summary>
    /// <param name="request">
    /// What to show: a picture only where <see cref="ShowsNotificationImages"/>, and at most
    /// <see cref="MaximumNotificationButtons"/> buttons.
    /// </param>
    /// <param name="events">Receives the user's answer, on the UI thread.</param>
    IPlatformNotification? ShowNotification(NotificationRequest request, INotificationEvents events) =>
        ShowNotification(request.Title, request.Body, events);

    /// <summary>
    /// Whether the system shows a picture in a notification (<see cref="SystemNotification.SupportsImages"/>);
    /// <see langword="false"/> unless a platform says otherwise. Read on the UI thread, where
    /// <see cref="CanShowNotifications"/>.
    /// </summary>
    bool ShowsNotificationImages => false;

    /// <summary>
    /// How many buttons a notification can have (<see cref="SystemNotification.MaximumButtons"/>); zero, the default, where
    /// it has none. Read on the UI thread, where <see cref="CanShowNotifications"/>.
    /// </summary>
    int MaximumNotificationButtons => 0;

    /// <summary>The largest size, in pixels, a picture is worth decoding at; the core fits the picture into it.</summary>
    PixelSize NotificationImagePixelSize => new(512, 512);

    /// <summary>
    /// Turns a decoded picture into what <see cref="NotificationRequest.Image"/> holds: a file, a bitmap, the bytes the
    /// system takes. Called off the UI thread, since encoding and writing take time. The core disposes the result if the
    /// notification is withdrawn before it is shown and the result is <see cref="IDisposable"/>.
    /// </summary>
    /// <param name="image">The picture, no larger than <see cref="NotificationImagePixelSize"/>; its first frame is used.</param>
    /// <returns>The picture, or <see langword="null"/> to show the notification without it.</returns>
    object? PrepareNotificationImage(DecodedImage image) => null;

    /// <summary>
    /// The platform's code for the permission to show notifications (<see cref="SystemPermission.Notifications"/>),
    /// where the system's notification framework asks for it and has no channel by name
    /// (<see cref="IPlatformPermissions"/>): the notification centre on macOS and iOS, the notifier's setting on
    /// Windows. <see langword="null"/>, the default, where the system asks nothing: the permission is then granted.
    /// Read once, on the UI thread, the first time the permission's status is read.
    /// </summary>
    PermissionSource? NotificationPermission => null;
}

/// <summary>What a platform is asked to show (<see cref="IPlatformNotifications.ShowNotification(NotificationRequest, INotificationEvents)"/>).</summary>
public sealed class NotificationRequest
{
    /// <summary>Describes a notification.</summary>
    /// <param name="title">The notification's title.</param>
    public NotificationRequest(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        Title = title;
    }

    /// <summary>The title.</summary>
    public string Title { get; }

    /// <summary>The text below the title; <see langword="null"/> for none, never empty.</summary>
    public string? Body { get; init; }

    /// <summary>The picture as <see cref="IPlatformNotifications.PrepareNotificationImage"/> made it; <see langword="null"/> for none.</summary>
    public object? Image { get; init; }

    /// <summary>What the picture shows, for assistive technologies; <see langword="null"/> where it was not said.</summary>
    public string? ImageDescription { get; init; }

    /// <summary>The buttons, in order; <see cref="INotificationEvents.OnButtonInvoked"/> reports one by its index.</summary>
    public NotificationButton[] Buttons { get; init; } = [];
}

/// <summary>A notification shown by <see cref="IPlatformNotifications"/>.</summary>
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
    /// The user pressed a button of the notification, which has gone from the screen with it. Reported at most once for a
    /// notification, and not together with <see cref="OnActivated"/>.
    /// </summary>
    /// <param name="index">The button's index in <see cref="NotificationRequest.Buttons"/>.</param>
    void OnButtonInvoked(int index)
    {
    }

    /// <summary>
    /// The system refused the notification and does not show it: on macOS the user has not allowed notifications or
    /// the system does not allow them for the process, on Windows they are turned off for the application, on Linux the
    /// notification service answered with an error, on iOS the user has not allowed notifications, on Android the user
    /// did not give the permission or turned the application's notifications off. Reported at most once, during
    /// <see cref="IPlatformNotifications.ShowNotification(string, string?, INotificationEvents)"/> (which then returns <see langword="null"/>) or later.
    /// </summary>
    /// <param name="reason">The system's reason in its own words where it gives one, else a description of the refusal.</param>
    void OnNotShown(string reason)
    {
    }
}
