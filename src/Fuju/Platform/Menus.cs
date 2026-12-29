namespace Fuju.Platform;

/// <summary>
/// The system's menu bar, set for the whole application (<see cref="SystemMenuBar"/>). A platform implements it
/// alongside <see cref="IPlatform"/> where the system has one; the core finds it by a type test, so an application that
/// never sets a menu bar keeps none of it.
/// </summary>
/// <remarks>
/// <para>
/// macOS implements it with the screen's menu bar: the application menu the platform creates comes first, then one
/// menu for each <see cref="MenuBarItem"/>. The other platforms do not implement it, and
/// <see cref="SystemMenuBar.Set(MenuBarItem[])"/> does nothing there.
/// </para>
/// <para>
/// Calls come on the UI thread. The platform reads the titles, accelerators and structure during the call, which is
/// tracked: the core calls again when what an entry's text read changes. It keeps the entries. A menu with an
/// <see cref="MenuBarItem.ItemsSource"/> or a submenu with an <see cref="MenuFlyoutSubItemEntry.ItemsSource"/> is
/// filled each time it is about to show, outside any tracking computation; the first also during the call, where its
/// accelerators are found. A platform that cannot fill a menu as it shows reads all entries during the call. It reads <see cref="MenuEntry.IsEnabled"/>, <see cref="MenuBarItem.IsEnabled"/>,
/// <see cref="ToggleMenuFlyoutItemEntry.IsChecked"/> and <see cref="RadioMenuFlyoutItemEntry.IsSelected"/> again each time a menu
/// is about to show or a key equivalent is looked up, outside any tracking computation. When the user chooses an
/// entry, it calls the <c>invoke</c> callback with that entry on the UI thread; the core runs the entry's action.
/// </para>
/// </remarks>
public interface IPlatformMenuBar
{
    /// <summary>Replaces the application's menus in the system's menu bar; an empty array leaves only the system's own.</summary>
    /// <param name="items">The menus, in order; the array the application passed.</param>
    /// <param name="invoke">Called with an entry the user chose (never a header, a separator or a submenu).</param>
    void SetMenuBar(MenuBarItem[] items, Action<MenuEntry> invoke);
}

/// <summary>
/// The system's context menu, shown over one window (<see cref="Modifiers.NativeContextMenu{T}(T, MenuEntry[])"/>). A
/// platform window implements it alongside <see cref="IPlatformWindow"/> where the system has one; the core finds it by
/// a type test and shows its own drawn menu when the window does not implement it or declines.
/// </summary>
/// <remarks>
/// <para>
/// macOS implements it with an <c>NSMenu</c> popped up in the window's view, Windows with a Win32 popup menu
/// (<c>TrackPopupMenuEx</c>). Linux does not implement it.
/// </para>
/// <para>
/// The core calls it from inside the handling of the request (a pointer or key event). The platform reads the entries'
/// titles, accelerators and structure during the call, and may show the menu after returning, from its own event loop,
/// so that the system's menu tracking does not run inside the event callback. It reads the enabled, checked and
/// selected state again whenever the menu updates, outside any tracking computation, and calls <c>invoke</c> on the UI
/// thread with the entry the user chose. Where the system menu takes the release of the press that opened it (on
/// macOS, which opens context menus on the press), the platform reports a <see cref="PointerEventKind.Cancel"/> for
/// the primary button to the window when the menu has closed, so that the core ends that press. Where context menus
/// open on the release of the secondary button (<see cref="IPlatform.OpensContextMenuOnRelease"/>), the menu has no
/// release of that press to take, and nothing is reported for it.
/// </para>
/// </remarks>
public interface IPlatformContextMenu
{
    /// <summary>Shows a context menu at a point of the window's content.</summary>
    /// <param name="items">The entries; the array the application passed.</param>
    /// <param name="position">Where the menu's top-start corner goes, in logical pixels relative to the window's content.</param>
    /// <param name="direction">
    /// The direction of the node the menu belongs to: <see cref="LayoutDirection.LeftToRight"/> or
    /// <see cref="LayoutDirection.RightToLeft"/>. It decides which corner is the start, and how the menu is laid out
    /// where the system lays out menus in either direction.
    /// </param>
    /// <param name="invoke">Called with an entry the user chose (never a header, a separator or a submenu).</param>
    /// <returns>Whether the platform shows the menu; <see langword="false"/> makes the core show its drawn menu.</returns>
    bool ShowContextMenu(MenuEntry[] items, Point position, LayoutDirection direction, Action<MenuEntry> invoke);
}
