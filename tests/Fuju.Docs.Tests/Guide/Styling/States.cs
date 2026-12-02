using Fuju;
using Fuju.Styling;
using Fuju.Theming;
using static Fuju.UI;

namespace Styling;

public static class States
{
    // snippet: states
    public static Node ListRow(string label, Action open) =>
        Stack(Text(label))
            .Padding(12, 6)
            .Background(FluentColors.SubtleFillColorTransparent)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary))
            .Pressed(s => s.Background(FluentColors.SubtleFillColorTertiary))
            .FocusVisible(s => s.FocusVisual())
            .Disabled(s => s.Foreground(FluentColors.TextFillColorDisabled))
            .Clickable(open)
            .TestId("row");
    // endsnippet: states

    // snippet: paint-only
    // Wrong: a state style may set only paint properties. This throws InvalidOperationException.
    public static Node Jumpy() =>
        Stack(Text("Bigger on hover"))
            .Hover(s => s.Padding(new Insets(16)));
    // endsnippet: paint-only
}

// snippet: shared
public static class TagStyles
{
    private static Style? s_default;

    public static Style Default => s_default ??= new Style()
        .Background(FluentColors.ControlFillColorSecondary)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Padding(new Insets(8, 2))
        .Hover(static s => s.Background(FluentColors.ControlFillColorTertiary));
}
// endsnippet: shared

public static class TagList
{
    // snippet: use-shared
    public static Node Labels() =>
        Row(
            Stack(Text("draft")).Style(TagStyles.Default).TestId("draft"),
            Stack(Text("urgent")).Style(TagStyles.Default).Background(FluentColors.SystemFillColorCriticalBackground)
        ).Gap(4);
    // endsnippet: use-shared
}
