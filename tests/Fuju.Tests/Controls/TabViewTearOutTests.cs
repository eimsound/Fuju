using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class TabViewTearOutTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed record TabDoc(int Id, string Title, bool Pinned = false);

    private static void CloseAllWindows(Harness ui)
    {
        for (int i = ui.Platform.Windows.Count - 1; i >= 0; i--)
        {
            if (!ui.Platform.Windows[i].IsClosed)
                ((WindowHost)ui.Platform.Windows[i].Events).Close();
        }
    }

    private static float ShiftOf(Node header) => header.StyleDataOrNull?.Current.Translation.X ?? 0f;

    [TestMethod]
    public void VerticalTearOutOpensNewWindowWithContentPositionAndNeighborSelection()
    {
        StateList<TabDoc> docs = [new(1, "Alpha"), new(2, "Beta"), new(3, "Gamma")];
        var selected = new Signal<int>(2);
        var opened = new List<(TabDoc Item, WindowHost Host)>();
        KeyedTabViewNode<TabDoc, int> tabs = null!;

        using var ui = Harness.Open(new Window("Main", new Size(600, 300), () =>
            tabs = TabView(
                    () => docs,
                    d => d.Id,
                    d => TabViewItem(d.Title, () => Text($"Editing {d.Title}")),
                    () => selected.Value,
                    id => selected.Value = id,
                    move: (d, index) => docs.Move(docs.IndexOf(d), index))
                .TearOutToWindow(
                    d => docs.Remove(d),
                    defaultWindowSize: new Size(420, 280),
                    onWindowOpened: (item, host) => opened.Add((item, host)))));

        try
        {
            Node betaHeader = tabs.Headers[1];
            Point press = UITest.CenterOf(betaHeader);
            Point localStart = new(press.X - betaHeader.BoundsInWindow.X, press.Y - betaHeader.BoundsInWindow.Y);
            Point gammaSlot = UITest.CenterOf(tabs.Headers[2]);
            Rect strip = tabs.Headers[1].Parent!.Parent!.BoundsInWindow;

            ui.Window.Move(press);
            ui.Window.Down(press);
            Finish(ui);

            // Drag horizontally over Gamma first so Gamma shifts aside.
            ui.Window.Move(gammaSlot);
            Finish(ui);
            Assert.IsFalse(tabs.IsTearingOut);
            Assert.AreNotEqual(0f, ShiftOf(tabs.Headers[2]));

            // Drag vertically below the tear-out threshold.
            var dropPoint = new Point(press.X + 40f, strip.Bottom + KeyedTabViewNode<TabDoc, int>.DefaultTearOutThreshold + 24f);
            ui.Window.Move(dropPoint);
            Finish(ui);

            Assert.IsTrue(tabs.IsTearingOut);
            Assert.AreEqual(0f, ShiftOf(tabs.Headers[2]), 0.01f, "Sibling shifts reset once tab tears out.");

            ui.Window.Up(dropPoint);
            ui.Pump();

            Assert.IsFalse(tabs.IsTearingOut);
            Assert.HasCount(2, ui.Platform.Windows);
            Assert.HasCount(2, docs);
            CollectionAssert.AreEqual(new[] { "Alpha", "Gamma" }, docs.Select(d => d.Title).ToArray());
            Assert.AreEqual(3, selected.Value, "Removing selected tab 1 selects its neighbor Gamma.");

            Assert.HasCount(1, opened);
            Assert.AreEqual("Beta", opened[0].Item.Title);
            TestWindow newWindow = ui.Platform.Windows[1];
            Assert.AreEqual("Beta", newWindow.Title);
            Assert.AreEqual(new Size(420, 280), newWindow.Size);
            Point expectedPos = new(
                ui.Window.Position.X + dropPoint.X - localStart.X,
                ui.Window.Position.Y + dropPoint.Y - localStart.Y);
            Assert.AreEqual(expectedPos.X, newWindow.Position.X, 0.5f);
            Assert.AreEqual(expectedPos.Y, newWindow.Position.Y, 0.5f);

            WindowHost newHost = opened[0].Host;
            newWindow.Settle();
            Assert.IsNotNull(Find<TextNode>(newHost.Root!, t => t.Content == "Editing Beta"));
        }
        finally
        {
            CloseAllWindows(ui);
        }
    }

    [TestMethod]
    public void ATabDoesNotTearOutWhereTheApplicationHasOneWindow()
    {
        StateList<TabDoc> docs = [new(1, "Alpha"), new(2, "Beta")];
        KeyedTabViewNode<TabDoc, int> tabs = null!;
        using var ui = Harness.Open(() =>
            tabs = TabView(() => docs, d => d.Id, d => TabViewItem(d.Title, () => Text(d.Title)), () => 1, _ => { })
                .TearOutToWindow(d => docs.Remove(d)),
            width: 600, height: 300, configure: p => p.SupportsMultipleWindows = false);

        Point start = UITest.CenterOf(tabs.Headers[1]);
        Point outside = new(start.X, tabs.Headers[1].BoundsInWindow.Bottom + KeyedTabViewNode<TabDoc, int>.DefaultTearOutThreshold + 20f);
        ui.Window.Move(start);
        ui.Window.Down(start);
        ui.Window.Move(outside);
        Finish(ui);
        Assert.IsFalse(tabs.IsTearingOut);
        ui.Window.Up(outside);
        ui.Pump();

        Assert.HasCount(1, ui.Platform.Windows);
        Assert.HasCount(2, docs, "the tab stays");
    }

    [TestMethod]
    public void DraggingBackInsideStripCancelsTearOutAndReordersNormally()
    {
        StateList<TabDoc> docs = [new(1, "Alpha"), new(2, "Beta"), new(3, "Gamma")];
        var selected = new Signal<int>(1);
        KeyedTabViewNode<TabDoc, int> tabs = null!;

        using var ui = Harness.Open(() =>
            tabs = TabView(
                    () => docs,
                    d => d.Id,
                    d => TabViewItem(d.Title, () => Text(d.Title)),
                    () => selected.Value,
                    id => selected.Value = id,
                    move: (d, index) => docs.Move(docs.IndexOf(d), index))
                .TearOutToWindow(d => docs.Remove(d)),
            width: 600, height: 300);

        try
        {
            Point start = UITest.CenterOf(tabs.Headers[0]);
            Point slot2 = UITest.CenterOf(tabs.Headers[2]);
            Rect headerRect = tabs.Headers[0].BoundsInWindow;
            Point outside = new(start.X + 20f, headerRect.Bottom + KeyedTabViewNode<TabDoc, int>.DefaultTearOutThreshold + 20f);

            ui.Window.Move(start);
            ui.Window.Down(start);
            ui.Window.Move(outside);
            Finish(ui);
            Assert.IsTrue(tabs.IsTearingOut);

            // Drag back onto slot 2 and release inside the strip.
            ui.Window.Move(slot2);
            Finish(ui);
            Assert.IsFalse(tabs.IsTearingOut);

            ui.Window.Up(slot2);
            ui.Pump();

            Assert.HasCount(1, ui.Platform.Windows);
            CollectionAssert.AreEqual(new[] { "Beta", "Gamma", "Alpha" }, docs.Select(d => d.Title).ToArray());
        }
        finally
        {
            CloseAllWindows(ui);
        }
    }

    [TestMethod]
    public void EscapeAndCanTearOutPredicateControlTearOut()
    {
        StateList<TabDoc> docs =
        [
            new(1, "Pinned", Pinned: true),
            new(2, "Scratch", Pinned: false),
        ];
        var selected = new Signal<int>(1);
        KeyedTabViewNode<TabDoc, int> tabs = null!;

        using var ui = Harness.Open(() =>
            tabs = TabView(
                    () => docs,
                    d => d.Id,
                    d => TabViewItem(d.Title, () => Text(d.Title)),
                    () => selected.Value,
                    id => selected.Value = id,
                    move: (d, index) => docs.Move(docs.IndexOf(d), index))
                .TearOutToWindow(
                    d => docs.Remove(d),
                    canTearOut: d => !d.Pinned),
            width: 600, height: 300);

        try
        {
            // Pinned tab cannot tear out vertically.
            Point pinnedStart = UITest.CenterOf(tabs.Headers[0]);
            Point below = new(pinnedStart.X, tabs.Headers[0].BoundsInWindow.Bottom + 80f);
            ui.Window.Move(pinnedStart);
            ui.Window.Down(pinnedStart);
            ui.Window.Move(below);
            Finish(ui);
            Assert.IsFalse(tabs.IsTearingOut);
            ui.Window.Up(below);
            ui.Pump();
            Assert.HasCount(1, ui.Platform.Windows);
            Assert.HasCount(2, docs);

            // Unpinned tab begins tear-out, then Escape cancels it cleanly.
            Point scratchStart = UITest.CenterOf(tabs.Headers[1]);
            Point scratchBelow = new(scratchStart.X, tabs.Headers[1].BoundsInWindow.Bottom + 80f);
            ui.Window.Move(scratchStart);
            ui.Window.Down(scratchStart);
            ui.Window.Move(scratchBelow);
            Finish(ui);
            Assert.IsTrue(tabs.IsTearingOut);

            ui.Window.Press(Key.Escape);
            ui.Pump();
            Assert.IsFalse(tabs.IsTearingOut);
            Assert.HasCount(1, ui.Platform.Windows);
            Assert.HasCount(2, docs);
        }
        finally
        {
            CloseAllWindows(ui);
        }
    }

    [TestMethod]
    public void WorksWithoutMoveCallbackForDynamicallyAddedTabsWithCustomFactoryAndRtl()
    {
        StateList<TabDoc> docs = [new(1, "One"), new(2, "Two")];
        var selected = new Signal<int>(1);
        KeyedTabViewNode<TabDoc, int> tabs = null!;

        using var ui = Harness.Open(new Window("RTL", new Size(600, 300), () =>
            tabs = TabView(
                    () => docs,
                    d => d.Id,
                    d => TabViewItem(d.Title, () => Text($"Body {d.Title}")),
                    () => selected.Value,
                    id => selected.Value = id,
                    move: null)
                .TearOutToWindow(
                    d => docs.Remove(d),
                    createWindow: e => new Window($"Detached: {e.Tab.Header}", new Size(360, 220), e.Tab.Content)
                    {
                        Position = e.ScreenPosition,
                        Direction = e.SourceWindow.Direction,
                    },
                    threshold: 25f))
        {
            Direction = LayoutDirection.RightToLeft,
        });

        try
        {
            // Dynamically add a tab AFTER TearOutToWindow was attached, then tear it out.
            var added = new TabDoc(3, "Three");
            docs.Add(added);
            ui.Pump();

            Node header = tabs.Headers[2];
            Point start = UITest.CenterOf(header);
            Point below = new(start.X, header.BoundsInWindow.Bottom + 45f);

            ui.Window.Move(start);
            ui.Window.Down(start);
            ui.Window.Move(below);
            Finish(ui);
            Assert.IsTrue(tabs.IsTearingOut);

            ui.Window.Up(below);
            ui.Pump();

            Assert.HasCount(2, ui.Platform.Windows);
            Assert.AreEqual("Detached: Three", ui.Platform.Windows[1].Title);
            Assert.AreEqual(new Size(360, 220), ui.Platform.Windows[1].Size);
            var openedHost = (WindowHost)ui.Platform.Windows[1].Events;
            Assert.AreEqual(LayoutDirection.RightToLeft, openedHost.Direction);
            ui.Platform.Windows[1].Settle();
            Assert.IsNotNull(Find<TextNode>(openedHost.Root!, t => t.Content == "Body Three"));
        }
        finally
        {
            CloseAllWindows(ui);
        }
    }
}
