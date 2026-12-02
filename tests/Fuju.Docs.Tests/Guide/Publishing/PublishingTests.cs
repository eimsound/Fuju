using Fuju;
using Fuju.Platform;
using Fuju.Testing;

namespace Publishing.Tests;

[TestClass]
public sealed class CursorTests
{
    [TestMethod]
    public void BothFormsShowTheSameCursors()
    {
        Check(() => new Handle(), "enum", h => ((Handle)h).Dragging = true);
        Check(() => new CheapHandle(), "condition", h => ((CheapHandle)h).Dragging = true);

        static void Check(Func<Component> create, string id, Action<Component> drag)
        {
            using var ui = UITest.Mount(create);
            ui.Hover(ui.FindByTestId(id));
            Assert.AreEqual(CursorShape.Grab, ui.Window.Cursor);
            drag(ui.Find<Component>());
            ui.RunUntilIdle();
            Assert.AreEqual(CursorShape.Grabbing, ui.Window.Cursor);
        }
    }

    [TestMethod]
    public void ToolbarAlignsItemsByCondition()
    {
        using var ui = UITest.Mount(() => new Toolbar(), new Size(240, 120));
        Toolbar toolbar = ui.Find<Toolbar>();
        Node itemA = ui.FindByText("A");

        Assert.AreEqual(240f, itemA.Bounds.Width, 0.01f, "initially Align.Stretch stretches children across the column");

        toolbar.Compact = true;
        ui.RunUntilIdle();
        Assert.IsLessThan(240f, itemA.Bounds.Width, "when Compact is true, Align.Start keeps natural child width");
    }
}
