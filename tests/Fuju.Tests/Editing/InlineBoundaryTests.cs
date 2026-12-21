using Fuju.Accessibility;
using Fuju.Editing;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>
/// An inline object is a character and a word of its own whatever stands next to it, to the layout, the keyboard and
/// assistive technology alike; a U+FFFC of the text is a character like any other.
/// </summary>
[TestClass]
public sealed class InlineBoundaryTests
{
    private const float ObjectWidth = 28;
    private static readonly FontId Font = new(1);

    /// <summary>One paragraph, with an inline object at an index or none.</summary>
    private sealed class OneLine(string text, int objectAt = -1) : TextSource
    {
        private readonly StyleSpan[] _styles = objectAt < 0 ? [] : [StyleSpan.InlineObject(objectAt, Font, 14, ObjectWidth, 14)];

        public override int ParagraphCount => 1;

        public override int ParagraphStart(int paragraph) => 0;

        public override ReadOnlySpan<char> ParagraphText(int paragraph) => text;

        public override int SeparatorLength(int paragraph) => 0;

        public override ReadOnlySpan<StyleSpan> ParagraphStyles(int paragraph) => _styles;
    }

    private static TextLayout Lay(TextSource source, float width)
    {
        var layout = new TextLayout(source);
        layout.Layout(new TestTextSystem(), new TextLayoutOptions(Font, 14) { MaxWidth = width, Wrapping = TextWrapping.WrapAnywhere });
        return layout;
    }

    [TestMethod]
    [DataRow("\u0301", DisplayName = "combining accent")]
    [DataRow("\uFE0F", DisplayName = "variation selector")]
    [DataRow("\u200D", DisplayName = "zero-width joiner")]
    public void NothingJoinsAnObjectOnEitherSide(string mark)
    {
        // U+0D4E is a prepended letter: it joins what follows it. The Hebrew makes the line one of two directions.
        string text = "a\u0D4E\uFFFC" + mark + "\u05D0\u05D1";
        var plain = new OneLine(text);
        Assert.AreEqual(4, TextBoundaries.NextGrapheme(plain, 1), "without an object all three are one character");
        Assert.AreEqual(1, TextBoundaries.PreviousGrapheme(plain, 4));

        var source = new OneLine(text, objectAt: 2);
        for (int i = 0; i < text.Length; i++)
        {
            Assert.AreEqual(i + 1, TextBoundaries.NextGrapheme(source, i));
            Assert.AreEqual(i, TextBoundaries.PreviousGrapheme(source, i + 1));
            Assert.AreEqual(i, TextBoundaries.SnapToGrapheme(source, i));
        }

        Assert.AreEqual((2, 3), TextBoundaries.WordAt(source, 2));
        Assert.AreEqual(2, TextBoundaries.NextWordStart(source, 0));
        Assert.AreEqual(3, TextBoundaries.NextWordEnd(source, 2));
        Assert.AreEqual(2, TextBoundaries.PreviousWordStart(source, 3));

        TextLayout line = Lay(source, 1000);
        Assert.IsTrue(line.TryGetObjectRect(2, out Rect box));
        Assert.AreEqual(2, line.HitTest(new Point(box.X + 2, 5)).Index);
        Assert.AreEqual(3, line.HitTest(new Point(box.Right - 2, 5)).Index);
        Assert.AreEqual(3, line.MoveVisually(new TextPosition(2), right: true).Index);
        Assert.AreEqual(2, line.MoveVisually(new TextPosition(3), right: false).Index);

        ParagraphLayout wrapped = Lay(source, ObjectWidth).Paragraph(0);
        Assert.AreEqual((2, 3), (wrapped.LineAt(1).Start, wrapped.LineAt(1).End), "a line as wide as the object holds it alone");
    }

    private static InlineDocument Draft(string alternativeText)
    {
        var draft = new InlineDocument();
        Assert.IsTrue(draft.TryReplace(0, 0, new InlineFragment(
            InlineSegment.FromText("x"),
            InlineSegment.FromToken(new InlineToken(new object(), alternativeText)),
            InlineSegment.FromText("\u0301y\uFFFC\u0301"))));
        return draft;
    }

    [TestMethod]
    public void TheKeyboardStepsOverAndDeletesTheObjectAloneAndAPastedPlaceholderWithItsAccent()
    {
        InlineDocument draft = Draft("Ada");
        TextEditorNode box = null!;
        using Harness ui = Harness.Open(() => Column(box = TextArea(draft, item => Text(item.Token.AlternativeText))), 300, 100);
        int[] stops = [0, 1, 2, 3, 4, 6];
        box.Select(0, 0);
        for (int i = 1; i < stops.Length; i++)
        {
            box.Editor.Execute(TextCommand.MoveRight, extend: false);
            Assert.AreEqual((stops[i], stops[i]), box.Selection);
        }

        for (int i = stops.Length - 2; i >= 0; i--)
        {
            box.Editor.Execute(TextCommand.MoveLeft, extend: false);
            Assert.AreEqual((stops[i], stops[i]), box.Selection);
        }

        box.Select(2, 2);
        box.Editor.Execute(TextCommand.DeleteBackward, extend: false);
        Assert.AreEqual("x\u0301y\uFFFC\u0301", draft.ToPlainText());
    }

    [TestMethod]
    public void AScreenReaderReadsTheObjectsWordsAndSelectsItWhole()
    {
        // Longer than AccessKit counts for one character, so exposed as several that are one position in the text.
        string name = new('\u738B', 200);
        InlineDocument draft = Draft(name);
        using Harness ui = Harness.Open(() => Column(TextArea(draft, _ => Text("chip"))), 300, 100);
        SemanticTree tree = Activate(ui);
        SemanticRecord field = FindElement(tree, SemanticRole.MultilineTextInput);
        Assert.AreEqual(draft.ToPlainText(), field.Properties.Value);
        Assert.IsFalse(field.Properties.Actions.HasFlag(SemanticActions.SetValue), "words cannot say which object is meant");
        tree.Perform(field.Id, new SemanticActionRequest(SemanticAction.SetValue) { Text = "z" });
        Assert.AreEqual("x" + name + "\u0301y\uFFFC\u0301", draft.ToPlainText());

        SemanticRecord line = field.ChildSpan.ToArray().Single(r => r.Kind == SemanticRecordKind.TextRun);
        TextRunData run = line.Run!;
        Assert.AreEqual(draft.ToPlainText(), run.Text);
        CollectionAssert.AreEqual(new byte[] { 1, 1, 0, 0, 1, 1, 2 }, run.Lengths);
        CollectionAssert.AreEqual(new byte[] { 1, 85, 85, 30, 1, 1, 2 }, run.TextLengths);

        // From before the name to a position inside it: the whole object.
        Assert.IsTrue(tree.Perform(field.Id, new SemanticActionRequest(SemanticAction.SetTextSelection)
        {
            AnchorRun = line.Id, SelectionAnchor = 1, FocusRun = line.Id, SelectionFocus = 3,
        }));
        Assert.IsTrue(tree.Perform(field.Id, new SemanticActionRequest(SemanticAction.ReplaceSelectedText) { Text = "Bob" }));
        Assert.AreEqual("xBob\u0301y\uFFFC\u0301", draft.ToPlainText());
        Settle(ui);
        Assert.IsTrue(field.Properties.Actions.HasFlag(SemanticActions.SetValue), "plain text again");
    }

    [TestMethod]
    public void TheLinesOfSelectableTextReadItsObjectsAsItsValueDoes()
    {
        using Harness ui = Harness.Open(() => Column(
            Text(Span("a "), InlineObject(Column().Width(20).Height(10), "[chart]"), Span("\u0301b")).Selectable()), 300, 100);
        SemanticRecord text = FindElement(Activate(ui), SemanticRole.Label);
        Assert.AreEqual("a [chart]\u0301b", text.Properties.Value);
        Assert.AreEqual(text.Properties.Value, text.ChildSpan.ToArray().Single(r => r.Kind == SemanticRecordKind.TextRun).Run!.Text);
    }
}
