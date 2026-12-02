namespace Gallery;

/// <summary>The groups of the navigation pane, in the order they are shown.</summary>
public enum PageGroup
{
    /// <summary>The start page.</summary>
    Overview,

    /// <summary>Buttons, check boxes, radio buttons, toggles, sliders.</summary>
    BasicInput,

    /// <summary>Text fields, text areas, password boxes, rich and selectable text.</summary>
    Text,

    /// <summary>Tables, trees and lazy lists.</summary>
    Collections,

    /// <summary>Tabs, menus, the split panel, the expander.</summary>
    Navigation,

    /// <summary>Progress, info bars, toasts, tooltips.</summary>
    Status,

    /// <summary>Flyouts, combo boxes, dialogs and popups.</summary>
    Overlays,

    /// <summary>Images, SVG, icons and vector paths.</summary>
    Media,

    /// <summary>Rows, columns, grids, wrapping, scrolling, sizing, direction.</summary>
    Layout,

    /// <summary>Tokens, state styles, themes, a custom control family.</summary>
    Styling,

    /// <summary>Transitions, enter and exit, animated values, springs, keyframes.</summary>
    Motion,

    /// <summary>Second windows, title bars, backdrops, window state.</summary>
    Windows,

    /// <summary>File dialogs, drag and drop.</summary>
    Desktop,

    /// <summary>Commands, resources, awaiting, inboxes.</summary>
    Async,

    /// <summary>Names, live regions, the semantic tree.</summary>
    Accessibility,

    /// <summary>The gallery's settings.</summary>
    Settings,
}

/// <summary>Marks a component as a page of the gallery; the generated <c>PageRegistry.All</c> lists every such page.</summary>
/// <param name="id">The page's identifier, used by navigation, search and settings.</param>
/// <param name="title">The page's title in the navigation pane and its header.</param>
/// <param name="group">The navigation group it belongs to.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class GalleryPageAttribute(string id, string title, PageGroup group) : Attribute
{
    /// <summary>The identifier.</summary>
    public string Id { get; } = id;

    /// <summary>The title.</summary>
    public string Title { get; } = title;

    /// <summary>The group.</summary>
    public PageGroup Group { get; } = group;

    /// <summary>One sentence under the title.</summary>
    public string? Description { get; set; }

    /// <summary>More words search finds the page by, separated by spaces.</summary>
    public string? Keywords { get; set; }

    /// <summary>The name of the page's icon in <c>FluentIcons</c> (write <c>nameof(FluentIcons.Button20Regular)</c>).</summary>
    public string? Icon { get; set; }

    /// <summary>The page's place within its group; pages with the same order are sorted by title.</summary>
    public int Order { get; set; }
}

/// <summary>
/// Marks a component as an example: the generator gives it <see cref="IExample.SourceCode"/>, its own source text, which
/// the page shows beside it. The class must be <c>partial</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ExampleAttribute : Attribute
{
}

/// <summary>An example whose source text the generator supplies.</summary>
public interface IExample
{
    /// <summary>The class's source as written, without its <c>[Example]</c> attribute.</summary>
    static abstract string SourceCode { get; }
}

/// <summary>A page of the gallery, as the registry lists it.</summary>
/// <param name="Id">The identifier.</param>
/// <param name="Title">The title.</param>
/// <param name="Group">The navigation group.</param>
/// <param name="Description">One sentence under the title.</param>
/// <param name="Keywords">More words search finds it by.</param>
/// <param name="Icon">Its icon, or <see langword="null"/>.</param>
/// <param name="Create">Creates the page.</param>
public sealed record PageInfo(string Id, string Title, PageGroup Group, string? Description, string? Keywords, Func<VectorPath>? Icon, Func<Node> Create)
{
    /// <summary>Whether search text finds this page: every word of it is in the title, the keywords or the group.</summary>
    public bool Matches(string search)
    {
        foreach (string word in search.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!Title.Contains(word, StringComparison.OrdinalIgnoreCase)
                && !(Keywords?.Contains(word, StringComparison.OrdinalIgnoreCase) ?? false)
                && !Id.Contains(word, StringComparison.OrdinalIgnoreCase)
                && !Groups.Title(Group).Contains(word, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }
}

/// <summary>Finding pages.</summary>
internal static partial class PageRegistry
{
    /// <summary>The page with an identifier, or <see langword="null"/>.</summary>
    public static PageInfo? Find(string? id)
    {
        foreach (PageInfo page in All)
        {
            if (page.Id == id)
                return page;
        }

        return null;
    }
}

/// <summary>The titles of the navigation groups.</summary>
public static class Groups
{
    /// <summary>The title of a group as the navigation pane shows it.</summary>
    public static string Title(PageGroup group) => group switch
    {
        PageGroup.Overview => "Overview",
        PageGroup.BasicInput => "Basic input",
        PageGroup.Text => "Text",
        PageGroup.Collections => "Collections",
        PageGroup.Navigation => "Navigation",
        PageGroup.Status => "Status and information",
        PageGroup.Overlays => "Dialogs and flyouts",
        PageGroup.Media => "Media, icons and paths",
        PageGroup.Layout => "Layout",
        PageGroup.Styling => "Styling and themes",
        PageGroup.Motion => "Motion",
        PageGroup.Windows => "Windows",
        PageGroup.Desktop => "Desktop integration",
        PageGroup.Async => "Asynchronous work",
        PageGroup.Accessibility => "Accessibility",
        PageGroup.Settings => "Settings",
        _ => "",
    };
}
