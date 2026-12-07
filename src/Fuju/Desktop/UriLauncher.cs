using Fuju.Platform;

namespace Fuju;

/// <summary>
/// Opens a URI in the program the system has for it: a web address in the user's default browser, a <c>mailto:</c>
/// address in the mail program.
/// </summary>
/// <remarks>
/// <para>
/// <c>bool opened = await UriLauncher.Open("https://example.com/docs");</c>
/// </para>
/// <para>
/// <b>What is opened.</b> Only an absolute URI: a relative one names nothing by itself, and <see cref="Open(string)"/>
/// returns <see langword="false"/> for it, as for text that is not a URI. And only a URI whose scheme is allowed.
/// <see cref="Open(Uri)"/> and <see cref="Open(string)"/> allow <c>http</c>, <c>https</c> and <c>mailto</c>, which
/// start a browser or a mail program and nothing else, so they are safe to call with an address that came from a
/// document, a message or a server. The system would take much more: a <c>file:</c> URI opens a local file in its
/// program, which for an executable or a script means running it, and any installed program may register a scheme of
/// its own and be started with whatever the URI says. A link in content the application did not write must not reach
/// those, so they are opened only when the calling code names the scheme:
/// <c>UriLauncher.Open(uri, "https", "tel")</c> allows exactly the schemes listed. Give the schemes as constants; a
/// list taken from the content allows whatever the content asks for. A URI that is refused is not passed to the
/// system, and the result is <see langword="false"/>.
/// </para>
/// <para>
/// <b>What each system does.</b>
/// <list type="bullet">
/// <item>On macOS <c>NSWorkspace</c> opens it in the default application for the scheme.</item>
/// <item>On Windows <c>ShellExecuteEx</c> opens it in the program registered for the scheme; with none registered
/// the shell shows nothing of its own.</item>
/// <item>On Linux the desktop portal (<c>org.freedesktop.portal.OpenURI</c>) opens it, and where no portal answers,
/// <c>xdg-open</c>. With neither, <see cref="IsSupported"/> is <see langword="false"/>.</item>
/// <item>On iOS <c>UIApplication</c>'s <c>openURL:</c> opens it in the application that handles the scheme, and the
/// task completes when the system has answered.</item>
/// <item>On Android an <c>ACTION_VIEW</c> intent opens it, in the user's chosen application for the address or in a
/// chooser; with no application for the scheme the result is <see langword="false"/>.</item>
/// <item>On the web the browser opens an <c>http</c> or <c>https</c> address in a new tab, which cannot reach the
/// application's page, and gives any other scheme to its handler for it while the page stays as it is. A browser
/// only opens a tab while the application handles user input (a click, a key), and does not tell the page when it
/// blocked one, so the result there says the browser was asked. A <c>javascript:</c> URI is refused there even when
/// the caller allows the scheme: it is code for the page, not a place to open.</item>
/// </list>
/// </para>
/// <para>
/// The result is whether the system took the URI: it is <see langword="false"/> when the URI was refused here, when
/// the system has no program for the scheme or the user dismissed the system's chooser, and when the platform cannot
/// open URIs at all (<see cref="IsSupported"/> is <see langword="false"/>). None of these throws. What the program
/// then does with the address (whether the page loads) is not reported.
/// </para>
/// <para>
/// Call it on the UI thread while the application runs, from a handler of user input where possible; the
/// <c>await</c> resumes on the UI thread. On macOS and Windows the task is already complete when it is returned.
/// </para>
/// <para>
/// Called in a window on another platform than the application's (<see cref="App.OpenMainWindow(IPlatform)"/>), the
/// URI opens on that window's platform where the platform opens URIs, and otherwise on the application's.
/// </para>
/// </remarks>
public static class UriLauncher
{
    private static readonly Task<bool> s_refused = Task.FromResult(false);

    /// <summary>
    /// Whether the system can open URIs for the running application: always on macOS, Windows and the web; on Linux
    /// with a desktop portal on the session bus or <c>xdg-open</c> installed.
    /// </summary>
    /// <remarks><see langword="false"/> while no application runs.</remarks>
    public static bool IsSupported => App.WindowService<IPlatformUriLauncher>() is { CanOpenUris: true };

    /// <summary>Opens an <c>http</c>, <c>https</c> or <c>mailto</c> URI in the system's program for it.</summary>
    /// <param name="uri">The URI, absolute.</param>
    /// <returns>Whether the system took it; <see langword="false"/> for a relative URI or another scheme.</returns>
    public static Task<bool> Open(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        return IsWebOrMail(uri) ? Launch(uri) : s_refused;
    }

    /// <summary>Opens an <c>http</c>, <c>https</c> or <c>mailto</c> URI, given as text, in the system's program for it.</summary>
    /// <param name="uri">The URI, absolute.</param>
    /// <returns>Whether the system took it; <see langword="false"/> for text that is not an absolute URI or another scheme.</returns>
    public static Task<bool> Open(string uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        return Uri.TryCreate(uri, UriKind.Absolute, out Uri? parsed) && IsWebOrMail(parsed) ? Launch(parsed) : s_refused;
    }

    /// <summary>Opens a URI of one of the schemes the caller allows in the system's program for it.</summary>
    /// <param name="uri">The URI, absolute.</param>
    /// <param name="schemes">
    /// The schemes allowed, without the colon and in any case: <c>"https", "tel"</c>. They replace the default three.
    /// See the remarks of <see cref="UriLauncher"/> for what allowing <c>file</c> or an application's own scheme means.
    /// </param>
    /// <returns>Whether the system took it; <see langword="false"/> for a relative URI or a scheme not listed.</returns>
    public static Task<bool> Open(Uri uri, params ReadOnlySpan<string> schemes)
    {
        ArgumentNullException.ThrowIfNull(uri);
        return IsAllowed(uri, schemes) ? Launch(uri) : s_refused;
    }

    /// <summary>Opens a URI, given as text, of one of the schemes the caller allows in the system's program for it.</summary>
    /// <param name="uri">The URI, absolute.</param>
    /// <param name="schemes">The schemes allowed, as for <see cref="Open(Uri, ReadOnlySpan{string})"/>.</param>
    /// <returns>Whether the system took it; <see langword="false"/> for text that is not an absolute URI or a scheme not listed.</returns>
    public static Task<bool> Open(string uri, params ReadOnlySpan<string> schemes)
    {
        ArgumentNullException.ThrowIfNull(uri);
        return Uri.TryCreate(uri, UriKind.Absolute, out Uri? parsed) && IsAllowed(parsed, schemes) ? Launch(parsed) : s_refused;
    }

    private static bool IsWebOrMail(Uri uri) =>
        uri.IsAbsoluteUri && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeMailto);

    private static bool IsAllowed(Uri uri, ReadOnlySpan<string> schemes)
    {
        if (!uri.IsAbsoluteUri)
            return false;
        string scheme = uri.Scheme;
        for (int i = 0; i < schemes.Length; i++)
        {
            if (string.Equals(schemes[i], scheme, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static Task<bool> Launch(Uri uri)
    {
        if (App.WindowService<IPlatformUriLauncher>() is not { CanOpenUris: true } launcher)
            return s_refused;
        // A popup is not a window the system can hang a chooser off: the window that opened it is. A window of another
        // platform than the launcher's is none of the launcher's.
        WindowHost? host = WindowHost.Ambient is { } ambient ? FilePicker.TopLevel(ambient) : null;
        return launcher.OpenUriAsync(uri, host is { IsClosed: false } && ReferenceEquals(host.Platform, launcher) ? host.Window : null);
    }
}
