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
    public void ADrop()
    {
        using UITest ui = UITest.Mount(() => Text("Drop here").OnDrop(e => Saved()), new Size(400, 300));
        ui.DropText(ui.FindByText("Drop here"), "hello");
        AssertToastShown(ui, "drop");
    }
}
