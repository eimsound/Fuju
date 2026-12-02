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
        UITest.Run(new M3App(), ui =>
        {
            Assert.AreSame(M3Design.Instance, AppTheme.Design);
            Assert.AreEqual(Color.Hex(0xFEF7FF), Theme.Light.Get(ThemeColors.WindowBackground), "the design's value for a core token");
            ui.Click(ui.FindByTestId("more"));
            Assert.IsGreaterThanOrEqualTo(48f, ui.FindByText("Archive").Parent!.Bounds.Height, "the design's menu item");
            Assert.IsNotNull(ui.FindAccessible(SemanticRole.Button, "Save"), "the design's button is a button named by its label");
        });
    }

    [TestMethod]
    public void RestylingFluentChangesOnlyWhatItNames()
    {
        UITest.Run(new RestyledApp(), ui =>
        {
            Assert.AreEqual(Color.Hex(0x6750A4), AppTheme.Light.Get(FluentColors.AccentButtonBackground));
            Assert.AreEqual(AppTheme.Light.Get(FluentColors.LayerFillColorAlt), AppTheme.Light.Get(FluentColors.ButtonBackground), "a family that follows the global token follows it");
            Assert.AreEqual(16, ui.FindByTestId("save").CornerRadii.TopLeft, "the instance style wins over the button's");
        });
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
        Node meter = ui.FindByTestId("meter");
        Assert.AreEqual(new Size(160, 6), meter.Bounds.Size);
        Assert.AreEqual(0.25, ui.FindAccessible(SemanticRole.Meter, null).Number);

        Rect ltrBounds = UITest.BoundsOf(meter);
        int midY = (int)(ltrBounds.Y + (ltrBounds.Height / 2));
        Image ltr = ui.Capture();
        Pixel fill = Pixel.Of(ui.Theme.Get(ThemeColors.Accent));
        Pixel leftLtr = ltr[(int)ltrBounds.X + 4, midY];
        Pixel rightLtr = ltr[(int)ltrBounds.Right - 4, midY];
        Assert.AreEqual(fill, leftLtr, "LTR fills from the left edge");
        Assert.AreNotEqual(fill, rightLtr);

        ui.Direction = LayoutDirection.RightToLeft;
        ui.RunUntilIdle();
        Rect rtlBounds = UITest.BoundsOf(meter);
        Image rtl = ui.Capture();
        Assert.AreEqual(rightLtr, rtl[(int)rtlBounds.X + 4, midY], "RTL leaves the left side as track");
        Assert.AreEqual(fill, rtl[(int)rtlBounds.Right - 4, midY], "RTL fills from the right edge");

        value.Value = 0.75;
        ui.RunUntilIdle();
        Assert.AreEqual(0.75, ui.FindAccessible(SemanticRole.Meter, null).Number);
    }
}
