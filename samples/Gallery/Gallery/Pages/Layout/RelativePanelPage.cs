using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;
using static Gallery.Pages.LayoutSwatch;

namespace Gallery.Pages;

[GalleryPage("relative-panel", "RelativePanel", PageGroup.Layout, Icon = nameof(FluentIcons.Grid20Regular), Order = 7,
    Description = "RelativePanel positions and sizes children relative to the panel's edges or sibling nodes, resolving dependencies and mirroring start and end right to left.",
    Keywords = "relative panel constraint sibling start end above below align")]
public sealed partial class RelativePanelPage : Component
{
    protected override Node Build() => Column(
            Example<Toolbar>("relative-toolbar", "Anchored toolbar", "A leading badge, a title stretched between siblings, and a trailing action pinned to the end edge."),
            Example<Graph>("relative-siblings", "Sibling relationships", "StartOf, EndOf, Above, Below and edge alignments relative to a centred anchor."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Toolbar : Component
    {
        protected override Node Build()
        {
            StackLayout badge = Box("Logo", 0).AlignStartWithPanel().AlignVerticalCenterWithPanel();
            StackLayout save = Box("Save", 2).AlignEndWithPanel().AlignVerticalCenterWithPanel();
            StackLayout title = Box("Document", 1).EndOf(badge).StartOf(save).AlignVerticalCenterWithPanel();
            return RelativePanel(badge, title, save).Gap(8).Width(360).Height(56).Area();
        }
    }

    [Example]
    public sealed partial class Graph : Component
    {
        protected override Node Build()
        {
            StackLayout center = Box("Anchor", 0).AlignHorizontalCenterWithPanel().AlignVerticalCenterWithPanel();
            StackLayout above = Box("Above", 1).Above(center).AlignHorizontalCenterWith(center);
            StackLayout below = Box("Below", 1).Below(center).AlignHorizontalCenterWith(center);
            StackLayout start = Box("Start", 2).StartOf(center).AlignVerticalCenterWith(center);
            StackLayout end = Box("End", 2).EndOf(center).AlignVerticalCenterWith(center);
            return RelativePanel(center, above, below, start, end).Gap(10).Width(360).Height(180).Area();
        }
    }
}
