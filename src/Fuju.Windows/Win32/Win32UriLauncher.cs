using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>Opens a URI in the program registered for its scheme, for <see cref="IPlatformUriLauncher"/>.</summary>
/// <remarks>
/// <para>
/// <c>ShellExecuteExW</c> with the <c>open</c> verb is given the URI's escaped form (<see cref="Uri.AbsoluteUri"/>)
/// as the file, and no parameters or working directory, so nothing in the URI reaches a command line except through
/// the program the scheme is registered to. The owner window, when there is one, is the parent of anything the shell
/// shows; the program is asked to show its window normally.
/// </para>
/// <para>
/// <c>SEE_MASK_FLAG_NO_UI</c> keeps the shell from showing UI of its own when it fails: where no program is registered
/// for the scheme, the call returns <see langword="false"/> instead of offering to find an app, and the application
/// decides what the user sees.
/// </para>
/// </remarks>
internal static unsafe class Win32UriLauncher
{
    private static readonly Task<bool> s_opened = Task.FromResult(true);
    private static readonly Task<bool> s_refused = Task.FromResult(false);

    /// <summary>Opens <paramref name="uri"/>; whether the shell found a program for it and started or told it.</summary>
    /// <param name="uri">An absolute URI.</param>
    /// <param name="owner">The window the request comes from, or 0.</param>
    /// <returns>A task that is already complete.</returns>
    internal static Task<bool> Open(Uri uri, nint owner)
    {
        if (!string.Equals(uri.Scheme, Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase) && !HasProtocolHandler(uri.Scheme))
            return s_refused;

        fixed (char* verb = "open")
        fixed (char* file = uri.AbsoluteUri)
        {
            SHELLEXECUTEINFOW info = new()
            {
                Size = (uint)sizeof(SHELLEXECUTEINFOW),
                Mask = Shell32.SEE_MASK_FLAG_NO_UI,
                Window = owner,
                Verb = verb,
                File = file,
                Show = Shell32.SW_SHOWNORMAL,
            };
            return Shell32.ShellExecuteExW(&info) != 0 ? s_opened : s_refused;
        }
    }

    internal static bool HasProtocolHandler(string scheme)
    {
        if (string.IsNullOrEmpty(scheme))
            return false;
        const uint flags = Shell32.ASSOCF_INIT_IGNOREUNKNOWN | Shell32.ASSOCF_IS_PROTOCOL;
        fixed (char* assoc = scheme)
        {
            return QueryAssociation(flags, Shell32.ASSOCSTR_COMMAND, assoc)
                || QueryAssociation(flags, Shell32.ASSOCSTR_DELEGATEEXECUTE, assoc)
                || QueryAssociation(flags, Shell32.ASSOCSTR_APPID, assoc);
        }
    }

    private static bool QueryAssociation(uint flags, uint str, char* assoc)
    {
        uint length = 0;
        int hr = Shell32.AssocQueryStringW(flags, str, assoc, null, null, &length);
        return hr >= 0 && length > 1;
    }
}
