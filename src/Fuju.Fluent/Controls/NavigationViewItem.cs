using System.Runtime.CompilerServices;
using Fuju.Graphics;

namespace Fuju.Fluent;

/// <summary>
/// Base class for entries in a <see cref="NavigationViewNode"/>: an item, a section header, or a separator.
/// </summary>
/// <remarks>
/// <c>.ItemContainer(...)</c> changes the node the view makes for the entry with any modifier: an item's row or tab, a
/// header's or a separator's node. The pane makes a row when it comes near view and drops it when it leaves, and makes one
/// that is not shown to learn whether an item out of view is enabled, so the function should do nothing but change the
/// node it is given.
/// </remarks>
public abstract class NavigationEntry : IItemEntry
{
    private protected NavigationEntry()
    {
    }

    /// <inheritdoc/>
    public Action<Node>? ConfigureContainer { get; set; }
}

/// <summary>A selectable navigation destination (optionally containing nested child items) in a <see cref="NavigationViewNode"/>.</summary>
public sealed class NavigationViewItem : NavigationEntry
{
    /// <summary>Creates a navigation item.</summary>
    /// <param name="key">The unique key identifying this destination.</param>
    /// <param name="label">The label: a text, fixed or tracked, or any content. Content needs a name to be found by typing.</param>
    /// <param name="icon">Optional 16 px icon.</param>
    /// <param name="badge">Optional <see cref="InfoBadgeNode"/> displayed at the trailing end of the item.</param>
    /// <param name="isEnabled">Optional tracked predicate controlling whether the item is enabled.</param>
    /// <param name="children">Optional nested child navigation items.</param>
    [OverloadResolutionPriority(1)] // A badge left out, or null, is this one's.
    public NavigationViewItem(
        string key,
        ContentSlot label,
        IconSlot? icon = null,
        InfoBadgeNode? badge = null,
        Func<bool>? isEnabled = null,
        params NavigationViewItem[] children)
        : this(key, label, icon, badgeContent: null, isEnabled, children, isKeyed: true) => Badge = badge;

    /// <summary>Creates a navigation item with any content as its badge, made anew for each row that shows it.</summary>
    /// <param name="key">The unique key identifying this destination.</param>
    /// <param name="label">The label: a text, fixed or tracked, or any content. Content needs a name to be found by typing.</param>
    /// <param name="icon">Optional 16 px icon.</param>
    /// <param name="badge">Content displayed at the trailing end of the item.</param>
    /// <param name="isEnabled">Optional tracked predicate controlling whether the item is enabled.</param>
    /// <param name="children">Optional nested child navigation items.</param>
    public NavigationViewItem(
        string key,
        ContentSlot label,
        IconSlot? icon,
        ContentSlot? badge,
        Func<bool>? isEnabled = null,
        params NavigationViewItem[] children)
        : this(key, label, icon, badge, isEnabled, children, isKeyed: true)
    {
    }

    /// <summary>
    /// Creates a navigation item without a key, for a view over the application's own items, which takes the key and the
    /// children from those.
    /// </summary>
    /// <param name="label">The label: a text, fixed or tracked, or any content. Content needs a name to be found by typing.</param>
    /// <param name="icon">Optional 16 px icon.</param>
    /// <param name="badge">Optional content displayed at the trailing end of the item, such as an <see cref="InfoBadgeNode"/>.</param>
    /// <param name="isEnabled">Optional tracked predicate controlling whether the item is enabled.</param>
    public NavigationViewItem(ContentSlot label, IconSlot? icon = null, ContentSlot? badge = null, Func<bool>? isEnabled = null)
        : this("", label, icon, badge, isEnabled, [], isKeyed: false)
    {
    }

    private NavigationViewItem(string key, ContentSlot label, IconSlot? icon, ContentSlot? badgeContent, Func<bool>? isEnabled,
        NavigationViewItem[] children, bool isKeyed)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(children);
        Key = key;
        IsKeyed = isKeyed;
        LabelContent = label;
        IconContent = icon;
        BadgeContent = badgeContent;
        IsEnabled = isEnabled;
        Children = children.Length == 0 ? null : children;
    }

    /// <summary>The unique key identifying this destination; empty for an item made without one.</summary>
    public string Key { get; }

    /// <summary>The label's text, or its name if it is content; empty for content without a name. Tracked where the text is.</summary>
    public string Label => LabelContent.Name ?? "";

    /// <summary>The label.</summary>
    public ContentSlot LabelContent { get; }

    /// <summary>The path of the 16 px icon, or <see langword="null"/> for none and for an icon that is not a path.</summary>
    public VectorPath? Icon => IconContent?.Path;

    /// <summary>The optional 16 px icon.</summary>
    public IconSlot? IconContent { get; }

    /// <summary>The optional badge node shown at the trailing edge of the item, when it was given as a node.</summary>
    public InfoBadgeNode? Badge { get; }

    /// <summary>The optional content shown at the trailing edge of the item, when it was given as content.</summary>
    public ContentSlot? BadgeContent { get; }

    /// <summary>What the item shows in place of its icon, label and badge, or <see langword="null"/>. Set with <c>.RowContent(...)</c>.</summary>
    public ContentSlot? RowContent { get; internal set; }

    /// <summary>Nested child items under this item, or <see langword="null"/> if none.</summary>
    public NavigationViewItem[]? Children { get; }

    /// <summary>Whether the item is enabled; tracked. <see langword="null"/> for always enabled.</summary>
    public Func<bool>? IsEnabled { get; }

    internal bool IsKeyed { get; }
}

/// <summary>A section heading separating groups of items in a <see cref="NavigationViewNode"/>.</summary>
public sealed class NavigationViewItemHeader : NavigationEntry
{
    /// <summary>Creates a navigation section header.</summary>
    /// <param name="title">The section heading: a text, fixed or tracked, or any content.</param>
    public NavigationViewItemHeader(ContentSlot title)
    {
        ArgumentNullException.ThrowIfNull(title);
        TitleContent = title;
    }

    /// <summary>The section heading's text, or its name if it is content; empty for content without a name. Tracked where the text is.</summary>
    public string Title => TitleContent.Name ?? "";

    /// <summary>The section heading.</summary>
    public ContentSlot TitleContent { get; }
}

/// <summary>A divider line separating groups of items in a <see cref="NavigationViewNode"/>.</summary>
public sealed class NavigationViewItemSeparator : NavigationEntry
{
    /// <summary>Creates a navigation separator.</summary>
    public NavigationViewItemSeparator()
    {
    }
}

public static partial class FluentUI
{
    /// <summary>A selectable item for <see cref="NavigationViewNode"/>.</summary>
    /// <param name="key">The unique key identifying this item.</param>
    /// <param name="label">The label: a text, fixed or tracked, or any content (<c>UI.Slot(...)</c>, with a name for it to be found by typing).</param>
    /// <param name="icon">Optional 16 px icon.</param>
    /// <param name="badge">Optional <see cref="InfoBadgeNode"/> displayed at the trailing end of the item.</param>
    /// <param name="isEnabled">Optional tracked predicate controlling whether the item is enabled.</param>
    /// <param name="children">Optional nested child items.</param>
    [OverloadResolutionPriority(1)] // A badge left out, or null, is this one's.
    public static NavigationViewItem NavigationViewItem(
        string key,
        ContentSlot label,
        IconSlot? icon = null,
        InfoBadgeNode? badge = null,
        Func<bool>? isEnabled = null,
        params NavigationViewItem[] children) => new(key, label, icon, badge, isEnabled, children);

    /// <summary>A selectable item with any content as its badge, made anew for each row that shows it.</summary>
    /// <param name="key">The unique key identifying this item.</param>
    /// <param name="label">The label: a text, fixed or tracked, or any content (<c>UI.Slot(...)</c>, with a name for it to be found by typing).</param>
    /// <param name="icon">Optional 16 px icon.</param>
    /// <param name="badge">Content displayed at the trailing end of the item.</param>
    /// <param name="isEnabled">Optional tracked predicate controlling whether the item is enabled.</param>
    /// <param name="children">Optional nested child items.</param>
    public static NavigationViewItem NavigationViewItem(
        string key,
        ContentSlot label,
        IconSlot? icon,
        ContentSlot? badge,
        Func<bool>? isEnabled = null,
        params NavigationViewItem[] children) => new(key, label, icon, badge, isEnabled, children);

    /// <summary>
    /// An item without a key, for a navigation view over the application's own items, which takes the key and the children
    /// from those.
    /// </summary>
    /// <param name="label">The label: a text, fixed or tracked, or any content (<c>UI.Slot(...)</c>, with a name for it to be found by typing).</param>
    /// <param name="icon">Optional 16 px icon.</param>
    /// <param name="badge">Optional content displayed at the trailing end of the item, such as an <see cref="InfoBadgeNode"/>.</param>
    /// <param name="isEnabled">Optional tracked predicate controlling whether the item is enabled.</param>
    public static NavigationViewItem NavigationViewItem(ContentSlot label, IconSlot? icon = null, ContentSlot? badge = null, Func<bool>? isEnabled = null) =>
        new(label, icon, badge, isEnabled);

    /// <summary>A section heading for <see cref="NavigationViewNode"/>.</summary>
    /// <param name="title">The heading: a text, fixed or tracked, or any content.</param>
    public static NavigationViewItemHeader NavigationViewItemHeader(ContentSlot title)
    {
        ArgumentNullException.ThrowIfNull(title);
        return new NavigationViewItemHeader(title);
    }

    /// <summary>A horizontal (or vertical in top mode) divider line for <see cref="NavigationViewNode"/>.</summary>
    public static NavigationViewItemSeparator NavigationViewItemSeparator() => new();
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Shows content of the application's own in the item's row (its tab, in top mode) in place of the icon, the label and
    /// the badge: a person's picture with two lines, a meter, a field.
    /// </summary>
    /// <remarks>
    /// The view keeps the rest: the row's background and states, the selection indicator, the indentation and the chevron
    /// of an item with children, the keyboard, and what assistive technologies are told, for which the label stays the
    /// item's name (also its tooltip, and its text in a menu and for typing to it). The row is at least as high as others
    /// and grows with the content, which is laid out for the open pane, so that it does not change while the pane moves.
    /// In the compact strip the item's icon takes its place or, for an item without one, as much of the content's start as
    /// fits: 16 px of it, where the icons are.
    /// </remarks>
    /// <param name="item">The item.</param>
    /// <param name="content">Creates the content, for each row that shows it.</param>
    public static NavigationViewItem RowContent(this NavigationViewItem item, Func<Node> content)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(content);
        item.RowContent = content;
        return item;
    }
}
