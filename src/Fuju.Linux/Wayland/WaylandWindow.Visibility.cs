using Fuju.Linux.Platform;
using Fuju.Linux.Wayland.Interop;
using Fuju.Linux.Wayland.Protocols;
using Fuju.Platform;

namespace Fuju.Linux.Wayland;

/// <summary>Hiding a Wayland window, showing it again and activating it.</summary>
/// <remarks>
/// <para>
/// <b>Hiding</b> unmaps the toplevel: a null buffer is attached and committed, and the <c>xdg_toplevel</c> and
/// <c>xdg_surface</c> are destroyed, keeping the <c>wl_surface</c>. The compositor takes the window off the screen and
/// out of its task bar and window switcher. The renderer lets go of its swap chain, and frames
/// wait. The window keeps its size here; a compositor decides where a window goes, so the position is the compositor's
/// again when it shows.
/// </para>
/// <para>
/// <b>Showing</b> creates the toplevel again on the same surface, as a new toplevel: the title, application id, size
/// limits, decoration mode and a maximised or full-screen state are sent, a commit without a buffer asks for a configure, and once it has been
/// acknowledged the renderer gets a new swap chain on the same <c>wl_surface</c> and the core draws the whole window
/// (<see cref="IWindowEvents.OnRendererReset"/>); its first present maps it. A window opened hidden
/// (<see cref="WindowOptions.Hidden"/>) was configured when it was created and is mapped by its first present.
/// </para>
/// <para>
/// <b>Activating</b> uses <c>xdg_activation_v1</c>. During a notification's activation, the token the notification
/// service handed over (<see cref="LinuxPlatform.ActivationToken"/>) is used as it is. Otherwise the window asks for a
/// token of its own with the serial of the user's last input to the application and its seat, and the surface that has
/// the keyboard focus, and activates with it when it arrives. The compositor decides: it activates the window when the
/// token stands for the user's recent action, and may otherwise mark it as wanting attention. Where the compositor does
/// not offer <c>xdg_activation_v1</c>, activating shows a hidden window and does nothing more. A minimised window cannot
/// be restored by a client; an activation the compositor grants restores it.
/// </para>
/// </remarks>
internal sealed unsafe partial class WaylandWindow
{
    private bool _hidden;               // Hidden at the application's request, or opened hidden and not shown yet.
    private bool _unmapped;             // A null buffer was committed: showing must map the toplevel again.
    private long _presentsWhenUnmapped; // The renderer's presents when the surface last had no buffer.
    private WindowState _hiddenState;
    private nint _activationToken;      // A token being asked for.

    /// <summary>How many activations were asked of the compositor, and with which token last; for tests.</summary>
    internal int ActivationRequests { get; private set; }

    /// <inheritdoc cref="ActivationRequests"/>
    internal string? LastActivationToken { get; private set; }

    /// <summary>How many tokens the window asked for itself; for tests.</summary>
    internal int TokenRequests { get; private set; }

    /// <summary>Whether the window is hidden; for tests.</summary>
    internal bool IsHidden => _hidden;

    void IWindowFeatureTarget.UseHidden() => _hidden = true;

    /// <inheritdoc />
    public void SetVisible(bool visible)
    {
        if (IsClosed || _surface == 0 || _popupRole is not null || visible != _hidden)
            return;
        if (visible)
            Show();
        else
            Unmap();
    }

    /// <inheritdoc />
    public void Activate()
    {
        if (IsClosed || _surface == 0 || _popupRole is not null)
            return;
        if (_hidden)
        {
            // Compositors activate mapped windows only: asked once the first present has mapped it (AfterPresent).
            _activateWhenMapped = true;
            _tokenWhenMapped = Platform.ActivationToken;
            Show();
            return;
        }

        RequestActivation(Platform.ActivationToken);
    }

    private bool _activateWhenMapped;
    private string? _tokenWhenMapped;

    /// <summary>A frame was presented: a window activated while hidden is mapped now, and asks for the activation.</summary>
    private void ActivateIfShownForIt()
    {
        if (!_activateWhenMapped)
            return;
        _activateWhenMapped = false;
        string? token = _tokenWhenMapped;
        _tokenWhenMapped = null;
        RequestActivation(token);
    }

    /// <summary>Activates with the token given, or asks for one of the window's own and activates when it comes.</summary>
    private void RequestActivation(string? token)
    {
        nint activation = _display.Activation;
        if (activation == 0)
            return; // The compositor offers no activation.
        if (token is not null)
        {
            ActivateWith(token);
            return;
        }

        if (_activationToken != 0)
            return; // A token is on its way; it activates when it comes.
        TokenRequests++;
        _activationToken = XdgActivationV1.GetActivationToken(activation);
        _listener.Listen(_activationToken);
        if (_display.Seat is { } seat && seat.LastInputSerial != 0)
            XdgActivationTokenV1.SetSerial(_activationToken, seat.LastInputSerial, seat.Proxy);
        nint focused = _display.Seat?.KeyboardWindow?.ContentSurface ?? 0;
        if (focused != 0)
            XdgActivationTokenV1.SetSurface(_activationToken, focused);
        fixed (byte* appId = WaylandCursor.Utf8Z(DesktopApplicationId.Value))
            XdgActivationTokenV1.SetAppId(_activationToken, appId);
        XdgActivationTokenV1.Commit(_activationToken);
        _display.Flush();
    }

    /// <summary>The token asked for has come: activate with it.</summary>
    private void OnActivationToken(byte* token)
    {
        string value = System.Runtime.InteropServices.Marshal.PtrToStringUTF8((nint)token) ?? "";
        XdgActivationTokenV1.Destroy(_activationToken);
        _activationToken = 0;
        if (!IsClosed && _surface != 0 && value.Length > 0)
            ActivateWith(value);
    }

    private void ActivateWith(string token)
    {
        nint activation = _display.Activation;
        if (activation == 0 || _surface == 0)
            return;
        ActivationRequests++;
        LastActivationToken = token;
        fixed (byte* utf8 = WaylandCursor.Utf8Z(token))
            XdgActivationV1.Activate(activation, utf8, _surface);
        _display.Flush();
    }

    /// <summary>
    /// Unmaps the toplevel: a null buffer is committed, and the <c>xdg_toplevel</c>, its decoration and the
    /// <c>xdg_surface</c> are destroyed, keeping the <c>wl_surface</c>. Showing creates them again, which every compositor
    /// configures as a new toplevel (weston sends no configure for a toplevel mapped again after a null buffer).
    /// </summary>
    private void Unmap()
    {
        _hidden = true;
        HoldFrames(true);
        _hiddenState = State;
        if (_frameCallback != 0)
            WaylandClient.ProxyDestroy(_frameCallback); // An unmapped surface gets no frame callbacks.
        _frameCallback = 0;
        ReleaseThrottle();
        WlSurface.Attach(_surface, 0, 0, 0);
        WlSurface.Commit(_surface);
        if (_decoration != 0)
            ZxdgToplevelDecorationV1.Destroy(_decoration);
        _decoration = 0;
        XdgToplevel.Destroy(_toplevel);
        _toplevel = 0;
        XdgSurface.Destroy(_xdgSurface);
        _xdgSurface = 0;
        _display.Flush();
        _unmapped = true;
        _presentsWhenUnmapped = WindowRenderer?.Presents ?? 0;
        WindowRenderer?.ReleaseSurface();
    }

    /// <summary>Shows the window: maps an unmapped toplevel again, then lets frames through, the first of which maps it.</summary>
    private void Show()
    {
        _hidden = false;
        if (_unmapped && !Remap())
            return;
        HoldFrames(false);
    }

    /// <summary>
    /// Creates the toplevel again on the same surface, with its title, application id, size limits, decoration mode and
    /// a maximised or full-screen state, and does the initial commit and configure before a buffer may be attached.
    /// Returns whether the compositor configured it.
    /// </summary>
    private bool Remap()
    {
        _xdgSurface = XdgWmBase.GetXdgSurface(_display.WmBase, _surface);
        _listener.Listen(_xdgSurface);
        _toplevel = XdgSurface.GetToplevel(_xdgSurface);
        _listener.Listen(_toplevel);
        fixed (byte* title = WaylandCursor.Utf8Z(_title))
            XdgToplevel.SetTitle(_toplevel, title);
        fixed (byte* appId = WaylandCursor.Utf8Z(DesktopApplicationId.Value))
            XdgToplevel.SetAppId(_toplevel, appId);
        _limits?.Resend();
        if (_display.DecorationManager != 0)
        {
            _decoration = ZxdgDecorationManagerV1.GetToplevelDecoration(_display.DecorationManager, _toplevel);
            _listener.Listen(_decoration);
            ZxdgToplevelDecorationV1.SetMode(_decoration, _customFrame is not null ? ZxdgToplevelDecorationV1.Mode.ClientSide : ZxdgToplevelDecorationV1.Mode.ServerSide);
        }

        if (_hiddenState == WindowState.Maximized)
            XdgToplevel.SetMaximized(_toplevel);
        else if (_hiddenState == WindowState.FullScreen)
            XdgToplevel.SetFullscreen(_toplevel, 0);

        _configured = false;
        WlSurface.Commit(_surface);
        for (int i = 0; i < 16 && !_configured && !Platform.HasPendingError; i++)
            _display.Roundtrip();
        if (!_configured)
        {
            _hidden = true; // Left unmapped; a later show tries again.
            return false;
        }

        _unmapped = false;
        _frame?.SetStates(_pendingMaximized, _pendingFullscreen, _pendingTiled, _pendingActivated);
        ApplyConfiguredSize();
        WindowState state = ConfiguredState;
        PixelSize pixels = ComputePixelSize();
        ApplySurfaceScale();
        _frame?.Update(_xdgSurface, _width, _height, CursorScale);
        if (_frame is null)
            XdgSurface.SetWindowGeometry(_xdgSurface, 0, 0, _width, _height);
        WindowRenderer?.AttachSurface(_display.CreateSurface(_surface));
        UpdateGeometry(new Size(_width, _height), CurrentScale, pixels);
        if (state != State)
            ReportState(state);
        Events.OnRendererReset(); // A new swap chain: everything is drawn again.
        return true;
    }
}
