using Fuju;
using Fuju.Fluent;
using static Fuju.UI;

namespace ControlsContainers;

// snippet: navigation-view
public sealed partial class MailApp : Component
{
    [State] public partial string Page { get; set; } = "inbox";
    [State] public partial int Unread { get; set; } = 3;

    protected override Node Build() =>
        NavigationView(() => Page, page => Page = page,
            [
                NavigationViewItem("inbox", "Inbox", Glyphs.Clock, Slot(() => Text(() => $"{Unread}"))),
                NavigationViewItem("folders", "Folders", Glyphs.Navigation, children:
                [
                    NavigationViewItem("drafts", "Drafts"),
                    NavigationViewItem("sent", "Sent"),
                ]),
            ],
            () => Text(() => $"The page {Page}"),
            showSettings: true);
}
// endsnippet: navigation-view

// snippet: navigation-view-source
public sealed partial class Library : Component
{
    [State] public partial string? Page { get; set; } = "all";

    public StateList<Playlist> Playlists { get; } =
        [new("all", "All songs"), new("mine", "My lists", [new("run", "Running"), new("work", "Working")])];

    protected override Node Build() =>
        NavigationView(() => Page, page => Page = page,
            () => Playlists,
            list => list.Id,
            list => NavigationViewItem(list.Name, Glyphs.Clock)
                .ItemContainer(row => row.TestId(list.Id).ContextMenu(MenuFlyoutItem("Remove", () => Playlists.Remove(list)))),
            () => Text(() => $"The list {Page}"),
            children: list => list.Lists);
}

public sealed record Playlist(string Id, string Name, Playlist[]? Lists = null);
// endsnippet: navigation-view-source

// snippet: navigation-view-row
public sealed partial class Team : Component
{
    [State] public partial string? Current { get; set; } = "kim";

    public StateList<Member> Members { get; } = [new("kim", "Kim", "Away"), new("noa", "Noa", "Online")];

    protected override Node Build() =>
        NavigationView(() => Current, id => Current = id,
            () => Members,
            m => m.Id,
            m => NavigationViewItem(m.Name).RowContent(() => Row(
                PersonPicture(m.Name, size: 16),
                Column(Text(m.Name), Text(m.Status).TextStyle(FluentTextStyles.Caption))).Gap(12).Padding(0, 6).AlignItems(Align.Center)),
            () => Text(() => $"Messages with {Current}"));
}

public sealed record Member(string Id, string Name, string Status);
// endsnippet: navigation-view-row
