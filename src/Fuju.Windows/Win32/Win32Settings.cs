using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// The user's timing and input settings on Windows, read with the appearance (<see cref="Win32Appearance.Read"/>) and
/// again on every <c>WM_SETTINGCHANGE</c>, which the <c>SPI_SET*</c> actions of these settings broadcast.
/// </summary>
internal static unsafe class Win32Settings
{
    /// <summary>Adds the settings to an appearance.</summary>
    internal static SystemAppearance Read(SystemAppearance appearance)
    {
        // SPI_GETMOUSEHOVERTIME, as WinUI's ToolTipService::GetInitialShowDelay reads it; zero if the call fails.
        uint hover = 0;
        if (User32.SystemParametersInfoW(User32.SPI_GETMOUSEHOVERTIME, 0, &hover, 0) == 0)
            hover = 0;

        // SPI_GETMENUSHOWDELAY: the MenuShowDelay value WinUI's CascadingMenuHelper::Initialize reads from the registry.
        uint menu = 0;
        int? menuDelay = User32.SystemParametersInfoW(User32.SPI_GETMENUSHOWDELAY, 0, &menu, 0) != 0 ? (int)Math.Min(menu, int.MaxValue) : null;

        return appearance with
        {
            HoverTimeMilliseconds = (int)Math.Min(hover, int.MaxValue),
            MenuShowDelayMilliseconds = menuDelay,
            CaretBlinkMilliseconds = CaretBlink(),
        };
    }

    /// <summary>How long the user asks notifications to stay (<c>SPI_GETMESSAGEDURATION</c>, in seconds); zero if the call fails.</summary>
    internal static TimeSpan MessageDuration()
    {
        uint seconds = 0;
        return User32.SystemParametersInfoW(User32.SPI_GETMESSAGEDURATION, 0, &seconds, 0) != 0 ? TimeSpan.FromSeconds((double)seconds) : TimeSpan.Zero;
    }

    /// <summary>
    /// The longest pause of a finger's double tap: the touch setting of the control panel's Pen and Touch, a position from
    /// 0 to 100 on a slider; zero where the user has not moved it. Source: WPF, StylusLogic.ReadSystemConfig and
    /// FitToCplCurve: 300 ms in the middle, 70% and 130% of it at the ends. The system documents no call for it, and
    /// <c>GetDoubleClickTime</c> is the mouse's.
    /// </summary>
    internal static TimeSpan TouchDoubleTapTime()
    {
        if (!Advapi32.TryReadDword(Advapi32.HKEY_CURRENT_USER, @"Software\Microsoft\Wisp\Touch", "TouchModeN_DtapTime", out uint position))
            return TimeSpan.Zero;
        return TimeSpan.FromMilliseconds(300 * (0.7 + (0.6 * Math.Min(position, 100u) / 100)));
    }

    /// <summary>
    /// The time in milliseconds and the distance in pixels of a pen's double tap, from the same place; zero for what the
    /// user has not set, where the mouse's apply. Source: the values the control panel's Pen and Touch writes; WPF reads the
    /// same settings (StylusLogic.ReadSystemConfig) but spells their names DlbTime and DlbDist.
    /// </summary>
    internal static (uint Time, uint Distance) PenDoubleTap()
    {
        const string Key = @"Software\Microsoft\Wisp\Pen\SysEventParameters";
        uint time = Advapi32.TryReadDword(Advapi32.HKEY_CURRENT_USER, Key, "DblTime", out uint t) ? t : 0;
        uint distance = Advapi32.TryReadDword(Advapi32.HKEY_CURRENT_USER, Key, "DblDist", out uint d) ? d : 0;
        return (Math.Min(time, 10000), Math.Min(distance, 1000));
    }

    /// <summary>The caret's half period as WinUI's <c>CTextBoxHelpers::GetCaretBlinkingPeriod</c> computes it; 0 for no blinking.</summary>
    private static int CaretBlink()
    {
        if (User32.GetSystemMetrics(User32.SM_CARETBLINKINGENABLED) == 0) // Defined on every supported Windows.
            return 0;
        uint time = User32.GetCaretBlinkTime();
        if (time == uint.MaxValue) // INFINITE
            return 0;
        if (time == 0)
            return 500; // DEFAULT_TEXTBOX_BLINK_TIME
        return (int)Math.Min(time, 10000u); // blinkTimeUpperBound
    }
}
