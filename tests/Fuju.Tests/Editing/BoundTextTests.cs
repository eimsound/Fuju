using Fuju.Editing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>
/// A bound string changed from outside where <see cref="TextBinding.KeepsSelection"/> is on: what the caret, the
/// selection, the input method, the undo history, the view and a native field make of it, and that it changes nothing
/// where it is off.
/// </summary>
[TestClass]
public sealed class BoundTextTests
{
    private const float Advance = 7;

    private readonly Signal<string> _value = new("");
    private readonly Signal<bool> _on = new(true);
    private readonly Signal<int> _touched = new(0);
    private readonly List<string> _written = [];

    // Reads the value, and a signal that has it read again unchanged.
    private string Read()
    {
        _ = _touched.Value;
        return _value.Value;
    }

    private void Write(string text)
    {
        _written.Add(text);
        _value.Value = text;
    }

    private Harness Open(string value, out TextEditorNode field, bool multiline = false, TestOptions? options = null)
    {
        _value.Value = value;
        TextEditorNode node = null!;
        Node Content() => Column(node = multiline ? TextArea(Read, Write).Height(100) : TextField(Read, Write).Width(200))
            .Provide(TextBinding.KeepsSelection, () => _on.Value);
        Harness ui = options is null ? Harness.Open(Content) : Harness.Open(options, Content);
        field = node;
        return ui;
    }

    /// <summary>Runs frames; a focused field's caret keeps the clock running, so settling would not end.</summary>
    private static void Frames(Harness ui)
    {
        for (int i = 0; i < 3 && ui.Window.Frame(); i++)
        {
        }
    }

    private static void Focus(Harness ui, Node node)
    {
        ui.Window.Click(node);
        Frames(ui);
    }

    // ---- Where the caret and the selection go ----

    [TestMethod]
    [DataRow("abc", "abcX", 1, 1, 1, 1, DisplayName = "text added after the caret")]
    [DataRow("abc", "Xabc", 1, 1, 2, 2, DisplayName = "text added before the caret")]
    [DataRow("abc", "bc", 1, 1, 0, 0, DisplayName = "text removed before the caret")]
    [DataRow("abc", "aXbc", 1, 1, 1, 1, DisplayName = "text added at the caret goes after it")]
    [DataRow("one two three", "one 2 three", 5, 5, 5, 5, DisplayName = "a caret in what is replaced goes after what replaced it")]
    [DataRow("one two three", "zero one two three", 7, 4, 12, 9, DisplayName = "a backward selection stays backward")]
    [DataRow("one two three", "one Xtwo three", 4, 7, 5, 8, DisplayName = "text added at the selection's start stays out of it")]
    [DataRow("one two three", "one twoX three", 4, 7, 4, 7, DisplayName = "text added at the selection's end stays out of it")]
    [DataRow("one two three", "one tXwo three", 4, 7, 4, 8, DisplayName = "text added inside the selection is in it")]
    [DataRow("one two three", "one 2 three", 13, 5, 11, 5, DisplayName = "what stays of a selection's end stays selected")]
    [DataRow("one two three", "one 2 three", 0, 5, 0, 4, DisplayName = "what stays of a selection's start stays selected")]
    [DataRow("one two three", "one 2 three", 6, 5, 5, 5, DisplayName = "a selection replaced whole is a caret")]
    [DataRow("a\U0001F469b", "a\U0001F469\u200D\U0001F4BBb", 3, 3, 6, 6, DisplayName = "an emoji that grows by a joined one")]
    [DataRow("\U0001F44D", "\U0001F44D\U0001F3FD", 2, 2, 4, 4, DisplayName = "an emoji that takes a skin tone")]
    [DataRow("ex", "e\u0301x", 1, 1, 2, 2, DisplayName = "a letter that takes an accent")]
    [DataRow("\U0001F600", "\U0001F601\U0001F600", 0, 2, 2, 4, DisplayName = "an emoji before one that shares its high surrogate")]
    [DataRow("\U0001F1E9\U0001F1EA\U0001F1EB\U0001F1F7", "\U0001F1EC\U0001F1E9\U0001F1EA\U0001F1EB\U0001F1F7", 4, 4, 10, 10,
        DisplayName = "flags that pair up differently")]
    public void TheCaretAndTheSelectionMoveWithTheTextThatStays(string before, string after, int anchor, int caret, int anchorAfter, int caretAfter)
    {
        using Harness ui = Open(before, out TextEditorNode field);
        field.Select(anchor, caret);
        _value.Value = after;
        ui.Settle();
        Assert.AreEqual(after, field.Text);
        Assert.AreEqual((anchorAfter, caretAfter), field.Selection);
        Assert.IsTrue(TextBoundaries.IsGraphemeBoundary(after, caretAfter), "never inside a character");
    }

    [TestMethod]
    public void LineBreaksAreComparedAsTheTextHoldsThem()
    {
        using (Harness ui = Open("a\r\nb\r\nc", out TextEditorNode area, multiline: true))
        {
            area.Select(3, 3);
            _value.Value = "a\r\nb\r\nc\u2028d";
            ui.Settle();
            Assert.AreEqual("a\nb\nc\nd", area.Text);
            Assert.AreEqual((3, 3), area.Selection);
        }

        using (Harness ui = Open("a\nb", out TextEditorNode field))
        {
            field.Select(1, 1);
            _value.Value = "a\nbc";
            ui.Settle();
            Assert.AreEqual("abc", field.Text, "a single line drops them");
            Assert.AreEqual((1, 1), field.Selection);
        }
    }

    [TestMethod]
    [DataRow(1, 2, 4, 4, 10, DisplayName = "by characters")]
    [DataRow(2, 0, 5, 2, 11, DisplayName = "by words, after a double click")]
    public void ADragThatSelectsGoesOnFromTheTextItBeganAt(int clicks, int start, int end, int startAfter, int endAfter)
    {
        using Harness ui = Open("abcd efgh", out TextEditorNode field);
        Point origin = field.Viewport.BoundsInWindow.Origin;
        Point At(int index) => new(origin.X + (Advance * index) + 1, origin.Y + 5);
        ui.Window.Move(At(2));
        ui.Window.Down(At(2), clickCount: clicks);
        ui.Window.Move(At(4));
        Assert.AreEqual((start, end), field.Selection);
        _value.Value = "X abcd efgh";
        Frames(ui);
        ui.Window.Move(At(10));
        ui.Window.Up(At(10));
        Assert.AreEqual((startAfter, endAfter), field.Selection);
    }

    [TestMethod]
    public void ACaretAtAWrappedLinesEndStaysThere()
    {
        using Harness ui = Open("one two three four", out TextEditorNode area, multiline: true);
        area.Width(Advance * 10);
        ui.Settle();
        int end = area.Editor.Layout.Paragraph(0).LineAt(0).End;
        Assert.IsLessThan(area.Text.Length, end);
        area.Editor.Select(end, end, upstream: true);
        _value.Value = "one two three four five";
        ui.Settle();
        Assert.IsTrue(area.Editor.IsUpstream, "not at the start of the next line");
    }

    // ---- What it is on for ----

    [TestMethod]
    public void OnlyABindingWhereItIsOnAtTheChangeKeepsTheSelection()
    {
        TextEditorNode inside = null!, outside = null!;
        _on.Value = false;
        _value.Value = "abc";
        using Harness ui = Harness.Open(() => Column(
            Column(inside = TextField(Read, Write)).Provide(TextBinding.KeepsSelection, () => _on.Value),
            outside = TextField(Read, Write)));
        inside.Select(1, 1);
        _value.Value = "abcd";
        ui.Settle();
        Assert.AreEqual((4, 4), inside.Selection, "off, the whole text is replaced");

        // Turned on, and later off, together with a change: it is so for that change.
        inside.Select(1, 2);
        outside.Select(1, 2);
        _on.Value = true;
        _value.Value = "Xabcd";
        ui.Settle();
        Assert.AreEqual((2, 3), inside.Selection);
        Assert.AreEqual((5, 5), outside.Selection);

        inside.Text = "Xabcde";
        Assert.AreEqual((6, 6), inside.Selection, "assigning the text replaces it whole");

        inside.Select(1, 1);
        _on.Value = false;
        _value.Value = "Xabc";
        ui.Settle();
        Assert.AreEqual((4, 4), inside.Selection);
        Assert.IsEmpty(_written);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "the bindings run after the handler")]
    [DataRow(true, DisplayName = "the bindings run before the handler returns, as while it shows a system dialog")]
    public void WhatAHandlerMakesOfTheUsersEditIsShownAsWithoutIt(bool flushes)
    {
        (string, (int, int), string) Type(bool on)
        {
            _on.Value = on;
            TextEditorNode field = null!;
            _value.Value = "12";
            using Harness ui = Harness.Open(() => Column(field = TextField(Read, v =>
            {
                _value.Value = v.Replace("-", "", StringComparison.Ordinal).ToUpperInvariant();
                if (flushes)
                    Reactive.Flush();
            })).Provide(TextBinding.KeepsSelection, () => _on.Value));
            Focus(ui, field);
            field.Select(1, 1);
            ui.Window.Type("-");
            ui.Window.Type("a");
            Frames(ui);
            return (field.Text, field.Selection, _value.Value);
        }

        Assert.AreEqual(Type(on: false), Type(on: true));
        Assert.AreEqual("1A2", _value.Value);
    }

    // ---- The undo history and the value ----

    [TestMethod]
    public void AChangeFromOutsideIsNotWrittenBackAndCannotBeUndone()
    {
        using Harness ui = Open("abc", out TextEditorNode field);
        Focus(ui, field);
        field.Select(1, 1);
        ui.Window.Type("d");
        Frames(ui);
        _value.Value = "Xadbc";
        Frames(ui);
        Assert.AreEqual((3, 3), field.Selection);
        Assert.IsFalse(field.Editor.CanUndo, "undoing would bring back a text the value never had");
        ui.Window.Type("e");
        ui.Window.KeyDown('z', KeyModifiers.Control);
        Frames(ui);
        Assert.AreEqual("Xadbc", field.Text, "what is typed after it is undone alone");
        CollectionAssert.AreEqual(new[] { "adbc", "Xadebc", "Xadbc" }, _written);
    }

    // ---- Input methods ----

    [TestMethod]
    public void AChangeGivesUpTheCompositionWithoutWritingItAndTheInputMethodGoesOnWhereItWas()
    {
        using Harness ui = Open("abcd", out TextEditorNode field);
        Focus(ui, field);
        field.Select(3, 1);
        ui.Window.Events.OnCompositionStart();
        ui.Window.Events.OnCompositionUpdate("ni", 2, 0);
        Frames(ui);
        Assert.AreEqual("anid", field.Text);
        var reports = new List<(string, (int, int))>();
        field.OnEditStateChanged(box => reports.Add((box.Text, box.Selection)));
        _value.Value = "Xabcd";
        Frames(ui);
        Assert.IsFalse(field.IsComposing);
        CollectionAssert.AreEqual(new[] { ("Xabcd", (4, 2)) }, reports, "one change, with the selection composed over back");
        Assert.IsEmpty(_written);

        ui.Window.Events.OnCompositionUpdate("nih", 3, 0);
        Assert.AreEqual("Xanihd", field.Text);
        _touched.Value++;
        Frames(ui);
        Assert.IsTrue(field.IsComposing, "a value read again unchanged leaves the composition alone");
        ui.Window.Type("\u4F60");
        ui.Window.Events.OnCompositionEnd();
        Frames(ui);
        Assert.AreEqual("Xa\u4F60d", field.Text);
        CollectionAssert.AreEqual(new[] { "Xa\u4F60d" }, _written);
    }

    // ---- Native fields ----

    [TestMethod]
    public void ANativeFieldIsGivenTheTextAndItsSelectionOnce()
    {
        using Harness ui = Open("abc", out TextEditorNode field,
            options: new TestOptions { PaintsIntoSink = true, NativeTextFields = true, ImageDecoder = new FakeImageDecoder() });
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        native.Select(3, 1);
        ui.Settle();
        int texts = native.SetTextCount, selections = native.SetSelectionCount;
        _value.Value = "Xabc";
        ui.Settle();
        Assert.AreEqual(("Xabc", 4, 2), (native.Text, native.Anchor, native.Caret));
        Assert.AreEqual((4, 2), field.Selection);
        Assert.AreEqual((texts + 1, selections + 1), (native.SetTextCount, native.SetSelectionCount));

        // Composing: given up on both sides, and not written.
        native.Select(2, 2);
        native.CompositionStart();
        native.CompositionUpdate("ni");
        ui.Settle();
        Assert.AreEqual("Xanibc", field.Text);
        _value.Value = "YXabc";
        ui.Settle();
        Assert.AreEqual(("YXabc", 3, 3, false), (native.Text, native.Anchor, native.Caret, native.IsComposing));
        Assert.IsFalse(field.IsComposing);
        Assert.IsEmpty(_written);

        // Typed in the field before it has the change: where it was typed, in the text with the change.
        _value.Value = "ZYXabc";
        native.Type("!");
        ui.Settle();
        Assert.AreEqual("ZYXa!bc", field.Text);
        Assert.AreEqual(("ZYXa!bc", 5), (native.Text, native.Caret));
        CollectionAssert.AreEqual(new[] { "ZYXa!bc" }, _written);
    }

    // ---- The view ----

    [TestMethod]
    public void TheViewStaysWhereItIsButFollowsACaretItWasShowing()
    {
        using Harness ui = Open("last", out TextEditorNode area, multiline: true);
        _value.Value = string.Join("\n", Enumerable.Range(0, 60).Select(i => "line " + i)) + "\nlast";
        ui.Settle();
        Assert.AreEqual(area.Text.Length, area.Selection.Caret);
        Assert.AreEqual(0, area.ScrollOffset.Y, "nobody types in it: it shows its beginning, not its caret");

        // The caret at the top, the view further down.
        Focus(ui, area);
        area.Select(0, 0);
        Frames(ui);
        ui.Window.Scroll(UITest.CenterOf(area), 0, 300);
        Frames(ui);
        float offset = area.ScrollOffset.Y;
        Assert.IsGreaterThan(100, offset);
        _value.Value += "\nmore";
        Frames(ui);
        Assert.AreEqual(offset, area.ScrollOffset.Y, "reading on elsewhere, the caret does not call the view back");
        _on.Value = false;
        Frames(ui);
        Assert.AreEqual(offset, area.ScrollOffset.Y, "turning it off is no change of the text");
        _on.Value = true;

        // The caret on the last line in view, and lines added above it.
        area.Select(area.Text.Length, area.Text.Length);
        Frames(ui);
        offset = area.ScrollOffset.Y;
        _value.Value = "first\nsecond\n" + _value.Value;
        Frames(ui);
        Assert.IsGreaterThan(offset, area.ScrollOffset.Y);
        Assert.IsLessThanOrEqualTo(area.BoundsInWindow.Bottom, ui.Window.TextInput.CaretBounds.Bottom, "the caret is still in view");
    }

    [TestMethod]
    public void AChangeDoesNotBringThePageBackToTheField()
    {
        TextEditorNode field = null!;
        Scroller page = null!;
        _value.Value = "abc";
        using Harness ui = Harness.Open(() => page = ScrollView(Column(field = TextField(Read, Write), Stack().Height(2000)))
            .Provide(TextBinding.KeepsSelection, () => true));
        Focus(ui, field);
        page.ScrollTo(0, 500);
        Frames(ui);
        _value.Value = "Xabc";
        Frames(ui);
        Assert.AreEqual((4, 4), field.Selection);
        Assert.AreEqual(500, page.ScrollOffset.Y);
    }
}
