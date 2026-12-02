using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// Keyboard, text input, scrolling, the cursor, the clipboard and window focus on the real AppKit
/// event loop.
/// </summary>
/// <remarks>
/// Events are synthesised with <c>NSEvent</c> (and Core Graphics for scrolling) and handed straight to
/// the content view, as the mouse tests do, so that no window becomes key and the application is not
/// activated. Only <see cref="WindowFocusFollowsKeyStatusAndActivation"/> activates the application,
/// because focus is what it tests; it gives activation back straight away.
/// </remarks>
[TestClass]
public sealed unsafe partial class InputTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);
    private const double WatchdogSeconds = 10;

    public TestContext TestContext { get; set; } = null!;

    private sealed class Recorder : IWindowEvents
    {
        public readonly List<KeyEvent> Keys = [];
        public readonly List<string> Text = [];
        public readonly List<ScrollEvent> Scrolls = [];
        public readonly List<PointerEvent> Pointers = [];
        public readonly List<bool> Focus = [];
        public Func<KeyEvent, bool>? Handle;

        public void OnFrame(TimeSpan timestamp)
        {
        }

        public void OnResize(Size size, float scale)
        {
        }

        public void OnPointer(in PointerEvent pointerEvent) => Pointers.Add(pointerEvent);

        public void OnCloseRequested()
        {
        }

        public void OnClosed()
        {
        }

        public bool OnKey(in KeyEvent keyEvent)
        {
            Keys.Add(keyEvent);
            return Handle?.Invoke(keyEvent) ?? false;
        }

        public void OnTextInput(ReadOnlySpan<char> text) => Text.Add("text " + text.ToString());

        public void OnCompositionStart() => Text.Add("start");

        public void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength) =>
            Text.Add("update " + text.ToString() + " " + selectionStart + "+" + selectionLength);

        public void OnCompositionEnd() => Text.Add("end");

        public void OnScroll(in ScrollEvent scrollEvent) => Scrolls.Add(scrollEvent);

        public void OnFocusChanged(bool focused) => Focus.Add(focused);
    }

    private static void RunOnMainThread(ApplePlatform platform, Action onReady)
    {
        bool timedOut = false;
        MainThread.Invoke(() =>
        {
            IDisposable? watchdog = null;
            try
            {
                platform.Run(() =>
                {
                    watchdog = RunLoopTimer.After(WatchdogSeconds, () =>
                    {
                        timedOut = true;
                        platform.Quit();
                    });
                    onReady();
                });
            }
            finally
            {
                watchdog?.Dispose();
            }
        }, TestTimeout);
        Assert.IsFalse(timedOut, "the event loop did not finish before the watchdog fired");
    }

    /// <summary>Opens a small window with a recorder, runs a test body in the event loop and closes the window.</summary>
    private static Recorder WithWindow(Action<MacWindow, Recorder> body)
    {
        ApplePlatform platform = new();
        Recorder events = new();
        MacWindow? window = null;
        RunOnMainThread(platform, () =>
        {
            window = (MacWindow)platform.CreateWindow(new WindowOptions("Fuju input test", new Size(200, 120)), events);
            try
            {
                body(window, events);
            }
            finally
            {
                window.Close();
            }
        });
        window!.Dispose();
        return events;
    }

    private static void Send(MacWindow window, ReadOnlySpan<byte> selector, nint ev) => Msg.Void(window.NativeView, ObjC.Sel(selector), ev);

    private static void KeyDown(MacWindow window, ushort keyCode, string characters, string ignoring, nuint flags = 0, bool repeat = false) =>
        Send(window, "keyDown:"u8, NativeEvents.Key(NativeEvents.KeyDownType, keyCode, characters, ignoring, flags, repeat));

    private static void KeyUp(MacWindow window, ushort keyCode, string characters, string ignoring, nuint flags = 0) =>
        Send(window, "keyUp:"u8, NativeEvents.Key(NativeEvents.KeyUpType, keyCode, characters, ignoring, flags));

    private static KeyEvent Translate(ushort keyCode, string characters, string ignoring, nuint flags = 0, bool repeat = false, nuint type = NativeEvents.KeyDownType)
    {
        KeyEvent result = default;
        MainThread.Invoke(() =>
        {
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            AppKit.EnsureLoaded();
            nint ev = NativeEvents.Key(type, keyCode, characters, ignoring, flags, repeat);
            result = MacKeys.Translate(ev, type == NativeEvents.KeyDownType ? KeyEventKind.Down : KeyEventKind.Up);
        }, TestTimeout);
        return result;
    }

    // ---- Key translation ----

    [TestMethod]
    public void KeyEventsCarryThePhysicalCodeTheLayoutsKeyAndTheModifiers()
    {
        const nuint shift = MacKeys.FlagShift, control = MacKeys.FlagControl, option = MacKeys.FlagOption, command = MacKeys.FlagCommand;

        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.KeyA, 'a', KeyModifiers.None), Translate(0x00, "a", "a"));
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.KeyA, 'A', KeyModifiers.Shift), Translate(0x00, "A", "A", shift));
        // On AZERTY the key at US Q's position types "a": the code stays KeyQ.
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.KeyQ, 'a', KeyModifiers.None), Translate(0x0C, "a", "a"));
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.Digit1, '!', KeyModifiers.Shift), Translate(0x12, "!", "!", shift));
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.Space, Key.Space, KeyModifiers.None), Translate(0x31, " ", " "));
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.KeyA, 'å', KeyModifiers.Alt), Translate(0x00, "å", "a", option), "Option's character, as typed.");
        Assert.AreEqual(new KeyEvent(KeyEventKind.Up, KeyCode.KeyA, 'a', KeyModifiers.None), Translate(0x00, "a", "a", type: NativeEvents.KeyUpType));
        Assert.IsTrue(Translate(0x00, "a", "a", repeat: true).IsRepeat);
        Assert.IsFalse(Translate(0x00, "a", "a", repeat: true, type: NativeEvents.KeyUpType).IsRepeat, "Only presses repeat.");
        Assert.AreEqual(KeyModifiers.CapsLock, Translate(0x00, "A", "a", MacKeys.FlagCapsLock).Modifiers);

        // With Control or Command: the shortcut character, not the control character or Option's character.
        Assert.AreEqual((Key)'c', Translate(0x08, "\u0003", "c", control).Key);
        Assert.AreEqual((Key)'z', Translate(0x06, "z", "z", command).Key);
        Assert.AreEqual(KeyModifiers.Meta | KeyModifiers.Shift, Translate(0x06, "Z", "Z", command | shift).Modifiers);
        Assert.AreEqual((Key)'s', Translate(0x01, "ß", "s", command | option).Key);
    }

    [TestMethod]
    public void NamedKeysComeFromTheKeyCodeWhateverTheCharacters()
    {
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.Enter, Key.Enter, KeyModifiers.None), Translate(0x24, "\r", "\r"));
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.NumpadEnter, Key.Enter, KeyModifiers.None), Translate(0x4C, "\u0003", "\u0003"));
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.Tab, Key.Tab, KeyModifiers.Shift), Translate(0x30, "\u0019", "\u0019", MacKeys.FlagShift));
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.Backspace, Key.Backspace, KeyModifiers.None), Translate(0x33, "\u007F", "\u007F"));
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.Delete, Key.Delete, KeyModifiers.None), Translate(0x75, "", ""));
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.Escape, Key.Escape, KeyModifiers.None), Translate(0x35, "\u001B", "\u001B"));
        // Arrows carry the Function flag on macOS; it is not a modifier.
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.ArrowLeft, NamedKey.ArrowLeft, KeyModifiers.None),
            Translate(0x7B, "", "", MacKeys.FlagFunction | (1 << 21)));
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.F5, NamedKey.F5, KeyModifiers.None), Translate(0x60, "", "", MacKeys.FlagFunction));
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.Numpad1, '1', KeyModifiers.None), Translate(0x53, "1", "1", 1 << 21));
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.Lang1, NamedKey.KanaMode, KeyModifiers.None), Translate(0x68, "", ""));
        Assert.AreEqual(KeyCode.Unidentified, Translate(0x7F, "x", "x").Code);
    }

    [TestMethod]
    public void AKeyWithoutCharactersIsADeadKey()
    {
        // Option+E on the US and ABC layouts: the accent waits for the next key.
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.KeyE, NamedKey.Dead, KeyModifiers.Alt), Translate(0x0E, "", "e", MacKeys.FlagOption));
    }

    [TestMethod]
    public void ModifierKeysArePressesAndReleasesTellingLeftFromRight()
    {
        Recorder events = WithWindow((window, _) =>
        {
            void Flags(ushort keyCode, nuint flags) =>
                Send(window, "flagsChanged:"u8, NativeEvents.Key(NativeEvents.FlagsChangedType, keyCode, "", "", flags));

            Flags(0x38, MacKeys.FlagShift | MacKeys.DeviceLeftShift);
            Flags(0x3C, MacKeys.FlagShift | MacKeys.DeviceLeftShift | MacKeys.DeviceRightShift);
            Flags(0x38, MacKeys.FlagShift | MacKeys.DeviceRightShift);
            Flags(0x3C, 0);
            Flags(0x36, MacKeys.FlagCommand | MacKeys.DeviceRightCommand);
            Flags(0x36, 0);
            Flags(MacKeys.VkCapsLock, MacKeys.FlagCapsLock);
        });

        KeyEvent[] expected =
        [
            new(KeyEventKind.Down, KeyCode.ShiftLeft, NamedKey.Shift, KeyModifiers.Shift),
            new(KeyEventKind.Down, KeyCode.ShiftRight, NamedKey.Shift, KeyModifiers.Shift),
            new(KeyEventKind.Up, KeyCode.ShiftLeft, NamedKey.Shift, KeyModifiers.Shift),
            new(KeyEventKind.Up, KeyCode.ShiftRight, NamedKey.Shift, KeyModifiers.None),
            new(KeyEventKind.Down, KeyCode.MetaRight, NamedKey.Meta, KeyModifiers.Meta),
            new(KeyEventKind.Up, KeyCode.MetaRight, NamedKey.Meta, KeyModifiers.None),
            new(KeyEventKind.Down, KeyCode.CapsLock, NamedKey.CapsLock, KeyModifiers.CapsLock),
            new(KeyEventKind.Up, KeyCode.CapsLock, NamedKey.CapsLock, KeyModifiers.CapsLock),
        ];
        CollectionAssert.AreEqual(expected, events.Keys);
    }

    // ---- Keys and text ----

    [TestMethod]
    public void PressesGoToTheCoreFirstAndOnlyUnhandledOnesBecomeText()
    {
        // The window is never key, so its input context is not the active one and only AppKit's key
        // bindings apply: characters are inserted as typed, whatever input method the user has selected.
        Recorder events = WithWindow((window, events) =>
        {
            KeyDown(window, 0x00, "a", "a");
            Assert.IsEmpty(events.Text, "Text input is off: a press is only a press.");

            window.SetTextInput(new TextInputState(true, new Rect(10, 10, 1, 16), TextInputPurpose.Text));
            KeyDown(window, 0x00, "a", "a");
            KeyUp(window, 0x00, "a", "a");
            events.Handle = e => e.Key == (Key)'b';
            KeyDown(window, 0x0B, "b", "b");
            KeyDown(window, 0x08, "C", "C", MacKeys.FlagShift);
            KeyDown(window, 0x33, "\u007F", "\u007F"); // Backspace: a command for the input context, not text.
            window.SetTextInput(TextInputState.Inactive);
            KeyDown(window, 0x02, "d", "d");
        });

        Assert.HasCount(7, events.Keys);
        Assert.AreEqual(KeyEventKind.Up, events.Keys[2].Kind);
        CollectionAssert.AreEqual(new[] { "text a", "text C" }, events.Text, "The handled press and the command produce no text.");
    }

    [TestMethod]
    public void DeadKeysComposeThroughTheInputContext()
    {
        Recorder events = WithWindow((window, events) =>
        {
            window.SetTextInput(new TextInputState(true, new Rect(10, 10, 1, 16), TextInputPurpose.Text));

            // AppKit activates the first responder's input context when its window becomes key; this
            // window never does, so the test activates it, which is what lets the input source run.
            nint context = Msg.Id(window.NativeView, ObjC.Sel("inputContext"u8));
            Msg.Void(context, ObjC.Sel("activate"u8));
            try
            {
                KeyDown(window, 0x0E, "", "e", MacKeys.FlagOption);
                KeyUp(window, 0x0E, "", "e", MacKeys.FlagOption);
                if (window.HasMarkedText)
                    KeyDown(window, 0x0E, "e", "e");
            }
            finally
            {
                Msg.Void(context, ObjC.Sel("deactivate"u8));
            }
        });

        if (events.Text.Count == 0)
            Assert.Inconclusive("The current keyboard layout has no dead key on Option+E; the composition path was not exercised.");
        TestContext.WriteLine(string.Join(" | ", events.Text));
        Assert.AreEqual("start", events.Text[0]);
        StringAssert.StartsWith(events.Text[1], "update ");
        CollectionAssert.AreEqual(new[] { "text é", "end" }, events.Text.GetRange(events.Text.Count - 2, 2));
        Assert.AreEqual(NamedKey.Dead, events.Keys[0].Key.Named);
        Assert.HasCount(2, events.Keys, "While composing, the second press goes to the input method only.");
    }

    [TestMethod]
    public void TheTextInputClientReportsCompositionsAndCommits()
    {
        NSRange markedWhileComposing = default, selected = default, markedAfter = default;
        bool hasMarked = false, hasMarkedAfter = true;
        nint attributes = 0;
        Recorder events = WithWindow((window, _) =>
        {
            nint view = window.NativeView;
            window.SetTextInput(new TextInputState(true, new Rect(10, 10, 1, 16), TextInputPurpose.Text));
            SetMarkedText(view, "ni", new NSRange(2, 0));
            SetMarkedText(view, "你好", new NSRange(0, 1));
            hasMarked = Msg.Bool(view, ObjC.Sel("hasMarkedText"u8)) != 0;
            markedWhileComposing = RangeOf(view, "markedRange"u8);
            selected = RangeOf(view, "selectedRange"u8);
            attributes = Msg.Id(view, ObjC.Sel("validAttributesForMarkedText"u8));
            InsertText(view, "你好");
            hasMarkedAfter = Msg.Bool(view, ObjC.Sel("hasMarkedText"u8)) != 0;
            markedAfter = RangeOf(view, "markedRange"u8);

            SetMarkedText(view, "k", new NSRange(1, 0));
            Msg.Void(view, ObjC.Sel("unmarkText"u8)); // The input method accepts the composition as it stands.
            SetMarkedText(view, "x", new NSRange(1, 0));
            SetMarkedText(view, "", new NSRange(0, 0)); // Cancelled.
            InsertText(view, "!");
        });

        CollectionAssert.AreEqual(new[]
        {
            "start", "update ni 2+0", "update 你好 0+1", "text 你好", "end",
            "start", "update k 1+0", "text k", "end",
            "start", "update x 1+0", "end",
            "text !",
        }, events.Text);
        Assert.IsTrue(hasMarked);
        Assert.AreEqual((nuint)0, markedWhileComposing.Location);
        Assert.AreEqual((nuint)2, markedWhileComposing.Length);
        Assert.AreEqual((nuint)0, selected.Location);
        Assert.AreEqual((nuint)1, selected.Length);
        Assert.IsFalse(hasMarkedAfter);
        Assert.AreEqual(NSRange.NotFound, markedAfter.Location);
        Assert.AreNotEqual(0, attributes);
    }

    [TestMethod]
    public void StoppingTextInputDiscardsTheCompositionWithoutReportingIt()
    {
        bool markedAfter = true;
        Recorder events = WithWindow((window, _) =>
        {
            window.SetTextInput(new TextInputState(true, new Rect(10, 10, 1, 16), TextInputPurpose.Text));
            SetMarkedText(window.NativeView, "ka", new NSRange(2, 0));
            window.SetTextInput(TextInputState.Inactive);
            markedAfter = window.HasMarkedText;
        });
        Assert.IsFalse(markedAfter);
        CollectionAssert.AreEqual(new[] { "start", "update ka 2+0" }, events.Text, "The core ends the composition on its side.");
    }

    [TestMethod]
    public void TheCandidateWindowRectangleIsTheCaretOnScreen()
    {
        CGRect rect = default, expected = default;
        NSRange actual = default;
        WithWindow((window, _) =>
        {
            window.SetTextInput(new TextInputState(true, new Rect(30, 20, 2, 16), TextInputPurpose.Text));
            NSRange range = new(0, 0);
            NSRange reported = default;
            var send = (delegate* unmanaged<nint, nint, NSRange, NSRange*, CGRect>)LibSystem.Symbol("objc_msgSend"u8);
            rect = send(window.NativeView, ObjC.Sel("firstRectForCharacterRange:actualRange:"u8), range, &reported);
            actual = reported;

            // The view is flipped: logical y 20..36 from the top is window y (height - 36)..(height - 20).
            CGRect inWindow = new(30, window.Size.Height - 36, 2, 16);
            expected = Msg.Rect(window.NativeWindow, ObjC.Sel("convertRectToScreen:"u8), inWindow);
        });
        Assert.AreEqual(expected.Origin.X, rect.Origin.X, 0.001);
        Assert.AreEqual(expected.Origin.Y, rect.Origin.Y, 0.001);
        Assert.AreEqual(2, rect.Size.Width, 0.001);
        Assert.AreEqual(16, rect.Size.Height, 0.001);
        Assert.AreEqual((nuint)0, actual.Length);
    }

    private static void SetMarkedText(nint view, string text, NSRange selection)
    {
        nint value = Foundation.NewString(text);
        var send = (delegate* unmanaged<nint, nint, nint, NSRange, NSRange, void>)LibSystem.Symbol("objc_msgSend"u8);
        send(view, ObjC.Sel("setMarkedText:selectedRange:replacementRange:"u8), value, selection, new NSRange(NSRange.NotFound, 0));
        ObjC.Release(value);
    }

    private static void InsertText(nint view, string text)
    {
        nint value = Foundation.NewString(text);
        var send = (delegate* unmanaged<nint, nint, nint, NSRange, void>)LibSystem.Symbol("objc_msgSend"u8);
        send(view, ObjC.Sel("insertText:replacementRange:"u8), value, new NSRange(NSRange.NotFound, 0));
        ObjC.Release(value);
    }

    private static NSRange RangeOf(nint view, ReadOnlySpan<byte> selector) =>
        ((delegate* unmanaged<nint, nint, NSRange>)LibSystem.Symbol("objc_msgSend"u8))(view, ObjC.Sel(selector));

    // ---- The core on the real view ----

    [TestMethod]
    public void AButtonIsOperableFromTheKeyboardThroughTheView()
    {
        int clicks = 0;
        ApplePlatform platform = new(new WindowTestsTextSystem());
        WindowHost? host = null;
        RunOnMainThread(platform, () =>
        {
            host = WindowHost.Open(platform, new Window("Fuju input test", new Size(200, 120), () => Column(Button("OK", () => clicks++))));
            var window = (MacWindow)host.Window;
            KeyDown(window, 0x30, "\t", "\t");
            KeyDown(window, 0x24, "\r", "\r");
            KeyUp(window, 0x24, "\r", "\r");
            KeyDown(window, 0x31, " ", " ");
            KeyUp(window, 0x31, " ", " ");
            host.Close();
        });
        Assert.AreEqual(2, clicks);
        Assert.IsTrue(host!.IsClosed);
    }

    private sealed class WindowTestsTextSystem : Fuju.Typography.ITextSystem
    {
        public Fuju.Typography.FontId ResolveFont(in Fuju.Typography.FontDescriptor descriptor) => default;

        public Fuju.Typography.FontMetrics GetFontMetrics(Fuju.Typography.FontId font, float size) => new(10, 4, 0, 1, 1, 3, 1);

        public void ShapeRun(ReadOnlySpan<char> text, in Fuju.Typography.ShapingRun run, Fuju.Typography.GlyphBuffer output) => output.EndRun(0);

        public Fuju.Typography.GlyphBitmap RasterizeGlyph(Fuju.Typography.FontId font, ushort glyph, float size, float scale, float subpixelX) => default;
    }

    // ---- Pointer additions ----

    [TestMethod]
    public void PressesCarryTheirClickCountAndModifiers()
    {
        Recorder events = WithWindow((window, _) =>
        {
            nint number = (nint)Msg.Int(window.NativeWindow, ObjC.Sel("windowNumber"u8));
            nint Mouse(nuint type, long clickCount, nuint flags)
            {
                var send = (delegate* unmanaged<nint, nint, nuint, CGPoint, nuint, double, long, nint, long, long, float, nint>)
                    LibSystem.Symbol("objc_msgSend"u8);
                return send(ObjC.Class("NSEvent"u8), ObjC.Sel("mouseEventWithType:location:modifierFlags:timestamp:windowNumber:context:eventNumber:clickCount:pressure:"u8),
                    type, new CGPoint(20, 20), flags, 0, number, 0, 0, clickCount, 1);
            }

            Send(window, "mouseDown:"u8, Mouse(NativeEvents.LeftMouseDown, 1, 0));
            Send(window, "mouseUp:"u8, Mouse(NativeEvents.LeftMouseUp, 1, 0));
            Send(window, "mouseDown:"u8, Mouse(NativeEvents.LeftMouseDown, 2, MacKeys.FlagShift | MacKeys.FlagCommand));
            Send(window, "mouseUp:"u8, Mouse(NativeEvents.LeftMouseUp, 2, MacKeys.FlagShift | MacKeys.FlagCommand));
            Send(window, "mouseMoved:"u8, Mouse(NativeEvents.MouseMoved, 0, MacKeys.FlagOption));
        });

        Assert.HasCount(5, events.Pointers);
        Assert.AreEqual(1, events.Pointers[0].ClickCount);
        Assert.AreEqual(2, events.Pointers[2].ClickCount);
        Assert.AreEqual(2, events.Pointers[3].ClickCount);
        Assert.AreEqual(KeyModifiers.Shift | KeyModifiers.Meta, events.Pointers[2].Modifiers);
        Assert.AreEqual(0, events.Pointers[4].ClickCount);
        Assert.AreEqual(KeyModifiers.Alt, events.Pointers[4].Modifiers);
        Assert.AreEqual(PointerType.Mouse, events.Pointers[0].PointerType);
    }

    // ---- Scrolling ----

    [LibraryImport(Libraries.CoreGraphics)]
    private static partial nint CGEventCreateScrollWheelEvent2(nint source, uint units, uint wheelCount, int wheel1, int wheel2, int wheel3);

    [LibraryImport(Libraries.CoreGraphics)]
    private static partial void CGEventSetIntegerValueField(nint ev, uint field, long value);

    [LibraryImport(Libraries.CoreGraphics)]
    private static partial void CGEventSetFlags(nint ev, ulong flags);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void CFRelease(nint value);

    private const uint ScrollUnitPixel = 0;
    private const uint ScrollUnitLine = 1;
    private const uint FieldScrollPhase = 99;
    private const uint FieldMomentumPhase = 123;

    private static void Scroll(MacWindow window, uint units, int vertical, int horizontal, long phase = 0, long momentum = 0, ulong flags = 0)
    {
        nint cgEvent = CGEventCreateScrollWheelEvent2(0, units, 2, vertical, horizontal, 0);
        if (phase != 0)
            CGEventSetIntegerValueField(cgEvent, FieldScrollPhase, phase);
        if (momentum != 0)
            CGEventSetIntegerValueField(cgEvent, FieldMomentumPhase, momentum);
        CGEventSetFlags(cgEvent, flags);
        nint ev = Msg.Id(ObjC.Class("NSEvent"u8), ObjC.Sel("eventWithCGEvent:"u8), cgEvent);
        CFRelease(cgEvent);
        Send(window, "scrollWheel:"u8, ev);
    }

    [TestMethod]
    public void WheelAndTrackpadScrollingBecomesScrollEventsWithPhases()
    {
        Recorder events = WithWindow((window, _) =>
        {
            Scroll(window, ScrollUnitLine, -1, 0); // A wheel notch towards the user: scroll down.
            Scroll(window, ScrollUnitPixel, 0, 0, phase: 128); // Fingers down.
            Scroll(window, ScrollUnitPixel, -12, 5, phase: 1);
            Scroll(window, ScrollUnitPixel, -7, 0, phase: 2, flags: 0x20000);
            Scroll(window, ScrollUnitPixel, 0, 0, phase: 4);
            Scroll(window, ScrollUnitPixel, -20, 0, momentum: 1);
            Scroll(window, ScrollUnitPixel, -10, 0, momentum: 2);
            Scroll(window, ScrollUnitPixel, 0, 0, momentum: 3);
        });

        foreach (ScrollEvent s in events.Scrolls)
            TestContext.WriteLine($"dx {s.DeltaX} dy {s.DeltaY} precise {s.IsPrecise} phase {s.Phase} momentum {s.IsMomentum} modifiers {s.Modifiers}");
        Assert.HasCount(8, events.Scrolls);

        ScrollEvent wheel = events.Scrolls[0];
        Assert.IsFalse(wheel.IsPrecise);
        Assert.AreEqual(ScrollPhase.None, wheel.Phase);
        Assert.IsGreaterThan(0, wheel.DeltaY, "Positive scrolls down.");
        Assert.AreEqual(0, wheel.DeltaY % MacWindow.PixelsPerLine, 0.001, "Lines are converted at a whole number of pixels per line.");

        Assert.AreEqual(ScrollPhase.MayBegin, events.Scrolls[1].Phase);
        ScrollEvent began = events.Scrolls[2];
        Assert.IsTrue(began.IsPrecise);
        Assert.AreEqual(ScrollPhase.Began, began.Phase);
        Assert.AreEqual(12, began.DeltaY, 0.001);
        Assert.AreEqual(-5, began.DeltaX, 0.001);
        Assert.AreEqual(ScrollPhase.Changed, events.Scrolls[3].Phase);
        Assert.AreEqual(KeyModifiers.Shift, events.Scrolls[3].Modifiers);
        Assert.AreEqual(ScrollPhase.Ended, events.Scrolls[4].Phase);
        Assert.IsFalse(events.Scrolls[4].IsMomentum);

        Assert.IsTrue(events.Scrolls[5].IsMomentum);
        Assert.AreEqual(ScrollPhase.Began, events.Scrolls[5].Phase);
        Assert.AreEqual(20, events.Scrolls[5].DeltaY, 0.001);
        Assert.AreEqual(ScrollPhase.Changed, events.Scrolls[6].Phase);
        Assert.AreEqual(ScrollPhase.Ended, events.Scrolls[7].Phase);
    }

    // ---- Cursor ----

    [TestMethod]
    public void EachCursorShapeHasASystemCursorAndCursorUpdatesApplyTheRequestedOne()
    {
        nint current = 0, pointing = 0, text = 0, arrowAfter = 0, arrow = 0;
        HashSet<nint> distinct = [];
        CursorShape stored = default;
        WithWindow((window, _) =>
        {
            foreach (CursorShape shape in Enum.GetValues<CursorShape>())
            {
                if (shape == CursorShape.Hidden)
                    continue;
                nint cursor = MacCursors.Get(shape);
                Assert.AreNotEqual(0, cursor, shape.ToString());
                distinct.Add(cursor);
            }

            nint cls = ObjC.Class("NSCursor"u8);
            pointing = Msg.Id(cls, ObjC.Sel("pointingHandCursor"u8));
            text = Msg.Id(cls, ObjC.Sel("IBeamCursor"u8));
            arrow = Msg.Id(cls, ObjC.Sel("arrowCursor"u8));

            window.SetCursor(CursorShape.PointingHand);
            stored = window.Cursor;
            Send(window, "cursorUpdate:"u8, NativeEvents.Mouse(NativeEvents.MouseMoved, 20, 20, 0));
            current = Msg.Id(cls, ObjC.Sel("currentCursor"u8));

            window.SetCursor(CursorShape.Hidden);
            Send(window, "cursorUpdate:"u8, NativeEvents.Mouse(NativeEvents.MouseMoved, 20, 20, 0));
            window.SetCursor(CursorShape.Arrow);
            Send(window, "cursorUpdate:"u8, NativeEvents.Mouse(NativeEvents.MouseMoved, 20, 20, 0));
            arrowAfter = Msg.Id(cls, ObjC.Sel("currentCursor"u8));
        });

        Assert.AreEqual(CursorShape.PointingHand, stored);
        Assert.AreEqual(pointing, current);
        Assert.AreNotEqual(pointing, text);
        Assert.AreEqual(arrow, arrowAfter);
        // Help, Wait, Progress and Move have no AppKit cursor and share the arrow.
        Assert.AreEqual(Enum.GetValues<CursorShape>().Length - 1 - 4, distinct.Count);
    }

    // ---- Clipboard ----

    [TestMethod]
    public void TextRoundTripsThroughAPasteboard()
    {
        string? read = "unset", afterClear = "unset";
        bool written = false;
        nint general = 0, generalExpected = 0;
        MainThread.Invoke(() =>
        {
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            AppKit.EnsureLoaded();
            nint cls = ObjC.Class("NSPasteboard"u8);

            // A private pasteboard, so the test never touches the user's clipboard.
            nint pasteboard = Msg.Id(cls, ObjC.Sel("pasteboardWithUniqueName"u8));
            using (var clipboard = new MacClipboard(pasteboard))
            {
                written = clipboard.SetTextAsync("héllo, 世界 🌍").Result;
                read = clipboard.GetTextAsync().Result;
                Msg.Int(pasteboard, ObjC.Sel("clearContents"u8));
                afterClear = clipboard.GetTextAsync().Result;
                Assert.IsTrue(clipboard.GetTextAsync(new CancellationToken(true)).IsCanceled);
            }

            Msg.Void(pasteboard, ObjC.Sel("releaseGlobally"u8));

            using var platform = new ApplePlatform();
            general = ((MacClipboard)platform.Clipboard!).Pasteboard;
            generalExpected = Msg.Id(cls, ObjC.Sel("generalPasteboard"u8));
            Assert.AreEqual(KeyModifiers.Meta, platform.PrimaryModifier);
        }, TestTimeout);

        Assert.IsTrue(written);
        Assert.AreEqual("héllo, 世界 🌍", read);
        Assert.IsNull(afterClear);
        Assert.AreEqual(generalExpected, general, "The platform's clipboard is the general pasteboard.");
    }

    // ---- Window focus ----

    [TestMethod]
    public void AWindowOfAnInactiveApplicationIsNotFocused()
    {
        bool focusedAtStart = true;
        Recorder events = WithWindow((window, _) =>
        {
            focusedAtStart = window.IsFocused;
            // The delegate is told the window became key; the application is still inactive.
            Msg.Void(Msg.Id(window.NativeWindow, ObjC.Sel("delegate"u8)), ObjC.Sel("windowDidBecomeKey:"u8), 0);
        });
        if (events.Focus.Count > 0 || focusedAtStart)
            Assert.Inconclusive("The test process is the active application, so this case cannot be observed.");
        Assert.IsEmpty(events.Focus);
    }

    /// <summary>Takes key focus: activates the application for a moment, then gives activation back.</summary>
    [TestMethod]
    public void WindowFocusFollowsKeyStatusAndActivation()
    {
        bool activated = false;
        List<KeyEvent> keysThroughTheApplication = [];
        List<string> text = [];
        Recorder events = WithWindow((window, events) =>
        {
            nint app = Msg.Id(ObjC.Class("NSApplication"u8), ObjC.Sel("sharedApplication"u8));
            Msg.Void(app, ObjC.Sel("activate"u8));
            Msg.Void(window.NativeWindow, ObjC.Sel("makeKeyAndOrderFront:"u8), 0);
            RunLoopUntil(() => window.IsFocused, 1);
            if (!window.IsFocused)
            {
                // Cooperative activation refuses a process that is not frontmost; the older call still works.
                Msg.Void(app, ObjC.Sel("activateIgnoringOtherApps:"u8), (byte)1);
                RunLoopUntil(() => window.IsFocused, 2);
            }
            activated = window.IsFocused;
            if (activated)
            {
                // The real dispatch path: NSApplication -> key window -> first responder.
                window.SetTextInput(new TextInputState(true, new Rect(10, 10, 1, 16), TextInputPurpose.Text));
                nint number = (nint)Msg.Int(window.NativeWindow, ObjC.Sel("windowNumber"u8));
                Msg.Void(app, ObjC.Sel("sendEvent:"u8), NativeEvents.Key(NativeEvents.KeyDownType, 0x00, "a", "a", windowNumber: number));
                Msg.Void(app, ObjC.Sel("sendEvent:"u8), NativeEvents.Key(NativeEvents.KeyDownType, 0x28, "k", "k", MacKeys.FlagCommand, windowNumber: number));
                keysThroughTheApplication.AddRange(events.Keys);
                text.AddRange(events.Text);
            }

            Msg.Void(app, ObjC.Sel("deactivate"u8));
            RunLoopUntil(() => !window.IsFocused, 2);
        });

        if (!activated)
            Assert.Inconclusive("The system did not let the test process activate (another application kept focus).");
        TestContext.WriteLine("focus changes: " + string.Join(", ", events.Focus));
        Assert.IsTrue(events.Focus[0]);
        Assert.IsFalse(events.Focus[^1], "Deactivating the application takes focus from the window.");
        Assert.HasCount(2, keysThroughTheApplication);
        Assert.AreEqual((Key)'k', keysThroughTheApplication[1].Key, "Command+K, which no menu item claims, reaches the view.");
        Assert.AreEqual(KeyModifiers.Meta, keysThroughTheApplication[1].Modifiers);
        CollectionAssert.AreEqual(new[] { "text a" }, text);
    }

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial int CFRunLoopRunInMode(nint mode, double seconds, byte returnAfterSourceHandled);

    /// <summary>Runs the run loop until a condition holds or a time passes.</summary>
    private static void RunLoopUntil(Func<bool> condition, double seconds)
    {
        nint mode = LibSystem.PointerSymbol("kCFRunLoopDefaultMode"u8);
        DateTime end = DateTime.UtcNow.AddSeconds(seconds);
        while (!condition() && DateTime.UtcNow < end)
            CFRunLoopRunInMode(mode, 0.02, 1);
    }
}
