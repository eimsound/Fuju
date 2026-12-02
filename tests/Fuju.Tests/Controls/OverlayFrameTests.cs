using Fuju.Testing;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// The overlay controls' steady frames: hovering inside an open menu, a drop-down and a dialog allocates nothing, and
/// every retained frame of a popup's surface and of a window with a dialog equals a full repaint.
/// </summary>
[TestClass]
public sealed class OverlayFrameTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static long Allocated(Action step)
    {
        long bytes = 0;
        for (int pass = 0; pass < 3; pass++) // Warms every call site first.
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++)
                step();
            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        return bytes;
    }

    private static void AssertReplayEqualsRepaint(TestWindow window, WindowHost host, string what)
    {
        Scene scene = window.TestRenderer.LastScene!;
        Quad[] quads = scene.Quads.ToArray();
        MonoSprite[] sprites = scene.MonoSprites.ToArray();
        ShadowPrimitive[] shadows = scene.Shadows.ToArray();
        host.InvalidatePaint();
        Assert.IsTrue(window.FrameAtSameTime(), what);
        Scene full = window.TestRenderer.LastScene!;
        CollectionAssert.AreEqual(full.Quads.ToArray(), quads, what + ": quads");
        CollectionAssert.AreEqual(full.MonoSprites.ToArray(), sprites, what + ": sprites");
        CollectionAssert.AreEqual(full.Shadows.ToArray(), shadows, what + ": shadows");
    }

    [TestMethod]
    public void HoveringThroughAnOpenMenuAllocatesNothingAndReplaysAsARepaint()
    {
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("Menu").MenuFlyout(
            MenuFlyoutItem("One", () => { }, Glyphs.Add, "Ctrl+1"), MenuFlyoutItem("Two", () => { }), MenuFlyoutSeparator(), MenuFlyoutItem("Three", () => { }))), 400, 400);
        ui.Window.Click(button);
        ui.Pump();
        TestPopup popup = ui.Window.Popups[0];
        WindowHost host = ui.Host.OpenPopupHosts[0];
        var level = (MenuLevel)host.Root!.InteractionState!.Semantics!;
        Point a = UITest.CenterOf(level.Items[0]), b = UITest.CenterOf(level.Items[2]);

        popup.Move(a.X, a.Y);
        ui.Settle();
        AssertReplayEqualsRepaint(popup, host, "an item under the pointer");
        int painted = host.PaintContext!.PaintedNodes;
        popup.Move(b.X, b.Y);
        popup.Settle();
        Assert.IsLessThan(painted, host.PaintContext!.PaintedNodes, "only the two items repaint");
        AssertReplayEqualsRepaint(popup, host, "the pointer on another item");

        long bytes = Allocated(() =>
        {
            popup.Move(a.X, a.Y);
            popup.Settle(60);
            popup.Move(b.X, b.Y);
            popup.Settle(60);
        });
        Assert.AreEqual(0, bytes, "hover frames in a menu");
    }

    [TestMethod]
    public void HoveringADropDownsItemsAndADialogsButtonsAllocatesNothing()
    {
        var selected = new Signal<string?>("B");
        ComboBoxNode<string, string> box = null!;
        StackLayout ask = null!;
        using var ui = Harness.Open(() => Column(
            box = ComboBox(() => selected.Value, v => selected.Value = v, ["A", "B", "C"]),
            ask = Button("Ask", async () => await Dialog.Show(new ContentDialog { Title = "T", PrimaryButtonText = "OK", CloseButtonText = "Cancel" }))), 500, 500);
        ui.Window.Click(box);
        ui.Pump();
        TestPopup popup = ui.Window.Popups[0];
        Point a = UITest.CenterOf(box.ItemRows[0]), c = UITest.CenterOf(box.ItemRows[2]);
        long bytes = Allocated(() =>
        {
            popup.Move(a.X, a.Y);
            popup.Settle(60);
            popup.Move(c.X, c.Y);
            popup.Settle(60);
        });
        Assert.AreEqual(0, bytes, "hover frames in a drop-down");
        AssertReplayEqualsRepaint(popup, ui.Host.OpenPopupHosts[0], "a drop-down item under the pointer");
        ui.Window.Press(Key.Escape);
        ui.Pump();

        ui.Window.Click(ask);
        ui.Pump();
        var root = ((OverlayLayers)ui.Host.Layers!).Roots[0];
        Node card = root.Children[0];
        Node commands = card.Children[1];
        Point ok = UITest.CenterOf(commands.Children[0]), cancel = UITest.CenterOf(commands.Children[1]);
        bytes = Allocated(() =>
        {
            ui.Window.Move(ok.X, ok.Y);
            ui.Window.Settle(60);
            ui.Window.Move(cancel.X, cancel.Y);
            ui.Window.Settle(60);
        });
        Assert.AreEqual(0, bytes, "hover frames over a dialog");
        AssertReplayEqualsRepaint(ui.Window, ui.Host, "a dialog's button under the pointer");
    }

    [TestMethod]
    public void AnOpenTooltipsWindowIsIdleAndTheOwnerReplays()
    {
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(Spacer().Height(100), button = Button("Tip", () => { }).ToolTip("Hello")), 400, 300);
        Point p = UITest.CenterOf(button);
        ui.Window.Move(p.X, p.Y);
        ui.Window.Wait(TimeSpan.FromMilliseconds(900));
        ui.Pump();
        Assert.HasCount(1, ui.Window.Popups);
        Assert.AreEqual(0, ui.Settle(), "nothing asks for frames while a tooltip is open");
        AssertReplayEqualsRepaint(ui.Window.Popups[0], ui.Host.OpenPopupHosts[0], "the tooltip's surface");
        AssertReplayEqualsRepaint(ui.Window, ui.Host, "the owner with its tooltip open");
    }
}
