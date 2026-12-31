using Fuju;
using Fuju.Theming;
using Fuju.Typography;
using static Fuju.UI;

namespace TextGuide;

public static class CountBadge
{
    // snippet: edges
    public static Node Count(int value) =>
        Stack(Text($"{value}").FontSize(11).FontWeight(600).TextEdges(TextTopEdge.CapHeight, TextBottomEdge.Baseline))
            .Height(20).MinWidth(20).Padding(horizontal: 6, vertical: 0).CornerRadius(10)
            .Background(FluentColors.AccentFillColorDefault).Foreground(FluentColors.TextOnAccentFillColorPrimary)
            .AlignItems(Align.Center).AlignSelf(Align.Start).TestId("count");
    // endsnippet: edges
}
