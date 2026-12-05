using Fuju.Platform;

namespace Fuju;

/// <summary>
/// The application's menus in the system's menu bar: on macOS, the menu bar at the top of the screen.
/// </summary>
/// <remarks>
/// <para>
/// <c>SystemMenuBar.Set(MenuBarItem("File", MenuFlyoutItem("Open…", Open, accelerator: "Ctrl+O")), ...)</c>
/// </para>
/// <para>
/// The menus are described with the same entries as the drawn <see cref="UI.MenuBar(Fuju.MenuBarItem[])"/>. On macOS the
/// application menu (with Quit) stays first and the application's menus follow it. Titles, separators, headers (AppKit's section headers),
/// submenus and accelerators are read when the bar is set; an accelerator becomes the item's key equivalent, which the system shows
/// and handles (<c>Ctrl</c> is the primary modifier, Command on macOS, as <see cref="KeyModifiers.Primary"/> is;
/// <c>Control</c> names the Control key). Whether an item is enabled, checked or selected is read again each time a menu opens and each time
/// the system looks up a key equivalent. Icons are not shown. Setting the bar again replaces the application's menus;
/// setting it with no items leaves only the application menu.
/// </para>
/// <para>
/// On Windows and Linux, which have no menu bar of the system's own, <see cref="Set"/> does nothing and
/// <see cref="IsSupported"/> is <see langword="false"/>. There an application shows the drawn
/// <see cref="UI.MenuBar(Fuju.MenuBarItem[])"/> with the same items in its window when <see cref="IsSupported"/> is
/// <see langword="false"/>, so the menus are described once for every system.
/// </para>
/// <para>
/// Call it on the UI thread while the application runs: in <see cref="App"/>'s <c>OnStarted</c>, or from any
/// component's code. A chosen item's action runs on the UI thread in the scope of the code that set the bar, as a
/// drawn menu's does in the scope of the code that attached it: set in <c>OnStarted</c>, the main window's, so that a
/// <see cref="FilePicker"/> it opens belongs to the main window. Once that scope has gone, actions run outside every
/// window's code.
/// </para>
/// </remarks>
public static class SystemMenuBar
{
    /// <summary>Whether the system of the running application has a menu bar that <see cref="Set"/> fills: <see langword="true"/> on macOS.</summary>
    /// <remarks><see langword="false"/> while no application runs.</remarks>
    public static bool IsSupported => Platform is IPlatformMenuBar;

    /// <summary>Sets the application's menus in the system's menu bar, replacing those set before.</summary>
    /// <param name="items">The menus, in order; none to remove the application's menus.</param>
    /// <exception cref="InvalidOperationException">No application is running and no window's code is running.</exception>
    public static void Set(params MenuBarItem[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        for (int i = 0; i < items.Length; i++)
            ArgumentNullException.ThrowIfNull(items[i], nameof(items));
        IPlatform platform = Platform ??
            throw new InvalidOperationException("SystemMenuBar.Set is called while the application runs, on the UI thread.");
        if (platform is IPlatformMenuBar bar)
            bar.SetMenuBar(items, new Actions(Scope.Current).Invoke);
    }

    private static IPlatform? Platform => App.RunningPlatform ?? WindowHost.Ambient?.Platform ?? UIDispatcher.Current?.Platform;

    /// <summary>Runs a chosen entry's action in the scope of the code that set the bar.</summary>
    private sealed class Actions(Scope? scope)
    {
        public void Invoke(MenuEntry entry) => MenuBehaviour.InvokeIn(scope, null, entry);
    }
}
