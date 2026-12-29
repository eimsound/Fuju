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
}
