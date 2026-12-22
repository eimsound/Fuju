using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Input;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>
/// What a <see cref="WindowInputObserver"/> hears: each input of the user's once, in the window that takes it, a popup
/// included, and nothing the program does.
/// </summary>
[TestClass]
public sealed class WindowInputObserverTests
{
    private static readonly WindowExtensionSlot<Watch> s_slot = new();

    /// <summary>Writes down what it hears, and watches the popups its window opens, each under its own name.</summary>
    private sealed class Watch(WindowHost host, string name, List<string> log) : WindowInputObserver
    {
        public override void OnPointer(in PointerEvent pointerEvent) => log.Add($"{name}: {pointerEvent.Kind}");

        public override void OnScroll(in ScrollEvent scrollEvent) => log.Add($"{name}: scroll{(scrollEvent.IsMomentum ? " momentum" : "")}");

        public override void OnPinch(in PinchEvent pinchEvent) => log.Add($"{name}: pinch {pinchEvent.Phase}");

        public override void OnKey(in KeyEvent keyEvent) => log.Add($"{name}: key {keyEvent.Kind} {keyEvent.Modifiers}");

        public override void OnTextInput() => log.Add($"{name}: text");

        public override void OnCompositionStarted() => log.Add($"{name}: composing");

        public override void OnCompositionEnded() => log.Add($"{name}: composed");

        public override void OnDrop(Node target, Point position) => log.Add($"{name}: drop on {target.TestIdentifier}");

        public override void OnAccessibilityAction(Node target, SemanticAction action) => log.Add($"{name}: {action} on {target.TestIdentifier}");

        public override void OnAfterLayout()
        {
            foreach (WindowHost popup in host.OpenPopupHosts)
                popup.GetOrCreateExtension(s_slot, h => new Watch(h, "popup", log));
        }
    }

    private static void Hears(List<string> log, Action act, params string[] expected)
    {
        log.Clear();
        act();
        CollectionAssert.AreEqual(expected, log, $"expected [{string.Join(", ", expected)}], heard [{string.Join(", ", log)}]");
    }

    [TestMethod]
    public void EveryInputIsHeardOnceBeforeItIsHandledAndNothingTheProgramDoesIs()
    {
        List<string> log = [];
        FakeTextField field = null!;
        ScrollViewNode view = null!;
        using var ui = UITest.Mount(() => Column(
            field = new FakeTextField(),
            Stack().Width(100).Height(30).TestId("target")
                .Clickable(() => log.Add("clicked"))
                .OnKeyDown(e =>
                {
                    log.Add("key handled");
                    e.Handled = true;
                })
                .OnPinch(_ => log.Add("pinched"))
                .OnDrop(_ => log.Add("dropped")),
            view = ScrollView(Stack().Width(100).Height(2000)).Height(100)
                .OnScroll(_ => log.Add("scrolled"), first: true)), new Size(300, 300));
        Node target = ui.FindByTestId("target");
        Point at = UITest.CenterOf(target);
        ui.Host.SetExtension(s_slot, new Watch(ui.Host, "window", log));

        Hears(log, () => ui.Window.Click(at), "window: Move", "window: Down", "window: Up", "clicked");
        target.Focus();
        Hears(log, () => ui.Window.Press(Key.Enter, KeyModifiers.Shift), "window: key Down Shift", "key handled", "window: key Up Shift");
        Hears(log, () => ui.Window.Pinch(new PinchEvent(PinchPhase.Started, at, 1)), "window: pinch Started", "pinched");
        Hears(log, () => ui.DropText(target, "x"), "window: drop on target", "dropped");
        Hears(log, () => ui.PerformAccessibilityAction(ui.AccessibleElementOf(target)!, SemanticAction.Click), "window: Click on target", "clicked");

        Point over = UITest.CenterOf(view);
        Hears(log, () => ui.Window.Scroll(over, 0, 10), "window: scroll", "scrolled");
        Hears(log, () => ui.Window.Scroll(new ScrollEvent(over, 0, 10) { IsPrecise = true, IsMomentum = true, Phase = ScrollPhase.Changed }),
            "window: scroll momentum", "scrolled");

        Hears(log, () => ui.Window.Type("a")); // The focused node takes no text: none was entered.
        field.Focus();
        Hears(log, () => ui.Window.Type("a"), "window: text");
        Hears(log, () => ui.Window.Events.OnTextCommand(TextCommand.DeleteBackward, false), "window: text"); // An on-screen keyboard's delete key.
        Hears(log, () => ui.Window.Events.OnTextCommand(TextCommand.Copy, false));
        Hears(log, () =>
        {
            ui.Window.CompositionUpdate("ni", 2, 0); // Some input methods say no start.
            ui.Window.CompositionUpdate("nih", 3, 0);
            ui.Window.Type("你");
            ui.Window.CompositionEnd();
        }, "window: composing", "window: text", "window: composed");

        // The program's own: only the composition that moving focus ends is the user's.
        ui.Window.CompositionStart();
        Hears(log, () => target.Focus(), "window: composed");
        Assert.IsGreaterThan(0f, view.ScrollOffset.Y, "the user's scrolls moved it");
        Hears(log, () => view.ScrollTo(0, 0));
        Assert.AreEqual(0f, view.ScrollOffset.Y);

        ui.Host.SetExtension(s_slot, null);
        Hears(log, () => ui.Window.Click(at), "clicked");
    }

    [TestMethod]
    public void APopupsInputIsHeardOnceInTheWindowThatTakesIt()
    {
        List<string> log = [];
        var open = new Signal<bool>(false);
        FakeTextField field = null!;
        using var ui = UITest.Mount(() => Column(
            Stack().Width(100).Height(30),
            ShowPopup(() => open.Value, () => field = new FakeTextField(),
                new PopupOptions { Margin = 10, Dismissed = () => open.Value = false })), new Size(300, 300));
        ui.Host.SetExtension(s_slot, new Watch(ui.Host, "window", log));
        open.Value = true;
        ui.RunUntilIdle();
        field.Focus();
        TestPopup popup = ui.Window.Popups[0];
        Point inside = new(20, 20), margin = new(3, 3);

        // The system gives the keyboard to the window that opened the popup; the popup takes it.
        Hears(log, () => ui.Window.Press(Key.Enter), "popup: key Down None", "popup: key Up None");
        Hears(log, () =>
        {
            ui.Window.CompositionStart();
            ui.Window.Type("x");
            ui.Window.CompositionEnd();
        }, "popup: composing", "popup: text", "popup: composed");

        // The margin around the content is the window's under it, which the pointer leaves for the content.
        Hears(log, () => popup.Click(inside), "popup: Move", "popup: Down", "popup: Up");
        Hears(log, () => popup.Move(margin), "window: Move");
        Hears(log, () => popup.Move(inside), "window: Leave", "popup: Move");

        // A press outside closes the popup and does nothing else, but the user pressed.
        Hears(log, () => ui.Window.Down(new Point(250, 250)), "window: Down");
        Assert.IsFalse(open.Value);
        Hears(log, () => ui.Window.Up(new Point(250, 250)), "window: Up");
    }

    /// <summary>Reads a signal when a composition is over.</summary>
    private sealed class Reader(Signal<int> signal) : WindowInputObserver
    {
        public override void OnCompositionEnded() => _ = signal.Value;
    }

    [TestMethod]
    public void ANativeFieldsTextAndCompositionsAreHeardOnceHoweverTheyEnd()
    {
        List<string> log = [];
        var text = new Signal<string>("ab");
        var shown = new Signal<bool>(true);
        var read = new Signal<int>(0);
        int bindingRuns = 0;
        TextEditorNode other = null!;
        using var ui = UITest.Mount(() => Column(
            Show(() => shown.Value, () => TextField(
                () =>
                {
                    bindingRuns++;
                    return text.Value;
                },
                value =>
                {
                    if (value != text.Value)
                        log.Add("edited");
                    text.Value = value;
                })),
            other = TextField("")), new Size(300, 300), new TestOptions { PaintsIntoSink = true, NativeTextFields = true });
        ui.Host.SetExtension(s_slot, new Watch(ui.Host, "window", log));
        ui.Host.SetExtension(new WindowExtensionSlot<Reader>(), new Reader(read));
        TestNativeTextField native = ui.Window.NativeTextFields[0];
        native.Focus();

        void Compose(string composed)
        {
            native.CompositionStart();
            native.CompositionUpdate("n");
            native.CompositionUpdate(composed);
        }

        void Set(string value)
        {
            text.Value = value;
            ui.RunUntilIdle();
        }

        Hears(log, () => native.Type("c"), "window: text", "edited");
        Hears(log, () => Set("x"));

        // Accepted, given up, emptied over a selection, and with an edit elsewhere in the field, which accepts it and
        // composes there.
        Hears(log, () =>
        {
            Compose("你");
            native.CompositionEnd();
        }, "window: composing", "window: text", "edited", "window: composed");
        Hears(log, () =>
        {
            Compose("");
            native.CompositionEnd();
        }, "window: composing", "window: composed");
        native.Select(0, 1);
        Hears(log, () =>
        {
            Compose("");
            native.CompositionEnd();
        }, "window: composing", "window: text", "edited", "window: composed");
        native.Select(1, 1);
        Hears(log, () =>
        {
            Compose("k");
            native.ReplaceText(0, 0, "m");
            native.CompositionEnd();
        }, "window: composing", "window: text", "edited", "window: text", "edited", "window: composed");

        // The application sets the text: what was composed is dropped, and the platform reports no end.
        Hears(log, () =>
        {
            Compose("k");
            Set("xyz");
        }, "window: composing", "window: composed");
        int runs = bindingRuns;
        read.Value++;
        ui.RunUntilIdle();
        Assert.AreEqual(runs, bindingRuns, "the binding does not follow what an observer read while it ran");

        // The focus is taken: what was composed is entered, whether the field says so then, later or not at all.
        foreach (bool commits in new[] { false, true })
        {
            native.CommitsCompositionOnBlur = commits;
            native.Focus();
            native.Select(3, 3);
            Hears(log, () =>
            {
                Compose("k");
                other.Focus();
            }, "window: composing", "window: text", "edited", "window: composed");
            Hears(log, () => native.ReplaceText(3, 1, "k"));
            Set("xyz");
        }

        // The field goes before the platform, which reported the loss of focus first, reports the end.
        native.Focus();
        Hears(log, () =>
        {
            Compose("k");
            native.Blur();
            shown.Value = false;
            ui.RunUntilIdle();
        }, "window: composing", "window: composed");
    }

    [TestMethod]
    public void AnEditMenusPickIsHeardOnce()
    {
        List<string> log = [];
        var text = new Signal<string>("one two three");
        TextEditorNode field = null!;
        using var ui = UITest.Mount(() => Column(
            Stack().Height(80),
            field = TextField(() => text.Value, value =>
            {
                log.Add("edited");
                text.Value = value;
            }).Width(200)), new Size(300, 250));
        ui.Host.SetExtension(s_slot, new Watch(ui.Host, "window", log));

        // Where the system shows the menu, no press of the pick reaches the window.
        ui.LongPress(field);
        IEditMenuSource menu = field.EditBar!;
        Hears(log, () => menu.Perform(TextCommand.Copy)); // It edits nothing.
        Hears(log, () => menu.Perform(TextCommand.Cut), "window: text", "edited");

        // A drawn menu's pick is the press on it.
        ui.LongPress(field);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(400));
        Hears(log, () => ui.Click(ui.FindByText("Cut")), "popup: Move", "popup: Down", "popup: Up", "edited");
    }

    /// <summary>Removes the window's <see cref="Watch"/> when it hears a key.</summary>
    private sealed class Remover(WindowHost host, List<string> log) : WindowInputObserver
    {
        public override void OnKey(in KeyEvent keyEvent)
        {
            log.Add($"remover: key {keyEvent.Kind}");
            host.SetExtension(s_slot, null);
        }
    }

    [TestMethod]
    public void AnObserverThatRemovesAnotherHearsEachInputOnceAndTheOtherNone()
    {
        List<string> log = [];
        using var ui = UITest.Mount(() => Stack(), new Size(100, 100));
        ui.Host.SetExtension(s_slot, new Watch(ui.Host, "removed", log));
        ui.Host.SetExtension(new WindowExtensionSlot<Remover>(), new Remover(ui.Host, log)); // The last added hears first.
        Hears(log, () => ui.Window.Press(Key.Enter), "remover: key Down", "remover: key Up");
    }

    /// <summary>Counts how often the window looks for the node at a point.</summary>
    private sealed class CountingNode : Component
    {
        public int HitTests;

        protected internal override Node? HitTestChildren(float lx, float ly)
        {
            HitTests++;
            return base.HitTestChildren(lx, ly);
        }

        protected override Node Build() => Stack().Width(200).Height(200);
    }

    private sealed class Counter : WindowInputObserver
    {
        public int Heard;

        public override void OnPointer(in PointerEvent pointerEvent) => Heard++;

        public override void OnScroll(in ScrollEvent scrollEvent) => Heard++;

        public override void OnPinch(in PinchEvent pinchEvent) => Heard++;

        public override void OnKey(in KeyEvent keyEvent) => Heard++;
    }

    [TestMethod]
    public void AnObserverCostsNoHitTestAndNoAllocation()
    {
        CountingNode content = null!;
        using var ui = UITest.Mount(() => content = new CountingNode(), new Size(200, 200));

        void Step(int i)
        {
            Point at = new(20 + (i % 2), 20);
            ui.Window.Move(at);
            ui.Window.Scroll(at, 0, 5);
            ui.Window.Pinch(new PinchEvent(PinchPhase.Changed, at, 1));
            ui.Window.Press(NamedKey.Shift);
        }

        int Count(Action act)
        {
            int before = content.HitTests;
            act();
            return content.HitTests - before;
        }

        Step(0);
        int alone = Count(() => Step(1));
        var observer = new Counter();
        ui.Host.SetExtension(new WindowExtensionSlot<Counter>(), observer);
        Assert.AreEqual(alone, Count(() => Step(0)), "the window looks for no node on the observer's behalf");
        Assert.AreEqual(5, observer.Heard, "a move, a scroll, a pinch, and a key down and up");
        Allocations.AssertNone(8, Step, "an observed move, scroll, pinch and key");
    }
}
