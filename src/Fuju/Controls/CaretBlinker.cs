using Fuju.Animation;

namespace Fuju.Editing;

/// <summary>
/// A text caret's blinking, as the system blinks its own: on and off for the system's half period
/// (<see cref="Platform.SystemAppearance.CaretBlinkMilliseconds"/>, else WinUI's 500 ms), solid again after every edit or
/// move, steady where the user turned blinking off, and solid with reduced motion. It repaints the node that draws the
/// caret at each toggle and nothing else, and sleeps between toggles, so a caret blinking in an idle window asks for one
/// frame per toggle, not one per display refresh, and its frames allocate nothing.
/// </summary>
/// <remarks>
/// <para>
/// The node that edits text owns one, for a node of its own that draws only the caret, and paints that node's caret
/// while <see cref="IsOn"/>. It calls <see cref="Start"/> when the caret is to be seen (the editor has focus, its window
/// is active, no selection hides the caret), <see cref="Stop"/> when not, and <see cref="Restart"/> after each edit or
/// movement, which shows the caret solid and begins a period from the next frame.
/// </para>
/// <para>
/// The caret node's window decides the clock and the setting: the blinker runs on the window's
/// <see cref="WindowHost.Clock"/>, reads <see cref="WindowHost.SystemAppearance"/> at each toggle, and stops by itself when
/// the node leaves its window or the condition given to the constructor no longer holds.
/// </para>
/// </remarks>
public sealed class CaretBlinker : ISlottedAnimator
{
    /// <summary>
    /// The half period where the system reports none. Source: 500 ms, WinUI's <c>DEFAULT_TEXTBOX_BLINK_TIME</c>
    /// (<c>TextBoxHelpers.cpp</c>). Where the system reports one (<see cref="Platform.SystemAppearance.CaretBlinkMilliseconds"/>,
    /// <c>GetCaretBlinkTime</c> on Windows) it is used instead; 0 there means a steady caret.
    /// </summary>
    internal static readonly TimeSpan DefaultHalfPeriod = TimeSpan.FromMilliseconds(500);

    private readonly Node _caret;
    private readonly Func<bool>? _shown;
    private AnimationClock? _clock;
    private WindowHost? _sleepingIn;
    private TimeSpan _start;
    private bool _restart = true;

    /// <summary>Creates a blinker for a node that draws a caret.</summary>
    /// <param name="caret">The node that draws the caret, repainted at each toggle.</param>
    /// <param name="shown">
    /// Whether the caret is to be seen, asked at each toggle; while it is false the blinker stops, the caret solid, until
    /// <see cref="Start"/> is called again. Null to rely on <see cref="Start"/> and <see cref="Stop"/> alone.
    /// </param>
    public CaretBlinker(Node caret, Func<bool>? shown = null)
    {
        ArgumentNullException.ThrowIfNull(caret);
        _caret = caret;
        _shown = shown;
    }

    /// <summary>Whether the caret is drawn now: true while solid and in the visible half of a period.</summary>
    public bool IsOn { get; private set; } = true;

    /// <summary>Whether it runs: on its window's clock, or asleep until its next toggle.</summary>
    public bool IsRunning => ((ISlottedAnimator)this).ClockSlot >= 0 || _sleepingIn is not null;

    /// <summary>Whether it sleeps until its next toggle, for tests.</summary>
    internal bool IsSleeping => _sleepingIn is not null;

    int ISlottedAnimator.ClockSlot { get; set; } = -1;

    /// <summary>Starts blinking, from a solid caret, on the caret node's window; nothing while the node is in no window or already blinks there.</summary>
    public void Start()
    {
        if (_caret.Host is not { } host)
            return;
        if (_clock == host.Clock && IsRunning)
            return;
        _clock = host.Clock;
        _restart = true;
        _clock.Add(this);
    }

    /// <summary>Stops blinking and leaves the caret on, for when it is not to be seen.</summary>
    public void Stop()
    {
        _clock?.Remove(this);
        Wake();
        IsOn = true;
    }

    /// <summary>Shows the caret solid from the next frame, starting a new period: after an edit or a move.</summary>
    public void Restart()
    {
        _restart = true;
        if (_sleepingIn is { } host)
        {
            // The period starts at the next frame's time, which only a tick sees (between frames the clock still shows
            // the last frame's).
            Wake();
            _clock = host.Clock;
            _clock.Add(this);
        }

        if (!IsOn)
        {
            IsOn = true;
            _caret.InvalidateOwnPaint();
        }
    }

    private void Wake()
    {
        _sleepingIn?.Delays.Cancel(this);
        _sleepingIn = null;
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        _sleepingIn = null;
        if (_restart)
        {
            _start = now;
            _restart = false;
        }

        if (_caret.Host is not { } host || (_shown is { } shown && !shown()))
        {
            IsOn = true;
            return false;
        }

        long period = host.SystemAppearance.CaretBlinkMilliseconds is { } reported ? reported * TimeSpan.TicksPerMillisecond : DefaultHalfPeriod.Ticks;
        if (period <= 0)
        {
            // The user turned blinking off: a steady caret, which needs no frames.
            if (!IsOn)
            {
                IsOn = true;
                _caret.InvalidateOwnPaint();
            }

            return false;
        }

        long elapsed = (now - _start).Ticks;
        bool on = reduceMotion || (elapsed / period) % 2 == 0;
        if (on != IsOn)
        {
            IsOn = on;
            _caret.InvalidateOwnPaint();
        }

        // Asleep until the next toggle (with reduced motion, until the next one would be: the caret stays solid, and
        // blinks again from there if motion comes back).
        host.Delays.WakeAt(this, _start.Ticks + ((elapsed / period) + 1) * period);
        _sleepingIn = host;
        return false;
    }
}
