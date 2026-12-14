using Fuju.Linux.DBus;
using Fuju.Linux.Platform;
using Fuju.Linux.Portal;
using Fuju.Platform;

namespace Fuju.Linux;

// The camera and the location in a Flatpak sandbox, asked for through the desktop portal; for SystemPermission.
public sealed partial class LinuxPlatform : IPlatformPermissionSources
{
    private PermissionSource? _cameraPermission;
    private PermissionSource? _locationPermission;

    /// <summary>Whether permissions go through the portal, instead of by whether this is a Flatpak sandbox; for tests.</summary>
    internal bool? PermissionsThroughPortal { get; set; }

    private bool AsksThroughPortal => PermissionsThroughPortal ?? DesktopNotifications.InFlatpak;

    /// <inheritdoc/>
    /// <remarks>
    /// In a Flatpak sandbox, the desktop portal's question (<c>org.freedesktop.portal.Camera.AccessCamera</c>), which
    /// the portal remembers: not determined until the application has asked in this run, since the portal has no way to
    /// read the answer without asking; then granted or denied. Outside a sandbox Linux asks nothing for a camera, and
    /// there is no source: the permission is granted.
    /// </remarks>
    PermissionSource? IPlatformPermissionSources.Camera =>
        AsksThroughPortal ? _cameraPermission ??= new PortalPermission(this, location: false) : null;

    /// <inheritdoc/>
    /// <remarks>
    /// In a Flatpak sandbox, the desktop portal's question for a location session
    /// (<c>org.freedesktop.portal.Location</c>: <c>CreateSession</c>, then <c>Start</c>, which asks; the session is
    /// closed once the portal has answered), read as the camera's is. Outside a sandbox Linux asks nothing, and there is
    /// no source.
    /// </remarks>
    PermissionSource? IPlatformPermissionSources.Location =>
        AsksThroughPortal ? _locationPermission ??= new PortalPermission(this, location: true) : null;

    /// <summary>A permission the portal asks for when its interface is used: the answer of this run's request.</summary>
    private sealed class PortalPermission(LinuxPlatform platform, bool location) : PermissionSource
    {
        private PermissionStatus _status = PermissionStatus.NotDetermined;

        public override PermissionStatus Query() => _status;

        public override Task<PermissionStatus> RequestAsync()
        {
            platform.RequireUiThread();
            if (platform.OpenDesktopPortal(out _) is not { } portal)
                return Task.FromResult(_status);
            var request = new PortalAccessRequest(portal, location, answer => _status = (PermissionStatus)answer);
            request.Start(null);
            return request.Task;
        }
    }
}
