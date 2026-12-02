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
    public void ARebuiltComponentKeepsItsInstanceAndState()
    {
        using var ui = UITest.Mount(() => new Tally("Apples"));
        ui.Click(ui.FindByText("+"));
        ui.Click(ui.FindByText("+"));
        Tally tally = ui.Find<Tally>();
        TextNode before = ui.FindByText("Apples: 2");

        tally.Rebuild();
        ui.RunUntilIdle();

        Assert.AreSame(tally, ui.Find<Tally>());
        Assert.AreNotSame(before, ui.FindByText("Apples: 2"), "Build() ran again and made new nodes.");
        ui.Click(ui.FindByText("+"));
        ui.FindByText("Apples: 3");
    }

    [TestMethod]
    public void RebuildingAParentByHandMakesNewChildrenWithoutTheirState()
    {
        using var ui = UITest.Mount(() => new Panel());
        ui.Click(ui.FindAll<TextNode>().Find(t => t.Content == "+")!);
        ui.FindByText("Apples: 1");

        ui.Find<Panel>().Rebuild();          // outside Hot Reload: nothing is migrated
        ui.RunUntilIdle();
        ui.FindByText("Apples: 0");
        ui.FindByText("Pears: 0");
    }
}
