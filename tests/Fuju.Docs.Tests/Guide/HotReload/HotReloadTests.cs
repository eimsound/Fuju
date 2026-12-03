using Fuju;
using Fuju.Testing;

namespace HotReload.Tests;

// Hot Reload itself needs dotnet watch or Fuju's internal test
// hook (tests/Fuju.Tests/Hosting/HotReloadTests.cs). What it does to an edited component is Component.Rebuild(),
// which is public, so these tests call it directly.
[TestClass]
public sealed class RebuildTests
{
    [TestMethod]
    public void EveryExampleRuns()
    {
        using (var ui = UITest.Mount(() => new Tally("Apples")))
        {
            ui.Click(ui.FindByText("+"));
            ui.Find<Tally>().Rebuild();
            ui.RunUntilIdle();
            ui.FindByText("Apples: 1");
        }

        using (var ui = UITest.Mount(() => new Panel()))
        {
            ui.Find<Panel>().Rebuild();
            ui.RunUntilIdle();
        }
    }
}
