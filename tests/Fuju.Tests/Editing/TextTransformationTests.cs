using Fuju.Accessibility;
using Fuju.Editing;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>
/// Input and output transformations: an edit filtered or rewritten before it applies, and a display that differs from
/// the value with the caret, the selection, hit testing and assistive technology mapped between the two (the fake text
/// system: 7 px per character).
/// </summary>
[TestClass]
public sealed class TextTransformationTests
{
    private const float Advance = 7;

    private static TextEditor Editor(string text = "", bool multiline = false)
    {
        var editor = new TextEditor { IsMultiline = multiline, Convention = TextEditingConvention.Windows };
        editor.LayOut(new TestTextSystem(), new TextLayoutOptions(new FontId(1), 14));
        editor.SetText(text);
        editor.EnsureLayout();
        return editor;
    }

    private static readonly TextInputTransformation Digits = TextInputTransformation.Create(static edit =>
    {
        for (int i = edit.Text.Length - 1; i >= 0; i--)
        {
            if (!char.IsAsciiDigit(edit.Text[i]))
                edit.Delete(i, i + 1);
        }
    });

    /// <summary>A date's digits shown as MM/DD/YYYY.</summary>
    private static readonly TextOutputTransformation Date = TextOutputTransformation.Create(static buffer =>
    {
        if (buffer.Text.Length > 2)
            buffer.Insert(2, "/");
        if (buffer.Text.Length > 4)
            buffer.Insert(4, "/");
    });

    // ---- Input ----

    [TestMethod]
    public void AnInputTransformationRewritesAnEditAsOneUndoStep()
    {
        TextEditor editor = Editor("12");
        editor.InputTransformation = Digits;
        editor.Select(1, 1);
        Assert.IsTrue(editor.Insert("a3b"));
        Assert.AreEqual("132", editor.Text, "the letters are dropped");
        Assert.AreEqual((2, 2), (editor.Anchor, editor.Caret), "the caret follows what was kept");

        Assert.IsFalse(editor.Insert("x"), "an edit the transformation empties changes nothing");
        Assert.AreEqual("132", editor.Text);

        Assert.IsTrue(editor.Undo());
        Assert.AreEqual("12", editor.Text, "the rewritten edit is one step");
        Assert.AreEqual(1, editor.Caret);
    }

    [TestMethod]
    public void ARejectedEditKeepsTheTextAndSelection()
    {
        TextEditor editor = Editor("abc");
        editor.InputTransformation = TextInputTransformation.Create(static edit =>
        {
            if (edit.Text.Length < edit.OriginalText.Length)
                edit.Reject();
        });
        editor.Select(1, 2);
        editor.Execute(TextCommand.DeleteBackward, extend: false);
        Assert.AreEqual("abc", editor.Text);
        Assert.AreEqual((1, 2), (editor.Anchor, editor.Caret));
        Assert.IsTrue(editor.Insert("X"));
        Assert.AreEqual("aXc", editor.Text);
    }

    [TestMethod]
    public void ACompositionIsTransformedWhenCommittedAndCodeIsNot()
    {
        TextEditor editor = Editor();
        editor.InputTransformation = TextInputTransformation.Create(static edit => edit.Replace(0, edit.Text.Length, edit.Text.ToUpperInvariant()));
        editor.StartComposition();
        editor.UpdateComposition("ka", 2, 0);
        Assert.AreEqual("ka", editor.Text, "a composition shows as the input method has it");
        editor.Insert("ka");
        Assert.AreEqual("KA", editor.Text);
        Assert.AreEqual(2, editor.Caret);

        editor.SetText("lower");
        Assert.AreEqual("lower", editor.Text, "text set from code is not the user's edit");
        Assert.IsFalse(editor.CanUndo, "replacing the text from code clears the edit history");
    }

    [TestMethod]
    public void AResultPastTheLengthLimitIsRejected()
    {
        TextEditor editor = Editor("ab");
        editor.MaxLength = 4;
        editor.InputTransformation = TextInputTransformation.Create(static edit => edit.Insert(edit.Text.Length, "!!"));
        Assert.IsFalse(editor.Insert("c"), "ab c !! is five");
        Assert.AreEqual("ab", editor.Text);
    }

    // ---- Output ----

    [TestMethod]
    public void AnOutputTransformationChangesTheDisplayAndNotTheValue()
    {
        TextEditor editor = Editor("12052026");
        editor.OutputTransformation = Date;
        editor.EnsureLayout();
        Assert.AreEqual("12052026", editor.Text);
        Assert.AreEqual("12/05/2026", editor.Display.ParagraphText(0).ToString());

        // A caret where text is shown inserted is shown before it; the next index is after it.
        Assert.AreEqual(2 * Advance, editor.CaretRect(2, upstream: false).X, 0.01f);
        Assert.AreEqual(4 * Advance, editor.CaretRect(3, upstream: false).X, 0.01f);
        Assert.AreEqual(3 * Advance, editor.CaretRect(2, upstream: false, rangeEnd: true).X, 0.01f, "a range ending there takes the separator in");

        // A press on the separator, or after it, is the index it was inserted at.
        Assert.AreEqual(2, editor.HitTest(new Point((2 * Advance) + 2, 5), out _));
        Assert.AreEqual(3, editor.HitTest(new Point((4 * Advance) + 1, 5), out _));
        Assert.AreEqual(8, editor.HitTest(new Point(100 * Advance, 5), out _));

        Rect first = editor.FirstLineBounds(0, 2);
        Assert.AreEqual(3 * Advance, first.Width, 0.01f, "a selection ending at a separator covers it");
    }

    [TestMethod]
    public void TheArrowsStepOverShownTextAndEditsKeepTheMapping()
    {
        TextEditor editor = Editor("1205");
        editor.OutputTransformation = Date;
        editor.EnsureLayout();
        editor.Select(2, 2);
        editor.Execute(TextCommand.MoveRight, extend: false);
        Assert.AreEqual(3, editor.Caret, "one step in the value, past the separator");
        editor.Execute(TextCommand.MoveLeft, extend: false);
        editor.Execute(TextCommand.MoveLeft, extend: false);
        Assert.AreEqual(1, editor.Caret);
        editor.Execute(TextCommand.MoveLineEnd, extend: false);
        Assert.AreEqual(4, editor.Caret);

        editor.Insert("2026");
        editor.EnsureLayout();
        Assert.AreEqual("12/05/2026", editor.Display.ParagraphText(0).ToString(), "the display follows each edit");
        Assert.AreEqual(10 * Advance, editor.CaretRect(editor.Caret, upstream: false).X, 0.01f);
        editor.Execute(TextCommand.DeleteBackward, extend: false);
        editor.EnsureLayout();
        Assert.AreEqual("1205202", editor.Text);
        Assert.AreEqual("12/05/202", editor.Display.ParagraphText(0).ToString());
    }

    [TestMethod]
    public void OnlyASingleLineFieldTakesAnOutputTransformation()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => Editor(multiline: true).OutputTransformation = Date);
        Assert.ThrowsExactly<InvalidOperationException>(() => new TextEditor(password: true).OutputTransformation = Date);
        Assert.ThrowsExactly<ArgumentException>(() => TextOutputTransformation.Create(static b =>
        {
            b.Replace(0, 2, "x");
            b.Replace(1, 3, "y");
        }).Transform(new TextOutputBuffer("abcd")));
    }

    [TestMethod]
    public void AssistiveTechnologyReadsAndSelectsWhatIsShown()
    {
        var value = new Signal<string>("12052026");
        TextEditorNode editor = null!;
        using var h = Harness.Open(() => Column(editor = TextField(() => value.Value, v => value.Value = v).OutputTransformation(Date).InputTransformation(Digits)), 300, 100);
        SemanticTree tree = Fuju.Tests.Accessibility.SemanticTreeTests.Activate(h);
        SemanticRecord field = Fuju.Tests.Accessibility.SemanticTreeTests.FindElement(tree, SemanticRole.TextInput);
        Assert.AreEqual("12/05/2026", field.Properties.Value);

        tree.Perform(field.Id, new SemanticActionRequest(SemanticAction.SetTextSelection) { SelectionAnchor = 3, SelectionFocus = 5 });
        Fuju.Tests.Accessibility.SemanticTreeTests.Settle(h);
        Assert.AreEqual((2, 4), editor.Selection, "the display's 05 is the value's 05");
        Assert.AreEqual(2, field.Properties.SelectionAnchor, "a selection covers the separator before its first digit");

        tree.Perform(field.Id, new SemanticActionRequest(SemanticAction.ReplaceSelectedText) { Text = "1-1" });
        Fuju.Tests.Accessibility.SemanticTreeTests.Settle(h);
        Assert.AreEqual("12112026", value.Value, "an edit from assistive technology is transformed as typing is");
        Assert.AreEqual("12/11/2026", field.Properties.Value);
    }
}
