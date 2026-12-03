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
    public void EveryExampleRuns()
    {
        Design previous = AppTheme.Design;
        try
        {
            UITest.Run(new M3App(), ui =>
            {
                Assert.AreSame(M3Design.Instance, AppTheme.Design);
                ui.Click(ui.FindByTestId("more"));
                Assert.IsNotNull(ui.FindAccessible(SemanticRole.Button, "Save"));
            });

            UITest.Run(new RestyledApp(), ui =>
            {
                Assert.AreEqual(16, ui.FindByTestId("save").CornerRadii.TopLeft);
            });

            AppTheme.Design = new RoomyFluent();
            using (var menus = UITest.Mount(() => Column(Stack(Text("More")).TestId("more").MenuFlyout(MenuFlyoutItem("Archive", () => { }))), new Size(360, 240)))
            {
                menus.Click(menus.FindByTestId("more"));
                Assert.IsGreaterThanOrEqualTo(36f, menus.FindByText("Archive").Parent!.Bounds.Height);
            }

            var value = new Signal<double>(0.25);
            using (var ui = UITest.Mount(() => Column(new MeterNode(() => value.Value).TestId("meter")).Padding(8), new Size(200, 60)))
            {
                Assert.AreEqual(new Size(160, 6), ui.FindByTestId("meter").Bounds.Size);
                Assert.AreEqual(0.25, ui.FindAccessible(SemanticRole.Meter, null).Number);
                ui.Direction = LayoutDirection.RightToLeft;
                value.Value = 0.75;
                ui.RunUntilIdle();
                Assert.AreEqual(0.75, ui.FindAccessible(SemanticRole.Meter, null).Number);
            }
        }
        finally
        {
            AppTheme.Design = previous;
        }
    }
}
