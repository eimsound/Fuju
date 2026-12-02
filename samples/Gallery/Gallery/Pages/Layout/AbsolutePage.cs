using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;
using static Gallery.Pages.LayoutSwatch;

namespace Gallery.Pages;

[GalleryPage("absolute", "Absolute", PageGroup.Layout, Icon = nameof(FluentIcons.PositionBackward20Regular), Order = 8,
    Description = "Absolute places children at explicit coordinates or edge offsets (WinUI's Canvas panel) with ZIndex stacking order.",
    Keywords = "absolute canvas position coordinates x y zindex top start end bottom")]
public sealed partial class AbsolutePage : Component
{
    protected override Node Build() => Column(
            Example<Coordinates>("absolute-coordinates", "Coordinates and ZIndex", "Place boxes by coordinates and click buttons to swap stacking order."),
            Example<EdgePinning>("absolute-edges", "Edge pinning and stretching", "Pin corners with Start, End, Top, Bottom or stretch between opposing edges."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Coordinates : Component
    {
        [State] public partial int FrontIndex { get; set; } = 2;

        protected override Node Build() => Column(
                Row(
                    Button("Bring Card 1 to front", () => FrontIndex = 0),
                    Button("Bring Card 2 to front", () => FrontIndex = 1),
                    Button("Bring Card 3 to front", () => FrontIndex = 2))
                    .Gap(8),
                Absolute(
                        Box("Card 1", 0).Width(110).Height(64).At(16, 16).ZIndex(() => FrontIndex == 0 ? 10 : 1),
                        Box("Card 2", 1).Width(110).Height(64).At(64, 42).ZIndex(() => FrontIndex == 1 ? 10 : 2),
                        Box("Card 3", 2).Width(110).Height(64).At(112, 68).ZIndex(() => FrontIndex == 2 ? 10 : 3))
                    .Width(280)
                    .Height(156)
                    .Area())
            .Gap(12);
    }

    [Example]
    public sealed partial class EdgePinning : Component
    {
        protected override Node Build() =>
            Absolute(
                    Box("Banner", 0).Height(32).Start(12).End(12).Top(12),
                    Box("Badge", 1).End(12).Bottom(12),
                    Box("Footer", 2).Start(12).Bottom(12))
                .Width(320)
                .Height(120)
                .Area();
    }
}
