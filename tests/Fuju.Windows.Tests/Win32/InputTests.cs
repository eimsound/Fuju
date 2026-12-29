using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;
using static Fuju.Windows.Tests.Support.NativeWindows;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// Keyboard, text input, input methods, scrolling and pointer input on a real window and the real message
/// loop.
/// </summary>
/// <remarks>
/// Messages are sent or posted to the window itself, as the system would deliver them; nothing is typed into
/// the user's session and the window never takes the focus (it opens with <see cref="WindowOptions.ShowInactive"/>,
/// and focus is simulated with <c>WM_SETFOCUS</c> and <c>WM_KILLFOCUS</c>). Modifier states are set on the test's
/// own UI thread with <c>SetKeyboardState</c>, which changes what <c>GetKeyState</c> reports on that thread only.
/// Input method compositions are scripted through <see cref="ScriptedInputMethod"/>: a real input method only
/// runs for the window that has the focus.
/// </remarks>
[TestClass]
public sealed unsafe class InputTests
{
    /// <summary>Opens a small inactive window, runs <paramref name="body"/> in the event loop, then <paramref name="after"/> once the posted messages have been handled, and closes the window.</summary>
    private static InputRecorder WithWindow(Action<Win32Window, InputRecorder, WindowsPlatform> body,
        Action<Win32Window, InputRecorder>? after = null, InputMethodContext? inputMethod = null, bool usKeyboard = false,
        bool singleThreadedApartment = false)
    {
        InteractiveSession.Require();
        InputRecorder events = new();
        Action<Action> run = singleThreadedApartment ? static body => StaThread.Run(body) : static body => UiThread.Run(body);
        run(() =>
        {
            using UsKeyboardScope? layout = usKeyboard ? new UsKeyboardScope() : null;
            using WindowsPlatform platform = new();
            if (inputMethod is not null)
                platform.InputMethod = inputMethod;
            Win32Window? window = null;
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(WindowTests.SmallWindow, events);
                SetKeys([]);
                body(window, events, platform);
                // Several hops through the queue: characters TranslateMessage queues while a posted key is
                // dispatched come after it, and a test may post more messages from a Later step.
                Later(platform, () =>
                {
                    try
                    {
                        after?.Invoke(window, events);
                    }
                    finally
                    {
                        SetKeys([]);
                        window.Close();
                    }
                }, hops: 16);
            });
            window!.Dispose();
        });
        return events;
    }

    /// <summary>Runs an action after <paramref name="hops"/> trips through the UI thread's message queue.</summary>
    private static void Later(WindowsPlatform platform, Action action, int hops = 3)
    {
        if (hops <= 1)
            platform.Post(action);
        else
            platform.Post(() => Later(platform, action, hops - 1));
    }

    private static nint Send(Win32Window window, uint message, nint wParam, nint lParam) => SendMessageW(window.NativeWindow, message, wParam, lParam);

    private static void Post(Win32Window window, uint message, nint wParam, nint lParam) => PostMessageW(window.NativeWindow, message, wParam, lParam);

    private static void KeyDown(Win32Window window, int virtualKey, int scanCode, bool extended = false, bool repeat = false) =>
        Send(window, WM_KEYDOWN, virtualKey, KeyLParam(scanCode, extended, repeat));

    private static void KeyUp(Win32Window window, int virtualKey, int scanCode, bool extended = false) =>
        Send(window, WM_KEYUP, virtualKey, KeyLParam(scanCode, extended, up: true));

    private static TextInputState TextAt(float x, float y) => new(true, new Rect(x, y, 1, 16), TextInputPurpose.Text);

    // ---- Keys ----

    [TestMethod]
    public void KeyMessagesBecomeKeyEventsWithCodesKeysModifiersAndRepeats()
    {
        InputRecorder events = WithWindow((window, _, _) =>
        {
            KeyDown(window, 'A', 0x1E);
            KeyDown(window, 'A', 0x1E, repeat: true);
            KeyUp(window, 'A', 0x1E);
            SetKeys([User32.VK_SHIFT, User32.VK_LSHIFT]);
            KeyDown(window, '1', 0x02);
            KeyUp(window, '1', 0x02);
            SetKeys([User32.VK_CONTROL, User32.VK_LCONTROL]);
            KeyDown(window, 'C', 0x2E);
            KeyUp(window, 'C', 0x2E);
            SetKeys([User32.VK_CONTROL, User32.VK_LCONTROL, User32.VK_SHIFT, User32.VK_LSHIFT]);
            KeyDown(window, 'Z', 0x2C);
            KeyUp(window, 'Z', 0x2C);
            SetKeys([]);
            KeyDown(window, User32.VK_RETURN, 0x1C, extended: true); // The keypad's Enter.
            KeyUp(window, User32.VK_RETURN, 0x1C, extended: true);
            KeyDown(window, User32.VK_LEFT, 0x4B, extended: true);
            KeyUp(window, User32.VK_LEFT, 0x4B, extended: true);
            KeyDown(window, User32.VK_F1 + 4, 0x3F);
            KeyUp(window, User32.VK_F1 + 4, 0x3F);
            KeyDown(window, User32.VK_SPACE, 0x39);
            KeyUp(window, User32.VK_SPACE, 0x39);
            SetKeys([], [User32.VK_NUMLOCK]);
            KeyDown(window, User32.VK_NUMPAD0 + 1, 0x4F);
            KeyUp(window, User32.VK_NUMPAD0 + 1, 0x4F);
            SetKeys([]);
            KeyUp(window, 'Q', 0x10); // A release whose press the window never saw: dropped.
            KeyDown(window, 'X', 0x2D, repeat: true); // Held since before: a new press.
            KeyUp(window, 'X', 0x2D);
        }, usKeyboard: true);

        KeyEvent[] expected =
        [
            new(KeyEventKind.Down, KeyCode.KeyA, 'a', KeyModifiers.None),
            new(KeyEventKind.Down, KeyCode.KeyA, 'a', KeyModifiers.None, IsRepeat: true),
            new(KeyEventKind.Up, KeyCode.KeyA, 'a', KeyModifiers.None),
            new(KeyEventKind.Down, KeyCode.Digit1, '!', KeyModifiers.Shift),
            new(KeyEventKind.Up, KeyCode.Digit1, '!', KeyModifiers.Shift),
            new(KeyEventKind.Down, KeyCode.KeyC, 'c', KeyModifiers.Control),
            new(KeyEventKind.Up, KeyCode.KeyC, 'c', KeyModifiers.Control),
            new(KeyEventKind.Down, KeyCode.KeyZ, 'Z', KeyModifiers.Control | KeyModifiers.Shift),
            new(KeyEventKind.Up, KeyCode.KeyZ, 'Z', KeyModifiers.Control | KeyModifiers.Shift),
            new(KeyEventKind.Down, KeyCode.NumpadEnter, Key.Enter, KeyModifiers.None),
            new(KeyEventKind.Up, KeyCode.NumpadEnter, Key.Enter, KeyModifiers.None),
            new(KeyEventKind.Down, KeyCode.ArrowLeft, NamedKey.ArrowLeft, KeyModifiers.None),
            new(KeyEventKind.Up, KeyCode.ArrowLeft, NamedKey.ArrowLeft, KeyModifiers.None),
            new(KeyEventKind.Down, KeyCode.F5, NamedKey.F5, KeyModifiers.None),
            new(KeyEventKind.Up, KeyCode.F5, NamedKey.F5, KeyModifiers.None),
            new(KeyEventKind.Down, KeyCode.Space, Key.Space, KeyModifiers.None),
            new(KeyEventKind.Up, KeyCode.Space, Key.Space, KeyModifiers.None),
            new(KeyEventKind.Down, KeyCode.Numpad1, '1', KeyModifiers.NumLock),
            new(KeyEventKind.Up, KeyCode.Numpad1, '1', KeyModifiers.NumLock),
            new(KeyEventKind.Down, KeyCode.KeyX, 'x', KeyModifiers.None),
            new(KeyEventKind.Up, KeyCode.KeyX, 'x', KeyModifiers.None),
        ];
        CollectionAssert.AreEqual(expected, events.Keys);
    }

    [TestMethod]
    public void SystemKeysAreReportedAndUnhandledOnesKeepTheirSystemMeaning()
    {
        nint menuModeResult = -1;
        InputRecorder events = WithWindow((window, _, _) =>
        {
            SetKeys([User32.VK_MENU, User32.VK_LMENU]);
            Send(window, WM_SYSKEYDOWN, User32.VK_F1 + 3, KeyLParam(0x3E, alt: true));
            Send(window, WM_SYSKEYUP, User32.VK_F1 + 3, KeyLParam(0x3E, alt: true, up: true));
            SetKeys([]);
            // F10 is a system key too.
            Send(window, WM_SYSKEYDOWN, User32.VK_F10, KeyLParam(0x44));
            Send(window, WM_SYSKEYUP, User32.VK_F10, KeyLParam(0x44, up: true));
            // Alt or F10 alone would enter a menu bar's menu mode: suppressed (this call would not return until
            // a key or click ended the mode otherwise).
            menuModeResult = Send(window, User32.WM_SYSCOMMAND, User32.SC_KEYMENU, 0);
            // An Alt+letter character is not text and does not beep.
            window.SetTextInput(TextAt(10, 10));
            Send(window, WM_SYSCHAR, 'x', KeyLParam(0x2D, alt: true));
        });

        Assert.AreEqual((nint)0, menuModeResult);
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.F4, NamedKey.F4, KeyModifiers.Alt), events.Keys[0]);
        Assert.IsTrue(events.Keys.Exists(k => k.Code == KeyCode.F10 && k.Kind == KeyEventKind.Down && k.Key == NamedKey.F10));
        Assert.IsEmpty(events.Text);
    }

    // ---- Text ----

    [TestMethod]
    public void PressesGoToTheCoreFirstAndOnlyUnhandledOnesBecomeText()
    {
        // Posted, so that the message loop's TranslateMessage produces the characters as it does for typing.
        InputRecorder events = WithWindow((window, events, platform) =>
        {
            // One press at a time, as typing arrives: the characters TranslateMessage posts for a press are
            // retrieved before the next input message.
            void Press(int virtualKey, int scanCode, Action? next)
            {
                Post(window, WM_KEYDOWN, virtualKey, KeyLParam(scanCode));
                if (next is not null)
                    platform.Post(() => platform.Post(next)); // After the press's characters.
            }

            Press('A', 0x1E, () => // Text input is off: a press is only a press.
            {
                window.SetTextInput(TextAt(10, 10));
                events.Handle = k => k.Code == KeyCode.KeyB;
                Press('A', 0x1E, () =>
                    Press('B', 0x30, () => // Handled: its character is removed from the queue.
                        Press(User32.VK_BACK, 0x0E, () => // A control character: the core's key, not text.
                            Press(User32.VK_SPACE, 0x39, null))));
            });
        }, usKeyboard: true);

        Assert.HasCount(5, events.Keys, string.Join(" | ", events.Log));
        CollectionAssert.AreEqual(new[] { "text a", "text  " }, events.Text, string.Join(" | ", events.Log));
    }

    [TestMethod]
    public void TheCharacterOfAHandledPressIsDroppedEvenWhenItArrivesAfterThePress()
    {
        // A Text Services Framework input method's message hook can take a press's WM_CHAR out of the queue while
        // the press is handled and post it again afterwards; here the character simply arrives late.
        InputRecorder events = WithWindow((window, events, _) =>
        {
            window.SetTextInput(TextAt(10, 10));
            events.Handle = k => k.Code == KeyCode.KeyB;
            nint b = KeyLParam(0x30);
            Send(window, WM_KEYDOWN, 'B', b); // Handled, with nothing queued yet.
            Send(window, WM_CHAR, 'b', b);
            Send(window, WM_KEYUP, 'B', KeyLParam(0x30, up: true));
            Send(window, WM_CHAR, 'b', b); // Still before the next press.
            nint c = KeyLParam(0x2E);
            Send(window, WM_KEYDOWN, 'C', c); // Not handled: its character is text.
            Send(window, WM_CHAR, 'c', c);
            Send(window, WM_KEYDOWN, 'B', b); // Handled again, and then not:
            events.Handle = null;
            Send(window, WM_KEYDOWN, 'B', KeyLParam(0x30, repeat: true));
            Send(window, WM_CHAR, 'b', KeyLParam(0x30, repeat: true));
        });

        CollectionAssert.AreEqual(new[] { "text c", "text b" }, events.Text, string.Join(" | ", events.Log));
    }

    [TestMethod]
    public void CharactersAreJoinedIntoScalarsAndControlCharactersAreLeftOut()
    {
        nint unicharSupport = 0;
        InputRecorder events = WithWindow((window, _, _) =>
        {
            Send(window, WM_CHAR, 'x', 0); // Inactive: no text.
            window.SetTextInput(TextAt(10, 10));
            Send(window, WM_CHAR, 'é', 0);
            Send(window, WM_CHAR, 0xD83C, 0);
            Send(window, WM_CHAR, 0xDF0D, 0);
            Send(window, WM_CHAR, 0xDF0D, 0); // Half a pair.
            Send(window, WM_CHAR, '\r', 0);
            Send(window, WM_CHAR, 0x03, 0); // Control+C.
            unicharSupport = Send(window, WM_UNICHAR, 0xFFFF, 0);
            Send(window, WM_UNICHAR, 0x1F600, 0);
        });

        Assert.AreEqual((nint)1, unicharSupport, "the window says it takes WM_UNICHAR");
        CollectionAssert.AreEqual(new[] { "text é", "text 🌍", "text 😀" }, events.Text);
    }

    // ---- Input methods ----

    [TestMethod]
    public void InputMethodCompositionsFollowTheContract()
    {
        ScriptedInputMethod ime = new();
        InputRecorder events = WithWindow((window, events, _) =>
        {
            Send(window, WM_SETFOCUS, 0, 0);
            window.SetTextInput(TextAt(20, 10));

            // Pinyin: a reading, then candidates, then the choice.
            Send(window, Imm32.WM_IME_STARTCOMPOSITION, 0, 0);
            ime.Composition = "ni";
            ime.CursorPosition = 2;
            Send(window, Imm32.WM_IME_COMPOSITION, 'i', (nint)(Imm32.GCS_COMPSTR | Imm32.GCS_CURSORPOS));
            ime.Composition = "你好";
            ime.Attributes = [Imm32.ATTR_TARGET_CONVERTED, 2];
            Send(window, Imm32.WM_IME_COMPOSITION, 0, (nint)(Imm32.GCS_COMPSTR | Imm32.GCS_COMPATTR | Imm32.GCS_CURSORPOS));
            ime.Result = "你好";
            ime.Composition = "";
            ime.Attributes = [];
            Send(window, Imm32.WM_IME_COMPOSITION, 0, (nint)Imm32.GCS_RESULTSTR);
            Send(window, Imm32.WM_IME_ENDCOMPOSITION, 0, 0);

            // Japanese: part of the composition is committed and the rest goes on.
            Send(window, Imm32.WM_IME_STARTCOMPOSITION, 0, 0);
            ime.Composition = "かんじ";
            ime.CursorPosition = 3;
            Send(window, Imm32.WM_IME_COMPOSITION, 0, (nint)(Imm32.GCS_COMPSTR | Imm32.GCS_CURSORPOS));
            ime.Result = "漢";
            ime.Composition = "じ";
            ime.CursorPosition = 1;
            Send(window, Imm32.WM_IME_COMPOSITION, 0, (nint)(Imm32.GCS_RESULTSTR | Imm32.GCS_COMPSTR | Imm32.GCS_CURSORPOS));
            // Cancelled: the composition is emptied, then ended.
            ime.Composition = "";
            Send(window, Imm32.WM_IME_COMPOSITION, 0, (nint)Imm32.GCS_COMPSTR);
            Send(window, Imm32.WM_IME_ENDCOMPOSITION, 0, 0);

            // An input method that commits without composing (a symbol picker, say).
            ime.Result = "→";
            Send(window, Imm32.WM_IME_COMPOSITION, 0, (nint)Imm32.GCS_RESULTSTR);
            Send(window, Imm32.WM_IME_CHAR, '→', 0); // Already delivered: ignored.
        }, inputMethod: ime);

        CollectionAssert.AreEqual(new[]
        {
            "start", "update ni 2+0", "update 你好 0+1", "text 你好", "end",
            "start", "update かんじ 3+0", "text 漢", "end", "start", "update じ 1+0", "end",
            "text →",
        }, events.Text);
    }

    [TestMethod]
    public void TheInputMethodTakesPressesDuringACompositionAndTheFirstIsAProcessKey()
    {
        ScriptedInputMethod ime = new();
        InputRecorder events = WithWindow((window, _, _) =>
        {
            Send(window, WM_SETFOCUS, 0, 0);
            window.SetTextInput(TextAt(20, 10));
            Send(window, WM_KEYDOWN, User32.VK_PROCESSKEY, KeyLParam(0x31)); // N, taken by the input method.
            ime.Composition = "n";
            ime.CursorPosition = 1;
            Send(window, Imm32.WM_IME_COMPOSITION, 0, (nint)(Imm32.GCS_COMPSTR | Imm32.GCS_CURSORPOS));
            Send(window, WM_KEYUP, 'N', KeyLParam(0x31, up: true));
            Send(window, WM_KEYDOWN, User32.VK_PROCESSKEY, KeyLParam(0x17)); // I, during the composition.
            Send(window, WM_KEYUP, 'I', KeyLParam(0x17, up: true));
        }, inputMethod: ime);

        CollectionAssert.AreEqual(new KeyEvent[]
        {
            new(KeyEventKind.Down, KeyCode.KeyN, NamedKey.Process, KeyModifiers.None),
            new(KeyEventKind.Up, KeyCode.KeyN, NamedKey.Process, KeyModifiers.None),
        }, events.Keys);
    }

    [TestMethod]
    public void StoppingTextInputOrLosingFocusDiscardsTheCompositionWithoutReportingIt()
    {
        ScriptedInputMethod ime = new();
        int cancelsAfterStop = -1, cancelsAfterBlur = -1;
        bool composingAfterStop = true, composingAfterBlur = true;
        InputRecorder events = WithWindow((window, events, _) =>
        {
            Send(window, WM_SETFOCUS, 0, 0);
            window.SetTextInput(TextAt(20, 10));
            ime.Composition = "ka";
            Send(window, Imm32.WM_IME_COMPOSITION, 0, (nint)Imm32.GCS_COMPSTR);
            window.SetTextInput(TextInputState.Inactive);
            cancelsAfterStop = ime.Cancels;
            composingAfterStop = window.IsComposing;
            Send(window, Imm32.WM_IME_ENDCOMPOSITION, 0, 0); // What the input method sends after cancelling: ignored.

            window.SetTextInput(TextAt(20, 10));
            ime.Composition = "sa";
            Send(window, Imm32.WM_IME_COMPOSITION, 0, (nint)Imm32.GCS_COMPSTR);
            KeyDown(window, 'A', 0x1E);
            Send(window, WM_KILLFOCUS, 0, 0);
            cancelsAfterBlur = ime.Cancels;
            composingAfterBlur = window.IsComposing;
            // An input method that commits as the window loses focus: dropped, the composition was discarded.
            ime.Result = "さ";
            Send(window, Imm32.WM_IME_COMPOSITION, 0, (nint)Imm32.GCS_RESULTSTR);
            Send(window, Imm32.WM_IME_ENDCOMPOSITION, 0, 0);
            KeyUp(window, 'A', 0x1E); // Already released for the core when focus left.
        }, inputMethod: ime);

        Assert.AreEqual(1, cancelsAfterStop);
        Assert.IsFalse(composingAfterStop);
        Assert.AreEqual(2, cancelsAfterBlur);
        Assert.IsFalse(composingAfterBlur);
        CollectionAssert.AreEqual(new[]
        {
            "focus", "start", "update ka 2+0", "start", "update sa 2+0", "down KeyA", "blur", "up KeyA",
        }, events.Log, "no end is reported for a discarded composition; a key held when focus leaves is released");
    }

    [TestMethod]
    public void TheInputMethodIsOnlyEnabledForTextTargetsAndPlacedAtTheCaret()
    {
        ScriptedInputMethod ime = new();
        float scale = 0;
        nint answered = 0;
        IMECHARPOSITION position = default;
        POINT expectedOrigin = default;
        WithWindow((window, _, _) =>
        {
            scale = window.Scale;
            window.SetTextInput(new TextInputState(true, new Rect(30, 20, 2, 16), TextInputPurpose.Text));
            window.SetTextInput(new TextInputState(true, new Rect(31, 20, 2, 16), TextInputPurpose.Text));
            window.SetTextInput(new TextInputState(true, new Rect(31, 20, 2, 16), TextInputPurpose.Password));
            window.SetTextInput(TextInputState.Inactive);
            window.SetTextInput(new TextInputState(true, new Rect(30, 20, 2, 16), TextInputPurpose.Search));
            IMECHARPOSITION query = new() { Size = (uint)sizeof(IMECHARPOSITION) };
            answered = Send(window, Imm32.WM_IME_REQUEST, Imm32.IMR_QUERYCHARPOSITION, (nint)(&query));
            position = query;
            expectedOrigin = ToScreen(window.NativeWindow, (int)MathF.Floor(30 * scale), (int)MathF.Floor(20 * scale));
        }, inputMethod: ime);

        CollectionAssert.AreEqual(new[] { false, true, false, true }, ime.Enabled, "off at creation, on for text, off for a password and while inactive");
        RECT first = ime.Placements[0];
        Assert.AreEqual((int)MathF.Floor(30 * scale), first.Left);
        Assert.AreEqual((int)MathF.Floor(20 * scale), first.Top);
        Assert.AreEqual((int)MathF.Ceiling(36 * scale), first.Bottom);
        Assert.AreEqual((int)MathF.Floor(31 * scale), ime.Placements[1].Left, "placed again when the caret moves");
        Assert.HasCount(3, ime.Placements, "not placed while the input method is off");
        Assert.AreEqual((nint)1, answered);
        Assert.AreEqual(expectedOrigin.X, position.Point.X);
        Assert.AreEqual(expectedOrigin.Y, position.Point.Y);
        Assert.AreEqual((uint)((int)MathF.Ceiling(36 * scale) - (int)MathF.Floor(20 * scale)), position.LineHeight);
    }

    [TestMethod]
    public void TheInputMethodReadsTheTextAroundTheCaretForReconversionAndPrediction()
    {
        const string text = "今日は漢字を書く";
        // 1000 emoji, then x漢字: 1024 code units before 漢字 starts inside a surrogate pair.
        string far = string.Concat(Enumerable.Repeat("😀", 1000)) + "x漢字";
        static TextInputState At(string document, int anchor, int caret, int compositionStart = -1, int compositionLength = 0, int version = 1) =>
            TextAt(20, 10) with { Content = new TextInputContent(document.Length, anchor, caret, compositionStart, compositionLength, version) };
        string reconversion = "", feed = "", caretFeed = "", selectionFeed = "", bounded = "";
        nint confirmed = 0, refusedDuringComposition = -1, stale = -1, hidden = -1, hiddenFeed = -1;
        InputRecorder events = WithWindow((window, events, _) =>
        {
            events.Document = text;
            Send(window, WM_SETFOCUS, 0, 0);

            // The selection 漢字 is reconverted; the input method widens it to 漢字を and confirms.
            window.SetTextInput(At(text, 3, 5));
            reconversion = RequestText(window, Imm32.IMR_RECONVERTSTRING);
            confirmed = ConfirmReconversion(window, text.Length, 3, 3);
            selectionFeed = RequestText(window, Imm32.IMR_DOCUMENTFEED);

            // During a composition (書く), the feed marks it, and reconversion is refused.
            window.SetTextInput(At(text, 8, 8, 6, 2));
            feed = RequestText(window, Imm32.IMR_DOCUMENTFEED);
            refusedDuringComposition = Send(window, Imm32.WM_IME_REQUEST, Imm32.IMR_RECONVERTSTRING, 0);

            window.SetTextInput(At(text, 5, 5));
            caretFeed = RequestText(window, Imm32.IMR_DOCUMENTFEED);

            // The text changed between the read and the confirmation: refused.
            RequestText(window, Imm32.IMR_RECONVERTSTRING);
            window.SetTextInput(At(text, 5, 5, version: 2));
            stale = ConfirmReconversion(window, text.Length, 3, 3);

            // A long text: a bounded window, without the half of a surrogate pair at its start.
            events.Document = far;
            window.SetTextInput(At(far, 2001, 2003));
            bounded = RequestText(window, Imm32.IMR_RECONVERTSTRING);

            // An element that keeps its text to itself is answered nothing.
            window.SetTextInput(TextAt(20, 10));
            hidden = Send(window, Imm32.WM_IME_REQUEST, Imm32.IMR_RECONVERTSTRING, 0);
            hiddenFeed = Send(window, Imm32.WM_IME_REQUEST, Imm32.IMR_DOCUMENTFEED, 0);
        }, inputMethod: new ScriptedInputMethod());

        Assert.AreEqual(text + "|3+2|3+2", reconversion, "the selection is the composition and the target");
        Assert.AreEqual((nint)1, confirmed);
        Assert.AreEqual(text + "|3+0|3+2", selectionFeed, "no composition: an empty one at the selection, which is the target");
        Assert.AreEqual(text + "|6+2|6+2", feed);
        Assert.AreEqual((nint)0, refusedDuringComposition);
        Assert.AreEqual(text + "|5+0|5+0", caretFeed);
        Assert.AreEqual((nint)0, stale);
        Assert.AreEqual(far[978..] + "|1023+2|1023+2", bounded);
        Assert.AreEqual((nint)0, hidden);
        Assert.AreEqual((nint)0, hiddenFeed);
        CollectionAssert.AreEqual(new[] { "focus", "select 3 6" }, events.Log, "only the confirmation of the unchanged text selects");
    }

    /// <summary>
    /// Asks for a <see cref="RECONVERTSTRING"/> as an input method does, its size first; describes the answer as
    /// "text|composition start+length|target start+length" in UTF-16 code units of the text, or "none".
    /// </summary>
    private static string RequestText(Win32Window window, nint request)
    {
        nint size = Send(window, Imm32.WM_IME_REQUEST, request, 0);
        if (size == 0)
            return "none";
        byte[] buffer = new byte[(int)size];
        fixed (byte* bytes = buffer)
        {
            RECONVERTSTRING* answer = (RECONVERTSTRING*)bytes;
            answer->Size = (uint)size;
            Assert.AreEqual(size, Send(window, Imm32.WM_IME_REQUEST, request, (nint)answer), "the filled answer's size");
            string text = new((char*)(bytes + answer->StrOffset), 0, (int)answer->StrLen);
            return text + "|" + answer->CompStrOffset / 2 + "+" + answer->CompStrLen + "|" + answer->TargetStrOffset / 2 + "+" + answer->TargetStrLen;
        }
    }

    /// <summary>Confirms a reconversion range, in UTF-16 code units of the text last given, as an input method does.</summary>
    private static nint ConfirmReconversion(Win32Window window, int textLength, int start, int length)
    {
        RECONVERTSTRING range = new()
        {
            Size = (uint)sizeof(RECONVERTSTRING),
            StrLen = (uint)textLength,
            StrOffset = (uint)sizeof(RECONVERTSTRING),
            CompStrLen = (uint)length,
            CompStrOffset = (uint)(start * 2),
            TargetStrLen = (uint)length,
            TargetStrOffset = (uint)(start * 2),
        };
        return Send(window, Imm32.WM_IME_REQUEST, Imm32.IMR_CONFIRMRECONVERTSTRING, (nint)(&range));
    }

    // ---- Scrolling ----

    [TestMethod]
    public void WheelNotchesBecomeScrollEventsAtTheSystemsLinesPerNotch()
    {
        uint lines = 3, characters = 3;
        User32.SystemParametersInfoW(User32.SPI_GETWHEELSCROLLLINES, 0, &lines, 0);
        User32.SystemParametersInfoW(User32.SPI_GETWHEELSCROLLCHARS, 0, &characters, 0);
        Size windowSize = default;
        float scale = 0;
        InputRecorder events = WithWindow((window, _, _) =>
        {
            scale = window.Scale;
            windowSize = window.Size;
            POINT screen = ToScreen(window.NativeWindow, 30, 20);
            nint at = Position(screen.X, screen.Y);
            Send(window, WM_MOUSEWHEEL, 120 << 16, at); // Away from the user: towards the start.
            Send(window, WM_MOUSEWHEEL, (-240 << 16) | MK_SHIFT, at);
            Send(window, WM_MOUSEWHEEL, 40 << 16, at); // A third of a notch: a high-resolution wheel.
            Send(window, WM_MOUSEHWHEEL, 120 << 16, at); // Tilted right.
        });

        Assert.HasCount(4, events.Scrolls);
        float verticalNotch = lines == User32.WHEEL_PAGESCROLL ? windowSize.Height : lines * Win32Window.PixelsPerLine;
        float horizontalNotch = characters == User32.WHEEL_PAGESCROLL ? windowSize.Width : characters * Win32Window.PixelsPerLine;
        ScrollEvent up = events.Scrolls[0];
        Assert.AreEqual(-verticalNotch, up.DeltaY, 0.001);
        Assert.AreEqual(0, up.DeltaX);
        Assert.IsFalse(up.IsPrecise);
        Assert.AreEqual(ScrollPhase.None, up.Phase);
        Assert.AreEqual(30 / scale, up.Position.X, 0.001);
        Assert.AreEqual(20 / scale, up.Position.Y, 0.001);
        Assert.AreEqual(2 * verticalNotch, events.Scrolls[1].DeltaY, 0.001, "positive scrolls towards the end");
        Assert.AreEqual(KeyModifiers.Shift, events.Scrolls[1].Modifiers & ~(KeyModifiers.CapsLock | KeyModifiers.NumLock));
        Assert.IsTrue(events.Scrolls[2].IsPrecise);
        Assert.AreEqual(-verticalNotch / 3, events.Scrolls[2].DeltaY, 0.001);
        Assert.AreEqual(horizontalNotch, events.Scrolls[3].DeltaX, 0.001);
        Assert.AreEqual(0, events.Scrolls[3].DeltaY);
    }

    [TestMethod]
    public void APrecisionTouchpadsGesturesComeWithTheirPhasesTheirMomentumAndTheirPinch()
    {
        // A touchpad's contacts cannot be made here; DirectManipulation is set up for real, and what it would report of
        // them is given to the window as its handler gives it.
        const int Running = DirectManipulation.StatusRunning, Inertia = DirectManipulation.StatusInertia, Ready = DirectManipulation.StatusReady;
        float scale = 0;
        bool attached = false;
        InputRecorder events = WithWindow((window, _, _) =>
        {
            scale = window.Scale;
            attached = window.EnsureTouchpad();

            // Two fingers pan and lift at speed: the pan, then its inertia.
            window.HandleTouchpadStatus(Running, Ready);
            window.HandleTouchpadContent(1, 0, -10);
            window.HandleTouchpadContent(1, 4, -30);
            window.HandleTouchpadStatus(Inertia, Running);
            window.HandleTouchpadContent(1, 4, -40);
            window.HandleTouchpadStatus(Ready, Inertia);

            // The transform is set back for the next sequence, which says nothing.
            window.HandleTouchpadStatus(Running, Ready);
            window.HandleTouchpadContent(1, 0, 0);
            window.HandleTouchpadStatus(Ready, Running);

            // A pinch that begins as a pan.
            window.HandleTouchpadStatus(Running, Ready);
            window.HandleTouchpadContent(1, 2, 0);
            window.HandleTouchpadContent(1.25f, 20, 20);
            window.HandleTouchpadContent(1.5f, 40, 40);
            window.HandleTouchpadStatus(Inertia, Running);
            window.HandleTouchpadStatus(Ready, Inertia);

            // A mouse's wheel goes on as it did.
            POINT screen = ToScreen(window.NativeWindow, 30, 20);
            Send(window, WM_MOUSEWHEEL, 120 << 16, Position(screen.X, screen.Y));
        }, singleThreadedApartment: true); // As an application's UI thread is: DirectManipulation is COM's.

        Assert.IsTrue(attached, "DirectManipulation takes the window");
        (ScrollPhase Phase, bool Momentum, float X, float Y)[] expected =
        [
            (ScrollPhase.Began, false, 0, 10), // The content moves up: the view scrolls towards the end.
            (ScrollPhase.Changed, false, -4, 20),
            (ScrollPhase.Ended, false, 0, 0),
            (ScrollPhase.Began, true, 0, 0),
            (ScrollPhase.Changed, true, 0, 10),
            (ScrollPhase.Ended, true, 0, 0),
            (ScrollPhase.Began, false, -2, 0),
            (ScrollPhase.Ended, false, 0, 0),
        ];
        Assert.HasCount(expected.Length + 1, events.Scrolls);
        for (int i = 0; i < expected.Length; i++)
        {
            ScrollEvent scroll = events.Scrolls[i];
            Assert.AreEqual((expected[i].Phase, expected[i].Momentum), (scroll.Phase, scroll.IsMomentum), "event " + i);
            Assert.AreEqual(expected[i].X, scroll.DeltaX * scale, 0.001, "event " + i);
            Assert.AreEqual(expected[i].Y, scroll.DeltaY * scale, 0.001, "event " + i);
        }

        Assert.AreEqual(ScrollPhase.None, events.Scrolls[^1].Phase);
        Assert.IsTrue(events.Scrolls[0].IsPrecise);
        CollectionAssert.AreEqual(new (Fuju.Input.PinchPhase, float)[]
        {
            (Fuju.Input.PinchPhase.Started, 1),
            (Fuju.Input.PinchPhase.Changed, 1.25f),
            (Fuju.Input.PinchPhase.Changed, 1.5f),
            (Fuju.Input.PinchPhase.Ended, 1.5f),
        }, events.Pinches.ConvertAll(e => (e.Phase, e.Scale)).ToArray());
    }

    // ---- Pointer ----

    [TestMethod]
    public void PressesCarryClickCountsByTheSystemsTimeAndDistanceAndTheirModifiers()
    {
        int[] counts = [];
        int[] timed = [];
        int width = 0;
        InputRecorder events = WithWindow((window, _, _) =>
        {
            width = User32.GetSystemMetricsForDpi(User32.SM_CXDOUBLECLK, User32.GetDpiForWindow(window.NativeWindow));
            // Sent within one dispatch, so all with the same message time.
            for (int i = 0; i < 3; i++)
            {
                Send(window, WM_LBUTTONDOWN, MK_LBUTTON, Position(20, 20));
                Send(window, WM_LBUTTONUP, 0, Position(20 + i, 20));
            }
            Send(window, WM_LBUTTONDOWN, MK_LBUTTON | MK_SHIFT | MK_CONTROL, Position(20 + width, 20)); // Too far.
            Send(window, WM_LBUTTONUP, MK_SHIFT | MK_CONTROL, Position(20 + width, 20));
            Send(window, WM_RBUTTONDOWN, MK_RBUTTON, Position(20 + width, 20)); // Another button.
            Send(window, WM_RBUTTONUP, 0, Position(20 + width, 20));

            // The time rule, with explicit times.
            uint interval = User32.GetDoubleClickTime();
            POINT p = new() { X = 50, Y = 50 };
            timed =
            [
                window.CountClick(PointerButton.Primary, PointerType.Mouse, p, 1000),
                window.CountClick(PointerButton.Primary, PointerType.Mouse, p, 1000 + (int)interval),
                window.CountClick(PointerButton.Primary, PointerType.Mouse, p, 1001 + 2 * (int)interval + 1),
                window.CountClick(PointerButton.Primary, PointerType.Pen, p, 1002 + 2 * (int)interval + 1),
            ];
        });

        counts = events.Pointers.ConvertAll(e => e.ClickCount).ToArray();
        CollectionAssert.AreEqual(new[] { 1, 1, 2, 2, 3, 3, 1, 1, 1, 1 }, counts);
        CollectionAssert.AreEqual(new[] { 1, 2, 1, 1 }, timed, "within the double-click time, then past it, then another pointer type");
        KeyModifiers locks = KeyModifiers.CapsLock | KeyModifiers.NumLock;
        Assert.AreEqual(KeyModifiers.Shift | KeyModifiers.Control, events.Pointers[6].Modifiers & ~locks);
        Assert.AreEqual(KeyModifiers.None, events.Pointers[0].Modifiers & ~locks);
        Assert.IsTrue(events.Pointers.TrueForAll(e => e.PointerType == PointerType.Mouse && e.PointerId == 0));
    }

    [TestMethod]
    public void APressEndsWithACancelWhenSomethingElseTakesTheCapture()
    {
        nint captureAfterCancelMode = -1;
        InputRecorder events = WithWindow((window, _, platform) =>
        {
            Send(window, WM_LBUTTONDOWN, MK_LBUTTON, Position(20, 20));
            Send(window, WM_CANCELMODE, 0, 0); // What the system sends when a dialog or menu appears.
            captureAfterCancelMode = GetCapture();
            Send(window, WM_LBUTTONUP, 0, Position(20, 20)); // The release of a press already cancelled.

            Win32Window other = (Win32Window)platform.CreateWindow(WindowTests.SmallWindow, new Recorder());
            Send(window, WM_RBUTTONDOWN, MK_RBUTTON, Position(20, 20));
            SetCapture(other.NativeWindow);
            User32.ReleaseCapture();
            other.Close();
            other.Dispose();
        });

        PointerEventKind[] kinds = events.Pointers.ConvertAll(e => e.Kind).ToArray();
        CollectionAssert.AreEqual(new[]
        {
            PointerEventKind.Down, PointerEventKind.Cancel, PointerEventKind.Up,
            PointerEventKind.Down, PointerEventKind.Cancel,
        }, kinds);
        Assert.AreEqual((nint)0, captureAfterCancelMode);
        Assert.AreEqual(0, events.Pointers[2].ClickCount, "the release carries no click");
    }

    [TestMethod]
    public void AMoveRequestTakesAHeldPrimaryButtonWithoutReportingACancel()
    {
        bool withoutPress = true, withSecondary = true, withPrimary = false, withTouch = true;
        nint captureAfter = -1;
        InputRecorder events = WithWindow((window, _, _) =>
        {
            withoutPress = window.BeginWindowDrag();
            Send(window, WM_RBUTTONDOWN, MK_RBUTTON, Position(20, 20));
            withSecondary = window.BeginWindowDrag();
            Send(window, WM_RBUTTONUP, 0, Position(20, 20));

            Send(window, WM_LBUTTONDOWN, MK_LBUTTON, Position(20, 20));
            // The system's move loop starts from the posted message only while the button is down, which it is not
            // on this thread when the message arrives: nothing waits for a release.
            withPrimary = window.BeginWindowDrag();
            captureAfter = GetCapture();

            POINT origin = ToScreen(window.NativeWindow, 0, 0);
            const uint contact = User32.POINTER_MESSAGE_FLAG_INCONTACT | User32.POINTER_MESSAGE_FLAG_FIRSTBUTTON;
            window.HandlePointer(User32.WM_POINTERDOWN, 7, PointerType.Touch, contact, new POINT { X = origin.X + 10, Y = origin.Y + 10 }, GetMessageTimeForTests());
            withTouch = window.BeginWindowDrag();
            window.HandlePointer(User32.WM_POINTERUP, 7, PointerType.Touch, 0, new POINT { X = origin.X + 10, Y = origin.Y + 10 }, GetMessageTimeForTests());
        });

        Assert.IsFalse(withoutPress, "no press to move with");
        Assert.IsFalse(withSecondary, "the system moves a window with the primary button only");
        Assert.IsTrue(withPrimary, "a held primary button");
        Assert.AreEqual((nint)0, captureAfter, "the press's capture was given up for the system's move loop");
        Assert.IsFalse(withTouch, "a finger cannot start the system's move loop");
        PointerEventKind[] kinds = events.Pointers.FindAll(e => e.PointerType == PointerType.Mouse).ConvertAll(e => e.Kind).ToArray();
        CollectionAssert.AreEqual(new[] { PointerEventKind.Down, PointerEventKind.Up, PointerEventKind.Down }, kinds,
            "the press the system took ends without a cancel from the platform");
    }

    [TestMethod]
    public void TouchAndPenPointersArePointersOfTheirOwn()
    {
        // Real pointer messages need a touch screen or a pen; the window's handler is called as the window
        // procedure calls it, with the values it decodes from WM_POINTER* messages.
        float scale = 0;
        InputRecorder events = WithWindow((window, _, _) =>
        {
            scale = window.Scale;
            POINT origin = ToScreen(window.NativeWindow, 0, 0);
            POINT At(int x, int y) => new() { X = origin.X + x, Y = origin.Y + y };
            const uint contact = User32.POINTER_MESSAGE_FLAG_INCONTACT | User32.POINTER_MESSAGE_FLAG_FIRSTBUTTON;
            int t = GetMessageTimeForTests();
            window.HandlePointer(User32.WM_POINTERDOWN, 7, PointerType.Touch, contact, At(10, 10), t);
            window.HandlePointer(User32.WM_POINTERDOWN, 9, PointerType.Touch, contact, At(60, 10), t);
            window.HandlePointer(User32.WM_POINTERUPDATE, 7, PointerType.Touch, contact, At(12, 14), t);
            window.HandlePointer(User32.WM_POINTERUP, 7, PointerType.Touch, 0, At(12, 14), t);
            window.HandlePointer(User32.WM_POINTERUP, 9, PointerType.Touch, User32.POINTER_MESSAGE_FLAG_CANCELED, At(60, 10), t);
            window.HandlePointer(User32.WM_POINTERUPDATE, 3, PointerType.Pen, 0, At(30, 30), t); // Hovering.
            window.HandlePointer(User32.WM_POINTERDOWN, 3, PointerType.Pen,
                User32.POINTER_MESSAGE_FLAG_INCONTACT | User32.POINTER_MESSAGE_FLAG_SECONDBUTTON, At(30, 30), t);
            window.HandlePointer(User32.WM_POINTERCAPTURECHANGED, 3, PointerType.Pen, 0, At(30, 30), t);
            window.HandlePointer(User32.WM_POINTERLEAVE, 3, PointerType.Pen, 0, At(30, 30), t);
        });

        (PointerEventKind, PointerButton, PointerType, uint)[] seen = events.Pointers.ConvertAll(e => (e.Kind, e.Button, e.PointerType, e.PointerId)).ToArray();
        CollectionAssert.AreEqual(new (PointerEventKind, PointerButton, PointerType, uint)[]
        {
            (PointerEventKind.Down, PointerButton.Primary, PointerType.Touch, 7),
            (PointerEventKind.Down, PointerButton.Primary, PointerType.Touch, 9),
            (PointerEventKind.Move, PointerButton.None, PointerType.Touch, 7),
            (PointerEventKind.Up, PointerButton.Primary, PointerType.Touch, 7),
            (PointerEventKind.Cancel, PointerButton.None, PointerType.Touch, 9),
            (PointerEventKind.Move, PointerButton.None, PointerType.Pen, 3),
            (PointerEventKind.Down, PointerButton.Secondary, PointerType.Pen, 3),
            (PointerEventKind.Cancel, PointerButton.None, PointerType.Pen, 3),
            (PointerEventKind.Leave, PointerButton.None, PointerType.Pen, 3),
        }, seen);
        Assert.AreEqual(12 / scale, events.Pointers[2].Position.X, 0.001);
        Assert.AreEqual(14 / scale, events.Pointers[2].Position.Y, 0.001);
        Assert.AreEqual(1, events.Pointers[0].ClickCount);
        Assert.AreEqual(1, events.Pointers[3].ClickCount, "the release carries its press's count");
    }

    private static int GetMessageTimeForTests() => User32.GetMessageTime();
}
