using Fuju.Controls;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>A text box under a finger and its edit menu: what moves focus, what asks for the on-screen keyboard.</summary>
[TestClass]
public sealed class TextTouchTests
{
    private static void Touch(TestWindow window, PointerEventKind kind, Point at) =>
        window.Pointer(new PointerEvent(kind, at, kind == PointerEventKind.Move ? PointerButton.None : PointerButton.Primary) { PointerType = PointerType.Touch, PointerId = 1 });

    private static void Tap(Harness ui, Point at)
    {
        Touch(ui.Window, PointerEventKind.Down, at);
        Touch(ui.Window, PointerEventKind.Up, at);
        ui.Settle();
    }

    [TestMethod]
    public void ATouchFocusesATextBoxWhenItLiftsAsATapAndNotWhenItScrolls()
    {
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(
            () => Column(ScrollView(Column(field = TextField("hello world").Width(200), Stack().Height(600))).Height(150)),
            width: 300, height: 300);
        Point centre = UITest.CenterOf(field);

        // A touch that becomes a scroll: the page moves, the box is neither focused nor given a caret or a keyboard.
        Touch(ui.Window, PointerEventKind.Down, centre);
        Assert.IsFalse(field.IsFocused, "nothing is focused while the finger is down");
        Touch(ui.Window, PointerEventKind.Move, new Point(centre.X, centre.Y - 30));
        Touch(ui.Window, PointerEventKind.Move, new Point(centre.X, centre.Y - 60));
        Touch(ui.Window, PointerEventKind.Up, new Point(centre.X, centre.Y - 60));
        ui.Settle();
        Assert.IsFalse(field.IsFocused);
        Assert.AreEqual(0, ui.Window.SoftKeyboardRequests);
        Assert.AreEqual((11, 11), field.Selection, "the selection a drag would have made is not made");

        // A tap: focus, the caret where the finger lifted (after "hello", 5 characters of 7 px from the padding) and the keyboard.
        ScrollViewNode scroll = (ScrollViewNode)field.Parent!.Parent!;
        scroll.ScrollTo(new Point(0, 0));
        ui.Settle();
        Rect box = field.BoundsInWindow;
        Tap(ui, new Point(box.X + field.ResolvedPadding.Left + (5 * 7), box.Y + (box.Height / 2)));
        Assert.IsTrue(field.IsFocused);
        Assert.AreEqual((5, 5), field.Selection);
        Assert.AreEqual(1, ui.Window.SoftKeyboardRequests);

        // A tap on the box that already has focus asks again: the user may have put the keyboard away.
        Tap(ui, UITest.CenterOf(field));
        Assert.AreEqual(2, ui.Window.SoftKeyboardRequests);
    }

    [TestMethod]
    public void FocusThatComesBackByItselfDoesNotAskForTheKeyboard()
    {
        var shown = new Signal<bool>(true);
        TextEditorNode field = null!;
        StackLayout link = null!;
        using Harness ui = Harness.Open(() => Column(
            field = TextField("x"),
            Button("Other", () => { }),
            Show(() => shown.Value, () => link = Button("Go", () => shown.Value = false))));

        ui.Window.Click(field);
        Assert.AreEqual(1, ui.Window.SoftKeyboardRequests, "a click on the box");
        ui.Window.Click(link);
        ui.Settle();
        Assert.IsTrue(field.IsFocused, "focus came back to the box when the button went away");
        Assert.IsTrue(ui.Window.TextInput.IsActive);
        Assert.AreEqual(1, ui.Window.SoftKeyboardRequests, "and did not bring up the keyboard");

        field.Focus();
        Assert.AreEqual(1, ui.Window.SoftKeyboardRequests, "focusing what has focus asks nothing");
        ui.Window.Press(Key.FromNamed(NamedKey.Tab));
        Assert.IsFalse(field.IsFocused);
        field.Focus();
        Assert.AreEqual(2, ui.Window.SoftKeyboardRequests, "the program focusing the box asks");
    }

    [TestMethod]
    public void AFlyoutThatOpensOnAFieldAsksForTheKeyboard()
    {
        StackLayout button = null!;
        using Harness ui = Harness.Open(() => Column(
            Spacer().Height(150),
            button = Button("Share").Flyout(() => Column(TextField("").Width(150), Button("Send", () => { })))));

        Tap(ui, UITest.CenterOf(button));
        ui.Pump();
        TestPopup popup = ui.Window.Popups.Single();
        Assert.IsTrue(popup.TextInput.IsActive, "focus went to the field");
        Assert.AreEqual(1, popup.SoftKeyboardRequests);
    }

    [TestMethod]
    public void ALongPressSelectsTheWordAndShowsTheEditBarAboveItOnceTheFingerLifts()
    {
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(() => Column(Stack().Height(80), field = TextField("hello world").Width(200)), width: 300, height: 250);
        Rect box = field.BoundsInWindow;
        var at = new Point(box.X + field.ResolvedPadding.Left + (8 * 7), box.Y + (box.Height / 2));

        Touch(ui.Window, PointerEventKind.Down, at);
        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        ui.Pump();
        Assert.IsTrue(field.IsFocused);
        Assert.AreEqual((6, 11), field.Selection, "the word under the finger");
        Assert.AreEqual(1, ui.Window.LongPressFeedbacks, "with the phone's feedback");
        Assert.IsNotNull(field.Handles);
        Assert.IsEmpty(ui.Window.Popups, "nothing shows under the finger");
        Touch(ui.Window, PointerEventKind.Up, at);
        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        ui.Settle();
        Assert.AreEqual((6, 11), field.Selection, "lifting the finger keeps the selection");
        Assert.HasCount(1, ui.Window.Popups, "the edit bar, once the finger lifted");
        Assert.IsTrue(field.IsFocused, "the box keeps the focus");
        Assert.AreEqual(PopupSide.Above, ui.Window.Popups[0].Request.Side, "above the selection, clear of the handles");
        Assert.IsGreaterThanOrEqualTo(box.Y, ui.Window.Popups[0].Request.Anchor.Y, "its anchor is the selection, inside the box");
        CollectionAssert.AreEqual(new[] { "Cut", "Copy", "Select All" }, field.EditBar!.ShownCommands, "a finger's commands, without Undo");

        // A tap, on the selection or not, puts the caret there and lets the selection, its handles and the bar go.
        Tap(ui, at);
        Assert.IsFalse(field.EditBar.Popup.IsOpen);
        Assert.AreEqual((8, 8), field.Selection);
        Assert.IsNull(field.Handles);
        Assert.IsTrue(field.IsFocused);
    }

    [TestMethod]
    public void TheHandlesOfALongPressSelectionMoveItsEndsWithoutScrollingThePage()
    {
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(
            () => Column(ScrollView(Column(field = TextField("hello brave world").Width(260), Stack().Height(600))).Height(200)),
            width: 300, height: 300);
        Rect box = field.BoundsInWindow;
        float left = box.X + field.ResolvedPadding.Left, middle = box.Y + (box.Height / 2);

        // A long press on "brave" selects it and shows a handle below each end.
        Touch(ui.Window, PointerEventKind.Down, new Point(left + (8 * 7), middle));
        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        ui.Pump();
        Touch(ui.Window, PointerEventKind.Up, new Point(left + (8 * 7), middle));
        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        ui.Settle();
        Assert.AreEqual((6, 11), field.Selection);
        Assert.IsTrue(field.EditBar!.Popup.IsOpen);
        (Node start, Node end) = field.Handles!.Value;
        Assert.IsGreaterThan(middle, start.BoundsInWindow.Y, "below the line");
        Assert.AreEqual(left + (6 * 7), start.BoundsInWindow.X + ((start.Size.Width + 22) / 2), 0.5f, "its point at the selection's start");

        // Dragging the end's handle to the end of "world" extends the selection; the page does not scroll.
        ScrollViewNode scroll = (ScrollViewNode)field.Parent!.Parent!;
        Point grab = UITest.CenterOf(end);
        Assert.AreSame(end, ui.Host.HitTest(grab), "the handle is above what follows the box, not under it");
        Touch(ui.Window, PointerEventKind.Down, grab);
        Touch(ui.Window, PointerEventKind.Move, new Point(grab.X + 20, grab.Y + 30));
        Touch(ui.Window, PointerEventKind.Move, new Point(left + (17 * 7) + 2, grab.Y + 30));
        Assert.AreEqual((6, 17), field.Selection);
        Assert.AreEqual(0, scroll.ScrollOffset.Y, "the drag moved the handle, not the page");

        // A handle never passes the other: dragged far to the start, the end keeps one character.
        Touch(ui.Window, PointerEventKind.Move, new Point(box.X, grab.Y));
        Assert.AreEqual((6, 7), field.Selection);
        ui.Settle();
        Assert.IsFalse(field.EditBar.Popup.IsOpen, "the edit bar hides while the selection moves");
        Touch(ui.Window, PointerEventKind.Up, new Point(box.X, grab.Y));
        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        ui.Settle();
        Assert.IsTrue(field.EditBar.Popup.IsOpen, "and comes back when the handle is let go");
        Assert.IsTrue(field.IsFocused, "and the box keeps focus");

        // A key press is not a finger: the handles go.
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Settle();
        Assert.IsNull(field.Handles);
    }

    [TestMethod]
    public void AFingerScrollsOverSelectedTextWithoutChangingTheSelection()
    {
        TextNode text = null!;
        ScrollViewNode scroll = null!;
        using Harness ui = Harness.Open(
            () => Column(scroll = ScrollView(Column(text = Text("alpha beta gamma"), Stack().Height(600)).SelectionArea()).Height(150)),
            width: 300, height: 300);
        SelectionArea area = SelectionArea.Of(text)!;
        area.SelectAll();
        ui.Settle();

        Point from = UITest.CenterOf(text);
        Touch(ui.Window, PointerEventKind.Down, from);
        Assert.IsTrue(area.HasSelection, "a finger landing on the text leaves the selection: it may be a scroll");
        Touch(ui.Window, PointerEventKind.Move, new Point(from.X, from.Y - 20));
        Touch(ui.Window, PointerEventKind.Move, new Point(from.X, from.Y - 40));
        Touch(ui.Window, PointerEventKind.Up, new Point(from.X, from.Y - 40));
        ui.Settle();
        Assert.IsGreaterThan(0, scroll.ScrollOffset.Y, "the finger scrolled the page");
        Assert.IsTrue(area.HasSelection, "and the selection is still there");

        // A tap clears it; a long press selects the word under the finger.
        scroll.ScrollTo(new Point(0, 0));
        ui.Settle();
        Tap(ui, UITest.CenterOf(text));
        Assert.IsFalse(area.HasSelection, "a tap");
        Point beta = new(text.BoundsInWindow.X + (8 * 7), UITest.CenterOf(text).Y);
        Touch(ui.Window, PointerEventKind.Down, beta);
        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        ui.Pump();
        Touch(ui.Window, PointerEventKind.Up, beta);
        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        ui.Settle();
        Assert.AreEqual("beta", area.GetText(), "a long press");
        CollectionAssert.AreEqual(new[] { "Copy", "Select All" }, area.EditBar!.ShownCommands);
        Assert.IsTrue(area.EditBar.Popup.IsOpen, "and its edit bar");
    }

    [TestMethod]
    public void AFingerThatGoesOnAfterALongPressExtendsTheSelectionByWordsWithoutScrolling()
    {
        TextEditorNode field = null!;
        TextNode text = null!;
        ScrollViewNode scroll = null!;
        using Harness ui = Harness.Open(
            () => scroll = ScrollView(Column(field = TextField("hello brave world").Width(260), Stack().Height(60), Column(text = Text("alpha beta gamma")).SelectionArea(), Stack().Height(600))).Height(200),
            width: 300, height: 300);

        void LongPressAndDrag(Point from, Point to)
        {
            Touch(ui.Window, PointerEventKind.Down, from);
            ui.Window.Wait(TimeSpan.FromMilliseconds(600));
            ui.Pump();
            Touch(ui.Window, PointerEventKind.Move, new Point(from.X + 10, from.Y + 2));
            Touch(ui.Window, PointerEventKind.Move, to);
            Touch(ui.Window, PointerEventKind.Up, to);
            ui.Settle();
        }

        Rect box = field.BoundsInWindow;
        float left = box.X + field.ResolvedPadding.Left, middle = box.Y + (box.Height / 2);
        LongPressAndDrag(new Point(left + (8 * 7), middle), new Point(left + (15 * 7), middle + 3));
        Assert.AreEqual((6, 17), field.Selection, "from \"brave\" to the end of \"world\", whole words");
        Assert.AreEqual(0, scroll.ScrollOffset.Y, "the finger selected, it did not scroll");

        Point beta = new(text.BoundsInWindow.X + (8 * 7), UITest.CenterOf(text).Y);
        LongPressAndDrag(beta, new Point(text.BoundsInWindow.X + (13 * 7), beta.Y));
        Assert.AreEqual("beta gamma", SelectionArea.Of(text)!.GetText());
        Assert.AreEqual(0, scroll.ScrollOffset.Y);
    }

    [TestMethod]
    public void SelectableTextGetsHandlesFromAFingerAndATapElsewhereLetsAnySelectionGo()
    {
        TextEditorNode field = null!;
        TextNode text = null!;
        Node below = null!;
        using Harness ui = Harness.Open(
            () => Column(field = TextField("hello brave world").Width(260), Stack().Height(60), Column(text = Text("alpha beta gamma")).SelectionArea(), below = Stack().Height(100)),
            width: 300, height: 300);
        SelectionArea area = SelectionArea.Of(text)!;

        void LongPress(Point at)
        {
            Touch(ui.Window, PointerEventKind.Down, at);
            ui.Window.Wait(TimeSpan.FromMilliseconds(600));
            ui.Pump();
            Touch(ui.Window, PointerEventKind.Up, at);
            ui.Window.Wait(TimeSpan.FromMilliseconds(400));
            ui.Settle();
        }

        // A long press on "beta" selects it with a handle at each end; dragging the end's handle to "gamma" extends it.
        float left = text.BoundsInWindow.X, middle = UITest.CenterOf(text).Y;
        LongPress(new Point(left + (8 * 7), middle));
        (Node start, Node end) = area.Handles!.Value;
        Assert.IsGreaterThan(middle, start.BoundsInWindow.Y, "below the line");
        Assert.AreEqual(left + (6 * 7), start.BoundsInWindow.X + ((start.Size.Width + 22) / 2), 0.5f, "its point at the selection's start");
        Point grab = UITest.CenterOf(end);
        Touch(ui.Window, PointerEventKind.Down, grab);
        Touch(ui.Window, PointerEventKind.Move, new Point(grab.X + 20, grab.Y));
        Touch(ui.Window, PointerEventKind.Move, new Point(left + (16 * 7) + 2, grab.Y));
        Touch(ui.Window, PointerEventKind.Up, new Point(left + (16 * 7) + 2, grab.Y));
        ui.Settle();
        Assert.AreEqual("beta gamma", area.GetText());
        Assert.IsNotNull(area.Handles, "the handles stay");

        // A tap below the text lets the selection go, its handles with it.
        Tap(ui, UITest.CenterOf(below));
        Assert.IsFalse(area.HasSelection);
        Assert.IsNull(area.Handles);

        // So for a text box: the caret stays where the selection ended.
        Rect box = field.BoundsInWindow;
        LongPress(new Point(box.X + field.ResolvedPadding.Left + (8 * 7), box.Y + (box.Height / 2)));
        Assert.AreEqual((6, 11), field.Selection);
        Tap(ui, UITest.CenterOf(below));
        Assert.AreEqual((11, 11), field.Selection);
        Assert.IsNull(field.Handles);
    }

    [TestMethod]
    public void AFingerScrollsTheTextInsideABoxBeforeThePageAroundIt()
    {
        TextEditorNode area = null!, field = null!;
        ScrollViewNode page = null!;
        string lines = string.Join("\n", Enumerable.Range(1, 40).Select(i => $"line {i}"));
        using Harness ui = Harness.Open(
            () => page = ScrollView(Column(area = TextArea(lines).Height(100).Width(200), field = TextField(new string('x', 80)).Width(120), Stack().Height(600))),
            width: 300, height: 300);

        void Drag(Point from, float dx, float dy)
        {
            Touch(ui.Window, PointerEventKind.Down, from);
            for (int i = 1; i <= 4; i++)
                Touch(ui.Window, PointerEventKind.Move, new Point(from.X + (dx * i / 4), from.Y + (dy * i / 4)));
            Touch(ui.Window, PointerEventKind.Up, new Point(from.X + dx, from.Y + dy));
            ui.Settle();
        }

        Drag(UITest.CenterOf(area), 0, -40);
        Assert.AreEqual(40, area.ScrollOffset.Y, 1, "the text area's lines moved under the finger");
        Assert.AreEqual(0, page.ScrollOffset.Y, "and the page did not");
        Assert.IsFalse(area.IsFocused, "a scroll focuses nothing");

        Drag(UITest.CenterOf(field), -50, 0);
        Assert.AreEqual(50, field.ScrollOffset.X, 1, "a one-line box's text moves sideways");
    }

    [TestMethod]
    public void AQuickTapAfterTheWindowWasStillIsNoLongPress()
    {
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(text = Text("alpha beta gamma").Selectable()), width: 300, height: 200);
        ui.Window.Wait(TimeSpan.FromSeconds(5)); // No frame: the last one is long past when the finger lands.

        Point beta = new(text.BoundsInWindow.X + (8 * 7), UITest.CenterOf(text).Y);
        Touch(ui.Window, PointerEventKind.Down, beta);
        ui.Window.RequestFrame(); // A frame while the finger is down, as a phone draws one for what the press changed.
        ui.Window.Frame();
        Touch(ui.Window, PointerEventKind.Up, beta);
        ui.Settle();
        Assert.IsFalse(SelectionArea.Of(text)!.HasSelection, "a long press is timed from the moment the finger landed");
    }

    [TestMethod]
    public void TheKeyboardThatComesUpForATappedBoxLeavesTheBoxInSight()
    {
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(
            () => ScrollView(Column(Stack().Height(240), field = TextField("hello"), Stack().Height(400))),
            width: 300, height: 300);
        Tap(ui, UITest.CenterOf(field));
        Assert.IsTrue(field.IsFocused);

        ui.Window.SetKeyboardInsets(new Edges(0, 0, 0, 200));
        ui.Settle();
        Assert.IsLessThanOrEqualTo(100f, field.BoundsInWindow.Bottom, "the box is above the keyboard, which covers the bottom 200");
        Assert.IsGreaterThanOrEqualTo(0f, field.BoundsInWindow.Y);
    }

    [TestMethod]
    public void ASecondaryClickOpensTheEditMenuAndAnApplicationsOwnMenuReplacesIt()
    {
        TextEditorNode plain = null!, custom = null!;
        using Harness ui = Harness.Open(() => Column(
            plain = TextField("hello"),
            custom = TextField("world").ContextMenu(MenuFlyoutItem("Mine", () => { }))));

        Point centre = UITest.CenterOf(plain);
        ui.Window.Pointer(new PointerEvent(PointerEventKind.Down, centre, PointerButton.Secondary));
        ui.Window.Pointer(new PointerEvent(PointerEventKind.Up, centre, PointerButton.Secondary));
        ui.Settle();
        Assert.IsTrue(plain.IsFocused);
        Assert.HasCount(1, ui.Window.Popups);
        Assert.IsFalse(MenuBehaviour.Of(plain)!.Items[1].IsEnabled!(), "Copy, with no selection");
        Assert.IsFalse(MenuBehaviour.Of(plain)!.Items.Any(i => i.Text == "Paste"), "an empty clipboard");
        MenuBehaviour.Of(plain)!.Close();
        ui.Settle();

        ui.Platform.TestClipboard.Text = "ready";
        ui.Window.Pointer(new PointerEvent(PointerEventKind.Down, centre, PointerButton.Secondary));
        ui.Window.Pointer(new PointerEvent(PointerEventKind.Up, centre, PointerButton.Secondary));
        ui.Settle();
        Assert.IsTrue(MenuBehaviour.Of(plain)!.Items.Single(i => i.Text == "Paste").IsEnabled!(), "check again on each opening");
        MenuBehaviour.Of(plain)!.Close();
        ui.Settle();

        centre = UITest.CenterOf(custom);
        ui.Window.Pointer(new PointerEvent(PointerEventKind.Down, centre, PointerButton.Secondary));
        ui.Window.Pointer(new PointerEvent(PointerEventKind.Up, centre, PointerButton.Secondary));
        ui.Settle();
        Assert.IsFalse(MenuBehaviour.Of(plain)!.IsOpen);
        Assert.IsTrue(MenuBehaviour.Of(custom)!.IsOpen);
        CollectionAssert.AreEqual(new[] { "Mine" }, MenuBehaviour.Of(custom)!.Items.Select(i => i.Text).ToArray());
    }

    [TestMethod]
    public void AnApplicationAddsToTheEditMenuAndTheEditBarAndLeavesOut()
    {
        int inserted = 0;
        var bars = new List<bool>();
        TextEditorNode field = null!, none = null!;
        using Harness ui = Harness.Open(() => Column(
            Stack().Height(80),
            field = TextField("hello world").Width(200).EditMenu(menu =>
            {
                bars.Add(menu.IsEditBar);
                return
                [
                    menu.Copy!,
                    MenuFlyoutSeparator(),
                    MenuFlyoutItem("Insert name", () => inserted++),
                    MenuFlyoutItem("Not now", () => { }, isEnabled: () => false),
                    MenuFlyoutSubItem("More", MenuFlyoutItem("Deeper", () => { })),
                ];
            }),
            none = TextField("x").Width(200).EditMenu(_ => [])), width: 300, height: 250);

        ui.Window.Down(UITest.CenterOf(field), PointerButton.Secondary);
        ui.Window.Up(UITest.CenterOf(field), PointerButton.Secondary);
        ui.Settle();
        MenuBehaviour opened = MenuBehaviour.Of(field)!;
        CollectionAssert.AreEqual(new[] { "Copy", "", "Insert name", "Not now", "More" }, opened.Items.Select(i => i.IsSeparator ? "" : i.Text).ToArray());
        Assert.IsFalse(bars.Contains(true));
        opened.Close();
        ui.Settle();

        bars.Clear();
        Rect box = field.BoundsInWindow;
        var at = new Point(box.X + field.ResolvedPadding.Left + (8 * 7), box.Y + (box.Height / 2));
        Touch(ui.Window, PointerEventKind.Down, at);
        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        ui.Pump();
        Touch(ui.Window, PointerEventKind.Up, at);
        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        ui.Settle();
        CollectionAssert.AreEqual(new[] { "Copy", "Insert name" }, field.EditBar!.ShownCommands, "the bar has no place for a separator or a submenu");
        Assert.IsTrue(bars.Contains(true));

        // The system's own menu shows the same, and runs the application's item.
        field.EditBar.TakeSystemItems();
        IEditMenuSource system = field.EditBar;
        Assert.AreEqual(2, system.EditItems.Length);
        Assert.AreEqual((TextCommand.Copy, "Copy"), (system.EditItems[0].Command, system.EditItems[0].Title));
        Assert.AreEqual((TextCommand.None, "Insert name"), (system.EditItems[1].Command, system.EditItems[1].Title));
        system.PerformItem(1);
        Assert.AreEqual(1, inserted);
        field.EditBar.Popup.Close();
        ui.Settle();

        ui.Window.Down(UITest.CenterOf(none), PointerButton.Secondary);
        ui.Window.Up(UITest.CenterOf(none), PointerButton.Secondary);
        ui.Settle();
        Assert.IsFalse(MenuBehaviour.Of(none)?.IsOpen ?? false, "no entries, no menu");
        Assert.ThrowsExactly<InvalidOperationException>(() => Text("plain").EditMenu(menu => menu.Items));
    }
}
