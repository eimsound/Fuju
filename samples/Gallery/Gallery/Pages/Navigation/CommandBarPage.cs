using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("command-bar", "Command bar", PageGroup.Navigation, Icon = nameof(FluentIcons.MoreHorizontal20Regular),
    Description = "WinUI's CommandBar: a toolbar whose primary commands move into its More menu when they do not fit, with secondary commands that are always there.",
    Keywords = "command bar toolbar app bar button overflow more menu")]
public sealed partial class CommandBarPage : Component
{
    protected override Node Build() => Column(
            Example<Toolbar>("command-bar-basic", "A toolbar that overflows",
                "Narrow the bar: the commands that no longer fit move into More. A label can follow state, a command can open a menu or be content of your own."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Toolbar : Component
    {
        private StateList<CommandBarEntry> Extra { get; } = [];
        private readonly AppBarButtonEntry _delete;
        private readonly AppBarButtonEntry _sort;

        [State] public partial int Selected { get; set; } = 2;
        [State] public partial bool Favourite { get; set; }
        [State] public partial double Width { get; set; } = 640;
        [State] public partial string Last { get; set; } = "Nothing done yet.";

        public Toolbar()
        {
            // Entries are made once, so that each keeps its button and the focus while the bar changes.
            _delete = AppBarButton(Slot(() => $"Delete {Selected}"), () => Selected = 0, FluentIcons.Delete16Regular)
                .Visible(() => Selected > 0)
                .ItemContainer(button => button.TestId("command-bar-delete").ToolTip("Delete the selected items"));
            _sort = AppBarButton("Sort",
                () => [MenuFlyoutItem("By name", () => Last = "Sorted by name"), MenuFlyoutItem("By date", () => Last = "Sorted by date")],
                FluentIcons.ArrowSort16Regular);
        }

        protected override Node Build()
        {
            AppBarButtonEntry add = AppBarButton("Add", () => Selected++, FluentIcons.Add16Regular);
            AppBarToggleButtonEntry favourite = AppBarToggleButton("Favourite", () => Favourite, v => Favourite = v, FluentIcons.Heart16Regular);
            AppBarSeparatorEntry separator = AppBarSeparator();
            AppBarElementEntry count = AppBarElement(() => Text(() => $"{Selected} selected").Padding(8, 0));
            return Column(
                    Slider(() => Width, v => Width = v, minimum: 200, maximum: 640, step: 20).Width(240).AccessibleName("Bar width"),
                    CommandBar(
                            () => [add, favourite, _delete, separator, _sort, count, .. Extra],
                            () => [AppBarButton("Select all", () => Selected = 12)])
                        .Width(() => (float)Width)
                        .AlignSelf(Align.Start)
                        .TestId("command-bar"),
                    Button("Add a command", () =>
                    {
                        string name = "Command " + (Extra.Count + 1);
                        Extra.Add(AppBarButton(name, () => Last = name + " ran"));
                    }),
                    Text(() => Last).TestId("command-bar-last"))
                .Gap(12)
                .AlignItems(Align.Start);
        }
    }
}
