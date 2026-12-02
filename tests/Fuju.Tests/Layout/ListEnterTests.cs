using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

/// <summary>
/// The enter animation of lazy <c>List</c> items: it belongs to an item joining the list, not to a node the list
/// creates again because scrolling brought an existing item back into view.
/// </summary>
/// <remarks>
/// The list mounts a fresh node each time an item is materialised, and <c>Node.Mount</c> starts the enter animation
/// of a node mounted while the window is showing; the list tells the two apart, so an item scrolled back into view
/// does not play it. These tests pin that, and run.
/// </remarks>
[TestClass]
public sealed class ListEnterTests
{
    private static readonly Color Black = Color.Rgb(0, 0, 0);

    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void AnItemScrolledBackIntoViewDoesNotEnterAgain()
    {
        var items = new StateList<int>();
        for (int i = 0; i < 1000; i++)
            items.Add(i);
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => items, i => i, _ => Stack().Height(20).Background(Black)
                .Enter(s => s.Opacity(0), FluentMotion.ControlFaster))).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);
        Assert.AreEqual(0, ui.Scene.LayerComposites.Length, "items there when the window opens do not enter");

        list.ScrollToItem(500);
        ui.Window.Frame();
        list.ScrollToItem(0);
        ui.Window.Frame();
        ui.Window.Frame();
        Assert.AreEqual(0, ui.Scene.LayerComposites.Length, "items brought back by scrolling are drawn at full opacity");
    }
}
