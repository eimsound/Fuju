using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Fluent;
using Fuju.Input;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The drop-down selection that can be typed in: completion, what is taken and when, its list.</summary>
[TestClass]
public sealed class EditableComboBoxTests
{
    private static readonly string[] Fruit = ["Apple", "Apricot", "Banana", "Cherry"];

    private static Harness Open(Signal<string?> text, out EditableComboBoxNode<string, string> box)
    {
        EditableComboBoxNode<string, string> made = null!;
        Harness ui = Harness.Open(() => Column(made = EditableComboBox(() => text.Value, v => text.Value = v, Fruit).Width(200), Button("Next")), 400, 500);
        box = made;
        made.Field.Focus();
        ui.Pump();
        return ui;
    }

    [TestMethod]
    public void TypingFillsInTheFirstItemThatStartsSoAndDeletingDoesNot()
    {
        var text = new Signal<string?>(null);
        using Harness ui = Open(text, out EditableComboBoxNode<string, string> box);
        ui.Window.Type("a");
        Assert.AreEqual("Apple", box.Field.Text);
        Assert.AreEqual((1, 5), box.Field.Selection, "what was filled in is selected, for typing to replace");
        ui.Window.Type("p");
        ui.Window.Type("r");
        Assert.AreEqual("Apricot", box.Field.Text);
        Assert.IsNull(text.Value, "nothing is chosen while typing");
        ui.Window.Press(Key.Backspace);
        Assert.AreEqual("Apr", box.Field.Text, "deleting is not undone by filling in");
        ui.Window.Type("i");
        ui.Window.KeyDown(Key.Enter);
        Assert.AreEqual("Apricot", text.Value);
        Assert.AreEqual((0, 7), box.Field.Selection);
        ui.Window.Type("b");
        Assert.AreEqual("Banana", box.Field.Text, "typing over the whole text is typing, though it gets shorter");
        ui.Window.Press(Key.Escape);
        Assert.AreEqual("Apricot", box.Field.Text, "Escape takes it back");
        Assert.AreEqual("Apricot", text.Value);
    }

    [TestMethod]
    public void AnotherTextIsTakenOnceWhenTheBoxLosesFocusAndABlankOneNever()
    {
        var text = new Signal<string?>("Cherry");
        var written = new List<string>();
        EditableComboBoxNode<string, string> box = null!;
        using Harness ui = Harness.Open(() => Column(box = EditableComboBox(() => text.Value, v => written.Add(text.Value = v), Fruit).Width(200), Button("Next")), 400, 500);
        box.Field.Focus();
        box.Field.SelectAll();
        ui.Window.Type("Kiwi");
        ui.Window.Press(Key.Tab);
        ui.Pump();
        Assert.AreSequenceEqual(["Kiwi"], written);
        Assert.AreEqual("Kiwi", box.Field.Text);
        box.Field.Focus();
        box.Field.SelectAll();
        ui.Window.Type(" ");
        ui.Window.KeyDown(Key.Enter);
        Assert.AreEqual("Kiwi", box.Field.Text);
        Assert.HasCount(1, written);
        text.Value = "Banana";
        ui.Pump();
        Assert.AreEqual("Banana", box.Field.Text, "the box follows its state");
    }

    [TestMethod]
    public void WithoutAPlaceForOtherTextsOnlyItemsAreChosen()
    {
        var selected = new Signal<string?>("Cherry");
        EditableComboBoxNode<string, string> box = null!;
        using Harness ui = Harness.Open(() => box = EditableComboBox(() => selected.Value, v => selected.Value = v, () => Fruit, s => s, s => s)
            .ItemContainer((s, row) => row.Enabled(s != "Apple")), 400, 500);
        box.Field.Focus();
        box.Field.SelectAll();
        ui.Window.Type("Kiwi");
        ui.Window.KeyDown(Key.Enter);
        Assert.AreEqual("Cherry", box.Field.Text);
        ui.Window.Type("a");
        Assert.AreEqual("Apricot", box.Field.Text, "a disabled item is passed over");
    }

    [TestMethod]
    public void TheListOpensBelowWithoutTakingFocusAndIsChosenFromWhenItCloses()
    {
        var text = new Signal<string?>("Banana");
        using Harness ui = Open(text, out EditableComboBoxNode<string, string> box);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Pump();
        Assert.IsTrue(box.IsDropDownOpen);
        Assert.AreEqual(2, box.HighlightedIndex);
        Assert.AreEqual(box.Field.BoundsInWindow.Bottom, ui.Window.Popups[^1].Placement.Bounds.Y, 0.5f);
        Assert.AreEqual(box.Field, ui.Host.FocusedNode);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual("Cherry", box.Field.Text, "it stops at the last");
        Assert.AreEqual("Banana", text.Value, "not chosen yet");
        ui.Window.Press(Key.Escape);
        ui.Pump();
        Assert.IsFalse(box.IsDropDownOpen);
        Assert.AreEqual("Banana", box.Field.Text);

        ui.Window.Press(Key.FromNamed(NamedKey.F4));
        ui.Pump();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowUp));
        ui.Window.KeyDown(Key.Enter);
        ui.Pump();
        Assert.IsFalse(box.IsDropDownOpen);
        Assert.AreEqual("Apricot", text.Value);

        Node arrow = box.Field.EndButtonAt(0);
        ui.Window.Click(arrow);
        ui.Pump();
        Assert.IsTrue(box.IsDropDownOpen);
        ui.Window.Click(arrow);
        ui.Pump();
        Assert.IsFalse(box.IsDropDownOpen, "the arrow closes it too");
        ui.Window.Click(arrow);
        ui.Pump();
        ui.Window.Popups[^1].Click(UITest.CenterOf(box.ItemRows[0]));
        ui.Pump();
        Assert.AreEqual("Apple", text.Value);
        Assert.AreEqual("Apple", box.Field.Text);
        Assert.IsFalse(box.IsDropDownOpen);
    }

    [TestMethod]
    public void TheFieldIsTheEditableComboBoxAndItsArrowIsNotAnElement()
    {
        var text = new Signal<string?>("Banana");
        using Harness ui = Open(text, out EditableComboBoxNode<string, string> box);
        box.TestId("fruit").Header("Fruit").HelpText("Pick one or type your own");
        ui.Host.Semantics!.Activate();
        ui.Pump();
        AccessibleElement field = ui.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Role == SemanticRole.EditableComboBox);
        Assert.AreEqual("Fruit", field.Name);
        Assert.AreEqual("Banana", field.Value);
        Assert.IsFalse(field.DescendantsAndSelf().Any(e => e.Role == SemanticRole.Button));
        ui.Host.Semantics!.Perform(field.Id, new SemanticActionRequest(SemanticAction.Expand));
        ui.Pump();
        Assert.IsTrue(box.IsDropDownOpen);
    }
}
