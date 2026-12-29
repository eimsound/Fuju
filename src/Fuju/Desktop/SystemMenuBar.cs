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
/// submenus and accelerators are read when the bar is set, and again when state that an entry's text or the function of a
/// menu read changes. A menu or submenu made with a function is also made anew each time it opens; the accelerators in such
/// a submenu work once it has opened. An accelerator becomes the item's key equivalent, which the system shows
/// and handles (<c>Ctrl</c> is the primary modifier, Command on macOS, as <see cref="KeyModifiers.Primary"/> is;
/// <c>Control</c> names the Control key). Whether an item is enabled, checked or selected is read again each time a menu opens and each time
/// the system looks up a key equivalent. Icons are not shown. Setting the bar again replaces the application's menus;
/// setting it with no items leaves only the application menu.
/// </para>
/// <para>
/// On the other systems (Windows, Linux, iOS, Android and the web) <see cref="Set(MenuBarItem[])"/> does nothing and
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
    /// <summary>Whether the system of the running application has a menu bar that <see cref="Set(MenuBarItem[])"/> fills: <see langword="true"/> on macOS.</summary>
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
        Follow(platform, () => items);
    }

    /// <summary>
    /// Sets the application's menus in the system's menu bar from a tracked function, replacing those set before: the bar
    /// is set again whenever state the function read changes, as the drawn
    /// <see cref="UI.MenuBar(Func{IEnumerable{MenuBarItem}}, Func{MenuBarItem, object}?)"/> follows it.
    /// </summary>
    /// <param name="items">The menus, in order; tracked. It is followed until the bar is set again or the scope of the calling code ends.</param>
    /// <exception cref="InvalidOperationException">No application is running and no window's code is running.</exception>
    public static void Set(Func<IEnumerable<MenuBarItem>> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        IPlatform platform = Platform ??
            throw new InvalidOperationException("SystemMenuBar.Set is called while the application runs, on the UI thread.");
        Follow(platform, () => [.. items()]);
    }

    private static Effect? s_following;

    /// <summary>Gives the platform the menus, again when the function that makes them or an entry's text, both read while the platform builds them, changes.</summary>
    private static void Follow(IPlatform platform, Func<MenuBarItem[]> items)
    {
        s_following?.Dispose();
        s_following = null;
        if (platform is not IPlatformMenuBar bar)
            return;
        Action<MenuEntry> invoke = new Actions(Scope.Current).Invoke;
        s_following = Effect.Start(() => bar.SetMenuBar(items(), invoke));
    }

    private static IPlatform? Platform => App.RunningPlatform ?? WindowHost.Ambient?.Platform ?? UIDispatcher.Current?.Platform;

    /// <summary>Runs a chosen entry's action in the scope of the code that set the bar.</summary>
    private sealed class Actions(Scope? scope)
    {
        public void Invoke(MenuEntry entry) => MenuBehaviour.InvokeIn(scope, null, entry);
    }
}
