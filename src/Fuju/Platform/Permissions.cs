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
