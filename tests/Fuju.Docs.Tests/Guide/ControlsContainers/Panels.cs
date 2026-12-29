using Fuju;
using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Input;
using static Fuju.UI;

namespace ControlsContainers;

// snippet: split
public sealed partial class Browser : Component
{
    [State] public partial float SidebarWidth { get; set; }

    public Browser() => SidebarWidth = 200;

    protected override Node Build() =>
        SplitPanel(
            Text("Folders"),
            Text("Files"),
            startMinimum: 120, endMinimum: 200,
            position: () => SidebarWidth, setPosition: w => SidebarWidth = w);
}
// endsnippet: split

// snippet: split-grip
public sealed partial class Workbench : Component
{
    [State] public partial float ToolsWidth { get; set; }

    public Workbench() => ToolsWidth = 160;

    protected override Node Build() =>
        Row(
            Text("Canvas").Grow(),
            SplitGrip(() => ToolsWidth, w => ToolsWidth = w, minimum: () => 100, maximum: () => 300, resizesEnd: true)
                .AccessibleName("Tools width").TestId("grip"),
            Stack(Text("Tools")).Width(() => ToolsWidth)
        ).AlignItems(Align.Stretch);
}
// endsnippet: split-grip

// snippet: expander
public sealed partial class Options : Component
{
    [State] public partial bool Verbose { get; set; }

    protected override Node Build() =>
        Expander("Advanced options", () => CheckBox("Verbose logging", () => Verbose, v => Verbose = v));
}
// endsnippet: expander

// snippet: expander-header
public sealed partial class Downloads : Component
{
    [State] public partial int Waiting { get; set; }

    protected override Node Build() =>
        Expander(
            Slot(() => Row(Icon(Glyphs.Search), Text("Downloads").Grow(), Text(() => $"{Waiting} waiting")).Gap(12)),
            () => Button("Add", () => Waiting++));
}
// endsnippet: expander-header

// snippet: collapsible
public sealed partial class Question : Component
{
    [State] public partial bool Open { get; set; }

    protected override Node Build() =>
        Column(
            Text("Can I change my plan later?")
                .Clickable(() => Open = !Open)
                .Semantics(s => s.Role(SemanticRole.Button).Expanded(Open)),
            Collapsible(() => Open, () => Text("Yes, at any time."),
                ExpanderStyles.ExpandMotion, ExpanderStyles.CollapseMotion));
}
// endsnippet: collapsible

// snippet: settings
public sealed partial class NetworkSettings : Component
{
    [State] public partial bool Wifi { get; set; }

    public StateList<string> Servers { get; } = new(["one.example.com", "two.example.com"]);

    protected override Node Build() =>
        Column(
            SettingsCard("Wi-Fi", Slot(() => Wifi ? "Connected" : "Off"), content: ToggleSwitch(() => Wifi, v => Wifi = v).AccessibleName("Wi-Fi")),
            SettingsExpander("DNS servers", () => Servers, server => server,
                server => SettingsCard(server, content: Button("Remove", () => Servers.Remove(server))),
                headerContent: Button("Add", () => Servers.Add("new.example.com"))))
            .Gap(4);
}
// endsnippet: settings

// snippet: selector-bar
public sealed partial class MediaLibrary : Component
{
    [State] public partial int View { get; set; }

    protected override Node Build() =>
        Column(
            SelectorBar(() => View, i => View = i,
                SelectorBarItem("All"),
                SelectorBarItem("Recent"),
                SelectorBarItem("Shared")),
            Text(() => View switch { 0 => "Showing all files", 1 => "Showing recent files", _ => "Showing shared files" }))
            .Gap(12);
}
// endsnippet: selector-bar

// snippet: selector-bar-keyed
public sealed partial class Channels : Component
{
    [State] public partial string? Current { get; set; }

    public StateList<Channel> Items { get; } = [new("general", "General"), new("random", "Random")];

    protected override Node Build() =>
        SelectorBar(() => Items, c => c.Id, c => SelectorBarItem(c.Name).ItemContainer(tab => tab.TestId(c.Id)),
            () => Current, id => Current = id);
}

public sealed record Channel(string Id, string Name);
// endsnippet: selector-bar-keyed

// snippet: selection-indicator
public sealed partial class Sidebar : Component
{
    private readonly FocusGroup _folders = new() { Orientation = Orientation.Vertical, SelectsOnMove = true };

    [State] public partial string Current { get; set; }

    public StateList<string> Folders { get; } = ["Inbox", "Drafts", "Sent"];

    public Sidebar() => Current = "Inbox";

    protected override Node Build() =>
        SelectionIndicator(ScrollView(Column(For(() => Folders, f => f, Folder)).AlignItems(Align.Stretch))
            .Focusable(false)); // Tab goes to the folders, not to the scrolling container first.

    private Node Folder(string name) =>
        _folders.Add(Row(Text(name)).Padding(12, 8).Selectable(() => Current == name, () => Current = name));
}
// endsnippet: selection-indicator

// snippet: split-view
public sealed partial class DrawerLayout : Component
{
    [State] public partial bool PaneOpen { get; set; }

    protected override Node Build() =>
        SplitView(
            () => PaneOpen,
            v => PaneOpen = v,
            Column(Text("Navigation pane"), Button("Close", () => PaneOpen = false)).Gap(8).Padding(12),
            Column(Button("Menu", () => PaneOpen = !PaneOpen), Text("Main workspace")).Gap(8).Padding(12),
            displayMode: SplitViewDisplayMode.Inline,
            openPaneLength: 220);
}
// endsnippet: split-view

// snippet: split-view-resizable
public sealed partial class Mailbox : Component
{
    [State] public partial bool PaneOpen { get; set; } = true;
    [State] public partial float PaneWidth { get; set; } = 240;

    protected override Node Build() =>
        SplitView(
                () => PaneOpen,
                v => PaneOpen = v,
                view => Row(Icon(Glyphs.Clock), Text("Recent").Opacity(() => view.PaneOpenProgress)).Gap(12).Padding(16, 12),
                Button("Folders", () => PaneOpen = !PaneOpen),
                displayMode: SplitViewDisplayMode.CompactInline)
            .OpenPaneLength(() => PaneWidth, w => PaneWidth = w)
            .PaneResizable(180, 400)
            .PaneAccessibleName("Folders");
}
// endsnippet: split-view-resizable

// snippet: pager-control
public sealed partial class SearchResults : Component
{
    [State] public partial int PageIndex { get; set; }

    protected override Node Build() =>
        Column(
            PagerControl(12, () => PageIndex, i => PageIndex = i,
                displayMode: PagerControlDisplayMode.ButtonPanel),
            Text(() => $"Page {PageIndex + 1} of 12"))
            .Gap(12);
}
// endsnippet: pager-control

// snippet: pips-pager
public sealed partial class PhotoPager : Component
{
    [State] public partial int Photo { get; set; }

    protected override Node Build() =>
        Column(
            Text(() => $"Photo {Photo + 1}"),
            PipsPager(12, () => Photo, i => Photo = i)
                .SelectedPipSize(new Size(16, 6))
                .WrapMode(PipsPagerWrapMode.Wrap))
            .Gap(12);
}
// endsnippet: pips-pager

// snippet: annotated-scroll-bar
public sealed class AnnotatedDirectory : Component
{
    private static readonly AnnotatedScrollBarLabel[] Labels =
    [
        new("A", 0f),
        new("M", 400f),
        new("Z", 800f),
    ];

    protected override Node Build()
    {
        ScrollViewNode scroller = ScrollView(
                Column(
                        Text("Section A").Height(400),
                        Text("Section M").Height(400),
                        Text("Section Z").Height(400))
                    .Width(240))
            .ScrollBars(false)
            .Grow();

        AnnotatedScrollBarNode bar = AnnotatedScrollBar(scroller, () => Labels)
            .DetailTemplate(detail => Column(
                Text(() => $"Section {detail.Label?.Content}"),
                Text(() => $"{detail.ScrollOffset:F0} px")));

        return Row(scroller, bar)
            .AlignItems(Align.Stretch)
            .Height(200);
    }
}
// endsnippet: annotated-scroll-bar

// snippet: command-bar
public sealed partial class LibraryToolbar : Component
{
    [State] public partial int Selected { get; set; }
    [State] public partial bool ByName { get; set; }

    private readonly AppBarButtonEntry _add;
    private readonly AppBarButtonEntry _delete;
    private readonly AppBarButtonEntry _sort;

    public LibraryToolbar()
    {
        _add = AppBarButton("Add", () => { }, Glyphs.Checkmark).ItemContainer(button => button.ToolTip("Add books from a folder"));
        _delete = AppBarButton(Slot(() => $"Delete {Selected}"), () => Selected = 0).Visible(() => Selected > 0);
        _sort = AppBarButton("Sort", () => [MenuFlyoutItem("By name", () => ByName = true), MenuFlyoutItem("By date", () => ByName = false)])
            .OverflowOrder(1);
    }

    protected override Node Build() =>
        CommandBar(
            [
                _add, _delete, AppBarSeparator(), _sort,
                AppBarElement(() => Text(() => $"{Selected} selected")),
            ],
            [AppBarButton("Select all", () => Selected = 12).WithShortcut(new KeyChord('a', KeyModifiers.Primary))]);
}
// endsnippet: command-bar

// snippet: breadcrumb-bar
public sealed class PathBar : Component
{
    public StateList<string> Path { get; } = ["Home", "Documents", "Reports"];

    protected override Node Build() =>
        BreadcrumbBar(
                () => Path,
                name => name == "Home" ? Slot(() => Row(Icon(Glyphs.Clock), Text(name)).Gap(4), name) : name, // Content, or a text.
                (_, index) => Path.RemoveRange(index + 1, Path.Count - index - 1))
            .ItemContainer((name, item) => item.ToolTip($"Go to {name}"));
}
// endsnippet: breadcrumb-bar
