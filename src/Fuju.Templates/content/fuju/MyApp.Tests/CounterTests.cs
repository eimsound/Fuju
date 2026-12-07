using Fuju;
using Fuju.Testing;
using MyApp;

namespace MyApp.Tests;

// Each test mounts the component (or runs the application), acts on it by the test identifiers Counter gives its
// nodes (.TestId), and says what the window should then show with ui.Expect. Every action runs the window until it is
// idle, so an expectation reads the result at once and never waits.
[TestClass]
public sealed class CounterTests
{
    [TestMethod]
    public void ClickingPlusAndMinusChangesTheCount()
    {
        using var ui = UITest.Mount(() => new Counter());

        ui.Click("increment");
        ui.Click("increment");
        ui.Click("decrement");

        ui.Expect("count").HasText("Clicked 1 times");
    }

    [TestMethod]
    public void TheKeyboardReachesAndPressesTheButtons()
    {
        using var ui = UITest.Mount(() => new Counter());

        ui.Tab();
        ui.Expect("decrement").IsFocused();
        ui.Tab();
        ui.Press(Key.Space);
        ui.Press(Key.Enter);

        ui.Expect("increment").IsFocused();
        ui.Expect("count").HasText("Clicked 2 times");
    }

    [TestMethod]
    public void TheCounterPassesItsAudit()
    {
        using var ui = UITest.Mount(() => new Counter());

        // Each test identifier is on one node, and every control has a name a screen reader can say.
        ui.Audit();
    }

    [TestMethod]
    public void TheApplicationOpensOnTheCounter()
    {
        UITest.Run(new MainApp(), ui =>
        {
            ui.Click("increment");
            ui.Expect("count").HasText("Clicked 1 times");
        });
    }

    [TestMethod]
    public void TheButtonsAreDrawn()
    {
        using var ui = UITest.Mount(() => new Counter(), new Size(240, 120));
        Image image = ui.Capture();

        // The software renderer draws the window the same on every machine; this checks one pixel of the "+" button
        // against the window background. ui.AssertMatchesReference("counter") compares the whole image with a file.
        Rect plus = UITest.BoundsOf(ui.FindByTestId("increment"));
        Pixel inside = image[(int)(plus.X + 3), (int)(plus.Y + 3)];
        Pixel outside = image[(int)plus.X - 4, (int)(plus.Y + 3)];
        Assert.AreNotEqual(outside, inside);
    }
}
