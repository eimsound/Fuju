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

        ui.Click("increment");                  // by the test identifier the component gave the button
        ui.Click(ui.FindByText("+"));           // or by what it shows

        ui.Expect("count").HasText("Clicked 2 times");
    }

    [TestMethod]
    public void TheApplicationOpensOnTheCounter()
    {
        UITest.Run(new CounterApp(), ui =>
        {
            ui.Click(ui.FindByText("-"));
            ui.Expect("count").HasText("Clicked -1 times");
        });
    }
}
// endsnippet: test
