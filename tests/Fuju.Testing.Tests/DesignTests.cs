using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Testing.Tests;

// A design system as a package writes one, with nothing but the public API: values for the core's tokens and its own
// menu items, which the core's menus then show and act on.

internal sealed class TaggedDesign : Design
{
    public static readonly Color Ink = Color.Hex(0x123456);

    private readonly TaggedMenus _menus = new();

    public override MenuPresenter Menus => _menus;

    protected override void SetTokens(ThemeBuilder theme, ThemeVariant variant) => theme.Set(ThemeColors.Foreground, Ink);
}

internal sealed class TaggedMenus : MenuPresenter
{
    public override MenuFlyoutItemNodes Item(MenuEntry entry, bool checkColumn, bool iconColumn)
    {
        StackLayout row = Stack(Text("[" + entry.Text + "]")).TestId("item:" + entry.Text);
        return new MenuFlyoutItemNodes(row, row);
    }
}

[TestClass]
public sealed class DesignTests
{
    [TestMethod]
    public void ADesignGivesTheCoresTokensTheirValuesAndDrawsTheCoresMenus()
    {
        Design previous = AppTheme.Design;
        AppTheme.Design = new TaggedDesign();
        try
        {
            int opened = 0;
            using var ui = UITest.Mount(() => Column(Stack(Text("File")).TestId("file").MenuFlyout(MenuFlyoutItem("Open", () => opened++))), new Size(320, 240));
            Assert.AreEqual(TaggedDesign.Ink, Theme.Light.Get(ThemeColors.Foreground));
            Assert.AreEqual(TaggedDesign.Ink, Theme.Dark.WithVariant(ThemeVariant.Light).Get(ThemeColors.Foreground));

            ui.Click(ui.FindByTestId("file"));
            ui.Within("item:Open").FindByText("[Open]");
            ui.Click(ui.FindByTestId("item:Open"));
            Assert.AreEqual(1, opened, "the core's menu invokes the entry the design drew");
        }
        finally
        {
            AppTheme.Design = previous;
        }
    }

    [TestMethod]
    public void UITestRestoresTheApplicationThemeAfterMount()
    {
        Design design = AppTheme.Design;
        bool? transparency = AppTheme.ReducesTransparency;
        using (UITest.Mount(() => Text("custom")))
        {
            AppTheme.Design = new TaggedDesign();
            AppTheme.ReducesTransparency = transparency != true;
        }

        Assert.AreSame(design, AppTheme.Design);
        Assert.AreEqual(transparency, AppTheme.ReducesTransparency);
    }

    [TestMethod]
    public void AThemeTakenAndGivenBackStillFollowsTheDesign()
    {
        Design previous = AppTheme.Design;
        try
        {
            // What a test's window, or an application that shows another theme for a while, does when it is done.
            using (UITest.Mount(() => Text("first")))
                AppTheme.Design = new TaggedDesign();
            (AppTheme.Light, AppTheme.HighContrast) = (AppTheme.Light, AppTheme.HighContrast);

            AppTheme.Design = new TaggedDesign();
            Assert.AreEqual(TaggedDesign.Ink, AppTheme.Light.Get(ThemeColors.Foreground));
            Assert.AreEqual(TaggedDesign.Ink, AppTheme.Dark.Get(ThemeColors.Foreground));
            Assert.AreSame(Theme.HighContrast, AppTheme.HighContrast);
        }
        finally
        {
            AppTheme.Design = previous;
        }
    }
}
