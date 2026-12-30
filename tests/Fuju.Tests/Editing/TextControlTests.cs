using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>
/// The text controls, rich text and selectable text through a fake window: binding, keys, the clipboard, input
/// methods, focus, the caret's blink and what each change repaints.
/// </summary>
[TestClass]
public sealed class TextControlTests
{
    private const float Advance = 7;

    /// <summary>Runs frames; a focused field's caret keeps the clock running, so settling would not end.</summary>
    private static void Frames(Harness ui, int count = 3)
    {
        for (int i = 0; i < count; i++)
        {
            if (!ui.Window.Frame())
                return;
        }
    }

    private static Harness Open(Func<Node> content, float width = 400)
    {
        Harness ui = Harness.Open(content, width, 300);
        return ui;
    }

    private static void Focus(Harness ui, Node node)
    {
        ui.Window.Click(node);
        Frames(ui);
    }

    // ---- Binding and typing ----

    [TestMethod]
    public void ATextFieldBindsBothWays()
    {
        var draft = new Signal<string>("hi");
        var edits = new List<string>();
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField(() => draft.Value, v =>
        {
            edits.Add(v);
            draft.Value = v;
        })));
        Assert.AreEqual("hi", field.Text);
        Focus(ui, field);
        ui.Window.Type("!");
        Frames(ui);
        Assert.AreEqual("hi!", draft.Value, "typing writes the value");
        draft.Value = "reset";
        Frames(ui);
        Assert.AreEqual("reset", field.Text, "the value writes the field");
        Assert.AreEqual(5, field.Selection.Caret);
        field.Text = "choice";
        Frames(ui);
        Assert.AreEqual("reset", draft.Value, "setting Text does not write back through the binding");
        ui.Window.Type("!");
        Frames(ui);
        CollectionAssert.AreEqual(new[] { "hi!", "choice!" }, edits, "only user edits reach the setter");
    }

    [TestMethod]
    public void ASetterThatRejectsACharacterTakesItOffTheScreen()
    {
        var digits = new Signal<string>("12");
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField(() => digits.Value, v => digits.Value = OnlyDigits(v))));
        Focus(ui, field);
        field.Select(1, 1);
        ui.Window.Type("a");
        Frames(ui);
        Assert.AreEqual("12", digits.Value);
        Assert.AreEqual("12", field.Text, "the rejected letter is not shown");
        Assert.AreEqual(1, field.Selection.Caret, "the caret stays where the letter was typed");
        ui.Window.Type("3");
        Frames(ui);
        Assert.AreEqual("132", field.Text);
        Assert.AreEqual("132", digits.Value);
    }

    private static string OnlyDigits(string value)
    {
        var sb = new System.Text.StringBuilder(value.Length);
        foreach (char c in value)
        {
            if (char.IsAsciiDigit(c))
                sb.Append(c);
        }

        return sb.ToString();
    }

    [TestMethod]
    public void MacKeysApplyWhenThePlatformsPrimaryModifierIsCommand()
    {
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(() => Column(field = TextField("one two")), configure: p => p.PrimaryModifier = KeyModifiers.Meta);
        Focus(ui, field);
        field.Select(7, 7);
        ui.Window.KeyDown(NamedKey.ArrowLeft, KeyModifiers.Meta);
        Assert.AreEqual(0, field.Selection.Caret, "Command+Left goes to the line start");
        ui.Window.KeyDown('e', KeyModifiers.Control);
        Assert.AreEqual(7, field.Selection.Caret, "Control+E goes to the end");
    }

    [TestMethod]
    public void CopyCutAndPasteUseTheClipboard()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("hello world")));
        Focus(ui, field);
        field.Select(0, 5);
        ui.Window.KeyDown('c', KeyModifiers.Control);
        Assert.AreEqual("hello", ui.Platform.TestClipboard.Text);
        ui.Window.KeyDown('x', KeyModifiers.Control);
        Assert.AreEqual(" world", field.Text);
        field.Select(6, 6);
        ui.Window.KeyDown('v', KeyModifiers.Control);
        Assert.AreEqual(" worldhello", field.Text);
    }

    [TestMethod]
    public void AProgramRunsTheEditCommandsAndFollowsWhichApply()
    {
        var text = new Signal<string>("hello world");
        TextEditorNode field = null!;
        string state = "";
        using Harness ui = Open(() =>
        {
            field = TextField(() => text.Value, v => text.Value = v);
            Effect.Start(() => state = (field.CanCut ? "x" : "-") + (field.CanCopy ? "c" : "-") + (field.CanUndo ? "u" : "-") + (field.CanRedo ? "r" : "-"));
            return Column(field);
        });
        Assert.AreEqual("----", state);
        Assert.IsFalse(field.Cut() || field.Copy() || field.Undo() || field.Redo(), "nothing applies");

        field.Select(0, 5);
        Frames(ui);
        Assert.AreEqual("xc--", state);
        Assert.IsTrue(field.Copy());
        Assert.AreEqual("hello", ui.Platform.TestClipboard.Text);
        Assert.IsTrue(field.Cut());
        Frames(ui);
        Assert.AreEqual(" world", text.Value, "the change handler hears of it");
        Assert.AreEqual("--u-", state);
        Assert.IsTrue(field.CanPaste && field.Paste());
        Assert.AreEqual("hello world", text.Value);
        Assert.IsTrue(field.Undo());
        Frames(ui);
        Assert.AreEqual(" world", text.Value);
        Assert.AreEqual("--ur", state);
        Assert.IsTrue(field.Redo());
        Assert.AreEqual("hello world", text.Value);

        field.Select(0, 5);
        field.IsReadOnly = true;
        Frames(ui);
        Assert.AreEqual("-c--", state, "a read-only box only copies");
        Assert.IsFalse(field.Cut() || field.Paste() || field.Undo());
        Assert.AreEqual("hello world", text.Value);
    }

    [TestMethod]
    public void AProgramDoesNotCopyAPassword()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = PasswordBox("secret")));
        field.SelectAll();
        Assert.IsFalse(field.CanCopy || field.CanCut || field.Copy() || field.Cut());
        Assert.IsTrue(string.IsNullOrEmpty(ui.Platform.TestClipboard.Text));
    }

    [TestMethod]
    public void AReadOnlyBoxSelectsAndCopiesButNothingChangesItsText()
    {
        TextEditorNode area = null!;
        using Harness ui = Open(() => Column(area = TextArea("hello world").ReadOnly(true)));
        Focus(ui, area);
        ui.Window.KeyDown(NamedKey.Home, KeyModifiers.Control);
        ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift);
        ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift);
        Assert.AreEqual((0, 2), (area.Selection.Anchor, area.Selection.Caret), "the keys select");
        ui.Window.KeyDown('c', KeyModifiers.Control);
        Assert.AreEqual("he", ui.Platform.TestClipboard.Text);

        // Typing, deleting, cutting, pasting, undoing and the input method change nothing.
        ui.Platform.TestClipboard.Text = "pasted";
        ui.Window.Type("x");
        ui.Window.KeyDown(NamedKey.Backspace);
        ui.Window.KeyDown(NamedKey.Delete);
        ui.Window.KeyDown('x', KeyModifiers.Control);
        ui.Window.KeyDown('v', KeyModifiers.Control);
        ui.Window.KeyDown('z', KeyModifiers.Control);
        ui.Window.Events.OnTextReplace(0, 5, "bye");
        ui.Window.Events.OnCompositionStart();
        ui.Window.Events.OnCompositionUpdate("ka", 2, 0);
        ui.Window.Events.OnCompositionEnd();
        Frames(ui);
        Assert.AreEqual("hello world", area.Text);
        Assert.AreEqual("pasted", ui.Platform.TestClipboard.Text, "a cut does nothing");
    }

    [TestMethod]
    public void TheKeyboardFollowsTheFocusedFieldsPurposeWithoutFilteringItsText()
    {
        var email = new Signal<bool>(true);
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField()
            .InputPurpose(() => email.Value ? TextInputPurpose.Email : TextInputPurpose.Phone)));
        Focus(ui, field);
        Assert.AreEqual(TextInputPurpose.Email, ui.Window.TextInput.Purpose);
        email.Value = false;
        Frames(ui);
        Assert.AreEqual(TextInputPurpose.Phone, ui.Window.TextInput.Purpose);
        ui.Window.Type("+1 ext");
        Assert.AreEqual("+1 ext", field.Text);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => field.InputPurpose = TextInputPurpose.Password);
    }

    [TestMethod]
    public void APasswordIsNeverCopied()
    {
        TextEditorNode box = null!;
        using Harness ui = Open(() => Column(box = PasswordBox("secret")));
        Focus(ui, box);
        box.SelectAll();
        ui.Platform.TestClipboard.Text = "before";
        ui.Window.KeyDown('c', KeyModifiers.Control);
        ui.Window.KeyDown('x', KeyModifiers.Control);
        Assert.AreEqual("before", ui.Platform.TestClipboard.Text);
        Assert.AreEqual("secret", box.Text);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => box.InputPurpose = TextInputPurpose.Text);
        Assert.AreEqual(TextInputPurpose.Password, ui.Window.TextInput.Purpose);
    }

    [TestMethod]
    public void KeyboardFocusSelectsAll()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(Button("before", () => { }), field = TextField("abc")));
        ui.Window.Tab();
        ui.Window.Tab();
        Frames(ui);
        Assert.IsTrue(field.IsFocused);
        Assert.AreEqual((0, 3), field.Selection);
    }

    [TestMethod]
    public void ThePointerPlacesTheCaretAndDoubleAndTripleClicksSelect()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextArea("one two\nthree")));
        Point origin = Origin(field);
        Click(ui, origin.X + (Advance * 5) + 1, origin.Y + 5, 1);
        Assert.AreEqual(5, field.Selection.Caret);
        Click(ui, origin.X + (Advance * 5) + 1, origin.Y + 5, 2);
        Assert.AreEqual((4, 7), Ordered(field.Selection));
        Click(ui, origin.X + 1, origin.Y + 5, 3);
        Assert.AreEqual((0, 8), Ordered(field.Selection), "the paragraph and its line break");

        // Shift-click extends from the anchor.
        Click(ui, origin.X + 1, origin.Y + 5, 1);
        ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, new Point(origin.X + (Advance * 3) + 1, origin.Y + 19), PointerButton.Primary)
            { ClickCount = 1, Modifiers = KeyModifiers.Shift });
        ui.Window.Up(origin.X + (Advance * 3) + 1, origin.Y + 19);
        Assert.AreEqual((0, 11), field.Selection);
    }

    [TestMethod]
    public void ADragHeldBeyondATextBoxsEdgeScrollsItOnAndExtendsTheSelection()
    {
        TextEditorNode area = null!, field = null!;
        string lines = string.Join("\n", Enumerable.Range(0, 60).Select(i => "line " + i));
        using Harness ui = Open(() => Column(
            area = TextArea(lines).Height(100),
            field = TextField(new string('w', 200)).Width(120)));

        // Below the text area: its lines scroll on with the clock while the pointer stays still.
        Rect box = area.BoundsInWindow;
        Point origin = Origin(area);
        ui.Window.Down(origin.X + 1, origin.Y + 5);
        ui.Window.Move(origin.X + 1, box.Bottom + 40);
        Assert.IsTrue(area.IsEdgeScrolling);
        int before = area.Selection.Caret;
        for (int i = 0; i < 20; i++)
            ui.Window.Frame();
        Assert.IsGreaterThan(40, area.ScrollOffset.Y, "held beyond the edge, the text scrolls with the clock");
        Assert.IsGreaterThan(before, area.Selection.Caret, "and the selection extends to what comes into view");
        Assert.AreEqual(0, area.Selection.Anchor);

        // Back inside, it stops; released, nothing goes on.
        ui.Window.Move(origin.X + 1, origin.Y + 5);
        Frames(ui);
        Assert.IsFalse(area.IsEdgeScrolling);
        float offset = area.ScrollOffset.Y;
        ui.Window.Up(origin.X + 1, origin.Y + 5);
        Frames(ui);
        Assert.AreEqual(offset, area.ScrollOffset.Y);

        // A single-line field scrolls on across its line.
        box = field.BoundsInWindow;
        origin = Origin(field);
        ui.Window.Down(origin.X + 1, origin.Y + 5);
        ui.Window.Move(box.Right + 40, origin.Y + 5);
        Assert.IsTrue(field.IsEdgeScrolling);
        before = field.Selection.Caret;
        for (int i = 0; i < 20; i++)
            ui.Window.Frame();
        Assert.IsGreaterThan(40, field.ScrollOffset.X);
        Assert.IsGreaterThan(before, field.Selection.Caret);
        ui.Window.Up(box.Right + 40, origin.Y + 5);
        Frames(ui);
        Assert.IsFalse(field.IsEdgeScrolling);
    }

    // ---- Input methods ----

    [TestMethod]
    public void ACompositionFromTheWindowIsShownAndCommitted()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("")));
        Focus(ui, field);
        Assert.IsTrue(ui.Window.TextInput.IsActive);
        ui.Window.Events.OnCompositionStart();
        ui.Window.Events.OnCompositionUpdate("ni", 2, 0);
        ui.Window.Events.OnCompositionUpdate("ni hao", 6, 0);
        Frames(ui);
        Assert.AreEqual("ni hao", field.Text);
        Rect caret = ui.Window.TextInput.CaretBounds;
        Assert.AreEqual(Origin(field).X + (6 * Advance), caret.X, 0.01f, "the candidate window is anchored at the caret");
        ui.Window.Type("\u4F60\u597D");
        ui.Window.Events.OnCompositionEnd();
        Frames(ui);
        Assert.AreEqual("\u4F60\u597D", field.Text);
    }

    [TestMethod]
    public void TheBindingReadingBackACommitKeepsTheCompositionThatFollowedIt()
    {
        var draft = new Signal<string>("");
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField(() => draft.Value, v => draft.Value = v)));
        Focus(ui, field);

        // The input method commits and composes on before a frame: the binding reads the commit back while it composes.
        ui.Window.Type("a");
        ui.Window.Events.OnCompositionStart();
        ui.Window.Events.OnCompositionUpdate("k", 1, 0);
        Frames(ui);
        Assert.AreEqual("a", draft.Value);
        Assert.AreEqual("ak", field.Text, "the value the field pushed is not an application change");
        Assert.IsTrue(field.IsComposing);

        ui.Window.Type("か");
        ui.Window.Events.OnCompositionEnd();
        Frames(ui);
        Assert.AreEqual("aか", draft.Value);
        Assert.AreEqual("aか", field.Text);
    }

    [TestMethod]
    public void TheBindingReadingBackACommitKeepsACompositionOverASelection()
    {
        var draft = new Signal<string>("");
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField(() => draft.Value, v => draft.Value = v)));
        Focus(ui, field);

        // The binding reads back "abc" while a composition replaces the "b" selected after it.
        ui.Window.Type("abc");
        field.Editor.Select(1, 2);
        ui.Window.Events.OnCompositionStart();
        ui.Window.Events.OnCompositionUpdate("k", 1, 0);
        Frames(ui);
        Assert.AreEqual("abc", draft.Value);
        Assert.AreEqual("akc", field.Text);
        Assert.IsTrue(field.IsComposing);
    }

    [TestMethod]
    public void TheBindingIsWrittenWhenTheDocumentChangesAndNotByACompositionThatEntersNothing()
    {
        var draft = new Signal<string>("ab");
        var written = new List<string>();
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField(() => draft.Value, v =>
        {
            written.Add(v);
            draft.Value = v;
        })));
        Focus(ui, field);

        void Compose(string text)
        {
            ui.Window.Events.OnCompositionStart();
            ui.Window.Events.OnCompositionUpdate("n", 1, 0);
            ui.Window.Events.OnCompositionUpdate(text, text.Length, 0);
        }

        foreach (string text in new[] { "ni", "" })
        {
            Compose(text);
            ui.Window.Events.OnCompositionEnd();
            Frames(ui);
        }

        Compose("");
        ui.Window.Type("");
        ui.Window.Events.OnCompositionEnd();
        Assert.IsEmpty(written);

        // Code edits the document meanwhile: the value is the document's, and reading it back keeps the composition.
        Compose("ni");
        field.Document.Insert(0, "x");
        Frames(ui);
        Assert.AreEqual(("xab", "xabni"), (draft.Value, field.Text));
        ui.Window.Events.OnCompositionEnd();
        Frames(ui);
        Assert.AreEqual("xab", field.Text);
        CollectionAssert.AreEqual(new[] { "xab" }, written);
    }

    [TestMethod]
    public void TheInputMethodSeesTheTextAroundTheCaretAsEachEditLeavesIt()
    {
        TextEditorNode area = null!, password = null!;
        using Harness ui = Open(() => Column(area = TextArea("Hello world\nsecond"), password = PasswordBox("secret")));
        Focus(ui, area);
        area.Select(5, 5);
        Frames(ui);
        TextInputContent content = ui.Window.TextInput.Content;
        Assert.IsTrue(content.IsAvailable);
        Assert.AreEqual((18, 5, 5, -1), (content.Length, content.Anchor, content.Caret, content.CompositionStart));
        Assert.AreEqual("Hello", ui.Window.Events.ReadText(0, 5));
        Assert.AreEqual(" world\nsec", ui.Window.Events.ReadText(5, 10), "a line break is one \\n");
        Assert.AreEqual("second", ui.Window.Events.ReadText(12, 100), "a range past the end is clamped");

        // The state is reported before the callback returns, without a frame: the input method asks again at once.
        int version = content.Version;
        ui.Window.Type(",");
        content = ui.Window.TextInput.Content;
        Assert.AreEqual((19, 6, 6), (content.Length, content.Anchor, content.Caret));
        Assert.AreNotEqual(version, content.Version);
        ui.Window.Events.OnCompositionStart();
        ui.Window.Events.OnCompositionUpdate("ka", 2, 0);
        content = ui.Window.TextInput.Content;
        Assert.AreEqual((6, 2, 8), (content.CompositionStart, content.CompositionLength, content.Caret), "the composition is part of the text");
        Assert.AreEqual("Hello,ka", ui.Window.Events.ReadText(0, 8));
        ui.Window.Events.OnCompositionEnd();
        Assert.AreEqual(-1, ui.Window.TextInput.Content.CompositionStart);

        Focus(ui, password);
        Assert.IsFalse(ui.Window.TextInput.Content.IsAvailable, "a password keeps its text to itself");
        Assert.AreEqual("", ui.Window.Events.ReadText(0, 6));
    }

    [TestMethod]
    public void TheInputMethodFindsWhereARangeIsShownAndWhichCharacterIsUnderAPoint()
    {
        TextEditorNode area = null!, password = null!;
        using Harness ui = Open(() => Column(area = TextArea("Hello world\nsecond"), password = PasswordBox("secret")));
        Focus(ui, area);
        Point origin = Origin(area);
        Rect world = ui.Window.Events.ReadTextBounds(6, 5);
        Assert.AreEqual((origin.X + (6 * Advance), 5 * Advance), (world.X, world.Width), "in window coordinates");
        Rect across = ui.Window.Events.ReadTextBounds(9, 6);
        Assert.AreEqual((origin.X + (9 * Advance), world.Y), (across.X, across.Y), "a range over a line break: its first line");
        Rect caret = ui.Window.Events.ReadTextBounds(14, 0);
        Assert.AreEqual(origin.X + (2 * Advance), caret.X, "an empty range is the caret there");
        Assert.IsGreaterThanOrEqualTo(world.Bottom, caret.Y, "on the second line");

        Assert.AreEqual(3, ui.Window.Events.HitTestText(new Point(origin.X + (3 * Advance) + 5, origin.Y + 5)), "the character, not the nearest caret position");
        Assert.AreEqual(13, ui.Window.Events.HitTestText(new Point(caret.X - 1, caret.Y + 5)));
        Assert.AreEqual(-1, ui.Window.Events.HitTestText(new Point(origin.X + (30 * Advance), origin.Y + 5)), "past the line's end");

        Focus(ui, password);
        Assert.AreEqual(ui.Window.TextInput.CaretBounds, ui.Window.Events.ReadTextBounds(0, 3), "a password shows only its caret");
        Assert.AreEqual(-1, ui.Window.Events.HitTestText(new Point(Origin(password).X + 1, Origin(password).Y + 5)));
    }

    [TestMethod]
    public void TheInputMethodFollowsTheCaretAndTextWhenAnAncestorMovesAndScales()
    {
        var shift = new Signal<float>(0);
        var scale = new Signal<float>(1);
        TextEditorNode area = null!;
        using Harness ui = Open(() => Column(area = TextArea("Hello world"))
            .TransformOrigin(0, 0).Scale(() => scale.Value).Translate(() => new Point(shift.Value, 0)));
        Focus(ui, area);
        area.Select(4, 4);
        Frames(ui);
        Rect caret = ui.Window.TextInput.CaretBounds;
        Rect letter = ui.Window.Events.ReadTextBounds(4, 1);

        // Only the transform changes. The next frame must tell the platform where the caret is.
        shift.Value = 25;
        CheckBounds(1, 25);
        scale.Value = 2;
        CheckBounds(2, 25);
        scale.Value = 1;
        shift.Value = 0;
        CheckBounds(1, 0);

        void CheckBounds(float factor, float dx)
        {
            Assert.IsTrue(ui.Window.Frame());
            Assert.AreEqual(caret.Scale(factor).Offset(dx, 0), ui.Window.TextInput.CaretBounds);
            Rect bounds = ui.Window.Events.ReadTextBounds(4, 1);
            Assert.AreEqual(letter.Scale(factor).Offset(dx, 0), bounds);
            var centre = new Point(bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));
            Assert.AreEqual(4, ui.Window.Events.HitTestText(centre));
        }
    }

    [TestMethod]
    public void ARangeOverSeveralLinesIsShownLineByLine()
    {
        TextEditorNode area = null!, wrapped = null!;
        using Harness ui = Open(() => Column(area = TextArea("Hello world\nsecond"), wrapped = TextArea("Hello world").Width(70)));
        Focus(ui, area);
        var target = (Fuju.Input.ITextInputTarget)area;
        Span<Rect> lines = stackalloc Rect[4];
        Assert.AreEqual(2, target.TextBounds(6, 9, lines), "world and its line break, then sec");
        Assert.AreEqual(target.TextBounds(6, 9), lines[0], "the first is the first line's part");
        Assert.AreEqual((lines[0].X - (6 * Advance), 3 * Advance), (lines[1].X, lines[1].Width), "the second line's part, from its start");
        Assert.IsGreaterThanOrEqualTo(lines[0].Bottom, lines[1].Y);
        Assert.AreEqual(1, target.TextBounds(6, 9, lines[..1]), "no more than fit");
        Assert.AreEqual(1, target.TextBounds(14, 0, lines), "an empty range is its caret");
        Assert.AreEqual(target.TextBounds(14, 0), lines[0]);

        // A paragraph's wrapped lines are lines too.
        Focus(ui, wrapped);
        Assert.AreEqual(2, ((Fuju.Input.ITextInputTarget)wrapped).TextBounds(0, 11, lines));
        Assert.IsGreaterThanOrEqualTo(lines[0].Bottom, lines[1].Y);
    }

    [TestMethod]
    public void AReplacementFromTheInputMethodIsOneUndoStepAndTheSelectionMovesWithTheText()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("")));
        Focus(ui, field);
        ui.Window.Type("teh cat");
        field.Select(4, 4);

        // An autocorrection before the caret: the caret stays where it was in the text.
        ui.Window.Events.OnTextReplace(0, 3, "the");
        Assert.AreEqual(("the cat", (4, 4)), (field.Text, field.Selection));
        ui.Window.Events.OnTextReplace(0, 3, "a");
        Assert.AreEqual(("a cat", (2, 2)), (field.Text, field.Selection));
        Assert.AreEqual(2, ui.Window.TextInput.Content.Caret);

        // A suggestion for the word the caret is in: the caret goes after it. Line breaks become spaces in a field.
        ui.Window.Events.OnTextReplace(2, 3, "dog\nfood");
        Assert.AreEqual(("a dog food", (10, 10)), (field.Text, field.Selection));

        // A replacement while composing keeps the composition as it stands, committed.
        ui.Window.Events.OnCompositionStart();
        ui.Window.Events.OnCompositionUpdate("s", 1, 0);
        ui.Window.Events.OnTextReplace(0, 1, "A");
        Assert.AreEqual(("A dog foods", (11, 11)), (field.Text, field.Selection));
        Assert.IsFalse(field.Editor.IsComposing);
        ui.Window.Events.OnCompositionEnd();

        ui.Window.Events.OnTextSelect(5, 2);
        Assert.AreEqual((5, 2), (field.Editor.Anchor, field.Editor.Caret));
        ui.Window.KeyDown('z', KeyModifiers.Control);
        ui.Window.KeyDown('z', KeyModifiers.Control);
        Assert.AreEqual("a dog food", field.Text, "each replacement is one undo step");
        ui.Window.KeyDown('z', KeyModifiers.Control);
        Assert.AreEqual("a cat", field.Text);
    }

    [TestMethod]
    public void TheInputMethodsClausesAreUnderlinedEachWithAGap()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("")));
        Focus(ui, field);
        ui.Window.Events.OnCompositionStart();
        // Three clauses, the middle one the target; the selection (a caret at the end) would have given no thick line.
        ui.Window.Events.OnCompositionUpdate("漢字変換中", 5, 0,
            [new CompositionClause(0, 2, false), new CompositionClause(2, 2, true), new CompositionClause(4, 1, false)]);
        Frames(ui);
        Quad[] bars = ui.Scene.Quads.ToArray().Where(q => q.Bounds.Height is 1 or 2 && q.Bounds.Width > 2).OrderBy(q => q.Bounds.X).ToArray();
        CollectionAssert.AreEqual(new float[] { 1, 2, 1 }, bars.Select(q => q.Bounds.Height).ToArray());
        Assert.IsGreaterThan(bars[0].Bounds.Right, bars[1].Bounds.X, "a gap between clauses");
        Assert.AreEqual(3, field.Editor.CompositionClauses.Length);
        ui.Window.Events.OnCompositionUpdate("漢", 1, 0);
        Assert.AreEqual(0, field.Editor.CompositionClauses.Length, "an update without clauses drops them");
    }

    // ---- Caret and retained paint ----

    [TestMethod]
    public void TheCaretFollowsTheSystemsBlinkTimeAndStaysOnWhenBlinkingIsOff()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("some text")));
        ui.Platform.Appearance = new Platform.SystemAppearance(IsDark: false) { CaretBlinkMilliseconds = 0 };
        Focus(ui, field);
        for (int i = 0; i < 20; i++)
        {
            ui.Window.Wait(TimeSpan.FromMilliseconds(100));
            Assert.IsTrue(field.CaretVisible, "a steady caret");
        }

        Assert.IsFalse(field.IsCaretBlinkSleeping, "a steady caret asks for no frames");
        ui.Platform.Appearance = new Platform.SystemAppearance(IsDark: false) { CaretBlinkMilliseconds = 200 };
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowLeft)); // Shows it solid and restarts the blink.
        int toggles = 0;
        bool last = field.CaretVisible;
        for (int i = 0; i < 20; i++) // 2 s: ten halves of 200 ms.
        {
            ui.Window.Wait(TimeSpan.FromMilliseconds(100));
            if (field.CaretVisible != last)
                toggles++;
            last = field.CaretVisible;
        }

        Assert.IsTrue(toggles is >= 9 and <= 10, "blinks every 200 ms: " + toggles);
    }

    [TestMethod]
    public void ABlinkingCaretAsksForAFrameOnlyWhenItChanges()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("some text")));
        Focus(ui, field);
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        Assert.IsTrue(field.IsCaretBlinkSleeping, "between toggles the blink sleeps");
        Assert.IsFalse(ui.Window.FramePending);
        Assert.IsFalse(ui.Host.Clock.IsRunning, "and nothing animates");
        Assert.IsNotNull(ui.Window.DelayedFrameAt, "it has asked for a frame at its next toggle");

        // Ten toggles in 5 s: one frame each, and the caret's alone paints.
        int frames = ui.Host.RenderedFrames, caretPaints = field.CaretLayer.PaintCount;
        bool on = field.CaretVisible;
        int toggles = 0;
        for (int i = 0; i < 50; i++)
        {
            ui.Window.Wait(TimeSpan.FromMilliseconds(100));
            if (field.CaretVisible != on)
            {
                on = field.CaretVisible;
                toggles++;
            }
        }

        Assert.IsTrue(toggles is >= 9 and <= 10, "500 ms on, 500 off (no system setting): " + toggles);
        Assert.IsTrue(ui.Host.RenderedFrames - frames is >= 9 and <= 11, "a frame per toggle: " + (ui.Host.RenderedFrames - frames));
        Assert.AreEqual(ui.Host.RenderedFrames - frames, field.CaretLayer.PaintCount - caretPaints);

        // A keystroke shows it solid and starts a new period from the next frame.
        ui.Window.Type("x");
        Frames(ui);
        Assert.IsTrue(field.CaretVisible);
        ui.Window.Wait(TimeSpan.FromMilliseconds(450));
        Assert.IsTrue(field.CaretVisible, "solid for 500 ms after the keystroke");
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        Assert.IsFalse(field.CaretVisible);
    }

    [TestMethod]
    public void TheCaretStopsAskingForFramesWhenItIsNotShown()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("x"), Button("other", () => { })));
        Focus(ui, field);
        Assert.IsTrue(ui.Host.Clock.IsRunning || field.IsCaretBlinkSleeping);
        ui.Window.SetFocused(false);
        Frames(ui);
        Assert.IsFalse(ui.Host.Clock.IsRunning || field.IsCaretBlinkSleeping, "an inactive window's caret does not blink");
        Assert.AreEqual(0, ui.Host.Delays.SleeperCount);
        ui.Window.SetFocused(true);
        Frames(ui);
        Assert.IsTrue(field.IsCaretBlinkSleeping);
        field.SelectAll();
        Frames(ui);
        Assert.IsFalse(ui.Host.Clock.IsRunning || field.IsCaretBlinkSleeping, "no caret over a selection");
        Assert.AreEqual(0, ui.Host.Delays.SleeperCount);
    }

    [TestMethod]
    public void TypingRepaintsOnlyTheChunkItChanged()
    {
        TextEditorNode area = null!;
        string text = string.Join('\n', Enumerable.Range(0, 200).Select(i => "line " + i));
        using Harness ui = Open(() => Column(area = TextArea(text).Height(200)));
        Focus(ui, area);
        area.Select(3, 3);
        Frames(ui);
        Assert.AreEqual(1, area.Chunks.Count, "only the chunks in view are nodes");
        Assert.AreEqual(0, area.Chunks[0].Index);

        // At a chunk boundary typing in the lower chunk leaves the upper one replayed.
        int at = area.Editor.Document.ParagraphStart(TextEditorNode.ChunkSize + 2);
        area.Select(at, at);
        Frames(ui);
        Assert.AreEqual(2, area.Chunks.Count);
        int upper = area.Chunks[0].PaintCount, lower = area.Chunks[1].PaintCount;
        ui.Window.Type("x");
        Frames(ui);
        Assert.AreEqual(upper, area.Chunks[0].PaintCount, "a chunk the edit did not touch is not painted again");
        Assert.AreEqual(lower + 1, area.Chunks[1].PaintCount);
    }

    [TestMethod]
    public void TheClearButtonShowsWhileFocusedWithTextAndClears()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("abc").Width(200), Button("other", () => { })));
        Assert.IsFalse(field.Button!.IsVisible);
        Focus(ui, field);
        Assert.IsTrue(field.Button.IsVisible);
        Assert.IsGreaterThan(0f, field.Button.Position.X);
        Assert.IsLessThanOrEqualTo(field.Size.Width, field.Button.Position.X + field.Button.Size.Width);
        ui.Window.Click(field.Button);
        Frames(ui);
        Assert.AreEqual("", field.Text);
        Assert.IsTrue(field.IsFocused, "the field keeps the focus");
        Assert.IsFalse(field.Button.IsVisible, "no button without text");
    }

    [TestMethod]
    public void EndButtonsSitAtTheEndAfterTheClearButtonAndAreClickedWithoutTakingFocus()
    {
        int searches = 0;
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(
            field = TextField("abc")
                .EndButton(Glyphs.Clear, "Search", () => searches++)
                .EndButton(Glyphs.Reveal, "Options", () => { })
                .Width(200)));
        Node search = field.EndButtonAt(0), options = field.EndButtonAt(1);
        Assert.IsTrue(search.IsVisible && options.IsVisible, "always shown");
        Assert.IsGreaterThan(search.Position.X + search.Size.Width, options.Position.X, "the last added is outermost");
        Assert.IsLessThanOrEqualTo(field.Size.Width, options.Position.X + options.Size.Width);
        Assert.IsGreaterThan(0f, search.Position.X);

        Focus(ui, field);
        Assert.IsLessThanOrEqualTo(search.Position.X, field.Button!.Position.X + field.Button.Size.Width, "the clear button comes before them");
        ui.Window.Click(search);
        Frames(ui);
        Assert.AreEqual(1, searches);
        Assert.IsTrue(field.IsFocused, "the field keeps the focus");
        Assert.AreEqual("abc", field.Text);
        bool named = false;
        foreach (Fuju.Accessibility.AccessibleElement e in ui.Host.ReadAccessibility()!.DescendantsAndSelf())
            named |= e.Name == "Search" && e.Node == search;
        Assert.IsTrue(named, "the button is named for assistive technologies");
    }

    [TestMethod]
    public void TheRevealButtonShowsThePasswordWhileHeld()
    {
        TextEditorNode box = null!;
        using Harness ui = Open(() => Column(box = PasswordBox("pw").Width(200)));
        Focus(ui, box);
        Point button = UITest.CenterOf(box.Button!);
        ui.Window.Move(button.X, button.Y);
        ui.Window.Down(button.X, button.Y);
        Frames(ui);
        Assert.IsTrue(box.Editor.RevealsPassword);
        Assert.AreEqual("pw", box.Editor.Display.ParagraphText(0).ToString());
        ui.Window.Up(button.X, button.Y);
        Frames(ui);
        Assert.IsFalse(box.Editor.RevealsPassword);
        Assert.AreEqual("●●", box.Editor.Display.ParagraphText(0).ToString());
    }

    [TestMethod]
    public void TheCaretScrollsASingleLineFieldSideways()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("").Width(100)).AlignItems(Align.Start));
        Focus(ui, field);
        ui.Window.Type(new string('a', 40));
        Frames(ui);
        Assert.IsGreaterThan(0, field.ScrollOffset.X);
        ui.Window.KeyDown(NamedKey.Home);
        Frames(ui);
        Assert.AreEqual(0, field.ScrollOffset.X);
    }

    // ---- Rich text, links and selectable text ----

    [TestMethod]
    public void ALinkIsClickableFocusableAndShowsTheHand()
    {
        int clicks = 0;
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text(Span("Go "), Hyperlink("here", () => clicks++))).AlignItems(Align.Start));
        HyperlinkNode link = ui.One<HyperlinkNode>();
        Assert.AreEqual(3 * Advance, link.Position.X);
        Assert.AreEqual(4 * Advance, link.Size.Width);
        Point center = UITest.CenterOf(link);
        ui.Window.Move(center.X, center.Y);
        ui.Settle();
        Assert.AreEqual(CursorShape.PointingHand, ui.Window.Cursor);
        Color hover = ui.Host.Theme.Get(FluentColors.AccentTextFillColorSecondary);
        Assert.AreEqual(hover, ui.Scene.MonoSprites[^1].Color, "the hover colour");
        ui.Window.Click(link);
        Assert.AreEqual(1, clicks);
        ui.Window.Tab();
        Assert.IsTrue(link.IsFocused);
        ui.Window.Press(Key.Enter);
        Assert.AreEqual(2, clicks);
    }

    [TestMethod]
    public void AWrappedLinkIsHitOnlyOnItsText()
    {
        int clicks = 0;
        using Harness ui = Open(() => Column(Text(Span("aaaa "), Hyperlink("bbb ccc", () => clicks++)).Wrap().Width(8 * Advance)).AlignItems(Align.Start));
        HyperlinkNode link = ui.One<HyperlinkNode>();
        Assert.AreEqual(2, link.Rects.Length);

        // Below the first line's link text, left of the second line's: inside the bounds, not on the link.
        ui.Window.Click(UITest.CenterOf(ui.One<TextNode>()).X - 20, 7);
        Assert.AreEqual(0, clicks);
    }

    private static (int, int) Ordered((int Anchor, int Caret) s) => (Math.Min(s.Anchor, s.Caret), Math.Max(s.Anchor, s.Caret));

    private static void Click(Harness ui, float x, float y, int count)
    {
        ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, new Point(x, y), PointerButton.Primary) { ClickCount = count });
        ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, new Point(x, y), PointerButton.Primary) { ClickCount = count });
        Frames(ui);
    }

    /// <summary>Where a node's text starts in window coordinates.</summary>
    private static Point Origin(Node node)
    {
        Edges padding = node.ResolvedPadding;
        return node.PointToWindow(new Point(padding.Left, padding.Top));
    }

    [TestMethod]
    public void ALinksNodeTakesModifiersOfItsOwnWhileItIsInTheText()
    {
        var tip = new Signal<bool>(true);
        int copied = 0;
        TextNode text = null!;
        HyperlinkSpan link = null!;
        using Harness ui = Open(() => text = Text(Span("see "), link = Hyperlink("the guide", () => { })
            .ItemContainer(node => node.TestId("guide").Enabled(() => tip.Value).ContextMenu(MenuFlyoutItem("Copy link", () => copied++)))));
        HyperlinkNode node = ui.One<HyperlinkNode>();
        Assert.IsTrue(node.IsEnabled);
        Point at = node.BoundsInWindow is var b ? new Point(b.X + 3, b.Y + (b.Height / 2)) : default;
        ui.Window.Down(at, PointerButton.Secondary);
        ui.Window.Up(at, PointerButton.Secondary);
        ui.Settle();
        Assert.IsTrue(MenuBehaviour.Of(node)!.IsOpen);
        MenuBehaviour.Of(node)!.Close();
        tip.Value = false;
        ui.Settle();
        Assert.IsFalse(node.IsEnabled);

        Assert.AreEqual(1, tip.SubscriptionCount);
        text.Content = "gone";
        ui.Settle();
        Assert.AreEqual(0, tip.SubscriptionCount, "what follows state goes with the link");
    }
}
