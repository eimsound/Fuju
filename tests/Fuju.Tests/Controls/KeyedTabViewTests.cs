using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>Tabs from the application's list: closing removes through its state, dragging reorders it, the add button adds.</summary>
[TestClass]
public sealed class KeyedTabViewTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed class Doc(int id, string name)
    {
        public int Id { get; } = id;

        public string Name { get; } = name;
    }

    private sealed class Model
    {
        public readonly StateList<Doc> Docs = new() { new Doc(1, "One"), new Doc(2, "Two"), new Doc(3, "Three") };
        public readonly Signal<int> Selected = new(1);
        public int Next = 4;
        public int Created;
    }

    private static Harness Open(Model m, out KeyedTabViewNode<Doc, int> tabs, LayoutDirection direction = LayoutDirection.LeftToRight)
    {
        KeyedTabViewNode<Doc, int> made = null!;
        Harness ui = Harness.Open(() => made = TabView(() => m.Docs, d => d.Id,
            d =>
            {
                m.Created++;
                return TabViewItem(d.Name, () => Text("Content " + d.Name), () => m.Docs.Remove(d));
            },
            () => m.Selected.Value, id => m.Selected.Value = id,
            move: (d, index) =>
            {
                m.Docs.Remove(d);
                m.Docs.Insert(index, d);
            },
            add: () => m.Docs.Add(new Doc(m.Next, "New " + m.Next++))).Direction(direction), 800, 300);
        tabs = made;
        return ui;
    }

    private static string[] Names(KeyedTabViewNode<Doc, int> tabs)
    {
        var names = new string[tabs.Headers.Length];
        for (int i = 0; i < names.Length; i++)
            names[i] = ((TextNode)tabs.Headers[i].Children[0]).Content;
        return names;
    }

    [TestMethod]
    public void ClosingRemovesTheTabThroughTheApplicationsStateAndSelectsTheNextOne()
    {
        var m = new Model();
        using Harness ui = Open(m, out KeyedTabViewNode<Doc, int> tabs);
        Assert.AreEqual(3, m.Created);
        Node two = tabs.Headers[1];
        ui.Window.Click(two);
        ui.Pump();
        Assert.AreEqual(2, m.Selected.Value);
        Node close = two.Children[^1].Children[0];
        ui.Window.Click(close);
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "One", "Three" }, Names(tabs));
        Assert.AreEqual(3, m.Selected.Value, "the tab at the closed one's index is selected");
        Assert.AreEqual(3, m.Created, "the kept tabs keep their nodes");
        Assert.IsTrue(ui.All<TextNode>().Exists(t => t.Content == "Content Three"));
    }

    [TestMethod]
    public void DraggingATabMovesItInTheApplicationsList()
    {
        var m = new Model();
        using Harness ui = Open(m, out KeyedTabViewNode<Doc, int> tabs);
        Point from = UITest.CenterOf(tabs.Headers[0]);
        Point to = UITest.CenterOf(tabs.Headers[2]);
        ui.Window.Move(from.X, from.Y);
        ui.Window.Down(from.X, from.Y);
        ui.Window.DragThreshold = 6;
        ui.Window.Move(from.X + 11, from.Y);
        Reactive.Flush();
        Assert.AreEqual(1f, tabs.Headers[0].GroupOpacity, 0.01f, "not yet twice the system's drag threshold");
        ui.Window.Move(from.X + 13, from.Y);
        Reactive.Flush();
        Assert.AreEqual(0.8f, tabs.Headers[0].GroupOpacity, 0.01f, "the dragged tab is at 80 %");
        ui.Window.Move(to.X, to.Y);
        ui.Window.Up(to.X, to.Y);
        ui.Pump();
        Assert.AreEqual(1, m.Docs[2].Id);
        Assert.AreEqual(1, m.Selected.Value, "a drag does not change the selection");
    }

    [TestMethod]
    public void ADraggedTabIsHitWhereItIsDrawnAndKeepsThePointItWasGrabbedAtUnderThePointer()
    {
        var m = new Model();
        using Harness ui = Open(m, out KeyedTabViewNode<Doc, int> tabs);
        Node dragged = tabs.Headers[0];
        Point from = UITest.CenterOf(dragged);
        Point grabbed = dragged.PointFromWindow(from);
        Point to = UITest.CenterOf(tabs.Headers[2]);
        float slot = tabs.Headers[1].BoundsInWindow.X;
        ui.Window.DragThreshold = 6;
        ui.Window.Move(from.X, from.Y);
        ui.Window.Down(from.X, from.Y);
        for (float x = from.X + 13; x < to.X; x += 17)
        {
            ui.Window.Move(x, from.Y);
            ui.Settle();
            // Moved with the pointer: hit under it, which stays at the point it was grabbed at (the capture's coordinates).
            Assert.IsTrue(dragged.IsAncestorOrSelf(ui.Host.HitTest(new Point(x, from.Y))), "the dragged tab under the pointer at " + x);
            Assert.AreEqual(grabbed.X, dragged.PointFromWindow(new Point(x, from.Y)).X, 0.01f, "at " + x);
        }

        // Past the second tab's middle, the second tab moves into the first one's slot, and is hit there.
        Assert.AreEqual(dragged.BoundsInWindow.Width, slot - tabs.Headers[1].BoundsInWindow.X, 0.01f);
        Point neighbour = UITest.CenterOf(tabs.Headers[1]);
        Assert.IsTrue(tabs.Headers[1].IsAncestorOrSelf(ui.Host.HitTest(new Point(neighbour.X - 20, neighbour.Y))), "the displaced tab where it is drawn");

        ui.Window.Move(to.X, to.Y);
        ui.Window.Up(to.X, to.Y);
        ui.Pump();
    }

    private static void CloseSelected(UITest ui)
    {
        ui.Click(ui.FindByText(ui.Find<StringTabs>().Selected));
        ui.Press(Key.FromNamed(NamedKey.F4), KeyModifiers.Control);
    }

    [TestMethod]
    public void ClosingTheSelectedTabAfterOneBeforeItWasRemovedSelectsTheOneAtItsIndex()
    {
        using UITest ui = UITest.Mount(() => new StringTabs());
        StringTabs plain = ui.Find<StringTabs>();
        plain.Open.Remove("A");
        ui.RunUntilIdle();
        Assert.AreEqual(1, ui.Find<KeyedTabViewNode<string, string>>().SelectedIndex, "C moved to index 1");

        CloseSelected(ui);
        CollectionAssert.AreEqual(new[] { "B" }, plain.Open.ToArray());
        Assert.AreEqual("B", plain.Selected);
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Content B" }));
    }

    private sealed class Named(int id, string name)
    {
        public int Id { get; } = id;

        public Signal<string> Name { get; } = new(name);
    }

    [TestMethod]
    public void AHeaderFollowsWhatItsTabReadsAndANewItemOfTheSameKey()
    {
        var docs = new StateList<Named> { new(1, "Notes"), new(2, "Plans") };
        var selected = new Signal<int>(1);
        Named? closedWith = null;
        using UITest ui = UITest.Mount(() => TabView(() => docs, d => d.Id, d => TabViewItem(d.Name.Value, () => Text("Body"), () => closedWith = d),
            () => selected.Value, id => selected.Value = id));
        KeyedTabViewNode<Named, int> tabs = ui.Find<KeyedTabViewNode<Named, int>>();
        Node notes = tabs.Headers[0];

        docs[0].Name.Value = "Notes (edited)";
        ui.RunUntilIdle();
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Notes (edited)" }), "a tracked name");

        var replacement = new Named(1, "Notes v2");
        docs[0] = replacement;
        ui.RunUntilIdle();
        Assert.AreSame(notes, tabs.Headers[0], "the same key keeps its header");
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Notes v2" }), "a new item of the same key");
        ui.Click(notes.Children[^1].Children[0]);
        Assert.AreSame(replacement, closedWith, "the close request is the new item's");
    }

    [TestMethod]
    public void ATabThatStopsBeingClosableLosesItsCloseButtonAndGetsItBack()
    {
        var pinned = new Signal<bool>(false);
        int closed = 0;
        KeyedTabViewNode<string, string> tabs = null!;
        using Harness ui = Harness.Open(() => tabs = TabView(() => new[] { "One", "Two" }, s => s,
            s => TabViewItem(s, () => Text("Content " + s), pinned.Value ? null : () => closed++), () => "One", _ => { }), 800, 300);
        Node header = tabs.Headers[0];
        Assert.AreEqual(2, header.Children.Length, "text and close button");
        for (int round = 1; round <= 2; round++)
        {
            pinned.Value = true;
            ui.Settle();
            Assert.AreSame(header, tabs.Headers[0]);
            Assert.AreEqual(1, header.Children.Length, "text only");
            header.Focus();
            ui.Window.Press(Key.FromNamed(NamedKey.F4), KeyModifiers.Control);
            Assert.AreEqual((round - 1) * 2, closed, "Ctrl+F4 closes no tab that cannot be closed");

            pinned.Value = false;
            ui.Settle();
            Assert.AreEqual(2, header.Children.Length, "the close button is back");
            ui.Window.Click(header.Children[^1].Children[0]);
            ui.Window.Press(Key.FromNamed(NamedKey.F4), KeyModifiers.Control);
            Assert.AreEqual(round * 2, closed);
        }
    }

    [TestMethod]
    public void AHeaderFollowsTheIconAndTheContentItsTabGives()
    {
        var icon = new Signal<VectorPath?>(null);
        var dirty = new Signal<bool>(false);
        KeyedTabViewNode<string, string> tabs = null!;
        using Harness ui = Harness.Open(() => tabs = TabView(() => new[] { "One" }, s => s,
            s => TabViewItem(dirty.Value ? Slot(() => Row(Text(s), Text("*")), s + ", modified") : s, () => Text("Body"), () => { }, icon.Value),
            () => "One", _ => { }), 800, 300);
        Node header = tabs.Headers[0], title = header.Children[0], close = header.Children[1];

        icon.Value = Glyphs.Add;
        ui.Settle();
        Assert.HasCount(3, header.Children.ToArray());
        Assert.AreSame(title, header.Children[1], "a text keeps its node");
        Node shown = header.Children[0];
        dirty.Value = true;
        ui.Settle();
        Assert.AreSame(shown, header.Children[0], "so does an icon whose path is the same");
        Assert.IsTrue(ui.All<TextNode>().Exists(t => t.Content == "*"));
        Assert.AreSame(close, header.Children[2]);

        icon.Value = null;
        dirty.Value = false;
        ui.Settle();
        Assert.HasCount(2, header.Children.ToArray());
        Assert.IsFalse(ui.All<TextNode>().Exists(t => t.Content == "*"));
        Assert.AreEqual("One", ((TextNode)header.Children[0]).Content);
    }

    [TestMethod]
    public void EveryTabsHeaderIsReachedOnceThoseAddedLaterIncluded()
    {
        var m = new Model();
        var reached = new List<string>();
        using Harness ui = Harness.Open(() => TabView(() => m.Docs, d => d.Id,
                d => TabViewItem(d.Name, () => Text(d.Name)).ItemContainer(_ => reached.Add("tab " + d.Name)),
                () => m.Selected.Value, id => m.Selected.Value = id)
            .ItemContainer((d, header) =>
            {
                reached.Add(d.Name);
                header.TestId("tab-" + d.Id);
            }), 800, 300);
        CollectionAssert.AreEqual(new[] { "tab One", "tab Two", "tab Three", "One", "Two", "Three" }, reached);
        reached.Clear();
        m.Docs.Add(new Doc(4, "Four"));
        ui.Settle();
        CollectionAssert.AreEqual(new[] { "tab Four", "Four" }, reached);
    }

    [TestMethod]
    public void TheStripIsOneTabStopWhereverFocusWasInIt()
    {
        var m = new Model();
        KeyedTabViewNode<Doc, int> tabs = null!;
        using Harness ui = Harness.Open(() => Column(Button("Before", () => { }),
            tabs = TabView(() => m.Docs, d => d.Id, d => TabViewItem(d.Name, () => Text(d.Name)), () => m.Selected.Value, id => m.Selected.Value = id).Height(200),
            Button("After", () => { })), 800, 300);
        ui.Window.Tab();
        Node before = ui.Host.FocusedNode!;
        ui.Window.Tab();
        Assert.AreSame(tabs.Headers[0], ui.Host.FocusedNode, "the selected tab");
        ui.Window.Press(Key.FromNamed(NamedKey.End));
        Assert.AreSame(tabs.Headers[2], ui.Host.FocusedNode);
        ui.Window.Tab(backward: true);
        Assert.AreSame(before, ui.Host.FocusedNode, "the selected tab is no stop on the way out");
        ui.Window.Tab();
        Assert.AreSame(tabs.Headers[0], ui.Host.FocusedNode, "and is one again on the way in");

        m.Docs.RemoveAt(0);
        ui.Pump();
        before.Focus();
        ui.Window.Tab();
        Assert.AreSame(tabs.Headers[0], ui.Host.FocusedNode, "the tab selected in its place");
    }

    [TestMethod]
    public void AltShiftArrowMovesTheFocusedTabWhichKeepsFocus()
    {
        foreach (LayoutDirection direction in new[] { LayoutDirection.LeftToRight, LayoutDirection.RightToLeft })
        {
            var m = new Model();
            using Harness ui = Open(m, out KeyedTabViewNode<Doc, int> tabs, direction);
            Key onward = Key.FromNamed(direction == LayoutDirection.LeftToRight ? NamedKey.ArrowRight : NamedKey.ArrowLeft);
            Node one = tabs.Headers[0];
            one.Focus();
            for (int i = 0; i < 3; i++) // The last goes nowhere: the tab is at the end.
            {
                ui.Window.Press(onward, KeyModifiers.Alt | KeyModifiers.Shift);
                ui.Pump();
            }

            CollectionAssert.AreEqual(new[] { "Two", "Three", "One" }, Names(tabs), direction.ToString());
            Assert.AreSame(one, tabs.Headers[2]);
            Assert.AreSame(one, ui.Host.FocusedNode);
        }
    }

    [TestMethod]
    public void TheMiddleButtonClosesTheTabItIsPressedAndReleasedOver()
    {
        var m = new Model();
        using Harness ui = Open(m, out KeyedTabViewNode<Doc, int> tabs);
        Point two = UITest.CenterOf(tabs.Headers[1]), three = UITest.CenterOf(tabs.Headers[2]);
        ui.Window.Move(two);
        ui.Window.Down(two, PointerButton.Middle);
        ui.Window.Move(three);
        ui.Window.Up(three, PointerButton.Middle);
        ui.Pump();
        Assert.HasCount(3, m.Docs, "released over another tab");
        ui.Window.Down(three, PointerButton.Middle);
        ui.Window.Up(three, PointerButton.Middle);
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "One", "Two" }, Names(tabs));
        Assert.AreEqual(1, m.Selected.Value, "and selects nothing");
    }

    [TestMethod]
    public void TabsSlideToTheirNewPlacesAndAreHitWhereTheyAreDrawn()
    {
        foreach (LayoutDirection direction in new[] { LayoutDirection.LeftToRight, LayoutDirection.RightToLeft })
        {
            var m = new Model();
            using Harness ui = Open(m, out KeyedTabViewNode<Doc, int> tabs, direction);
            Node three = tabs.Headers[2];
            float drawn = three.BoundsInWindow.X, add = tabs.AddButton!.BoundsInWindow.X;
            m.Docs.RemoveAt(1);
            Reactive.Flush();
            ui.Window.FrameAtSameTime();
            Assert.AreEqual(drawn, three.BoundsInWindow.X, 25, direction + ": it starts from where it was");
            Assert.AreEqual(add, tabs.AddButton.BoundsInWindow.X, 25, direction + ": and so does the add button after it");
            Assert.IsTrue(three.IsAncestorOrSelf(ui.Host.HitTest(UITest.CenterOf(three))), direction + ": reachable on its way");
            ui.Window.Wait(TimeSpan.FromSeconds(1));
            float sign = direction == LayoutDirection.LeftToRight ? 1 : -1;
            Assert.AreEqual(sign * three.BoundsInWindow.Width, three.BoundsInWindow.X - tabs.Headers[0].BoundsInWindow.X, 0.01f, direction + ": beside the first");
            Assert.AreEqual(2 * three.BoundsInWindow.Width, tabs.Strip.BoundsInWindow.Width, 0.5f, direction + ": the strip fits its tabs again");
        }
    }
}

/// <summary>Keyed tabs over a list of strings, the selection in the component's state.</summary>
internal sealed partial class StringTabs : Component
{
    public StateList<string> Open { get; } = ["A", "B", "C"];

    [State] public partial string Selected { get; set; }

    public StringTabs() => Selected = "C";

    protected override Node Build() =>
        TabView(() => Open, s => s, s => TabViewItem(s, () => Text("Content " + s), onClose: () => Open.Remove(s)),
            () => Selected, s => Selected = s, move: (s, i) => Open.Move(Open.IndexOf(s), i));
}
