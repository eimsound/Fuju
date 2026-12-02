using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>
/// Whatever route runs an application's handler, the handler runs in its window: what it shows without naming a node
/// (<c>Toast.Show</c>) finds that window. These cover context requests, menu actions (by pointer, key and
/// assistive technology), repeating timers, drops and close requests.
/// </summary>
[TestClass]
public sealed class HandlerWindowTests
{
    private const string Message = "Saved.";

    private static void Saved() => Toast.Show(Message);

    private static void AssertToastShown(UITest ui, string route)
    {
        ui.AdvanceTime(TimeSpan.FromMilliseconds(700));
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: Message }), route);
    }

    [TestMethod]
    public void AContextRequest()
    {
        using UITest ui = UITest.Mount(() => Text("Body").OnContextRequested(e => { e.Handled = true; Saved(); }), new Size(400, 300));
        ui.RightClick(ui.FindByText("Body"));
        AssertToastShown(ui, "context request");
    }

    [TestMethod]
    public void AMenuItemByPointerKeyAndAssistiveTechnology()
    {
        using UITest ui = UITest.Mount(() => Text("Body").ContextMenu(MenuFlyoutItem("Save", Saved)), new Size(400, 300));
        ui.RightClick(ui.FindByText("Body"));
        ui.Click(ui.FindByText("Save"));
        AssertToastShown(ui, "menu item, pointer");

        ui.AdvanceTime(TimeSpan.FromSeconds(10));
        ui.RightClick(ui.FindByText("Body"));
        ui.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Press(Key.Enter);
        AssertToastShown(ui, "menu item, key");

        ui.AdvanceTime(TimeSpan.FromSeconds(10));
        ui.RightClick(ui.FindByText("Body"));
        Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.MenuItem, "Save"), SemanticAction.Click));
        AssertToastShown(ui, "menu item, accessibility action");
    }

    [TestMethod]
    public void ATimersRepeat()
    {
        int clicks = 0;
        using UITest ui = UITest.Mount(() => Text("Hold").Repeating(() =>
        {
            if (++clicks == 2)
                Saved(); // The second click is the first repeat, which a timer runs.
        }), new Size(400, 300));
        Point p = UITest.CenterOf(ui.FindByText("Hold"));
        ui.Window.Move(p);
        ui.Window.Down(p);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(520));
        ui.Window.Up(p);
        Assert.IsGreaterThanOrEqualTo(2, clicks);
        AssertToastShown(ui, "timer");
    }

    [TestMethod]
    public void ADrop()
    {
        using UITest ui = UITest.Mount(() => Text("Drop here").OnDrop(e => Saved()), new Size(400, 300));
        ui.DropText(ui.FindByText("Drop here"), "hello");
        AssertToastShown(ui, "drop");
    }

    [TestMethod]
    public void ACloseRequest()
    {
        bool asked = false;
        using UITest ui = UITest.Mount(new Window("Test", new Size(400, 300), () => Text("Body"))
        {
            CanClose = () =>
            {
                asked = true;
                Saved();
                return false;
            },
        });
        ui.Window.RequestClose();
        Assert.IsTrue(asked);
        AssertToastShown(ui, "close request");
    }
}
