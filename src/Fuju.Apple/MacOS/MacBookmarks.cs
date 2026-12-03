using Fuju.Apple.Interop;

namespace Fuju.Apple.MacOS;

/// <summary>
/// Security-scoped bookmarks, which keep a sandboxed application's access to a file or folder the user chose across
/// runs. Outside the App Sandbox a path gives access by itself, and none is made.
/// </summary>
/// <remarks>
/// Creating one needs the <c>com.apple.security.files.bookmarks.app-scope</c> entitlement besides
/// <c>com.apple.security.files.user-selected.read-write</c> (or <c>read-only</c>); without it creation fails and the
/// item's token is its path, which restores an item the application may not open. A restored bookmark's access is
/// started (<c>startAccessingSecurityScopedResource</c>) and kept for the rest of the run, as the item may be opened at
/// any time; a stale one is restored and its token should be made again.
/// </remarks>
internal static unsafe class MacBookmarks
{
    internal const string TokenPrefix = "macos-bookmark:";
    private const nuint WithSecurityScope = 1 << 11; // NSURLBookmarkCreationWithSecurityScope, NSURLBookmarkResolutionWithSecurityScope

    private static readonly nint s_bookmarkData = ObjC.Sel("bookmarkDataWithOptions:includingResourceValuesForKeys:relativeToURL:error:"u8);
    private static readonly nint s_resolve = ObjC.Sel("URLByResolvingBookmarkData:options:relativeToURL:bookmarkDataIsStale:error:"u8);
    private static readonly nint s_base64Encoded = ObjC.Sel("base64EncodedStringWithOptions:"u8);
    private static readonly nint s_initWithBase64 = ObjC.Sel("initWithBase64EncodedString:options:"u8);
    private static readonly nint s_startAccessing = ObjC.Sel("startAccessingSecurityScopedResource"u8);

    /// <summary>Whether the process runs in the App Sandbox, where a path alone does not keep access.</summary>
    internal static bool IsSandboxed { get; } = Environment.GetEnvironmentVariable("APP_SANDBOX_CONTAINER_ID") is { Length: > 0 };

    /// <summary>A token holding a security-scoped bookmark of <paramref name="path"/>; null when one cannot be made.</summary>
    internal static string? Create(string path)
    {
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        nint error = 0;
        nint data = Msg.Id(MacDesktop.FileUrl(path), s_bookmarkData, WithSecurityScope, 0, 0, &error);
        if (data == 0)
            return null;
        return MacDesktop.String(Msg.Id(data, s_base64Encoded, (nuint)0)) is { } text ? TokenPrefix + text : null;
    }

    /// <summary>The path a token's bookmark resolves to, with access started; null when it is not one or cannot be resolved.</summary>
    internal static string? Resolve(string token)
    {
        if (!token.StartsWith(TokenPrefix, StringComparison.Ordinal))
            return null;
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        nint text = Foundation.NewString(token.Substring(TokenPrefix.Length));
        nint data = Msg.Id(Msg.Id(ObjC.Class("NSData"u8), Foundation.Sel.Alloc), s_initWithBase64, text, (nuint)0);
        ObjC.Release(text);
        if (data == 0)
            return null;
        try
        {
            byte stale = 0;
            nint error = 0;
            nint url = Msg.Id(ObjC.Class("NSURL"u8), s_resolve, data, WithSecurityScope, 0, &stale, &error);
            if (url == 0)
                return null;
            Msg.Bool(url, s_startAccessing);
            return MacDesktop.PathOfUrl(url);
        }
        finally
        {
            ObjC.Release(data);
        }
    }
}
