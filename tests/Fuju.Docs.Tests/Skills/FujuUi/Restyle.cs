using Fuju;
using Fuju.Styling;
using Fuju.Theming;
using static Fuju.UI;

namespace Skills.FujuUi;

public sealed class RestyledApp : App
{
    // snippet: restyle-tokens
    protected override Window MainWindow()
    {
        AppTheme.Light = Theme.Light.With(b => b
            .Set(FluentColors.AccentButtonBackground, Color.Hex(0x6750A4))            // One family's token: accent buttons only.
            .Set(FluentColors.ControlFillColorDefault, FluentColors.LayerFillColorAlt)); // A global token: every control that follows it.
        return Window("Restyled", () => Restyle.Page());
    }
    // endsnippet: restyle-tokens
}

public static class Restyle
{
    // snippet: restyle-instance
    private static Style? s_pill;

    /// <summary>A rounder button: applied after the button's own style, its properties win.</summary>
    public static Style Pill => s_pill ??= new Style().CornerRadius(16).Padding(new Insets(20, 6, 20, 7));

    public static Node Page() =>
        Row(
            Button("Cancel", () => { }),
            AccentButton("Save", () => { }).Style(Pill).TestId("save")
        ).Gap(8).Padding(16);
    // endsnippet: restyle-instance
}

// snippet: restyle-presenter
/// <summary>Fluent with taller menu items: every other part of Fluent's design as it is.</summary>
public sealed class RoomyFluent : FluentDesign
{
    private MenuPresenter? _menus;

    public override MenuPresenter Menus => _menus ??= new RoomyMenus();
}

public sealed class RoomyMenus : FluentMenuPresenter
{
    protected override float ItemMinHeight => 36;
}
// endsnippet: restyle-presenter
