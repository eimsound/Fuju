using Fuju.Theming;
using static Fuju.UI;

namespace Gallery.Pages;

/// <summary>The coloured boxes the layout pages arrange: the gallery's own swatches, so that a page shows the layout, not a control.</summary>
public static class LayoutSwatch
{
    /// <summary>A box with a label, filled with the accent at a strength that tells boxes apart.</summary>
    public static StackLayout Box(string label, int shade = 0) =>
        Stack(Text(label).Color(FluentColors.TextOnAccentFillColorPrimary).TextStyle(FluentTextStyles.Caption))
            .AlignItems(Align.Center)
            .MinWidth(32).MinHeight(32)
            .Padding(8, 4)
            .Background(shade switch { 1 => FluentColors.AccentFillColorSecondary, 2 => FluentColors.AccentFillColorTertiary, _ => FluentColors.AccentFillColorDefault })
            .CornerRadius(FluentMetrics.ControlCornerRadius);

    /// <summary>The area a layout example is drawn in, so that its bounds are visible.</summary>
    public static T Area<T>(this T node)
        where T : Node =>
        node.Padding(8)
            .Background(FluentColors.SubtleFillColorSecondary)
            .Border(1, FluentColors.CardStrokeColorDefault)
            .CornerRadius(FluentMetrics.ControlCornerRadius);
}
