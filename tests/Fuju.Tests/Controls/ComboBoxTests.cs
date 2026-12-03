using Fuju.Testing;
using Fuju.Platform;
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
    public void TheApplicationsHandlerOnTheBoxRunsFirstWhileItIsClosedAndTheOpenListsKeysStayInItsPopup()
    {
        var selected = new Signal<string?>("Banana");
        var seen = new List<NamedKey>();
        ComboBoxNode<string, string> box = null!;
        using Harness ui = Harness.Open(() => Column(Spacer().Height(200), box = ComboBox(() => selected.Value, v => selected.Value = v, Fruit, "Pick")
            .Width(200).OnKeyDown(e =>
            {
                seen.Add(e.Key.Named);
                e.Handled = e.Key.Named == NamedKey.ArrowDown && e.Modifiers == KeyModifiers.None; // The application takes Down from the closed box.
            })), 400, 500);
        Assert.IsTrue(box.Focus());
        ui.Window.KeyDown(NamedKey.ArrowDown);
        ui.Pump();
        Assert.AreEqual("Banana", selected.Value, "the box did not move its selection");
        ui.Window.KeyDown(NamedKey.ArrowUp);
        ui.Pump();
        Assert.AreEqual("Apple", selected.Value, "a key the application leaves is the box's");

        // Open, the list's keys go to the popup's own tree, which the box's handlers are not on.
        ui.Window.KeyDown(NamedKey.ArrowDown, KeyModifiers.Alt);
        ui.Pump();
        Assert.HasCount(1, ui.Window.Popups);
        seen.Clear();
        ui.Window.KeyDown(NamedKey.ArrowDown);
        ui.Pump();
        Assert.IsEmpty(seen, "while the list holds the keyboard, the box's handler does not see its keys");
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
        ui.Window.Press(Key.FromCodePoint('h'));
        Assert.AreEqual("Cherry", selected.Value, "'ch' stays on Cherry");
    }
}
