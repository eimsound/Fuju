using System.Runtime.InteropServices;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Tests.Support;

/// <summary>
/// Keeps the windows of a test's UI thread out of the sight of the person at the machine, whatever the test opens.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="UiThread"/> and <see cref="StaThread"/> install it before the test's code runs, and <see cref="Loop.Run"/>
/// refuses a thread without it. A hook on the thread sees each top-level window, the system's menus included, just
/// before it is shown, and makes it fully transparent (a layered window with an alpha of zero), lets the mouse through
/// it and keeps it out of the taskbar and Alt+Tab (<c>WS_EX_NOACTIVATE</c>, which leaves the frame's metrics and what
/// the program itself activates as they are; a popup, a tool window, is in neither already and keeps the styles it was
/// given).
/// </para>
/// <para>
/// The windows are otherwise real ones of the person's desktop. A desktop of the tests' own would not do: a present to a
/// window on a desktop that is not displayed reports <c>DXGI_STATUS_OCCLUDED</c>, for which the platform holds its
/// frames back, and the notification area is on the person's.
/// </para>
/// </remarks>
internal static unsafe partial class Unseen
{
    private const int WhCallWndProc = 4;
    private const int GwlStyle = -16;
    private const uint WmShowWindow = 0x0018;
    private const uint WmWindowPosChanging = 0x0046;
    private const uint SwpShowWindow = 0x0040;
    private const nint WsChild = 0x40000000;
    private const nint WsExTransparent = 0x00000020;
    private const nint WsExLayered = 0x00080000;
    private const uint LwaAlpha = 0x00000002;

    /// <summary><c>CWPSTRUCT</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint LParam;
        public nint WParam;
        public uint Id;
        public nint Window;
    }

    /// <summary><c>WINDOWPOS</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPosition
    {
        public nint Window;
        public nint InsertAfter;
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public uint Flags;
    }

    [LibraryImport("user32", SetLastError = true)]
    private static partial nint SetWindowsHookExW(int kind, delegate* unmanaged<int, nint, nint, nint> procedure, nint module, uint thread);

    [LibraryImport("user32")]
    private static partial nint CallNextHookEx(nint hook, int code, nint wParam, nint lParam);

    [LibraryImport("user32")]
    private static partial int SetLayeredWindowAttributes(nint window, uint colorKey, byte alpha, uint flags);

    [LibraryImport("kernel32")]
    private static partial uint GetCurrentThreadId();

    [ThreadStatic]
    private static bool s_installed;

    /// <summary>Whether the calling thread's windows are kept out of sight.</summary>
    public static bool IsInstalled => s_installed;

    /// <summary>Installs the hook on the calling thread, which keeps it until it ends.</summary>
    public static void Install()
    {
        if (s_installed || !OperatingSystem.IsWindows())
            return;
        if (SetWindowsHookExW(WhCallWndProc, &BeforeMessage, 0, GetCurrentThreadId()) == 0)
            throw new InvalidOperationException("SetWindowsHookEx failed with " + Marshal.GetLastPInvokeError() + ".");
        s_installed = true;
    }

    /// <summary>A message is about to reach a window of the thread.</summary>
    [UnmanagedCallersOnly]
    private static nint BeforeMessage(int code, nint wParam, nint lParam)
    {
        if (code >= 0)
        {
            var message = (Message*)lParam;
            if (message->Id == WmShowWindow ? message->WParam != 0
                : message->Id == WmWindowPosChanging && (((WindowPosition*)message->LParam)->Flags & SwpShowWindow) != 0)
            {
                Hide(message->Window);
            }
        }

        return CallNextHookEx(0, code, wParam, lParam);
    }

    private static void Hide(nint window)
    {
        if ((User32.GetWindowLongPtrW(window, GwlStyle) & WsChild) != 0)
            return;
        nint style = User32.GetWindowLongPtrW(window, User32.GWL_EXSTYLE);
        if ((style & WsExLayered) != 0)
            return; // Done when it was first shown.
        style |= WsExLayered | WsExTransparent;
        if ((style & (nint)User32.WS_EX_TOOLWINDOW) == 0)
            style |= (nint)User32.WS_EX_NOACTIVATE;
        User32.SetWindowLongPtrW(window, User32.GWL_EXSTYLE, style);
        SetLayeredWindowAttributes(window, 0, 0, LwaAlpha);
    }
}
