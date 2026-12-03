using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary><c>NOTIFYICONDATAW</c>, with the union of <c>uTimeout</c> and <c>uVersion</c> as <see cref="Version"/>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NOTIFYICONDATAW
{
    public uint Size;
    public nint Window;
    public uint Id;
    public uint Flags;
    public uint CallbackMessage;
    public nint Icon;
    public fixed char Tip[128];
    public uint State;
    public uint StateMask;
    public fixed char Info[256];
    public uint Version;
    public fixed char InfoTitle[64];
    public uint InfoFlags;
    public Guid GuidItem;
    public nint BalloonIcon;
}

/// <summary><c>ICONINFO</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ICONINFO
{
    public int IsIcon;
    public uint HotspotX;
    public uint HotspotY;
    public nint Mask;
    public nint Color;
}

/// <summary><c>SHELLEXECUTEINFOW</c>, with the union of <c>hIcon</c> and <c>hMonitor</c> as <see cref="IconOrMonitor"/>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct SHELLEXECUTEINFOW
{
    public uint Size;
    public uint Mask;
    public nint Window;
    public char* Verb;
    public char* File;
    public char* Parameters;
    public char* Directory;
    public int Show;
    public nint InstApp;
    public void* IdList;
    public char* Class;
    public nint ClassKey;
    public uint HotKey;
    public nint IconOrMonitor;
    public nint Process;
}

/// <summary>
/// The notification area's functions (<c>Shell_NotifyIconW</c>) and what a tray icon needs besides: icons made from
/// pixels, the message Explorer broadcasts when the taskbar is created, and the foreground switch before a menu. And
/// <c>ShellExecuteExW</c>, which opens a URI in the program registered for its scheme.
/// </summary>
/// <remarks>
/// Every function here exists on Windows 10, so all are bound directly: <c>ChangeWindowMessageFilterEx</c> since
/// Windows 7, the rest since earlier systems.
/// </remarks>
internal static unsafe partial class Shell32
{
    internal const uint NIM_ADD = 0;
    internal const uint NIM_MODIFY = 1;
    internal const uint NIM_DELETE = 2;
    internal const uint NIM_SETVERSION = 4;
    internal const uint NIF_MESSAGE = 0x01;
    internal const uint NIF_ICON = 0x02;
    internal const uint NIF_TIP = 0x04;
    internal const uint NIF_SHOWTIP = 0x80;
    internal const uint NOTIFYICON_VERSION_4 = 4;
    internal const uint NIN_SELECT = 0x0400;
    internal const uint NIN_KEYSELECT = 0x0401;
    internal const uint WM_NULL = 0x0000;
    internal const uint WM_CONTEXTMENU = 0x007B;
    internal const uint MSGFLT_ALLOW = 1;
    internal const int SM_CXSMICON = 49;
    internal const int SM_MENUDROPALIGNMENT = 40;
    internal const uint SEE_MASK_FLAG_NO_UI = 0x00000400;
    internal const int SW_SHOWNORMAL = 1;
    internal const uint ASSOCF_INIT_IGNOREUNKNOWN = 0x00000400;
    internal const uint ASSOCF_IS_PROTOCOL = 0x00001000;
    internal const uint ASSOCSTR_COMMAND = 1;
    internal const uint ASSOCSTR_DELEGATEEXECUTE = 18;
    internal const uint ASSOCSTR_APPID = 21;

    [LibraryImport(Libraries.Shell32)]
    internal static partial int Shell_NotifyIconW(uint message, NOTIFYICONDATAW* data);

    [LibraryImport(Libraries.Shell32)]
    internal static partial int ShellExecuteExW(SHELLEXECUTEINFOW* info);

    [LibraryImport(Libraries.Shlwapi)]
    internal static partial int AssocQueryStringW(uint flags, uint str, char* assoc, char* extra, char* output, uint* outLength);

    [LibraryImport(Libraries.User32)]
    internal static partial uint RegisterWindowMessageW(char* name);

    [LibraryImport(Libraries.User32)]
    internal static partial int ChangeWindowMessageFilterEx(nint window, uint message, uint action, void* status);

    [LibraryImport(Libraries.User32)]
    internal static partial int SetForegroundWindow(nint window);

    [LibraryImport(Libraries.User32)]
    internal static partial nint CreateIconIndirect(ICONINFO* info);

    [LibraryImport(Libraries.User32)]
    internal static partial int DestroyIcon(nint icon);

    [LibraryImport(Libraries.Gdi32)]
    internal static partial nint CreateBitmap(int width, int height, uint planes, uint bitCount, void* bits);
}
