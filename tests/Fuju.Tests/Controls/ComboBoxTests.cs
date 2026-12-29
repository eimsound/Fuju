using Fuju.Testing;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The drop-down selection: binding, the list over the selected item, keyboard, type-ahead.</summary>
[TestClass]
public sealed class ComboBoxTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static readonly string[] Fruit = ["Apple", "Banana", "Cherry", "Date", "Elderberry"];

    private static Harness Open(Signal<string?> selected, out ComboBoxNode<string, string> box, string? placeholder = "Pick a fruit")
    {
        ComboBoxNode<string, string> made = null!;
        Harness ui = Harness.Open(() => Column(Spacer().Height(200), made = ComboBox(() => selected.Value, v => selected.Value = v, Fruit, placeholder).Width(200)), 400, 500);
        box = made;
        return ui;
    }

    [TestMethod]
    public void TheListOpensOverTheBoxWithTheSelectedItemOnItAndAtLeastItsWidth()
    {
        var selected = new Signal<string?>("Cherry");
        using Harness ui = Open(selected, out ComboBoxNode<string, string> box);
        ui.Window.Click(box);
        ui.Pump();
        TestPopup popup = ui.Window.Popups[0];
        Assert.IsGreaterThanOrEqualTo(200f, popup.Placement.Bounds.Width, "at least as wide as the box");
        Node row = box.ItemRows[2];
        Point rowCentre = UITest.CenterOf(row); // In the popup's coordinates.
        float inOwner = popup.Placement.Bounds.Y + rowCentre.Y - popup.Request.Margin;
        float boxCentre = 200 + (box.Size.Height / 2);
        Assert.AreEqual(boxCentre, inOwner, 1.5f, "the selected item's middle on the box's middle");
        Assert.AreEqual(row, ui.Host.OpenPopupHosts[0].FocusedNode, "the selected item has focus");
    }

    [TestMethod]
    public void TheKeyboardChangesTheSelectionClosedAndMovesFocusOpen()
    {
        var selected = new Signal<string?>("Banana");
        using Harness ui = Open(selected, out ComboBoxNode<string, string> box);
        box.Focus();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual("Cherry", selected.Value, "closed, Down selects the next");
        ui.Window.Press(Key.FromNamed(NamedKey.End));
        Assert.AreEqual("Elderberry", selected.Value);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual("Elderberry", selected.Value, "no wrap");
        Assert.IsEmpty(ui.Window.Popups);

        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown), KeyModifiers.Alt);
        ui.Pump();
        Assert.HasCount(1, ui.Window.Popups);
        WindowHost list = ui.Host.OpenPopupHosts[0];
        ui.Window.Press(Key.FromNamed(NamedKey.Home));
        Assert.AreEqual(box.ItemRows[0], list.FocusedNode);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual("Elderberry", selected.Value, "moving focus does not select");
        ui.Window.KeyDown(Key.Enter);
        ui.Pump();
        Assert.AreEqual("Banana", selected.Value);
        Assert.IsEmpty(ui.Window.Popups);

        ui.Window.Press(Key.FromNamed(NamedKey.F4));
        ui.Pump();
        ui.Window.Press(Key.Escape);
        ui.Pump();
        Assert.IsEmpty(ui.Window.Popups);
        Assert.AreEqual("Banana", selected.Value, "Escape changes nothing");
        Assert.AreEqual(box, ui.Host.FocusedNode);
    }

    [TestMethod]
    public void TypeAheadSelectsTheNextMatch()
    {
        var selected = new Signal<string?>(null);
        using Harness ui = Open(selected, out ComboBoxNode<string, string> box);
        box.Focus();
        ui.Window.Press(Key.FromCodePoint('c'));
        Assert.AreEqual("Cherry", selected.Value);
    }

    private static Harness OpenLong(Signal<string?> selected, Func<IEnumerable<string>> items, out ComboBoxNode<string, string> box, float height = 700)
    {
        ComboBoxNode<string, string> made = null!;
        Harness ui = Harness.Open(() => Column(made = ComboBox(() => selected.Value, v => selected.Value = v, items, s => s, s => s).Width(200)), 400, height);
        box = made;
        box.Focus();
        return ui;
    }

    [TestMethod]
    public void ALongListBuildsOnlyTheRowsInViewAndTheKeyboardReachesTheRest()
    {
        string[] names = [.. Enumerable.Range(0, 2000).Select(i => "Item " + i), "Zebra"];
        var selected = new Signal<string?>("Item 900");
        using Harness ui = OpenLong(selected, () => names, out ComboBoxNode<string, string> box);
        ui.Window.Press(Key.FromNamed(NamedKey.F4));
        ui.Pump();
        WindowHost list = ui.Host.OpenPopupHosts[0];
        Assert.IsLessThan(40, box.ItemRows.Length);
        Assert.AreEqual("Item 900", TextIn(list.FocusedNode), "opens on the selected item");
        Assert.AreEqual(ComboBoxStyles.MaxDropDownHeight, ui.Window.Popups[0].Placement.Bounds.Height);

        ui.Window.Press(Key.FromNamed(NamedKey.Home));
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown)); // Before a frame has built the first rows.
        ui.Pump();
        Assert.AreEqual("Item 1", TextIn(list.FocusedNode));
        ui.Window.Press(Key.FromCodePoint('z'));
        ui.Pump();
        Assert.AreEqual("Zebra", TextIn(list.FocusedNode));
        Assert.AreEqual("Zebra", selected.Value);
        Assert.IsLessThan(40, box.ItemRows.Length);
        ui.Window.Press(Key.FromNamed(NamedKey.PageUp));
        ui.Pump();
        ui.Window.KeyDown(Key.Enter);
        ui.Pump();
        Assert.AreEqual("Item 1986", selected.Value);
        Assert.IsEmpty(ui.Window.Popups);
    }

    [TestMethod]
    public void AListTheScreenCutsShortStillShowsTheItemWithFocus()
    {
        string[] names = [.. Enumerable.Range(0, 100).Select(i => "Item " + i)];
        var selected = new Signal<string?>("Item 60");
        ComboBoxNode<string, string> box = null!;
        using Harness ui = Harness.Open(() => Column(box = ComboBox(() => selected.Value, v => selected.Value = v, names).Width(200)), 400, 200,
            configure: p => p.Screens.Add(new TestScreen(new Rect(0, 0, 800, 400), new Rect(0, 0, 800, 400), 1)));
        box.Focus();
        ui.Window.Press(Key.FromNamed(NamedKey.F4));
        ui.Pump();
        WindowHost list = ui.Host.OpenPopupHosts[0];
        float height = ui.Window.Popups[0].Placement.Bounds.Height;
        Assert.IsLessThan(ComboBoxStyles.MaxDropDownHeight, height);
        AssertInView("Item 60");
        ui.Window.Press(Key.FromNamed(NamedKey.End));
        ui.Pump();
        AssertInView("Item 99");
        ui.Window.Press(Key.FromNamed(NamedKey.Home));
        ui.Pump();
        AssertInView("Item 0");

        void AssertInView(string text)
        {
            Assert.AreEqual(text, TextIn(list.FocusedNode));
            Rect row = list.FocusedNode!.BoundsInWindow;
            float margin = ui.Window.Popups[0].Request.Margin;
            Assert.IsTrue(row.Y >= margin && row.Bottom <= margin + height, text + " at " + row.Y + " to " + row.Bottom);
        }
    }

    [TestMethod]
    public void TheListWidensForAWiderRowThatScrollsIntoView()
    {
        string[] names = [.. Enumerable.Range(0, 100).Select(i => "Item " + i), new string('w', 60)];
        var selected = new Signal<string?>("Item 0");
        using Harness ui = OpenLong(selected, () => names, out ComboBoxNode<string, string> box);
        box.Open();
        ui.Pump();
        Assert.AreEqual(200, ui.Window.Popups[0].Placement.Bounds.Width);
        ui.Window.Press(Key.FromNamed(NamedKey.End));
        ui.Pump();
        float wide = ui.Window.Popups[0].Placement.Bounds.Width;
        Assert.IsGreaterThan(300, wide);
        ui.Window.Press(Key.FromNamed(NamedKey.Home));
        ui.Pump();
        Assert.AreEqual(wide, ui.Window.Popups[0].Placement.Bounds.Width, "and stays as wide while it is open");
    }

    [TestMethod]
    public void AnOpenListFollowsItsItems()
    {
        var items = new Signal<string[]>([]);
        var selected = new Signal<string?>(null);
        using Harness ui = OpenLong(selected, () => items.Value, out ComboBoxNode<string, string> box);
        ui.Window.Press(Key.FromNamed(NamedKey.F4));
        ui.Pump();
        float empty = ui.Window.Popups[0].Placement.Bounds.Height;
        items.Value = ["One", "Two", "Three"];
        ui.Pump();
        WindowHost list = ui.Host.OpenPopupHosts[0];
        Assert.AreEqual(empty + (3 * ComboBoxStyles.ItemStride), ui.Window.Popups[0].Placement.Bounds.Height, "the popup grows");
        Assert.AreEqual("One", TextIn(list.FocusedNode));
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Node? two = list.FocusedNode;
        items.Value = ["Zero", "One", "Two"];
        ui.Pump();
        Assert.AreSame(two, list.FocusedNode, "the row of an item that stays is kept, with its focus");
        items.Value = ["Zero", "One"];
        ui.Pump();
        Assert.AreEqual("One", TextIn(list.FocusedNode), "its neighbour's when it goes");
        ui.Window.KeyDown(Key.Enter);
        ui.Pump();
        Assert.AreEqual("One", selected.Value);
    }

    [TestMethod]
    public void TheListIsAsTallAsAskedAndLooksAsTheDesignsPopupsDo()
    {
        AppTheme.Design = new ChequeredDesign();
        var selected = new Signal<string?>(null);
        using Harness ui = OpenLong(selected, () => Fruit, out ComboBoxNode<string, string> box);
        box.MaxDropDownHeight = 100;
        box.Open();
        ui.Pump();
        Assert.AreEqual(100, ui.Window.Popups[0].Placement.Bounds.Height);
        Assert.AreEqual(3, ui.Window.Popups[0].Request.Margin);
        Assert.AreEqual(new CornerRadii(13), ui.Host.OpenPopupHosts[0].Root!.CornerRadii);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => box.MaxDropDownHeight = float.PositiveInfinity);
    }

    private sealed class ChequeredDesign : FluentDesign
    {
        public override PopupPresenter Popups { get; } = new Look();

        private sealed class Look : FluentPopupPresenter
        {
            public override float ShadowMargin => 3;

            public override Style Surface { get; } = new Style().CornerRadius(13);
        }
    }

    private static string? TextIn(Node? node)
    {
        if (node is TextNode text)
            return text.Content;
        foreach (Node child in node is null ? default : node.Children)
        {
            if (TextIn(child) is { } found)
                return found;
        }

        return null;
    }
}
