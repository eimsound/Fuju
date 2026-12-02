// snippet: test
using Fuju;
using Fuju.Testing;

namespace GettingStarted.Tests;

[TestClass]
public sealed class CounterTests
{
    [TestMethod]
    public void ClickingPlusCountsUp()
    {
        using var ui = UITest.Mount(() => new Counter());

        ui.Click(ui.FindByTestId("increment"));
        ui.Click(ui.FindByText("+"));

        Assert.AreEqual("Clicked 2 times", ui.FindByTestId<TextNode>("count").Content);
    }

    [TestMethod]
    public void TheApplicationOpensOnTheCounter()
    {
        UITest.Run(new CounterApp(), ui =>
        {
            ui.Click(ui.FindByText("-"));
            Assert.AreEqual(-1, ui.Find<Counter>().Count);
        });
    }
}
// endsnippet: test
