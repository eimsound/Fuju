using System.Globalization;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("tab-view", "Tab view", PageGroup.Navigation, Icon = nameof(FluentIcons.TabDesktop20Regular),
    Description = "WinUI's TabView: a strip of tabs over the selected tab's content. A fixed set of tabs, closable tabs, tabs made from the application's own list that can be added, closed, dragged into another order, or torn out into new windows, and a strip with more tabs than fit.",
    Keywords = "tabs tabview tab strip keyed close add reorder drag tearout window overflow scroll chevrons")]
public sealed partial class TabViewPage : Component
{
    protected override Node Build() => Column(
            Example<FixedTabs>("tabs-fixed", "Tabs with a bound selection",
                "The arrows move between tabs, Enter or Space selects; Ctrl+Tab and Ctrl+Shift+Tab anywhere in the tabs select the next and previous one."),
            Example<DocumentTabs>("tabs-keyed", "Tabs from the application's list",
                "The add button and the close buttons change the list, and dragging a tab along the strip moves it; Ctrl+F4 closes the selected tab."),
            Example<TearOutTabs>("tabs-tear-out", "Tearing tabs out into windows",
                "Drag an unpinned tab vertically outside the strip and drop it to open it in a new window."),
            Example<ManyTabs>("tabs-overflow", "More tabs than fit",
                "The strip scrolls, with a scroll button at each end."),
            Example<RichHeaders>("tabs-headers", "Headers of any content",
                "A header takes any content and an icon, ItemContainer reaches it for a tooltip and a context menu, and the strip has a header and a footer."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class FixedTabs : Component
    {
        [State] public partial int SelectedTab { get; set; }

        protected override Node Build() => Column(
            TabView(() => SelectedTab, i => SelectedTab = i,
                    TabViewItem("General", () => Text("General settings go here.").Padding(16)),
                    TabViewItem("Appearance", () => Column(Text("Theme"), RadioButtons(() => 0, _ => { }, "Light", "Dark")).Gap(8).Padding(16)),
                    TabViewItem("Advanced", () => Text("Nothing to see; this tab is only here to be selected.").Wrap().Padding(16)))
                .Height(180)
                .TestId("tabs-fixed-strip"),
            Text(() => "Selected tab: " + (SelectedTab + 1).ToString(CultureInfo.InvariantCulture)).TestId("tabs-fixed-selected"))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class DocumentTabs : Component
    {
        private int _next = 4;

        public sealed record Document(int Id, string Name);

        private StateList<Document> Documents { get; } = new([new(1, "Notes.txt"), new(2, "Plan.md"), new(3, "Budget.csv")]);

        [State] public partial int Current { get; set; } = 1;

        protected override Node Build() =>
            TabView(() => Documents, d => d.Id,
                    d => TabViewItem(d.Name, () => TextArea("The text of " + d.Name + ".").Height(100).Padding(12).AccessibleName(d.Name), () => Documents.Remove(d)),
                    () => Current, id => Current = id,
                    move: (d, index) => Documents.Move(Documents.IndexOf(d), index),
                    add: () =>
                    {
                        var document = new Document(_next, "Untitled " + (_next++).ToString(CultureInfo.InvariantCulture));
                        Documents.Add(document);
                        Current = document.Id;
                    })
                .Height(180)
                .TestId("tabs-keyed-strip");
    }

    [Example]
    public sealed partial class TearOutTabs : Component
    {
        public sealed record Sheet(int Id, string Title, bool Pinned = false);

        private StateList<Sheet> Sheets { get; } =
        [
            new(1, "Home (Pinned)", Pinned: true),
            new(2, "Report.md"),
            new(3, "Metrics.csv"),
        ];

        [State] public partial int Selected { get; set; } = 1;
        [State] public partial int TornCount { get; set; }

        protected override Node Build() => Column(
                TabView(() => Sheets, s => s.Id,
                        s => TabViewItem(s.Title, () => Text("Content of " + s.Title).Padding(16),
                            s.Pinned ? null : () => Sheets.Remove(s)),
                        () => Selected, id => Selected = id,
                        move: (s, index) => Sheets.Move(Sheets.IndexOf(s), index))
                    .TearOutToWindow(
                        s => Sheets.Remove(s),
                        defaultWindowSize: new Size(420, 280),
                        canTearOut: s => !s.Pinned,
                        onWindowOpened: (_, _) => TornCount++)
                    .Height(160),
                Text(() => $"Torn out windows opened: {TornCount}").TextStyle(FluentTextStyles.Caption))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class ManyTabs : Component
    {
        protected override Node Build() =>
            TabView(Enumerable.Range(1, 12)
                    .Select(m => TabViewItem(new DateOnly(2026, m, 1).ToString("MMMM", CultureInfo.InvariantCulture),
                        () => Text("Everything that happened in month " + m.ToString(CultureInfo.InvariantCulture) + ".").Padding(16)))
                    .ToArray())
                .Height(140)
                .TestId("tabs-many");
    }

    [Example]
    public sealed partial class RichHeaders : Component
    {
        [State] public partial int Current { get; set; }
        [State] public partial bool Modified { get; set; } = true;

        protected override Node Build() =>
            TabView(() => Current, i => Current = i,
                    TabViewItem("Sales", () => Text("Sales figures").Padding(16), icon: FluentIcons.Money16Regular),
                    TabViewItem(Slot(() => Row(Text("Stock"), Text("●").Visible(() => Modified)).Gap(6), "Stock"),
                            () => Text("Stock levels").Padding(16))
                        .ItemContainer(header => header
                            .ToolTip("Right-click to save")
                            .ContextMenu(MenuFlyoutItem("Save", () => Modified = false))))
                .TabWidthMode(TabViewWidthMode.SizeToContent)
                .StripHeader(Text("Reports").Padding(12, 0))
                .StripFooter(Row(SubtleButton("Edit", () => Modified = true)).Justify(Justify.End).Padding(8, 0).Grow())
                .Height(140)
                .TestId("tabs-headers-strip");
    }
}
