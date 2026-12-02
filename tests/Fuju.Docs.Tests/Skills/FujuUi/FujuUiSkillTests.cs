using Fuju;
using Fuju.Accessibility;
using Fuju.Testing;
using Fuju.Theming;
using static Fuju.UI;

namespace Skills.FujuUi.Tests;

/// <summary>The examples of the fuju-ui skill (docs/skills/fuju-ui), run as an application would run them.</summary>
[TestClass]
public sealed class FujuUiSkillTests
{
    [TestMethod]
    public void ADesignOfOnesOwnDrawsTheCoresMenusAndItsControlsWork()
    {
        Design previous = AppTheme.Design;
        AppTheme.Design = M3Design.Instance;
        try
        {
            Assert.AreEqual(Color.Hex(0xFEF7FF), Theme.Light.Get(ThemeColors.WindowBackground), "the design's value for a core token");
            using var ui = UITest.Mount(M3Sample.Page, new Size(360, 320));
            ui.Click(ui.FindByTestId("more"));
            Assert.IsGreaterThanOrEqualTo(48f, ui.FindByText("Archive").Parent!.Bounds.Height, "the design's menu item");
            Assert.IsNotNull(ui.FindAccessible(SemanticRole.Button, "Save"), "the design's button is a button named by its label");
        }
        finally
        {
            AppTheme.Design = previous;
        }
    }

    [TestMethod]
    public void RestylingFluentChangesOnlyWhatItNames()
    {
        Theme restyled = Theme.Light.With(b => b
            .Set(FluentColors.AccentButtonBackground, Color.Hex(0x6750A4))
            .Set(FluentColors.ControlFillColorDefault, FluentColors.LayerFillColorAlt));
        Assert.AreEqual(Color.Hex(0x6750A4), restyled.Get(FluentColors.AccentButtonBackground));
        Assert.AreEqual(restyled.Get(FluentColors.LayerFillColorAlt), restyled.Get(FluentColors.ButtonBackground), "a family that follows the global token follows it");

        using var ui = UITest.Mount(Restyle.Page, new Size(360, 120));
        Assert.AreEqual(16, ui.FindByTestId("save").CornerRadii.TopLeft, "the instance style wins over the button's");
    }

    [TestMethod]
    public void ADerivedFluentDesignChangesOnlyThePresenterItReplaces()
    {
        Design previous = AppTheme.Design;
        AppTheme.Design = new RoomyFluent();
        try
        {
            using var menus = UITest.Mount(() => Column(Stack(Text("More")).TestId("more").MenuFlyout(MenuFlyoutItem("Archive", () => { }))), new Size(360, 240));
            menus.Click(menus.FindByTestId("more"));
            Assert.IsGreaterThanOrEqualTo(36f, menus.FindByText("Archive").Parent!.Bounds.Height, "the derived Fluent menu item");
        }
        finally
        {
            AppTheme.Design = previous;
        }
    }

    [TestMethod]
    public void ANodeOfOnesOwnDrawsMirroredAndDescribesItself()
    {
        var value = new Signal<double>(0.25);
        using var ui = UITest.Mount(() => Column(new MeterNode(() => value.Value).TestId("meter")).Padding(8), new Size(200, 60));
        Assert.AreEqual(new Size(160, 6), ui.FindByTestId("meter").Bounds.Size);
        Assert.IsNotNull(ui.FindAccessible(SemanticRole.Meter, null));
        value.Value = 0.75;
        ui.RunUntilIdle();
    }
}
