using System.Runtime.InteropServices;
using Fuju.Platform;
using Fuju.Web.Interop;

namespace Fuju.Web;

// The Permissions API's state of a SystemPermission's web name, and its changes.
public sealed partial class WebPlatform : IPlatformPermissions
{
    private sealed class WatchedPermission(SystemPermission permission)
    {
        public SystemPermission Permission { get; } = permission;

        public PermissionStatus Status { get; set; }

        /// <summary>False once the browser has said it cannot query the name: the source answers instead.</summary>
        public bool Answers { get; set; } = true;
    }

    private readonly List<WatchedPermission> _watchedPermissions = [];

    /// <inheritdoc/>
    /// <remarks>
    /// For a permission with <see cref="SystemPermission.WebPermission"/>: the Permissions API's state (prompt, granted,
    /// denied), which arrives a moment after the permission is first read and on every change; not determined until
    /// then. Where the browser cannot query the name (Firefox for <c>"camera"</c>), the platform declines, and the
    /// component's source answers, or the answer of its last request stands.
    /// </remarks>
    bool IPlatformPermissions.TryQuery(SystemPermission permission, out PermissionStatus status)
    {
        status = PermissionStatus.NotDetermined;
        if (permission.WebPermission is null)
            return false;
        foreach (WatchedPermission watched in _watchedPermissions)
        {
            if (ReferenceEquals(watched.Permission, permission))
            {
                status = watched.Status;
                return watched.Answers;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <see langword="null"/>: a browser asks for a permission when the API it covers is used (<c>getUserMedia</c>,
    /// <c>getCurrentPosition</c>), which the component's source does, during a click or a key press.
    /// </remarks>
    Task<PermissionStatus>? IPlatformPermissions.RequestAsync(SystemPermission permission, IPlatformWindow? window) => null;

    /// <inheritdoc/>
    unsafe void IPlatformPermissions.Watch(SystemPermission permission)
    {
        if (permission.WebPermission is not { } name || _scratch == null || _disposed)
            return;
        foreach (WatchedPermission watched in _watchedPermissions)
        {
            if (ReferenceEquals(watched.Permission, permission))
                return;
        }

        _watchedPermissions.Add(new WatchedPermission(permission));
        fixed (char* text = name)
            Browser.fuju_web_permission_watch(_watchedPermissions.Count, text, name.Length);
    }

    [UnmanagedCallersOnly]
    private static void OnPermission(int id, int state)
    {
        try
        {
            if (s_current is not { _disposed: false } platform || id < 1 || id > platform._watchedPermissions.Count)
                return;
            WatchedPermission watched = platform._watchedPermissions[id - 1];
            watched.Answers = state != 3;
            watched.Status = state is >= 0 and <= 2 ? (PermissionStatus)state : PermissionStatus.NotDetermined;
            watched.Permission.Refresh();
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }
}
