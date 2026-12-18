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
