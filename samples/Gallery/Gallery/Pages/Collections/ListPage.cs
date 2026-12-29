using System.Globalization;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("list", "Lazy list", PageGroup.Collections, Icon = nameof(FluentIcons.TextBulletList20Regular),
    Description = "List takes what For takes but creates only the items in view, so a hundred thousand items of different heights scroll as one: the scroll position is anchored to an item, so measuring new items never moves what is visible. HierarchyList does the same for a tree's visible rows.",
    Keywords = "list lazy virtual virtualized scroll many items hierarchy hierarchylist scrollto")]
public sealed partial class ListPage : Component
{
    protected override Node Build() => Column(
            Example<HundredThousand>("list-many", "A hundred thousand items of different heights",
                "Only the items in view (and 120 px either side) exist; jump anywhere with the buttons."),
            Example<Messages>("list-changes", "Items added and removed while scrolled",
                "Adding at the top keeps what you are reading in place."),
            Example<Outline>("list-hierarchy", "HierarchyList",
                "A lazy list of a hierarchy's visible rows, with its own look: the template receives the item and its depth. ItemNavigation gives the rows of your own one Tab stop, a selection and a tree's keys."),
            Example<FixedRows>("list-fixed", "Rows of one height, scrolling across",
                "ItemExtent makes every row 28 px, so positions are computed and a jump lands exactly; ScrollsAcross gives the rows 900 px to scroll sideways; Overscan and EstimatedItemSize tune what is created ahead."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class FixedRows : Component
    {
        private static readonly int[] Rows = Enumerable.Range(1, 1_000_000).ToArray();

        protected override Node Build() =>
            List(() => Rows, r => r, r =>
                    Row(
                        Text("Row " + r.ToString("N0", CultureInfo.InvariantCulture)).Width(140),
                        Text("A column far to the right, past the visible width").Padding(500, 0, 0, 0))
                    .Padding(12, 0)
                    .AlignItems(Align.Center))
                .ItemExtent(28)
                .ScrollsAcross(900)
                .Overscan(56)
                .EstimatedItemSize(28)
                .Height(200)
                .TestId("list-fixed-rows");
    }

    [Example]
    public sealed partial class HundredThousand : Component
    {
        private static readonly int[] Items = Enumerable.Range(0, 100_000).ToArray();

        protected override Node Build()
        {
            ListNode<int, int> list = List(() => Items, i => i, i =>
                    Column(
                        Text("Item " + i.ToString("N0", CultureInfo.InvariantCulture)).TextStyle(FluentTextStyles.BodyStrong),
                        Text(string.Concat(Enumerable.Repeat("Lorem ipsum dolor sit amet. ", i % 4))).Wrap().Color(FluentColors.TextFillColorSecondary).Visible(i % 4 > 0))
                    .Gap(2)
                    .Padding(12, 8)
                    .Border(new Insets(0, 0, 0, 1), FluentColors.DividerStrokeColorDefault))
                .Height(320)
                .TestId("list-many-list");

            return Column(
                Row(
                    Button("First", () => list.ScrollToIndex(0)),
                    Button("Middle", () => list.ScrollToIndex(50_000)),
                    Button("Last", () => list.ScrollToIndex(Items.Length - 1, ScrollAlignment.End)),
                    Text(() => $"Showing {list.FirstVisibleIndex.ToString("N0", CultureInfo.InvariantCulture)} to {list.LastVisibleIndex.ToString("N0", CultureInfo.InvariantCulture)}")
                        .TestId("list-range"))
                    .Gap(8)
                    .AlignItems(Align.Center),
                list)
                .Gap(12)
                .AlignItems(Align.Stretch);
        }
    }

    [Example]
    public sealed partial class Messages : Component
    {
        private int _next = 1;

        private StateList<string> Items { get; } = new(Enumerable.Range(1, 40).Select(i => "Message " + i.ToString(CultureInfo.InvariantCulture)));

        protected override Node Build() => Column(
            Row(
                Button("Add at the top", () => Items.Insert(0, "New message " + (_next++).ToString(CultureInfo.InvariantCulture))),
                Button("Remove the first", () => Items.RemoveAt(0)).Enabled(() => Items.Count > 0),
                Text(() => Items.Count.ToString(CultureInfo.InvariantCulture) + " messages"))
                .Gap(8)
                .AlignItems(Align.Center),
            List(() => Items, m => m, m => Text(m).Padding(12, 6).Enter(s => s.Opacity(0), FluentMotion.ControlNormal))
                .Gap(2)
                .Height(200)
                .Border(1, FluentColors.CardStrokeColorDefault)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .TestId("list-messages"))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class Outline : Component
    {
        public sealed record Heading(string Title, Heading[] Sections);

        private static readonly Heading[] Document =
        [
            new("Introduction", [new("Why Fuju", []), new("Principles", [new("Native AOT first", []), new("No waste", []), new("Speed over size", [])])]),
            new("Nodes", [new("Show, For, Dynamic", []), new("Components", []), new("Modifiers", [])]),
            new("Layout", [new("Rows and columns", []), new("Grid", []), new("Scrolling", [new("The lazy list", [])])]),
        ];

        private readonly ItemNavigator<string> _navigator = new();

        [State] public partial IReadOnlySet<string> Open { get; set; } = new HashSet<string> { "Introduction" };

        private void Toggle(Heading heading)
        {
            var next = new HashSet<string>(Open);
            if (!next.Remove(heading.Title))
                next.Add(heading.Title);
            Open = next;
        }

        protected override Node Build()
        {
            HierarchyListNode<Heading, string> outline = HierarchyList(() => Document, h => h.Title, h => h.Sections, entry =>
                    Row(
                        Icon(() => entry.Item.Sections.Length == 0 ? FluentIcons.Circle12Filled : Open.Contains(entry.Item.Title) ? FluentIcons.ChevronDown12Regular : FluentIcons.ChevronRight12Regular)
                            .Width(12).Height(12).Opacity(entry.Item.Sections.Length == 0 ? 0.4f : 1),
                        Text(entry.Item.Title).TextStyle(entry.Depth == 0 ? FluentTextStyles.BodyStrong : FluentTextStyles.Body))
                    .Gap(8)
                    .AlignItems(Align.Center)
                    .Padding(12 + entry.Depth * 20, 6, 12, 6)
                    .Background(() => _navigator.IsSelected(entry.Item.Title) ? FluentColors.SubtleFillColorTertiary : FluentColors.SubtleFillColorTransparent)
                    .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary))
                    .FocusVisible(s => s.FocusVisual()));
            return outline
                .Expanded(h => Open.Contains(h.Title), (h, open) => { if (open != Open.Contains(h.Title)) Toggle(h); })
                // A click or Enter opens and closes a heading; Right and Left do too.
                .ItemNavigation(_navigator, invoked: Toggle, text: h => h.Title)
                .Height(220)
                .TestId("list-outline");
        }
    }
}
