using System.Runtime.InteropServices;
using Fuju.Platform;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>Popups: a <see cref="Win32Window"/> that is a popup of another, and a window's own popups.</summary>
/// <remarks>
/// <para>
/// <b>The window.</b> A popup is an owned <c>WS_POPUP</c> window of its owner (so it stays above it, goes with it to
/// other virtual desktops and is destroyed with it) with <c>WS_EX_NOACTIVATE</c> and <c>WS_EX_TOOLWINDOW</c>: it never
/// becomes the active window, has no task bar button, and answers <c>WM_MOUSEACTIVATE</c> with <c>MA_NOACTIVATE</c>, so
/// that pressing it leaves the owner active and focused, with its active title bar. Unless the request is opaque it has
/// <c>WS_EX_NOREDIRECTIONBITMAP</c> and a transparent surface (<see cref="D3D11Renderer.ForTransparentWindow"/>). It is
/// shown, with <c>SW_SHOWNA</c>, once its first frame has been presented.
/// </para>
/// <para>
/// <b>Placement</b> follows <see cref="PopupPositioner"/> in device pixels of the virtual screen: the anchor is the
/// request's rectangle at the owner's scale from the owner's client origin; the work area and scale are those of the
/// monitor that contains the anchor's centre (or the nearest one), so a popup that opens on another monitor than its
/// owner's has that monitor's size and DPI. A change of DPI (<c>WM_DPICHANGED</c>) places the popup again from the
/// request instead of applying the rectangle Windows suggests.
/// </para>
/// <para>
/// <b>Input.</b> The popup has its own mouse, touch and pen messages; it never has the keyboard, so its text-input state
/// is moved into the owner's client coordinates and applied by the owner while it is active, and the owner's own state
/// is applied again when it stops being active or the popup closes.
/// </para>
/// <para>
/// <b>Dismissal.</b> The owner asks its popups to close (<see cref="IWindowEvents.OnCloseRequested"/>) when a press
/// reaches its non-client area (<c>WM_NCLBUTTONDOWN</c> and the other buttons: the title bar, the frame), when it starts
/// being moved or resized (<c>WM_ENTERSIZEMOVE</c>), and when it is minimised. Its loss of focus reaches the core
/// through <see cref="IWindowEvents.OnFocusChanged"/>, which dismisses. When the owner closes it closes its popups
/// first, the last opened first.
/// </para>
/// </remarks>
internal sealed unsafe partial class Win32Window : IPlatformPopup
{
    private readonly Win32Window? _popupOwner;
    private readonly PopupRole? _popupRole; // What only a popup does; reached through it, so that windows without popups do not keep it.
    private List<Win32Window>? _popups;
    private PopupRequest _popupRequest;
    private PopupPlacement _placement;
    private bool _popupShown;

    // Text-input state: what this window's own content asked for, and which popup's state applies instead.
    private TextInputState _ownTextInput;
    private Win32Window? _textInputPopup;

    /// <summary>Creates a popup of <paramref name="owner"/>; see the remarks of this part.</summary>
    internal Win32Window(Win32Window owner, in PopupRequest request, IWindowEvents events)
    {
        _platform = owner._platform;
        _events = events;
        _inputMethod = owner._inputMethod;
        _popupOwner = owner;
        _popupRequest = request;
        _self = GCHandle.Alloc(this);
        WindowClass.EnsureRegistered();

        Resolve(request, out RECT surface, out _placement);
        uint exStyle = User32.WS_EX_NOACTIVATE | User32.WS_EX_TOOLWINDOW | (request.Opaque ? 0 : User32.WS_EX_NOREDIRECTIONBITMAP);
        fixed (char* className = WindowClass.Name)
        {
            _window = User32.CreateWindowExW(exStyle, className, null, User32.WS_POPUP,
                surface.Left, surface.Top, surface.Right - surface.Left, surface.Bottom - surface.Top,
                owner._window, 0, Kernel32.GetModuleHandleW(null), (void*)GCHandle.ToIntPtr(_self));
        }
        if (_window == 0)
        {
            int error = Marshal.GetLastPInvokeError();
            _self.Free();
            throw new InvalidOperationException("CreateWindowExW failed for a popup with error " + error.ToString() + ".");
        }

        try
        {
            ReadGeometry(out _size, out _scale, out _pixelSize);
            _renderer = request.Opaque ? D3D11Renderer.ForWindow(_window, _pixelSize) : D3D11Renderer.ForTransparentWindow(_window, _pixelSize, topmost: true);
            _renderer.ContentsLost = OnRendererReset;
        }
        catch
        {
            User32.DestroyWindow(_window);
            _window = 0;
            _self.Free();
            throw;
        }

        _inputMethod.SetEnabled(_window, false);
        (owner._popups ??= []).Add(this);
        _popupRole = new OpenedPopup(this);
        _constructed = true;
    }

    /// <summary>Whether this window is a popup of another.</summary>
    internal bool IsPopup => _popupOwner is not null;

    /// <summary>Whether the popup has been shown (after its first frame), for tests.</summary>
    internal bool PopupShown => _popupShown;

    /// <inheritdoc />
    public PopupPlacement Placement => _placement;

    /// <inheritdoc />
    /// <remarks>
    /// The popup is created hidden and shown, without activation, after its first frame; see the remarks of
    /// <see cref="Win32Window"/>'s popup part.
    /// </remarks>
    public IPlatformPopup? CreatePopup(in PopupRequest request, IWindowEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (_closed)
            return null;
        Win32Window popup = new(this, request, events);
        _platform.AddWindow(popup);
        return popup;
    }

    /// <inheritdoc />
    public void Place(in PopupRequest request)
    {
        if (_closed || _popupOwner is null)
            return;
        _popupRequest = request;
        Resolve(request, out RECT surface, out _placement);
        User32.SetWindowPos(_window, 0, surface.Left, surface.Top, surface.Right - surface.Left, surface.Bottom - surface.Top,
            User32.SWP_NOZORDER | User32.SWP_NOACTIVATE);
        OnGeometryChanged();
    }

    /// <summary>Where the request puts the popup: the surface in screen pixels, and the content relative to the owner.</summary>
    private void Resolve(in PopupRequest request, out RECT surface, out PopupPlacement placement)
    {
        Win32Window owner = _popupOwner!;
        POINT origin = default;
        User32.ClientToScreen(owner._window, &origin);
        float ownerScale = owner._scale;
        Rect anchor = new(origin.X + request.Anchor.X * ownerScale, origin.Y + request.Anchor.Y * ownerScale,
            request.Anchor.Width * ownerScale, request.Anchor.Height * ownerScale);

        POINT centre = new() { X = (int)(anchor.X + anchor.Width / 2), Y = (int)(anchor.Y + anchor.Height / 2) };
        nint monitor = User32.MonitorFromPoint(centre, User32.MONITOR_DEFAULTTONEAREST);
        MONITORINFO info = new() { Size = (uint)sizeof(MONITORINFO) };
        User32.GetMonitorInfoW(monitor, &info);
        uint dpiX = 96, dpiY = 96;
        if (Shcore.GetDpiForMonitor(monitor, Shcore.MDT_EFFECTIVE_DPI, &dpiX, &dpiY) < 0 || dpiX == 0)
            dpiX = 96;
        float scale = dpiX / 96f;
        Rect work = new(info.Work.Left, info.Work.Top, info.Work.Right - info.Work.Left, info.Work.Bottom - info.Work.Top);

        PopupPlacement placed = PopupPositioner.Place(request, anchor, work, scale);
        int margin = (int)MathF.Round(Math.Max(0, request.Margin) * scale);
        surface = new RECT
        {
            Left = (int)placed.Bounds.X - margin,
            Top = (int)placed.Bounds.Y - margin,
            Right = (int)(placed.Bounds.X + placed.Bounds.Width) + margin,
            Bottom = (int)(placed.Bounds.Y + placed.Bounds.Height) + margin,
        };
        placement = new PopupPlacement(
            new Rect((placed.Bounds.X - origin.X) / ownerScale, (placed.Bounds.Y - origin.Y) / ownerScale,
                placed.Bounds.Width / ownerScale, placed.Bounds.Height / ownerScale),
            placed.Side);
    }

    /// <summary>After a frame: a popup appears once it has something to show.</summary>
    private void ShowPopupAfterFirstFrame()
    {
        if (_popupShown || _closed || _popupOwner is null)
            return;
        _popupShown = true;
        User32.ShowWindow(_window, User32.SW_SHOWNA);
    }

    /// <summary>The popup part of the window procedure; true for messages it handled.</summary>
    private bool TryHandlePopupMessage(uint message, nint wParam, nint lParam, out nint result)
    {
        result = 0;
        switch (message)
        {
            case User32.WM_MOUSEACTIVATE when _popupOwner is not null:
                result = User32.MA_NOACTIVATE;
                return true;

            case User32.WM_DPICHANGED when _popupOwner is not null:
                _popupRole!.Replace(); // From the request, not from the rectangle Windows suggests.
                return true;

            case User32.WM_NCLBUTTONDOWN or User32.WM_NCRBUTTONDOWN or User32.WM_NCMBUTTONDOWN:
            case User32.WM_ENTERSIZEMOVE:
                RequestPopupsClose();
                return false;

            case User32.WM_SIZE when wParam == User32.SIZE_MINIMIZED:
                RequestPopupsClose();
                return false;

            case User32.WM_SETTINGCHANGE when _materialPart is not null:
                _events.OnMaterialSupportChanged(); // Transparency effects may have been turned off or on.
                return false;
        }

        return false;
    }

    /// <summary>Asks every popup of this window to close, as the system dismissing them.</summary>
    private void RequestPopupsClose()
    {
        if (_popups is not { Count: > 0 } popups)
            return;
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            if (i < popups.Count && !popups[i]._closed)
                popups[i]._events.OnCloseRequested();
        }
    }

    /// <summary>Closes this window's popups, the last opened first; before the window itself goes.</summary>
    private void ClosePopups()
    {
        if (_popups is not { Count: > 0 } popups)
            return;
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            if (i < popups.Count)
                popups[i].Close();
        }
    }

    /// <summary>A popup has closed: it leaves its owner's list, and its text-input state stops applying.</summary>
    private void DetachFromOwner()
    {
        if (_popupOwner is not { } owner)
            return;
        _materialPart?.Release();
        _materialPart = null;
        owner._popups?.Remove(this);
        if (owner._textInputPopup == this)
        {
            owner._textInputPopup = null;
            owner.ApplyTextInput(owner._ownTextInput);
        }
    }

    /// <summary>
    /// A text-input state from this window's content. A popup passes it to its owner, moved into the owner's
    /// coordinates; a window applies its own unless one of its popups' applies.
    /// </summary>
    private bool RouteTextInput(in TextInputState state)
    {
        if (_popupRole is { } role)
        {
            role.ForwardTextInput(state);
            return true;
        }

        _ownTextInput = state;
        return _textInputPopup is not null; // A popup's state applies until it stops.
    }

    private void OnPopupTextInput(Win32Window popup, in TextInputState state)
    {
        if (_closed)
            return;
        if (state.IsActive)
        {
            POINT origin = default;
            User32.ClientToScreen(popup._window, &origin);
            POINT ownerOrigin = default;
            User32.ClientToScreen(_window, &ownerOrigin);
            Rect caret = state.CaretBounds;
            float k = popup._scale / _scale;
            Rect moved = new((origin.X - ownerOrigin.X) / _scale + caret.X * k, (origin.Y - ownerOrigin.Y) / _scale + caret.Y * k,
                caret.Width * k, caret.Height * k);
            _textInputPopup = popup;
            ApplyTextInput(state with { CaretBounds = moved });
        }
        else if (_textInputPopup == popup)
        {
            _textInputPopup = null;
            ApplyTextInput(_ownTextInput);
        }
    }

    /// <summary>
    /// What only a popup does, called from code every window runs. The calls go through this abstract type, whose one
    /// implementation only a popup creates, so that Native AOT drops the popup code from applications without popups.
    /// </summary>
    private abstract class PopupRole
    {
        public abstract void AfterFirstFrame();

        public abstract void Detach();

        public abstract void Replace();

        public abstract void ForwardTextInput(in TextInputState state);

        /// <summary>A popup's material support (reached only through here, so that windows without popups keep none of it).</summary>
        public abstract MaterialSupport MaterialSupport(WindowsMaterial material);
    }

    private sealed class OpenedPopup(Win32Window popup) : PopupRole
    {
        public override void AfterFirstFrame() => popup.ShowPopupAfterFirstFrame();

        public override void Detach() => popup.DetachFromOwner();

        public override void Replace()
        {
            popup.Place(popup._popupRequest);
            if (popup._materialPart is { } material)
                material.Apply(material.Request); // In device pixels of the new scale.
        }

        public override void ForwardTextInput(in TextInputState state) => popup._popupOwner!.OnPopupTextInput(popup, state);

        public override MaterialSupport MaterialSupport(WindowsMaterial material) => popup.PopupMaterialSupport(material);
    }
}
