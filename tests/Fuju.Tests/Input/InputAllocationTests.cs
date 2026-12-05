using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Input;

/// <summary>Input events in steady state allocate nothing, measured as in <c>AllocationTests</c>.</summary>
[TestClass]
public sealed class InputAllocationTests
{
    private sealed class QuietTextField : Component, ITextInputTarget
    {
        public int Characters;

        public TextInputPurpose Purpose => TextInputPurpose.Text;

        public Rect CaretBounds => new(Characters % 50, 0, 1, 16);

        public void OnTextInput(ReadOnlySpan<char> text) => Characters += text.Length;

        public void OnCompositionStart()
        {
        }

        public void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength)
        {
        }

        public void OnCompositionEnd()
        {
        }

        protected override Node Build() => Stack().Width(100).Height(20);
    }

    [TestMethod]
    public void KeysTabActivationScrollTextAndCursorAllocateNothing()
    {
        int clicks = 0, keys = 0, scrolls = 0, shortcuts = 0;
        var field = new QuietTextField();
        StackLayout row = Stack().Width(80).Height(30).Clickable(() => { });
        StackLayout next = Stack().Width(80).Height(30).Clickable(() => { });
        using var ui = Harness.Open(() => Column(
                Button("One", () => clicks++),
                Button("Two", () => clicks++),
                field,
                Stack().Width(80).Height(80).Cursor(CursorShape.PointingHand).OnScroll(static e => e.Handled = e.DeltaY > 0),
                ScrollView(Column(row, next, Stack().Width(80).Height(100))).Height(40))
            .OnKeyDown(e => keys++)
            .OnScroll(_ => scrolls++)
            .Shortcut(new KeyChord('s', KeyModifiers.Primary), () => shortcuts++)
            .FocusScope());

        Point over = UITest.CenterOf(row);

        void Round()
        {
            ui.Host.Input.ClearFocus();
            ui.Window.Tab();
            ui.Window.Tab(); // On "Two".
            ui.Window.KeyDown(Key.Space);
            ui.Settle();
            ui.Window.KeyUp(Key.Space);
            ui.Window.Press(Key.Enter);
            ui.Window.Press('q');
            ui.Window.Press('s', KeyModifiers.Control);
            ui.Window.Tab(); // On the field.
            ui.Window.Type("abc");
            ui.Window.Events.OnCompositionUpdate("ka", 2, 0);
            ui.Window.Events.OnTextInput("か");
            ui.Window.Events.OnCompositionEnd();
            ui.Window.Tab(backward: true);
            ui.Window.Tab(backward: true); // On "One".
            ui.Window.Scroll(10, 130, 0, 3);
            ui.Window.Scroll(10, 130, 0, -3);
            ui.Window.Move(10, 130);
            // The wheel moves the next row under a pointer resting on a row, and back: hover follows the content.
            ui.Window.Move(over.X, over.Y);
            ui.Window.Scroll(over, 0, 30);
            ui.Settle();
            ui.Window.Scroll(over, 0, -30);
            ui.Settle();
            ui.Window.Move(390, 290);
            ui.Settle();
        }

        for (int i = 0; i < 3; i++)
            Round();

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 50; i++)
            Round();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Console.WriteLine("allocation: 50 rounds of keyboard, focus, text, scroll and cursor input: " + bytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + " bytes");
        Assert.AreEqual(0, bytes);
        Assert.AreEqual(106, clicks, "Space and Enter each clicked once per round.");
        Assert.IsGreaterThan(0, keys);
        Assert.AreEqual(53, shortcuts);
        Assert.AreEqual(53, scrolls, "Only the upward scroll is left unhandled by the inner node.");
        Assert.IsGreaterThan(0, field.Characters);
    }
}
