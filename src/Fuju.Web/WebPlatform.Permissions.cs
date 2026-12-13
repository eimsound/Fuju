using System.Runtime.InteropServices;
using Fuju.Platform;
using Fuju.Web.Interop;

namespace Fuju.Web;

// The Permissions API's state of a SystemPermission's web name, and its changes.
public sealed partial class WebPlatform : IPlatformPermissions, IPlatformPermissionSources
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
    /// <c>getCurrentPosition</c>), which the component's source does, or the platform's own for the kinds Fuju knows
    /// (<see cref="IPlatformPermissionSources"/>), during a click or a key press.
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

    private readonly List<AskingSource?> _openRequests = [];
    private AskingSource? _camera, _microphone, _location, _notifications;

    /// <inheritdoc/>
    /// <remarks>Asks by a capture of video that is stopped at once (<c>getUserMedia</c>).</remarks>
    PermissionSource? IPlatformPermissionSources.Camera => _camera ??= new AskingSource(this, 0);

    /// <inheritdoc/>
    /// <remarks>Asks by a capture of audio that is stopped at once (<c>getUserMedia</c>).</remarks>
    PermissionSource? IPlatformPermissionSources.Microphone => _microphone ??= new AskingSource(this, 1);

    /// <inheritdoc/>
    /// <remarks>Asks by reading one position (<c>getCurrentPosition</c>).</remarks>
    PermissionSource? IPlatformPermissionSources.Location => _location ??= new AskingSource(this, 2);

    /// <inheritdoc/>
    /// <remarks>Asks with <c>Notification.requestPermission</c>; denied where the browser has no notifications.</remarks>
    PermissionSource? IPlatformPermissionSources.Notifications => _notifications ??= new AskingSource(this, 3);

    /// <summary>
    /// The question a browser asks when the API a permission covers is used, for one of the kinds Fuju knows. The
    /// Permissions API gives the status (<see cref="IPlatformPermissions.TryQuery"/>); where the browser cannot query
    /// the kind, the status is the answer of the last request.
    /// </summary>
    private sealed class AskingSource(WebPlatform platform, int kind) : PermissionSource
    {
        private PermissionStatus _answered;
        private TaskCompletionSource<PermissionStatus>? _request;

        /// <inheritdoc/>
        public override PermissionStatus Query() => _answered;

        /// <inheritdoc/>
        public override Task<PermissionStatus> RequestAsync()
        {
            if (_request is { } open)
                return open.Task;
            if (platform._disposed)
                return Task.FromResult(_answered);
            _request = new TaskCompletionSource<PermissionStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
            int id = platform._openRequests.IndexOf(null);
            if (id < 0)
            {
                id = platform._openRequests.Count;
                platform._openRequests.Add(this);
            }
            else
            {
                platform._openRequests[id] = this;
            }

            Browser.fuju_web_permission_request(id + 1, kind);
            return _request.Task;
        }

        /// <summary>The browser's answer: 1 granted, 2 denied, anything else no answer, which leaves the status.</summary>
        internal void OnAnswer(int answer, PermissionStatus known)
        {
            if (answer is 1 or 2)
                _answered = (PermissionStatus)answer;
            TaskCompletionSource<PermissionStatus>? request = _request;
            _request = null;
            request?.TrySetResult(answer is 1 or 2 ? _answered : known);
        }
    }

    /// <summary>The status the Permissions API last gave for a kind's name, or what the source last heard.</summary>
    private PermissionStatus KnownStatus(AskingSource source)
    {
        string name = WebName(source);
        foreach (WatchedPermission watched in _watchedPermissions)
        {
            if (watched.Answers && watched.Permission.WebPermission == name)
                return watched.Status;
        }

        return source.Query();
    }

    /// <summary>
    /// Takes a request's answer as the state of the kind's name: the API's own word, which not every browser's
    /// Permissions API repeats at once, or announces at all (Safari).
    /// </summary>
    private void TakeAnswer(AskingSource source, PermissionStatus answer)
    {
        string name = WebName(source);
        foreach (WatchedPermission watched in _watchedPermissions)
        {
            if (watched.Permission.WebPermission == name)
                watched.Status = answer;
        }
    }

    private string WebName(AskingSource source) =>
        ReferenceEquals(source, _camera) ? "camera" : ReferenceEquals(source, _microphone) ? "microphone"
        : ReferenceEquals(source, _location) ? "geolocation" : "notifications";

    [UnmanagedCallersOnly]
    private static void OnPermission(int id, int state)
    {
        try
        {
            if (s_current is { _disposed: false } asked && id < 0 && -id <= asked._openRequests.Count)
            {
                AskingSource? source = asked._openRequests[-id - 1];
                asked._openRequests[-id - 1] = null;
                if (source is not null)
                {
                    if (state is 1 or 2)
                        asked.TakeAnswer(source, (PermissionStatus)state);
                    source.OnAnswer(state, asked.KnownStatus(source));
                }

                return;
            }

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
