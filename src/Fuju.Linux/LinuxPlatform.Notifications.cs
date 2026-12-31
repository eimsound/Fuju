using Fuju.Imaging;
using Fuju.Linux.Platform;
using Fuju.Platform;

namespace Fuju.Linux;

/// <summary>System notifications through the desktop's notification service or, in a Flatpak sandbox, the portal.</summary>
public sealed partial class LinuxPlatform : IPlatformNotifications
{
    private DesktopNotifications? _notifications;

    /// <summary>
    /// Whether notifications go through the portal, for tests; set before the first notification. Unset, they do in a
    /// Flatpak sandbox.
    /// </summary>
    internal bool? NotificationsThroughPortal { get; set; }

    /// <summary>The notifications, created by the first use; for tests.</summary>
    internal DesktopNotifications Notifications => _notifications ??= new DesktopNotifications(this, NotificationsThroughPortal ?? DesktopNotifications.InFlatpak);

    /// <summary>
    /// The activation token the notification service handed over with the activation being run, or null: while a
    /// notification's activation runs, a window's <see cref="IPlatformWindow.Activate"/> uses it (on Wayland as the
    /// <c>xdg_activation_v1</c> token, on X11 for the timestamp a startup id carries).
    /// </summary>
    internal string? ActivationToken { get; private set; }

    /// <summary>Runs a notification's activation with the token the service handed over for it, if any.</summary>
    internal void RunWithActivationToken(string? token, Action activation)
    {
        string? outer = ActivationToken;
        ActivationToken = token;
        try
        {
            activation();
        }
        finally
        {
            ActivationToken = outer;
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Whether the session bus has a notification service (<c>org.freedesktop.Notifications</c>), or in a Flatpak
    /// sandbox the desktop portal's notification interface; asked the first time, waiting up to three seconds for a
    /// service the bus starts. See <see cref="DesktopNotifications"/>.
    /// </remarks>
    public bool CanShowNotifications
    {
        get
        {
            RequireUiThread();
            return Notifications.IsAvailable;
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// A notification of the desktop's notification service, whose <c>default</c> action (a click on it) is the
    /// activation, or in a Flatpak sandbox of the portal; null without either. See <see cref="DesktopNotifications"/>.
    /// </remarks>
    public IPlatformNotification? ShowNotification(string title, string? body, INotificationEvents events) =>
        ShowNotification(new NotificationRequest(title) { Body = body }, events);

    /// <inheritdoc />
    public IPlatformNotification? ShowNotification(NotificationRequest request, INotificationEvents events)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(events);
        RequireUiThread();
        return Notifications.Show(request, events);
    }

    /// <inheritdoc />
    /// <remarks>Whether the service says that it shows images (<c>icon-static</c>, <c>icon-multi</c> or <c>body-images</c>); the portal does.</remarks>
    public bool ShowsNotificationImages
    {
        get
        {
            RequireUiThread();
            return Notifications.IsAvailable && Notifications.ShowsImages;
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// <see cref="DesktopNotifications.MaximumButtons"/> where the service has the <c>actions</c> capability, and through the
    /// portal; else none.
    /// </remarks>
    public int MaximumNotificationButtons
    {
        get
        {
            RequireUiThread();
            return Notifications.IsAvailable && Notifications.HasButtons ? DesktopNotifications.MaximumButtons : 0;
        }
    }

    /// <inheritdoc />
    public PixelSize NotificationImagePixelSize => new(DesktopNotifications.ImagePixels, DesktopNotifications.ImagePixels);

    /// <inheritdoc />
    public object? PrepareNotificationImage(DecodedImage image) =>
        new NotificationPicture(image, asIcon: NotificationsThroughPortal ?? DesktopNotifications.InFlatpak);
}
