using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("semantic-zoom", "Semantic zoom", PageGroup.Collections, Icon = nameof(FluentIcons.ZoomFit20Regular),
    Description = "WinUI's SemanticZoom: two synchronized views of one grouped collection switched by pinch, Ctrl/Cmd + wheel, keyboard shortcuts, a group header, or the floating toggle button.",
    Keywords = "semantic zoom grouped list pinch wheel index overview jump")]
public sealed partial class SemanticZoomPage : Component
{
    protected override Node Build() => Column(
            Example<GroupedDirectory>("semantic-zoom-directory", "Grouped directory with two views",
                "Click a letter header to zoom out to the alphabet grid, pick a letter to jump back in, or use Ctrl/Cmd + wheel, Ctrl + '+'/'-', two-finger pinch, or the bottom-right button."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class GroupedDirectory : Component
    {
        public sealed record Group(string Letter, string[] Entries);

        private static readonly Group[] Directory =
        [
            new("A", ["Amberbrook", "Ashford", "Avonlea"]),
            new("B", ["Bayview", "Birchwood", "Brookside"]),
            new("C", ["Cedarville", "Clearwater", "Crestline"]),
            new("D", ["Driftwood", "Dunmore", "Duskfield"]),
            new("E", ["Eastgate", "Edgewater", "Elmhurst"]),
            new("F", ["Fairfield", "Fernbrook", "Foxglove"]),
        ];

        protected override Node Build()
        {
            ScrollViewNode scroller = null!;
            var headerNodes = new Dictionary<string, Node>();

            return SemanticZoom(
                    zoom =>
                    {
                        var rows = Column().Gap(4).Padding(12).AlignItems(Align.Stretch);
                        foreach (Group group in Directory)
                        {
                            string letter = group.Letter;
                            Node header = Row(Text(letter).TextStyle(FluentTextStyles.BodyStrong))
                                .Style(SemanticZoomStyles.GroupHeader)
                                .Clickable(() => zoom.ZoomOut(letter));
                            headerNodes[letter] = header;
                            rows.Add(header);

                            foreach (string entry in group.Entries)
                                rows.Add(Text(entry).Padding(new Insets(12, 6)));
                        }

                        return scroller = ScrollView(rows).Grow();
                    },
                    zoom =>
                    {
                        var grid = Wrap().Gap(10).Padding(16);
                        foreach (Group group in Directory)
                        {
                            string letter = group.Letter;
                            grid.Add(
                                Row(Text(letter).TextStyle(FluentTextStyles.Subtitle))
                                    .Width(72)
                                    .Height(72)
                                    .AlignItems(Align.Center)
                                    .Justify(Justify.Center)
                                    .Style(SemanticZoomStyles.GroupTile)
                                    .Clickable(() => zoom.ZoomIn(letter)));
                        }

                        return grid;
                    })
                // A pinch, the wheel, a shortcut and the toggle button name no group: it is the one under the pointer.
                .GroupAt(request =>
                {
                    if (!request.IsSourceZoomedInView)
                        return null;
                    float y = scroller.PointToWindow(request.Position ?? default).Y;
                    return Directory.LastOrDefault(g => headerNodes[g.Letter].BoundsInWindow.Y <= y)?.Letter;
                })
                .OnViewChanged(e =>
                {
                    if (!e.IsSourceZoomedInView && e.Group is string letter && headerNodes.TryGetValue(letter, out Node? header))
                        scroller.ScrollIntoView(header, ScrollAlignment.Start);
                })
                .Height(280);
        }
    }
}
