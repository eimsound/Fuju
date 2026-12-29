using Fuju;
using Fuju.Accessibility;
using Fuju.Testing;
using Fuju.Typography;

namespace TextEditorsGuide.Tests;

[TestClass]
public sealed class TextEditorsTests
{
    [TestMethod]
    public void AnEditorOnThePublicLayoutMovesEditsAndPaintsWrappedTextOfBothDirections()
    {
        // 14 px text on the test text system: 7 px a character, so that "hello " and "world" are two lines in 70 px.
        var editor = new NoteEditor();
        using (var ui = UITest.Mount(() => editor, new Size(70, 200), new TestOptions { PaintsIntoSink = true }))
        {
            ui.Focus(editor);
            ui.Type("hello world");
            Assert.AreEqual("hello world", editor.Text);
            Assert.AreEqual(2, editor.Layout.LineCount);

            // Up and down keep the caret's column; the line's ends are the wrap's two sides.
            Assert.IsTrue(ui.Press(Key.ArrowUp));
            Assert.AreEqual(new TextPosition(5), editor.Caret);
            Assert.IsTrue(ui.Press(Key.ArrowDown));
            Assert.AreEqual(new TextPosition(11), editor.Caret);
            Assert.IsTrue(ui.Press(Key.Home));
            Assert.AreEqual(new TextPosition(6), editor.Caret);
            ui.Press(Key.ArrowUp);
            ui.Press(Key.End);
            Assert.AreEqual(new TextPosition(6, TextAffinity.Upstream), editor.Caret);
            Assert.AreEqual(new Rect(42, 0, 0, 14), editor.Layout.CaretRect(editor.Caret));

            // A click with Shift extends the selection to the caret stop nearest the point; typing replaces it.
            ui.Window.Down(new Point(12, 20), modifiers: KeyModifiers.Shift);
            ui.Window.Up(new Point(12, 20), modifiers: KeyModifiers.Shift);
            Assert.AreEqual((6, 8), (editor.SelectionStart, editor.SelectionEnd));
            ui.Type("X");
            Assert.AreEqual("hello Xrld", editor.Text);

            // An input method's composition, accepted.
            ui.Window.CompositionStart();
            ui.Window.CompositionUpdate("ni", 2, 0);
            Assert.AreEqual("hello Xnirld", editor.Text);
            ui.Window.Type("\u4F60");
            ui.Window.CompositionEnd();
            ui.RunUntilIdle();
            Assert.AreEqual("hello X\u4F60rld", editor.Text);

            // What is painted reaches a paint sink line by line, with the text the glyphs stand for.
            Assert.AreEqual("hello X\u4F60|rld", string.Join("|", ui.Sink.TextOf(editor)));

            // Where a range is shown: a line each, the first being the first line's part.
            var target = (Fuju.Input.ITextInputTarget)editor;
            Rect[] lines = new Rect[4];
            Assert.AreEqual(2, target.TextBounds(4, 6, lines));
            Assert.AreEqual(target.TextBounds(4, 6), lines[0]);
            Assert.AreEqual(new Rect(0, 14, 14, 14), lines[1]);
        }

        // Right through a line with a right-to-left word: the caret goes right on the screen, back through the word's text.
        var bidi = new NoteEditor();
        using (var ui = UITest.Mount(() => bidi, new Size(400, 100)))
        {
            ui.Focus(bidi);
            ui.Type("ab \u05D0\u05D1\u05D2 cd");
            ui.Press(Key.Home);
            var visited = new List<int> { bidi.Caret.Index };
            float x = bidi.Layout.CaretRect(bidi.Caret).X;
            while (bidi.Caret.Index < bidi.Text.Length && visited.Count < 20)
            {
                ui.Press(Key.ArrowRight);
                float next = bidi.Layout.CaretRect(bidi.Caret).X;
                Assert.IsGreaterThan(x, next, $"after {bidi.Caret}");
                x = next;
                visited.Add(bidi.Caret.Index);
            }

            CollectionAssert.AreEqual(new[] { 0, 1, 2, 5, 4, 3, 7, 8, 9 }, visited);
        }
    }

    // snippet: annotations
    [TestMethod]
    public void WhatACheckerFoundIsOnTheTextAScreenReaderReads()
    {
        var editor = new NoteEditor();
        using var ui = UITest.Mount(() => editor.AccessibleName("Notes"), new Size(400, 100));
        ui.Focus(editor);
        ui.Type("call teh foo");
        editor.Annotations =
        [
            new TextAnnotation(5, 8, TextAnnotationKind.SpellingError),
            new TextAnnotation(9, 12, TextAnnotationKind.Error, "The name 'foo' does not exist"),
        ];

        ui.Expect(editor).HasAnnotation(TextAnnotationKind.SpellingError, "teh")
            .HasAnnotation(TextAnnotationKind.Error, "foo", "The name 'foo' does not exist")
            .HasNoAnnotation(TextAnnotationKind.SearchMatch);
        ui.Audit(); // An error without a note would fail it: a screen reader would have nothing to say.
    }
    // endsnippet: annotations

    [TestMethod]
    public void AnEditorOfOnesOwnIsDrawnInTheFontItsPlaceInherits()
    {
        // The size, features and letter spacing a text node inside the column would take, and their change later.
        var editor = new NoteEditor();
        var size = new Signal<float>(20);
        Node column = UI.Column(editor).FontSize(() => size.Value).FontFeatures(FontFeatures.TabularFigures).LetterSpacing(0.1f);
        using var ui = UITest.Mount(() => column, new Size(400, 200));
        InheritedFont font = editor.ResolveInheritedFont(ui.Host.TextSystem);
        Assert.AreEqual(20, font.Size);
        Assert.AreEqual(2, font.LetterSpacing, 0.001f);
        Assert.IsTrue(FontFeatures.TabularFigures.Equals(font.Features));

        ui.Focus(editor);
        ui.Type("12");
        float caret = editor.Layout.CaretRect(editor.Caret).X;
        Assert.AreEqual(20, editor.Layout.CaretRect(editor.Caret).Height);
        size.Value = 30;
        ui.RunUntilIdle();
        Assert.AreEqual(30, editor.Layout.CaretRect(editor.Caret).Height);
        Assert.IsGreaterThan(caret, editor.Layout.CaretRect(editor.Caret).X);
    }

    // snippet: test
    [TestMethod]
    public void EachSystemsKeysMoveByItsWords()
    {
        // Windows' keys: Control+Right goes to the next word's start.
        var editor = new NoteEditor();
        using (var ui = UITest.Mount(() => editor, new Size(400, 100)))
        {
            ui.Focus(editor);
            ui.Type("one two");
            ui.Press(Key.Home);
            ui.Press(Key.ArrowRight, KeyModifiers.Control);
            Assert.AreEqual(4, editor.Caret.Index);
        }

        // A Mac's: the system's key bindings decide, and Option+Right goes to the word's end.
        var mac = new TestOptions { PrimaryModifier = KeyModifiers.Meta, InterpretsKeys = true };
        editor = new NoteEditor();
        using (var ui = UITest.Mount(() => editor, new Size(400, 100), mac))
        {
            ui.Focus(editor);
            ui.Type("one two");
            ui.Press(Key.ArrowLeft, KeyModifiers.Meta);
            ui.Press(Key.ArrowRight, KeyModifiers.Alt);
            Assert.AreEqual(3, editor.Caret.Index);
        }
    }
    // endsnippet: test

    [TestMethod]
    public void AScrollerOfOnesOwnMovesALongTextByThePixelAndPaintsWhatIsInView()
    {
        // Two million lines of 14 px: taller than a float places to the pixel (its step there is 2 px).
        var view = new LogView(new NumberedLines(2_000_000));
        using (var ui = UITest.Mount(() => view, new Size(300, 140), new TestOptions { PaintsIntoSink = true }))
        {
            ui.Focus(view);
            Assert.IsTrue(ui.Press(Key.End));
            Assert.AreEqual((2_000_000 * 14.0) - 140, view.Top);

            // An arrow key and a trackpad's pixel move it by exactly that much, at the far end.
            ui.Press(Key.ArrowUp);
            Assert.AreEqual((2_000_000 * 14.0) - 140 - Scroller.LineStep, view.Top);
            ui.Scroll(view, 0, 1);
            Assert.AreEqual((2_000_000 * 14.0) - 140 - Scroller.LineStep + 1, view.Top);

            // What is painted is the lines in view: the first cut by a pixel at the top.
            IReadOnlyList<string> painted = ui.Sink.TextOf(view);
            Assert.AreEqual("Line 1999987", painted[0]);
            Assert.AreEqual("Line 1999997", painted[^1]);
        }
    }

    [TestMethod]
    public void AnEditorOfOnesOwnGivesAssistiveTechnologiesItsWrappedLinesItsSelectionAndItsEdits()
    {
        var editor = new NoteEditor();
        using var ui = UITest.Mount(() => editor.AccessibleName("Notes"), new Size(70, 200));
        ui.Focus(editor);
        ui.Type("hello world\nend");

        // Each line as laid out is a text run: the wrapped paragraph is two, the line break ends the first paragraph.
        AccessibleElement notes = ui.FindAccessible(SemanticRole.MultilineTextInput, "Notes");
        AccessibleElement[] runs = notes.Children.Where(e => e.Role == SemanticRole.TextRun).ToArray();
        CollectionAssert.AreEqual(new[] { "hello ", "world\n", "end" }, runs.Select(r => r.Value).ToArray());
        Assert.AreEqual(14, runs[1].Bounds.Y - runs[0].Bounds.Y, "a line below the first");
        Assert.AreEqual((15, 15), (notes.SelectionAnchor, notes.SelectionFocus));

        // A screen reader selects "world" and dictates over it; the shorter line no longer wraps.
        Assert.IsTrue(ui.PerformAccessibilityAction(notes, new SemanticActionRequest(SemanticAction.SetTextSelection) { SelectionAnchor = 6, SelectionFocus = 11 }));
        Assert.AreEqual((6, 11), (editor.SelectionStart, editor.SelectionEnd));
        Assert.IsTrue(ui.PerformAccessibilityAction(notes, new SemanticActionRequest(SemanticAction.ReplaceSelectedText) { Text = "you" }));
        Assert.AreEqual("hello you\nend", editor.Text);
        notes = ui.FindAccessible(SemanticRole.MultilineTextInput, "Notes");
        Assert.AreEqual((9, 9), (notes.SelectionAnchor, notes.SelectionFocus));
        CollectionAssert.AreEqual(new[] { "hello you\n", "end" }, notes.Children.Where(e => e.Role == SemanticRole.TextRun).Select(r => r.Value).ToArray());
        ui.Audit();
    }

    [TestMethod]
    public void ADragHeldBelowAScrollerOfOnesOwnScrollsOnAndSelectsWhatComesIntoView()
    {
        var view = new LogView(new NumberedLines(1000));
        using var ui = UITest.Mount(() => view, new Size(300, 140));

        // Press on the second line, drag 50 px below the view and hold the pointer still there.
        ui.Window.Move(new Point(50, 20));
        ui.Window.Down(new Point(50, 20));
        ui.Window.Move(new Point(50, 190));
        ui.RunUntilIdle();
        Assert.AreEqual((1, 9), view.SelectedLines, "The selection reaches the last line in view.");

        // 50 px beyond is 750 px a second: half a second later the view is 375 px down and the selection with it.
        ui.AdvanceTime(TimeSpan.FromMilliseconds(500));
        Assert.AreEqual(375, view.Top, 20);
        Assert.AreEqual((int)((view.Top + 139) / 14), view.SelectedLines.Last, "The selection follows the bottom edge.");

        // Released, it stops.
        ui.Window.Up(new Point(50, 190));
        ui.RunUntilIdle();
        double top = view.Top;
        ui.AdvanceTime(TimeSpan.FromMilliseconds(500));
        Assert.AreEqual(top, view.Top);
    }
}
