using Fuju;
using Fuju.Testing;
using Fuju.Theming;
using static Fuju.UI;

namespace ImagesAndIcons.Tests;

[TestClass]
public sealed class CanvasTests
{
    [TestMethod]
    public void TheSparklineFollowsItsDataAndTheTheme()
    {
        var sparkline = new Sparkline();
        using var ui = UITest.Mount(() => Column(sparkline).AlignItems(Align.Stretch).Width(200));
        Assert.AreEqual("Sales this week", ui.AccessibleElementOf(ui.Find<CanvasNode>())?.Name, "named for screen readers");
        Fuju.Testing.Image before = ui.Capture();

        sparkline.Values = [9, 1, 9, 1, 9, 1];
        ui.RunUntilIdle();
        Fuju.Testing.Image changed = ui.Capture();
        Assert.IsTrue(Differs(before, changed), "the series is drawn again from the new values");

        ui.SetThemeMode(ThemeMode.Dark);
        ui.RunAnimations();
        Assert.IsTrue(Differs(changed, ui.Capture()), "and in the dark theme's colours");
    }

    private static bool Differs(Fuju.Testing.Image a, Fuju.Testing.Image b)
    {
        for (int y = 0; y < a.Height; y++)
        {
            for (int x = 0; x < a.Width; x++)
            {
                if (a[x, y] != b[x, y])
                    return true;
            }
        }

        return false;
    }
}
