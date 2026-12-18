using Fuju;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Theming;
using static Fuju.UI;

namespace Animation.Tests;

[TestClass]
public sealed class AnimationTests
{
    private static Pixel ItemPixel(UITest ui)
    {
        Rect bounds = UITest.BoundsOf(ui.FindByTestId("item"));
        return ui.Capture()[(int)bounds.X + 4, (int)bounds.Y + 4];
    }

    // snippet: test-transition
    [TestMethod]
    public void TheHoverColourFadesIn()
    {
        using var ui = UITest.Mount(() => Column(Transitions.Item("Inbox")));
        Pixel rest = ItemPixel(ui);

        ui.Hover(ui.FindByTestId("item"));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(48)); // Part of the way through its 83 ms.
        Pixel halfway = ItemPixel(ui);
        Assert.AreNotEqual(rest, halfway);

        ui.RunAnimations();
        Pixel hovered = ItemPixel(ui);
        Assert.AreNotEqual(halfway, hovered, "it had not finished halfway through");
        Assert.IsTrue(halfway.R < rest.R && halfway.R > hovered.R, "halfway lies between the two");
    }
    // endsnippet: test-transition

    // snippet: test-animated
    [TestMethod]
    public void TheDrawerOpensOverAQuarterOfASecond()
    {
        using var ui = UITest.Mount(() => new Drawer());
        ui.Click(ui.FindByText("Menu"));

        ui.AdvanceTime(TimeSpan.FromMilliseconds(100));
        float width = ui.FindByTestId("drawer").Bounds.Size.Width;
        Assert.IsTrue(width > 48 && width < 240, $"on its way: {width}");

        ui.RunAnimations(); // Moves time on until nothing runs.
        Assert.AreEqual(240, ui.FindByTestId("drawer").Bounds.Size.Width);
    }
    // endsnippet: test-animated

    [TestMethod]
    public void EveryExampleRuns()
    {
        using (var ui = UITest.Mount(() => new Notifications()))
        {
            ui.Click(ui.FindByText("Add"));
            ui.RunAnimations();
            Assert.IsNotNull(ui.FindByText("1 new"));
        }

        using (var ui = UITest.Mount(() => new Sheet()))
        {
            Sheet sheet = ui.Find<Sheet>();
            sheet.Follow(100);
            sheet.Release(-800);
            ui.RunAnimations();
            Assert.AreEqual(new Point(0, 0), sheet.Offset.Value);
        }

        using (var ui = UITest.Mount(() => new Notice()))
        {
            ui.Click(ui.FindByText("Show or hide"));
            ui.RunAnimations();
            ui.Click(ui.FindByText("Show or hide"));
            ui.RunAnimations();
        }

        using (var ui = UITest.Mount(() => new Downloads()))
        {
            ui.Find<Downloads>().Files.Remove("report.pdf");
            ui.RunAnimations();
            Assert.IsEmpty(ui.FindAllContainingText("report.pdf"));
        }
    }

    // snippet: test-reduced-motion
    [TestMethod]
    public void UnderReducedMotionAnimationsJumpToTheirEnd()
    {
        using var ui = UITest.Mount(() => new Drawer());
        ui.Appearance = new SystemAppearance(IsDark: false, ReducesMotion: true);

        ui.Click(ui.FindByText("Menu"));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(16)); // One frame.
        Assert.AreEqual(240, ui.FindByTestId("drawer").Bounds.Size.Width);
    }
    // endsnippet: test-reduced-motion
}
