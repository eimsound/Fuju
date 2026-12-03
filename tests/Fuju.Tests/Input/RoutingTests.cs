using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Input;

[TestClass]
public sealed class ScrollRoutingTests
{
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

    [TestMethod]
    public void HandlersSeeTheWholeEvent()
    {
        ScrollEvent seen = default;
        Node? target = null;
        StackLayout box = Stack().Width(50).Height(50);
        using var ui = Harness.Open(() => Column(box).OnScroll(e =>
        {
            seen = e.Event;
            target = e.Target;
            Assert.AreEqual(ScrollPhase.Changed, e.Phase);
            Assert.IsTrue(e.IsMomentum);
            Assert.IsTrue(e.IsPrecise);
        }));
        var scroll = new ScrollEvent(new Point(10, 10), -3, 7.5f)
        {
            IsPrecise = true,
            Phase = ScrollPhase.Changed,
            IsMomentum = true,
            Modifiers = KeyModifiers.Shift,
        };
        ui.Window.Events.OnScroll(scroll);
        Assert.AreEqual(scroll, seen);
        Assert.AreSame(box, target);
    }

    [TestMethod]
    public void DisabledNodesAreSkippedButTheirEnabledAncestorsScroll()
    {
        var log = new List<string>();
        StackLayout disabled = Stack(Stack().Width(30).Height(30).OnScroll(_ => log.Add("child"))).OnScroll(_ => log.Add("disabled")).Enabled(false);
        using var ui = Harness.Open(() => Column(disabled).OnScroll(_ => log.Add("scroller")));
        ui.Window.Scroll(10, 10, 0, 5);
        CollectionAssert.AreEqual(new[] { "scroller" }, log);
    }
}

[TestClass]
public sealed class TextInputRoutingTests
{
    [TestMethod]
    public void TextGoesToTheFocusedTextTargetAndNowhereElse()
    {
        var field = new FakeTextField();
        using var ui = Harness.Open(() => Column(field, Button("b", () => { })));

        ui.Window.Type("ignored");
        Assert.AreEqual("", field.Committed);

        Assert.IsTrue(field.Focus(), "A text target is focusable without .Focusable().");
        ui.Window.Type("hé");
        ui.Window.Type("llo");
        Assert.AreEqual("héllo", field.Committed);

        ui.Window.Tab();
        ui.Window.Type("x");
        Assert.AreEqual("héllo", field.Committed);
    }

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
    public void CompositionsArriveInOrderAndAcceptedTextComesBeforeTheEnd()
    {
        var field = new FakeTextField();
        using var ui = Harness.Open(() => Column(field));
        field.Focus();

        ui.Window.Events.OnCompositionStart();
        ui.Window.Events.OnCompositionUpdate("ni", 2, 0);
        ui.Window.Events.OnCompositionUpdate("你", 0, 1);
        Assert.IsTrue(ui.Host.Input.IsComposing);
        ui.Window.Events.OnTextInput("你");
        ui.Window.Events.OnCompositionEnd();
        CollectionAssert.AreEqual(new[] { "start", "update ni 2+0", "update 你 0+1", "text 你", "end" }, field.Log);
        Assert.IsFalse(ui.Host.Input.IsComposing);
        Assert.AreEqual("你", field.Committed);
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

    [TestMethod]
    public void ACaretThatMovesWithTheLayoutIsReportedAfterTheFrame()
    {
        var width = new Signal<float>(40);
        var field = new FakeTextField();
        using var ui = Harness.Open(() => Row(Stack().Width(() => width.Value), field));
        field.Focus();
        Assert.AreEqual(44, ui.Window.TextInput.CaretBounds.X);
        width.Value = 100;
        ui.Settle();
        Assert.AreEqual(104, ui.Window.TextInput.CaretBounds.X);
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
    public void ABoundCursorUpdatesWhileHovered()
    {
        var busy = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(Stack().Width(50).Height(50).Cursor(() => busy.Value ? CursorShape.Progress : CursorShape.Crosshair)));
        ui.Window.Move(10, 10);
        Assert.AreEqual(CursorShape.Crosshair, ui.Window.Cursor);
        busy.Value = true;
        ui.Settle();
        Assert.AreEqual(CursorShape.Progress, ui.Window.Cursor);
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

    [TestMethod]
    public void DisabledNodesCursorsAreIgnored()
    {
        var enabled = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(Stack().Width(50).Height(50).Cursor(CursorShape.PointingHand).Enabled(() => enabled.Value)).Cursor(CursorShape.Crosshair));
        ui.Window.Move(10, 10);
        Assert.AreEqual(CursorShape.Crosshair, ui.Window.Cursor);
        enabled.Value = true;
        ui.Settle();
        Assert.AreEqual(CursorShape.PointingHand, ui.Window.Cursor, "Enabling it while hovered applies its cursor.");
    }

    [TestMethod]
    public void TheButtonShowsTheArrowEvenInsideATextArea()
    {
        using var ui = Harness.Open(() => Column(Button("OK", () => { })).Cursor(CursorShape.Text));
        Point over = UITest.CenterOf(ui.One<StackLayout>());
        ui.Window.Move(over.X, over.Y);
        Assert.AreEqual(CursorShape.Arrow, ui.Window.Cursor);
        ui.Window.Move(300, 280);
        Assert.AreEqual(CursorShape.Text, ui.Window.Cursor);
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

    [TestMethod]
    public void TheDefaultsLetAPlatformIgnoreTheNewMembers()
    {
        IPlatform platform = new MinimalPlatform();
        Assert.IsNull(platform.Clipboard);
        Assert.AreEqual(KeyModifiers.Control, platform.PrimaryModifier);
        WindowHost host = WindowHost.Open(platform, new Window("Test", () => Column(Button("b", () => { }))));
        Assert.IsTrue(host.IsFocused, "A window that does not report focus counts as focused.");
        MinimalWindow window = ((MinimalPlatform)platform).Window!;
        IPlatformWindow asContract = window;
        asContract.SetCursor(CursorShape.Text);
        asContract.SetTextInput(new TextInputState(true, default, TextInputPurpose.Text));
        IWindowEvents events = new MinimalEvents();
        Assert.IsFalse(events.OnKey(default));
        events.OnTextInput("x");
        events.OnScroll(default);
        events.OnFocusChanged(false);
        host.Close();
    }

    private sealed class MinimalPlatform : IPlatform
    {
        public MinimalWindow? Window;

        public Fuju.Typography.ITextSystem TextSystem { get; } = new TestTextSystem();

        public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events) => Window = new MinimalWindow(events);

        public void Run(Action onReady) => onReady();

        public void Quit()
        {
        }

        public void Post(Action action) => action();
    }

    private sealed class MinimalWindow(IWindowEvents events) : IPlatformWindow
    {
        public Size Size => new(100, 100);

        public float Scale => 1;

        public PixelSize PixelSize => new(100, 100);

        public Fuju.Graphics.IRenderer Renderer { get; } = new TestRenderer(4096);

        public void RequestFrame()
        {
        }

        public void Close() => events.OnClosed();

        public void Dispose()
        {
        }
    }

    private sealed class MinimalEvents : IWindowEvents
    {
        public void OnFrame(TimeSpan timestamp)
        {
        }

        public void OnResize(Size size, float scale)
        {
        }

        public void OnPointer(in PointerEvent pointerEvent)
        {
        }

        public void OnCloseRequested()
        {
        }

        public void OnClosed()
        {
        }
    }
}
