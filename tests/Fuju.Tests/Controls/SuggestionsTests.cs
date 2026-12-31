using Fuju.Accessibility;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>Suggestions attached to any text box: at the caret of a multi-line one, driven from its keyboard.</summary>
[TestClass]
public sealed class SuggestionsTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static readonly string[] People = ["Ada", "Alan", "Grace"];

    private sealed class Draft
    {
        public TextEditorNode Box { get; private set; } = null!;

        public Signal<string> Text { get; } = new("");

        public List<string> Chosen { get; } = [];

        public Harness Open()
        {
            Harness ui = Harness.Open(() => Column(
                Box = TextArea(() => Text.Value, v => Text.Value = v).Suggestions(Matches, p => p, p => p, Accept, atCaret: true).Width(300).Height(100)), 400, 500);
            Box.Focus();
            return ui;
        }

        private int At => Text.Value.LastIndexOf('@');

        private IEnumerable<string> Matches() =>
            At < 0 ? [] : People.Where(p => p.StartsWith(Text.Value.AsSpan(At + 1), StringComparison.OrdinalIgnoreCase));

        private void Accept(string person)
        {
            Chosen.Add(person);
            Text.Value = string.Concat(Text.Value.AsSpan(0, At), person, " ");
        }
    }

    [TestMethod]
    public void TheyOpenAtTheCaretAndEnterTakesTheHighlightedOne()
    {
        var draft = new Draft();
        using Harness ui = draft.Open();
        ui.Window.Type("Hello");
        ui.Pump();
        Assert.IsEmpty(ui.Window.Popups, "nothing to suggest");
        ui.Window.Type(" @a");
        ui.Pump();
        SuggestionsBehaviour<string> suggestions = SuggestionsBehaviour<string>.Of(draft.Box)!;
        Assert.IsTrue(suggestions.IsOpen);
        Assert.AreEqual(draft.Box.CaretBoundsInWindow, ui.Window.Popups[0].Request.Anchor);
        Assert.AreEqual(0, suggestions.HighlightedIndex, "the first is highlighted");
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual(1, suggestions.HighlightedIndex);
        ui.Window.KeyDown(Key.Enter);
        ui.Pump();
        Assert.AreEqual("Hello Alan ", draft.Text.Value, "Enter chose, and broke no line");
        Assert.IsFalse(suggestions.IsOpen);
        Assert.IsTrue(draft.Box.IsFocused);
        ui.Window.KeyDown(Key.Enter);
        Assert.AreEqual("Hello Alan \n", draft.Text.Value, "without a list the keys are the editor's");
    }

    [TestMethod]
    public void TheyOpenAgainstTheFrameAndNotUnderTheMessageBelowIt()
    {
        var text = new Signal<string>("");
        TextEditorNode box = null!;
        using Harness ui = Harness.Open(() => Column(
            box = TextField(() => text.Value, v => text.Value = v).Header("Person").HelpText("As in the directory")
                .Suggestions(() => People, p => p, p => p, _ => { }).Width(300)), 400, 500);
        box.ValidationStatus = Validation.Error("Not in the directory");
        ui.Pump();
        box.Focus();
        ui.Window.Type("A");
        ui.Pump();
        Rect frame = box.FrameArea;
        Assert.IsTrue(frame.Y > 0 && frame.Bottom < box.Size.Height, "a title above and a message below");
        Assert.AreEqual(new Rect(box.BoundsInWindow.X, box.BoundsInWindow.Y + frame.Y, frame.Width, frame.Height), ui.Window.Popups[0].Request.Anchor);
    }

    [TestMethod]
    public void EscapeHidesThemUntilTheTextChanges()
    {
        var draft = new Draft();
        using Harness ui = draft.Open();
        ui.Window.Type("@");
        ui.Pump();
        SuggestionsBehaviour<string> suggestions = SuggestionsBehaviour<string>.Of(draft.Box)!;
        Assert.IsTrue(suggestions.IsOpen);
        ui.Window.Press(Key.Escape);
        ui.Pump();
        Assert.IsFalse(suggestions.IsOpen);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowLeft));
        ui.Pump();
        Assert.IsFalse(suggestions.IsOpen, "moving the caret is no edit");
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Window.Type("a");
        ui.Pump();
        Assert.IsTrue(suggestions.IsOpen);
        ui.Host.Input.ClearFocus();
        ui.Pump();
        Assert.IsFalse(suggestions.IsOpen);
    }

    [TestMethod]
    public void TheTextBoxNamesTheirListAndTheHighlightIsItsSelectedOption()
    {
        var text = new Signal<string>("");
        using var ui = UITest.Mount(() => TextField(() => text.Value, v => text.Value = v).Suggestions(() => People, p => p, p => p, p => text.Value = p), new Size(400, 500));
        ui.Find<TextEditorNode>().Focus();
        ui.RunUntilIdle();
        AccessibleElement field = ui.FindAccessible(SemanticRole.TextInput);
        Assert.AreEqual(true, field.Expanded);
        AccessibleElement ada = ui.FindAccessible(SemanticRole.ListBoxOption, "Ada");
        Assert.AreEqual(true, ada.Selected);
        Assert.AreEqual((1, 3), (ada.PositionInSet, ada.SizeOfSet));
        Assert.IsTrue(field.Controls!.DescendantsAndSelf().Any(e => e.Id == ada.Id));
    }

    [TestMethod]
    public void ATemplateShowsThemAndTheHighlightStartsOnOneThatCanBeChosen()
    {
        var chosen = new List<string>();
        var rows = new Dictionary<string, Node>();
        TextEditorNode box = null!;
        using Harness ui = Harness.Open(
            () => Column(box = TextField("").Suggestions(() => People, p => p, p => p, chosen.Add,
                itemTemplate: p => Text("@" + p).Height(50), itemContainer: (p, row) =>
                {
                    rows[p] = row;
                    row.Enabled(p != "Ada");
                })), 400, 500);
        box.Focus();
        ui.Pump();
        Assert.AreEqual(1, SuggestionsBehaviour<string>.Of(box)!.HighlightedIndex);
        Assert.AreEqual(62f, rows["Alan"].Size.Height, "the content's height and the item's padding");
        ui.Window.KeyDown(Key.Enter);
        Assert.AreSequenceEqual(["Alan"], chosen);
    }
}
