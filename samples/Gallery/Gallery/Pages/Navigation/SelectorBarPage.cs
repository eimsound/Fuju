using Fuju.Theming;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("selector-bar", "Selector bar", PageGroup.Navigation, Icon = nameof(FluentIcons.TabDesktop20Regular),
    Description = "WinUI's SelectorBar: a horizontal row of items with an animated bottom selection indicator and single-tab-stop arrow navigation.",
    Keywords = "selector bar tabs segmented view switcher")]
public sealed partial class SelectorBarPage : Component
{
    protected override Node Build() => Column(
            Example<Basic>("selector-bar-basic", "Switching views", "Click an item or use arrow keys to move between views; the selection indicator slides smoothly."),
            Example<WithIcons>("selector-bar-icons", "Items with icons and disabled state", "Items may include leading icons and dynamic enabled predicates."),
            Example<Keyed>("selector-bar-keyed", "A selector bar and a segmented control over a list",
                "Both take the application's own list with a key: items come and go, and the selection is the key."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Basic : Component
    {
        [State] public partial int Selected { get; set; }

        private static readonly string[] Views = ["All items", "Recent", "Shared with me", "Favorites"];

        protected override Node Build() => Column(
            SelectorBar(() => Selected, i => Selected = i,
                SelectorBarItem("All"),
                SelectorBarItem("Recent"),
                SelectorBarItem("Shared"),
                SelectorBarItem("Favorites")),
            Text(() => $"Showing: {Views[Selected]}").TextStyle(FluentTextStyles.Body))
            .Gap(12);
    }

    [Example]
    public sealed partial class WithIcons : Component
    {
        [State] public partial int Selected { get; set; }
        [State] public partial bool AllowArchive { get; set; }

        protected override Node Build() => Column(
            CheckBox("Enable Archive item", () => AllowArchive, v => AllowArchive = v),
            SelectorBar(() => Selected, i => Selected = i,
                SelectorBarItem("Recent", Glyphs.Clock),
                SelectorBarItem("Contacts", Glyphs.Person),
                SelectorBarItem("Archive", Glyphs.Calendar, () => AllowArchive)))
            .Gap(12);
    }

    [Example]
    public sealed partial class Keyed : Component
    {
        private StateList<string> Channels { get; } = ["General", "Random"];

        [State] public partial string? Current { get; set; } = "General";

        protected override Node Build() => Column(
            SelectorBar(() => Channels, c => c, c => SelectorBarItem(c), () => Current, id => Current = id),
            Segmented(() => Channels, c => c,
                c => SegmentedItem(Slot(() => Row(Icon(FluentIcons.Chat16Regular), Text(c)).Gap(6).AlignItems(Align.Center), c)),
                () => Current, id => Current = id),
            Button("Add a channel", () => Channels.Add("Channel " + (Channels.Count + 1))),
            Text(() => "Current: " + Current).TestId("selector-bar-current"))
            .Gap(12)
            .AlignItems(Align.Start);
    }
}
