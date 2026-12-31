using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

[TestClass]
public sealed class InlineEditingTests
{
    private static readonly InlineToken First = new(17, "@Sam");
    private static readonly InlineToken Second = new(29, "@Sam");

    private static Node Label(InlineTokenContext item) => Text(item.Token.AlternativeText);

    [TestMethod]
    public void AnEmptyInlineFieldAlreadyUsesTheDrawnEditorAndKeepsItsInputMethod()
    {
        var draft = new InlineDocument(singleLine: true);
        TextEditorNode box = null!;
        var options = new TestOptions { PaintsIntoSink = true, NativeTextFields = true, ImageDecoder = new FakeImageDecoder() };
        using Harness ui = Harness.Open(options, () => Column(box = TextField(draft, Label), TextField("plain")));
        Assert.HasCount(1, ui.Window.NativeTextFields);
        box.Focus();
        ui.Window.Frame();
        Assert.IsTrue(ui.Window.TextInput.IsActive);
        Assert.IsTrue(box.TryReplaceToken(0, 0, First));
        Assert.AreEqual("\uFFFC", box.Text);
        Assert.ThrowsExactly<InvalidOperationException>(() => box.Text = box.Text);
        Assert.ThrowsExactly<InvalidOperationException>(() => box.InputTransformation(_ => { }));
        Assert.ThrowsExactly<InvalidOperationException>(() => box.OutputTransformation(_ => { }));
        Assert.ThrowsExactly<ArgumentException>(() => TextArea(draft, Label));
        Assert.ThrowsExactly<ArgumentException>(() => TextField(new InlineDocument(), Label));
        Assert.IsTrue(draft.TryReset());
        ui.Window.Frame();
        Assert.HasCount(1, ui.Window.NativeTextFields);
        Assert.IsTrue(ui.Window.TextInput.IsActive);
    }

    [TestMethod]
    public void CompletionReportsTheFinalSelectionAndHistoryAndLayoutMovesOnlyTheAnchor()
    {
        var draft = new InlineDocument();
        draft.TryReset(new InlineFragment(InlineSegment.FromText("Hi @sa!")));
        var offset = new Signal<float>(0);
        var changes = new List<(string, (int, int), bool)>();
        TextEditorNode box = null!;
        using Harness ui = Harness.Open(() => Column(box = TextArea(draft, Label)
            .OnEditStateChanged(node => changes.Add((draft.ToPlainText(), node.Selection, draft.CanUndo))))
            .Translate(() => new Point(offset.Value, 0)));
        box.Focus();
        box.Select(6, 6);
        changes.Clear();
        Assert.IsTrue(box.TryReplaceToken(3, 6, First));
        Assert.AreEqual(("Hi @Sam!", (4, 4), true), changes.Single());
        ui.Window.KeyDown('z', KeyModifiers.Control);
        Assert.AreEqual(("Hi @sa!", (6, 6), false), changes[1]);
        ui.Settle();
        Rect before = box.CaretBoundsInWindow;
        Assert.IsGreaterThan(0f, before.Height);
        offset.Value = 25;
        ui.Settle();
        Assert.AreEqual(before.X + 25, box.CaretBoundsInWindow.X, 0.01f);
        Assert.HasCount(2, changes);
    }

    [TestMethod]
    public void ABlinkingCaretBesideATokenAllocatesNothing()
    {
        var draft = new InlineDocument();
        draft.TryReset(new InlineFragment(InlineSegment.FromToken(First)));
        TextEditorNode box = null!;
        using UITest ui = UITest.Mount(() => Column(box = TextArea(draft, Label)));
        ui.Focus(box);
        box.Select(1, 1);
        ui.RunUntilIdle();
        _ = box.CaretBoundsInWindow;

        int toggles = 0;
        bool visible = box.CaretVisible;
        Allocations.AssertNone(16, _ =>
        {
            ui.AdvanceTime(TimeSpan.FromMilliseconds(500));
            if (box.CaretVisible != visible)
                toggles++;
            visible = box.CaretVisible;
        }, "a caret blinking beside a mention");
        Assert.IsGreaterThan(16, toggles, "the caret blinks in the measured steps too");
    }

    [TestMethod]
    public void ACompletionPopupOpensAtTheNewCaretOnItsFirstFrame()
    {
        var draft = new InlineDocument();
        var show = new Signal<bool>(false);
        TextEditorNode box = null!;
        using Harness ui = Harness.Open(() => Column(
            box = TextArea(draft, Label).Width(130).Height(64),
            ShowPopup(() => show.Value, () => Text("Sam"), new PopupOptions
            {
                AnchorRect = () => box.CaretBoundsInWindow,
                TakesKeyboard = false,
            })));
        box.Focus();
        Rect before = box.CaretBoundsInWindow;
        box.TryReplace(0, 0, new InlineFragment(InlineSegment.FromText("One\nTwo\nThree\n@sa")));
        show.Value = true;
        Assert.IsTrue(ui.Window.Frame());
        Rect after = box.CaretBoundsInWindow;
        Assert.AreNotEqual(before, after);
        Assert.AreEqual(after, ui.Window.Popups.Single().Request.Anchor);
        Assert.AreEqual(box.CaretLayer.BoundsInWindow, after);
    }

    [TestMethod]
    public void AFailedRenderReleasesTheContextsItAlreadyMade()
    {
        var draft = new InlineDocument();
        var contexts = new List<InlineTokenContext>();
        using Harness ui = Harness.Open(() => Column(TextArea(draft, item =>
        {
            contexts.Add(item);
            return item.Token == First ? Label(item) : throw new InvalidOperationException("Cannot render");
        })));
        Assert.ThrowsExactly<InvalidOperationException>(() => draft.TryReset(
            new InlineFragment(InlineSegment.FromToken(First), InlineSegment.FromToken(Second))));
        Assert.HasCount(2, contexts);
        foreach (InlineTokenContext context in contexts)
        {
            Assert.IsFalse(context.CanRemove);
            Assert.IsFalse(context.TryRemove());
        }
    }

    [TestMethod]
    public void OnlyTheSourceDraftRestoresTheLatestCopyWithItsMarkerAndMatchingText()
    {
        var draft = new InlineDocument();
        var other = new InlineDocument();
        draft.TryReset(new InlineFragment(InlineSegment.FromToken(First), InlineSegment.FromToken(Second)));
        TextEditorNode box = null!, mirror = null!, target = null!;
        using Harness ui = Harness.Open(() => Column(box = TextArea(draft, Label), mirror = TextArea(draft, Label), target = TextArea(other, Label)));
        var clipboard = ui.Platform.TestClipboard;
        box.Focus();
        box.Select(0, 1);
        ui.Window.KeyDown('c', KeyModifiers.Control);
        ClipboardContent old = clipboard.Content!;
        box.Select(1, 2);
        ui.Window.KeyDown('x', KeyModifiers.Control);
        ClipboardContent current = clipboard.Content!;
        Assert.AreEqual("@Sam", clipboard.Text);
        Assert.AreNotEqual(old.GetData(0), current.GetData(0));
        Assert.AreSame(First, draft.GetFragment().Segments.Single().Token);
        mirror.Focus();
        mirror.Select(0, 0);
        ui.Window.KeyDown('v', KeyModifiers.Control);
        Assert.AreSame(Second, draft.GetFragment().Segments[0].Token);
        Assert.IsTrue(draft.Undo());
        Assert.IsTrue(draft.Undo());
        Assert.AreSame(Second, draft.GetFragment().Segments[1].Token);
        target.Focus();
        ui.Window.KeyDown('v', KeyModifiers.Control);
        Assert.AreEqual("@Sam", target.Text);

        box.Focus();
        box.SelectAll();
        clipboard.SetContentAsync(old).GetAwaiter().GetResult();
        ui.Window.KeyDown('v', KeyModifiers.Control);
        Assert.AreEqual("@Sam", box.Text, "the clipboard history brought an older marker back");
        var changed = new ClipboardContent("other");
        changed.Set(current.GetMimeType(0), current.GetData(0));
        clipboard.SetContentAsync(changed).GetAwaiter().GetResult();
        box.SelectAll();
        ui.Window.KeyDown('v', KeyModifiers.Control);
        Assert.AreEqual("other", box.Text);
        clipboard.Text = "@Sam";
        box.SelectAll();
        ui.Window.KeyDown('v', KeyModifiers.Control);
        Assert.AreEqual("@Sam", box.Text, "same name without the marker");
        draft.TryReset();
        clipboard.SetContentAsync(current).GetAwaiter().GetResult();
        ui.Window.KeyDown('v', KeyModifiers.Control);
        Assert.AreEqual("@Sam", box.Text, "reset starts a fresh draft");
    }

    private sealed class DelayedClipboard : IClipboard
    {
        public readonly TaskCompletionSource<string?> Read = new();

        public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default) => new(Read.Task);

        public ValueTask<bool> SetTextAsync(string text) => new(false);

        public ValueTask<string?> GetFormatAsync(string mimeType, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("A text-only clipboard must never be probed.");
    }

    [TestMethod]
    public void ADelayedPasteCannotFollowTheCaretOrOutliveReadOnlyChanges()
    {
        var draft = new InlineDocument();
        TextEditorNode box = null!;
        using Harness ui = Harness.Open(() => Column(box = TextArea(draft, Label)));
        box.Focus();
        box.TryReplaceToken(0, 0, First);
        var clipboard = new DelayedClipboard();
        box.Paste(clipboard);
        box.Select(0, 0);
        box.Select(1, 1);
        clipboard.Read.SetResult("late");
        var second = new DelayedClipboard();
        box.Paste(second);
        box.IsReadOnly = true;
        box.IsReadOnly = false;
        second.Read.SetResult("late");
        var third = new DelayedClipboard();
        box.Paste(third);
        third.Read.SetResult("!");
        Assert.AreEqual("@Sam!", draft.ToPlainText());
    }

    /// <summary>
    /// A paste begun by a menu's command, on a system that hands the text over later: the box keeps its focus while the
    /// menu is open and after it has closed, so the text still arrives.
    /// </summary>
    [TestMethod]
    [DataRow(false, false, DisplayName = "pointer")]
    [DataRow(true, false, DisplayName = "keyboard")]
    [DataRow(false, true, DisplayName = "edit bar")]
    public void APasteFromAMenuArrivesAfterTheMenuHasClosed(bool keyboard, bool bar)
    {
        var draft = new InlineDocument();
        TextEditorNode box = null!;
        bool pasted = false;
        var clipboard = new DelayedClipboard();
        using Harness ui = Harness.Open(new TestOptions(), () => Column(
            Stack().Height(80),
            box = TextArea(draft, Label).Width(200)
                .EditMenu(menu => [MenuFlyoutItem("Late paste", () => { pasted = box.Paste(clipboard); })]), Button("Other", () => { })));
        box.Focus();
        box.TryReplaceToken(0, 0, First);
        ui.Settle();
        if (bar)
        {
            Rect at = box.BoundsInWindow;
            var finger = new Point(at.X + 12, at.Y + 14);
            ui.Window.Pointer(new PointerEvent(PointerEventKind.Down, finger, PointerButton.Primary) { PointerId = 1, PointerType = PointerType.Touch });
            ui.Window.Wait(TimeSpan.FromMilliseconds(600));
            ui.Pump();
            ui.Window.Pointer(new PointerEvent(PointerEventKind.Up, finger, PointerButton.Primary) { PointerId = 1, PointerType = PointerType.Touch });
            ui.Window.Wait(TimeSpan.FromMilliseconds(400));
            ui.Settle();
            box.EditBar!.TakeSystemItems();
            ((IEditMenuSource)box.EditBar).PerformItem(0);
            box.EditBar.Popup.Close();
        }
        else if (keyboard)
        {
            ui.Window.Press(NamedKey.ContextMenu);
            ui.Settle();
            Assert.IsTrue(MenuBehaviour.Of(box)!.IsOpen);
            ui.Window.Press(NamedKey.Enter);
        }
        else
        {
            ui.Window.Down(UITest.CenterOf(box), PointerButton.Secondary);
            ui.Window.Up(UITest.CenterOf(box), PointerButton.Secondary);
            ui.Settle();
            Assert.IsTrue(MenuBehaviour.Of(box)!.IsOpen);
            Node item = ((MenuLevel)ui.Host.OpenPopupHosts[0].Root!.InteractionState!.Semantics!).Items[0];
            ui.Window.Popups[0].Click(item);
        }

        ui.Settle();
        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        ui.Settle();
        Assert.IsTrue(pasted);
        ui.Window.SetFocused(false); // A browser may ask the user before it hands the text over.
        ui.Window.SetFocused(true);
        clipboard.Read.SetResult("late");
        ui.Platform.DrainPosted();
        StringAssert.Contains(draft.ToPlainText(), "late");
    }
}
