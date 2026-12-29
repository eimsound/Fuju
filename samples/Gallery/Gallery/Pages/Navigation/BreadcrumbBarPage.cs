using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("breadcrumb-bar", "Breadcrumb bar", PageGroup.Navigation, Icon = nameof(FluentIcons.ChevronRight20Regular),
    Description = "WinUI's BreadcrumbBar: the path to where the user is. Earlier items are links back; those that do not fit collapse into an ellipsis menu.",
    Keywords = "breadcrumb bar path navigation folders overflow ellipsis")]
public sealed partial class BreadcrumbBarPage : Component
{
    protected override Node Build() => Column(
            Example<Folders>("breadcrumb-folders", "A path of folders",
                "Each item shows an icon beside its name. Narrow the bar to see the first items collapse; each has a context menu."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Folders : Component
    {
        private static readonly string[] All = ["Home", "Documents", "Projects", "Fuju", "Gallery", "Pages"];

        [State] public partial int Depth { get; set; } = 6;
        [State] public partial double Width { get; set; } = 560;
        [State] public partial string Copied { get; set; } = "Right-click an item to copy its name.";

        protected override Node Build() => Column(
            Slider(() => Width, v => Width = v, minimum: 200, maximum: 560, step: 20).Width(240).AccessibleName("Bar width"),
            BreadcrumbBar(() => All.Take(Depth),
                    name => Slot(() => Row(Icon(FluentIcons.Folder16Regular), Text(name)).Gap(6).AlignItems(Align.Center), name),
                    (_, index) => Depth = index + 1)
                .ItemContainer((name, node) => node.ContextMenu(MenuFlyoutItem("Copy the name", () => Copied = "Copied " + name)))
                .Width(() => (float)Width)
                .AlignSelf(Align.Start)
                .AccessibleName("Folder path")
                .TestId("breadcrumb-bar"),
            Button("Go back down", () => Depth = All.Length).Enabled(() => Depth < All.Length),
            Text(() => Copied).TestId("breadcrumb-copied"))
            .Gap(12)
            .AlignItems(Align.Start);
    }
}
