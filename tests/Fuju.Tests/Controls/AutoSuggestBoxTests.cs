using Fuju.Accessibility;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The text box with suggestions: what opens and closes the list, the keyboard, choosing and submitting, what it tells assistive technology.</summary>
[TestClass]
public sealed class AutoSuggestBoxTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static readonly string[] Fruit = ["Apple", "Apricot", "Banana", "Cherry"];

    private sealed class Form
    {
        public Signal<string> Text { get; } = new("");

        public List<string> Submitted { get; } = [];

        public AutoSuggestBoxNode<string> Box { get; private set; } = null!;

        public Harness Open()
        {
            Harness ui = Harness.Open(
                () => Column(Box = AutoSuggestBox(() => Text.Value, v => Text.Value = v, Matches, Submitted.Add, "Search fruit").Width(200)), 400, 500);
            Box.Field.Focus();
            return ui;
        }

        private IEnumerable<string> Matches() => Fruit.Where(f => f.StartsWith(Text.Value, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void TypingOpensTheMatchesAndTheKeyboardChoosesOneWithoutLeavingTheField()
    {
        var form = new Form();
        using Harness ui = form.Open();
        Assert.IsFalse(form.Box.IsSuggestionListOpen, "focus alone opens nothing");
        ui.Window.Type("a");
        ui.Pump();
        Assert.IsTrue(form.Box.IsSuggestionListOpen);
        Assert.HasCount(1, ui.Window.Popups);
        Assert.AreEqual(2, form.Box.ItemRows.Length);
        Assert.AreEqual(-1, form.Box.HighlightedIndex);

        ui.Window.Press(Key.FromNamed(NamedKey.ArrowUp));
        Assert.AreEqual(1, form.Box.HighlightedIndex, "Up from none goes to the last");
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual(0, form.Box.HighlightedIndex, "and wraps");
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.IsTrue(form.Box.Field.IsFocused);
        ui.Window.KeyDown(Key.Enter);
        ui.Pump();
        Assert.AreEqual("Apricot", form.Text.Value);
        Assert.AreEqual("Apricot", form.Box.Field.Text);
        Assert.IsFalse(form.Box.IsSuggestionListOpen, "the matches of the chosen text do not open it again");
        Assert.IsEmpty(form.Submitted);

        ui.Window.KeyDown(Key.Enter);
        Assert.AreEqual("Apricot", form.Submitted.Single(), "with nothing highlighted Enter submits");
    }

    [TestMethod]
    public void TheListClosesOnEscapeOnLosingFocusAndWhenNothingMatches()
    {
        var form = new Form();
        using Harness ui = form.Open();
        ui.Window.Type("b");
        ui.Pump();
        ui.Window.Press(Key.Escape);
        ui.Pump();
        Assert.IsFalse(form.Box.IsSuggestionListOpen);
        Assert.AreEqual("b", form.Text.Value, "Escape leaves the text");

        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Pump();
        Assert.IsTrue(form.Box.IsSuggestionListOpen, "an arrow opens it");
        Assert.AreEqual(0, form.Box.HighlightedIndex);
        ui.Window.Type("x");
        ui.Pump();
        Assert.IsFalse(form.Box.IsSuggestionListOpen, "nothing matches");
        Assert.IsEmpty(ui.Window.Popups);

        form.Text.Value = "";
        ui.Window.Type("c");
        ui.Pump();
        Assert.IsTrue(form.Box.IsSuggestionListOpen);
        ui.Host.Input.ClearFocus();
        ui.Pump();
        Assert.IsFalse(form.Box.IsSuggestionListOpen);
    }

    [TestMethod]
    public void AClickChoosesAndTheFieldKeepsFocus()
    {
        var form = new Form();
        using Harness ui = form.Open();
        ui.Window.Type("a");
        ui.Pump();
        ui.Window.Popups[0].Click(form.Box.ItemRows[1]);
        ui.Pump();
        Assert.AreEqual("Apricot", form.Text.Value);
        Assert.IsTrue(form.Box.Field.IsFocused);
        Assert.IsEmpty(ui.Window.Popups);
    }

    [TestMethod]
    public void TheFieldNamesItsOpenListAndTheHighlightedOption()
    {
        var text = new Signal<string>("");
        using var ui = UITest.Mount(() => AutoSuggestBox(() => text.Value, v => text.Value = v, () => Fruit).TestId("fruit"), new Size(400, 500));
        AccessibleElement field = ui.FindAccessible(SemanticRole.EditableComboBox);
        Assert.AreEqual(false, field.Expanded);
        ui.PerformAccessibilityAction(field, SemanticAction.Expand);
        field = ui.FindAccessible(SemanticRole.EditableComboBox);
        Assert.AreEqual(true, field.Expanded);
        AccessibleElement banana = ui.FindAccessible(SemanticRole.ListBoxOption, "Banana");
        Assert.IsTrue(field.Controls!.DescendantsAndSelf().Any(e => e.Id == banana.Id));
        Assert.AreEqual((3, 4), (banana.PositionInSet, banana.SizeOfSet));
        Assert.AreEqual(false, banana.Selected);
        ui.PerformAccessibilityAction(banana, SemanticAction.Click);
        Assert.AreEqual("Banana", text.Value);
        Assert.AreEqual(false, ui.FindAccessible(SemanticRole.EditableComboBox).Expanded);
    }

    [TestMethod]
    public void NewSuggestionsKeepTheRowsAndTheHighlightOfThoseThatStay()
    {
        var found = new Signal<string[]>(["Banana", "Cherry"]);
        var text = new Signal<string>("");
        AutoSuggestBoxNode<string> box = null!;
        using Harness ui = Harness.Open(() => Column(box = AutoSuggestBox(() => text.Value, v => text.Value = v, () => found.Value).Width(200)), 400, 500);
        box.Field.Focus();
        ui.Window.Type("a");
        ui.Pump();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Node cherry = box.ItemRows[1];
        found.Value = ["Apple", "Apple", "Banana", "Cherry"]; // Late results; equal ones are allowed.
        ui.Pump();
        Assert.AreSame(cherry, box.ItemRows[3]);
        Assert.AreEqual(3, box.HighlightedIndex);
        found.Value = ["Apple", "Banana"];
        ui.Pump();
        Assert.AreEqual(-1, box.HighlightedIndex, "nothing the user did not highlight is");
        Assert.AreEqual(2, box.ItemRows.Length);
    }

    [TestMethod]
    public void ManySuggestionsBuildOnlyTheRowsInView()
    {
        string[] all = [.. Enumerable.Range(0, 3000).Select(i => "Item " + i)];
        var text = new Signal<string>("");
        AutoSuggestBoxNode<string> box = null!;
        using Harness ui = Harness.Open(() => Column(box = AutoSuggestBox(() => text.Value, v => text.Value = v, () => all).Width(200)), 400, 700);
        box.Field.Focus();
        ui.Window.Type("i");
        ui.Pump();
        Assert.IsLessThan(30, box.ItemRows.Length);
        Assert.AreEqual(AutoSuggestBoxStyles.MaxDropDownHeight, ui.Window.Popups[0].Placement.Bounds.Height);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowUp));
        ui.Pump();
        Assert.AreEqual(2999, box.HighlightedIndex);
        ui.Window.KeyDown(Key.Enter);
        Assert.AreEqual("Item 2999", text.Value);
    }

    [TestMethod]
    public void ATemplateShowsAndAContainerDisablesWhileTheTextFillsTheField()
    {
        var text = new Signal<string>("");
        var hint = new Signal<string>("Search");
        AutoSuggestBoxNode<string> box = null!;
        using Harness ui = Harness.Open(
            () => Column(box = AutoSuggestBox(() => text.Value, v => text.Value = v, () => Fruit, f => f, placeholder: Slot(() => hint.Value))
                .ItemTemplate(f => Row(Text("Fruit: "), Text(f)))
                .ItemContainer((f, row) => row.Enabled(f != "Apple" && f != "Cherry"))
                .Width(200)), 400, 500);
        hint.Value = "Find";
        ui.Pump();
        Assert.AreEqual("Find", box.Field.PlaceholderText);
        box.Field.Focus();
        ui.Window.Type("a");
        ui.Pump();
        Assert.IsFalse(box.ItemRows[0].IsEnabled);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual(1, box.HighlightedIndex, "the first that can be chosen");
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowUp));
        Assert.AreEqual(2, box.HighlightedIndex, "around the ends, past the disabled ones");
        ui.Window.KeyDown(Key.Enter);
        ui.Pump();
        Assert.AreEqual("Banana", text.Value, "its text, not what the template shows");
    }

    [TestMethod]
    public void AValidationMessageIsItsFields()
    {
        var text = new Signal<string>("");
        AutoSuggestBoxNode<string> box = null!;
        using Harness ui = Harness.Open(() => Column(box = AutoSuggestBox(() => text.Value, v => text.Value = v, () => Array.Empty<string>())
            .Validation(() => text.Value.Length > 0 ? Validation.None : Validation.Error("Enter a city"))), 400, 300);
        Assert.AreEqual(ValidationState.Error, box.Field.ValidationStatus.State);
        text.Value = "Oslo";
        ui.Pump();
        Assert.AreEqual(Validation.None, box.ValidationStatus);
    }
}
