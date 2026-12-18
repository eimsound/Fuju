using Fuju.Input;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Input;

[TestClass]
public sealed class ContextRequestTests
{
    [TestMethod]
    public void ALongPressThatShowedSomethingHearsTheFingerLiftOnceAndClicksNothing()
    {
        int holds = 0, released = 0, clicks = 0;
        bool hadWindow = false;
        var tip = new Signal<bool>(false);
        Node button = null!;
        using var ui = UITest.Mount(() => Column(
            button = Button("Save", () => clicks++).OnContextRequested(e =>
            {
                if (e.Source != ContextRequestSource.Hold)
                    return;
                holds++;
                e.Handled = true;
                tip.Value = true; // What the long press shows: a popup over the finger.
                e.WhenReleased(() =>
                {
                    released++;
                    hadWindow = AppWindow.TryGetCurrent(out _);
                    tip.Value = false;
                });
            }),
            ShowPopup(() => tip.Value, () => Text("Saves the file"))));
        Point p = UITest.CenterOf(button);

        ui.Window.TouchDown(p);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(520));
        Assert.AreEqual(1, holds);
        ui.RunUntilIdle();
        Assert.IsTrue(tip.Value);
        ui.AdvanceTime(TimeSpan.FromSeconds(3));
        Assert.AreEqual(0, released, "the finger is still down");
        ui.Window.TouchUp(p);
        ui.RunUntilIdle();
        Assert.AreEqual(1, released, "the popup the long press opened does not keep the lift from its handler");
        Assert.IsTrue(hadWindow, "the callback runs as a handler does, in its window");
        Assert.IsFalse(tip.Value);
        Assert.AreEqual(0, clicks, "the long press clicked nothing");

        // A cancelled touch ends it as well; a tap asks for nothing.
        ui.Window.TouchDown(p);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(520));
        ui.Window.TouchCancel(p);
        Assert.AreEqual(2, released);
        ui.RunUntilIdle(); // The popup has gone.
        ui.Window.TouchDown(p);
        ui.Window.TouchUp(p);
        ui.RunUntilIdle();
        Assert.AreEqual(2, released);
        Assert.AreEqual(1, clicks);
    }
}
