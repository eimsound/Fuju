using Fuju.Theming;
using Fuju.Typography;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("home", "Fuju Gallery", PageGroup.Overview, Icon = nameof(FluentIcons.Home20Regular), Order = -1,
    Description = "Every control and capability of Fuju, each beside the code that produces it. Use the pane or search (Ctrl+F, Cmd+F on a Mac) to find one.",
    Keywords = "start welcome overview")]
public sealed class HomePage : Component
{
    protected override Node Build()
    {
        var groups = new List<PageGroup>();
        foreach (PageInfo page in PageRegistry.All)
        {
            if (page.Group is not (PageGroup.Overview or PageGroup.Settings) && !groups.Contains(page.Group))
                groups.Add(page.Group);
        }

        AppState state = AppState.Get();
        return Column(
                Button("Settings", () => state.Navigate("settings")),
                Section("Everything, by group"),
                Wrap(For(() => groups, g => g, Tile)).Gap(12, 12))
            .Gap(16)
            .AlignItems(Align.Stretch);
    }

    /// <summary>A group's tile: its title, how many pages it has, and its pages as links.</summary>
    private static Node Tile(PageGroup group)
    {
        var pages = PageRegistry.All.Where(p => p.Group == group).ToArray();
        AppState state = AppState.Get(); // Read where the For item builds: the shell provides it.
        var links = new TextSpan[pages.Length * 2 - 1];
        for (int i = 0; i < pages.Length; i++)
        {
            string id = pages[i].Id;
            links[i * 2] = Hyperlink(pages[i].Title, () => state.Navigate(id));
            if (i < pages.Length - 1)
                links[i * 2 + 1] = Span(" · ");
        }

        return Column(
                Text(Groups.Title(group)).TextStyle(FluentTextStyles.BodyStrong),
                Text(links).Wrap())
            .Gap(8)
            .Width(296)
            .Padding(16)
            .Background(GalleryTokens.ExampleBackground)
            .Border(1, GalleryTokens.PageBorder)
            .CornerRadius(FluentMetrics.OverlayCornerRadius)
            .TestId("tile:" + pages[0].Id);
    }
}
