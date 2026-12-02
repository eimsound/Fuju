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
    public void KeyframesPassThroughTheirValuesAndReturn()
    {
        using var ui = UITest.Mount(() => new Notifications());
        Notifications notifications = ui.Find<Notifications>();
        ui.Click(ui.FindByText("Add"));
        float highest = 1;
        for (int i = 0; i < 20; i++)
        {
            ui.AdvanceTime(TimeSpan.FromMilliseconds(16));
            highest = MathF.Max(highest, notifications.Pulse.Value);
        }

        Assert.IsGreaterThan(1.15f, highest, "it grows to about 1.2");
        Assert.AreEqual(1f, notifications.Pulse.Value, "and ends where it started");
        Assert.IsNotNull(ui.FindByText("1 new"));
    }

    [TestMethod]
    public void ABouncySpringOvershootsItsTarget()
    {
        using var ui = UITest.Mount(() => new Sheet());
        Sheet sheet = ui.Find<Sheet>();
        sheet.Follow(100);
        sheet.Release();
        float lowest = 100;
        while (sheet.Offset.IsRunning)
        {
            ui.AdvanceTime(TimeSpan.FromMilliseconds(16));
            lowest = MathF.Min(lowest, sheet.Offset.Value.Y);
        }

        Assert.IsLessThan(0f, lowest, "it went past zero before settling");
        Assert.AreEqual(new Point(0, 0), sheet.Offset.Value);
    }

    [TestMethod]
    public void ANoticeStaysWhileItsExitPlaysAndEntersWhenItComesBack()
    {
        using var ui = UITest.Mount(() => new Notice());
        Node notice = ui.FindByTestId("notice");

        ui.Click(ui.FindByText("Show or hide"));
        Assert.IsTrue(notice.IsExiting, "removed from the Show, but still painted while it fades");
        Assert.AreSame(notice, ui.FindByTestId("notice"));

        TimeSpan exit = ui.RunAnimations();
        Assert.IsNull(ui.TryFind(n => n.TestIdentifier == "notice"), "gone once the exit has played");
        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(167), exit, "FluentMotion.DirectExit by default");

        ui.Click(ui.FindByText("Show or hide"));
        TimeSpan enter = ui.RunAnimations();
        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(250), enter, "FluentMotion.ControlNormal by default");
    }

    [TestMethod]
    public void ARemovedItemFadesOutBeforeItGoes()
    {
        using var ui = UITest.Mount(() => new Downloads());
        Downloads downloads = ui.Find<Downloads>();
        downloads.Files.Remove("report.pdf");
        ui.RunUntilIdle();
        Assert.IsTrue(ui.FindByText("report.pdf").IsExiting);
        ui.RunAnimations();
        Assert.IsEmpty(ui.FindAllContainingText("report.pdf"));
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
