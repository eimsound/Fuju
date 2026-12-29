using Fuju.Graphics;

namespace Fuju.Fluent;

/// <summary>
/// Base class for entries in a <see cref="NavigationViewNode"/>: an item, a section header, or a separator.
/// </summary>
public abstract class NavigationEntry
{
    private protected NavigationEntry()
    {
    }
}

/// <summary>A selectable navigation destination (optionally containing nested child items) in a <see cref="NavigationViewNode"/>.</summary>
public sealed class NavigationViewItem : NavigationEntry
{
    /// <summary>Creates a navigation item.</summary>
    /// <param name="key">The unique key identifying this destination.</param>
    /// <param name="label">The display label.</param>
    /// <param name="icon">Optional 16 px icon path.</param>
    /// <param name="badge">Optional <see cref="InfoBadgeNode"/> displayed at the trailing end of the item.</param>
    /// <param name="isEnabled">Optional tracked predicate controlling whether the item is enabled.</param>
    /// <param name="children">Optional nested child navigation items.</param>
    public NavigationViewItem(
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
        Key = key;
        Label = label;
        Icon = icon;
        Badge = badge;
        IsEnabled = isEnabled;
        Children = children.Length == 0 ? null : children;
    }

    /// <summary>The unique key identifying this destination.</summary>
    public string Key { get; }

    /// <summary>The display label.</summary>
    public string Label { get; }

    /// <summary>The optional 16 px icon path.</summary>
    public VectorPath? Icon { get; }

    /// <summary>The optional badge node shown at the trailing edge of the item.</summary>
    public InfoBadgeNode? Badge { get; }

    /// <summary>Nested child items under this item, or <see langword="null"/> if none.</summary>
    public NavigationViewItem[]? Children { get; }

    /// <summary>Whether the item is enabled; tracked. <see langword="null"/> for always enabled.</summary>
    public Func<bool>? IsEnabled { get; }
}

/// <summary>A section heading separating groups of items in a <see cref="NavigationViewNode"/>.</summary>
public sealed class NavigationViewItemHeader : NavigationEntry
{
    /// <summary>Creates a navigation section header.</summary>
    /// <param name="title">The section heading text.</param>
    public NavigationViewItemHeader(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        Title = title;
    }

    /// <summary>The section heading text.</summary>
    public string Title { get; }
}

/// <summary>A divider line separating groups of items in a <see cref="NavigationViewNode"/>.</summary>
public sealed class NavigationViewItemSeparator : NavigationEntry
{
    /// <summary>Creates a navigation separator.</summary>
    public NavigationViewItemSeparator()
    {
    }
}
