using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// What a window passes on of the menu messages Windows sends it while one of its menus is tracked. A window holds
/// one only while it tracks a context menu, so a window procedure that never shows one keeps none of the menu code.
/// </summary>
internal abstract class Win32MenuMessages
{
    /// <summary><c>WM_INITMENUPOPUP</c>: <paramref name="menu"/> is about to show.</summary>
    internal abstract void OnInitMenuPopup(nint menu);
}

/// <summary>
/// A Win32 popup menu (<c>CreatePopupMenu</c>) built from a menu description (<see cref="MenuEntry"/>): the menu
/// <see cref="Win32Window"/> tracks for <see cref="Platform.IPlatformContextMenu"/>, and the menu of a
/// <see cref="Win32TrayIcon"/>.
/// </summary>
/// <remarks>
/// <para>
/// Each entry is one item, in order: a separator item for a separator, an item with a submenu for a submenu, a disabled
/// string item without a command for a header (Win32 menus have no header), and a string item otherwise. The text is the entry's text and, after a tab, its accelerator's text, which Windows shows
/// aligned at the end of the item; an <c>&amp;</c> is doubled so that the system shows it as it is instead of taking it
/// for a mnemonic. A check item has the system's check mark and a radio item its radio mark
/// (<c>MFT_RADIOCHECK</c>). In a right-to-left menu every item has <c>MFT_RIGHTORDER</c>, so that submenus cascade to
/// the left.
/// </para>
/// <para>
/// The menu is built without state, but for a header's, which stays disabled. Whether each other item is enabled, checked or selected is set when its menu is about
/// to show (<see cref="OnInitMenuPopup"/>, from the <c>WM_INITMENUPOPUP</c> Windows sends the owning window before it shows
/// the menu and each submenu), outside any tracking computation. Every item that can be chosen has its own command
/// identifier, the index of its entry plus one, which <see cref="Choose"/> turns back into the entry.
/// </para>
/// </remarks>
internal sealed unsafe class Win32ContextMenu : Win32MenuMessages, IDisposable
{
    private readonly Action<MenuEntry> _invoke;
    private readonly List<MenuEntry> _commands = []; // By command identifier minus one.
    private readonly List<Level> _levels = [];
    private readonly uint _order;
    private nint _menu;

    /// <summary>Builds the menu; <see cref="Handle"/> is zero if the system refused to create it.</summary>
    /// <param name="items">The entries.</param>
    /// <param name="rightToLeft">Whether submenus cascade to the left.</param>
    /// <param name="invoke">Called with the entry <see cref="Choose"/> finds.</param>
    internal Win32ContextMenu(MenuEntry[] items, bool rightToLeft, Action<MenuEntry> invoke)
    {
        _invoke = invoke;
        _order = rightToLeft ? User32.MFT_RIGHTORDER : 0;
        _menu = Build(items);
    }

    /// <summary>The menu's <c>HMENU</c>; zero once disposed or if it could not be created.</summary>
    internal nint Handle => _menu;

    /// <summary>Sets the enabled, checked and selected state of the items of <paramref name="menu"/>, if it is this menu or one of its submenus.</summary>
    internal override void OnInitMenuPopup(nint menu)
    {
        if (_menu == 0 || menu == 0)
            return;
        foreach (Level level in _levels)
        {
            if (level.Menu != menu)
                continue;
            MenuEntry[] entries = level.Entries;
            for (int i = 0; i < entries.Length; i++)
            {
                MenuEntry entry = entries[i];
                if (entry is MenuFlyoutSeparatorEntry or MenuFlyoutHeaderEntry)
                    continue; // A header stays disabled as it was built.
                uint state = entry.IsEnabled is { } enabled && !enabled() ? User32.MFS_DISABLED : 0;
                if (entry is ToggleMenuFlyoutItemEntry toggle ? toggle.IsChecked() : entry is RadioMenuFlyoutItemEntry radio && radio.IsSelected())
                    state |= User32.MFS_CHECKED;
                MENUITEMINFOW info = new() { Size = (uint)sizeof(MENUITEMINFOW), Mask = User32.MIIM_STATE, State = state };
                User32.SetMenuItemInfoW(menu, (uint)i, 1, &info);
            }

            return;
        }
    }

    /// <summary>
    /// Calls the invoke callback with the entry of a command identifier <c>TrackPopupMenuEx</c> returned; whether there
    /// was one. Does nothing once the menu is disposed.
    /// </summary>
    internal bool Choose(uint command)
    {
        if (_menu == 0 || command == 0 || command > (uint)_commands.Count)
            return false;
        _invoke(_commands[(int)command - 1]);
        return true;
    }

    /// <summary>Destroys the menu and its submenus.</summary>
    public void Dispose()
    {
        if (_menu == 0)
            return;
        User32.DestroyMenu(_menu);
        _menu = 0;
        _commands.Clear();
        _levels.Clear();
    }

    private nint Build(MenuEntry[] entries)
    {
        nint menu = User32.CreatePopupMenu();
        if (menu == 0)
            return 0;
        _levels.Add(new Level(menu, entries));
        for (int i = 0; i < entries.Length; i++)
        {
            MenuEntry entry = entries[i];
            MENUITEMINFOW info = new() { Size = (uint)sizeof(MENUITEMINFOW), Mask = User32.MIIM_FTYPE };
            if (entry is MenuFlyoutSeparatorEntry)
            {
                info.Type = User32.MFT_SEPARATOR | _order;
                User32.InsertMenuItemW(menu, (uint)i, 1, &info);
                continue;
            }

            info.Mask |= User32.MIIM_STRING;
            info.Type = User32.MFT_STRING | _order | (entry is RadioMenuFlyoutItemEntry ? User32.MFT_RADIOCHECK : 0);
            if (entry is MenuFlyoutHeaderEntry)
            {
                // Win32 menus have no header: a disabled item with no command, which the menu draws greyed and
                // TrackPopupMenuEx never returns, as menus written for Windows show a title among items.
                info.Mask |= User32.MIIM_STATE;
                info.State = User32.MFS_DISABLED;
            }
            else if (entry is MenuFlyoutSubItemEntry sub)
            {
                info.Mask |= User32.MIIM_SUBMENU;
                info.SubMenu = Build(sub.Items);
            }
            else
            {
                _commands.Add(entry);
                info.Mask |= User32.MIIM_ID;
                info.Id = (uint)_commands.Count;
            }

            string text = ItemText(entry.Text, entry.Accelerator);
            fixed (char* chars = text)
            {
                info.TypeData = chars;
                if (User32.InsertMenuItemW(menu, (uint)i, 1, &info) == 0 && info.SubMenu != 0)
                    User32.DestroyMenu(info.SubMenu); // Not attached, so not destroyed with the menu.
            }
        }

        return menu;
    }

    /// <summary>An item's text as Windows reads it: ampersands doubled, the accelerator's text after a tab.</summary>
    internal static string ItemText(string text, string? accelerator)
    {
        string item = text.Replace("&", "&&", StringComparison.Ordinal);
        return string.IsNullOrEmpty(accelerator) ? item : item + "\t" + accelerator.Replace("&", "&&", StringComparison.Ordinal);
    }

    private sealed class Level(nint menu, MenuEntry[] entries)
    {
        public nint Menu { get; } = menu;

        public MenuEntry[] Entries { get; } = entries;
    }
}
