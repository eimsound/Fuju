using Fuju.Graphics;
using Fuju.Linux.Platform;
using Fuju.Linux.Wayland.Protocols;
using Fuju.Platform;

namespace Fuju.Linux.Wayland;

/// <summary>Sizes, states, the title, custom title bars, backdrops and remembered placements of a Wayland window.</summary>
/// <remarks>
/// <para>
/// <b>What xdg-shell cannot do.</b> A Wayland client can neither place its windows nor learn where they are, and cannot
/// keep one above others: <see cref="IPlatformWindow.Position"/> is always the origin, <see cref="SetPosition"/>,
/// <see cref="WindowOptions.Position"/>, <see cref="SetAlwaysOnTop"/> and <see cref="WindowOptions.AlwaysOnTop"/> do
/// nothing, and <see cref="IWindowEvents.OnMoved"/> is never called. Minimising is a request
/// (<c>xdg_toplevel.set_minimized</c>) that the compositor may ignore (sway does), and the protocol has no event for it
/// nor a request to undo it: a minimised window still reports its previous state, and <see cref="SetState"/> cannot
/// restore it.
/// </para>
/// <para>
/// <b>State.</b> Maximised and full screen come from the toplevel's configure states and are reported through
/// <see cref="IWindowEvents.OnStateChanged"/> when the compositor applies them; <see cref="SetState"/> sends
/// <c>set_maximized</c>, <c>unset_maximized</c>, <c>set_fullscreen</c> (on the output the compositor chooses) and
/// <c>unset_fullscreen</c>. An initial state is asked for before the window's first commit.
/// </para>
/// <para>
/// <b>Sizes.</b> Size limits are <c>set_min_size</c> and <c>set_max_size</c>, in window-geometry units (the content plus
/// the platform's own title bar where it draws one), and the window keeps its configured size within them.
/// <see cref="SetContentSize"/> resizes the surface and commits the new window geometry with the next frame, which a
/// floating window's compositor follows; a maximised or full-screen window is restored first.
/// </para>
/// <para>
/// <b>Custom title bar.</b> The window asks <c>xdg-decoration</c> for client-side decorations (so the compositor draws
/// none) and gets the platform's frame without its title bar: an invisible margin whose edges resize the window. A
/// primary press on the drag area (<see cref="FrameHit.Caption"/>) starts an interactive move with the press's serial
/// (<c>xdg_toplevel.move</c>) and is not reported to the core; a double click toggles maximisation; a secondary press
/// opens the compositor's window menu. Presses and releases on the window buttons are reported to the core (for their
/// pressed look), and a release on the button the press began on minimises, maximises (or restores) or asks to close.
/// A compositor that insists on server-side decorations (it may) draws its title bar above the application's.
/// </para>
/// <para>
/// <b>Backdrops.</b> <see cref="Backdrop.Transparent"/>, and <see cref="LinuxBackdrop.Blur"/>, give a transparent
/// surface (premultiplied alpha, where the GPU's surface offers it; one that offers only opaque composition stays
/// opaque), on which the core's transparent clear shows what is behind the window. On it the compositor's blur
/// (<c>ext-background-effect-v1</c>, <c>WaylandWindow.Material.cs</c>) is asked for when the core sets a material;
/// where the compositor does not blur, <see cref="LinuxWindow.GetMaterialSupport"/> says so and the core paints the
/// solid background.
/// </para>
/// <para>
/// <b>Remembered placement</b> (see <see cref="PlacementStore"/>): the normal size and the state (normal, maximised or
/// full screen), written when the window closes. The position is not remembered, since the compositor places windows.
/// </para>
/// </remarks>
internal sealed unsafe partial class WaylandWindow : IWindowFeatureTarget
{
    private FramePart? _customFrame;     // A custom title bar's pointer handling.
    private SurfacePart? _transparent;   // A transparent surface, for a backdrop.
    private LimitsPart? _limits;         // Size limits.
    private PlacementPart? _remembered;  // A remembered placement.
    private int _normalWidth;
    private int _normalHeight;
    private bool _stateRestored;         // A remembered state was asked for; it wins over the options' state.
    private bool _wantsNormal;           // Normal was asked for and has not been configured yet.
    private bool _askedNormalAgain;
    private WindowState _openingState;   // The state asked for before the window was mapped, until it is.
    private StatePart? _stateRequests;   // Follows the compositor's answers to state requests; created by the first.

    // ---- IPlatformWindow ----

    /// <inheritdoc />
    /// <remarks>Sends the request; the change is reported once the compositor's configure applies it. See the remarks of this part.</remarks>
    public void SetState(WindowState state)
    {
        if (IsClosed || _toplevel == 0)
            return;
        RequestState(state);
        _display.Flush();
    }

    /// <inheritdoc />
    /// <remarks>Not possible on Wayland: xdg-shell has no request for it. Does nothing.</remarks>
    public void SetAlwaysOnTop(bool alwaysOnTop)
    {
    }

    /// <inheritdoc />
    public void SetSizeLimits(Size minimum, Size maximum)
    {
        if (IsClosed || _toplevel == 0)
            return;
        (_limits ??= new SizeLimits(this)).Set(minimum, maximum);
    }

    /// <inheritdoc />
    public void SetContentSize(Size size)
    {
        if (IsClosed || _toplevel == 0)
            return;
        if (State != WindowState.Normal)
            RequestState(WindowState.Normal);
        _width = Math.Max(1, (int)MathF.Round(size.Width));
        _height = Math.Max(1, (int)MathF.Round(size.Height));
        _limits?.Clamp(ref _width, ref _height);
        _normalWidth = _width;
        _normalHeight = _height;
        ApplyOwnSize();
    }

    /// <inheritdoc />
    /// <remarks>Not possible on Wayland: a client cannot place its windows. Does nothing.</remarks>
    public void SetPosition(Point position)
    {
    }

    /// <inheritdoc />
    /// <remarks>
    /// While a pointer button or a finger pressed on the window is held, <c>xdg_toplevel.move</c> with the press's serial,
    /// and the press is let go of as <see cref="ReleasePress"/> lets go of it.
    /// </remarks>
    public bool BeginWindowDrag()
    {
        if (IsClosed || _toplevel == 0)
            return false;
        WaylandSeat? seat = _display.Seat;
        if (seat is null || PressSerial == 0 || !seat.IsPressing(this))
            return false;
        XdgToplevel.Move(_toplevel, seat.Proxy, PressSerial);
        _display.Flush();
        ReleasePress();
        return true;
    }

    /// <inheritdoc />
    /// <remarks>The seat forgets the buttons and fingers down on the window: the compositor sends no release for a press it took.</remarks>
    public void ReleasePress()
    {
        if (!IsClosed)
            _display.Seat?.ConsumePress(this);
    }

    /// <inheritdoc />
    public void SetTitle(string title)
    {
        if (IsClosed)
            return;
        _title = title ?? ""; // Kept while hidden: the toplevel is created again with it.
        if (_toplevel == 0)
            return;
        fixed (byte* utf8 = WaylandCursor.Utf8Z(_title))
            XdgToplevel.SetTitle(_toplevel, utf8);
        if (_frame is { } frame && !string.Equals(frame.Title, _title, StringComparison.Ordinal))
        {
            frame.Title = _title;
            if (_configured && frame.Visible && frame.TitleBarHeight > 0 && _surface != 0)
            {
                frame.Refresh(_surface);
                return;
            }
        }
        _display.Flush();
    }

    /// <inheritdoc />
    /// <remarks>
    /// The platform's own frame (<see cref="ClientDecorations"/>) takes its dark or light shade; a compositor's
    /// server-side decorations have no protocol for it and follow the desktop.
    /// </remarks>
    public void SetAppearance(bool isDark)
    {
        _dark = isDark;
        if (IsClosed || _frame is not { } frame || frame.Dark == isDark)
            return;
        frame.Dark = isDark;
        frame.Refresh(_surface);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Changes the surface between opaque and transparent composition (see the remarks of this part).
    /// </remarks>
    public void SetBackdrop(in Backdrop backdrop)
    {
        if (IsClosed || WindowRenderer is null)
            return;
        bool transparent = backdrop.IsTransparent || backdrop.Linux == LinuxBackdrop.Blur;
        if (transparent)
        {
            _transparent ??= new TransparentSurface();
            Materials ??= new BlurRegions(this);
        }

        WindowRenderer.SetTransparent(transparent);
        RequestFrame();
    }

    // ---- The features, applied only when the options ask (see WindowOptions.ApplyFeatures) ----

    void IWindowFeatureTarget.UseCustomTitleBar()
    {
        _customFrame = new CustomFrame(this);
        _wantsClientDecorations = true;
    }

    void IWindowFeatureTarget.UseBackdrop(in Backdrop backdrop)
    {
        if (backdrop.IsTransparent || backdrop.Linux == LinuxBackdrop.Blur)
        {
            _transparent = new TransparentSurface();
            Materials = new BlurRegions(this);
        }
    }

    void IWindowFeatureTarget.UseSizeLimits(Size minimum, Size maximum) => (_limits ??= new SizeLimits(this)).Set(minimum, maximum);

    void IWindowFeatureTarget.UsePlacementKey(string key)
    {
        _remembered = new RememberedPlacement(this, key);
        if (!PlacementStore.TryRead(Platform, key, out SavedPlacement saved))
            return;
        _width = Math.Max(1, saved.Width);
        _height = Math.Max(1, saved.Height);
        _limits?.Clamp(ref _width, ref _height);
        if (saved.State is WindowState.Maximized or WindowState.FullScreen)
        {
            RequestState(saved.State);
            _openingState = saved.State;
        }
        _stateRestored = true; // A window remembered normal or minimised opens normally, whatever the options say.
    }

    void IWindowFeatureTarget.UseState(WindowState state)
    {
        if (_stateRestored)
            return;
        RequestState(state);
        _openingState = state;
    }

    /// <summary>
    /// After the first present: some compositors (sway) ignore states asked for before the window is mapped; asks
    /// again for one that the compositor has not applied.
    /// </summary>
    private void ReapplyOpeningState()
    {
        WindowState state = _openingState;
        _openingState = WindowState.Normal;
        if (state != State && state != WindowState.Minimized)
        {
            RequestState(state);
            _display.Flush();
        }
    }

    /// <summary>Sends the requests that ask for a state.</summary>
    private void RequestState(WindowState state)
    {
        _stateRequests ??= new StateRequests(this);
        WindowState now = State;
        _wantsNormal = false;
        _askedNormalAgain = false;
        switch (state)
        {
            case WindowState.Normal:
                // A window made full screen from maximised goes back to maximised: undo both.
                // weston restores a window made full screen from maximised to maximised, whatever else was asked:
                // OnConfigure then asks again (see FollowNormalRequest).
                XdgToplevel.UnsetMaximized(_toplevel);
                if (now == WindowState.FullScreen || _pendingFullscreen)
                    XdgToplevel.UnsetFullscreen(_toplevel);
                _wantsNormal = true;
                return;
            case WindowState.Maximized:
                if (now == WindowState.FullScreen)
                    XdgToplevel.UnsetFullscreen(_toplevel);
                XdgToplevel.SetMaximized(_toplevel);
                break;
            case WindowState.FullScreen:
                XdgToplevel.SetFullscreen(_toplevel, 0);
                break;
            case WindowState.Minimized:
                XdgToplevel.SetMinimized(_toplevel);
                break;
        }
    }

    /// <summary>After a configure while the window should become normal: asks again for what the compositor left.</summary>
    private void FollowNormalRequest(WindowState configured)
    {
        if (configured == WindowState.Normal)
        {
            _wantsNormal = false;
        }
        else if (configured == WindowState.Maximized && !_askedNormalAgain)
        {
            _askedNormalAgain = true;
            XdgToplevel.UnsetMaximized(_toplevel);
            _display.Flush();
        }
    }

    private abstract class StatePart
    {
        public abstract void AfterPresent();

        public abstract void AfterConfigure(WindowState configured);
    }

    private sealed class StateRequests(WaylandWindow window) : StatePart
    {
        public override void AfterPresent()
        {
            if (window._openingState != WindowState.Normal)
                window.ReapplyOpeningState();
        }

        public override void AfterConfigure(WindowState configured)
        {
            if (window._wantsNormal)
                window.FollowNormalRequest(configured);
        }
    }

    /// <summary>Applies a size the window chose itself: the surface, the frame and the geometry, reported to the core.</summary>
    private void ApplyOwnSize()
    {
        PixelSize pixels = ComputePixelSize();
        ApplySurfaceScale();
        if (_frame is not null)
            _frame.Update(_xdgSurface, _width, _height, CursorScale);
        else
            XdgSurface.SetWindowGeometry(_xdgSurface, 0, 0, _width, _height);
        if (!UpdateGeometry(new Size(_width, _height), CurrentScale, pixels))
        {
            WlSurface.Commit(_surface);
            _display.Flush();
        }
    }

    private abstract class FramePart
    {
        /// <summary>A pointer event over the content; true if the title bar took it (it is not reported to the core).</summary>
        public abstract bool Intercept(PointerEventKind kind, Point position, PointerButton button, int clickCount);
    }

    private sealed class CustomFrame(WaylandWindow window) : FramePart
    {
        private FrameHit _pressed;

        public override bool Intercept(PointerEventKind kind, Point position, PointerButton button, int clickCount) =>
            window.InterceptTitleBar(kind, position, button, clickCount, ref _pressed);
    }

    private bool InterceptTitleBar(PointerEventKind kind, Point position, PointerButton button, int clickCount, ref FrameHit pressed)
    {
        WaylandSeat? seat = _display.Seat;
        if (seat is null || _toplevel == 0)
            return false;
        if (kind == PointerEventKind.Down)
        {
            FrameHit hit = HitTestFrame(position);
            if (hit == FrameHit.Caption)
            {
                RequestPopupsClose(); // The press is the system's: the core does not see it.
                if (button == PointerButton.Primary)
                {
                    if (clickCount == 2)
                        RequestState(State == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
                    else
                        XdgToplevel.Move(_toplevel, seat.Proxy, seat.LastInputSerial);
                }
                else if (button == PointerButton.Secondary)
                {
                    int title = _frame?.TitleBarHeight ?? 0;
                    XdgToplevel.ShowWindowMenu(_toplevel, seat.Proxy, seat.LastInputSerial, (int)position.X, (int)position.Y + title);
                }
                _display.Flush();
                return true;
            }
            pressed = button == PointerButton.Primary && hit is FrameHit.MinimizeButton or FrameHit.MaximizeButton or FrameHit.CloseButton ? hit : FrameHit.Client;
            return false;
        }
        if (kind == PointerEventKind.Up && button == PointerButton.Primary && pressed != FrameHit.Client)
        {
            FrameHit was = pressed;
            pressed = FrameHit.Client;
            if (HitTestFrame(position) == was)
            {
                // After the core has seen the release, so that the button looks released first.
                ReportPointer(new PointerEvent(kind, position, button) { ClickCount = clickCount, Modifiers = seat.Modifiers });
                ActOnButton(was);
                return true;
            }
        }
        return false;
    }

    private void ActOnButton(FrameHit button)
    {
        if (IsClosed)
            return;
        switch (button)
        {
            case FrameHit.MinimizeButton:
                RequestState(WindowState.Minimized);
                break;
            case FrameHit.MaximizeButton:
                RequestState(State == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
                break;
            case FrameHit.CloseButton:
                RequestClose();
                return;
        }
        _display.Flush();
    }

    private abstract class SurfacePart
    {
    }

    private sealed class TransparentSurface : SurfacePart
    {
    }

    private abstract class LimitsPart
    {
        public abstract void Set(Size minimum, Size maximum);

        public abstract void Clamp(ref int width, ref int height);

        /// <summary>Sends the limits again, in window-geometry units, after the platform's title bar came or went.</summary>
        public abstract void Resend();
    }

    private sealed class SizeLimits(WaylandWindow window) : LimitsPart
    {
        private int _minWidth, _minHeight, _maxWidth, _maxHeight;

        public override void Set(Size minimum, Size maximum)
        {
            _minWidth = Math.Max(0, (int)MathF.Ceiling(minimum.Width));
            _minHeight = Math.Max(0, (int)MathF.Ceiling(minimum.Height));
            _maxWidth = Math.Max(0, (int)MathF.Floor(maximum.Width));
            _maxHeight = Math.Max(0, (int)MathF.Floor(maximum.Height));
            if (_maxWidth > 0)
                _maxWidth = Math.Max(_maxWidth, _minWidth);
            if (_maxHeight > 0)
                _maxHeight = Math.Max(_maxHeight, _minHeight);
            window.ApplySizeLimits(_minWidth, _minHeight, _maxWidth, _maxHeight);
        }

        public override void Resend() => window.SendSizeLimits(_minWidth, _minHeight, _maxWidth, _maxHeight);

        public override void Clamp(ref int width, ref int height)
        {
            if (_maxWidth > 0)
                width = Math.Min(width, _maxWidth);
            if (_maxHeight > 0)
                height = Math.Min(height, _maxHeight);
            width = Math.Max(width, Math.Max(1, _minWidth));
            height = Math.Max(height, Math.Max(1, _minHeight));
        }
    }

    private void SendSizeLimits(int minWidth, int minHeight, int maxWidth, int maxHeight)
    {
        // Window-geometry units: our title bar, when shown, is part of the window.
        int title = _frame?.TitleBarHeight ?? 0;
        XdgToplevel.SetMinSize(_toplevel, minWidth, minHeight > 0 ? minHeight + title : 0);
        XdgToplevel.SetMaxSize(_toplevel, maxWidth, maxHeight > 0 ? maxHeight + title : 0);
    }

    private void ApplySizeLimits(int minWidth, int minHeight, int maxWidth, int maxHeight)
    {
        SendSizeLimits(minWidth, minHeight, maxWidth, maxHeight);
        if (!_configured)
            return; // The initial commit carries them; the first configure is clamped.
        int width = _width, height = _height;
        _limits!.Clamp(ref _width, ref _height);
        if ((width != _width || height != _height) && State == WindowState.Normal)
        {
            _normalWidth = _width;
            _normalHeight = _height;
            ApplyOwnSize();
        }
        else
        {
            WlSurface.Commit(_surface);
            _display.Flush();
        }
    }

    private abstract class PlacementPart
    {
        public abstract void Save();
    }

    private sealed class RememberedPlacement(WaylandWindow window, string key) : PlacementPart
    {
        public override void Save() => window.SavePlacement(key);
    }

    private void SavePlacement(string key)
    {
        WindowState state = State;
        SavedPlacement saved = new()
        {
            Width = _normalWidth > 0 ? _normalWidth : _width,
            Height = _normalHeight > 0 ? _normalHeight : _height,
            State = state == WindowState.Minimized ? WindowState.Normal : state,
        };
        PlacementStore.Write(Platform, key, saved);
    }
}
