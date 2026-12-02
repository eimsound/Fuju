using Fuju;
using Fuju.Platform;
using Fuju.Testing;
using FujuApp;

namespace FujuApp.Tests;

[TestClass]
public sealed class CounterTests
{
    [TestMethod]
    public void ClickingPlusAndMinusChangesTheCount()
    {
        using var ui = UITest.Mount(() => new Counter());

        ui.Click(ui.FindByTestId("increment"));
        ui.Click(ui.FindByTestId("increment"));
        ui.Click(ui.FindByTestId("decrement"));

        Assert.AreEqual("Clicked 1 times", ui.FindByTestId<TextNode>("count").Content);
    }

    [TestMethod]
    public void TheKeyboardReachesAndPressesTheButtons()
    {
        using var ui = UITest.Mount(() => new Counter());

        ui.Tab(); // "-"
        ui.Tab(); // "+"
        ui.Press(Key.Space);
        ui.Press(Key.Enter);

        Assert.AreEqual("Clicked 2 times", ui.FindByTestId<TextNode>("count").Content);
    }

    [TestMethod]
    public void TheApplicationOpensOnTheCounter()
    {
        UITest.Run(new MainApp(), ui =>
        {
            ui.Click(ui.FindByText("+"));
            Assert.AreEqual(1, ui.Find<Counter>().Count);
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
