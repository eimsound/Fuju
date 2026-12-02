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
    public IPlatformNotification? ShowNotification(string title, string? body, INotificationEvents events)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(events);
        RequireUiThread();
        return Notifications.Show(title, body, events);
    }
}
