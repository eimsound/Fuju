using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary><c>POINT</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct POINT
{
    public int X;
    public int Y;
}

/// <summary><c>RECT</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RECT
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}

/// <summary><c>WNDCLASSEXW</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct WNDCLASSEXW
{
    public uint Size;
    public uint Style;
    public delegate* unmanaged<nint, uint, nint, nint, nint> WndProc;
    public int ClassExtra;
    public int WindowExtra;
    public nint Instance;
    public nint Icon;
    public nint Cursor;
    public nint Background;
    public char* MenuName;
    public char* ClassName;
    public nint SmallIcon;
}

/// <summary><c>MSG</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MSG
{
    public nint Window;
    public uint Message;
    public nint WParam;
    public nint LParam;
    public uint Time;
    public POINT Point;
    public uint Private;
}

/// <summary><c>TRACKMOUSEEVENT</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct TRACKMOUSEEVENT
{
    public uint Size;
    public uint Flags;
    public nint Window;
    public uint HoverTime;
}

/// <summary><c>MONITORINFO</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MONITORINFO
{
    public uint Size;
    public RECT Monitor;
    public RECT Work;
    public uint Flags;
}

/// <summary><c>PAINTSTRUCT</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PAINTSTRUCT
{
    public nint Dc;
    public int Erase;
    public RECT Paint;
    public int Restore;
    public int IncUpdate;
    public fixed byte Reserved[32];
}

/// <summary><c>INPUT_MESSAGE_SOURCE</c>: where the input message being processed came from.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct INPUT_MESSAGE_SOURCE
{
    public uint DeviceType;
    public uint OriginId;
}

/// <summary><c>POINTER_INFO</c>: what the system knows of one pointer at one message.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct POINTER_INFO
{
    public uint PointerType;
    public uint PointerId;
    public uint FrameId;
    public uint PointerFlags;
    public nint SourceDevice;
    public nint Target;
    public POINT PixelLocation;
    public POINT HimetricLocation;
    public POINT PixelLocationRaw;
    public POINT HimetricLocationRaw;
    public uint Time;
    public uint HistoryCount;
    public int InputData;
    public uint KeyStates;
    /// <summary>The performance counter's value when the pointer message was received; zero where the device gave none.</summary>
    public ulong PerformanceCount;
    public int ButtonChangeType;
}

/// <summary><c>MINMAXINFO</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MINMAXINFO
{
    public POINT Reserved;
    public POINT MaxSize;
    public POINT MaxPosition;
    public POINT MinTrackSize;
    public POINT MaxTrackSize;
}

/// <summary><c>WINDOWPLACEMENT</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct WINDOWPLACEMENT
{
    public uint Length;
    public uint Flags;
    public uint ShowCmd;
    public POINT MinPosition;
    public POINT MaxPosition;
    public RECT NormalPosition;
}

/// <summary><c>NCCALCSIZE_PARAMS</c>: the first rectangle is the proposed window, to be made the client area.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NCCALCSIZE_PARAMS
{
    public RECT Proposed;
    public RECT OldWindow;
    public RECT OldClient;
    public void* Position;
}

/// <summary><c>HIGHCONTRASTW</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct HIGHCONTRASTW
{
    public uint Size;
    public uint Flags;
    public char* DefaultScheme;
}

/// <summary><c>MENUITEMINFOW</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct MENUITEMINFOW
{
    public uint Size;
    public uint Mask;
    public uint Type;
    public uint State;
    public uint Id;
    public nint SubMenu;
    public nint CheckedBitmap;
    public nint UncheckedBitmap;
    public nuint ItemData;
    public char* TypeData;
    public uint Length;
    public nint ItemBitmap;
}

/// <summary>The user32 functions and constants used by this assembly. All arguments are blittable; BOOL is <c>int</c>.</summary>
internal static unsafe partial class User32
{
    // Window messages.
    internal const uint WM_NCCREATE = 0x0081;
    internal const uint WM_NCDESTROY = 0x0082;
    internal const uint WM_DESTROY = 0x0002;
    internal const uint WM_SIZE = 0x0005;
    internal const uint WM_PAINT = 0x000F;
    internal const uint WM_CLOSE = 0x0010;
    internal const uint WM_QUIT = 0x0012;
    internal const uint WM_ERASEBKGND = 0x0014;
    internal const uint WM_SYSCOMMAND = 0x0112;
    internal const uint WM_MOUSEMOVE = 0x0200;
    internal const uint WM_LBUTTONDOWN = 0x0201;
    internal const uint WM_LBUTTONUP = 0x0202;
    internal const uint WM_RBUTTONDOWN = 0x0204;
    internal const uint WM_RBUTTONUP = 0x0205;
    internal const uint WM_MBUTTONDOWN = 0x0207;
    internal const uint WM_MBUTTONUP = 0x0208;
    internal const uint WM_CAPTURECHANGED = 0x0215;
    internal const uint WM_ENTERSIZEMOVE = 0x0231;
    internal const uint WM_EXITSIZEMOVE = 0x0232;
    internal const uint WM_MOUSELEAVE = 0x02A3;
    internal const uint WM_DPICHANGED = 0x02E0;
    internal const uint WM_APP = 0x8000;

    internal const nint SC_CLOSE = 0xF060;
    internal const nint SIZE_MINIMIZED = 1;

    // Window styles and creation.
    internal const uint WS_OVERLAPPEDWINDOW = 0x00CF0000;
    internal const int CW_USEDEFAULT = unchecked((int)0x80000000);
    internal const nint HWND_MESSAGE = -3;
    internal const int GWLP_USERDATA = -21;
    internal const int SW_HIDE = 0;
    internal const int SW_SHOWNORMAL = 1;
    internal const int SW_SHOWNOACTIVATE = 4;
    internal const uint SWP_NOMOVE = 0x0002;
    internal const uint SWP_NOZORDER = 0x0004;
    internal const uint SWP_NOACTIVATE = 0x0010;
    internal const uint MONITOR_DEFAULTTONEAREST = 2;
    internal const uint TME_LEAVE = 0x00000002;
    internal const nint IDC_ARROW = 32512;

    /// <summary><c>DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2</c>.</summary>
    internal const nint DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = -4;

    [LibraryImport(Libraries.User32, SetLastError = true)]
    internal static partial ushort RegisterClassExW(WNDCLASSEXW* windowClass);

    [LibraryImport(Libraries.User32, SetLastError = true)]
    internal static partial nint CreateWindowExW(uint exStyle, char* className, char* windowName, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, void* param);

    [LibraryImport(Libraries.User32)]
    internal static partial int DestroyWindow(nint window);

    [LibraryImport(Libraries.User32)]
    internal static partial nint DefWindowProcW(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport(Libraries.User32)]
    internal static partial int ShowWindow(nint window, int command);

    [LibraryImport(Libraries.User32, SetLastError = true)]
    internal static partial int GetMessageW(MSG* message, nint window, uint filterMin, uint filterMax);

    [LibraryImport(Libraries.User32)]
    internal static partial int TranslateMessage(MSG* message);

    [LibraryImport(Libraries.User32)]
    internal static partial nint DispatchMessageW(MSG* message);

    [LibraryImport(Libraries.User32)]
    internal static partial int PostMessageW(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport(Libraries.User32)]
    internal static partial void PostQuitMessage(int exitCode);

    [LibraryImport(Libraries.User32)]
    internal static partial int GetClientRect(nint window, RECT* rect);

    [LibraryImport(Libraries.User32)]
    internal static partial int AdjustWindowRectExForDpi(RECT* rect, uint style, int menu, uint exStyle, uint dpi);

    [LibraryImport(Libraries.User32)]
    internal static partial uint GetDpiForWindow(nint window);

    [LibraryImport(Libraries.User32)]
    internal static partial int SetProcessDpiAwarenessContext(nint context);

    [LibraryImport(Libraries.User32)]
    internal static partial nint SetThreadDpiAwarenessContext(nint context);

    [LibraryImport(Libraries.User32)]
    internal static partial int SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

    [LibraryImport(Libraries.User32)]
    internal static partial nint SetWindowLongPtrW(nint window, int index, nint value);

    [LibraryImport(Libraries.User32)]
    internal static partial nint GetWindowLongPtrW(nint window, int index);

    [LibraryImport(Libraries.User32)]
    internal static partial nint LoadCursorW(nint instance, nint name);

    [LibraryImport(Libraries.User32)]
    internal static partial nint SetCapture(nint window);

    [LibraryImport(Libraries.User32)]
    internal static partial int ReleaseCapture();

    [LibraryImport(Libraries.User32)]
    internal static partial nint GetCapture();

    [LibraryImport(Libraries.User32)]
    internal static partial int TrackMouseEvent(TRACKMOUSEEVENT* track);

    [LibraryImport(Libraries.User32)]
    internal static partial int GetCursorPos(POINT* point);

    [LibraryImport(Libraries.User32)]
    internal static partial int ScreenToClient(nint window, POINT* point);

    [LibraryImport(Libraries.User32)]
    internal static partial nint MonitorFromWindow(nint window, uint flags);

    [LibraryImport(Libraries.User32)]
    internal static partial int GetMonitorInfoW(nint monitor, MONITORINFO* info);

    [LibraryImport(Libraries.User32)]
    internal static partial nint BeginPaint(nint window, PAINTSTRUCT* paint);

    [LibraryImport(Libraries.User32)]
    internal static partial int EndPaint(nint window, PAINTSTRUCT* paint);

    // ---- Focus, keyboard and text ----

    internal const uint WM_ACTIVATE = 0x0006;
    internal const uint WM_SETFOCUS = 0x0007;
    internal const uint WM_KILLFOCUS = 0x0008;
    internal const uint WM_GETOBJECT = 0x003D;
    internal const uint WM_CANCELMODE = 0x001F;
    internal const uint WM_SETCURSOR = 0x0020;
    internal const uint WM_KEYDOWN = 0x0100;
    internal const uint WM_KEYUP = 0x0101;
    internal const uint WM_CHAR = 0x0102;
    internal const uint WM_DEADCHAR = 0x0103;
    internal const uint WM_SYSKEYDOWN = 0x0104;
    internal const uint WM_SYSKEYUP = 0x0105;
    internal const uint WM_SYSCHAR = 0x0106;
    internal const uint WM_SYSDEADCHAR = 0x0107;
    internal const uint WM_UNICHAR = 0x0109;
    internal const uint WM_TIMER = 0x0113;
    internal const uint UNICODE_NOCHAR = 0xFFFF;
    internal const nint SC_KEYMENU = 0xF100;
    internal const nint HTCLIENT = 1;
    internal const nint SIZE_RESTORED = 0;
    internal const uint PM_NOREMOVE = 0x0000;
    internal const uint PM_REMOVE = 0x0001;
    internal const uint PM_QS_INPUT = 0x1C070000;
    internal const uint PM_QS_POSTMESSAGE = 0x00980000;
    internal const uint WM_KEYFIRST = 0x0100;
    internal const uint WM_KEYLAST = 0x0109;
    internal const uint MAPVK_VK_TO_VSC_EX = 4;

    // Virtual keys (winuser.h); letters and digits are their ASCII codes.
    internal const int VK_LBUTTON = 0x01;
    internal const int VK_BACK = 0x08;
    internal const int VK_TAB = 0x09;
    internal const int VK_CLEAR = 0x0C;
    internal const int VK_RETURN = 0x0D;
    internal const int VK_SHIFT = 0x10;
    internal const int VK_CONTROL = 0x11;
    internal const int VK_MENU = 0x12;
    internal const int VK_PAUSE = 0x13;
    internal const int VK_CAPITAL = 0x14;
    internal const int VK_KANA = 0x15;
    internal const int VK_HANJA = 0x19;
    internal const int VK_ESCAPE = 0x1B;
    internal const int VK_CONVERT = 0x1C;
    internal const int VK_NONCONVERT = 0x1D;
    internal const int VK_MODECHANGE = 0x1F;
    internal const int VK_SPACE = 0x20;
    internal const int VK_PRIOR = 0x21;
    internal const int VK_NEXT = 0x22;
    internal const int VK_END = 0x23;
    internal const int VK_HOME = 0x24;
    internal const int VK_LEFT = 0x25;
    internal const int VK_UP = 0x26;
    internal const int VK_RIGHT = 0x27;
    internal const int VK_DOWN = 0x28;
    internal const int VK_SNAPSHOT = 0x2C;
    internal const int VK_INSERT = 0x2D;
    internal const int VK_DELETE = 0x2E;
    internal const int VK_HELP = 0x2F;
    internal const int VK_LWIN = 0x5B;
    internal const int VK_RWIN = 0x5C;
    internal const int VK_APPS = 0x5D;
    internal const int VK_SLEEP = 0x5F;
    internal const int VK_NUMPAD0 = 0x60;
    internal const int VK_DIVIDE = 0x6F;
    internal const int VK_F1 = 0x70;
    internal const int VK_F10 = 0x79;
    internal const int VK_F24 = 0x87;
    internal const int VK_NUMLOCK = 0x90;
    internal const int VK_SCROLL = 0x91;
    internal const int VK_LSHIFT = 0xA0;
    internal const int VK_RSHIFT = 0xA1;
    internal const int VK_LCONTROL = 0xA2;
    internal const int VK_RCONTROL = 0xA3;
    internal const int VK_LMENU = 0xA4;
    internal const int VK_RMENU = 0xA5;
    internal const int VK_BROWSER_BACK = 0xA6;
    internal const int VK_BROWSER_FORWARD = 0xA7;
    internal const int VK_BROWSER_REFRESH = 0xA8;
    internal const int VK_BROWSER_STOP = 0xA9;
    internal const int VK_BROWSER_SEARCH = 0xAA;
    internal const int VK_BROWSER_FAVORITES = 0xAB;
    internal const int VK_BROWSER_HOME = 0xAC;
    internal const int VK_VOLUME_MUTE = 0xAD;
    internal const int VK_VOLUME_DOWN = 0xAE;
    internal const int VK_VOLUME_UP = 0xAF;
    internal const int VK_MEDIA_NEXT_TRACK = 0xB0;
    internal const int VK_MEDIA_PREV_TRACK = 0xB1;
    internal const int VK_MEDIA_STOP = 0xB2;
    internal const int VK_MEDIA_PLAY_PAUSE = 0xB3;
    internal const int VK_LAUNCH_MAIL = 0xB4;
    internal const int VK_LAUNCH_APP1 = 0xB6;
    internal const int VK_LAUNCH_APP2 = 0xB7;
    internal const int VK_PROCESSKEY = 0xE5;
    internal const int VK_PACKET = 0xE7;
    internal const int VK_OEM_ATTN = 0xF0;
    internal const int VK_OEM_FINISH = 0xF1;
    internal const int VK_OEM_COPY = 0xF2;

    [LibraryImport(Libraries.User32)]
    internal static partial nint GetFocus();

    [LibraryImport(Libraries.User32)]
    internal static partial short GetKeyState(int virtualKey);

    [LibraryImport(Libraries.User32)]
    internal static partial int GetKeyboardState(byte* state);

    [LibraryImport(Libraries.User32)]
    internal static partial nint GetKeyboardLayout(uint threadId);

    [LibraryImport(Libraries.User32)]
    internal static partial int ToUnicodeEx(uint virtualKey, uint scanCode, byte* keyState, char* buffer, int bufferLength, uint flags, nint layout);

    [LibraryImport(Libraries.User32)]
    internal static partial uint MapVirtualKeyExW(uint code, uint mapType, nint layout);

    [LibraryImport(Libraries.User32)]
    internal static partial int PeekMessageW(MSG* message, nint window, uint filterMin, uint filterMax, uint remove);

    [LibraryImport(Libraries.User32)]
    internal static partial int GetMessageTime();

    [LibraryImport(Libraries.User32)]
    internal static partial nint GetMessageExtraInfo();

    [LibraryImport(Libraries.User32)]
    internal static partial int SystemParametersInfoW(uint action, uint param, void* value, uint winIni);

    [LibraryImport(Libraries.User32)]
    internal static partial nuint SetTimer(nint window, nuint id, uint milliseconds, void* timerProc);

    [LibraryImport(Libraries.User32)]
    internal static partial int KillTimer(nint window, nuint id);

    // ---- Pointer ----

    internal const uint WM_MOUSEWHEEL = 0x020A;
    internal const uint WM_MOUSEHWHEEL = 0x020E;
    internal const uint WM_POINTERUPDATE = 0x0245;
    internal const uint WM_POINTERDOWN = 0x0246;
    internal const uint WM_POINTERUP = 0x0247;
    internal const uint WM_POINTERLEAVE = 0x024A;
    internal const uint WM_POINTERACTIVATE = 0x024B;
    internal const uint WM_POINTERCAPTURECHANGED = 0x024C;
    internal const uint DM_POINTERHITTEST = 0x0250;
    internal const nint PA_NOACTIVATE = 3;
    internal const int WHEEL_DELTA = 120;
    internal const uint WHEEL_PAGESCROLL = 0xFFFFFFFF;
    internal const uint SPI_GETWHEELSCROLLLINES = 0x0068;
    internal const uint SPI_GETWHEELSCROLLCHARS = 0x006C;
    internal const int SM_CXDOUBLECLK = 36;
    internal const int SM_CYDOUBLECLK = 37;
    internal const nint MK_SHIFT = 0x0004;
    internal const nint MK_CONTROL = 0x0008;
    internal const uint PT_TOUCH = 2;
    internal const uint PT_PEN = 3;
    internal const uint PT_TOUCHPAD = 5;
    internal const uint POINTER_MESSAGE_FLAG_INCONTACT = 0x00000004;
    internal const uint POINTER_MESSAGE_FLAG_FIRSTBUTTON = 0x00000010;
    internal const uint POINTER_MESSAGE_FLAG_SECONDBUTTON = 0x00000020;
    internal const uint POINTER_MESSAGE_FLAG_CANCELED = 0x00008000;

    /// <summary><c>IMDT_TOUCHPAD</c> in <c>INPUT_MESSAGE_SOURCE.deviceType</c>.</summary>
    internal const uint IMDT_TOUCHPAD = 0x00000010;

    [LibraryImport(Libraries.User32)]
    internal static partial uint GetDoubleClickTime();

    [LibraryImport(Libraries.User32)]
    internal static partial int GetSystemMetricsForDpi(int index, uint dpi);

    [LibraryImport(Libraries.User32)]
    internal static partial int GetPointerType(uint pointerId, uint* pointerType);

    [LibraryImport(Libraries.User32)]
    internal static partial int GetPointerInfo(uint pointerId, POINTER_INFO* info);

    [LibraryImport(Libraries.User32)]
    internal static partial int GetCurrentInputMessageSource(INPUT_MESSAGE_SOURCE* source);

    [LibraryImport(Libraries.User32)]
    internal static partial int ClientToScreen(nint window, POINT* point);

    [LibraryImport(Libraries.User32)]
    internal static partial nint WindowFromPoint(POINT point);

    // ---- Cursors ----

    internal const nint IDC_IBEAM = 32513;
    internal const nint IDC_WAIT = 32514;
    internal const nint IDC_CROSS = 32515;
    internal const nint IDC_SIZENWSE = 32642;
    internal const nint IDC_SIZENESW = 32643;
    internal const nint IDC_SIZEWE = 32644;
    internal const nint IDC_SIZENS = 32645;
    internal const nint IDC_SIZEALL = 32646;
    internal const nint IDC_NO = 32648;
    internal const nint IDC_HAND = 32649;
    internal const nint IDC_APPSTARTING = 32650;
    internal const nint IDC_HELP = 32651;

    [LibraryImport(Libraries.User32)]
    internal static partial nint SetCursor(nint cursor);

    // ---- Clipboard ----

    internal const uint CF_BITMAP = 2;
    internal const uint CF_DIB = 8;
    internal const uint CF_UNICODETEXT = 13;
    internal const uint CF_DIBV5 = 17;

    [LibraryImport(Libraries.User32)]
    internal static partial int OpenClipboard(nint owner);

    [LibraryImport(Libraries.User32)]
    internal static partial int CloseClipboard();

    [LibraryImport(Libraries.User32)]
    internal static partial int EmptyClipboard();

    [LibraryImport(Libraries.User32)]
    internal static partial nint GetClipboardData(uint format);

    [LibraryImport(Libraries.User32)]
    internal static partial nint SetClipboardData(uint format, nint memory);

    [LibraryImport(Libraries.User32)]
    internal static partial int IsClipboardFormatAvailable(uint format);

    // ---- Minimised and occluded windows ----

    internal const uint WM_WINDOWPOSCHANGED = 0x0047;
    internal const uint WM_DISPLAYCHANGE = 0x007E;
    internal const int SW_SHOWMINNOACTIVE = 7;

    [LibraryImport(Libraries.User32)]
    internal static partial int IsIconic(nint window);

    internal const uint EVENT_OBJECT_CLOAKED = 0x8017;
    internal const uint EVENT_OBJECT_UNCLOAKED = 0x8018;
    internal const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    internal const int OBJID_WINDOW = 0;

    /// <summary>
    /// <c>SetWinEventHook</c>. Out of context, the callback runs on the calling thread, from its message loop,
    /// with the hook, the event, the window, the object and child identifiers, the thread and the time.
    /// </summary>
    [LibraryImport(Libraries.User32)]
    internal static partial nint SetWinEventHook(uint eventMin, uint eventMax, nint module,
        delegate* unmanaged<nint, uint, nint, int, int, uint, uint, void> callback, uint processId, uint threadId, uint flags);

    [LibraryImport(Libraries.User32)]
    internal static partial int UnhookWinEvent(nint hook);

    // ---- Popups ----

    internal const uint WS_POPUP = 0x80000000;
    internal const uint WS_EX_TOPMOST = 0x00000008;
    internal const uint WS_EX_TOOLWINDOW = 0x00000080;
    internal const uint WS_EX_NOREDIRECTIONBITMAP = 0x00200000;
    internal const uint WS_EX_NOACTIVATE = 0x08000000;
    internal const int GWL_EXSTYLE = -20;
    internal const uint WM_MOUSEACTIVATE = 0x0021;
    internal const nint MA_NOACTIVATE = 3;
    internal const uint WM_NCLBUTTONDOWN = 0x00A1;
    internal const uint WM_NCRBUTTONDOWN = 0x00A4;
    internal const uint WM_NCMBUTTONDOWN = 0x00A7;
    internal const uint SWP_NOSIZE = 0x0001;
    internal const uint SWP_SHOWWINDOW = 0x0040;
    internal const int SW_SHOWNA = 8;

    [LibraryImport(Libraries.User32)]
    internal static partial nint MonitorFromPoint(POINT point, uint flags);

    [LibraryImport(Libraries.User32)]
    internal static partial int IsWindowVisible(nint window);

    // ---- Frames, size and state ----

    internal const uint WM_MOVE = 0x0003;
    internal const uint WM_GETMINMAXINFO = 0x0024;
    internal const uint WM_NCCALCSIZE = 0x0083;
    internal const uint WM_NCHITTEST = 0x0084;
    internal const uint WM_NCMOUSEMOVE = 0x00A0;
    internal const uint WM_NCLBUTTONUP = 0x00A2;
    internal const uint WM_NCLBUTTONDBLCLK = 0x00A3;
    internal const uint WM_NCMOUSELEAVE = 0x02A2;
    internal const nint HTNOWHERE = 0;
    internal const nint HTCAPTION = 2;
    internal const nint HTMINBUTTON = 8;
    internal const nint HTMAXBUTTON = 9;
    internal const nint HTTOP = 12;
    internal const nint HTCLOSE = 20;
    internal const nint SIZE_MAXIMIZED = 2;
    internal const int SW_SHOWMINIMIZED = 2;
    internal const int SW_MAXIMIZE = 3;
    internal const int SW_MINIMIZE = 6;
    internal const int SW_RESTORE = 9;
    internal const int SW_SHOW = 5;
    internal const nint SC_MINIMIZE = 0xF020;
    internal const nint SC_MAXIMIZE = 0xF030;
    internal const nint SC_RESTORE = 0xF120;
    internal const nint HWND_TOPMOST = -1;
    internal const nint HWND_NOTOPMOST = -2;
    internal const uint SWP_FRAMECHANGED = 0x0020;
    internal const uint SWP_NOOWNERZORDER = 0x0200;
    internal const uint TME_NONCLIENT = 0x00000010;
    internal const int SM_CXSIZEFRAME = 32;
    internal const int SM_CYSIZEFRAME = 33;
    internal const int SM_CXPADDEDBORDER = 92;
    internal const int GWL_STYLE = -16;
    internal const uint WS_CAPTION = 0x00C00000;
    internal const uint WS_THICKFRAME = 0x00040000;
    internal const uint MONITOR_DEFAULTTOPRIMARY = 1;

    [LibraryImport(Libraries.User32)]
    internal static partial int SetWindowTextW(nint window, char* text);

    [LibraryImport(Libraries.User32)]
    internal static partial int GetWindowPlacement(nint window, WINDOWPLACEMENT* placement);

    [LibraryImport(Libraries.User32)]
    internal static partial int SetWindowPlacement(nint window, WINDOWPLACEMENT* placement);

    [LibraryImport(Libraries.User32)]
    internal static partial int IsZoomed(nint window);

    [LibraryImport(Libraries.User32)]
    internal static partial int GetWindowRect(nint window, RECT* rect);

    [LibraryImport(Libraries.User32)]
    internal static partial nint SendMessageW(nint window, uint message, nint wParam, nint lParam);

    // ---- Appearance ----

    internal const uint WM_SYSCOLORCHANGE = 0x0015;
    internal const uint WM_SETTINGCHANGE = 0x001A;
    internal const uint WM_POWERBROADCAST = 0x0218;
    internal const nint PBT_APMSUSPEND = 0x4;
    internal const nint PBT_APMRESUMESUSPEND = 0x7;
    internal const nint PBT_APMRESUMEAUTOMATIC = 0x12;
    internal const uint WM_THEMECHANGED = 0x031A;
    internal const uint WM_DWMCOLORIZATIONCOLORCHANGED = 0x0320;
    internal const uint SPI_GETHIGHCONTRAST = 0x0042;
    internal const uint SPI_GETCLIENTAREAANIMATION = 0x1042;
    internal const uint SPI_GETMOUSEHOVERTIME = 0x0066;
    internal const uint SPI_GETMENUSHOWDELAY = 0x006A;
    internal const uint SPI_GETMESSAGEDURATION = 0x2016;
    internal const int SM_CARETBLINKINGENABLED = 0x2002;

    [LibraryImport(Libraries.User32)]
    internal static partial uint GetCaretBlinkTime();

    [LibraryImport(Libraries.User32)]
    internal static partial int GetSystemMetrics(int index);
    internal const uint HCF_HIGHCONTRASTON = 0x00000001;
    internal const int COLOR_WINDOW = 5;
    internal const int COLOR_WINDOWTEXT = 8;
    internal const int COLOR_HIGHLIGHT = 13;
    internal const int COLOR_HIGHLIGHTTEXT = 14;
    internal const int COLOR_BTNFACE = 15;
    internal const int COLOR_GRAYTEXT = 17;
    internal const int COLOR_BTNTEXT = 18;
    internal const int COLOR_HOTLIGHT = 26;

    /// <summary><c>GetSysColor</c>: a <c>COLORREF</c>, <c>0x00BBGGRR</c>.</summary>
    [LibraryImport(Libraries.User32)]
    internal static partial uint GetSysColor(int index);

    // Popup menus (Win32/Win32ContextMenu.cs).
    internal const uint WM_INITMENUPOPUP = 0x0117;
    internal const uint MIIM_STATE = 0x00000001;
    internal const uint MIIM_ID = 0x00000002;
    internal const uint MIIM_SUBMENU = 0x00000004;
    internal const uint MIIM_STRING = 0x00000040;
    internal const uint MIIM_FTYPE = 0x00000100;
    internal const uint MFT_STRING = 0x00000000;
    internal const uint MFT_SEPARATOR = 0x00000800;
    internal const uint MFT_RADIOCHECK = 0x00000200;
    internal const uint MFT_RIGHTORDER = 0x00002000;
    internal const uint MFS_DISABLED = 0x00000003;
    internal const uint MFS_CHECKED = 0x00000008;
    internal const uint TPM_LEFTALIGN = 0x0000;
    internal const uint TPM_RIGHTALIGN = 0x0008;
    internal const uint TPM_TOPALIGN = 0x0000;
    internal const uint TPM_RIGHTBUTTON = 0x0002;
    internal const uint TPM_RETURNCMD = 0x0100;
    internal const uint TPM_LAYOUTRTL = 0x8000;

    [LibraryImport(Libraries.User32, SetLastError = true)]
    internal static partial nint CreatePopupMenu();

    /// <summary>Destroys a menu and the submenus attached to its items.</summary>
    [LibraryImport(Libraries.User32)]
    internal static partial int DestroyMenu(nint menu);

    [LibraryImport(Libraries.User32)]
    internal static partial int GetMenuItemCount(nint menu);

    [LibraryImport(Libraries.User32, SetLastError = true)]
    internal static partial int InsertMenuItemW(nint menu, uint item, int byPosition, MENUITEMINFOW* info);

    [LibraryImport(Libraries.User32, SetLastError = true)]
    internal static partial int GetMenuItemInfoW(nint menu, uint item, int byPosition, MENUITEMINFOW* info);

    [LibraryImport(Libraries.User32, SetLastError = true)]
    internal static partial int SetMenuItemInfoW(nint menu, uint item, int byPosition, MENUITEMINFOW* info);

    /// <summary>
    /// Shows a popup menu at a point of the screen (device pixels) and runs its modal loop until it closes. With
    /// <see cref="TPM_RETURNCMD"/> it returns the chosen item's identifier, or zero.
    /// </summary>
    [LibraryImport(Libraries.User32, SetLastError = true)]
    internal static partial int TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint window, void* parameters);

    /// <summary>The low word of an <c>LPARAM</c> as a signed coordinate (<c>GET_X_LPARAM</c>).</summary>
    internal static int SignedLow(nint lParam) => (short)(lParam & 0xFFFF);

    /// <summary>The high word of an <c>LPARAM</c> as a signed coordinate (<c>GET_Y_LPARAM</c>).</summary>
    internal static int SignedHigh(nint lParam) => (short)((lParam >> 16) & 0xFFFF);
}
