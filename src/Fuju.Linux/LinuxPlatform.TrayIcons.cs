using Fuju.Linux.Tray;
using Fuju.Platform;

namespace Fuju.Linux;

/// <summary>Tray icons: StatusNotifierItems on the session bus, which the desktop's panel shows while it hosts them.</summary>
public sealed partial class LinuxPlatform : IPlatformTrayIcons
{
    /// <summary>How long an icon still counts as shown after the session stopped showing it.</summary>
    /// <remarks>Ours: long enough for a panel that restarts (Plasma's shell, waybar reloading) to register again.</remarks>
    internal const int TrayIconGrace = 10_000;

    private StatusNotifierWatch? _trayWatch;

    /// <summary>The session's tray and the application's icons, created by the first use; for tests.</summary>
    internal StatusNotifierWatch TrayWatch
    {
        get
        {
            if (_trayWatch is null)
            {
                _trayWatch = new StatusNotifierWatch(this);
                _endTray = _trayWatch.Dispose; // Through a delegate, so that a platform without tray icons keeps none of their code.
            }
            return _trayWatch;
        }
    }

    /// <summary>How long an icon still counts as shown after the session stopped showing it; <see cref="TrayIconGrace"/> unless a test shortens it.</summary>
    internal int TrayIconGraceMilliseconds { get; set; } = TrayIconGrace;

    /// <summary>The icons that have an image: while there is one, closing the last window does not end the loop, and the core decides.</summary>
    internal int TrayIconsWithImage { get; set; }

    /// <inheritdoc />
    /// <remarks>64 by 64, the largest of the pixmaps an icon gives (<see cref="StatusNotifierItem.PixmapSizes"/>).</remarks>
    public PixelSize TrayIconPixelSize => new(64, 64);

    /// <inheritdoc />
    /// <remarks>
    /// 3: the app does not learn the panel's scale, and the largest pixmap serves a panel of about 22 pixels at a scale
    /// of 3.
    /// </remarks>
    public float TrayIconScale => 3;

    /// <inheritdoc />
    /// <remarks>
    /// Whether the session bus has a StatusNotifierWatcher with a host registered (a panel that shows tray icons). The
    /// first read asks, waiting up to a second for each answer; later reads give what the watcher has said since.
    /// </remarks>
    public bool ShowsTrayIcons
    {
        get
        {
            RequireUiThread();
            return TrayWatch.ShowsIcons;
        }
    }

    /// <inheritdoc />
    /// <remarks>A StatusNotifierItem with its menu; see <see cref="StatusNotifierItem"/>.</remarks>
    public IPlatformTrayIcon CreateTrayIcon(ITrayIconEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        RequireUiThread();
        return TrayWatch.Create(events);
    }
}
