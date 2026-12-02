namespace Fuju.Platform;

/// <summary>
/// Opening a URI in the program the system has for it (<see cref="UriLauncher"/>): a web address in the default
/// browser, a <c>mailto:</c> address in the mail program. A platform implements it alongside <see cref="IPlatform"/>
/// where the system can do that; the core finds it by a type test, so an application that never opens a URI keeps
/// none of it.
/// </summary>
/// <remarks>
/// <para>
/// macOS implements it with <c>NSWorkspace</c>, Windows with <c>ShellExecuteEx</c>, Linux with the desktop portal's
/// <c>org.freedesktop.portal.OpenURI</c> and, where no portal answers, <c>xdg-open</c>, iOS with <c>UIApplication</c>'s
/// <c>openURL:</c>, Android with an <c>ACTION_VIEW</c> intent, the web with <c>window.open</c> for a web address and
/// the browser's handler for any other scheme.
/// </para>
/// <para>
/// The core has already checked the URI: it is absolute and its scheme is one the caller allows. The platform gives
/// the system <see cref="Uri.AbsoluteUri"/>, the escaped form, and nothing else of it. Calls come on the UI thread.
/// </para>
/// </remarks>
public interface IPlatformUriLauncher
{
    /// <summary>
    /// Whether the system can open URIs for this process: on Linux only with a desktop portal on the session bus or
    /// <c>xdg-open</c> on the path. Read on the UI thread; a platform may ask the system the first time and keep the
    /// answer.
    /// </summary>
    bool CanOpenUris { get; }

    /// <summary>
    /// Asks the system to open a URI in the program it has for the URI's scheme. Does not throw when the system
    /// refuses: the task's result says so.
    /// </summary>
    /// <param name="uri">An absolute URI.</param>
    /// <param name="owner">
    /// The window the request comes from, for a system that shows a chooser over it (the desktop portal), or
    /// <see langword="null"/> when no window's code asked.
    /// </param>
    /// <returns>
    /// A task that completes on the UI thread with whether the system took the URI: it found a program for it and
    /// started or told it. <see langword="false"/> where <see cref="CanOpenUris"/> is <see langword="false"/>.
    /// </returns>
    Task<bool> OpenUriAsync(Uri uri, IPlatformWindow? owner);
}
