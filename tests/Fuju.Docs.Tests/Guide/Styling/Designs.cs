using Fuju;
using Fuju.Theming;
using static Fuju.UI;

namespace Styling;

// snippet: design
/// <summary>A design of the application's own: its colours for what the core draws, and roomier menus.</summary>
public sealed class PaperDesign : Design
{
    public static readonly PaperDesign Instance = new();

    private readonly PaperMenus _menus = new();

    private PaperDesign()
    {
    }

    public override MenuPresenter Menus => _menus;

    protected override void SetTokens(ThemeBuilder theme, ThemeVariant variant)
    {
        theme.Set(ThemeMetrics.CornerRadius, 12);
        if (variant == ThemeVariant.HighContrast)
            return; // The core's tokens take the user's system colours there.
        bool dark = variant == ThemeVariant.Dark;
        theme.Set(ThemeColors.WindowBackground, dark ? Color.Hex(0x1C1B1F) : Color.Hex(0xFFFBFE))
            .Set(ThemeColors.Surface, dark ? Color.Hex(0x2B2930) : Color.Hex(0xF3EDF7));
    }
}

/// <summary>Menus with taller items and more room around their text.</summary>
public sealed class PaperMenus : MenuPresenter
{
    protected override Insets ItemPadding => new(16, 8, 16, 8);

    protected override float ItemMinHeight => 40;
}
// endsnippet: design

public sealed class PaperApp : App
{
    // snippet: install
    protected override Window MainWindow()
    {
        AppTheme.Design = PaperDesign.Instance;
        return Window("Paper", () => Designs.Editor());
    }
    // endsnippet: install
}

public static class Designs
{
    public static Node Editor() =>
        Column(
            Stack(Text("File")).Padding(8).TestId("file").MenuFlyout(
                MenuFlyoutItem("Open", () => { }),
                MenuFlyoutItem("Save", () => { }))
        ).Padding(16);
}
