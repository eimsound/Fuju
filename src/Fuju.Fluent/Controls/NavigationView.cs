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

public static partial class FluentUI
{
    /// <summary>A selectable item for <see cref="NavigationView"/>.</summary>
    /// <param name="key">The unique key identifying this item.</param>
    /// <param name="label">The display label.</param>
    /// <param name="icon">Optional 16 px icon path.</param>
    /// <param name="badge">Optional <see cref="InfoBadgeNode"/> displayed at the trailing end of the item.</param>
    /// <param name="isEnabled">Optional tracked predicate controlling whether the item is enabled.</param>
    /// <param name="children">Optional nested child items.</param>
    public static NavigationViewItem NavigationViewItem(
        string key,
        string label,
        VectorPath? icon = null,
        InfoBadgeNode? badge = null,
        Func<bool>? isEnabled = null,
        params NavigationViewItem[] children)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(children);
        return new NavigationViewItem(key, label, icon, badge, isEnabled, children);
    }

    /// <summary>A section heading for <see cref="NavigationView"/>.</summary>
    /// <param name="title">The heading text.</param>
    public static NavigationViewItemHeader NavigationViewItemHeader(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        return new NavigationViewItemHeader(title);
    }

    /// <summary>A horizontal (or vertical in top mode) divider line for <see cref="NavigationView"/>.</summary>
    public static NavigationViewItemSeparator NavigationViewItemSeparator() => new();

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
    /// expand and collapse an item with children).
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
        return new NavigationViewNode(
            selectedKey, select, items, content, footerItems,
            showBackButton, onBack, isBackEnabled, showSettings, settingsKey,
            paneMode, paneHeader, autoSuggestBox, compactThreshold, expandedThreshold);
    }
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
}
