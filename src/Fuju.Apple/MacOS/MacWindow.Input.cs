using Fuju.Apple.Interop;
using Fuju.Input;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>
/// Keyboard, text input, scrolling, the cursor and window focus for <see cref="MacWindow"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Keys and text.</b> The content view is the window's first responder. <c>keyDown:</c> reports the
/// press to the core first. A focused text box has the press interpreted at its place in the route
/// (<see cref="InterpretKey"/>, <c>interpretKeyEvents:</c>; see <c>MacWindow.TextCommands.cs</c>); a press
/// the core leaves unhandled and nobody interpreted goes, while text input is active, to the view's
/// <c>NSTextInputContext</c>. Either way dead keys and the input method apply and answer through the view's
/// <c>NSTextInputClient</c> methods: <c>insertText:</c> becomes <see cref="IWindowEvents.OnTextInput"/>,
/// marked text becomes a composition, and <c>doCommandBySelector:</c> becomes
/// <see cref="IWindowEvents.OnTextCommand"/>. While marked text exists, presses go to the input context
/// directly. Unhandled presses are dropped rather than passed up the responder chain, which would beep.
/// Key presses with <c>Command</c> reach <c>keyDown:</c> only if no menu item claims them first; a menu
/// item's standard action (<c>copy:</c>, <c>paste:</c>, <c>undo:</c>...) reaches the text box through the view.
/// </para>
/// <para>
/// The text input client's document is the text box's text (<see cref="TextInputContent"/>), its offsets the core's
/// UTF-16 ones, read when the input method asks (<c>attributedSubstringForProposedRange:actualRange:</c>), with the
/// marked text in it where the composition is. So the input method sees the selection and the text around the caret,
/// finds where any range is shown and which character is under a point, and replaces ranges: the accent menu's
/// choice replaces the letter before the caret, and reconversion turns committed text back into a composition in its
/// place. A text box that keeps its text to itself (a password box) shows the input method its marked text alone and
/// the caret rectangle.
/// </para>
/// <para>
/// <b>Focus</b> is the window being key in the active application; it is re-read when the window
/// becomes or resigns key and when the application activates or deactivates.
/// </para>
/// </remarks>
internal sealed unsafe partial class MacWindow
{
    /// <summary>Logical pixels per line for wheels that scroll in lines, as WebKit and Chromium use on macOS.</summary>
    internal const float PixelsPerLine = 40;

    private bool _focused;
    private CursorShape _cursor;
    private bool _cursorHidden;
    private TextInputState _textInput;
    private char[] _text = new char[32];
    private char[] _marked = new char[32];
    private int _markedLength;
    private NSRange _markedSelection;
    private int _inputMethodCalls;

    /// <inheritdoc />
    public bool IsFocused => _focused;

    /// <summary>The cursor last asked for, for tests.</summary>
    internal CursorShape Cursor => _cursor;

    /// <summary>The text input state last set, for tests.</summary>
    internal TextInputState TextInput => _textInput;

    /// <summary>Whether marked text (a composition) is in progress, for tests.</summary>
    internal bool HasMarkedText => _markedLength > 0;

    // ---- Keyboard ----

    /// <summary><c>keyDown:</c>.</summary>
    internal void OnKeyDown(nint ev)
    {
        if (_closed)
            return;
        if (_textInput.IsActive && _markedLength > 0)
        {
            SendToInputContext(ev);
            return;
        }

        KeyEvent keyEvent = MacKeys.Translate(ev, KeyEventKind.Down);
        nint outerEvent = _keyEvent;
        bool outerInterpreted = _keyInterpreted;
        _keyEvent = ev;
        _keyInterpreted = false;
        bool handled;
        bool interpreted;
        try
        {
            handled = _events.OnKey(keyEvent); // A text box may have it interpreted meanwhile (InterpretKey).
        }
        finally
        {
            interpreted = _keyInterpreted;
            _keyEvent = outerEvent;
            _keyInterpreted = outerInterpreted;
        }

        if (!handled && !interpreted && !_closed && _textInput.IsActive)
            SendToInputContext(ev);
    }

    /// <summary><c>keyUp:</c>.</summary>
    internal void OnKeyUp(nint ev)
    {
        if (_closed)
            return;
        KeyEvent keyEvent = MacKeys.Translate(ev, KeyEventKind.Up);
        _events.OnKey(keyEvent);
    }

    /// <summary><c>flagsChanged:</c>: a modifier key went down or up.</summary>
    internal void OnFlagsChanged(nint ev)
    {
        if (_closed || !MacKeys.TranslateFlagsChanged(ev, out KeyEvent keyEvent))
            return;
        _events.OnKey(keyEvent);
        if (Msg.UShort(ev, AppKit.Sel.KeyCode) == MacKeys.VkCapsLock && !_closed)
            _events.OnKey(keyEvent with { Kind = KeyEventKind.Up });
    }

    /// <summary>
    /// A click on the marked text goes to the input method first, as a text view's does: it may move among the clauses
    /// (<c>characterIndexForPoint:</c>). A click it does not take, and any click elsewhere, goes on to the core.
    /// </summary>
    private bool InputMethodTakesClick(nint ev, Point inView)
    {
        if (!ShowsText || _markedLength == 0)
            return false;
        NSRange marked = MarkedRange;
        Point origin = TextInputOrigin;
        int index = _events.HitTestText(new Point(inView.X - origin.X, inView.Y - origin.Y));
        if (marked.Location == NSRange.NotFound || index < 0 || (nuint)index < marked.Location || (nuint)index >= marked.Location + marked.Length)
            return false;
        nint context = Msg.Id(_view, AppKit.Sel.InputContext);
        return context != 0 && (Msg.Bool(context, AppKit.Sel.HandleEvent, ev) != 0 || _closed);
    }

    private void SendToInputContext(nint ev)
    {
        nint context = Msg.Id(_view, AppKit.Sel.InputContext);
        if (context != 0)
            Msg.Bool(context, AppKit.Sel.HandleEvent, ev);
    }

    // ---- NSTextInputClient: the document is the text box's text (or, without it, the marked text) ----

    /// <summary>
    /// Whether the input method sees the text box's text: its document is then the whole text, offsets the core's UTF-16
    /// ones. Otherwise (a password box) the document is the marked text alone.
    /// </summary>
    private bool ShowsText => _textInput.IsActive && _textInput.Content.IsAvailable;

    /// <summary>The length of the input method's document.</summary>
    private int DocumentLength => ShowsText ? _textInput.Content.Length : _markedLength;

    /// <summary><c>insertText:replacementRange:</c>: committed text, in place of a range when one is given.</summary>
    internal void InsertText(nint text, NSRange replacement)
    {
        if (_closed)
            return;
        using InputMethodCall call = new(this);
        int length = Foundation.ReadCharacters(text, ref _text);
        if (ShowsText && replacement.Location != NSRange.NotFound && !IsMarkedRange(replacement))
        {
            // The accent menu's choice for the letter before the caret, a reconverted or corrected word.
            CommitMarkedText();
            (int start, int end) = Clamp(replacement);
            if (!_closed)
                _events.OnTextReplace(start, end - start, _text.AsSpan(0, length));
            return;
        }

        bool composing = _markedLength > 0;
        _markedLength = 0;
        if (length > 0)
            _events.OnTextInput(_text.AsSpan(0, length));
        if (composing && !_closed)
            _events.OnCompositionEnd();
    }

    /// <summary>
    /// <c>setMarkedText:selectedRange:replacementRange:</c>: the composition changed. With a range in the text, the
    /// composition takes that range's place (reconversion: the input method converts committed text again).
    /// </summary>
    internal void SetMarkedText(nint text, NSRange selection, NSRange replacement)
    {
        if (_closed)
            return;
        using InputMethodCall call = new(this);
        if (ShowsText && replacement.Location != NSRange.NotFound && !IsMarkedRange(replacement))
        {
            CommitMarkedText();
            (int start, int end) = Clamp(replacement);
            if (_closed)
                return;
            if (Foundation.ReadCharacters(text, ref _marked) == 0)
            {
                _events.OnTextReplace(start, end - start, default);
                return;
            }

            _events.OnTextSelect(start, end); // The composition starts in place of the selection, which it restores if cancelled.
            if (_closed)
                return;
        }

        bool composing = _markedLength > 0;
        int length = Foundation.ReadCharacters(text, ref _marked);
        _markedLength = length;
        if (length == 0)
        {
            if (composing)
                _events.OnCompositionEnd();
            return;
        }

        int first = (int)Math.Min(selection.Location, (nuint)length);
        int selected = (int)Math.Min(selection.Length, (nuint)(length - first));
        _markedSelection = new NSRange((nuint)first, (nuint)selected);
        if (!composing)
            _events.OnCompositionStart();
        if (!_closed)
            _events.OnCompositionUpdate(_marked.AsSpan(0, length), first, selected, ReadClauses(text, length));
    }

    /// <summary><c>unmarkText</c>: the input method accepts the composition as it stands.</summary>
    internal void UnmarkText()
    {
        if (_closed || _markedLength == 0)
            return;
        using InputMethodCall call = new(this);
        CommitMarkedText();
    }

    /// <summary>The marked text, as it stands, becomes text.</summary>
    private void CommitMarkedText()
    {
        if (_markedLength == 0)
            return;
        int length = _markedLength;
        _markedLength = 0;
        _events.OnTextInput(_marked.AsSpan(0, length));
        if (!_closed)
            _events.OnCompositionEnd();
    }

    /// <summary><c>selectedRange</c>: inside marked text, the input method's own selection there.</summary>
    internal NSRange SelectedRange
    {
        get
        {
            if (!ShowsText)
                return _markedLength > 0 ? _markedSelection : new NSRange(0, 0);
            TextInputContent content = _textInput.Content;
            if (_markedLength > 0 && content.CompositionLength > 0)
            {
                nuint first = Math.Min(_markedSelection.Location, (nuint)content.CompositionLength);
                nuint length = Math.Min(_markedSelection.Length, (nuint)content.CompositionLength - first);
                return new NSRange((nuint)content.CompositionStart + first, length);
            }

            return new NSRange((nuint)content.SelectionStart, (nuint)(content.SelectionEnd - content.SelectionStart));
        }
    }

    /// <summary><c>markedRange</c>.</summary>
    internal NSRange MarkedRange
    {
        get
        {
            if (_markedLength == 0)
                return new NSRange(NSRange.NotFound, 0);
            if (!ShowsText)
                return new NSRange(0, (nuint)_markedLength);
            TextInputContent content = _textInput.Content;
            return content.CompositionLength > 0
                ? new NSRange((nuint)content.CompositionStart, (nuint)content.CompositionLength)
                : new NSRange(NSRange.NotFound, 0);
        }
    }

    /// <summary>
    /// <c>attributedSubstringForProposedRange:actualRange:</c>: the characters of a range of the document, as a plain
    /// attributed string (autoreleased), or nil for a range that starts past its end.
    /// </summary>
    internal nint AttributedSubstring(NSRange range, NSRange* actualRange)
    {
        if (_closed || range.Location == NSRange.NotFound || range.Location > (nuint)DocumentLength)
            return 0;
        (int start, int end) = Clamp(range);
        string text = ShowsText ? _events.ReadText(start, end - start) : new string(_marked, start, end - start);
        if (actualRange != null)
            *actualRange = new NSRange((nuint)start, (nuint)text.Length);
        nint characters = Foundation.NewString(text);
        nint attributed = Msg.Id(Msg.Id(ObjC.Class("NSAttributedString"u8), Foundation.Sel.Alloc), AppKit.Sel.InitWithString, characters);
        ObjC.Release(characters);
        return Msg.Id(attributed, AppKit.Sel.Autorelease);
    }

    /// <summary>
    /// <c>firstRectForCharacterRange:actualRange:</c>, in screen coordinates: where the range's first line is shown, for
    /// the candidate window and the accent menu. Without the text it is the caret.
    /// </summary>
    internal CGRect FirstRect(NSRange range, NSRange* actualRange)
    {
        if (_closed)
            return default;
        Rect bounds = default;
        if (ShowsText && range.Location != NSRange.NotFound)
        {
            (int start, int end) = Clamp(range);
            range = new NSRange((nuint)start, (nuint)(end - start));
            bounds = _events.ReadTextBounds(start, end - start);
            Point origin = TextInputOrigin;
            bounds = bounds.Offset(origin.X, origin.Y);
        }

        if (actualRange != null)
            *actualRange = range;
        if (bounds.Height <= 0)
            bounds = _textInput.CaretBounds;
        CGRect inView = new(bounds.X, bounds.Y, Math.Max(bounds.Width, 1), bounds.Height);
        CGRect inWindow = Msg.Rect(_view, AppKit.Sel.ConvertRectToView, inView, 0);
        return Msg.Rect(_window, AppKit.Sel.ConvertRectToScreen, inWindow);
    }

    /// <summary><c>characterIndexForPoint:</c>: the character under a point on the screen, or none.</summary>
    internal nuint CharacterIndex(CGPoint point)
    {
        if (_closed || !ShowsText)
            return NSRange.NotFound;
        CGRect inWindow = Msg.Rect(_window, AppKit.Sel.ConvertRectFromScreen, new CGRect(point.X, point.Y, 0, 0));
        CGPoint inView = Msg.Point(_view, AppKit.Sel.ConvertPointFromView, inWindow.Origin, 0);
        Point origin = TextInputOrigin;
        int index = _events.HitTestText(new Point((float)inView.X - origin.X, (float)inView.Y - origin.Y));
        return index < 0 ? NSRange.NotFound : (nuint)index;
    }

    /// <summary>Whether a range is the marked text's: replacing it is the composition's own business.</summary>
    private bool IsMarkedRange(NSRange range)
    {
        NSRange marked = MarkedRange;
        return _markedLength > 0 && range.Location == marked.Location && range.Length == marked.Length;
    }

    /// <summary>A range of the document, clamped to it.</summary>
    private (int Start, int End) Clamp(NSRange range)
    {
        int length = DocumentLength;
        int start = (int)Math.Min(range.Location, (nuint)length);
        return (start, (int)Math.Min(range.Length, (nuint)(length - start)) + start);
    }

    /// <summary>Marks a call from the input method: what the core reports during it is the input method's own doing.</summary>
    private readonly ref struct InputMethodCall
    {
        private readonly MacWindow _window;

        public InputMethodCall(MacWindow window)
        {
            _window = window;
            window._inputMethodCalls++;
        }

        public void Dispose() => _window._inputMethodCalls--;
    }

    /// <inheritdoc />
    public void SetTextInput(in TextInputState state)
    {
        if (_closed || RouteTextInput(state))
            return;
        ApplyTextInput(state);
    }

    /// <summary>
    /// Applies a text-input state: this window's own, or that of the popup whose keyboard input it receives. What the
    /// input method did not do itself it is told: a composition the core ended (focus moved to another text box) is
    /// discarded, and any change of the text, the selection or the caret's place invalidates the character coordinates,
    /// so that it reads them again.
    /// </summary>
    private void ApplyTextInput(in TextInputState state)
    {
        if (_closed)
            return;
        TextInputState previous = _textInput;
        _textInput = state;
        nint context = Msg.Id(_view, AppKit.Sel.InputContext);
        if (context == 0)
            return;
        bool ended = !state.IsActive || (state.Content.IsAvailable ? state.Content.CompositionLength == 0 : previous.Content.IsAvailable);
        if (_markedLength > 0 && _inputMethodCalls == 0 && previous.IsActive && ended)
        {
            // The core has already ended the composition on its side.
            _markedLength = 0;
            Msg.Void(context, AppKit.Sel.DiscardMarkedText);
        }

        if (state.IsActive)
            Msg.Void(context, AppKit.Sel.InvalidateCharacterCoordinates);
    }

    // ---- Scrolling ----

    /// <summary><c>scrollWheel:</c>.</summary>
    internal void OnScroll(nint ev)
    {
        if (_closed)
            return;
        CGPoint inWindow = Msg.Point(ev, AppKit.Sel.LocationInWindow);
        CGPoint inView = Msg.Point(_view, AppKit.Sel.ConvertPointFromView, inWindow, 0);
        bool precise = Msg.Bool(ev, AppKit.Sel.HasPreciseScrollingDeltas) != 0;
        float factor = precise ? 1 : PixelsPerLine;

        // AppKit's deltas move the content (positive y moves it down); the contract's scroll the view.
        float dx = -(float)Msg.Double(ev, AppKit.Sel.ScrollingDeltaX) * factor;
        float dy = -(float)Msg.Double(ev, AppKit.Sel.ScrollingDeltaY) * factor;
        nuint momentum = Msg.UInt(ev, AppKit.Sel.MomentumPhase);
        nuint phase = momentum != 0 ? momentum : Msg.UInt(ev, AppKit.Sel.Phase);
        ScrollEvent scrollEvent = new(new Point((float)inView.X, (float)inView.Y), dx, dy)
        {
            IsPrecise = precise,
            Phase = Phase(phase),
            IsMomentum = momentum != 0,
            Modifiers = MacKeys.Modifiers(Msg.UInt(ev, AppKit.Sel.ModifierFlags)),
            Time = EventTime(ev),
        };
        _events.OnScroll(scrollEvent);
    }

    /// <summary>
    /// <c>magnifyWithEvent:</c>: a trackpad's pinch. AppKit reports each step's change in magnification; the steps
    /// multiply into the pinch's scale since it began, as AppKit's own views apply them.
    /// </summary>
    internal void OnMagnify(nint ev) => OnPinchPart(ev, rotate: false);

    /// <summary>
    /// <c>rotateWithEvent:</c>: a trackpad's rotation. AppKit reports each step's turn in degrees, counterclockwise
    /// (Source: NSEvent's <c>rotation</c>, "Positive values indicate counterclockwise rotation"); the steps add up.
    /// </summary>
    internal void OnRotate(nint ev) => OnPinchPart(ev, rotate: true);

    /// <summary>
    /// A step of the magnify or the rotate gesture, which AppKit reports apart and at once: they make one pinch, which
    /// starts with the first to begin and ends with the last to end.
    /// </summary>
    private void OnPinchPart(nint ev, bool rotate)
    {
        if (_closed)
            return;
        CGPoint inWindow = Msg.Point(ev, AppKit.Sel.LocationInWindow);
        CGPoint inView = Msg.Point(_view, AppKit.Sel.ConvertPointFromView, inWindow, 0);
        var at = new Point((float)inView.X, (float)inView.Y);
        ref bool part = ref rotate ? ref _rotating : ref _magnifying;
        switch (Msg.UInt(ev, AppKit.Sel.Phase))
        {
            case AppKit.EventPhaseBegan:
                if (part)
                    break;
                part = true;
                if (_magnifying && _rotating)
                    break; // The other began it.
                _pinchScale = 1;
                _pinchRotation = 0;
                _pinchCancelled = false;
                _events.OnPinch(new PinchEvent(PinchPhase.Started, at, 1) { Time = EventTime(ev) });
                break;
            case AppKit.EventPhaseChanged:
                if (!part)
                    break;
                if (rotate)
                {
                    _pinchRotation -= Msg.Float(ev, AppKit.Sel.Rotation) * (MathF.PI / 180); // Clockwise, in radians.
                }
                else
                {
                    // Source: Apple's Event Handling Guide, "you add the value from the magnification accessor to 1.0 to
                    // get the scale factor" (Listing 8-1 multiplies the size by it), as WebKit's ViewGestureControllerMac
                    // does.
                    _pinchScale *= 1 + (float)Msg.Double(ev, AppKit.Sel.Magnification);
                }
                _events.OnPinch(new PinchEvent(PinchPhase.Changed, at, _pinchScale, _pinchRotation) { Time = EventTime(ev) });
                break;
            case AppKit.EventPhaseEnded:
            case AppKit.EventPhaseCancelled:
                if (!part)
                    break;
                part = false;
                _pinchCancelled |= Msg.UInt(ev, AppKit.Sel.Phase) == AppKit.EventPhaseCancelled;
                if (!_magnifying && !_rotating)
                {
                    _events.OnPinch(new PinchEvent(_pinchCancelled ? PinchPhase.Cancelled : PinchPhase.Ended, at, _pinchScale,
                        _pinchRotation) { Time = EventTime(ev) });
                }
                break;
        }
    }

    private float _pinchScale = 1;
    private float _pinchRotation;
    private bool _magnifying, _rotating, _pinchCancelled;

    internal static ScrollPhase Phase(nuint phase) => phase switch
    {
        AppKit.EventPhaseBegan => ScrollPhase.Began,
        AppKit.EventPhaseStationary or AppKit.EventPhaseChanged => ScrollPhase.Changed,
        AppKit.EventPhaseEnded => ScrollPhase.Ended,
        AppKit.EventPhaseCancelled => ScrollPhase.Cancelled,
        AppKit.EventPhaseMayBegin => ScrollPhase.MayBegin,
        _ => ScrollPhase.None,
    };

    // ---- Cursor ----

    /// <inheritdoc />
    /// <remarks>
    /// The cursor is applied at once if the pointer is over the view while the application is active,
    /// and again by <c>cursorUpdate:</c> whenever the pointer enters the view.
    /// </remarks>
    public void SetCursor(CursorShape cursor)
    {
        if (_closed)
            return;
        _cursor = cursor;
        if (Msg.Bool(_application.NativeApplication, AppKit.Sel.IsActive) != 0 && PointerIsInside())
            ApplyCursor();
    }

    /// <summary><c>cursorUpdate:</c>: the pointer entered the view.</summary>
    internal void ApplyCursor()
    {
        if (_closed)
            return;
        if (_cursor == CursorShape.Hidden)
        {
            if (!_cursorHidden)
            {
                Msg.Void(ObjC.Class("NSCursor"u8), AppKit.Sel.Hide);
                _cursorHidden = true;
            }

            return;
        }

        ShowCursor();
        Msg.Void(MacCursors.Get(_cursor), AppKit.Sel.Set);
    }

    /// <summary>Undoes a hidden cursor; hiding is application-wide and counted, so every hide is undone once.</summary>
    private void ShowCursor()
    {
        if (!_cursorHidden)
            return;
        _cursorHidden = false;
        Msg.Void(ObjC.Class("NSCursor"u8), AppKit.Sel.Unhide);
    }

    private bool PointerIsInside()
    {
        CGPoint inWindow = Msg.Point(_window, AppKit.Sel.MouseLocationOutsideOfEventStream);
        CGPoint p = Msg.Point(_view, AppKit.Sel.ConvertPointFromView, inWindow, 0);
        return p.X >= 0 && p.Y >= 0 && p.X < _size.Width && p.Y < _size.Height;
    }

    // ---- Focus ----

    private bool ReadFocused() =>
        Msg.Bool(_window, AppKit.Sel.IsKeyWindow) != 0 && Msg.Bool(_application.NativeApplication, AppKit.Sel.IsActive) != 0;

    /// <summary>The window became or resigned key, or the application activated or deactivated.</summary>
    internal void OnFocusMayHaveChanged()
    {
        if (_closed || _popupOwner is not null)
            return;
        bool focused = ReadFocused();
        if (focused == _focused)
            return;
        _focused = focused;
        if (!focused && _markedLength > 0)
        {
            // As when text input stops: the composition is discarded here and ended by the core.
            _markedLength = 0;
            nint context = Msg.Id(_view, AppKit.Sel.InputContext);
            if (context != 0)
                Msg.Void(context, AppKit.Sel.DiscardMarkedText);
        }

        _accessibility?.OnFocusChanged(focused);
        _events.OnFocusChanged(focused);
    }
}
