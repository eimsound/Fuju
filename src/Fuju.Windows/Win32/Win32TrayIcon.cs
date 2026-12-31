using System.Runtime.InteropServices;
using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// A tray icon (<see cref="IPlatformTrayIcon"/>): an icon in the taskbar's notification area
/// (<c>Shell_NotifyIconW</c>), owned by a hidden window of its own that receives its messages.
/// </summary>
/// <remarks>
/// <para>
/// The icon is added (<c>NIM_ADD</c>, then <c>NIM_SETVERSION</c> with <c>NOTIFYICON_VERSION_4</c>) when it is first given
/// an image, changed in place (<c>NIM_MODIFY</c>), and deleted (<c>NIM_DELETE</c>) when its image is set to none or it is
/// disposed. It is identified by its window and the identifier 1, not by a GUID, which Windows would tie to the
/// executable's path.
/// </para>
/// <para>
/// The image is an <c>HICON</c> of exactly the small-icon size at the primary monitor's DPI
/// (<c>GetSystemMetricsForDpi(SM_CXSMICON)</c>), where the taskbar with the notification area is: the decoded pixels,
/// scaled down to fit if they are larger, centred. The tooltip is shown by the system (<c>NIF_SHOWTIP</c>), at most 127
/// characters of it.
/// </para>
/// <para>
/// With version 4 the notification area sends the window <c>NIN_SELECT</c> for a click with the primary button,
/// <c>NIN_KEYSELECT</c> for <c>Enter</c> or <c>Space</c> on the focused icon, and <c>WM_CONTEXTMENU</c> for a click with
/// the secondary button, the menu key or <c>Shift</c>+<c>F10</c>, with the point to open a menu at. The first two report
/// an activation; the last opens the menu, if there is one, from a posted action: a <see cref="Win32ContextMenu"/> in
/// the taskbar's light or dark theme (<c>SystemUsesLightTheme</c>), aligned as the system aligns drop-down menus
/// (<c>SM_MENUDROPALIGNMENT</c>), and tracked with what a notification-area menu needs to close when the user clicks
/// elsewhere: the window is brought to the foreground first, and a <c>WM_NULL</c> posted to it after.
/// </para>
/// <para>
/// When Explorer starts again it broadcasts <c>TaskbarCreated</c> to every top-level window, and the icon is added
/// again; the message is let through to an elevated process (<c>ChangeWindowMessageFilterEx</c>). The window is a
/// hidden top-level window rather than a message-only one because only top-level windows receive broadcasts. On that
/// message and on the broadcasts of a display or settings change, the icon size is read again, and a change is reported
/// so that the core decodes the image anew.
/// </para>
/// </remarks>
internal sealed unsafe class Win32TrayIcon : IPlatformTrayIcon
{
    /// <summary>The message the notification area sends the window for the icon.</summary>
    internal const uint CallbackMessage = User32.WM_APP + 1;

    private const uint IconId = 1;

    private static readonly Lock s_lock = new();
    private static bool s_registered;
    private static uint s_taskbarCreated;

    private readonly WindowsPlatform _platform;
    private readonly ITrayIconEvents _events;
    private GCHandle _self;
    private nint _window;
    private nint _icon;
    private string? _toolTip;
    private MenuEntry[]? _menu;
    private Win32ContextMenu? _tracking;
    private int _iconSize;
    private bool _added;
    private bool _menuRequested;
    private bool _rightToLeft;
    private bool _disposed;

    internal Win32TrayIcon(WindowsPlatform platform, ITrayIconEvents events)
    {
        _platform = platform;
        _events = events;
        _iconSize = IconSize(out _);
        EnsureClass();
        _self = GCHandle.Alloc(this);
        fixed (char* className = ClassName)
        {
            _window = User32.CreateWindowExW(User32.WS_EX_TOOLWINDOW, className, null, User32.WS_POPUP, 0, 0, 0, 0, 0, 0,
                Kernel32.GetModuleHandleW(null), (void*)GCHandle.ToIntPtr(_self));
        }

        if (_window == 0)
        {
            int error = Marshal.GetLastPInvokeError();
            _self.Free();
            throw new InvalidOperationException("Could not create the tray icon's window (error " + error.ToString() + ").");
        }

        Shell32.ChangeWindowMessageFilterEx(_window, s_taskbarCreated, Shell32.MSGFLT_ALLOW, null);
    }

    /// <summary>The window that receives the icon's messages; for tests.</summary>
    internal nint Window => _window;

    /// <summary>Whether the notification area has the icon; for tests.</summary>
    internal bool IsAdded => _added;

    /// <summary>The <c>HICON</c> shown, or zero; for tests.</summary>
    internal nint IconHandle => _icon;

    /// <summary>The message Explorer broadcasts when the taskbar is created; for tests.</summary>
    internal static uint TaskbarCreatedMessage => s_taskbarCreated;

    /// <summary>Whether the menu has been asked for and is waiting to be tracked from a posted action; for tests.</summary>
    internal bool IsMenuRequested => _menuRequested;

    /// <summary>
    /// The size of the small icons the notification area shows, in device pixels, at the primary monitor's DPI;
    /// <paramref name="scale"/> is that DPI over 96.
    /// </summary>
    internal static int IconSize(out float scale)
    {
        nint monitor = User32.MonitorFromPoint(default, User32.MONITOR_DEFAULTTOPRIMARY);
        uint dpiX = 96, dpiY = 96;
        if (monitor == 0 || Shcore.GetDpiForMonitor(monitor, Shcore.MDT_EFFECTIVE_DPI, &dpiX, &dpiY) < 0 || dpiX == 0)
            dpiX = 96;
        scale = dpiX / 96f;
        int size = User32.GetSystemMetricsForDpi(Shell32.SM_CXSMICON, dpiX);
        return size > 0 ? size : (int)MathF.Round(16 * scale);
    }

    /// <inheritdoc/>
    public void SetImage(DecodedImage? image, Size size)
    {
        if (_disposed)
            return;
        if (image is null)
        {
            Delete();
            DestroyIcon();
            return;
        }

        nint icon = CreateIcon(image, _iconSize);
        if (icon == 0)
            return;
        DestroyIcon();
        _icon = icon;
        if (_added)
            Notify(Shell32.NIM_MODIFY, Shell32.NIF_ICON);
        else
            Add();
    }

    /// <inheritdoc/>
    public void SetToolTip(string? text)
    {
        _toolTip = string.IsNullOrEmpty(text) ? null : text;
        if (!_disposed && _added)
            Notify(Shell32.NIM_MODIFY, Shell32.NIF_TIP | Shell32.NIF_SHOWTIP);
    }

    /// <inheritdoc/>
    public void SetMenu(MenuEntry[]? items) => _menu = items;

    /// <inheritdoc/>
    public void SetMenuDirection(LayoutDirection direction) => _rightToLeft = direction == LayoutDirection.RightToLeft;

    /// <inheritdoc/>
    /// <remarks>Windows has no template images: the image is shown as it is.</remarks>
    public void SetTemplate(bool template)
    {
    }

    /// <summary>Deletes the icon from the notification area and destroys its window.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        Delete();
        DestroyIcon();
        if (_window != 0)
        {
            User32.DestroyWindow(_window);
            _window = 0;
        }

        _self.Free();
    }

    /// <summary>The icon's part of the window procedure; also called by tests with messages the shell would send.</summary>
    internal nint HandleMessage(nint window, uint message, nint wParam, nint lParam)
    {
        if (message == CallbackMessage)
        {
            OnNotification((uint)(lParam & 0xFFFF), wParam);
            return 0;
        }

        if (message == s_taskbarCreated && s_taskbarCreated != 0)
        {
            OnTaskbarCreated();
            return 0;
        }

        switch (message)
        {
            case User32.WM_INITMENUPOPUP:
                _tracking?.OnInitMenuPopup(wParam);
                return 0;
            case User32.WM_DISPLAYCHANGE:
            case User32.WM_SETTINGCHANGE:
            case User32.WM_DPICHANGED:
                CheckIconSize();
                break;
        }

        return User32.DefWindowProcW(window, message, wParam, lParam);
    }

    /// <summary>A notification of version 4: the event in the low word of the message's <c>LPARAM</c>, the point in its <c>WPARAM</c>.</summary>
    private void OnNotification(uint notification, nint point)
    {
        if (_disposed)
            return;
        switch (notification)
        {
            case Shell32.NIN_SELECT:
            case Shell32.NIN_KEYSELECT:
                _events.OnActivated();
                break;
            case Shell32.WM_CONTEXTMENU:
                if (_menu is { } items)
                {
                    int x = (short)(point & 0xFFFF), y = (short)((point >> 16) & 0xFFFF);
                    _menuRequested = true;
                    _platform.Post(() => TrackMenu(items, x, y));
                }

                break;
        }
    }

    /// <summary>Explorer started again: the notification area is new and empty.</summary>
    private void OnTaskbarCreated()
    {
        if (_disposed)
            return;
        if (_added)
        {
            _added = false;
            _platform.TrayIconCount--;
        }

        if (_icon != 0)
            Add();
        CheckIconSize();
    }

    private void CheckIconSize()
    {
        if (_disposed)
            return;
        int size = IconSize(out _);
        if (size == _iconSize)
            return;
        _iconSize = size;
        _events.OnIconSizeChanged();
    }

    private void TrackMenu(MenuEntry[] items, int x, int y)
    {
        _menuRequested = false;
        if (_disposed || _window == 0 || _tracking is not null)
            return;
        var menu = new Win32ContextMenu(items, _rightToLeft, _events.OnMenuEntryChosen);
        try
        {
            if (menu.Handle == 0)
                return;
            UxTheme.SetMenuTheme(Win32Appearance.IsTaskbarDark());
            uint flags = User32.TPM_RETURNCMD | User32.TPM_RIGHTBUTTON |
                         (User32.GetSystemMetrics(Shell32.SM_MENUDROPALIGNMENT) != 0 ? User32.TPM_RIGHTALIGN : User32.TPM_LEFTALIGN) |
                         (_rightToLeft ? User32.TPM_LAYOUTRTL : 0);

            // As the SDK's notification icon sample does. Without the foreground the menu does not close when the user
            // clicks elsewhere; the posted message makes the next menu open on the first click.
            Shell32.SetForegroundWindow(_window);
            _tracking = menu;
            int chosen;
            try
            {
                chosen = User32.TrackPopupMenuEx(menu.Handle, flags, x, y, _window, null);
            }
            finally
            {
                _tracking = null;
            }

            User32.PostMessageW(_window, Shell32.WM_NULL, 0, 0);
            if (chosen > 0 && !_disposed)
                menu.Choose((uint)chosen);
        }
        finally
        {
            menu.Dispose();
        }
    }

    private void Add()
    {
        if (_icon == 0 || _window == 0)
            return;
        if (!Notify(Shell32.NIM_ADD, Shell32.NIF_MESSAGE | Shell32.NIF_ICON | Shell32.NIF_TIP | Shell32.NIF_SHOWTIP))
            return;
        _added = true;
        _platform.TrayIconCount++;
        NOTIFYICONDATAW data = Data(0);
        data.Version = Shell32.NOTIFYICON_VERSION_4;
        Shell32.Shell_NotifyIconW(Shell32.NIM_SETVERSION, &data);
    }

    private void Delete()
    {
        if (!_added)
            return;
        _added = false;
        _platform.TrayIconCount--;
        Notify(Shell32.NIM_DELETE, 0);
    }

    /// <summary>Calls <c>Shell_NotifyIconW</c>; whether it succeeded.</summary>
    internal bool Notify(uint message, uint flags)
    {
        NOTIFYICONDATAW data = Data(flags);
        return Shell32.Shell_NotifyIconW(message, &data) != 0;
    }

    private NOTIFYICONDATAW Data(uint flags)
    {
        NOTIFYICONDATAW data = default;
        data.Size = (uint)sizeof(NOTIFYICONDATAW);
        data.Window = _window;
        data.Id = IconId;
        data.Flags = flags;
        data.CallbackMessage = CallbackMessage;
        data.Icon = _icon;
        if (_toolTip is { } tip)
        {
            // The field holds 127 characters and a terminator; a longer tip is cut between code points.
            int length = tip.Length <= 127 ? tip.Length : char.IsSurrogatePair(tip[126], tip[127]) ? 126 : 127;
            tip.AsSpan(0, length).CopyTo(new Span<char>(data.Tip, 128));
        }

        return data;
    }

    private void DestroyIcon()
    {
        if (_icon != 0)
            Shell32.DestroyIcon(_icon);
        _icon = 0;
    }

    /// <summary>
    /// An icon of <paramref name="size"/> by <paramref name="size"/> pixels showing the first frame, scaled down to fit if
    /// it is larger and centred; zero on failure.
    /// </summary>
    internal static nint CreateIcon(DecodedImage image, int size)
    {
        byte[] pixels = image.Frames[0].Pixels;
        int width = image.Width, height = image.Height;
        if (width > size || height > size)
        {
            float fit = Math.Min((float)size / width, (float)size / height);
            int fitWidth = Math.Max(1, (int)MathF.Round(width * fit)), fitHeight = Math.Max(1, (int)MathF.Round(height * fit));
            pixels = ImagePixels.Downsample(pixels, width, height, fitWidth, fitHeight);
            width = fitWidth;
            height = fitHeight;
        }

        var header = new BITMAPINFOHEADER
        {
            Size = (uint)sizeof(BITMAPINFOHEADER),
            Width = size,
            Height = -size,
            Planes = 1,
            BitCount = 32,
            Compression = Ole.BI_RGB,
        };
        void* bits;
        nint color = Ole.CreateDIBSection(0, &header, Ole.DIB_RGB_COLORS, &bits, 0, 0);
        if (color == 0 || bits == null)
            return 0;

        // An icon's colour bitmap has straight alpha, in BGRA order.
        var bgra = new Span<byte>(bits, size * size * 4);
        bgra.Clear();
        int left = (size - width) / 2, top = (size - height) / 2;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int from = ((y * width) + x) * 4;
                int to = (((top + y) * size) + left + x) * 4;
                int alpha = pixels[from + 3];
                if (alpha == 0)
                    continue;
                bgra[to] = Straight(pixels[from + 2], alpha);
                bgra[to + 1] = Straight(pixels[from + 1], alpha);
                bgra[to + 2] = Straight(pixels[from], alpha);
                bgra[to + 3] = (byte)alpha;
            }
        }

        // The mask is ignored where the colour bitmap has alpha, but an icon must have one: all zero, rows of whole words.
        int stride = (size + 15) / 16 * 2;
        byte[] zeros = new byte[stride * size];
        nint mask;
        fixed (byte* p = zeros)
            mask = Shell32.CreateBitmap(size, size, 1, 1, p);
        nint icon = 0;
        if (mask != 0)
        {
            ICONINFO info = new() { IsIcon = 1, Mask = mask, Color = color };
            icon = Shell32.CreateIconIndirect(&info);
            Ole.DeleteObject(mask);
        }

        Ole.DeleteObject(color);
        return icon;
    }

    private static byte Straight(byte premultiplied, int alpha) =>
        alpha >= 255 ? premultiplied : (byte)Math.Min(255, ((premultiplied * 255) + (alpha / 2)) / alpha);

    private static ReadOnlySpan<char> ClassName => "Fuju.TrayIcon\0";

    private static void EnsureClass()
    {
        lock (s_lock)
        {
            if (s_registered)
                return;
            fixed (char* name = ClassName)
            {
                WNDCLASSEXW windowClass = new()
                {
                    Size = (uint)sizeof(WNDCLASSEXW),
                    WndProc = &WindowProcedure,
                    Instance = Kernel32.GetModuleHandleW(null),
                    ClassName = name,
                };
                if (User32.RegisterClassExW(&windowClass) == 0)
                    throw new InvalidOperationException("RegisterClassExW failed with error " + Marshal.GetLastPInvokeError().ToString() + ".");
            }

            fixed (char* name = "TaskbarCreated")
                s_taskbarCreated = Shell32.RegisterWindowMessageW(name);
            s_registered = true;
        }
    }

    /// <summary>
    /// The window procedure of the icons' windows: <c>GWLP_USERDATA</c> holds a handle to the icon, set on
    /// <c>WM_NCCREATE</c> and cleared on <c>WM_NCDESTROY</c>, as in <see cref="WindowClass"/>. An exception goes to the
    /// platform, which ends its event loop and rethrows it.
    /// </summary>
    [UnmanagedCallersOnly]
    private static nint WindowProcedure(nint window, uint message, nint wParam, nint lParam)
    {
        Win32TrayIcon? icon = null;
        try
        {
            if (message == User32.WM_NCCREATE)
                User32.SetWindowLongPtrW(window, User32.GWLP_USERDATA, *(nint*)lParam); // CREATESTRUCTW starts with lpCreateParams.
            nint owner = User32.GetWindowLongPtrW(window, User32.GWLP_USERDATA);
            if (owner != 0)
            {
                icon = GCHandle.FromIntPtr(owner).Target as Win32TrayIcon;
                if (message == User32.WM_NCDESTROY)
                    User32.SetWindowLongPtrW(window, User32.GWLP_USERDATA, 0);
                if (icon is not null)
                    return icon.HandleMessage(window, message, wParam, lParam);
            }

            return User32.DefWindowProcW(window, message, wParam, lParam);
        }
        catch (Exception e)
        {
            icon?._platform.ReportCallbackError(e);
            return 0;
        }
    }
}
