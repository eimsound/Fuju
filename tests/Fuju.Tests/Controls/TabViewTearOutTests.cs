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
            Find<TextNode>(newHost.Root!, t => t.Content == "Editing Beta");
        }
        finally
        {
            CloseAllWindows(ui);
        }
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

    private sealed class Strip(params TabDoc[] docs)
    {
        public StateList<TabDoc> Docs { get; } = [.. docs];

        public Signal<int> Selected { get; } = new(docs[0].Id);

        public KeyedTabViewNode<TabDoc, int> Tabs { get; private set; } = null!;

        public List<TabDragResult> Results { get; } = [];

        public string Titles => string.Join(",", Docs.Select(d => d.Title));

        public Node Build() => Tabs = TabView(() => Docs, d => d.Id, d => TabViewItem(d.Title, () => Text(d.Title)),
                () => Selected.Value, id => Selected.Value = id, move: (d, i) => Docs.Move(Docs.IndexOf(d), i))
            .TearOutToWindow(d => Docs.Remove(d))
            .OnTabStripDrop(e =>
            {
                Docs.Insert(e.Index, e.Item);
                Selected.Value = e.Item.Id;
            }, canDrop: e => !e.Item.Pinned)
            .OnTabDragCompleted(e => Results.Add(e.Result));
    }

    private static void DragTo(Harness ui, Node header, Point to)
    {
        Point from = UITest.CenterOf(header);
        ui.Window.Move(from);
        ui.Window.Down(from);
        ui.Window.Move(new Point(from.X + 20, from.Y));
        ui.Window.Move(to);
        Finish(ui);
    }

    [TestMethod]
    public void ATabIsDroppedOnTheStripOfAnotherWindow()
    {
        var left = new Strip(new(1, "One"), new(2, "Two"), new(3, "Pinned", Pinned: true));
        var right = new Strip(new(11, "Eleven"), new(12, "Twelve"));
        using var ui = Harness.Open(new Window("Left", new Size(600, 300), left.Build) { Position = new Point(100, 100) });
        try
        {
            ui.Host.OpenWindow(new Window("Right", new Size(600, 300), right.Build) { Position = new Point(900, 150) });
            ui.Pump();
            TestWindow other = ui.Platform.Windows[1];
            other.Settle();

            // Over the second tab's first half, which lies 800 to the right and 50 below in this window.
            Point origin = other.Position, mine = ui.Window.Position;
            Rect twelve = right.Tabs.Headers[1].BoundsInWindow;
            Point Over(Rect header, float x) => new(header.X + x + origin.X - mine.X, header.Y + 10 + origin.Y - mine.Y);
            DragTo(ui, left.Tabs.Headers[2], Over(twelve, 10));
            other.Wait(TimeSpan.FromSeconds(1));
            Assert.AreEqual(twelve.X, right.Tabs.Headers[1].BoundsInWindow.X, 0.5f, "a tab it does not take opens no room");
            ui.Window.Press(Key.Escape);
            ui.Pump();

            DragTo(ui, left.Tabs.Headers[0], Over(twelve, 10));
            Assert.IsFalse(left.Tabs.IsTearingOut);
            other.Wait(TimeSpan.FromSeconds(1));
            Assert.IsGreaterThan(twelve.X + 50, right.Tabs.Headers[1].BoundsInWindow.X, "the tabs make room");
            ui.Window.Up(Over(twelve, 10));
            ui.Pump();
            other.Settle();

            Assert.AreEqual("Eleven,One,Twelve", right.Titles);
            Assert.AreEqual(1, right.Selected.Value);
            Assert.AreEqual("Two,Pinned", left.Titles);
            Assert.AreEqual(2, left.Selected.Value);
            Assert.HasCount(2, ui.Platform.Windows, "no window was opened for it");
            CollectionAssert.AreEqual(new[] { TabDragResult.None, TabDragResult.DroppedOnStrip }, left.Results);
        }
        finally
        {
            CloseAllWindows(ui);
        }
    }

    [TestMethod]
    public void ATabHeldOverAnotherStripAndTakenAwayLeavesItAsItWas()
    {
        var top = new Strip(new(1, "One"), new(2, "Two"));
        var bottom = new Strip(new(11, "Eleven"), new(12, "Twelve"));
        using var ui = Harness.Open(() => Column(top.Build().Height(150), bottom.Build().Height(150)), width: 600, height: 300);
        Rect eleven = bottom.Tabs.Headers[0].BoundsInWindow;
        DragTo(ui, top.Tabs.Headers[0], new Point(eleven.X + 10, eleven.Y + 10));
        Assert.IsGreaterThan(eleven.X + 50, bottom.Tabs.Headers[0].BoundsInWindow.X);
        Point second = UITest.CenterOf(top.Tabs.Headers[1]);
        ui.Window.Move(second);
        Finish(ui);
        Assert.AreEqual(eleven.X, bottom.Tabs.Headers[0].BoundsInWindow.X, 0.5f);
        ui.Window.Up(second);
        ui.Pump();
        Assert.AreEqual("Eleven,Twelve", bottom.Titles);
        Assert.AreEqual("Two,One", top.Titles);
        CollectionAssert.AreEqual(new[] { TabDragResult.Reordered }, top.Results);
    }

    [TestMethod]
    public void ADragThatIsCancelledAsItStartsMovesNothing()
    {
        var strip = new Strip(new(1, "One"), new(2, "Two"));
        using var ui = Harness.Open(() => ((KeyedTabViewNode<TabDoc, int>)strip.Build()).OnTabDragStarting(e => e.Cancel = e.Item.Id == 1), width: 600, height: 300);
        Point two = UITest.CenterOf(strip.Tabs.Headers[1]);
        DragTo(ui, strip.Tabs.Headers[0], two);
        Assert.AreEqual(0, ShiftOf(strip.Tabs.Headers[0]));
        ui.Window.Up(two);
        ui.Pump();
        Assert.AreEqual("One,Two", strip.Titles);
        Assert.IsEmpty(strip.Results);
    }
}
