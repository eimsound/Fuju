using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("list-view", "List view", PageGroup.Collections, Icon = nameof(FluentIcons.TextBulletListSquare20Regular),
    Description = "WinUI's ListView built on the virtualized List: Fluent item visuals with accent selection pill, Single/Multiple/None selection modes, keyboard navigation, type-ahead, item invocation, and drag-and-drop reordering.",
    Keywords = "list listview items selection multiple single reorder drag drop horizontal typeahead")]
public sealed partial class ListViewPage : Component
{
    protected override Node Build() => Column(
            Example<SelectionAndInvoke>("list-view-selection", "Selection and invocation",
                "Click or use arrows to select; in Multiple mode Ctrl/Cmd+click toggles, Shift+click extends a range, and typing jumps to matching items."),
            Example<ReorderableQueue>("list-view-reorder", "Drag-and-drop reordering",
                "Drag items up or down to reorder the queue; pinned items can disallow dragging or dropping."),
            Example<HorizontalList>("list-view-horizontal", "Horizontal layout",
                "Pass Orientation.Horizontal for a single-row list with bottom selection indicators."),
            Example<Directory>("list-view-rows", "Rows with menus, groups and check boxes",
                "A header and a footer scroll with the rows, group headers stay at the top, and Toggle selection shows check boxes. Each row has a tooltip and a context menu (right-click, or the menu key)."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    /// <summary>A song entry used in the ListView examples.</summary>
    public sealed class TrackEntry(string id, string title, string artist, bool pinned = false)
    {
        public string Id { get; } = id;
        public string Title { get; } = title;
        public string Artist { get; } = artist;
        public bool Pinned { get; } = pinned;
        public override string ToString() => Title;
    }

    private static readonly TrackEntry[] SampleTracks =
    [
        new("1", "Northern Lights", "A. Lindqvist"),
        new("2", "Glass Harbour", "M. Sato"),
        new("3", "Midnight Tram", "C. Dubois"),
        new("4", "Silver Birch", "H. Park"),
        new("5", "Static Echoes", "R. Almeida"),
        new("6", "Cedar Rain", "E. Novak"),
    ];

    private static Node TrackRow(TrackEntry entry) =>
        Row(
                Text(entry.Title).TextStyle(FluentTextStyles.BodyStrong),
                Spacer(),
                Text(entry.Artist).TextStyle(FluentTextStyles.Caption).Foreground(FluentColors.TextFillColorSecondary))
            .AlignItems(Align.Center)
            .Gap(12);

    [Example]
    public sealed partial class SelectionAndInvoke : Component
    {
        [State] public partial IReadOnlySet<string> Selected { get; set; } = new HashSet<string> { "2" };
        [State] public partial string LastInvoked { get; set; } = "Click or press Enter on any track.";

        protected override Node Build() => Column(
                Row(
                        Button("Select all", () => Selected = SampleTracks.Select(t => t.Id).ToHashSet()),
                        Button("Clear selection", () => Selected = new HashSet<string>()))
                    .Gap(8),
                ListView(() => SampleTracks, t => t.Id, TrackRow)
                    .Selects(SelectionMode.Multiple, () => Selected, s => Selected = s)
                    .TypeAheadText(t => t.Title)
                    .OnItemInvoked(t => LastInvoked = $"Invoked: {t.Title} ({t.Artist})")
                    .Height(210),
                Text(() => $"{Selected.Count} selected. {LastInvoked}").TextStyle(FluentTextStyles.Body))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class ReorderableQueue : Component
    {
        private StateList<TrackEntry> Queue { get; } =
        [
            new("a", "Prepare release notes", "Ops", pinned: true),
            new("b", "Verify documentation snippets", "Docs"),
            new("c", "Run native smoke tests", "CI"),
            new("d", "Publish packages", "Release"),
        ];

        protected override Node Build() => Column(
                ListView(() => Queue, t => t.Id, t =>
                    Row(
                        Text(t.Title),
                        Spacer(),
                        Text(t.Pinned ? "Pinned top" : t.Artist).TextStyle(FluentTextStyles.Caption))
                        .AlignItems(Align.Center))
                    .OnReorder(
                        reorder: e =>
                        {
                            Queue.RemoveAt(e.SourceIndex);
                            Queue.Insert(e.TargetIndex, e.Item);
                        },
                        canDrag: t => !t.Pinned,
                        canDrop: e => !e.Target.Pinned)
                    .Height(176),
                Text(() => "Order: " + string.Join(" -> ", Queue.Select(t => t.Title)))
                    .TextStyle(FluentTextStyles.Caption))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class HorizontalList : Component
    {
        [State] public partial IReadOnlySet<string> Selected { get; set; } = new HashSet<string> { "1" };

        protected override Node Build() =>
            ListView(() => SampleTracks, t => t.Id, t => Text(t.Title), Orientation.Horizontal)
                .Selects(SelectionMode.Single, () => Selected, s => Selected = s)
                .ItemHeight(150)
                .Height(56);
    }

    [Example]
    public sealed partial class Directory : Component
    {
        public sealed record Contact(string Name, bool IsGroup = false);

        private StateList<Contact> Contacts { get; } =
        [
            new("Design", IsGroup: true), new("Ada"), new("Grace"),
            new("Engineering", IsGroup: true), new("Linus"), new("Margaret"), new("Ken"),
        ];

        [State] public partial string Filter { get; set; } = "";
        [State] public partial IReadOnlySet<string> Selected { get; set; } = new HashSet<string>();

        protected override Node Build() => Column(
                ListView(() => Contacts.Where(c => c.IsGroup || c.Name.Contains(Filter, StringComparison.OrdinalIgnoreCase)), c => c.Name,
                        c => c.IsGroup ? Text(c.Name).TextStyle(FluentTextStyles.BodyStrong) : Text(c.Name))
                    .Header(Slot(() => TextField(() => Filter, v => Filter = v).Placeholder("Filter").AccessibleName("Filter contacts")))
                    .Footer(Slot(() => $"{Contacts.Count(c => !c.IsGroup)} contacts"))
                    .GroupHeaders(c => c.IsGroup)
                    .Selects(SelectionMode.Toggle, () => Selected, s => Selected = s)
                    .ItemContainer((c, row) =>
                    {
                        if (c.IsGroup)
                            return;
                        row.TestId("contact-" + c.Name)
                            .ToolTip("Write to " + c.Name)
                            .ContextMenu(MenuFlyoutItem("Remove " + c.Name, () => Contacts.Remove(c)));
                    })
                    .Height(280)
                    .TestId("list-view-directory"),
                Text(() => $"{Selected.Count} chosen").TextStyle(FluentTextStyles.Caption))
            .Gap(8)
            .AlignItems(Align.Stretch);
    }
}
