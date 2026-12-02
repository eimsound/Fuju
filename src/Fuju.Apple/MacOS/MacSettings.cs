using Fuju.Apple.Interop;

namespace Fuju.Apple.MacOS;

/// <summary>
/// The application's settings in its user defaults (<c>+[NSUserDefaults standardUserDefaults]</c>): the domain of the
/// bundle identifier, or of the executable's name outside a bundle, where macOS keeps every application's preferences
/// (<c>~/Library/Preferences/&lt;domain&gt;.plist</c>) and where the windows' remembered frames already are. Values are
/// strings; the system writes them to disk by itself.
/// </summary>
internal static class MacSettings
{
    private static class Sel
    {
        internal static readonly nint StandardUserDefaults = ObjC.Sel("standardUserDefaults"u8);
        internal static readonly nint StringForKey = ObjC.Sel("stringForKey:"u8);
        internal static readonly nint SetObjectForKey = ObjC.Sel("setObject:forKey:"u8);
        internal static readonly nint RemoveObjectForKey = ObjC.Sel("removeObjectForKey:"u8);
    }

    private static nint Defaults => Msg.Id(ObjC.Class("NSUserDefaults"u8), Sel.StandardUserDefaults);

    internal static string? Read(string key)
    {
        using var pool = ObjC.AutoreleasePool();
        nint name = Foundation.NewString(key);
        try
        {
            nint value = Msg.Id(Defaults, Sel.StringForKey, name);
            return value == 0 ? null : Foundation.ToManaged(value);
        }
        finally
        {
            ObjC.Release(name);
        }
    }

    internal static void Write(string key, string? value)
    {
        using var pool = ObjC.AutoreleasePool();
        nint name = Foundation.NewString(key);
        try
        {
            if (value is null)
            {
                Msg.Void(Defaults, Sel.RemoveObjectForKey, name);
                return;
            }

            nint text = Foundation.NewString(value);
            Msg.Void(Defaults, Sel.SetObjectForKey, text, name);
            ObjC.Release(text);
        }
        finally
        {
            ObjC.Release(name);
        }
    }
}
