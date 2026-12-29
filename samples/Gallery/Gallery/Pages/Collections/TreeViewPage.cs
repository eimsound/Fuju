using System.Globalization;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("tree-view", "Tree view", PageGroup.Collections, Icon = nameof(FluentIcons.TextBulletListTree20Regular),
    Description = "WinUI's TreeView over a keyed hierarchy, creating only the rows in view: static or asynchronously loaded children, selection, expansion as application state, type-ahead and invoking an item.",
    Keywords = "tree treeview hierarchy folders expand collapse lazy load children")]
public sealed partial class TreeViewPage : Component
{
    protected override Node Build() => Column(
            Example<StaticTree>("tree-static", "A folder tree",
                "Click the chevron to expand; Right and Left expand and collapse; type a name to jump to it; Enter or a click invokes."),
            Example<BoundExpansion>("tree-expansion", "Expansion and selection as application state",
                "Several items can be selected (Ctrl or Cmd+click, Shift+click); the buttons expand and collapse through the same state the tree reads."),
            Example<LoadingTree>("tree-async", "Children loaded when an item first opens",
                "Each level takes half a second to load; a progress ring stands in its place meanwhile."),
            Example<CheckedTree>("tree-checks", "Check boxes and row menus",
                "Toggle selection shows a check box on each row. ItemContainer reaches the whole row, here with a context menu."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    /// <summary>A folder or a file.</summary>
    public sealed class Entry(string name, params Entry[] children)
    {
        public string Name { get; } = name;
        public Entry[] Children { get; } = children;
        public bool IsFolder => Children.Length > 0;
        public override string ToString() => Name;
    }

    /// <summary>A small source tree.</summary>
    public static readonly Entry[] Folders =
    [
        new("src",
            new("Fuju",
                new("Controls", new Entry("Button.cs"), new Entry("Slider.cs"), new Entry("TableView.cs"), new Entry("TreeView.cs")),
                new("Layout", new Entry("Grid.cs"), new Entry("Scroller.cs"), new Entry("Wrap.cs")),
                new Entry("UI.cs")),
            new("Fuju.Apple", new Entry("MacWindow.cs"), new Entry("MetalRenderer.cs")),
            new("Fuju.Windows", new Entry("Win32Window.cs"), new Entry("D3D11Renderer.cs")),
            new("Fuju.Linux", new Entry("WaylandWindow.cs"), new Entry("WgpuRenderer.cs"))),
        new("samples", new("Gallery", new Entry("GalleryApp.cs")), new("Counter", new Entry("Counter.cs"))),
        new("README.md"),
    ];

    private static Node Row(Entry entry) =>
        Fuju.UI.Row(
            Icon(entry.IsFolder ? FluentIcons.Folder16Regular : FluentIcons.Document16Regular).Width(16).Height(16),
            Text(entry.Name))
        .Gap(8)
        .AlignItems(Align.Center);

    [Example]
    public sealed partial class StaticTree : Component
    {
        [State] public partial string Opened { get; set; } = "Nothing opened yet.";

        protected override Node Build() => Column(
            TreeView(() => Folders, e => e.Name, e => e.IsFolder ? e.Children : null, Row)
                .TypeAheadText(e => e.Name)
                .OnItemInvoked(e => Opened = "Opened " + e.Name)
                .Height(300)
                .TestId("tree-folders"),
            Text(() => Opened).TestId("tree-opened"))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class BoundExpansion : Component
    {
        [State] public partial IReadOnlySet<string> OpenFolders { get; set; } = new HashSet<string> { "src" };

        [State] public partial IReadOnlySet<string> Selected { get; set; } = new HashSet<string>();

        private static IEnumerable<string> AllFolders(IEnumerable<Entry> entries) =>
            entries.Where(e => e.IsFolder).SelectMany(e => AllFolders(e.Children).Prepend(e.Name));

        protected override Node Build() => Column(
            Fuju.UI.Row(
                Button("Expand all", () => OpenFolders = AllFolders(Folders).ToHashSet()),
                Button("Collapse all", () => OpenFolders = new HashSet<string>()))
                .Gap(8),
            TreeView(() => Folders, e => e.Name, e => e.IsFolder ? e.Children : null, Row)
                .Expanded(e => OpenFolders.Contains(e.Name), (e, open) =>
                {
                    var next = new HashSet<string>(OpenFolders);
                    if (open)
                        next.Add(e.Name);
                    else
                        next.Remove(e.Name);
                    OpenFolders = next;
                })
                .Selects(SelectionMode.Multiple, () => Selected, s => Selected = s)
                .Height(300)
                .TestId("tree-bound"),
            Text(() => $"{OpenFolders.Count} folders open; selected: {(Selected.Count == 0 ? "none" : string.Join(", ", Selected.Order(StringComparer.Ordinal)))}")
                .Wrap()
                .TestId("tree-bound-state"))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class LoadingTree : Component
    {
        /// <summary>A node of an endless tree: each item has five children, named by their path.</summary>
        public sealed record Item(string Path, int Depth);

        private static readonly Item[] Roots = [new("1", 0), new("2", 0), new("3", 0)];

        protected override Node Build() =>
            TreeView(() => Roots, i => i.Path,
                    async (item, ct) =>
                    {
                        await Delay(500, ct); // A server's round trip.
                        return Enumerable.Range(1, 5).Select(n => new Item(item.Path + "." + n.ToString(CultureInfo.InvariantCulture), item.Depth + 1));
                    },
                    i => Text("Item " + i.Path),
                    hasChildren: i => i.Depth < 4)
                .Height(280)
                .TestId("tree-async-tree");
    }

    [Example]
    public sealed partial class CheckedTree : Component
    {
        [State] public partial IReadOnlySet<string> Chosen { get; set; } = new HashSet<string>();
        [State] public partial string Last { get; set; } = "Right-click a row.";

        protected override Node Build() => Column(
            TreeView(() => Folders, e => e.Name, e => e.IsFolder ? e.Children : null, Row)
                .Selects(SelectionMode.Toggle, () => Chosen, s => Chosen = s)
                .ItemContainer((entry, row) => row.ContextMenu(
                    MenuFlyoutItem("Open " + entry.Name, () => Last = "Opened " + entry.Name),
                    MenuFlyoutItem("Copy the name", () => Last = "Copied " + entry.Name)))
                .Height(240)
                .TestId("tree-checked"),
            Text(() => $"{Chosen.Count} chosen. {Last}").TestId("tree-checked-state"))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }
}
