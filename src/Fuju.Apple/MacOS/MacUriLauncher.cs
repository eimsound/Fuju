using Fuju.Apple.Interop;

namespace Fuju.Apple.MacOS;

/// <summary>Opens a URI in the application the system has for its scheme, through <c>NSWorkspace</c>.</summary>
/// <remarks>
/// The workspace is first asked which application would open the URI (<c>URLForApplicationToOpenURL:</c>); with none,
/// nothing is opened and the system shows nothing. <c>openURL:</c> then hands the URI to that application, starting
/// it if needed, and returns whether it did. Both are synchronous.
/// </remarks>
internal static unsafe class MacUriLauncher
{
    private static readonly Task<bool> s_opened = Task.FromResult(true);
    private static readonly Task<bool> s_refused = Task.FromResult(false);

    private static class Sel // Its own selectors, so that only an application that opens a URI keeps them.
    {
        internal static readonly nint SharedWorkspace = ObjC.Sel("sharedWorkspace"u8);
        internal static readonly nint URLWithString = ObjC.Sel("URLWithString:"u8);
        internal static readonly nint URLForApplicationToOpenURL = ObjC.Sel("URLForApplicationToOpenURL:"u8);
        internal static readonly nint OpenURL = ObjC.Sel("openURL:"u8);
    }

    /// <summary>Opens <paramref name="uri"/>, given in its escaped form; the task is complete when it is returned.</summary>
    internal static Task<bool> Open(Uri uri) => TryOpen(uri.AbsoluteUri) ? s_opened : s_refused;

    private static bool TryOpen(string uri)
    {
        AppKit.EnsureLoaded();
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        nint text = Foundation.NewString(uri);
        try
        {
            nint url = Msg.Id(ObjC.Class("NSURL"u8), Sel.URLWithString, text);
            if (url == 0)
                return false; // Not a URL as Foundation reads it.
            nint workspace = Msg.Id(ObjC.Class("NSWorkspace"u8), Sel.SharedWorkspace);
            return Msg.Id(workspace, Sel.URLForApplicationToOpenURL, url) != 0 && Msg.Bool(workspace, Sel.OpenURL, url) != 0;
        }
        finally
        {
            ObjC.Release(text);
        }
    }
}
