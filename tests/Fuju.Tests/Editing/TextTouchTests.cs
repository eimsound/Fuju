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
    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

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
    public void ALongPressSelectsTheWordAndOpensTheEditMenu()
    {
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(() => Column(field = TextField("hello world").Width(200)), width: 300, height: 200);
        Rect box = field.BoundsInWindow;
        var at = new Point(box.X + field.ResolvedPadding.Left + (8 * 7), box.Y + (box.Height / 2));

        Touch(ui.Window, PointerEventKind.Down, at);
        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        ui.Pump();
        Assert.IsTrue(field.IsFocused);
        Assert.AreEqual((6, 11), field.Selection, "the word under the finger");
        Assert.HasCount(1, ui.Window.Popups, "the edit menu");
        Rect anchor = ui.Window.Popups[0].Request.Anchor;
        Assert.IsGreaterThanOrEqualTo(UITest.CenterOf(field.Handles!.Value.End).Y, anchor.Y, "the menu opens below the handles, which it leaves free");
        Assert.IsLessThan(box.Bottom + 40, anchor.Y, "and no lower");
        Touch(ui.Window, PointerEventKind.Up, at);
        ui.Settle();
        Assert.AreEqual((6, 11), field.Selection, "lifting the finger keeps the selection");

        MenuEntry[] items = MenuBehaviour.Of(field)!.Items;
        CollectionAssert.AreEqual(new[] { "Cut", "Copy", "Paste", "Undo", "Select All" }, items.Select(i => i.Text).ToArray());
        Assert.IsTrue(items[1].IsEnabled!(), "Copy, with a selection");
        Assert.IsFalse(items[3].IsEnabled!(), "Undo, with nothing to undo");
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
        ui.Settle();
        Assert.AreEqual((6, 11), field.Selection);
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
        Assert.AreEqual((6, 17), field.Selection, "the press reached the handle through the open edit menu");
        Assert.AreEqual(0, scroll.ScrollOffset.Y, "the drag moved the handle, not the page");

        // A handle never passes the other: dragged far to the start, the end keeps one character.
        Touch(ui.Window, PointerEventKind.Move, new Point(box.X, grab.Y));
        Assert.AreEqual((6, 7), field.Selection);
        Touch(ui.Window, PointerEventKind.Up, new Point(box.X, grab.Y));
        ui.Settle();
        Assert.IsTrue(MenuBehaviour.Of(field)!.IsOpen, "the edit menu comes back when the handle is let go");
        Assert.IsTrue(field.IsFocused, "and the box keeps focus");

        // A key press is not a finger: the handles go.
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Settle();
        Assert.IsNull(field.Handles);
    }

    [TestMethod]
    public void ASecondaryClickOpensTheEditMenuAndAnApplicationsOwnMenuReplacesIt()
    {
        TextEditorNode plain = null!, custom = null!;
        int chosen = 0;
        using Harness ui = Harness.Open(() => Column(
            plain = TextField("hello"),
            custom = TextField("world").ContextMenu(MenuFlyoutItem("Mine", () => chosen++))));

        Point centre = UITest.CenterOf(plain);
        ui.Window.Pointer(new PointerEvent(PointerEventKind.Down, centre, PointerButton.Secondary));
        ui.Window.Pointer(new PointerEvent(PointerEventKind.Up, centre, PointerButton.Secondary));
        ui.Settle();
        Assert.IsTrue(plain.IsFocused);
        Assert.HasCount(1, ui.Window.Popups);
        Assert.IsFalse(MenuBehaviour.Of(plain)!.Items[1].IsEnabled!(), "Copy, with no selection");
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
}
