using Fuju.Accessibility;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.UI;

namespace Fuju.Tests.Accessibility;

/// <summary>What the text work adds to the tree: header and help text, selectable text's copy, and a large document.</summary>
[TestClass]
public sealed class TextBoxSemanticsTests
{
    [TestMethod]
    public void TheHeaderNamesTheFieldAndTheHelpTextDescribesIt()
    {
        TextEditorNode field = null!;
        using var h = Harness.Open(() => Column(field = TextField("x").Header("Name").HelpText("As on your passport")), 300, 200);
        SemanticTree tree = Activate(h);
        SemanticRecord record = FindElement(tree, SemanticRole.TextInput);
        Assert.IsInstanceOfType<TextNode>(record.Properties.LabelledBy);
        Assert.AreEqual("Name", ((TextNode)record.Properties.LabelledBy!).Content);
        Assert.AreEqual("As on your passport", ((TextNode)record.Properties.DescribedBy!).Content);
    }

    [TestMethod]
    public void SelectableTextHasACopyAction()
    {
        TextNode text = null!;
        using var h = Harness.Open(() => Column(text = Text("Copy me").Selectable()), 300, 100);
        SemanticTree tree = Activate(h);
        SemanticRecord record = FindElement(tree, SemanticRole.Label);
        CollectionAssert.Contains(record.Properties.CustomActions, "Copy");
        ((SelectableText)text.Behavior!).Select(0, 4);
        Assert.IsTrue(tree.Perform(record.Id, new SemanticActionRequest(SemanticAction.CustomAction) { CustomAction = 0 }));
        Settle(h);
        Assert.AreEqual("Copy", h.Platform.Clipboard?.GetTextAsync().Result);
    }

    [TestMethod]
    public void ALargeDocumentExposesTheLinesInViewWithoutShapingTheRest()
    {
        var document = new TextDocument(string.Join('\n', Enumerable.Range(0, 100_000).Select(i => "line " + i)));
        TextEditorNode area = null!;
        using var h = Harness.Open(() => Column(area = TextArea(document).Height(200)), 300, 300);
        SemanticTree tree = Activate(h);
        SemanticRecord record = FindElement(tree, SemanticRole.MultilineTextInput);
        int runs = record.ChildSpan.ToArray().Count(r => r.Kind == SemanticRecordKind.TextRun);
        Assert.IsTrue(runs is > 0 and <= 2 * TextEditorNode.ChunkSize, $"{runs} runs: the chunks in view");
        Assert.IsLessThan(400, Enumerable.Range(0, area.Editor.Layout.ParagraphCount).Count(area.Editor.Layout.IsShapedUnchecked));

        h.Window.Scroll(50, 50, 0, 500_000);
        Settle(h);
        SemanticRecord first = record.ChildSpan.ToArray().First(r => r.Kind == SemanticRecordKind.TextRun);
        StringAssert.StartsWith(first.Run!.Text, "line ");
        Assert.AreNotEqual("line 0\n", first.Run.Text, "the exposed lines moved with the view");
    }

    [TestMethod]
    public void ARelationsTextIsTheNameAndDescriptionAssistiveTechnologiesGet()
    {
        // AccessKit's adapters resolve labelled_by into the name (a label's value, else the target's name), so what a
        // test reads resolves it the same way; they do not read described_by, so the description is sent resolved.
        var hint = new Signal<string>("We never share it.");
        TextNode label = null!;
        Node button = null!;
        using var h = Harness.Open(() =>
        {
            label = Text("Email address");
            TextNode help = Text(() => hint.Value);
            button = Button("Send", () => { });
            return Column(label, TextField("").LabelledBy(label).DescribedBy(help).TestId("field"), help, button,
                Row().Focusable().LabelledBy(button).Role(SemanticRole.Slider).TestId("slider"));
        }, 300, 200);
        SemanticTree tree = Activate(h);
        AccessibleElement root = h.Host.ReadAccessibility()!;
        AccessibleElement field = root.DescendantsAndSelf().Single(e => e.TestId == "field");
        Assert.AreEqual("Email address", field.Name, "a label's text (its value)");
        Assert.AreEqual("We never share it.", field.Description);
        Assert.AreEqual("Send", root.DescendantsAndSelf().Single(e => e.TestId == "slider").Name, "a target's own name");
        SemanticRecord record = FindElement(tree, SemanticRole.TextInput);
        Assert.IsNull(record.Properties.Name, "the name stays a relation, which the adapters resolve as the label changes");

        // The description is copied, so a change of the describing text sends the described element again.
        bool sent = false;
        h.Window.Accessibility!.Delivery = _ => sent |= tree.TakeUpdate(false, []).Contains(record);
        hint.Value = "Only for receipts.";
        Settle(h);
        Assert.IsTrue(sent, "the field is sent again with its new description");
        Assert.AreEqual("Only for receipts.", h.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.TestId == "field").Description);
    }

    [TestMethod]
    public void SelectableTextCanSelectViaSemanticsAndCopy()
    {
        var enabled = new Signal<bool>(true);
        using var ui = UITest.Mount(() => Column(Text("Hello world").Selectable().Enabled(() => enabled.Value).TestId("sel")), new Size(300, 100));
        AccessibleElement sel = ui.FindAccessible(SemanticRole.Label);
        Assert.AreNotEqual(SemanticActions.None, sel.Actions & SemanticActions.SetTextSelection);
        Assert.AreNotEqual(SemanticActions.None, sel.Actions & SemanticActions.CustomAction);

        Assert.IsTrue(ui.PerformAccessibilityAction(sel, new SemanticActionRequest(SemanticAction.SetTextSelection)
        {
            SelectionAnchor = 6,
            SelectionFocus = 11,
            Number = double.NaN,
        }));
        Assert.IsTrue(ui.PerformAccessibilityAction(sel, new SemanticActionRequest(SemanticAction.CustomAction)
        {
            CustomAction = 0,
            Number = double.NaN,
        }));
        Assert.AreEqual("world", ui.Platform.TestClipboard.Text);

        // Disabled selectable text cannot copy.
        ui.Platform.TestClipboard.Text = "kept";
        enabled.Value = false;
        ui.RunUntilIdle();
        Assert.IsFalse(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Label), new SemanticActionRequest(SemanticAction.CustomAction)
        {
            CustomAction = 0,
            Number = double.NaN,
        }));
        Assert.AreEqual("kept", ui.Platform.TestClipboard.Text);
    }

    [TestMethod]
    public void TextFieldSemanticEditsRespectMaxLength()
    {
        using var ui = UITest.Mount(() => Column(TextField("ab").MaxLength(4).TestId("field")), new Size(300, 100));
        AccessibleElement field = ui.FindAccessible(SemanticRole.TextInput);
        Assert.IsTrue(ui.PerformAccessibilityAction(field, new SemanticActionRequest(SemanticAction.SetValue)
        {
            Text = "abcdef",
            Number = double.NaN,
        }));
        Assert.AreEqual("abcd", ui.FindAccessible(SemanticRole.TextInput).Value);

        Assert.IsTrue(ui.PerformAccessibilityAction(field, new SemanticActionRequest(SemanticAction.SetTextSelection)
        {
            SelectionAnchor = 2,
            SelectionFocus = 4,
            Number = double.NaN,
        }));
        Assert.IsTrue(ui.PerformAccessibilityAction(field, new SemanticActionRequest(SemanticAction.ReplaceSelectedText)
        {
            Text = "XYZ",
            Number = double.NaN,
        }));
        Assert.AreEqual("abXY", ui.FindAccessible(SemanticRole.TextInput).Value);
    }
}
