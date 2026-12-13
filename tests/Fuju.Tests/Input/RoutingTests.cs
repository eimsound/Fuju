using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Input;

[TestClass]
public sealed class ScrollRoutingTests
{
    [TestMethod]
    public void PointerAndScrollEventsSayWhenTheyHappenedAndAGesturesEndHowFastItWasGoing()
    {
        var moves = new List<TimeSpan>();
        var scrolls = new List<(ScrollPhase Phase, TimeSpan Time, Point Velocity)>();
        using var ui = Harness.Open(() => Stack().Width(200).Height(200)
            .OnPointerMoved(e => moves.Add(e.Timestamp))
            .OnScroll(e => scrolls.Add((e.Phase, e.Timestamp, e.Velocity))));
        var at = new Point(50, 50);

        ui.Window.Move(50, 50);
        ui.Window.Wait(TimeSpan.FromMilliseconds(500)); // No animation runs: the time still advances.
        ui.Window.Move(60, 50);
        Assert.AreEqual(TimeSpan.FromMilliseconds(500), moves[^1] - moves[0]);

        ui.Window.Scroll(new ScrollEvent(at, 0, 0) { IsPrecise = true, Phase = ScrollPhase.Began });
        for (int i = 0; i < 3; i++)
        {
            ui.Window.Wait(TimeSpan.FromMilliseconds(10));
            ui.Window.Scroll(new ScrollEvent(at, 0, 5) { IsPrecise = true, Phase = ScrollPhase.Changed });
        }

        ui.Window.Scroll(new ScrollEvent(at, 0, 0) { IsPrecise = true, Phase = ScrollPhase.Ended });
        Assert.AreEqual(TimeSpan.FromMilliseconds(30), scrolls[^1].Time - scrolls[0].Time);
        Assert.AreEqual(500f, scrolls[^1].Velocity.Y, 0.5f, "15 in 30 ms: a flick");
        Assert.AreEqual(0f, scrolls[^1].Velocity.X);
    }

    [TestMethod]
    public void ScrollingGoesToTheNodeUnderThePointerAndBubblesUntilHandled()
    {
        var log = new List<string>();
        StackLayout inner = Stack().Width(50).Height(50).OnScroll(e => log.Add("inner " + e.DeltaY.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        StackLayout list = Stack(inner).Padding(10).OnScroll(e =>
        {
            log.Add("list");
            e.Handled = true;
        });
        using var ui = Harness.Open(() => Column(list).OnScroll(_ => log.Add("root")));

        ui.Window.Scroll(20, 20, 0, 12);
        CollectionAssert.AreEqual(new[] { "inner 12", "list" }, log);

        log.Clear();
        ui.Window.Scroll(5, 5, 0, 1);
        CollectionAssert.AreEqual(new[] { "list" }, log, "Over the padding only the list is hit.");

        log.Clear();
        ui.Window.Scroll(300, 250, 0, 1);
        CollectionAssert.AreEqual(new[] { "root" }, log);
    }
}

[TestClass]
public sealed class TextInputRoutingTests
{
    [TestMethod]
    public void TextCommandsRouteToFocusedMainOrPopupTargetAndReturnFalseWhenUnfocused()
    {
        var main = new FakeTextField();
        FakeTextField? inPopup = null;
        var open = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(
            main,
            Button("other", () => { }),
            ShowPopup(() => open.Value, () => inPopup = new FakeTextField())));

        Assert.IsFalse(ui.Window.Events.OnTextCommand(TextCommand.MoveWordRight, false),
            "unfocused window must return false");

        Assert.IsTrue(main.Focus());
        Assert.IsTrue(ui.Window.Events.OnTextCommand(TextCommand.MoveWordRight, true));
        Assert.HasCount(1, main.Commands);
        Assert.AreEqual((TextCommand.MoveWordRight, true), main.Commands[0]);

        ui.Window.Tab(); // Moves focus to non-text Button.
        Assert.IsFalse(ui.Window.Events.OnTextCommand(TextCommand.DeleteBackward, false));

        open.Value = true;
        ui.Settle();
        Assert.IsNotNull(inPopup);
        Assert.IsTrue(inPopup.Focus());
        Assert.IsTrue(ui.Window.Events.OnTextCommand(TextCommand.DeleteBackward, false));
        Assert.HasCount(1, main.Commands, "popup focus routes commands to popup instead of main window");
        Assert.HasCount(1, inPopup.Commands);
        Assert.AreEqual((TextCommand.DeleteBackward, false), inPopup.Commands[0]);
    }

    [TestMethod]
    public void AnUpdateWithoutAStartStartsTheCompositionAndMovingFocusCancelsIt()
    {
        var field = new FakeTextField();
        using var ui = Harness.Open(() => Column(field, Button("b", () => { })));
        field.Focus();

        ui.Window.Events.OnCompositionUpdate("´", 1, 0);
        ui.Window.Tab();
        CollectionAssert.AreEqual(new[] { "start", "update ´ 1+0", "end" }, field.Log);
        Assert.IsNull(field.Composition);
        Assert.IsFalse(ui.Host.Input.IsComposing);
    }

    [TestMethod]
    public void ThePlatformLearnsWhereTheCaretIsAndWhenTextInputStops()
    {
        var field = new FakeTextField { Purpose = TextInputPurpose.Email };
        using var ui = Harness.Open(() => Column(Stack().Height(30), Row(Stack().Width(40), field)));
        Assert.IsFalse(ui.Window.TextInput.IsActive);
        int changes = ui.Window.TextInputChanges;

        field.Focus();
        Assert.AreEqual(new TextInputState(true, new Rect(44, 32, 1, 16), TextInputPurpose.Email), ui.Window.TextInput);

        // The caret moves: the next frame reports it; an unchanged caret is not reported again.
        field.CaretBounds = new Rect(30, 2, 1, 16);
        ui.Host.Input.AfterFrame();
        Assert.AreEqual(new Rect(70, 32, 1, 16), ui.Window.TextInput.CaretBounds);
        int afterMove = ui.Window.TextInputChanges;
        ui.Host.Input.AfterFrame();
        Assert.AreEqual(afterMove, ui.Window.TextInputChanges);
        Assert.AreEqual(changes + 2, afterMove);

        ui.Window.Click(300, 250);
        Assert.AreEqual(TextInputState.Inactive, ui.Window.TextInput);
    }
}

[TestClass]
public sealed class CursorTests
{
    [TestMethod]
    public void TheCursorFollowsTheHoveredNodeAndItsAncestors()
    {
        TextNode label = Text("link");
        StackLayout link = Stack(label).Padding(10).Cursor(CursorShape.PointingHand);
        StackLayout field = Stack().Width(50).Height(50).Cursor(CursorShape.Text);
        using var ui = Harness.Open(() => Column(link, field, Stack().Width(50).Height(50)));
        Assert.AreEqual(0, ui.Window.CursorChanges, "The platform starts with the arrow.");

        Point overLabel = UITest.CenterOf(label);
        ui.Window.Move(overLabel.X, overLabel.Y);
        Assert.AreEqual(CursorShape.PointingHand, ui.Window.Cursor, "Inherited from the ancestor.");
        Point overField = UITest.CenterOf(field);
        ui.Window.Move(overField.X, overField.Y);
        Assert.AreEqual(CursorShape.Text, ui.Window.Cursor);
        ui.Window.Move(overField.X + 1, overField.Y);
        Assert.AreEqual(2, ui.Window.CursorChanges, "Only changes are sent.");
        ui.Window.Move(300, 280);
        Assert.AreEqual(CursorShape.Arrow, ui.Window.Cursor);
    }

    [TestMethod]
    public void ACapturedPointerKeepsTheCursorOfTheNodeThatCapturedIt()
    {
        StackLayout handle = Stack().Width(20).Height(20).Cursor(CursorShape.ResizeLeftRight);
        using var ui = Harness.Open(() => Column(handle, Stack().Width(50).Height(50).Cursor(CursorShape.Text)));
        ui.Window.Move(10, 10);
        ui.Window.Down(10, 10);
        ui.Window.Move(10, 40);
        Assert.AreEqual(CursorShape.ResizeLeftRight, ui.Window.Cursor);
        ui.Window.Up(10, 40);
        Assert.AreEqual(CursorShape.Text, ui.Window.Cursor);
    }

    [TestMethod]
    public void ACursorChosenByAConditionUpdatesWhileHovered()
    {
        var dragging = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(
            Stack().Width(50).Height(50).Cursor(() => dragging.Value, CursorShape.Grabbing, CursorShape.Grab),
            Stack().Width(50).Height(50).Cursor(() => dragging.Value, CursorShape.Progress)));
        ui.Window.Move(10, 10);
        Assert.AreEqual(CursorShape.Grab, ui.Window.Cursor);
        dragging.Value = true;
        ui.Settle();
        Assert.AreEqual(CursorShape.Grabbing, ui.Window.Cursor);
        ui.Window.Move(10, 60);
        Assert.AreEqual(CursorShape.Progress, ui.Window.Cursor);
        dragging.Value = false;
        ui.Settle();
        Assert.AreEqual(CursorShape.Arrow, ui.Window.Cursor, "The arrow by default.");
    }
}

[TestClass]
public sealed class PlatformContractTests
{
    [TestMethod]
    public void ACancelledPointerEndsThePressWithoutAClick()
    {
        int clicks = 0;
        using var ui = Harness.Open(() => Column(Stack().Width(50).Height(50).Clickable(() => clicks++)));
        ui.Window.Down(10, 10);
        ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Cancel, new Point(10, 10), PointerButton.None) { PointerType = PointerType.Touch });
        ui.Window.Up(10, 10);
        Assert.AreEqual(0, clicks);
    }
}
