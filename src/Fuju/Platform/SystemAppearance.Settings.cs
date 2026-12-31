namespace Fuju.Platform;

// The user's timing and input settings the controls follow (the hover time before a tooltip, the delay before a
// submenu, ...). Each is the system's own setting where the system has one; zero means the platform does not report it,
// and the control then uses the value WinUI falls back to. Kept apart from the appearance proper so that each member is
// one self-contained addition.
public readonly partial struct SystemAppearance
{
    /// <summary>
    /// The time, in milliseconds, the pointer must rest before it counts as hovering (Windows'
    /// <c>SPI_GETMOUSEHOVERTIME</c>); tooltips open after twice this. Zero when the platform does not report it: macOS
    /// and Linux have no such setting (none documented in AppKit; GTK's gtk-tooltip-timeout is ignored since 3.10), so there
    /// the WinUI default of 400 ms applies.
    /// </summary>
    public int HoverTimeMilliseconds { get; init; }

    /// <summary><see cref="HoverTimeMilliseconds"/>, or WinUI's <c>DEFAULT_SPI_GETMOUSEHOVERTIME</c> (400 ms) when unreported.</summary>
    internal int HoverTimeOrDefault => HoverTimeMilliseconds > 0 ? HoverTimeMilliseconds : 400;

    /// <summary>
    /// The delay, in milliseconds, before a submenu opens under the pointer and before an open one closes when the
    /// pointer rests on another item (Windows' <c>MenuShowDelay</c>, <c>SPI_GETMENUSHOWDELAY</c>; zero opens at once), or
    /// <see langword="null"/> when the platform does not report it: macOS and Linux have no such setting (GTK's
    /// <c>gtk-menu-popup-delay</c> is deprecated and ignored), so there WinUI's default of 400 ms applies.
    /// </summary>
    public int? MenuShowDelayMilliseconds { get; init; }

    /// <summary>
    /// How long, in milliseconds, the text caret stays on and then off while it blinks; 0 if the user turned blinking off;
    /// <see langword="null"/> when the platform does not report it, and then WinUI's default of 500 ms applies.
    /// Windows: <c>GetCaretBlinkTime</c> unless <c>SM_CARETBLINKINGENABLED</c> is off, as WinUI's
    /// <c>CTextBoxHelpers::GetCaretBlinkingPeriod</c> reads it (0 becomes 500 ms, at most 10 s). Linux (GNOME, through the
    /// settings portal): half of <c>org.gnome.desktop.interface</c> <c>cursor-blink-time</c>, which is the whole cycle, or 0
    /// when <c>cursor-blink</c> is off. No documented macOS setting was found.
    /// </summary>
    public int? CaretBlinkMilliseconds { get; init; }

    /// <summary>
    /// How long, in milliseconds, a finger or a pen must stay down, still, to be a long press (a press and hold): the
    /// context menu, a tooltip, the lifting of an item to drag. Zero when the platform does not report it, and then 500 ms
    /// applies, UIKit's (<c>UILongPressGestureRecognizer.minimumPressDuration</c>, "The default duration is 0.5
    /// seconds"). Android: the user's touch and hold delay (<c>ViewConfiguration.getLongPressTimeout</c>).
    /// </summary>
    public int LongPressMilliseconds { get; init; }

    /// <summary><see cref="LongPressMilliseconds"/>, or 500 ms when unreported.</summary>
    internal int LongPressOrDefault => LongPressMilliseconds > 0 ? LongPressMilliseconds : 500;

    /// <summary>
    /// How far, in logical pixels, a finger or a pen moves before it pans, drags or pinches instead of tapping. Zero when
    /// the platform does not report it, and then 8 applies, Android's default. Android: the touch slop
    /// (<c>ViewConfiguration.getScaledTouchSlop</c>), which the device's maker sets. Linux: the desktop's drag threshold
    /// (KDE's <c>StartDragDist</c>, GNOME's <c>drag-threshold</c>), after which GTK's scrolled windows and Qt Quick's
    /// flickables pan too. Windows, iOS and the web tell applications none.
    /// </summary>
    public float TouchSlop { get; init; }

    /// <summary><see cref="TouchSlop"/>, or 8 when unreported.</summary>
    internal float TouchSlopOrDefault => TouchSlop > 0 ? TouchSlop : TouchScroll.DefaultSlop;

    /// <summary>
    /// The least speed, in logical pixels per second, at which a finger, a pen or a trackpad gesture that lifts leaves the
    /// content gliding on. Zero when the platform does not report it, and then 50 applies, Android's default. Android:
    /// <c>ViewConfiguration.getScaledMinimumFlingVelocity</c>. No other system tells applications one.
    /// </summary>
    public float MinimumFlingVelocity { get; init; }

    /// <summary><see cref="MinimumFlingVelocity"/>, or 50 when unreported.</summary>
    internal float MinimumFlingVelocityOrDefault => MinimumFlingVelocity > 0 ? MinimumFlingVelocity : TouchScroll.DefaultMinFlingVelocity;

    /// <summary>
    /// Whether the system shows each character typed into a password field for a moment before masking it, which a
    /// password box with <see cref="PasswordMasking.System"/> follows. Android: the user's "Show passwords" setting
    /// (<c>Settings.System.TEXT_SHOW_PASSWORD</c>). iOS: always, as its secure text fields do. Windows, macOS, Linux and
    /// the web have no such behaviour and report <see langword="false"/>.
    /// </summary>
    public bool ShowsTypedPasswordCharacters { get; init; }

    private bool SettingsEqual(in SystemAppearance other) =>
        HoverTimeMilliseconds == other.HoverTimeMilliseconds && MenuShowDelayMilliseconds == other.MenuShowDelayMilliseconds &&
        CaretBlinkMilliseconds == other.CaretBlinkMilliseconds && LongPressMilliseconds == other.LongPressMilliseconds &&
        TouchSlop.Equals(other.TouchSlop) && MinimumFlingVelocity.Equals(other.MinimumFlingVelocity) &&
        ShowsTypedPasswordCharacters == other.ShowsTypedPasswordCharacters;

    private int SettingsHash() => HashCode.Combine(HoverTimeMilliseconds, MenuShowDelayMilliseconds, CaretBlinkMilliseconds, LongPressMilliseconds, TouchSlop, MinimumFlingVelocity, ShowsTypedPasswordCharacters);
}
