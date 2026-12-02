using Fuju.Editing;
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
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField(() => draft.Value, v => draft.Value = v)));
        Assert.AreEqual("hi", field.Text);
        Focus(ui, field);
        ui.Window.Type("!");
        Frames(ui);
        Assert.AreEqual("hi!", draft.Value, "typing writes the value");
        draft.Value = "reset";
        Frames(ui);
        Assert.AreEqual("reset", field.Text, "the value writes the field");
        Assert.AreEqual(5, field.Selection.Caret);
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

    [TestMethod]
    public void ASetterThatRewritesTheValueIsShownWithTheCaretInPlace()
    {
        var name = new Signal<string>("");
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField(() => name.Value, v => name.Value = v.ToUpperInvariant())));
        Focus(ui, field);
        ui.Window.Type("ab");
        Frames(ui);
        Assert.AreEqual("AB", field.Text);
        Assert.AreEqual(2, field.Selection.Caret);
        field.Select(1, 1);
        ui.Window.Type("x");
        Frames(ui);
        Assert.AreEqual("AXB", field.Text);
        Assert.AreEqual(2, field.Selection.Caret);
    }

    [TestMethod]
    public void TheWrapModifierTurnsATextAreasWrappingOffAndFollowsState()
    {
        var wraps = new Signal<bool>(false);
        TextEditorNode area = null!;
        using Harness ui = Open(() => Column(area = TextArea("long text").Wrap(wraps)));
        Assert.IsFalse(area.WrapsLines);
        wraps.Value = true;
        Frames(ui);
        Assert.IsTrue(area.WrapsLines);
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
    public void EditingKeysWorkThroughTheWindow()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("one two")));
        Focus(ui, field);
        field.Select(7, 7);
        ui.Window.KeyDown(NamedKey.Backspace, KeyModifiers.Control);
        Frames(ui);
        Assert.AreEqual("one ", field.Text);
        ui.Window.KeyDown('z', KeyModifiers.Control);
        Assert.AreEqual("one two", field.Text);
        ui.Window.KeyDown(NamedKey.ArrowLeft, KeyModifiers.Shift);
        Assert.AreEqual((7, 6), field.Selection);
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
        Assert.AreEqual(TextInputPurpose.Password, ui.Window.TextInput.Purpose);
    }

    [TestMethod]
    public void EnterInsertsALineBreakOnlyInATextArea()
    {
        TextEditorNode field = null!, area = null!;
        using Harness ui = Open(() => Column(field = TextField("a"), area = TextArea("a")));
        Focus(ui, field);
        Assert.IsFalse(ui.Window.KeyDown(NamedKey.Enter), "a single-line field leaves Enter to the form");
        Focus(ui, area);
        area.Select(1, 1);
        Assert.IsTrue(ui.Window.KeyDown(NamedKey.Enter));
        Assert.AreEqual("a\n", area.Text);
        Assert.AreEqual(TextInputPurpose.MultilineText, ui.Window.TextInput.Purpose);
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
        Frames(ui);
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
    public void DraggingSelects()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("abcdefgh")));
        Frames(ui);
        Point origin = Origin(field);
        ui.Window.Move(origin.X + 1, origin.Y + 5);
        ui.Window.Down(origin.X + 1, origin.Y + 5);
        ui.Window.Move(origin.X + (Advance * 4) + 1, origin.Y + 5);
        ui.Window.Up(origin.X + (Advance * 4) + 1, origin.Y + 5);
        Assert.AreEqual((0, 4), field.Selection);
        Assert.AreEqual(CursorShape.Text, ui.Window.Cursor);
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
    public void LosingFocusCancelsTheComposition()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("ab")));
        Focus(ui, field);
        ui.Window.Events.OnCompositionStart();
        ui.Window.Events.OnCompositionUpdate("\u304B", 1, 0);
        Assert.AreEqual("ab\u304B", field.Text);
        ui.Window.SetFocused(false);
        Assert.AreEqual("ab", field.Text);
        Assert.IsFalse(field.Editor.IsComposing);
    }

    [TestMethod]
    public void TheCompositionIsUnderlinedThickUnderItsTarget()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("")));
        Focus(ui, field);
        ui.Window.Events.OnCompositionStart();
        ui.Window.Events.OnCompositionUpdate("\u4EEE\u540D\u3092", 0, 2);
        Frames(ui);
        Quad[] bars = ui.Scene.Quads.ToArray().Where(q => q.Bounds.Height is 1 or 2 && q.Bounds.Width > 2).ToArray();
        Assert.IsTrue(bars.Any(q => q.Bounds.Height == 2), "the target clause");
        Assert.IsTrue(bars.Any(q => q.Bounds.Height == 1), "the whole composition");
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
        Assert.AreEqual(3, bars.Length, "one underline a clause");
        CollectionAssert.AreEqual(new float[] { 1, 2, 1 }, bars.Select(q => q.Bounds.Height).ToArray());
        Assert.IsGreaterThan(bars[0].Bounds.Right, bars[1].Bounds.X, "a gap between clauses");
        Assert.AreEqual(3, field.Editor.CompositionClauses.Length);
        ui.Window.Events.OnCompositionUpdate("漢", 1, 0);
        Assert.AreEqual(0, field.Editor.CompositionClauses.Length, "an update without clauses drops them");
    }

    // ---- Caret and retained paint ----

    [TestMethod]
    public void TheCaretBlinksAndRepaintsOnlyItself()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("some text")));
        Focus(ui, field);
        Assert.IsTrue(field.CaretVisible);
        TextEditorNode.ChunkNode chunk = field.Chunks[0];
        int chunkPaints = chunk.PaintCount;
        int caretPaints = field.CaretLayer.PaintCount;
        bool sawOff = false;
        for (int i = 0; i < 13; i++)
        {
            ui.Window.Wait(TimeSpan.FromMilliseconds(100));
            sawOff |= !field.CaretVisible;
        }

        Assert.IsTrue(sawOff, "the caret blinks");
        Assert.AreEqual(chunkPaints, chunk.PaintCount, "the text is replayed while the caret blinks");
        Assert.IsGreaterThan(caretPaints, field.CaretLayer.PaintCount);
    }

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
        Assert.AreEqual(0, ui.Settle() >= 0 ? 0 : 1);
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
        int before = area.Chunks[0].PaintCount;
        ui.Window.Type("x");
        Frames(ui);
        Assert.AreEqual(before + 1, area.Chunks[0].PaintCount);

        // At a chunk boundary both chunks are in view; typing in the lower one leaves the upper one replayed.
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
    public void AMovingSelectionRepaintsOnlyTheChunksItChanges()
    {
        TextEditorNode area = null!;
        string text = string.Join('\n', Enumerable.Range(0, 130).Select(i => "line " + i));
        using Harness ui = Open(() => Column(area = TextArea(text).Height(280)), width: 400);
        Focus(ui, area);
        int at = area.Editor.Document.ParagraphStart(TextEditorNode.ChunkSize + 2);
        area.Select(at, at + 2);
        Frames(ui);
        Assert.AreEqual(2, area.Chunks.Count, "the view straddles two chunks");
        int first = area.Chunks[0].PaintCount, second = area.Chunks[1].PaintCount;
        area.Select(at, at + 4);
        Frames(ui);
        Assert.AreEqual(first, area.Chunks[0].PaintCount);
        Assert.AreEqual(second + 1, area.Chunks[1].PaintCount);
    }

    [TestMethod]
    public void ARetainedFrameOfAnEditedFieldEqualsAFullRepaint()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("abc"), Text("below")));
        Focus(ui, field);
        ui.Window.Type("d");
        field.Select(1, 3);
        ui.Window.Frame();
        Quad[] quads = ui.Scene.Quads.ToArray();
        MonoSprite[] sprites = ui.Scene.MonoSprites.ToArray();
        ui.Host.InvalidatePaint();
        ui.Window.FrameAtSameTime();
        CollectionAssert.AreEqual(quads, ui.Scene.Quads.ToArray());
        CollectionAssert.AreEqual(sprites, ui.Scene.MonoSprites.ToArray());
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
    public void TheClearAndRevealButtonsCanBeTurnedOff()
    {
        TextEditorNode field = null!, box = null!;
        var shown = new Signal<bool>(false);
        using Harness ui = Open(() => Column(
            field = TextField("abc").ClearButton(shown).Width(200),
            box = PasswordBox("pw").RevealButton(false).Width(200)));
        Focus(ui, field);
        Assert.IsFalse(field.Button!.IsVisible, "no clear button");
        shown.Value = true;
        Frames(ui);
        Assert.IsTrue(field.Button.IsVisible, "the condition is tracked");
        Focus(ui, box);
        Assert.IsFalse(box.Button!.IsVisible, "no reveal button");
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
    public void EndButtonsAreOnTheLeftInRightToLeftLayoutAndATextAreaRefusesThem()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("abc").EndButton(Glyphs.Clear, "Search", () => { }).Width(200)).Direction(LayoutDirection.RightToLeft));
        Node endButton = field.EndButtonAt(0);
        Assert.IsGreaterThan(0f, endButton.Position.X);
        Assert.IsLessThan(field.Size.Width / 2f, endButton.Position.X + endButton.Size.Width, "end button sits at the physical left in RTL");
        Assert.ThrowsExactly<InvalidOperationException>(() => TextArea("x").EndButton(Glyphs.Clear, "Search", () => { }));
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
    public void ThePlaceholderShowsWhileEmpty()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("").Placeholder("Search")));
        Frames(ui);
        Assert.AreEqual(6, ui.Scene.MonoSprites.Length);
        field.Text = "x";
        Frames(ui);
        Assert.AreEqual(1, ui.Scene.MonoSprites.Length);
    }

    [TestMethod]
    public void TheMaximumLengthAndReadOnlyApplyToTyping()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("ab").MaxLength(3)));
        Focus(ui, field);
        field.Select(2, 2);
        ui.Window.Type("cd");
        Assert.AreEqual("abc", field.Text);
        field.ReadOnly(true);
        ui.Window.Type("e");
        ui.Window.KeyDown(NamedKey.Backspace);
        Assert.AreEqual("abc", field.Text);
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

    [TestMethod]
    public void ADisabledFieldTakesNoFocusAndShowsDisabledColours()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("x").Enabled(false)));
        ui.Window.Click(field);
        Frames(ui);
        Assert.IsFalse(field.IsFocused);
        Color disabled = ui.Host.Theme.Get(FluentColors.TextFillColorDisabled);
        Assert.AreEqual(disabled, ui.Scene.MonoSprites[0].Color);
    }

    // ---- Rich text, links and selectable text ----

    [TestMethod]
    public void SpansLayOutAsOneParagraphWithTheirOwnStyles()
    {
        TextNode text = null!;
        var count = new Signal<int>(3);
        using Harness ui = Open(() => Column(text = Text(Span("Read "), Span("bold").Bold(), Span(() => $" {count.Value}").Color(Color.Rgb(255, 0, 0)))).AlignItems(Align.Start));
        Assert.AreEqual("Read bold 3", text.Content);
        Assert.AreEqual(11 * Advance, text.Size.Width);
        MonoSprite[] sprites = ui.Scene.MonoSprites.ToArray();
        Assert.AreEqual(Color.Rgb(255, 0, 0), sprites[^1].Color);
        count.Value = 42;
        ui.Settle();
        Assert.AreEqual("Read bold 42", text.Content);
    }

    [TestMethod]
    public void UnderlineAndStrikethroughAreDrawn()
    {
        using Harness ui = Open(() => Column(Text(Span("a").Underline(), Span("b").Strikethrough())));
        Assert.AreEqual(2, ui.Scene.Underlines.Length);
    }

    [TestMethod]
    public void ALinksUnderlineGoesUnderThePointerExceptInHighContrast()
    {
        using Harness ui = Open(() => Column(Text(Span("Go "), Hyperlink("here", () => { }))).AlignItems(Align.Start));
        Assert.HasCount(1, ui.Scene.Underlines.ToArray(), "underlined at rest");
        Point center = UITest.CenterOf(ui.One<HyperlinkNode>());
        ui.Window.Move(center.X, center.Y);
        ui.Settle();
        Assert.IsEmpty(ui.Scene.Underlines.ToArray(), "HyperlinkUnderlineVisible False: none under the pointer");
        AppTheme.Mode = ThemeMode.HighContrast;
        ui.Settle();
        try { Assert.HasCount(1, ui.Scene.Underlines.ToArray(), "kept in high contrast"); } finally { AppTheme.Reset(); }
    }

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
    public void AHoveredLinkRepaintsAlone()
    {
        using Harness ui = Open(() => Column(Text(Span("Plain text and "), Hyperlink("a link", () => { }))));
        HyperlinkNode link = ui.One<HyperlinkNode>();
        Point center = UITest.CenterOf(link);
        ui.Window.Move(center.X, center.Y);
        ui.Settle();
        PaintContext paint = ui.Host.PaintContext!;
        Assert.IsLessThanOrEqualTo(4, paint.PaintedNodes, "the link and its ancestors' own paint");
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

    [TestMethod]
    public void AWrappedLinkIsNotUnderlinedUnderTheSpaceItWrapsAfter()
    {
        using Harness ui = Open(() => Column(Text(Span("aaaa "), Hyperlink("bbb ccc", () => { })).Wrap().Width(8 * Advance)).AlignItems(Align.Start));
        Fuju.Graphics.Underline[] underlines = ui.Scene.Underlines.ToArray();
        Assert.HasCount(2, underlines, "one per line of the link");
        foreach (Fuju.Graphics.Underline underline in underlines)
            Assert.AreEqual(3 * Advance, underline.Bounds.Width, 0.5f, "under \"bbb\" and \"ccc\", not the space after \"bbb\"");
    }

    [TestMethod]
    public void InRightToLeftTextTheHangingSpaceIsOnTheLeftAndNotUnderlined()
    {
        using Harness ui = Open(() => Column(Text(Span("\u05D0\u05D0\u05D0\u05D0 "), Hyperlink("\u05D1\u05D1\u05D1 \u05D2\u05D2\u05D2", () => { })).Wrap().Width(8 * Advance)).AlignItems(Align.Start));
        Fuju.Graphics.Underline[] underlines = ui.Scene.Underlines.ToArray();
        Assert.HasCount(2, underlines);
        foreach (Fuju.Graphics.Underline underline in underlines)
            Assert.AreEqual(3 * Advance, underline.Bounds.Width, 0.5f);
    }

    [TestMethod]
    public void SelectableTextSelectsByDragWordAndCopy()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("hello big world").Selectable()).AlignItems(Align.Start));
        ui.Settle();
        Point origin = Origin(text);
        Click(ui, origin.X + (Advance * 7) + 1, origin.Y + 5, 2);
        var selection = (SelectableText)text.Behavior!;
        Assert.AreEqual("big", selection.SelectedText);
        ui.Window.KeyDown('c', KeyModifiers.Control);
        Assert.AreEqual("big", ui.Platform.TestClipboard.Text);
        ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift);
        Assert.AreEqual("big ", selection.SelectedText);
        ui.Window.KeyDown('a', KeyModifiers.Control);
        Assert.AreEqual("hello big world", selection.SelectedText);
        Assert.AreEqual(ui.Host.Theme.Get(FluentColors.AccentFillColorSelectedTextBackground), ui.Scene.Quads.ToArray().Last(q => q.Bounds.Width > 1).Background);
    }

    [TestMethod]
    public void AMovingSelectionInTextRepaintsOnlyItsLayer()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("hello big world").Selectable()));
        ui.Settle();
        var selection = (SelectableText)text.Behavior!;
        selection.Select(0, 3);
        ui.Settle();
        int painted = selection.SelectionLayer.PaintCount;
        selection.Select(0, 5);
        ui.Settle();
        Assert.AreEqual(painted + 1, selection.SelectionLayer.PaintCount);
        Assert.IsLessThanOrEqualTo(4, ui.Host.PaintContext!.PaintedNodes, "the layer and its ancestors, not the glyph layer");
    }

    [TestMethod]
    public void TypedCharactersStopAtTheFieldWhileEnterAndEscapeGoOn()
    {
        var seen = new List<Key>();
        using var ui = UITest.Mount(() =>
            Column(TextField("")).OnKeyDown(e => seen.Add(e.Key)));
        ui.Click(ui.Find<TextEditorNode>());

        ui.Press(Key.FromCodePoint('a'));
        ui.Press(NamedKey.ArrowLeft);
        Assert.AreEqual(0, seen.Count);

        ui.Press(Key.Enter);
        ui.Press(Key.Escape);
        CollectionAssert.AreEqual(new[] { Key.Enter, Key.Escape }, seen);
    }

    private static (int, int) Ordered((int Anchor, int Caret) s) => (Math.Min(s.Anchor, s.Caret), Math.Max(s.Anchor, s.Caret));

    private static void Click(Harness ui, float x, float y, int count)
    {
        ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, new Point(x, y), PointerButton.Primary) { ClickCount = count });
        ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, new Point(x, y), PointerButton.Primary) { ClickCount = count });
        Frames(ui);
    }

    /// <summary>Where a node's text starts, in window coordinates: its position plus its padding.</summary>
    private static Point Origin(Node node)
    {
        float x = 0, y = 0;
        for (Node? n = node; n is not null; n = n.Parent)
        {
            x += n.Position.X;
            y += n.Position.Y;
        }

        Edges padding = node.ResolvedPadding;
        return new Point(x + padding.Left, y + padding.Top);
    }
}
