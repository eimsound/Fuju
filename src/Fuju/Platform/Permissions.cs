namespace Fuju.Platform;

/// <summary>
/// The system's own channel for the user's permissions, where it has one that works by name for any permission
/// (<see cref="SystemPermission"/>): Android's runtime permissions, the web's Permissions API, Windows' privacy
/// settings, the system's settings page. A platform implements it alongside <see cref="IPlatform"/>; the core finds it
/// by a type test, so an application that never asks for a permission keeps none of it.
/// </summary>
/// <remarks>
/// <para>
/// Each member answers only for what the platform can do generically, and declines otherwise: then the permission's
/// <see cref="SystemPermission.Source"/>, the component's own code for the system's framework (AVFoundation,
/// CoreLocation, a desktop portal), answers instead. A test platform answers for every permission by its
/// <see cref="SystemPermission.Name"/>, so a component's tests never reach the system.
/// </para>
/// <para>
/// Calls come on the UI thread. A request's task may complete on any thread: the core passes its answer to the UI
/// thread itself.
/// </para>
/// </remarks>
public interface IPlatformPermissions
{
    /// <summary>
    /// The permission's status, where the platform has a channel for it (Android: its
    /// <see cref="SystemPermission.AndroidPermissions"/>; the web: its <see cref="SystemPermission.WebPermission"/>;
    /// Windows: its <see cref="SystemPermission.WindowsCapability"/>); <see langword="false"/> where it has none. Cheap:
    /// a platform whose system answers asynchronously keeps the last answer and refreshes the permission when the next
    /// arrives (<see cref="SystemPermission.Refresh"/>).
    /// </summary>
    /// <param name="permission">The permission.</param>
    /// <param name="status">The status, when the platform answers.</param>
    bool TryQuery(SystemPermission permission, out PermissionStatus status);

    /// <summary>
    /// Asks the user, where the platform has a channel to ask through; <see langword="null"/> where it has none. The
    /// task completes, on any thread, with the status after the user's answer, or with the status as it is when the
    /// question was dismissed or could not be shown.
    /// </summary>
    /// <param name="permission">The permission.</param>
    /// <param name="window">The window the question is about, or <see langword="null"/> for the application's.</param>
    Task<PermissionStatus>? RequestAsync(SystemPermission permission, IPlatformWindow? window);

    /// <summary>
    /// Starts reporting changes of the permission that the system announces, by calling
    /// <see cref="SystemPermission.Refresh"/> on the UI thread. Called once per permission, the first time its status
    /// is read. The default reports nothing: the core reads the status again whenever the application becomes active,
    /// which is when a change made in the system's settings shows.
    /// </summary>
    /// <param name="permission">The permission.</param>
    void Watch(SystemPermission permission)
    {
    }

    /// <summary>
    /// Whether the platform can show the system's settings where the user changes the permission (the application's
    /// page of the system's settings, or the page of the permission's kind). The default is <see langword="false"/>.
    /// </summary>
    /// <param name="permission">The permission.</param>
    bool CanOpenSettings(SystemPermission permission) => false;

    /// <summary>Shows the system's settings for the permission; whether the system showed them.</summary>
    /// <param name="permission">The permission.</param>
    Task<bool> OpenSettingsAsync(SystemPermission permission) => Task.FromResult(false);
}

/// <summary>
/// The platform's own code for the permissions most components need (<see cref="SystemPermission.Camera"/>,
/// <see cref="SystemPermission.Microphone"/>, <see cref="SystemPermission.Location"/>,
/// <see cref="SystemPermission.Notifications"/>), where the system has no channel that works by name
/// (<see cref="IPlatformPermissions"/>) and each of its frameworks asks for its own: AVFoundation, CoreLocation and
/// the notification centre on Apple's systems, the desktop portals on Linux, the browser's APIs that ask when used.
/// A platform implements it alongside <see cref="IPlatform"/>; the core finds it by a type test.
/// </summary>
/// <remarks>
/// Each kind is a member of its own, read only by the permission of that kind, so that an application carries the
/// code, and the names of the system's classes, only of the kinds it uses: an application that never reads
/// <see cref="SystemPermission.Location"/> has nothing of the location framework in it. A member answers
/// <see langword="null"/> where the system asks nothing for the kind. It is read once per platform and kind, on the
/// UI thread, the first time the permission's status is read.
/// </remarks>
public interface IPlatformPermissionSources
{
    /// <summary>The platform's code for the camera's permission, or <see langword="null"/>: the system asks nothing.</summary>
    PermissionSource? Camera => null;

    /// <summary>The platform's code for the microphone's permission, or <see langword="null"/>: the system asks nothing.</summary>
    PermissionSource? Microphone => null;

    /// <summary>The platform's code for the location's permission, or <see langword="null"/>: the system asks nothing.</summary>
    PermissionSource? Location => null;

    /// <summary>The platform's code for the permission to show notifications, or <see langword="null"/>: the system asks nothing.</summary>
    PermissionSource? Notifications => null;
}
