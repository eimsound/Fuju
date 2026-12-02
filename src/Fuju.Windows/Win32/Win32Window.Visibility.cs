using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>Hiding a <see cref="Win32Window"/>, showing it again and activating it.</summary>
/// <remarks>
/// <para>
/// <b>Hiding</b> is <c>ShowWindow(SW_HIDE)</c>: the window leaves the screen, the taskbar and Alt+Tab, and keeps its
/// placement, its state (a minimised or maximised window stays so) and its swap chain; requested frames wait, as for a
/// minimised window. <b>Showing</b> is <c>SW_SHOWNA</c>, which shows the window in its current state without activating
/// it.
/// </para>
/// <para>
/// <b>Activating</b> shows and restores the window (<c>SW_RESTORE</c> when minimised, else <c>SW_SHOW</c>) and asks for
/// the foreground with <c>SetForegroundWindow</c>. Windows grants the foreground only to the process the user is working
/// with: one that received the last input, the foreground process, or one the foreground process allowed
/// (<c>AllowSetForegroundWindow</c>). The taskbar allows the process whose notification-area icon the user clicked, so
/// a tray icon's activation and its menu's actions, which run while that message is handled, come to the front; the
/// notification platform allows the process it activates while its activator runs, and the activator waits for the UI
/// thread (<c>Win32Notifications</c>). Otherwise Windows refuses and flashes the window's taskbar button instead; the
/// refusal is not reported.
/// </para>
/// <para>
/// A window opened hidden (<see cref="WindowOptions.Hidden"/>) is shown the first time as it would have opened, in its
/// initial or remembered state.
/// </para>
/// </remarks>
internal sealed partial class Win32Window
{
    private bool _hidden;       // Hidden at the application's request.
    private bool _openedHidden; // Opened hidden and not shown yet.

    /// <summary>How many times a window asked for the foreground; for tests, which never take it.</summary>
    internal static int ForegroundRequests { get; private set; }

    void IWindowFeatureTarget.UseHidden()
    {
        _hidden = true;
        _openedHidden = true;
    }

    /// <inheritdoc />
    public void SetVisible(bool visible)
    {
        if (_closed || _popupOwner is not null || visible != _hidden)
            return;
        _hidden = !visible;
        if (!visible)
        {
            User32.ShowWindow(_window, User32.SW_HIDE);
            return;
        }

        if (_openedHidden)
            ShowFirstTime(inactive: true);
        else
            User32.ShowWindow(_window, User32.SW_SHOWNA);
        AfterShown();
    }

    /// <inheritdoc />
    public void Activate()
    {
        if (_closed || _popupOwner is not null)
            return;
        _hidden = false;
        bool inactive = _platform.OpensWindowsInactive; // Tests show and restore without activating.
        if (_openedHidden)
            ShowFirstTime(inactive);
        else if (User32.IsIconic(_window) != 0)
            User32.ShowWindow(_window, inactive ? User32.SW_SHOWNOACTIVATE : User32.SW_RESTORE);
        else
            User32.ShowWindow(_window, inactive ? User32.SW_SHOWNA : User32.SW_SHOW);
        ForegroundRequests++;
        if (!inactive)
            Shell32.SetForegroundWindow(_window);
        AfterShown();
    }

    private void ShowFirstTime(bool inactive)
    {
        _openedHidden = false;
        Show(_options, inactive);
    }

    /// <summary>The window shows again: its state is read, and frames that waited are delivered.</summary>
    private void AfterShown()
    {
        _minimized = User32.IsIconic(_window) != 0;
        OnStateMayHaveChanged();
        Resume();
    }
}
