using Fuju.Apple.Interop;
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
/// The text input client presents a document that consists of the marked text alone: the input method
/// sees the composition and the caret rectangle the core reported, but not the surrounding text, so
/// reconversion of already committed text is not available.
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

    private void SendToInputContext(nint ev)
    {
        nint context = Msg.Id(_view, AppKit.Sel.InputContext);
        if (context != 0)
            Msg.Bool(context, AppKit.Sel.HandleEvent, ev);
    }

    // ---- NSTextInputClient ----

    /// <summary><c>insertText:replacementRange:</c>: committed text.</summary>
    internal void InsertText(nint text)
    {
        if (_closed)
            return;
        int length = Foundation.ReadCharacters(text, ref _text);
        bool composing = _markedLength > 0;
        _markedLength = 0;
        if (length > 0)
            _events.OnTextInput(_text.AsSpan(0, length));
        if (composing && !_closed)
            _events.OnCompositionEnd();
    }

    /// <summary><c>setMarkedText:selectedRange:replacementRange:</c>: the composition changed.</summary>
    internal void SetMarkedText(nint text, NSRange selection)
    {
        if (_closed)
            return;
        bool composing = _markedLength > 0;
        int length = Foundation.ReadCharacters(text, ref _marked);
        _markedLength = length;
        if (length == 0)
        {
            if (composing)
                _events.OnCompositionEnd();
            return;
        }

        int start = (int)Math.Min(selection.Location, (nuint)length);
        int selected = (int)Math.Min(selection.Length, (nuint)(length - start));
        _markedSelection = new NSRange((nuint)start, (nuint)selected);
        if (!composing)
            _events.OnCompositionStart();
        if (!_closed)
            _events.OnCompositionUpdate(_marked.AsSpan(0, length), start, selected, ReadClauses(text, length));
    }

    /// <summary><c>unmarkText</c>: the input method accepts the composition as it stands.</summary>
    internal void UnmarkText()
    {
        if (_closed || _markedLength == 0)
            return;
        int length = _markedLength;
        _markedLength = 0;
        _events.OnTextInput(_marked.AsSpan(0, length));
        if (!_closed)
            _events.OnCompositionEnd();
    }

    /// <summary><c>selectedRange</c>, in the document of the marked text alone.</summary>
    internal NSRange SelectedRange => _markedLength > 0 ? _markedSelection : new NSRange(0, 0);

    /// <summary><c>markedRange</c>.</summary>
    internal NSRange MarkedRange => _markedLength > 0 ? new NSRange(0, (nuint)_markedLength) : new NSRange(NSRange.NotFound, 0);

    /// <summary><c>firstRectForCharacterRange:actualRange:</c>: the caret, in screen coordinates.</summary>
    internal CGRect FirstRect()
    {
        if (_closed)
            return default;
        Rect caret = _textInput.CaretBounds;
        CGRect inView = new(caret.X, caret.Y, Math.Max(caret.Width, 1), caret.Height);
        CGRect inWindow = Msg.Rect(_view, AppKit.Sel.ConvertRectToView, inView, 0);
        return Msg.Rect(_window, AppKit.Sel.ConvertRectToScreen, inWindow);
    }

    /// <inheritdoc />
    public void SetTextInput(in TextInputState state)
    {
        if (_closed || RouteTextInput(state))
            return;
        ApplyTextInput(state);
    }

    /// <summary>Applies a text-input state: this window's own, or that of the popup whose keyboard input it receives.</summary>
    private void ApplyTextInput(in TextInputState state)
    {
        if (_closed)
            return;
        bool wasActive = _textInput.IsActive;
        _textInput = state;
        nint context = Msg.Id(_view, AppKit.Sel.InputContext);
        if (context == 0)
            return;
        if (wasActive && !state.IsActive && _markedLength > 0)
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
        };
        _events.OnScroll(scrollEvent);
    }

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
