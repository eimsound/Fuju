using Fuju;
using Fuju.Platform;
using Fuju.Testing;

namespace Publishing.Tests;

[TestClass]
public sealed class CursorTests
{
    [TestMethod]
    public void EveryExampleRuns()
    {
        using (var ui = UITest.Mount(() => new Handle()))
        {
            ui.Hover(ui.FindByTestId("enum"));
            ui.Find<Handle>().Dragging = true;
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(() => new CheapHandle()))
        {
            ui.Hover(ui.FindByTestId("condition"));
            ui.Find<CheapHandle>().Dragging = true;
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(() => new Toolbar(), new Size(240, 120)))
        {
            ui.Find<Toolbar>().Compact = true;
            ui.RunUntilIdle();
        }
    }
}
