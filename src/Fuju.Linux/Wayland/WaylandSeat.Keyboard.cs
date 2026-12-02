using Fuju.Linux.Interop;
using Fuju.Linux.Platform;
using Fuju.Linux.Wayland.Interop;
using Fuju.Linux.Wayland.Protocols;
using Fuju.Linux.Xkb;
using Fuju.Platform;

namespace Fuju.Linux.Wayland;

/// <summary>
/// The keyboard of <see cref="WaylandSeat"/>: the keymap the compositor sends, modifier state, focus, and key repeat.
/// </summary>
/// <remarks>
/// Wayland leaves key repeat to clients: the compositor sends the rate and delay (<c>repeat_info</c>, version 4), and
/// the client repeats the last pressed key that the keymap marks as repeating, with a timerfd, until it is released or
/// the focus leaves. Repeats are reported as presses with <see cref="KeyEvent.IsRepeat"/> set and go through the same
/// text path as the first press.
/// </remarks>
internal sealed unsafe partial class WaylandSeat
{
    private XkbKeyboard? _xkb;
    private WaylandWindow? _keyboardWindow;
    private TimerSource? _repeatTimer;
    private uint _repeatKey;
    private int _repeatRate = 25;
    private int _repeatDelay = 600;
    private WaylandWindow? _pendingLeave; // Lost the focus; reported once the events read with the leave have run.
    private Action? _reportPendingLeave;

    /// <summary>The keyboard's keymap and state, once the compositor has sent a keymap.</summary>
    public XkbKeyboard? Keyboard => _xkb;

    /// <summary>The modifiers in effect.</summary>
    public KeyModifiers Modifiers => _xkb?.Modifiers ?? KeyModifiers.None;

    /// <summary>Repeat rate (keys per second, 0: no repeat) and delay (milliseconds), as the compositor sent them.</summary>
    public (int Rate, int Delay) RepeatInfo => (_repeatRate, _repeatDelay);

    private void OnKeyboard(uint opcode, WlArgument* args)
    {
        switch (opcode)
        {
            case WlKeyboard.Events.Keymap:
                OnKeymap(args[0].U, args[1].H, args[2].U);
                return;
            case WlKeyboard.Events.Enter:
            {
                LastInputSerial = args[0].U;
                // A popup never has the focus (IPlatformPopup): a compositor that gives it to a grabbing popup gives it,
                // as far as the core can tell, to the window at the root of the popup's chain.
                WaylandWindow? window = _display.WindowOf(args[1].O)?.FocusRoot;
                WaylandWindow? left = _pendingLeave;
                _pendingLeave = null;
                _keyboardWindow = window;
                if (left is not null && left == window)
                    return; // The focus moved between the window and one of its popups: nothing changed for the core.
                left?.OnKeyboardFocus(false);
                window?.OnKeyboardFocus(true);
                return;
            }
            case WlKeyboard.Events.Leave:
            {
                StopRepeat();
                WaylandWindow? window = _keyboardWindow;
                _keyboardWindow = null;
                if (window is null)
                    return;
                // Reported after the events read with it: the enter that usually follows may be on a popup of the same
                // window (a compositor moving the focus into a grabbing popup, or back when the popup closes).
                _pendingLeave?.OnKeyboardFocus(false);
                _pendingLeave = window;
                _display.Platform.Post(_reportPendingLeave ??= ReportPendingLeave);
                return;
            }
            case WlKeyboard.Events.Key:
            {
                LastInputSerial = args[0].U;
                uint keycode = args[2].U + 8;
                bool pressed = args[3].U == WlKeyboard.KeyState.Pressed;
                OnKey(keycode, pressed, repeat: false);
                return;
            }
            case WlKeyboard.Events.Modifiers:
                _xkb?.UpdateMask(args[1].U, args[2].U, args[3].U, 0, 0, args[4].U);
                return;
            case WlKeyboard.Events.RepeatInfo:
                _repeatRate = Math.Max(0, args[0].I);
                _repeatDelay = Math.Max(0, args[1].I);
                return;
        }
    }

    private void ReportPendingLeave()
    {
        WaylandWindow? window = _pendingLeave;
        _pendingLeave = null;
        window?.OnKeyboardFocus(false);
    }

    private void OnKeymap(uint format, int fd, uint size)
    {
        try
        {
            if (format != WlKeyboard.KeymapFormat.XkbV1)
                return;
            _xkb ??= XkbKeyboard.Create(out _);
            if (_xkb is null)
                return; // No libxkbcommon: keys arrive without meaning; the platform reports them as unidentified.
            nint map = Libc.mmap(null, size, Libc.PROT_READ, Libc.MAP_PRIVATE, fd, 0);
            if (map == Libc.MAP_FAILED)
                return;
            _xkb.SetKeymapFromText((byte*)map, size);
            Libc.munmap((void*)map, size);
        }
        finally
        {
            Libc.close(fd);
        }
    }

    private void OnKey(uint keycode, bool pressed, bool repeat)
    {
        WaylandWindow? window = _keyboardWindow;
        if (pressed && !repeat)
        {
            StopRepeat();
            if (_xkb is not null && _xkb.Repeats(keycode) && _repeatRate > 0)
            {
                _repeatKey = keycode;
                _repeatTimer ??= new TimerSource(_display.Platform.Loop, OnRepeat);
                _repeatTimer.Start(_repeatDelay, Math.Max(1, 1000 / _repeatRate));
            }
        }
        else if (!pressed && keycode == _repeatKey)
        {
            StopRepeat();
        }

        if (window is null || _xkb is null)
            return;
        uint keysym = _xkb.Keysym(keycode);
        KeyEvent keyEvent = _xkb.Translate(keycode, pressed ? KeyEventKind.Down : KeyEventKind.Up, repeat);
        if (pressed)
            window.OnKeyPress(keyEvent, keycode, keysym, _xkb);
        else
            window.OnKeyRelease(keyEvent, keycode, keysym, _xkb);
    }

    private void OnRepeat(int expirations)
    {
        if (_repeatKey == 0 || _keyboardWindow is null)
            return;
        // A late wake-up delivers the missed repeats, at most a few: a stalled UI thread should not type a burst.
        int count = Math.Min(expirations, 3);
        for (int i = 0; i < count && _repeatKey != 0 && !_display.Platform.HasPendingError; i++)
            OnKey(_repeatKey, pressed: true, repeat: true);
    }

    private void StopRepeat()
    {
        _repeatKey = 0;
        _repeatTimer?.Stop();
    }
}
