using Fuju;
using Fuju.Styling;
using Fuju.Theming;
using static Fuju.UI;

namespace Styling;

// snippet: tag-tokens
/// <summary>The tag's colours: its own names for the standard button's, so that a theme can restyle tags alone.</summary>
public static class TagTokens
{
    public static readonly StateTokens Fill = new(
        ColorToken.DefineAlias(FluentColors.ButtonBackground),
        ColorToken.DefineAlias(FluentColors.ButtonBackgroundPointerOver),
        ColorToken.DefineAlias(FluentColors.ButtonBackgroundPressed),
        ColorToken.DefineAlias(FluentColors.ButtonBackgroundDisabled));

    public static readonly ColorToken Text = ColorToken.DefineAlias(FluentColors.ButtonForeground);

    public static readonly ColorToken TextDisabled = ColorToken.DefineAlias(FluentColors.ButtonForegroundDisabled);
}
// endsnippet: tag-tokens

// snippet: tag-style
public static class TagStyle
{
    private static Style? s_default;

    public static Style Default => s_default ??= new Style()
        .Background(TagTokens.Fill.Rest)
        .Foreground(TagTokens.Text)
        .Border(1, FluentStrokes.ButtonBorder)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Padding(new Insets(12, 4))
        .Transition(StyleProperties.Background, FluentMotion.ControlFaster)
        .Hover(static s => s.Background(TagTokens.Fill.Hover))
        .Pressed(static s => s.Background(TagTokens.Fill.Pressed))
        .Disabled(static s => s.Background(TagTokens.Fill.Disabled).Foreground(TagTokens.TextDisabled))
        .FocusVisible(static s => s.FocusVisual());
}
// endsnippet: tag-style

public static class Tags
{
    // snippet: tag
    /// <summary>A tag that does something when clicked.</summary>
    public static StackLayout Tag(string label, Action onClick) =>
        Stack(Text(label))
            .AlignItems(Align.Center)
            .Style(TagStyle.Default)
            .Clickable(onClick);
    // endsnippet: tag
}

// snippet: tag-use
public sealed partial class Filters : Component
{
    [State] public partial int Applied { get; set; }

    [State] public partial bool CanFilter { get; set; } = true;

    protected override Node Build() =>
        Row(
            Tags.Tag("Photos", () => Applied++).TestId("photos"),
            Tags.Tag("Documents", () => Applied++).Enabled(() => CanFilter).TestId("documents")
        ).Gap(8).Padding(16);
}
// endsnippet: tag-use
