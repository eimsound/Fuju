using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>Size, position, state, backdrops, custom title bars and remembered placements of a <see cref="Win32Window"/>.</summary>
/// <remarks>
/// <para>
/// <b>Coordinates.</b> <see cref="IPlatformWindow.Position"/> is the client area's top-left corner in logical pixels from
/// the top-left corner of the primary monitor's work area, at the primary monitor's scale: device pixels of the virtual
/// screen divided by that scale.
/// </para>
/// <para>
/// <b>State.</b> Maximise, minimise and restore are <c>ShowWindow</c> commands (activating, as the system's own do);
/// full screen takes the frame away (<c>WS_CAPTION</c>, <c>WS_THICKFRAME</c>) and covers the monitor, keeping the
/// window's placement to come back to. Changes, the user's included, are read on <c>WM_SIZE</c> and reported once.
/// Size limits are applied in <c>WM_GETMINMAXINFO</c>, converted from content sizes at the window's DPI. Always on top is
/// <c>HWND_TOPMOST</c>.
/// </para>
/// <para>
/// <b>Remembered placement</b> is the window's <c>WINDOWPLACEMENT</c> (normal position and size, and whether it is
/// maximised), which Windows applies across monitors and DPIs, kept as a <c>REG_BINARY</c> value named after the key in
/// <c>HKCU\Software\&lt;id&gt;\Placements</c>, the application's own key (<see cref="ApplicationIdentity"/>), and
/// written when the window closes. A window remembered
/// minimised opens normally; one remembered full screen opens full screen.
/// </para>
/// <para>
/// <b>Backdrops.</b> The window reads only <see cref="Backdrop.Windows"/>: a backdrop with nothing stated for Windows
/// leaves it solid. A transparent backdrop or a Windows material makes it be created with
/// <c>WS_EX_NOREDIRECTIONBITMAP</c> and a transparent surface (see <c>D3D11Renderer.ForTransparentWindow</c>), and its
/// frame is extended over the whole client area (<c>DwmExtendFrameIntoClientArea</c> with -1 margins; from the bottom edge
/// only under a custom title bar, so that DWM draws no caption buttons over the application's), so that where the
/// content is transparent the desktop window manager shows the system backdrop (<c>DWMWA_SYSTEMBACKDROP_TYPE</c>: Mica,
/// Mica Alt, Acrylic, or none for a transparent window). The frame and the material follow the content's theme
/// (<see cref="SetAppearance"/>) through <c>DWMWA_USE_IMMERSIVE_DARK_MODE</c>. A window created solid cannot get a backdrop later (the redirection bitmap is
/// fixed at creation); one created with a backdrop can change to another. Where the desktop window manager refuses
/// <c>DWMWA_SYSTEMBACKDROP_TYPE</c> (Windows 10) the window reports no material support, so the core fills it with
/// the background colour instead of leaving it see-through; a transparent backdrop works as before.
/// </para>
/// <para>
/// <b>Custom title bar.</b> <c>WM_NCCALCSIZE</c> keeps the system's side and bottom borders and gives the client area
/// the rest of the window up to its top edge (minus the frame thickness while maximised, which extends past the
/// monitor). The window keeps <c>WS_CAPTION</c>, so the system keeps its animations, snapping, shadow and window menu.
/// <c>WM_NCHITTEST</c> answers the top resize border itself, then asks <see cref="IWindowEvents.HitTestFrame"/>: the drag
/// area is <c>HTCAPTION</c> (moving, double-click maximise, Aero Snap, the window menu on a secondary click), the window
/// buttons are <c>HTMINBUTTON</c>, <c>HTMAXBUTTON</c> (which shows Windows 11's snap layouts) and <c>HTCLOSE</c>. Presses
/// on the buttons are not passed to <c>DefWindowProc</c> (which would draw classic buttons); a release on the button the
/// press began on sends the matching <c>WM_SYSCOMMAND</c>. Non-client moves, presses and releases over the drag area and
/// buttons are also reported to the core as pointer events in client coordinates, for hover and pressed looks, with a
/// leave when the pointer leaves the non-client area.
/// </para>
/// </remarks>
internal sealed unsafe partial class Win32Window : IWindowFeatureTarget
{
    private WindowOptions _options;
    private WindowState _state;
    private bool _fullScreen;
    private WINDOWPLACEMENT _beforeFullScreen;
    private nint _ncButtonPressed;
    private bool _trackingNonClientLeave;
    private bool _systemBackdropRefused; // DwmSetWindowAttribute(DWMWA_SYSTEMBACKDROP_TYPE) failed: no Mica or Acrylic.

    /// <inheritdoc />
    public WindowState State => _state;

    /// <inheritdoc />
    public Point Position => ReadPosition();

    private bool CustomTitleBar => _options.TitleBar == TitleBarStyle.Custom;

    private static uint ExtendedStyleFor(in WindowOptions options) =>
        ExtendedStyle | (ShowsBehind(options.Backdrop) ? User32.WS_EX_NOREDIRECTIONBITMAP : 0) |
        (options.AlwaysOnTop ? User32.WS_EX_TOPMOST : 0); // At creation: SetWindowPos(HWND_TOPMOST) on the not-yet-active window was ignored in the test session.

    /// <summary>What the options ask of the window before it is placed; the features go through <see cref="IWindowFeatureTarget"/>.</summary>
    private void ApplyFrameOptions(in WindowOptions options)
    {
        options.ApplyFeatures(this);
        UpdateFrameTheme();
    }

    /// <summary>Shows the window as the options (or a remembered placement) say.</summary>
    private void Show(in WindowOptions options, bool inactive)
    {
        if (_openedHidden)
            return; // Shown later, by Win32Window.Visibility.cs.
        if (_startup is { } startup)
            startup.Show(inactive);
        else
            User32.ShowWindow(_window, inactive ? User32.SW_SHOWNOACTIVATE : User32.SW_SHOWNORMAL);
    }

    // ---- The features, applied only when the options ask (see WindowOptions.ApplyFeatures) ----

    private FramePart? _customFrame;  // A custom title bar's messages.
    private LimitsPart? _limits;      // WM_GETMINMAXINFO, once there are size limits.
    private SurfacePart? _surface;    // A transparent surface, for a backdrop.
    private PlacementPart? _remembered; // A remembered placement.
    private StartupPart? _startup;    // A position, state, level or placement to open with.

    void IWindowFeatureTarget.UseCustomTitleBar()
    {
        _customFrame = new CustomFrame(this);
        // Recalculates the non-client area with WM_NCCALCSIZE.
        User32.SetWindowPos(_window, 0, 0, 0, 0, 0,
            User32.SWP_NOMOVE | User32.SWP_NOSIZE | User32.SWP_NOZORDER | User32.SWP_NOACTIVATE | User32.SWP_FRAMECHANGED);
    }

    /// <summary>Whether the window shows what is behind it: transparent, or a material stated for Windows.</summary>
    private static bool ShowsBehind(in Backdrop backdrop) => backdrop.IsTransparent || backdrop.Windows.Material != WindowsMaterial.None;

    void IWindowFeatureTarget.UseBackdrop(in Backdrop backdrop)
    {
        if (!ShowsBehind(backdrop))
            return; // Something stated for other systems only: solid here.
        _surface = new TransparentSurface(this);
        // Under a custom title bar the frame is extended from the bottom edge only, by more than any window is tall: the
        // whole client area still shows the backdrop, but DWM draws its caption buttons only where the frame reaches in
        // from the top, so the application's are the only ones (with -1 margins both sets are drawn).
        Dwmapi.MARGINS margins = CustomTitleBar
            ? new() { Left = 0, Right = 0, Top = 0, Bottom = short.MaxValue }
            : new() { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        Dwmapi.DwmExtendFrameIntoClientArea(_window, &margins);
        ApplySystemBackdrop(backdrop);
    }

    void IWindowFeatureTarget.UseSizeLimits(Size minimum, Size maximum) => _limits ??= new SizeLimits(this);

    void IWindowFeatureTarget.UsePosition(Point position) => Startup().Position = position;

    void IWindowFeatureTarget.UseAlwaysOnTop()
    {
        // The window was created with WS_EX_TOPMOST (see ExtendedStyleFor).
    }

    void IWindowFeatureTarget.UsePlacementKey(string key)
    {
        _remembered = new RememberedPlacement(this, key);
        Startup().Key = key;
    }

    void IWindowFeatureTarget.UseState(WindowState state) => Startup().State = state;

    private OpeningState Startup() => (OpeningState)(_startup ??= new OpeningState(this));

    private abstract class FramePart
    {
        public abstract bool TryHandle(nint window, uint message, nint wParam, nint lParam, out nint result);
    }

    private sealed class CustomFrame(Win32Window owner) : FramePart
    {
        public override bool TryHandle(nint window, uint message, nint wParam, nint lParam, out nint result) =>
            owner.TryHandleCustomFrame(window, message, wParam, lParam, out result);
    }

    private abstract class LimitsPart
    {
        public abstract void Apply(MINMAXINFO* info);
    }

    private sealed class SizeLimits(Win32Window owner) : LimitsPart
    {
        public override void Apply(MINMAXINFO* info) => owner.ApplySizeLimits(info);
    }

    private abstract class SurfacePart
    {
        public abstract Direct3D.D3D11Renderer CreateRenderer(PixelSize size);
    }

    private sealed class TransparentSurface(Win32Window owner) : SurfacePart
    {
        public override Direct3D.D3D11Renderer CreateRenderer(PixelSize size) => Direct3D.D3D11Renderer.ForTransparentWindow(owner._window, size);
    }

    private abstract class PlacementPart
    {
        public abstract void Save();
    }

    private sealed class RememberedPlacement(Win32Window owner, string key) : PlacementPart
    {
        public override void Save() => owner.SavePlacement(key);
    }

    private abstract class StartupPart
    {
        /// <summary>After the window has been sized and centred.</summary>
        public abstract void AfterPlace();

        public abstract void Show(bool inactive);
    }

    private sealed class OpeningState(Win32Window owner) : StartupPart
    {
        public Point? Position;
        public string? Key;
        public WindowState State;

        public override void AfterPlace()
        {
            if (Position is { } position)
                owner.MoveContentTo(position);
        }

        public override void Show(bool inactive)
        {
            owner.ShowAsAsked(Key, State, inactive);
        }
    }

    private void ShowAsAsked(string? key, WindowState state, bool inactive)
    {
        if (key is not null && ReadSavedPlacement(key, out WINDOWPLACEMENT saved, out bool fullScreen))
        {
            if (saved.ShowCmd == User32.SW_SHOWMINIMIZED || saved.ShowCmd == User32.SW_MINIMIZE)
                saved.ShowCmd = User32.SW_SHOWNORMAL;
            if (inactive && saved.ShowCmd == User32.SW_SHOWNORMAL)
                saved.ShowCmd = User32.SW_SHOWNOACTIVATE;
            saved.Length = (uint)sizeof(WINDOWPLACEMENT);
            User32.SetWindowPlacement(_window, &saved);
            if (fullScreen)
                EnterFullScreen();
            return;
        }

        switch (state)
        {
            case WindowState.Maximized:
                User32.ShowWindow(_window, User32.SW_MAXIMIZE);
                break;
            case WindowState.Minimized:
                User32.ShowWindow(_window, inactive ? User32.SW_SHOWMINNOACTIVE : User32.SW_SHOWMINIMIZED);
                break;
            default:
                User32.ShowWindow(_window, inactive ? User32.SW_SHOWNOACTIVATE : User32.SW_SHOWNORMAL);
                if (state == WindowState.FullScreen)
                    EnterFullScreen();
                break;
        }
    }

    /// <inheritdoc />
    public void SetState(WindowState state)
    {
        if (_closed || _popupOwner is not null || state == ReadState())
            return;
        if (_fullScreen && state != WindowState.FullScreen)
            LeaveFullScreen();
        switch (state)
        {
            case WindowState.Maximized:
                User32.ShowWindow(_window, User32.SW_MAXIMIZE);
                break;
            case WindowState.Minimized:
                User32.ShowWindow(_window, User32.SW_MINIMIZE);
                break;
            case WindowState.FullScreen:
                if (User32.IsIconic(_window) != 0)
                    User32.ShowWindow(_window, User32.SW_RESTORE);
                EnterFullScreen();
                break;
            default:
                if (User32.IsIconic(_window) != 0 || User32.IsZoomed(_window) != 0)
                    User32.ShowWindow(_window, User32.SW_RESTORE);
                break;
        }

        OnStateMayHaveChanged();
    }

    /// <inheritdoc />
    public void SetAlwaysOnTop(bool alwaysOnTop)
    {
        if (!_closed)
        {
            User32.SetWindowPos(_window, alwaysOnTop ? User32.HWND_TOPMOST : User32.HWND_NOTOPMOST, 0, 0, 0, 0,
                User32.SWP_NOMOVE | User32.SWP_NOSIZE | User32.SWP_NOACTIVATE);
        }
    }

    /// <inheritdoc />
    public void SetSizeLimits(Size minimum, Size maximum)
    {
        if (_closed)
            return;
        _options = _options with { MinSize = minimum, MaxSize = maximum };
        _limits ??= new SizeLimits(this);
        // Applying the limits: a SetWindowPos that changes nothing still sends WM_GETMINMAXINFO and clamps.
        RECT rect;
        User32.GetWindowRect(_window, &rect);
        User32.SetWindowPos(_window, 0, 0, 0, rect.Right - rect.Left, rect.Bottom - rect.Top,
            User32.SWP_NOMOVE | User32.SWP_NOZORDER | User32.SWP_NOACTIVATE);
    }

    /// <inheritdoc />
    public void SetContentSize(Size size)
    {
        if (_closed || _popupOwner is not null)
            return;
        if (ReadState() != WindowState.Normal)
            SetState(WindowState.Normal);
        uint dpi = User32.GetDpiForWindow(_window);
        float scale = dpi / 96f;
        RECT frame = new()
        {
            Right = Math.Max(1, (int)MathF.Round(Math.Max(1, size.Width) * scale)),
            Bottom = Math.Max(1, (int)MathF.Round(Math.Max(1, size.Height) * scale)),
        };
        User32.AdjustWindowRectExForDpi(&frame, Style, 0, ExtendedStyleFor(_options), dpi);
        if (CustomTitleBar)
            frame.Top = 0;
        User32.SetWindowPos(_window, 0, 0, 0, frame.Right - frame.Left, frame.Bottom - frame.Top,
            User32.SWP_NOMOVE | User32.SWP_NOZORDER | User32.SWP_NOACTIVATE);
    }

    /// <inheritdoc />
    public void SetPosition(Point position)
    {
        if (!_closed && _popupOwner is null)
            MoveContentTo(position);
    }

    /// <inheritdoc />
    public void SetTitle(string title)
    {
        if (_closed)
            return;
        fixed (char* text = title ?? string.Empty)
            User32.SetWindowTextW(_window, text);
    }

    /// <inheritdoc />
    /// <remarks>A window created solid stays solid; see the remarks on backdrops.</remarks>
    public void SetBackdrop(in Backdrop backdrop)
    {
        if (_closed || _popupOwner is not null || _surface is null || !ShowsBehind(backdrop))
            return;
        _options = _options with { Backdrop = backdrop };
        ApplySystemBackdrop(backdrop);
        _events.OnMaterialSupportChanged(); // The core clears to transparent or to the background colour accordingly.
    }

    private void ApplySystemBackdrop(in Backdrop backdrop)
    {
        uint type = backdrop.Windows.Material switch
        {
            WindowsMaterial.Mica => Dwmapi.DWMSBT_MAINWINDOW,
            WindowsMaterial.MicaAlt => Dwmapi.DWMSBT_TABBEDWINDOW,
            WindowsMaterial.Acrylic => Dwmapi.DWMSBT_TRANSIENTWINDOW,
            _ => Dwmapi.DWMSBT_NONE,
        };
        int result = (_platform.ForcedFallbacks & SystemFallbacks.SystemBackdrop) != 0
            ? Dwmapi.E_INVALIDARG
            : Dwmapi.DwmSetWindowAttribute(_window, Dwmapi.DWMWA_SYSTEMBACKDROP_TYPE, &type, sizeof(uint));
        _systemBackdropRefused = result < 0;
    }

    private byte _appearance; // What the core asked for (SetAppearance): 0 nothing yet, 1 light, 2 dark.

    /// <inheritdoc />
    public void SetAppearance(bool isDark)
    {
        _appearance = isDark ? (byte)2 : (byte)1;
        UpdateFrameTheme();
    }

    /// <summary>
    /// The frame and the backdrop follow the content's theme (<see cref="SetAppearance"/>), or the app mode until the core
    /// has said: dark ones when it is dark.
    /// </summary>
    internal void UpdateFrameTheme()
    {
        if (_window == 0)
            return;
        int dark = (_appearance == 0 ? _platform.Appearance.IsDark : _appearance == 2) ? 1 : 0;
        Dwmapi.DwmSetWindowAttribute(_window, Dwmapi.DWMWA_USE_IMMERSIVE_DARK_MODE, &dark, sizeof(int));
    }

    // ---- Position and state ----

    /// <summary>The primary monitor's work area in device pixels and its scale.</summary>
    private static RECT PrimaryWorkArea(out float scale)
    {
        nint monitor = User32.MonitorFromPoint(default, User32.MONITOR_DEFAULTTOPRIMARY);
        MONITORINFO info = new() { Size = (uint)sizeof(MONITORINFO) };
        User32.GetMonitorInfoW(monitor, &info);
        uint dpiX = 96, dpiY = 96;
        Shcore.GetDpiForMonitor(monitor, Shcore.MDT_EFFECTIVE_DPI, &dpiX, &dpiY);
        scale = (dpiX == 0 ? 96 : dpiX) / 96f;
        return info.Work;
    }

    private Point ReadPosition()
    {
        if (_window == 0)
            return default;
        RECT work = PrimaryWorkArea(out float scale);
        POINT origin = default;
        User32.ClientToScreen(_window, &origin);
        return new Point((origin.X - work.Left) / scale, (origin.Y - work.Top) / scale);
    }

    private void MoveContentTo(Point position)
    {
        RECT work = PrimaryWorkArea(out float scale);
        POINT origin = default;
        User32.ClientToScreen(_window, &origin);
        RECT window;
        User32.GetWindowRect(_window, &window);
        int x = work.Left + (int)MathF.Round(position.X * scale) - (origin.X - window.Left);
        int y = work.Top + (int)MathF.Round(position.Y * scale) - (origin.Y - window.Top);
        User32.SetWindowPos(_window, 0, x, y, 0, 0, User32.SWP_NOSIZE | User32.SWP_NOZORDER | User32.SWP_NOACTIVATE);
    }

    private WindowState ReadState()
    {
        if (_window == 0)
            return _state;
        if (User32.IsIconic(_window) != 0)
            return WindowState.Minimized;
        if (_fullScreen)
            return WindowState.FullScreen;
        return User32.IsZoomed(_window) != 0 ? WindowState.Maximized : WindowState.Normal;
    }

    /// <summary>The state may have changed (a <c>WM_SIZE</c>, a command): reported when it did.</summary>
    private void OnStateMayHaveChanged()
    {
        if (_closed || !_constructed || _popupOwner is not null)
            return;
        WindowState state = ReadState();
        if (state == _state)
            return;
        _state = state;
        _events.OnStateChanged(state);
    }

    private void EnterFullScreen()
    {
        if (_fullScreen)
            return;
        WINDOWPLACEMENT placement = new() { Length = (uint)sizeof(WINDOWPLACEMENT) };
        User32.GetWindowPlacement(_window, &placement);
        _beforeFullScreen = placement;
        _fullScreen = true;
        nint style = User32.GetWindowLongPtrW(_window, User32.GWL_STYLE);
        User32.SetWindowLongPtrW(_window, User32.GWL_STYLE, style & ~(nint)(User32.WS_CAPTION | User32.WS_THICKFRAME));
        MONITORINFO info = new() { Size = (uint)sizeof(MONITORINFO) };
        User32.GetMonitorInfoW(User32.MonitorFromWindow(_window, User32.MONITOR_DEFAULTTONEAREST), &info);
        User32.SetWindowPos(_window, 0, info.Monitor.Left, info.Monitor.Top, info.Monitor.Right - info.Monitor.Left,
            info.Monitor.Bottom - info.Monitor.Top, User32.SWP_NOZORDER | User32.SWP_NOOWNERZORDER | User32.SWP_FRAMECHANGED | User32.SWP_NOACTIVATE);
    }

    private void LeaveFullScreen()
    {
        if (!_fullScreen)
            return;
        _fullScreen = false;
        nint style = User32.GetWindowLongPtrW(_window, User32.GWL_STYLE);
        User32.SetWindowLongPtrW(_window, User32.GWL_STYLE, style | (nint)(User32.WS_CAPTION | User32.WS_THICKFRAME));
        WINDOWPLACEMENT placement = _beforeFullScreen;
        if (placement.ShowCmd == User32.SW_SHOWNORMAL)
            placement.ShowCmd = User32.SW_SHOWNOACTIVATE; // An active window stays active; an inactive one is not activated.
        User32.SetWindowPlacement(_window, &placement);
        User32.SetWindowPos(_window, 0, 0, 0, 0, 0,
            User32.SWP_NOMOVE | User32.SWP_NOSIZE | User32.SWP_NOZORDER | User32.SWP_NOOWNERZORDER | User32.SWP_FRAMECHANGED | User32.SWP_NOACTIVATE);
    }

    // ---- Remembered placement ----

    /// <summary>The key, under <c>HKEY_CURRENT_USER</c>, that holds the placements: <c>Software\&lt;id&gt;\Placements</c>.</summary>
    internal static string PlacementKeyPath => ApplicationIdentity.RegistryKey + "\\Placements";

    private static string PlacementSubKey() => PlacementKeyPath + "\0";

    /// <summary>The value written: the placement, then one byte, 1 when the window was full screen.</summary>
    private static bool ReadSavedPlacement(string key, out WINDOWPLACEMENT placement, out bool fullScreen)
    {
        Span<byte> data = stackalloc byte[sizeof(WINDOWPLACEMENT) + 1];
        int read = Advapi32.TryReadBinary(Advapi32.HKEY_CURRENT_USER, PlacementSubKey(), key + "\0", data);
        if (read != data.Length)
        {
            placement = default;
            fullScreen = false;
            return false;
        }

        fixed (byte* bytes = data)
            placement = *(WINDOWPLACEMENT*)bytes;
        fullScreen = data[^1] != 0;
        return placement.NormalPosition.Right > placement.NormalPosition.Left && placement.NormalPosition.Bottom > placement.NormalPosition.Top;
    }

    /// <summary>Writes the placement under the window's key; called while the window still exists, as it closes.</summary>
    private void SavePlacement(string key)
    {
        if (_window == 0 || _popupOwner is not null)
            return;
        WINDOWPLACEMENT placement = _fullScreen ? _beforeFullScreen : new WINDOWPLACEMENT { Length = (uint)sizeof(WINDOWPLACEMENT) };
        if (!_fullScreen)
            User32.GetWindowPlacement(_window, &placement);
        byte* data = stackalloc byte[sizeof(WINDOWPLACEMENT) + 1];
        *(WINDOWPLACEMENT*)data = placement;
        data[sizeof(WINDOWPLACEMENT)] = _fullScreen ? (byte)1 : (byte)0;
        fixed (char* subKey = PlacementSubKey())
        fixed (char* name = key)
            Advapi32.RegSetKeyValueW(Advapi32.HKEY_CURRENT_USER, subKey, name, Advapi32.REG_BINARY, data, (uint)(sizeof(WINDOWPLACEMENT) + 1));
    }

    // ---- Moving with a press ----

    /// <summary>Posted to the window by <see cref="BeginWindowDrag"/>: start the system's move loop.</summary>
    private const uint MessageBeginWindowDrag = User32.WM_APP + 16;

    /// <inheritdoc />
    /// <remarks>
    /// Only while the primary mouse button is held: touch and pen contacts arrive as <c>WM_POINTER*</c> messages the
    /// window handles itself, so the system's move loop would see no button down. The press's capture is released and
    /// a message posted; when it arrives, if the button is still down, <c>DefWindowProc</c> is given
    /// <c>WM_NCLBUTTONDOWN</c> with <c>HTCAPTION</c>, as for a press on a drag area, which runs the system's move loop
    /// (snapping and dragging a maximised window out included) until the button is released. The call itself
    /// returns at once.
    /// </remarks>
    public bool BeginWindowDrag()
    {
        if (_closed || _popupOwner is not null || (_buttonsDown & (1 << (int)PointerButton.Primary)) == 0)
            return false;
        ReleasePress();
        return User32.PostMessageW(_window, MessageBeginWindowDrag, 0, 0) != 0;
    }

    /// <inheritdoc />
    /// <remarks>
    /// The held mouse buttons end here and the mouse capture is released, so that the capture change that follows is
    /// not reported as a cancel. A finger or a pen holds no state here that needs letting go.
    /// </remarks>
    public void ReleasePress()
    {
        if (_buttonsDown == 0)
            return;
        _buttonsDown = 0;
        Array.Clear(_buttonClickCounts);
        User32.ReleaseCapture();
    }

    private void OnBeginWindowDrag(nint window)
    {
        if (_closed || User32.GetKeyState(User32.VK_LBUTTON) >= 0)
            return; // Released before the message arrived.
        POINT cursor;
        User32.GetCursorPos(&cursor);
        nint point = (nint)(uint)((cursor.X & 0xFFFF) | (cursor.Y << 16));
        User32.DefWindowProcW(window, User32.WM_NCLBUTTONDOWN, User32.HTCAPTION, point);
    }

    // ---- The frame's messages ----

    /// <summary>The frame part of the window procedure; true for messages it handled.</summary>
    private bool TryHandleFrameMessage(nint window, uint message, nint wParam, nint lParam, out nint result)
    {
        result = 0;
        switch (message)
        {
            case MessageBeginWindowDrag:
                OnBeginWindowDrag(window);
                return true;

            case User32.WM_GETMINMAXINFO when _limits is not null:
                _limits.Apply((MINMAXINFO*)lParam);
                return true;

            case User32.WM_MOVE:
                if (_constructed && !_closed && _popupOwner is null)
                    _events.OnMoved();
                return false;

            case User32.WM_SIZE:
                if (_constructed)
                    OnStateMayHaveChanged();
                return false;

            case User32.WM_SETTINGCHANGE:
                UpdateFrameTheme();
                return false;
        }

        return _customFrame is not null && _customFrame.TryHandle(window, message, wParam, lParam, out result);
    }

    /// <summary>A custom title bar's part of the window procedure; true for messages it handled.</summary>
    private bool TryHandleCustomFrame(nint window, uint message, nint wParam, nint lParam, out nint result)
    {
        result = 0;
        switch (message)
        {
            case User32.WM_NCCALCSIZE when wParam != 0 && CustomTitleBar && !_fullScreen:
            {
                NCCALCSIZE_PARAMS* parameters = (NCCALCSIZE_PARAMS*)lParam;
                int top = parameters->Proposed.Top;
                result = User32.DefWindowProcW(window, message, wParam, lParam);
                // The default gave the caption and the top border to the frame; the client area takes them back. A
                // maximised window reaches past the monitor by the frame's thickness, which stays outside.
                parameters->Proposed.Top = User32.IsZoomed(window) != 0 ? top + FrameThickness() : top;
                return true;
            }

            case User32.WM_NCHITTEST when CustomTitleBar && !_fullScreen:
                result = HitTestFrame(window, wParam, lParam);
                return true;

            case User32.WM_NCMOUSEMOVE when CustomTitleBar:
                if (!_trackingNonClientLeave)
                {
                    TRACKMOUSEEVENT track = new() { Size = (uint)sizeof(TRACKMOUSEEVENT), Flags = User32.TME_LEAVE | User32.TME_NONCLIENT, Window = window };
                    _trackingNonClientLeave = User32.TrackMouseEvent(&track) != 0;
                }
                ReportNonClient(PointerEventKind.Move, lParam, PointerButton.None);
                return false;

            case User32.WM_NCMOUSELEAVE when CustomTitleBar:
                _trackingNonClientLeave = false;
                if (!_closed)
                    ReportAtCursor(PointerEventKind.Leave);
                return false;

            case User32.WM_NCLBUTTONDOWN when CustomTitleBar && IsWindowButton(wParam):
                _ncButtonPressed = wParam;
                ReportNonClient(PointerEventKind.Down, lParam, PointerButton.Primary);
                return true; // Not to DefWindowProc, which would draw and track classic buttons.

            case User32.WM_NCLBUTTONUP when CustomTitleBar && _ncButtonPressed != User32.HTNOWHERE:
            {
                nint pressed = _ncButtonPressed;
                _ncButtonPressed = User32.HTNOWHERE;
                ReportNonClient(PointerEventKind.Up, lParam, PointerButton.Primary);
                if (pressed == wParam)
                {
                    nint command = pressed switch
                    {
                        User32.HTMINBUTTON => User32.SC_MINIMIZE,
                        User32.HTMAXBUTTON => User32.IsZoomed(window) != 0 ? User32.SC_RESTORE : User32.SC_MAXIMIZE,
                        _ => User32.SC_CLOSE,
                    };
                    User32.SendMessageW(window, User32.WM_SYSCOMMAND, command, lParam);
                }
                return true;
            }

            case User32.WM_NCLBUTTONDBLCLK when CustomTitleBar && IsWindowButton(wParam):
                return true;
        }

        return false;
    }

    private static bool IsWindowButton(nint hit) => hit is User32.HTMINBUTTON or User32.HTMAXBUTTON or User32.HTCLOSE;

    private int FrameThickness()
    {
        uint dpi = User32.GetDpiForWindow(_window);
        return User32.GetSystemMetricsForDpi(User32.SM_CYSIZEFRAME, dpi) + User32.GetSystemMetricsForDpi(User32.SM_CXPADDEDBORDER, dpi);
    }

    private nint HitTestFrame(nint window, nint wParam, nint lParam)
    {
        nint system = User32.DefWindowProcW(window, User32.WM_NCHITTEST, wParam, lParam);
        if (system != User32.HTCLIENT)
            return system; // The side and bottom borders, and their corners.

        POINT point = new() { X = User32.SignedLow(lParam), Y = User32.SignedHigh(lParam) };
        User32.ScreenToClient(window, &point);
        if (User32.IsZoomed(window) == 0 && point.Y < FrameThickness())
            return User32.HTTOP;

        FrameHit hit = _events.HitTestFrame(new Point(point.X / _scale, point.Y / _scale));
        return hit switch
        {
            FrameHit.Caption => User32.HTCAPTION,
            FrameHit.MinimizeButton => User32.HTMINBUTTON,
            FrameHit.MaximizeButton => User32.HTMAXBUTTON,
            FrameHit.CloseButton => User32.HTCLOSE,
            _ => User32.HTCLIENT,
        };
    }

    /// <summary>A non-client mouse message over the content (the drag area, a window button), reported in client coordinates.</summary>
    private void ReportNonClient(PointerEventKind kind, nint lParam, PointerButton button)
    {
        if (_closed)
            return;
        POINT point = new() { X = User32.SignedLow(lParam), Y = User32.SignedHigh(lParam) };
        User32.ScreenToClient(_window, &point);
        PointerEvent pointerEvent = new(kind, new Point(point.X / _scale, point.Y / _scale), button)
        {
            ClickCount = kind is PointerEventKind.Down or PointerEventKind.Up ? 1 : 0,
            Modifiers = Win32Keys.Modifiers(),
        };
        _events.OnPointer(in pointerEvent);
    }

    private void ApplySizeLimits(MINMAXINFO* info)
    {
        uint dpi = User32.GetDpiForWindow(_window);
        float scale = dpi / 96f;
        if (_options.MinSize.Width > 0 || _options.MinSize.Height > 0)
        {
            SIZE minimum = WindowSizeFor(_options.MinSize, scale, dpi);
            if (_options.MinSize.Width > 0)
                info->MinTrackSize.X = minimum.Width;
            if (_options.MinSize.Height > 0)
                info->MinTrackSize.Y = minimum.Height;
        }

        if (_options.MaxSize.Width > 0 || _options.MaxSize.Height > 0)
        {
            SIZE maximum = WindowSizeFor(_options.MaxSize, scale, dpi);
            if (_options.MaxSize.Width > 0)
                info->MaxTrackSize.X = maximum.Width;
            if (_options.MaxSize.Height > 0)
                info->MaxTrackSize.Y = maximum.Height;
        }
    }

    private readonly struct SIZE(int width, int height)
    {
        public readonly int Width = width;
        public readonly int Height = height;
    }

    private SIZE WindowSizeFor(Size content, float scale, uint dpi)
    {
        RECT frame = new()
        {
            Right = (int)MathF.Round(Math.Max(1, content.Width) * scale),
            Bottom = (int)MathF.Round(Math.Max(1, content.Height) * scale),
        };
        User32.AdjustWindowRectExForDpi(&frame, Style, 0, ExtendedStyleFor(_options), dpi);
        if (CustomTitleBar)
            frame.Top = 0;
        return new SIZE(frame.Right - frame.Left, frame.Bottom - frame.Top);
    }
}
