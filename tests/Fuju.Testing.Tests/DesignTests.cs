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
            Assert.AreEqual("[Open]", ui.Within("item:Open").FindByText("[Open]").Content);
            ui.Click(ui.FindByTestId("item:Open"));
            Assert.AreEqual(1, opened, "the core's menu invokes the entry the design drew");
        }
        finally
        {
            AppTheme.Design = previous;
        }
    }

    [TestMethod]
    public void ThePlainDesignDrawsMenusWithTheCoresTokens()
    {
        Design previous = AppTheme.Design;
        AppTheme.Design = Design.Plain;
        try
        {
            using var ui = UITest.Mount(() => Column(Stack(Text("File")).TestId("file").MenuFlyout(MenuFlyoutItem("Open", () => { }), MenuFlyoutSeparator(), MenuFlyoutItem("Close", () => { }))), new Size(320, 240));
            ui.Click(ui.FindByTestId("file"));
            ui.Click(ui.FindByText("Close"));
            Assert.AreEqual(Color.Argb(0xFFFFFFFF), Theme.Light.Get(ThemeColors.Surface));
        }
        finally
        {
            AppTheme.Design = previous;
        }
    }

    [TestMethod]
    public void UITestRestoresAppThemeDesignAfterMount()
    {
        Design before = AppTheme.Design;
        using (UITest.Mount(() => Text("custom")))
        {
            AppTheme.Design = new TaggedDesign();
            Assert.IsInstanceOfType<TaggedDesign>(AppTheme.Design);
        }

        Assert.AreSame(before, AppTheme.Design);
    }
}
