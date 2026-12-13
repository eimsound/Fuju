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
        CollectionAssert.AreEqual(new[] { "Two", "Three", "One" }, Names(tabs));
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
        CollectionAssert.AreEqual(new[] { "Two", "Three", "One" }, Names(tabs));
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
        int closedWith = 0;
        using UITest ui = UITest.Mount(() => TabView(() => docs, d => d.Id, d => TabViewItem(d.Name.Value, () => Text("Body"), () => closedWith = d.GetHashCode()),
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
        Assert.AreEqual(replacement.GetHashCode(), closedWith, "the close request is the new item's");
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
