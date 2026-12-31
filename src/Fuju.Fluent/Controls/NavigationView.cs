using Fuju.Accessibility;
using Fuju.Graphics;

namespace Fuju.Fluent;

/// <summary>How a <see cref="NavigationViewNode"/> arranges and adapts its navigation pane.</summary>
public enum NavigationPaneMode : byte
{
    /// <summary>Adapts automatically between expanded, compact, and minimal left panes based on available width.</summary>
    Auto,

    /// <summary>Always displays the navigation pane on the start side, toggling inline between expanded and compact.</summary>
    Left,

    /// <summary>Displays a compact icon-only pane on the start side that opens as an expanded overlay pane when toggled.</summary>
    LeftCompact,

    /// <summary>Displays top-level navigation items in a horizontal bar above the content.</summary>
    Top,
}

/// <summary>How the pane of a <see cref="NavigationViewNode"/> is shown (<see cref="NavigationViewNode.DisplayMode"/>).</summary>
public enum NavigationViewDisplayMode : byte
{
    /// <summary>Hidden while closed, it opens over the page.</summary>
    Minimal,

    /// <summary>A strip of icons beside the page while closed, it opens over the page.</summary>
    Compact,

    /// <summary>Beside the page, open or as a strip of icons.</summary>
    Expanded,
}

public static partial class FluentUI
{
    /// <summary>
    /// A responsive navigation shell with collapsible pane, optional top mode, nested items, animated selection
    /// indicator, footer items, optional back and settings entries, and content frame: WinUI's <c>NavigationView</c>.
    /// </summary>
    /// <remarks>
    /// Accessibility: the pane is a navigation landmark, named by <c>.PaneAccessibleName(...)</c>. Its items, and the footer's, are each a list box of options,
    /// the current page selected, or a tree of items with their level and expanded state when some have children; in top
    /// mode they are tabs, as WinUI's are. Each item has its position among its siblings. The keyboard is that of those
    /// widgets: the items, and the footer's, are each one <c>Tab</c> stop, on the selected item. The arrow keys go through
    /// the items and on into the footer's, <c>Home</c> and <c>End</c> to the first and last of either (right and left also
    /// expand and collapse an item with children), and in the pane typing goes to the item whose label starts with what is
    /// typed.
    /// <para>
    /// The pane makes rows only for the entries near view, however many there are. In top mode the items that do not fit
    /// are in the menu of a button after them; the selected one stays in the bar.
    /// </para>
    /// <para>
    /// The pane's own toggle button gives way to one elsewhere with <c>.PaneToggleButtonVisible(false)</c> and
    /// <see cref="NavigationViewNode.TogglePane"/>, which a <c>TitleBar</c> takes as its
    /// <c>onPaneToggle</c>. The open pane is 280 px wide unless <c>.OpenPaneLength(...)</c> says otherwise, and the
    /// user resizes it once it is <c>.PaneResizable(...)</c>.
    /// </para>
    /// </remarks>
    /// <param name="selectedKey">Returns the currently selected item key; tracked.</param>
    /// <param name="select">Called when an item is selected with its key.</param>
    /// <param name="items">The primary navigation entries.</param>
    /// <param name="content">Creates the page content for the active selection; evaluated inside a <see cref="DynamicNode"/>.</param>
    /// <param name="footerItems">Optional entries pinned at the bottom (or end in top mode).</param>
    /// <param name="showBackButton">Whether to show the back button.</param>
    /// <param name="onBack">Called when the back button is clicked; disabled when <see langword="null"/> unless <paramref name="isBackEnabled"/> says otherwise.</param>
    /// <param name="showSettings">Whether to append a localized Settings item pinned to the footer.</param>
    /// <param name="settingsKey">The key used when the Settings item is selected.</param>
    /// <param name="paneMode">How the navigation pane behaves and adapts to width.</param>
    /// <param name="paneHeader">Optional custom header content placed beside the pane toggle button.</param>
    /// <param name="autoSuggestBox">Optional search/suggest box shown when the pane is expanded or in top mode.</param>
    /// <param name="compactThreshold">Minimum width (in logical pixels) for compact mode in <see cref="NavigationPaneMode.Auto"/>; below this uses minimal mode.</param>
    /// <param name="expandedThreshold">Minimum width (in logical pixels) for expanded mode in <see cref="NavigationPaneMode.Auto"/>.</param>
    /// <param name="isBackEnabled">Optional tracked predicate controlling whether the back button is enabled.</param>
    public static NavigationViewNode NavigationView(
        Func<string?> selectedKey,
        Action<string> select,
        NavigationEntry[] items,
        Func<Node> content,
        NavigationEntry[]? footerItems = null,
        bool showBackButton = false,
        Action? onBack = null,
        bool showSettings = false,
        string settingsKey = "settings",
        NavigationPaneMode paneMode = NavigationPaneMode.Auto,
        Node? paneHeader = null,
        Node? autoSuggestBox = null,
        float compactThreshold = 640,
        float expandedThreshold = 1008,
        Func<bool>? isBackEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(selectedKey);
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(settingsKey);
        ArgumentOutOfRangeException.ThrowIfNegative(compactThreshold);
        ArgumentOutOfRangeException.ThrowIfLessThan(expandedThreshold, compactThreshold);
        NavigationViewItem? settings = showSettings ? SettingsItem(settingsKey) : null;
        return new NavigationViewNode(
            new NavFixedSource(items, footerItems ?? [], settings), settings, selectedKey, key => select((string)key), content,
            showBackButton, onBack, isBackEnabled, paneMode, paneHeader, autoSuggestBox, compactThreshold, expandedThreshold);
    }

    /// <summary>
    /// A navigation view over the application's own items, which follows them as they change: each has a key, which is
    /// also what is selected, and a function that says what it looks like.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An item that stays, by its key, keeps its row with the focus in it and whether it is open; one that goes gives
    /// focus to the one in its place. What <paramref name="item"/> reads is tracked for each row, and so are the texts, the
    /// badge and the enabled state inside the entry it returns, which change without the rest being made again. It is
    /// called for the rows near view and, for an entry out of view, when a key or an assistive technology needs to know
    /// what it is, so it should do nothing but describe the item.
    /// </para>
    /// <para>
    /// Without <paramref name="hasChildren"/>, <paramref name="children"/> is called for each row to see whether there are
    /// any, and through all levels to find the item a selected item not seen so far is under; the hierarchy must be finite.
    /// With it, children are read when their item opens, and until then a selected item among them shows on the item it is under
    /// only if <see cref="FluentModifiers.ItemPath{TKey}"/> says which that is.
    /// </para>
    /// <para>The rest is as for a view made from arrays.</para>
    /// </remarks>
    /// <typeparam name="T">The application's item type; one type for items, headers and separators, whose entry <paramref name="item"/> chooses.</typeparam>
    /// <typeparam name="TKey">The key type.</typeparam>
    /// <param name="selectedKey">Returns the key of the selected item; tracked.</param>
    /// <param name="select">Called with the key of an item the user selects.</param>
    /// <param name="items">The items of the pane; tracked.</param>
    /// <param name="key">Identifies an item across changes. Keys are unique in the whole view, headers' and separators' too.</param>
    /// <param name="item">Makes the entry for an item: a <c>NavigationViewItem</c> without a key, a header or a separator.</param>
    /// <param name="content">Creates the page content for the active selection; evaluated inside a <see cref="DynamicNode"/>.</param>
    /// <param name="children">The items under an item, or <see langword="null"/> or none; tracked. Without it no item has any.</param>
    /// <param name="hasChildren">Whether an item has others under it, so that they are read only as it opens; tracked.</param>
    /// <param name="footerItems">Optional items pinned at the bottom (or end in top mode); tracked.</param>
    /// <param name="showBackButton">Whether to show the back button.</param>
    /// <param name="onBack">Called when the back button is clicked; disabled when <see langword="null"/> unless <paramref name="isBackEnabled"/> says otherwise.</param>
    /// <param name="showSettings">Whether to append a localized Settings item pinned to the footer.</param>
    /// <param name="settingsKey">The key of the Settings item; needed with <paramref name="showSettings"/>.</param>
    /// <param name="paneMode">How the navigation pane behaves and adapts to width.</param>
    /// <param name="paneHeader">Optional custom header content placed beside the pane toggle button.</param>
    /// <param name="autoSuggestBox">Optional search/suggest box shown when the pane is expanded or in top mode.</param>
    /// <param name="compactThreshold">Minimum width (in logical pixels) for compact mode in <see cref="NavigationPaneMode.Auto"/>; below this uses minimal mode.</param>
    /// <param name="expandedThreshold">Minimum width (in logical pixels) for expanded mode in <see cref="NavigationPaneMode.Auto"/>.</param>
    /// <param name="isBackEnabled">Optional tracked predicate controlling whether the back button is enabled.</param>
    public static NavigationViewNode NavigationView<T, TKey>(
        Func<TKey?> selectedKey,
        Action<TKey> select,
        Func<IEnumerable<T>> items,
        Func<T, TKey> key,
        Func<T, NavigationEntry> item,
        Func<Node> content,
        Func<T, IEnumerable<T>?>? children = null,
        Func<T, bool>? hasChildren = null,
        Func<IEnumerable<T>>? footerItems = null,
        bool showBackButton = false,
        Action? onBack = null,
        bool showSettings = false,
        TKey? settingsKey = default,
        NavigationPaneMode paneMode = NavigationPaneMode.Auto,
        Node? paneHeader = null,
        Node? autoSuggestBox = null,
        float compactThreshold = 640,
        float expandedThreshold = 1008,
        Func<bool>? isBackEnabled = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(selectedKey);
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentOutOfRangeException.ThrowIfNegative(compactThreshold);
        ArgumentOutOfRangeException.ThrowIfLessThan(expandedThreshold, compactThreshold);
        if (showSettings)
            ArgumentNullException.ThrowIfNull(settingsKey);
        NavigationViewItem? settings = showSettings ? SettingsItem("") : null;
        return new NavigationViewNode(
            new NavSource<T, TKey>(items, key, item, children, hasChildren, footerItems, settings, settingsKey), settings,
            () => selectedKey(), k => select((TKey)k), content,
            showBackButton, onBack, isBackEnabled, paneMode, paneHeader, autoSuggestBox, compactThreshold, expandedThreshold);
    }

    private static NavigationViewItem SettingsItem(string key) =>
        new(key, (Func<string>)(static () => ControlStrings.Current.Settings), Glyphs.Settings);
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Sets whether the navigation view's pane shows its own toggle button. Without it the application opens and closes
    /// the pane with <see cref="NavigationViewNode.TogglePane"/>, from a title bar's pane button for one.
    /// </summary>
    [Modifier]
    public static NavigationViewNode PaneToggleButtonVisible(this NavigationViewNode node, bool visible)
    {
        node.IsPaneToggleButtonVisible = visible;
        return node;
    }

    /// <summary>Sets what assistive technologies call the navigation view's pane, a navigation landmark.</summary>
    [Modifier]
    public static NavigationViewNode PaneAccessibleName(this NavigationViewNode node, string? name)
    {
        node.PaneAccessibleName = name;
        return node;
    }

    /// <summary>Sets the width of the navigation view's open pane, in logical pixels.</summary>
    [Modifier]
    public static NavigationViewNode OpenPaneLength(this NavigationViewNode node, float length)
    {
        node.OpenPaneLength = length;
        return node;
    }

    /// <summary>
    /// Lets the user resize the navigation view's open pane by dragging its end edge, or with the arrow keys on it,
    /// between two widths in logical pixels; see <see cref="NavigationViewNode.MakePaneResizable"/>.
    /// </summary>
    public static NavigationViewNode PaneResizable(this NavigationViewNode node, float minimumLength = 200, float maximumLength = 480)
    {
        node.MakePaneResizable(minimumLength, maximumLength);
        return node;
    }

    /// <summary>
    /// Dims the page while the navigation view's pane lies open over it, in compact and minimal mode; see
    /// <see cref="NavigationViewNode.DimContentInOverlay"/>.
    /// </summary>
    [Modifier]
    public static NavigationViewNode DimContentInOverlay(this NavigationViewNode node, bool dim = true)
    {
        node.DimContentInOverlay = dim;
        return node;
    }

    /// <summary>
    /// Says which items of a navigation view with a <c>hasChildren</c> function another is under, so that a selected item
    /// shows there while they are closed; see <see cref="NavigationViewNode.SetItemPath"/>.
    /// </summary>
    /// <param name="node">The navigation view.</param>
    /// <param name="path">The keys of the items an item is under, the outermost first; tracked.</param>
    /// <example><c>.ItemPath&lt;string&gt;(id =&gt; Folders.AncestorsOf(id))</c></example>
    public static NavigationViewNode ItemPath<TKey>(this NavigationViewNode node, Func<TKey, IEnumerable<TKey>> path)
        where TKey : notnull
    {
        node.SetItemPath(path);
        return node;
    }

    /// <summary>
    /// Keeps whether the navigation view's pane is open, while it stands beside the page, where the application says; see
    /// <see cref="NavigationViewNode.BindPaneOpen"/>.
    /// </summary>
    /// <param name="node">The navigation view.</param>
    /// <param name="isOpen">Reads whether the pane is open; tracked.</param>
    /// <param name="setOpen">Writes it when the user opens or closes the pane.</param>
    public static NavigationViewNode PaneOpen(this NavigationViewNode node, Func<bool> isOpen, Action<bool> setOpen)
    {
        node.BindPaneOpen(isOpen, setOpen);
        return node;
    }
}
