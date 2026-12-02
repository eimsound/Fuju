using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

// The system's context menu over the window (Win32ContextMenu).
internal sealed unsafe partial class Win32Window : IPlatformContextMenu
{
    private Win32MenuMessages? _menuMessages; // The context menu being tracked, which WM_INITMENUPOPUP goes to.

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The menu is a Win32 popup menu (<see cref="Win32ContextMenu"/>), built during the call and tracked from a posted
    /// action (<c>TrackPopupMenuEx</c>), so that its modal loop does not run inside the pointer or key handler that asked
    /// for it. Frames, posted work and timers keep running while it is open, since the menu's loop dispatches their
    /// messages. The point, in logical pixels of the content, is scaled by the window's current DPI and converted to
    /// the screen's device pixels, where the menu's top-left corner goes, or in a right-to-left direction its top-right
    /// corner, with the menu laid out from right to left (<c>TPM_RIGHTALIGN</c>, <c>TPM_LAYOUTRTL</c>). Windows moves the
    /// menu to stay on the monitor and draws it at that monitor's DPI. The chosen item comes back from
    /// <c>TrackPopupMenuEx</c> (<c>TPM_RETURNCMD</c>), and <paramref name="invoke"/> is called with its entry after the
    /// menu has closed. Items can be chosen with either mouse button (<c>TPM_RIGHTBUTTON</c>), as in the system's own
    /// context menus.
    /// </para>
    /// <para>
    /// Everything else is the system's: a click outside closes the menu and then goes on to the window under it; the
    /// arrow keys, <c>Enter</c>, <c>Esc</c> and typing an item's first letter work as in any Win32 menu; the menu's
    /// animation follows the system's settings.
    /// </para>
    /// <para>
    /// The window reports no <see cref="PointerEventKind.Cancel"/> for the menu. A context menu opens on the release of
    /// the secondary button on Windows (<see cref="WindowsPlatform.OpensContextMenuOnRelease"/>) or from the keyboard,
    /// so no press is held when the menu starts tracking, and the menu takes no release that belongs to the window. A
    /// touch held for a long press is still down when its menu opens; the menu then takes the capture, and the window
    /// ends that contact with a cancel, as it does for any loss of capture.
    /// </para>
    /// <para>
    /// The menu has the window's theme where the system lets a process choose the theme of its menus
    /// (<see cref="UxTheme.SetMenuTheme"/>): dark when the window's content is dark. The choice holds for every menu
    /// the system draws for the process until the next context menu sets it again.
    /// </para>
    /// </remarks>
    public bool ShowContextMenu(MenuEntry[] items, Point position, LayoutDirection direction, Action<MenuEntry> invoke)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(invoke);
        if (_closed || _window == 0)
            return false;
        bool rightToLeft = direction == LayoutDirection.RightToLeft;
        var menu = new Win32ContextMenu(items, rightToLeft, invoke);
        if (menu.Handle == 0)
            return false;
        _platform.Post(() => TrackContextMenu(menu, position, rightToLeft));
        return true;
    }

    private void TrackContextMenu(Win32ContextMenu menu, Point position, bool rightToLeft)
    {
        try
        {
            if (_closed || _window == 0)
                return;
            POINT at = new() { X = (int)MathF.Round(position.X * _scale), Y = (int)MathF.Round(position.Y * _scale) };
            User32.ClientToScreen(_window, &at);
            UxTheme.SetMenuTheme(_appearance == 0 ? _platform.Appearance.IsDark : _appearance == 2);
            uint flags = User32.TPM_RETURNCMD | User32.TPM_RIGHTBUTTON | User32.TPM_TOPALIGN |
                         (rightToLeft ? User32.TPM_RIGHTALIGN | User32.TPM_LAYOUTRTL : User32.TPM_LEFTALIGN);
            Win32MenuMessages? outer = _menuMessages;
            _menuMessages = menu;
            int chosen;
            try
            {
                chosen = User32.TrackPopupMenuEx(menu.Handle, flags, at.X, at.Y, _window, null);
            }
            finally
            {
                _menuMessages = outer;
            }

            if (chosen > 0 && !_closed)
                menu.Choose((uint)chosen);
        }
        finally
        {
            menu.Dispose();
        }
    }

    /// <summary>The menu messages of a tracked context menu.</summary>
    private bool TryHandleMenuMessage(uint message, nint wParam)
    {
        if (message != User32.WM_INITMENUPOPUP || _menuMessages is not { } menu)
            return false;
        menu.OnInitMenuPopup(wParam);
        return true;
    }
}
