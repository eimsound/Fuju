using Fuju;
using Fuju.Theming;
using static Fuju.UI;

namespace Styling;

// snippet: define
public static class BrandColors
{
    /// <summary>The brand's own colour, with a system colour in high contrast.</summary>
    public static readonly ColorToken Brand = ColorToken.Define(Color.Hex(0x6B2FBA), Color.Hex(0xB38CEB), HighContrastRole.Highlight);

    /// <summary>The panel behind the brand's content: Fluent's layer fill, the user's window colour in high contrast.</summary>
    public static readonly ColorToken Panel = ColorToken.DefineAlias(FluentColors.LayerFillColorDefault, HighContrastRole.Window);
}
// endsnippet: define

public sealed class BrandApp : App
{
    // snippet: app-theme
    protected override Window MainWindow()
    {
        AppTheme.Accent = Color.Hex(0x6B2FBA);
        AppTheme.Light = Theme.Light.With(b => b.Set(FluentColors.SolidBackgroundFillColorBase, Color.Hex(0xFAF7FF)));
        return Window("Brand", () => new Settings());
    }
    // endsnippet: app-theme
}

// snippet: mode
public sealed partial class Settings : Component
{
    protected override Node Build() =>
        Column(
            Button("Light", () => AppTheme.Mode = ThemeMode.Light),
            Button("Dark", () => AppTheme.Mode = ThemeMode.Dark),
            Button("Follow the system", () => AppTheme.Mode = ThemeMode.System)
        ).Gap(8).Padding(16);
}
// endsnippet: mode

public static class Panels
{
    // snippet: subtree
    public static Node Player() =>
        Column(
            Text("Now playing"),
            Column(Text("Track 3"), Button("Pause", () => { }))
                .Padding(16)
                .Background(FluentColors.SolidBackgroundFillColorBase)
                .Theme(ThemeVariant.Dark)
                .TestId("dark-panel")
        ).Gap(8);
    // endsnippet: subtree
}
