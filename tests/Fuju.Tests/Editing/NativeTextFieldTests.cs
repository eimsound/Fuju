using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>
/// Native text fields (<see cref="IPlatformNativeTextFields"/>, <see cref="IPlatformNativeTextField"/>,
/// <see cref="INativeTextFieldClient"/>): platform controls inside <see cref="TextEditorNode"/>, two-way
/// synchronisation without echoes, password reveal, focus, key routing, composition, no caret blinking, and popups.
/// </summary>
[TestClass]
public sealed class NativeTextFieldTests
{
    private static TestOptions NativeOptions => new()
    {
        PaintsIntoSink = true,
        NativeTextFields = true,
        ImageDecoder = new FakeImageDecoder(),
    };

    [TestMethod]
    public void ChangingThePurposeUpdatesTheNativeFieldInPlace()
    {
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () => Column(field = TextField("abc").InputPurpose(TextInputPurpose.Url)));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        Assert.AreEqual(TextInputPurpose.Url, native.State.Purpose);
        native.Focus();
        native.Select(1, 2);
        field.InputPurpose = TextInputPurpose.Search;
        ui.Settle();
        Assert.AreEqual(TextInputPurpose.Search, native.State.Purpose);
        Assert.AreEqual((1, 2), field.Selection);
    }

    [TestMethod]
    public void TheNativeFieldTakesTheFieldsAlignment()
    {
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () => Column(field = TextField("12").TextAlign(TextAlignment.Center)));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        Assert.AreEqual(TextAlignment.Center, native.State.Alignment);
        field.TextAlignment = TextAlignment.End;
        ui.Settle();
        Assert.AreEqual(TextAlignment.End, native.State.Alignment);
    }

    [TestMethod]
    public void UserTypingUpdatesDocumentAndBindingWithoutEchoingBack()
    {
        var draft = new Signal<string>("hi");
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField(() => draft.Value, v => draft.Value = v).Width(200)));

        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        Assert.AreEqual("hi", native.Text);
        Assert.AreEqual(1, native.SetTextCount);
        int initialSetSelection = native.SetSelectionCount;

        native.Focus();
        ui.Settle();
        Assert.IsFalse(ui.Window.TextInput.IsActive, "native fields must keep platform hidden IME inactive");

        int setTextBeforeType = native.SetTextCount;
        native.Select(2, 2);
        native.Type(" there");
        ui.Settle();

        Assert.AreEqual("hi there", draft.Value);
        Assert.AreEqual("hi there", field.Text);
        Assert.AreEqual(setTextBeforeType, native.SetTextCount, "user edits must not echo SetText back");
        Assert.AreEqual(initialSetSelection, native.SetSelectionCount, "user selection changes must not echo SetSelection back");
    }

    [TestMethod]
    public void ProgrammaticChangesBindingRewritesAndLengthLimitSyncToNativeField()
    {
        var digits = new Signal<string>("12");
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField(
                () => digits.Value,
                v => digits.Value = new string(v.Where(char.IsDigit).ToArray()))
                .MaxLength(4)
                .Width(200)));

        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        ui.Settle();

        // Programmatic update pushes to native field.
        digits.Value = "987";
        ui.Settle();
        Assert.AreEqual("987", native.Text);

        // Setter rejecting/rewriting user input pushes corrected value back.
        native.Type("ab");
        Assert.IsFalse(native.LastReportApplied, "nothing of it is left");
        ui.Settle();
        Assert.AreEqual("987", digits.Value);
        Assert.AreEqual("987", native.Text);

        // LengthLimit clamping pushes truncated text back.
        native.Type("654");
        Assert.IsTrue(native.LastReportApplied, "some of it is in the text");
        ui.Settle();
        Assert.AreEqual("9876", field.Text);
        Assert.AreEqual("9876", native.Text);
        native.Type("3");
        Assert.IsFalse(native.LastReportApplied, "the field is full");
        native.ReplaceText(0, 1, "9");
        Assert.IsTrue(native.LastReportApplied, "the text holds what was reported");

        // Clear button clears both document and native field.
        ui.Window.Click(UITest.CenterOf(field.Button!));
        ui.Settle();
        Assert.AreEqual("", field.Text);
        Assert.AreEqual("", native.Text);
    }

    [TestMethod]
    public void AnInputTransformationsRewriteIsPushedToTheNativeField()
    {
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField("ab").InputTransformation(static edit => edit.Replace(0, edit.Text.Length, edit.Text.ToUpperInvariant())).Width(200)));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        native.Select(2, 2);
        native.Type("c");
        ui.Settle();
        Assert.AreEqual("ABC", field.Text);
        Assert.AreEqual("ABC", native.Text, "a rewrite of the same length is pushed back too");
    }

    [TestMethod]
    public void FocusSynchronizesBidirectionallyWithoutEchoing()
    {
        TextEditorNode first = null!;
        TextEditorNode second = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(
                first = TextField("one").Width(160),
                second = TextField("two").Width(160)));

        TestNativeTextField n1 = ui.Window.NativeTextFields[0];
        TestNativeTextField n2 = ui.Window.NativeTextFields[1];

        int setFocusBefore = n1.SetFocusedCount;
        n1.Focus();
        ui.Settle();
        Assert.IsTrue(first.IsFocused);
        Assert.AreEqual(setFocusBefore, n1.SetFocusedCount, "Focus() from native control must not echo SetFocused");

        // Fuju moving focus updates both native fields.
        second.Focus();
        ui.Settle();
        Assert.IsFalse(n1.IsFocused);
        Assert.IsTrue(n2.IsFocused);
        Assert.IsFalse(first.IsFocused);
        Assert.IsTrue(second.IsFocused);

        // Blurring from native side clears Fuju focus without echoing.
        int setFocus2Before = n2.SetFocusedCount;
        n2.Blur();
        ui.Settle();
        Assert.IsFalse(second.IsFocused);
        Assert.AreEqual(setFocus2Before, n2.SetFocusedCount);
    }

    [TestMethod]
    public void ACaretKeyGoesToTheNativeFieldNotToAScrollerAroundIt()
    {
        TextEditorNode area = null!;
        ScrollViewNode page = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            page = ScrollView(Column(area = TextArea(string.Join("\n", Enumerable.Range(0, 40).Select(i => "line " + i))))));

        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        ui.Settle();
        float before = page.ScrollOffset.Y;

        Assert.IsFalse(ui.Window.KeyDown(Key.ArrowDown), "the native control moves its caret");
        Assert.IsFalse(ui.Window.KeyDown(Key.PageDown));
        ui.Settle();
        Assert.AreEqual(before, page.ScrollOffset.Y, "the page does not scroll");
        Assert.IsTrue(ui.Window.KeyDown(Key.Tab), "Tab still moves the focus");
    }

    [TestMethod]
    public void ABlurThatComesWithTheWindowLosingFocusKeepsTheFieldFocused()
    {
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () => Column(field = TextField("one").Width(160)));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        ui.Settle();

        ui.Window.SetFocused(false);
        native.Blur();
        ui.Settle();
        Assert.IsTrue(field.IsFocused, "deactivating the window does not take the field's focus");

        ui.Window.SetFocused(true);
        ui.Settle();
        Assert.IsTrue(field.IsFocused);
        Assert.IsTrue(native.IsFocused, "the native control has the keyboard focus again");
    }

    [TestMethod]
    public void AnApplicationChangeDuringACompositionEndsIt()
    {
        var draft = new Signal<string>("ab");
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField(() => draft.Value, v => draft.Value = v).Width(200), Button("Next", () => { })));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        native.Select(2, 2);
        ui.Settle();

        // The application sets the text while the input method composes; the platform drops what it composed and reports
        // no end.
        native.CompositionStart();
        native.CompositionUpdate("k");
        draft.Value = "xyz";
        ui.Settle();
        Assert.AreEqual("xyz", native.Text);

        native.ReplaceText(3, 0, "!");
        ui.Settle();
        Assert.AreEqual("xyz!", draft.Value, "later edits reach the binding");
        native.Select(0, 1);
        Assert.AreEqual(0, field.Editor.Anchor, "selection reports are read again");
        Assert.AreEqual(1, field.Editor.Caret);
        Assert.IsTrue(ui.Window.KeyDown(Key.Tab), "Tab moves the focus again");
    }

    [TestMethod]
    public void AnEditReportedWhileTheBindingHasAValuePendingIsAppliedToThatValue()
    {
        var draft = new Signal<string>("hello");
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField(() => draft.Value, v => draft.Value = v).Width(200)));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        native.Select(5, 5);
        ui.Settle();

        // The application clears the field, and the user types before a frame has brought the value to it.
        draft.Value = "";
        native.Type("x");
        Assert.IsTrue(native.LastReportApplied);
        Assert.AreEqual("x", field.Text);
        Assert.AreEqual("x", native.Text, "the field is given the text its edit made of the new value");
        Assert.AreEqual(1, native.Caret);
        ui.Settle();
        Assert.AreEqual("x", draft.Value);
        Assert.AreEqual("x", field.Text);
        Assert.AreEqual("x", native.Text);
    }

    [TestMethod]
    public void TheCaretAfterAnEditAppliedToAPendingValueIsAfterWhatWasTyped()
    {
        var draft = new Signal<string>("hello");
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField(() => draft.Value, v => draft.Value = v).Width(200)));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        native.Select(2, 2);
        ui.Settle();

        // The application sets a longer text, and the user types two letters inside it before a frame has brought it.
        draft.Value = "Programmatic 42";
        native.Type("x");
        Assert.AreEqual("Prxogrammatic 42", native.Text);
        Assert.AreEqual(3, native.Caret, "the caret is after the letter, not at the end of the text");
        native.Type("y");
        Assert.AreEqual("Prxyogrammatic 42", native.Text);
        Assert.AreEqual(4, native.Caret);
        ui.Settle();
        Assert.AreEqual("Prxyogrammatic 42", draft.Value);
        Assert.AreEqual("Prxyogrammatic 42", field.Text);
    }

    [TestMethod]
    public void AnEditOutsideTheTextAPlatformFlushedBeforeReportingIsAppliedAndGivenToTheField()
    {
        var draft = new Signal<string>("hello");
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField(() => draft.Value, v => draft.Value = v).Width(200)));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        native.Select(5, 5);
        ui.Settle();

        // A field across a connection: the user typed at the end of "hello", and the platform runs the pending clear
        // itself before it delivers the report, which the field made before it was given the cleared text.
        draft.Value = "";
        Reactive.Flush();
        Assert.AreEqual("", native.Text);
        field.NativeFieldClient!.OnTextReplaced(5, 0, "x");
        Assert.AreEqual("x", field.Text);
        Assert.AreEqual("x", native.Text);
        ui.Settle();
        Assert.AreEqual("x", draft.Value);
    }

    [TestMethod]
    public void AReportFromAFieldThePendingWorkRemovedIsIgnored()
    {
        var draft = new Signal<string>("hello");
        var editing = new Signal<bool>(true);
        using var ui = Harness.Open(NativeOptions, () =>
            Column(Show(() => editing.Value, () => TextField(() => draft.Value, v => draft.Value = v).Width(200))));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        native.Select(5, 5);
        ui.Settle();

        editing.Value = false;
        native.Type("x");
        Assert.IsTrue(native.IsDisposed);
        ui.Settle();
        Assert.AreEqual("hello", draft.Value);
    }

    [TestMethod]
    public void ACompositionReportedWhileTheBindingHasAValuePendingIsGivenUpWithIt()
    {
        var draft = new Signal<string>("hello");
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField(() => draft.Value, v => draft.Value = v).Width(200)));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        native.Select(5, 5);
        native.CompositionStart();
        native.CompositionUpdate("k");
        Assert.IsTrue(native.LastReportApplied);
        native.Select(0, 0);
        Assert.IsFalse(native.LastReportApplied, "no selection while it composes");
        ui.Settle();

        // The application clears the field while the input method composes, and the input method changes what it
        // composes before a frame: setting the text ended the composition, so the change is given up.
        draft.Value = "";
        native.CompositionUpdate("ka");
        Assert.IsFalse(native.LastReportApplied);
        Assert.AreEqual("", field.Text);
        Assert.AreEqual("", native.Text);
        Assert.IsFalse(field.IsComposing);
        native.Type("y");
        ui.Settle();
        Assert.AreEqual("y", draft.Value);
        Assert.AreEqual("y", native.Text);
    }

    [TestMethod]
    public void TakingTheFocusFromAComposingFieldCommitsWhatItComposed()
    {
        var draft = new Signal<string>("ab");
        TextEditorNode field = null!;
        TextEditorNode other = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField(() => draft.Value, v => draft.Value = v).Width(200), other = TextField("").Width(200)));
        TestNativeTextField native = ui.Window.NativeTextFields[0];
        native.Focus();
        native.Select(2, 2);
        ui.Settle();

        native.CompositionStart();
        native.CompositionUpdate("k");
        other.Focus();
        ui.Settle();
        Assert.IsFalse(native.IsFocused);
        Assert.AreEqual("abk", draft.Value, "what was composed is committed, without the platform reporting the end");

        native.Focus();
        native.Select(0, 1);
        Assert.AreEqual(0, field.Editor.Anchor, "selection reports are read again");
        Assert.AreEqual(1, field.Editor.Caret);
    }

    [TestMethod]
    public void AFieldThatCommitsOnLosingTheFocusCommitsWhatItComposedOnce()
    {
        var draft = new Signal<string>("ab");
        TextEditorNode field = null!;
        TextEditorNode other = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField(() => draft.Value, v => draft.Value = v).Width(200), other = TextField("").Width(200)));
        TestNativeTextField native = ui.Window.NativeTextFields[0];
        native.CommitsCompositionOnBlur = true;
        native.Focus();
        native.Select(2, 2);
        ui.Settle();

        native.CompositionStart();
        native.CompositionUpdate("k");
        other.Focus();
        ui.Settle();
        Assert.AreEqual("abk", draft.Value, "the commit reported inside SetFocused is committed once");
        Assert.AreEqual("abk", native.Text);

        Assert.IsTrue(field.Editor.Undo());
        ui.Settle();
        Assert.AreEqual("ab", field.Text, "the commit is one undo step");
        Assert.IsFalse(field.Editor.Undo());
    }

    [TestMethod]
    public void ALineBreakASingleLineFieldTurnsIntoASpaceInACompositionIsCorrectedWhenItEnds()
    {
        var draft = new Signal<string>("ab");
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField(() => draft.Value, v => draft.Value = v).Width(200)));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        native.Select(2, 2);
        ui.Settle();

        native.CompositionStart();
        native.CompositionUpdate("x\r\ny");
        native.CompositionUpdate("x\r\nyz");
        ui.Settle();
        Assert.AreEqual("abx yz", field.Text, "the field's whole composition is replaced, its longer line break and all");
        Assert.IsTrue(field.IsComposing);

        native.CompositionEnd();
        ui.Settle();
        Assert.AreEqual("abx yz", draft.Value);
        Assert.AreEqual("abx yz", native.Text, "the field gets the text with the space");
    }

    [TestMethod]
    public void ComposedTextReachesTheBindingAndUndoOnlyWhenCommitted()
    {
        var draft = new Signal<string>("ab");
        var changes = new List<string>();
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField(() => draft.Value, v => { changes.Add(v); draft.Value = v; }).Width(200)));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        native.Select(2, 2);
        ui.Settle();

        native.CompositionStart();
        native.CompositionUpdate("n");
        native.CompositionUpdate("ni");
        native.CompositionUpdate("nih");
        ui.Settle();
        Assert.AreEqual("abnih", field.Text, "the composition shows in the field");
        Assert.AreEqual("ab", draft.Value, "the binding does not see uncommitted text");
        Assert.IsEmpty(changes);

        native.CompositionUpdate("你好");
        native.CompositionEnd();
        ui.Settle();
        Assert.AreEqual("ab你好", draft.Value);
        CollectionAssert.AreEqual(new[] { "ab你好" }, changes, "one change, at commit");
        Assert.AreEqual("ab你好", native.Text);

        Assert.IsTrue(field.Editor.Undo());
        ui.Settle();
        Assert.AreEqual("ab", field.Text, "the committed composition is one undo step");
        Assert.AreEqual("ab", native.Text);
    }

    [TestMethod]
    public void AnEditElsewhereDuringACompositionReachesTheNativeFieldWhenItEnds()
    {
        var document = new TextDocument("0123");
        TextEditorNode area = null!;
        using var ui = Harness.Open(NativeOptions, () => Column(area = TextArea(document)));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        native.Select(2, 2);
        native.CompositionStart();
        native.CompositionUpdate("k");
        int setTexts = native.SetTextCount;

        document.Insert(0, "AB");
        document.Insert(document.Length, "C");
        ui.Settle();
        Assert.AreEqual(setTexts, native.SetTextCount, "setting the text would end what the field composes");
        native.CompositionUpdate("ka");
        Assert.AreEqual(("AB0123C", "AB01ka23C"), (document.Text, area.Text), "the field's positions follow the edit");

        native.CompositionEnd();
        ui.Settle();
        Assert.AreEqual(("AB01ka23C", "AB01ka23C", 6), (document.Text, native.Text, native.Caret));

        // An edit over the text the composition replaces ends it, and the field takes the document's text at once.
        native.Select(2, 4);
        native.CompositionStart();
        native.CompositionUpdate("k");
        document.Replace(0, 3, "");
        Assert.AreEqual(("1ka23C", "1ka23C", false), (document.Text, native.Text, area.IsComposing));
    }

    [TestMethod]
    public void ACommitTheBindingRewritesDuringAnotherCompositionReachesTheNativeFieldWhenItEnds()
    {
        var letters = new Signal<string>("ABCD");
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField(
                () => letters.Value,
                v => letters.Value = new string(v.Where(char.IsLetter).ToArray()).ToUpperInvariant())
                .Width(200)));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        native.Select(2, 2);
        ui.Settle();

        native.CompositionStart();
        native.CompositionUpdate("1e");
        int setTexts = native.SetTextCount;

        // A change after the composition commits "1e", which the binding rewrites to "E", and composes on in the field's
        // own text ("AB1eCFD").
        native.ReplaceText(5, 0, "F");
        ui.Settle();
        native.ReplaceText(5, 1, "FG");
        ui.Settle();
        Assert.AreEqual("ABECD", letters.Value);
        Assert.AreEqual("ABECFGD", field.Text, "the field's positions are read past the rewritten text, and the binding keeps the composition");
        Assert.AreEqual(setTexts, native.SetTextCount, "the composing field is left alone");

        native.CompositionEnd();
        ui.Settle();
        Assert.AreEqual("ABECFGD", letters.Value);
        Assert.AreEqual("ABECFGD", field.Text);
        Assert.AreEqual("ABECFGD", native.Text, "the correction reaches the field once it stops composing");
    }

    [TestMethod]
    public void APositionTheBindingsRewriteMovedLandsBetweenWholeCharacters()
    {
        var text = new Signal<string>("XZ");
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField(() => text.Value, v => text.Value = v.Replace("e", "\U0001F44D", StringComparison.Ordinal)).Width(200)));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        native.Select(1, 1);
        ui.Settle();

        // "ee" composed, then a change from inside it to past it: committing turns each "e" into a two-unit emoji, and the
        // field's position after the first "e" is read in the rewritten text.
        native.CompositionStart();
        native.CompositionUpdate("ee");
        native.ReplaceText(2, 2, "Q");
        ui.Settle();
        Assert.AreEqual("X\U0001F44DQ", field.Text, string.Join(" ", field.Text.Select(c => ((int)c).ToString("X4"))));
    }

    [TestMethod]
    public void TheNativeFieldGetsTheFeaturesAndLetterSpacingTheEditorInherits()
    {
        using var ui = Harness.Open(NativeOptions, () =>
            Column(TextField("12").Width(200)).FontFeatures(Fuju.Typography.FontFeatures.TabularFigures).LetterSpacing(0.1f));
        NativeTextFieldState state = ui.Window.NativeTextFields.Single().State;
        Assert.AreEqual(1, state.Features!.ValueOf("tnum"));
        Assert.AreEqual(0.1f * state.FontSize, state.LetterSpacing, 1e-4f, "in logical pixels");
    }

    [TestMethod]
    public void AnEditInAReadOnlyFieldIsRevertedInTheNativeField()
    {
        var draft = new Signal<string>("fixed");
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField(() => draft.Value, v => draft.Value = v).ReadOnly(true).Width(200)));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        Assert.IsTrue(native.State.IsReadOnly);

        native.Focus();
        native.Select(5, 5);
        native.Type("!");
        Assert.IsFalse(native.LastReportApplied);
        ui.Settle();
        Assert.AreEqual("fixed", field.Text);
        Assert.AreEqual("fixed", draft.Value);
        Assert.AreEqual("fixed", native.Text, "the native field gets its text back");
    }

    [TestMethod]
    public void AFieldMadeReadOnlyDuringACompositionGivesItUp()
    {
        var draft = new Signal<string>("ab");
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField(() => draft.Value, v => draft.Value = v).Width(200), Button("Next", () => { })));
        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        native.Focus();
        native.Select(2, 2);
        ui.Settle();

        // The field turns read-only while the input method composes; its next change is reverted, which ends the
        // composition in the field, and what it composed is given up.
        native.CompositionStart();
        native.CompositionUpdate("k");
        field.IsReadOnly = true;
        ui.Settle();
        int setTexts = native.SetTextCount;
        native.CompositionUpdate("kk");
        ui.Settle();
        Assert.IsFalse(field.Editor.IsComposing);
        Assert.AreEqual("ab", field.Text);
        Assert.AreEqual("ab", native.Text);
        Assert.AreEqual(setTexts + 1, native.SetTextCount, "the field is given the reverted text once");

        field.IsReadOnly = false;
        ui.Settle();
        native.ReplaceText(2, 0, "!");
        ui.Settle();
        Assert.AreEqual("ab!", draft.Value, "later edits reach the binding");
        Assert.IsTrue(ui.Window.KeyDown(Key.Tab), "Tab moves the focus again");
    }

    [TestMethod]
    public void PasswordFieldEditsThroughClientAndRevealTogglesPurpose()
    {
        var secret = new Signal<string>("");
        TextEditorNode password = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(password = PasswordBox(() => secret.Value, v => secret.Value = v).Width(200)));

        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        Assert.AreEqual(TextInputPurpose.Password, native.State.Purpose);

        native.Focus();
        native.Type("s3cr3t");
        ui.Settle();
        Assert.AreEqual("s3cr3t", secret.Value, "INativeTextFieldClient must accept password edits");

        Point reveal = UITest.CenterOf(password.Button!);
        ui.Window.Move(reveal);
        ui.Window.Down(reveal);
        ui.Settle();
        Assert.AreEqual(TextInputPurpose.Text, native.State.Purpose);

        ui.Window.Up(reveal);
        ui.Settle();
        Assert.AreEqual(TextInputPurpose.Password, native.State.Purpose);
    }

    [TestMethod]
    public void EmitsPlaceTextFieldWithoutGlyphsOrCaretAndSchedulesNoBlinkFrames()
    {
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField("hello").Width(160)));

        TestNativeTextField native = ui.Window.NativeTextFields.Single();
        string dump = ui.Window.RecordingSink!.Describe(field);
        StringAssert.Contains(dump, "PlaceTextField");
        Assert.IsFalse(dump.Contains("DrawGlyphs", StringComparison.Ordinal));

        // Focusing starts no caret blink timer.
        native.Focus();
        ui.Settle();
        Assert.IsNull(ui.Window.DelayedFrameAt, "native text fields must schedule no blink frames");
        Assert.AreEqual(0, field.CaretLayer.PaintCount);

        // Unmounting disposes the native control.
        ui.Window.Close();
        Assert.IsTrue(native.IsDisposed);
    }

    [TestMethod]
    public void EmptyFieldPaintsPlaceholderBeforePlaceTextField()
    {
        TextEditorNode field = null!;
        using var ui = Harness.Open(NativeOptions, () =>
            Column(field = TextField("").Placeholder("Type here").Width(160)));

        string dump = ui.Window.RecordingSink!.Describe(field);
        int glyphsAt = dump.IndexOf("DrawGlyphs", StringComparison.Ordinal);
        int placedAt = dump.IndexOf("PlaceTextField", StringComparison.Ordinal);
        Assert.IsGreaterThanOrEqualTo(0, glyphsAt);
        Assert.IsGreaterThan(glyphsAt, placedAt);
    }

    [TestMethod]
    public void NativeFieldInsidePopupAttachesAndAcceptsEdits()
    {
        Node openButton = null!;
        TextEditorNode popupField = null!;
        var value = new Signal<string>("init");

        using var ui = Harness.Open(NativeOptions, () =>
            Column(openButton = Button("Open").Flyout(() =>
                Column(popupField = TextField(() => value.Value, v => value.Value = v).Width(160)))));

        ui.Window.Click(UITest.CenterOf(openButton));
        ui.Settle();

        Assert.HasCount(1, ui.Window.Popups);
        TestPopup popup = ui.Window.Popups[0];
        TestNativeTextField native = popup.NativeTextFields.Single();
        StringAssert.Contains(popup.RecordingSink!.Describe(popupField), "PlaceTextField");

        native.Focus();
        native.Select(0, 4);
        native.Type("done");
        ui.Settle();
        Assert.AreEqual("done", value.Value);
    }
}
