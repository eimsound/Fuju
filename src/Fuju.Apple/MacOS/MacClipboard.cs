using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>Plain text on an <c>NSPasteboard</c>, by default the general (system) pasteboard.</summary>
/// <remarks>
/// <c>NSPasteboard</c> is synchronous, so both operations complete before they return. Reading another
/// application's promised data can block while that application produces it; AppKit offers no
/// asynchronous form for plain text, so a read is not cancellable once started.
/// </remarks>
internal sealed unsafe class MacClipboard : IClipboard, IDisposable
{
    private static nint s_typeString;
    private readonly nint _pasteboard;

    /// <summary>A clipboard on a pasteboard, which it retains for its lifetime.</summary>
    internal MacClipboard(nint pasteboard)
    {
        _pasteboard = ObjC.Retain(pasteboard);
    }

    /// <summary>The general pasteboard, the one Copy and Paste use.</summary>
    internal static MacClipboard General()
    {
        AppKit.EnsureLoaded();
        return new MacClipboard(Msg.Id(ObjC.Class("NSPasteboard"u8), AppKit.Sel.GeneralPasteboard));
    }

    /// <summary><c>NSPasteboardTypeString</c>, the UTI <c>public.utf8-plain-text</c>.</summary>
    private static nint TypeString
    {
        get
        {
            if (s_typeString == 0)
            {
                AppKit.EnsureLoaded();
                s_typeString = LibSystem.PointerSymbol("NSPasteboardTypeString"u8);
            }

            return s_typeString;
        }
    }

    /// <summary>Releases the pasteboard. The general pasteboard's clipboard lives as long as the platform and is never disposed.</summary>
    public void Dispose() => ObjC.Release(_pasteboard);

    /// <summary>The underlying <c>NSPasteboard</c>, for tests.</summary>
    internal nint Pasteboard => _pasteboard;

    /// <inheritdoc />
    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        nint text = Msg.Id(_pasteboard, AppKit.Sel.StringForType, TypeString);
        return new ValueTask<string?>(text == 0 ? null : ToManaged(text));
    }

    /// <inheritdoc />
    public ValueTask<bool> SetTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        Msg.Int(_pasteboard, AppKit.Sel.ClearContents);
        nint value = Foundation.NewString(text);
        bool written = Msg.Bool(_pasteboard, AppKit.Sel.SetStringForType, value, TypeString) != 0;
        ObjC.Release(value);
        return new ValueTask<bool>(written);
    }

    private static string ToManaged(nint nsString)
    {
        int length = (int)Msg.UInt(nsString, Foundation.Sel.Length);
        if (length == 0)
            return string.Empty;
        return string.Create(length, nsString, static (span, source) =>
        {
            fixed (char* chars = span)
                Msg.Void(source, Foundation.Sel.GetCharactersRange, chars, new NSRange(0, (nuint)span.Length));
        });
    }
}
