using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Platform;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// Keyboard, text input, scrolling, the cursor and the clipboard on the real AppKit event loop.
/// </summary>
/// <remarks>
/// Events are synthesised with <c>NSEvent</c> (and Core Graphics for scrolling) and handed straight to
/// the content view, so that no window becomes key and the application is not activated.
/// </remarks>
[TestClass]
public sealed unsafe partial class InputTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);
    private const double WatchdogSeconds = 10;

    private sealed class Recorder : IWindowEvents
    {
        public readonly List<KeyEvent> Keys = [];
        public readonly List<string> Text = [];
        public readonly List<ScrollEvent> Scrolls = [];
        public readonly List<PinchEvent> Pinches = [];
        public void OnPinch(in PinchEvent e) => Pinches.Add(e);
        public Func<KeyEvent, bool>? Handle;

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
        Assert.AreEqual(KeyModifiers.Meta | KeyModifiers.Shift, Translate(0x06, "Z", "Z", command | shift).Modifiers);
        Assert.AreEqual((Key)'s', Translate(0x01, "ß", "s", command | option).Key);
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
            NSRange reported = new(0, 1);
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

    [LibraryImport(Libraries.CoreGraphics)]
    private static partial nint CGEventCreate(nint source);
    [LibraryImport(Libraries.CoreGraphics)]
    private static partial void CGEventSetType(nint ev, uint type);
    [LibraryImport(Libraries.CoreGraphics)]
    private static partial void CGEventSetDoubleValueField(nint ev, uint field, double value);

    // A gesture event as the window server makes it: an event of the gesture type (29) whose fields say which gesture
    // (110: 8 magnifies, 5 rotates), its phase (132) and its step (113: the magnification, or the degrees turned). Core
    // Graphics declares none of these; AppKit reads such an event back as a magnify or a rotate event with that phase
    // and value, which is what the window is given.
    private static void Gesture(MacWindow window, bool rotate, long phase, double value)
    {
        nint cgEvent = CGEventCreate(0);
        CGEventSetType(cgEvent, 29);
        CGEventSetIntegerValueField(cgEvent, 110, rotate ? 5 : 8);
        CGEventSetIntegerValueField(cgEvent, 132, phase);
        CGEventSetDoubleValueField(cgEvent, 113, value);
        nint ev = Msg.Id(ObjC.Class("NSEvent"u8), ObjC.Sel("eventWithCGEvent:"u8), cgEvent);
        CFRelease(cgEvent);
        Send(window, rotate ? "rotateWithEvent:"u8 : "magnifyWithEvent:"u8, ev);
    }

    [TestMethod]
    public void MagnifyingAndRotatingAtOnceIsOnePinch()
    {
        Recorder events = WithWindow((window, _) =>
        {
            Gesture(window, rotate: false, phase: 1, 0);
            Gesture(window, rotate: true, phase: 1, 0);
            Gesture(window, rotate: false, phase: 2, 0.1);
            Gesture(window, rotate: true, phase: 2, 10); // Counterclockwise, in degrees.
            Gesture(window, rotate: false, phase: 4, 0);
            Gesture(window, rotate: true, phase: 2, 5);
            Gesture(window, rotate: true, phase: 4, 0);
        });

        CollectionAssert.AreEqual(
            new[] { Fuju.Input.PinchPhase.Started, Fuju.Input.PinchPhase.Changed, Fuju.Input.PinchPhase.Changed, Fuju.Input.PinchPhase.Changed, Fuju.Input.PinchPhase.Ended },
            events.Pinches.ConvertAll(e => e.Phase).ToArray(), "it starts with the first to begin and ends with the last to end");
        Assert.AreEqual(1.1f, events.Pinches[1].Scale, 0.0001f);
        Assert.AreEqual(0, events.Pinches[1].Rotation);
        Assert.AreEqual(1.1f, events.Pinches[2].Scale, 0.0001f);
        Assert.AreEqual(-10 * MathF.PI / 180, events.Pinches[2].Rotation, 0.0001f);
        Assert.AreEqual(1.1f, events.Pinches[4].Scale, 0.0001f);
        Assert.AreEqual(-15 * MathF.PI / 180, events.Pinches[4].Rotation, 0.0001f, "clockwise, in radians");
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
        nint current = 0, pointing = 0, arrowAfter = 0, arrow = 0;
        HashSet<nint> distinct = [];
        CursorShape stored = default;
        WithWindow((window, _) =>
        {
            nint cls = ObjC.Class("NSCursor"u8);
            pointing = Msg.Id(cls, ObjC.Sel("pointingHandCursor"u8));
            arrow = Msg.Id(cls, ObjC.Sel("arrowCursor"u8));
            foreach (CursorShape shape in Enum.GetValues<CursorShape>())
            {
                if (shape == CursorShape.Hidden)
                    continue;
                nint cursor = MacCursors.Get(shape);
                Assert.AreNotEqual(0, cursor, shape.ToString());
                if (shape is CursorShape.Help or CursorShape.Wait or CursorShape.Progress or CursorShape.Move)
                    Assert.AreEqual(arrow, cursor, shape.ToString());
                else
                    Assert.IsTrue(distinct.Add(cursor), shape + " shares another shape's cursor");
            }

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
        Assert.AreEqual(arrow, arrowAfter);
    }

    // ---- Clipboard ----

    [TestMethod]
    public void AnInlineCopyRoundTripsThroughAPrivatePasteboardUntilAnotherWrite()
    {
        MainThread.Invoke(() =>
        {
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            AppKit.EnsureLoaded();
            nint pasteboard = Msg.Id(ObjC.Class("NSPasteboard"u8), ObjC.Sel("pasteboardWithUniqueName"u8));
            try
            {
                using var clipboard = new MacClipboard(pasteboard);
                var draft = new InlineDocument();
                var person = new InlineToken(42, "@王");
                draft.TryReset(new InlineFragment(InlineSegment.FromText("Hi\n"), InlineSegment.FromToken(person)));
                draft.CopyAsync(clipboard, 0, draft.Length).GetAwaiter().GetResult();
                var (text, fragment) = draft.ReadPasteAsync(clipboard).Result;
                Assert.AreEqual("Hi\n@王", text);
                Assert.AreSame(person, fragment!.Segments[1].Token);
                Assert.IsTrue(clipboard.SetTextAsync(text!).Result);
                Assert.IsNull(draft.ReadPasteAsync(clipboard).Result.Fragment);
            }
            finally
            {
                Msg.Void(pasteboard, ObjC.Sel("releaseGlobally"u8));
            }
        }, TestTimeout);
    }

    [TestMethod]
    public void ContentWritesEachFormatUnderItsPasteboardType()
    {
        Dictionary<string, string?> formats = [];
        string[] plainOnly = [], afterText = [];
        int items = 0;
        bool written = false;
        MainThread.Invoke(() =>
        {
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            AppKit.EnsureLoaded();
            nint pasteboard = Msg.Id(ObjC.Class("NSPasteboard"u8), ObjC.Sel("pasteboardWithUniqueName"u8));
            using (var clipboard = new MacClipboard(pasteboard))
            {
                var content = new ClipboardContent("héllo 世界");
                content.Set("text/html", "<b>héllo</b> 世界");
                content.Set("text/markdown", "**héllo** 世界");
                content.Set("application/x-fuju-test", "custom ✓");
                written = clipboard.SetContentAsync(content).Result;
                items = (int)Msg.UInt(Msg.Id(pasteboard, ObjC.Sel("pasteboardItems"u8)), ObjC.Sel("count"u8));
                foreach (string type in (string[])["public.utf8-plain-text", "public.html", "net.daringfireball.markdown", "application/x-fuju-test"])
                    formats[type] = ReadUtf8(pasteboard, type);

                Assert.IsTrue(clipboard.SetContentAsync(new ClipboardContent("plain")).Result);
                plainOnly = PasteboardTypes(pasteboard);
                Assert.IsTrue(clipboard.SetContentAsync(content).Result);
                Assert.IsTrue(clipboard.SetTextAsync("text").Result);
                afterText = PasteboardTypes(pasteboard);
            }

            Msg.Void(pasteboard, ObjC.Sel("releaseGlobally"u8));
        }, TestTimeout);

        Assert.IsTrue(written);
        Assert.AreEqual(1, items, "One item carries every format.");
        Assert.AreEqual("héllo 世界", formats["public.utf8-plain-text"]);
        Assert.AreEqual("<b>héllo</b> 世界", formats["public.html"]);
        Assert.AreEqual("**héllo** 世界", formats["net.daringfireball.markdown"]);
        Assert.AreEqual("custom ✓", formats["application/x-fuju-test"], "A type the system does not know goes under its MIME type.");
        CollectionAssert.DoesNotContain(plainOnly, "public.html");
        CollectionAssert.Contains(plainOnly, "public.utf8-plain-text");
        CollectionAssert.AreEquivalent(plainOnly, afterText, "Text written afterwards replaces every format.");
    }

    [TestMethod]
    public void AnotherApplicationsFormatsAreReadUnderTheTypesContentIsWrittenUnder()
    {
        string? html = null, markdown = null, plain = null, custom = null, missing = null;
        bool hasHtml = false, hasMarkdown = false, hasPlain = false, hasMissing = true;
        MainThread.Invoke(() =>
        {
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            AppKit.EnsureLoaded();
            nint pasteboard = Msg.Id(ObjC.Class("NSPasteboard"u8), ObjC.Sel("pasteboardWithUniqueName"u8));

            // As another application writes them: data under each type, without plain text.
            Msg.Int(pasteboard, ObjC.Sel("clearContents"u8));
            WriteUtf8(pasteboard, "public.html", "<meta charset='utf-8'><b>héllo</b> 世界");
            WriteUtf8(pasteboard, "net.daringfireball.markdown", "**héllo**");
            WriteUtf8(pasteboard, "application/x-fuju-test", "custom ✓");
            using (var clipboard = new MacClipboard(pasteboard))
            {
                html = clipboard.GetFormatAsync("text/html").Result;
                markdown = clipboard.GetFormatAsync("text/markdown").Result;
                custom = clipboard.GetFormatAsync("Application/X-Fuju-Test").Result; // MIME types are case-insensitive
                plain = clipboard.GetFormatAsync("text/plain").Result;
                missing = clipboard.GetFormatAsync("text/rtf").Result;
                hasHtml = clipboard.HasFormatAsync("text/html").Result;
                hasMarkdown = clipboard.HasFormatAsync("text/markdown").Result;
                hasPlain = clipboard.HasFormatAsync("text/plain").Result;
                hasMissing = clipboard.HasFormatAsync("text/rtf").Result;
            }

            Msg.Void(pasteboard, ObjC.Sel("releaseGlobally"u8));
        }, TestTimeout);

        Assert.AreEqual("<meta charset='utf-8'><b>héllo</b> 世界", html);
        Assert.AreEqual("**héllo**", markdown);
        Assert.AreEqual("custom ✓", custom);
        Assert.IsNull(plain);
        Assert.IsNull(missing);
        Assert.IsTrue(hasHtml);
        Assert.IsTrue(hasMarkdown);
        Assert.IsFalse(hasPlain);
        Assert.IsFalse(hasMissing);
    }

    [TestMethod]
    public void ImagesRoundTripThroughAPrivatePasteboard()
    {
        MainThread.Invoke(() =>
        {
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            AppKit.EnsureLoaded();
            nint pasteboard = Msg.Id(ObjC.Class("NSPasteboard"u8), ObjC.Sel("pasteboardWithUniqueName"u8));
            try
            {
                using var clipboard = new MacClipboard(pasteboard);
                byte[] png = Convert.FromBase64String(
                    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==");
                Assert.IsTrue(clipboard.SetImageAsync(png).Result);
                Assert.IsTrue(clipboard.HasImage == true);
                CollectionAssert.Contains(PasteboardTypes(pasteboard), "public.png");
                CollectionAssert.AreEqual(png, clipboard.GetImageAsync().Result);
                Assert.IsTrue(clipboard.SetTextAsync("text").Result);
                Assert.IsFalse(clipboard.HasImage == true, "text written afterwards replaces the image");
                Assert.IsNull(clipboard.GetImageAsync().Result);
            }
            finally
            {
                Msg.Void(pasteboard, ObjC.Sel("releaseGlobally"u8));
            }
        }, TestTimeout);
    }

    [TestMethod]
    public void FilesAndFoldersRoundTripThroughAPrivatePasteboard()
    {
        string folder = Directory.CreateTempSubdirectory("fuju-clipboard").FullName;
        string first = Path.Combine(folder, "a b 世界.txt");
        string second = Path.Combine(folder, "100% #1.png");
        File.WriteAllText(first, "a");
        File.WriteAllBytes(second, []);
        try
        {
            MainThread.Invoke(() =>
            {
                using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
                AppKit.EnsureLoaded();
                nint pasteboard = Msg.Id(ObjC.Class("NSPasteboard"u8), ObjC.Sel("pasteboardWithUniqueName"u8));
                try
                {
                    using var clipboard = new MacClipboard(pasteboard);
                    IClipboard system = clipboard;
                    Assert.IsTrue(clipboard.SetTextAsync("text").Result);
                    Assert.IsTrue(clipboard.HasFiles == false);
                    Assert.IsNull(clipboard.GetFilesAsync().Result);

                    Assert.IsFalse(clipboard.SetFilesAsync([]).Result);
                    Assert.AreEqual("text", clipboard.GetTextAsync().Result, "no files leave the clipboard as it was");

                    Assert.IsTrue(clipboard.SetFilesAsync([StorageItem.FromPath(first), StorageItem.FromPath(second), StorageItem.FromPath(folder)], cut: true).Result);
                    Assert.IsTrue(clipboard.HasFiles == true);
                    Assert.IsTrue(clipboard.HasImage == false, "an image file is a file, not an image");
                    Assert.IsNull(clipboard.GetImageAsync().Result);
                    Assert.IsFalse(system.SupportsCutFiles);
                    Assert.IsFalse(system.HasCutFilesAsync().Result);
                    StorageItem[]? files = clipboard.GetFilesAsync().Result;
                    Assert.IsNotNull(files);
                    CollectionAssert.AreEqual(new[] { Path.GetFileName(first), Path.GetFileName(second), Path.GetFileName(folder) }, Array.ConvertAll(files, f => f.Name));
                    Assert.IsInstanceOfType<FolderItem>(files[2]);

                    Assert.IsTrue(clipboard.SetTextAsync("text").Result);
                    Assert.IsTrue(clipboard.HasFiles == false, "text written afterwards replaces the files");
                }
                finally
                {
                    Msg.Void(pasteboard, ObjC.Sel("releaseGlobally"u8));
                }
            }, TestTimeout);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void ATiffImageOnThePasteboardIsPastedAsPng()
    {
        MainThread.Invoke(() =>
        {
            using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
            AppKit.EnsureLoaded();
            nint pasteboard = Msg.Id(ObjC.Class("NSPasteboard"u8), ObjC.Sel("pasteboardWithUniqueName"u8));
            byte[] tiff = Convert.FromBase64String(
                "SUkqAAgAAAAKAAABBAABAAAAAgAAAAEBBAABAAAAAgAAAAIBAwADAAAAhgAAAAMBAwABAAAAAQAAAAYBAwABAAAAAgAAABEBBAABAAAAjAAAABUBAwABAAAAAwAAABYBBAABAAAAAgAAABcBBAABAAAADAAAABwBAwABAAAAAQAAAAAAAAAIAAgACAD/AAD/AAD/AAD/AAA=");
            try
            {
                using var clipboard = new MacClipboard(pasteboard);
                Msg.Int(pasteboard, ObjC.Sel("clearContents"u8));
                WriteData(pasteboard, "public.tiff", tiff);
                Assert.IsTrue(clipboard.HasImage == true);
                byte[]? pasted = clipboard.GetImageAsync().Result;
                Assert.IsNotNull(pasted);
                Fuju.Imaging.DecodedImage image = new Fuju.Imaging.PngDecoder().Decode(pasted, default, CancellationToken.None);
                Assert.AreEqual(2, image.Width);
                Assert.AreEqual(2, image.Height);
            }
            finally
            {
                Msg.Void(pasteboard, ObjC.Sel("releaseGlobally"u8));
            }
        }, TestTimeout);
    }

    private static void WriteUtf8(nint pasteboard, string type, string text) =>
        WriteData(pasteboard, type, System.Text.Encoding.UTF8.GetBytes(text));

    private static void WriteData(nint pasteboard, string type, byte[] bytes)
    {
        nint name = Foundation.NewString(type);
        fixed (byte* p = bytes)
        {
            nint data = Msg.Id(ObjC.Class("NSData"u8), ObjC.Sel("dataWithBytes:length:"u8), (nint)p, (nuint)bytes.Length);
            Assert.AreNotEqual(0, Msg.Bool(pasteboard, ObjC.Sel("setData:forType:"u8), data, name), type);
        }

        ObjC.Release(name);
    }

    private static string? ReadUtf8(nint pasteboard, string type)
    {
        nint name = Foundation.NewString(type);
        nint data = Msg.Id(pasteboard, ObjC.Sel("dataForType:"u8), name);
        ObjC.Release(name);
        if (data == 0)
            return null;
        int length = (int)Msg.UInt(data, ObjC.Sel("length"u8));
        return System.Text.Encoding.UTF8.GetString((byte*)Msg.Id(data, ObjC.Sel("bytes"u8)), length);
    }

    private static string[] PasteboardTypes(nint pasteboard)
    {
        nint types = Msg.Id(pasteboard, ObjC.Sel("types"u8));
        string[] result = new string[(int)Msg.UInt(types, ObjC.Sel("count"u8))];
        for (int i = 0; i < result.Length; i++)
            result[i] = Foundation.ToManaged(Msg.Id(types, ObjC.Sel("objectAtIndex:"u8), (nuint)i))!;
        return result;
    }
}
