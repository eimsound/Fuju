using System.Globalization;
using Fuju.Linux.X11.Interop;
using Fuju.Platform;

namespace Fuju.Linux.X11;

/// <summary>Hiding an X11 window, showing it again and activating it.</summary>
/// <remarks>
/// <para>
/// <b>Hiding</b> withdraws the window as ICCCM 4.1.4 says: it is unmapped, and a synthetic <c>UnmapNotify</c> goes to
/// the root window so that a window manager also withdraws a window it had minimised. A withdrawn window is in no task
/// bar or window list. Its geometry and state are kept here: a window manager forgets a withdrawn window's
/// <c>_NET_WM_STATE</c>, so the state is written again before the window is mapped, with its position (and
/// <c>USPosition</c>) so that the window manager puts it back where it was. Frames wait while it is hidden.
/// <b>Showing</b> maps it with <c>_NET_WM_USER_TIME</c> 0, which EWMH window managers read as "do not focus on map".
/// </para>
/// <para>
/// <b>Activating</b> maps the window if it is hidden or minimised and sends the window manager <c>_NET_ACTIVE_WINDOW</c>
/// with source 1 (an application) and a timestamp: the startup id's <c>_TIME</c> when a notification's activation
/// handed one over (<see cref="LinuxPlatform.ActivationToken"/>), else the time of the user's last input to the
/// application. A window manager with focus-stealing prevention compares that time with the user's last action
/// elsewhere, and may refuse (and mark the window as demanding attention) when the user has worked in another window
/// since. Without a window manager the window raises itself and takes the input focus.
/// </para>
/// </remarks>
internal sealed unsafe partial class X11Window
{
    private bool _hidden;            // Withdrawn at the application's request, or opened hidden and not mapped yet.
    private bool _focusOnMap;        // Take the input focus once mapped, where no window manager does.
    private bool _restoreOnMap;      // Shown again: the position and state kept while hidden are applied once mapped.
    private WindowState _hiddenState;
    private Point _hiddenPosition;

    /// <summary>The timestamp of the last activation asked of the window manager, and how many were asked; for tests.</summary>
    internal uint LastActivationTime { get; private set; }

    /// <inheritdoc cref="LastActivationTime"/>
    internal int ActivationRequests { get; private set; }

    void IWindowFeatureTarget.UseHidden() => _hidden = true;

    /// <inheritdoc />
    public void SetVisible(bool visible)
    {
        if (IsClosed || IsPopup || visible != _hidden)
            return;
        if (!visible)
        {
            Withdraw();
            return;
        }

        SetUserTime(0);
        _focusOnMap = false;
        MapAgain();
        _display.Flush();
    }

    /// <inheritdoc />
    public void Activate()
    {
        if (IsClosed || IsPopup)
            return;
        uint time = ActivationTime();
        LastActivationTime = time;
        ActivationRequests++;
        if (_hidden)
        {
            // Asked of the window manager once it has mapped the window (AfterMapped); without one, OnMapped focuses it.
            SetUserTime(time);
            _focusOnMap = true;
            _activateOnMap = true;
            MapAgain();
        }
        else if (State == WindowState.Minimized)
        {
            Xcb.MapWindow(_connection, _id); // ICCCM: mapping an iconic window makes it normal.
            RequestActivation(time);
        }
        else if (_display.HasWindowManager)
        {
            RequestActivation(time);
        }
        else
        {
            // Mapped already: raise it and take the focus now (a window being mapped takes it in OnMapped).
            uint above = XcbWindowing.StackModeAbove;
            Xcb.ConfigureWindow(_connection, _id, XcbWindowing.ConfigWindowStackMode, &above);
            Xcb.SetInputFocus(_connection, Xcb.InputFocusParent, _id, time);
        }

        _display.Flush();
    }

    private bool _activateOnMap;

    /// <summary><c>_NET_ACTIVE_WINDOW</c> from an application (source 1), naming the application's window that has the focus.</summary>
    private void RequestActivation(uint time)
    {
        if (!_display.HasWindowManager)
            return;
        uint active = _display.FocusedWindow is { } focused ? (uint)focused.NativeId : 0;
        _display.SendClientMessage(_display.Root, _id, _display.Atoms.NetActiveWindow,
            Xcb.EventMaskSubstructureNotify | Xcb.EventMaskSubstructureRedirect, 1, time, active);
    }

    /// <summary>
    /// The timestamp to activate with: a startup id's <c>_TIME</c> handed over with a notification's activation, else the
    /// time of the user's last input to the application.
    /// </summary>
    private uint ActivationTime() =>
        Platform.ActivationToken is { } token && TimeOfStartupId(token) is { } time ? time : _display.LastInputTime;

    /// <summary>The <c>_TIME</c> part of a startup notification id (<c>…_TIME12345</c>), if it has one.</summary>
    internal static uint? TimeOfStartupId(string id)
    {
        int at = id.LastIndexOf("_TIME", StringComparison.Ordinal);
        if (at < 0)
            return null;
        ReadOnlySpan<char> digits = id.AsSpan(at + 5);
        int end = 0;
        while (end < digits.Length && char.IsAsciiDigit(digits[end]))
            end++;
        return end > 0 && uint.TryParse(digits[..end], NumberStyles.None, CultureInfo.InvariantCulture, out uint time) ? time : null;
    }

    private void SetUserTime(uint time)
    {
        uint value = time;
        _display.SetProperty(_id, _display.Atoms.NetWmUserTime, Xcb.AtomCardinal, 32, 1, &value);
    }

    /// <summary>ICCCM's withdrawal: unmap, and tell the window manager with a synthetic <c>UnmapNotify</c>.</summary>
    private void Withdraw()
    {
        if (!XcbWindowing.Load())
            return;
        _hiddenState = State;
        _hiddenPosition = Position;
        _hidden = true;
        _managed = false; // The window manager drops its state now; nothing it writes until the next map is the window's.
        HoldFrames(true);
        RequestPopupsClose();
        _display.CancelTouches(this);
        XcbWindowing.UnmapWindow(_connection, _id);
        byte* unmap = stackalloc byte[32];
        new Span<byte>(unmap, 32).Clear();
        unmap[0] = Xcb.UnmapNotify;
        *(uint*)(unmap + 4) = _display.Root; // event
        *(uint*)(unmap + 8) = _id;           // window; from_configure stays false
        Xcb.SendEvent(_connection, 0, _display.Root, Xcb.EventMaskSubstructureNotify | Xcb.EventMaskSubstructureRedirect, unmap);
        _display.Flush();
    }

    /// <summary>Maps a hidden window: as it opened the first time, else where and as it was when it was hidden.</summary>
    private void MapAgain()
    {
        bool openedHidden = !_rootKnownSinceShown;
        _hidden = false;
        if (!openedHidden)
        {
            ApplyOpening(positioned: true, _hiddenState == WindowState.Minimized ? WindowState.Normal : _hiddenState, above: false, limits: false);
            SetPosition(_hiddenPosition);
            _restoreOnMap = true;
        }

        Xcb.MapWindow(_connection, _id);
        HoldFrames(false);
    }

    /// <summary>The window was mapped: a window shown again asks for the state it had once more, as at opening.</summary>
    private void AfterMapped()
    {
        _rootKnownSinceShown = true;
        if (_restoreOnMap)
        {
            _restoreOnMap = false;
            if (_display.HasWindowManager && _hiddenState is WindowState.Maximized or WindowState.FullScreen)
                RequestState(_hiddenState);
        }

        if (_activateOnMap)
        {
            _activateOnMap = false;
            RequestActivation(LastActivationTime);
        }

        _display.Flush();
    }

    private bool _rootKnownSinceShown; // Mapped at least once.
}
