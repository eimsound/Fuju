using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// Keyboard, text input, input methods, scrolling, the cursor and focus for <see cref="Win32Window"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Keys.</b> <c>WM_KEYDOWN</c>, <c>WM_SYSKEYDOWN</c> and their releases become <see cref="IWindowEvents.OnKey"/>
/// calls (see <see cref="Win32Keys"/> for the key identities). Bit 30 of the message marks a repeat. The window
/// remembers the keys it reported down: a release whose press it never reported (a key pressed in another
/// window, or one an input method consumed) is dropped, and a repeat of a key it does not know of is
/// reported as a new press. When the window loses focus, it reports
/// <see cref="IWindowEvents.OnFocusChanged"/> and then a release for every key still held, so that no key
/// stays down in the application; the real release that follows later is dropped. The left <c>Control</c>
/// press that Windows sends ahead of a layout's <c>AltGr</c> is not reported: the right <c>Alt</c> press
/// arrives as <see cref="NamedKey.AltGraph"/> with <see cref="KeyModifiers.Control"/> and
/// <see cref="KeyModifiers.Alt"/>, as Windows itself reports <c>AltGr</c>.
/// </para>
/// <para>
/// <b>System keys.</b> A press with <c>Alt</c> held, and <c>F10</c>, arrive as <c>WM_SYSKEYDOWN</c>. They are
/// reported like any other; an unhandled one then goes to <c>DefWindowProc</c>, which gives <c>Alt</c>+<c>F4</c>
/// (a close request) and <c>Alt</c>+<c>Space</c> (the system menu) their usual meaning. The window has no menu
/// bar, so the menu mode that <c>DefWindowProc</c> would enter when <c>Alt</c> or <c>F10</c> is pressed and
/// released on its own (<c>SC_KEYMENU</c> without a character) is suppressed: it would swallow the next key.
/// Other <c>Alt</c>+letter characters are dropped instead of beeping.
/// </para>
/// <para>
/// <b>Text.</b> The message loop's <c>TranslateMessage</c> has already queued the characters of a press when the
/// press is handled. If the core handles the press, those character messages (identified by carrying the
/// press's <c>LPARAM</c>) are removed from the queue, and characters with that <c>LPARAM</c> that reach the
/// window only later, before the next press, are dropped when they arrive; so a handled press never produces text.
/// The second rule is needed on threads where a Text Services Framework input method is loaded (Microsoft Pinyin,
/// even closed and for an unfocused window): there, now and then, a press's <c>WM_CHAR</c> that is in the queue when
/// the press is dispatched is not found when the window looks for it, and arrives afterwards with a later message time,
/// followed by a registered message of TSF's. The likeliest cause is TSF's message hook taking it out and posting it
/// again; that is inferred from those traces, not seen directly. Otherwise
/// <c>WM_CHAR</c> becomes <see cref="IWindowEvents.OnTextInput"/> while text input is active, with UTF-16
/// surrogate pairs (which arrive as two messages) joined and control characters (<c>Backspace</c>,
/// <c>Enter</c>, <c>Escape</c>, <c>Control</c>+letter) left out; those keys are the core's through
/// <see cref="IWindowEvents.OnKey"/>. <c>WM_UNICHAR</c> is accepted as well. A dead key's
/// <c>WM_DEADCHAR</c> starts a composition holding the accent; the character that follows ends it, after
/// arriving as text. While such a composition is open, presses that produce characters go to the layout
/// without being reported.
/// </para>
/// <para>
/// <b>Input methods</b> work through IMM32 (<see cref="InputMethodContext"/>). The window has an input
/// context only while the focused element takes text other than a password
/// (<see cref="IPlatformWindow.SetTextInput"/>); otherwise the input method is off for it. The application draws
/// the composition, so the system's composition window is suppressed (<c>ISC_SHOWUICOMPOSITIONWINDOW</c> is
/// cleared from <c>WM_IME_SETCONTEXT</c>, and <c>WM_IME_STARTCOMPOSITION</c> does not reach <c>DefWindowProc</c>);
/// the candidate window stays the system's and is placed next to the caret (<c>ImmSetCandidateWindow</c> with
/// <c>CFS_EXCLUDE</c>, <c>ImmSetCompositionWindow</c>, and the answer to <c>IMR_QUERYCHARPOSITION</c>).
/// <c>WM_IME_COMPOSITION</c> is mapped onto the contract: a result string (<c>GCS_RESULTSTR</c>) is reported
/// through <see cref="IWindowEvents.OnTextInput"/> and ends the composition; a composition string
/// (<c>GCS_COMPSTR</c>) starts one if needed and updates it, with the input method's target clause
/// (<c>GCS_COMPATTR</c>) as the selection, or else its caret (<c>GCS_CURSORPOS</c>); an empty one, and
/// <c>WM_IME_ENDCOMPOSITION</c>, end it. Presses the input method takes arrive as <c>VK_PROCESSKEY</c>: the first
/// is reported as <see cref="NamedKey.Process"/>, those during a composition are not reported. When the window
/// loses focus or text input becomes inactive, the composition is cancelled in the input method
/// (<c>CPS_CANCEL</c>) without being reported, as the contract asks. The input method reads the text around the
/// caret through <c>WM_IME_REQUEST</c> (reconversion and document feed, <c>Win32Window.Reconversion.cs</c>).
/// </para>
/// <para>
/// <b>Scrolling.</b> <c>WM_MOUSEWHEEL</c> and <c>WM_MOUSEHWHEEL</c> deltas are in 120ths of a notch. They are
/// converted with the user's lines (and characters) per notch (<c>SPI_GETWHEELSCROLLLINES</c>,
/// <c>SPI_GETWHEELSCROLLCHARS</c>; one page if the setting is a page) at <see cref="PixelsPerLine"/> logical
/// pixels per line, the figure Chromium uses on Windows, so that the default three lines give 100 pixels a
/// notch. A delta that is not a whole number of notches (a high-resolution or free-spinning wheel) or that
/// comes from a precision touchpad (<c>GetCurrentInputMessageSource</c>) is reported as precise. Windows
/// reports no gesture phases or momentum with wheel messages, so these events have
/// <see cref="ScrollPhase.None"/>. A precision touchpad's gestures come with their phases, their momentum and their
/// pinch through DirectManipulation instead, from its second gesture over the window on
/// (<c>Win32Window.Touchpad.cs</c>); where that cannot be set up, they stay wheel messages, the momentum among them.
/// </para>
/// <para>
/// <b>Focus</b> is the window having the keyboard focus (<c>WM_SETFOCUS</c>, <c>WM_KILLFOCUS</c>).
/// <b>The cursor</b> is set on <c>WM_SETCURSOR</c> over the client area, and at once when the pointer is inside.
/// </para>
/// </remarks>
internal sealed unsafe partial class Win32Window
{
    /// <summary>Logical pixels per wheel line: Chromium's figure on Windows, 100 pixels for the default three lines a notch.</summary>
    internal const float PixelsPerLine = 100f / 3f;

    /// <summary>The most keys tracked as held at the same time.</summary>
    private const int MaxHeldKeys = 16;

    private const uint PeekQueued = User32.PM_QS_INPUT | User32.PM_QS_POSTMESSAGE;

    private readonly InputMethodContext _inputMethod;
    private bool _focused;
    private CursorShape _cursor;
    private TextInputState _textInput;
    private bool _inputMethodEnabled;
    private bool _imeComposing;
    private bool _deadComposing;
    private bool _altGraph;
    private char _pendingHighSurrogate;

    // The LPARAM of the last press the core handled, until the next press: its characters are dropped even when they
    // reach the window after the press was handled. Zero for none; a key message's LPARAM is never zero.
    private nint _handledPressLParam;
    private char[] _composition = new char[32];
    private char[] _result = new char[32];
    private byte[] _attributes = new byte[32];
    private int _attributeCount;
    private uint[] _clauseOffsets = new uint[8];
    private CompositionClause[] _clauses = new CompositionClause[4];
    private readonly char[] _character = new char[2];

    // The underlying type rather than KeyCode[]: see _pointerButtons.
    private readonly ushort[] _heldCodes = new ushort[MaxHeldKeys];
    private readonly int[] _heldVirtualKeys = new int[MaxHeldKeys];
    private readonly Key[] _heldKeys = new Key[MaxHeldKeys];
    private int _heldCount;

    /// <inheritdoc />
    public bool IsFocused => _focused;

    /// <summary>The cursor last asked for, for tests.</summary>
    internal CursorShape Cursor => _cursor;

    /// <summary>The text input state last set, for tests.</summary>
    internal TextInputState TextInput => _textInput;

    /// <summary>Whether an input method or dead-key composition is in progress, for tests.</summary>
    internal bool IsComposing => _imeComposing || _deadComposing;

    /// <summary>Whether the window has an input method context, for tests.</summary>
    internal bool InputMethodEnabled => _inputMethodEnabled;

    /// <summary>The input, focus and cursor messages; false for messages this part does not handle.</summary>
    private bool TryHandleInput(nint window, uint message, nint wParam, nint lParam, out nint result)
    {
        result = 0;
        switch (message)
        {
            case User32.WM_SETFOCUS:
                OnSetFocus();
                return true;

            case User32.WM_KILLFOCUS:
                OnKillFocus();
                return true;

            case User32.WM_KEYDOWN:
            case User32.WM_SYSKEYDOWN:
            {
                bool handled = OnKeyDown(window, message, (int)(wParam & 0xFF), lParam);
                if (message == User32.WM_SYSKEYDOWN && !handled && !_closed)
                    result = User32.DefWindowProcW(window, message, wParam, lParam); // Alt+F4, Alt+Space.
                return true;
            }

            case User32.WM_KEYUP:
            case User32.WM_SYSKEYUP:
            {
                bool handled = OnKeyUp((int)(wParam & 0xFF), lParam);
                if (message == User32.WM_SYSKEYUP && !handled && !_closed)
                    result = User32.DefWindowProcW(window, message, wParam, lParam);
                return true;
            }

            case User32.WM_CHAR:
                if (!IsOfHandledPress(lParam))
                    OnCharacter((char)(wParam & 0xFFFF));
                return true;

            case User32.WM_UNICHAR:
                if ((uint)wParam == User32.UNICODE_NOCHAR)
                {
                    result = 1; // Yes, this window takes WM_UNICHAR.
                    return true;
                }
                OnScalar((int)wParam);
                return true;

            case User32.WM_DEADCHAR:
                if (!IsOfHandledPress(lParam))
                    OnDeadCharacter((char)(wParam & 0xFFFF));
                return true;

            case User32.WM_SYSCHAR:
                // Alt+Space opens the system menu; other Alt+letters would only beep in a window without a menu bar.
                if ((wParam & 0xFFFF) == ' ' && !IsOfHandledPress(lParam))
                    result = User32.DefWindowProcW(window, message, wParam, lParam);
                return true;

            case User32.WM_SYSDEADCHAR:
                return true;

            case User32.WM_SYSCOMMAND:
                // Alt or F10 alone would enter the menu mode of a menu bar the window does not have.
                if ((wParam & 0xFFF0) == User32.SC_KEYMENU && lParam == 0)
                    return true;
                return false;

            case User32.WM_MOUSEWHEEL:
            case User32.WM_MOUSEHWHEEL:
                OnWheel(window, message, wParam, lParam);
                return true;

            case User32.WM_SETCURSOR:
                if ((lParam & 0xFFFF) == User32.HTCLIENT && wParam == window)
                {
                    ApplyCursor();
                    result = 1;
                    return true;
                }
                return false; // The frame's own resize cursors.

            case Imm32.WM_IME_SETCONTEXT:
                // Losing the input context ends the composition as losing focus does.
                if (wParam == 0)
                    DiscardCompositions();
                // The application draws the composition: no system composition window.
                result = User32.DefWindowProcW(window, message, wParam, lParam & unchecked(~(nint)(long)Imm32.ISC_SHOWUICOMPOSITIONWINDOW));
                return true;

            case Imm32.WM_IME_STARTCOMPOSITION:
                PlaceInputMethod();
                return true; // Not to DefWindowProc, which would open the system's composition window.

            case Imm32.WM_IME_COMPOSITION:
                OnImeComposition(window, (uint)lParam);
                return true; // Not to DefWindowProc, which would send the result again as WM_IME_CHAR.

            case Imm32.WM_IME_ENDCOMPOSITION:
                if (_imeComposing)
                {
                    _imeComposing = false;
                    _events.OnCompositionEnd();
                }
                return true;

            case Imm32.WM_IME_CHAR:
                return true; // The result has already arrived through WM_IME_COMPOSITION.

            case Imm32.WM_IME_REQUEST:
                if (wParam == Imm32.IMR_QUERYCHARPOSITION && _textInput.IsActive)
                {
                    AnswerCharacterPosition((IMECHARPOSITION*)lParam);
                    result = 1;
                    return true;
                }
                return AnswerTextRequest(wParam, lParam, out result);
        }

        return false;
    }

    // ---- Keyboard ----

    private bool OnKeyDown(nint window, uint message, int virtualKey, nint lParam)
    {
        if (_closed)
            return false;
        _handledPressLParam = 0;
        nint layout = User32.GetKeyboardLayout(0);
        int scanCode = ScanCodeOf(virtualKey, lParam, layout);

        // AltGr: Windows sends a left Control press ahead of the right Alt press, with the same time.
        if (virtualKey == User32.VK_CONTROL && scanCode == 0x1D && NextKeyIsAltGraph(window, User32.WM_KEYDOWN, User32.WM_SYSKEYDOWN))
        {
            _altGraph = true;
            return false;
        }

        if (virtualKey == User32.VK_PROCESSKEY)
        {
            // The input method has taken the press. Reported once, as the contract's Process key, when it
            // starts something; never during a composition, and always left to the input method.
            if (!_imeComposing)
            {
                KeyCode processCode = Win32Keys.Code(0, scanCode);
                KeyEvent process = new(KeyEventKind.Down, processCode, Key.FromNamed(NamedKey.Process), Win32Keys.Modifiers());
                if (FindHeld(processCode, virtualKey) < 0)
                    AddHeld(processCode, virtualKey, process.Key);
                _events.OnKey(process);
            }

            return false;
        }

        bool system = message == User32.WM_SYSKEYDOWN;
        uint firstCharacter = system ? User32.WM_SYSCHAR : User32.WM_CHAR;
        uint lastCharacter = system ? User32.WM_SYSDEADCHAR : User32.WM_DEADCHAR;
        uint pending = PendingCharacter(window, lParam, firstCharacter, lastCharacter);

        // While a dead key waits, the key that completes it goes to the layout only.
        if (_deadComposing && pending == firstCharacter)
            return false;

        KeyCode code = Win32Keys.Code(virtualKey, scanCode);
        bool altGraph = _altGraph && code == KeyCode.AltRight;
        KeyModifiers modifiers = Win32Keys.ForModifierKey(code, KeyEventKind.Down, Win32Keys.Modifiers());
        NamedKey named = Win32Keys.Named(virtualKey, layout, altGraph);
        Key key = named == NamedKey.Character
            ? Win32Keys.Character(virtualKey, scanCode, modifiers, _altGraph, pending == lastCharacter, layout)
            : Key.FromNamed(named);

        bool repeat = (lParam & (1 << 30)) != 0;
        int held = FindHeld(code, virtualKey);
        if (held < 0)
        {
            repeat = false; // Held since before the window had focus: a new press as far as the core knows.
            AddHeld(code, virtualKey, key);
        }

        bool handled = _events.OnKey(new KeyEvent(KeyEventKind.Down, code, key, modifiers, repeat));
        if (handled && !_closed)
        {
            // The characters queued now go now; any that arrive later are dropped when they do.
            _handledPressLParam = lParam;
            RemovePendingCharacters(window, lParam, firstCharacter, lastCharacter);
            if (_deadComposing)
            {
                _deadComposing = false;
                _events.OnCompositionEnd();
            }
        }

        return handled;
    }

    private bool OnKeyUp(int virtualKey, nint lParam)
    {
        if (_closed)
            return false;
        nint layout = User32.GetKeyboardLayout(0);
        int scanCode = ScanCodeOf(virtualKey, lParam, layout);
        KeyCode code = virtualKey == User32.VK_PROCESSKEY ? Win32Keys.Code(0, scanCode) : Win32Keys.Code(virtualKey, scanCode);
        int held = FindHeld(code, virtualKey);
        if (held < 0)
            return false; // The release of a press the core never saw: the AltGr Control, or one taken by an input method.

        Key key = _heldKeys[held];
        RemoveHeld(held);
        if (code == KeyCode.AltRight)
            _altGraph = false;
        KeyModifiers modifiers = Win32Keys.ForModifierKey(code, KeyEventKind.Up, Win32Keys.Modifiers());
        return _events.OnKey(new KeyEvent(KeyEventKind.Up, code, key, modifiers));
    }

    private static int ScanCodeOf(int virtualKey, nint lParam, nint layout)
    {
        int scanCode = Win32Keys.ScanCode(lParam);
        return (scanCode & 0xFF) != 0 ? scanCode : Win32Keys.ScanCodeOf(virtualKey, layout);
    }

    /// <summary>Whether the next queued key message is a right Alt press (or release) of the same time as the current message.</summary>
    private static bool NextKeyIsAltGraph(nint window, uint keyMessage, uint systemKeyMessage)
    {
        MSG next;
        if (User32.PeekMessageW(&next, window, User32.WM_KEYFIRST, User32.WM_KEYLAST, User32.PM_NOREMOVE | PeekQueued) == 0)
            return false;
        return (next.Message == keyMessage || next.Message == systemKeyMessage) &&
               (int)(next.WParam & 0xFF) == User32.VK_MENU && (next.LParam & (1 << 24)) != 0 &&
               (int)next.Time == User32.GetMessageTime();
    }

    /// <summary>The character message <c>TranslateMessage</c> queued for this press, or zero if there is none.</summary>
    private static uint PendingCharacter(nint window, nint keyLParam, uint first, uint last)
    {
        MSG next;
        if (User32.PeekMessageW(&next, window, first, last, User32.PM_NOREMOVE | PeekQueued) == 0)
            return 0;
        return (next.Message == first || next.Message == last) && next.LParam == keyLParam ? next.Message : 0;
    }

    /// <summary>Removes the character messages <c>TranslateMessage</c> queued for a press the core handled.</summary>
    private static void RemovePendingCharacters(nint window, nint keyLParam, uint first, uint last)
    {
        for (int i = 0; i < 8 && PendingCharacter(window, keyLParam, first, last) != 0; i++)
        {
            MSG removed;
            User32.PeekMessageW(&removed, window, first, last, User32.PM_REMOVE | PeekQueued);
        }
    }

    private int FindHeld(KeyCode code, int virtualKey)
    {
        for (int i = 0; i < _heldCount; i++)
        {
            KeyCode held = (KeyCode)_heldCodes[i];
            if (code != KeyCode.Unidentified ? held == code : held == KeyCode.Unidentified && _heldVirtualKeys[i] == virtualKey)
                return i;
        }

        return -1;
    }

    private void AddHeld(KeyCode code, int virtualKey, Key key)
    {
        if (_heldCount == MaxHeldKeys)
            return;
        _heldCodes[_heldCount] = (ushort)code;
        _heldVirtualKeys[_heldCount] = virtualKey;
        _heldKeys[_heldCount] = key;
        _heldCount++;
    }

    private void RemoveHeld(int index)
    {
        _heldCount--;
        for (int i = index; i < _heldCount; i++)
        {
            _heldCodes[i] = _heldCodes[i + 1];
            _heldVirtualKeys[i] = _heldVirtualKeys[i + 1];
            _heldKeys[i] = _heldKeys[i + 1];
        }
    }

    /// <summary>Reports a release for every key still held, last pressed first; the modifiers are those still held.</summary>
    private void ReleaseHeldKeys()
    {
        KeyModifiers locks = Win32Keys.Locks();
        while (_heldCount > 0 && !_closed)
        {
            int last = _heldCount - 1;
            KeyCode code = (KeyCode)_heldCodes[last];
            Key key = _heldKeys[last];
            RemoveHeld(last);
            KeyModifiers modifiers = locks;
            for (int i = 0; i < _heldCount; i++)
                modifiers |= ModifierOf((KeyCode)_heldCodes[i]);
            _events.OnKey(new KeyEvent(KeyEventKind.Up, code, key, modifiers));
        }

        _heldCount = 0;
        _handledPressLParam = 0;
        _altGraph = false;
    }

    private static KeyModifiers ModifierOf(KeyCode code) => code switch
    {
        KeyCode.ShiftLeft or KeyCode.ShiftRight => KeyModifiers.Shift,
        KeyCode.ControlLeft or KeyCode.ControlRight => KeyModifiers.Control,
        KeyCode.AltLeft or KeyCode.AltRight => KeyModifiers.Alt,
        KeyCode.MetaLeft or KeyCode.MetaRight => KeyModifiers.Meta,
        _ => KeyModifiers.None,
    };

    /// <summary>The window is gone: nothing it tracked about the keyboard matters any more.</summary>
    /// <summary>Whether a character message belongs to the last press the core handled.</summary>
    private bool IsOfHandledPress(nint lParam) => lParam != 0 && lParam == _handledPressLParam;

    private void ForgetKeyboardState()
    {
        _heldCount = 0;
        _handledPressLParam = 0;
        _altGraph = false;
        _imeComposing = false;
        _deadComposing = false;
        _pendingHighSurrogate = '\0';
    }

    // ---- Text ----

    private void OnCharacter(char character)
    {
        if (_closed)
            return;
        if (char.IsHighSurrogate(character))
        {
            _pendingHighSurrogate = character;
            return;
        }

        char high = _pendingHighSurrogate;
        _pendingHighSurrogate = '\0';
        if (!_textInput.IsActive)
            return;
        if (char.IsLowSurrogate(character))
        {
            if (high == '\0')
                return; // Half a pair.
            _character[0] = high;
            _character[1] = character;
            DeliverText(_character.AsSpan(0, 2));
            return;
        }

        if (character < 0x20 || character == 0x7F)
        {
            // A key that is the core's (Enter, Backspace, Escape, Control+letter). A dead key it follows is spent.
            EndDeadComposition();
            return;
        }

        _character[0] = character;
        DeliverText(_character.AsSpan(0, 1));
    }

    private void OnScalar(int scalar)
    {
        if (_closed || !_textInput.IsActive || !System.Text.Rune.IsValid(scalar) || scalar < 0x20 || scalar == 0x7F)
            return;
        int length = new System.Text.Rune(scalar).EncodeToUtf16(_character);
        DeliverText(_character.AsSpan(0, length));
    }

    private void DeliverText(ReadOnlySpan<char> text)
    {
        bool dead = _deadComposing;
        _deadComposing = false;
        _events.OnTextInput(text);
        if (dead && !_closed)
            _events.OnCompositionEnd();
    }

    private void OnDeadCharacter(char accent)
    {
        if (_closed || !_textInput.IsActive || _imeComposing)
            return;
        if (!_deadComposing)
        {
            _deadComposing = true;
            _events.OnCompositionStart();
            if (_closed)
                return;
        }

        _character[0] = accent;
        _events.OnCompositionUpdate(_character.AsSpan(0, 1), 1, 0);
    }

    private void EndDeadComposition()
    {
        if (!_deadComposing)
            return;
        _deadComposing = false;
        _events.OnCompositionEnd();
    }

    /// <inheritdoc />
    /// <remarks>
    /// Gives the window an input method context while text input is active for anything but a password, and
    /// places the input method's windows at the caret. When text input stops, a composition in progress is
    /// cancelled in the input method without being reported.
    /// </remarks>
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
        if (wasActive && !state.IsActive)
        {
            DiscardCompositions();
            ForgetReconversion();
        }

        bool enable = state.IsActive && state.Purpose != TextInputPurpose.Password;
        if (enable != _inputMethodEnabled)
        {
            if (!enable && _imeComposing)
                DiscardCompositions();
            _inputMethodEnabled = enable;
            _inputMethod.SetEnabled(_window, enable);
        }

        if (enable)
            PlaceInputMethod();
    }

    // ---- Input methods ----

    private void OnImeComposition(nint window, uint flags)
    {
        if (_closed || !_textInput.IsActive || !_focused)
            return;

        if ((flags & Imm32.GCS_RESULTSTR) != 0)
        {
            int length = _inputMethod.ReadString(window, Imm32.GCS_RESULTSTR, ref _result);
            EndDeadComposition();
            if (length > 0 && !_closed)
                _events.OnTextInput(_result.AsSpan(0, length));
            if (_imeComposing && !_closed)
            {
                _imeComposing = false;
                _events.OnCompositionEnd();
            }
        }

        bool hasComposition = (flags & (Imm32.GCS_COMPSTR | Imm32.GCS_COMPATTR | Imm32.GCS_CURSORPOS)) != 0;
        if (!hasComposition && (flags & Imm32.GCS_RESULTSTR) != 0)
            return; // Only a result: the composition, if any, has ended above.

        int compositionLength = hasComposition ? _inputMethod.ReadString(window, Imm32.GCS_COMPSTR, ref _composition) : 0;
        if (compositionLength == 0)
        {
            // Emptied (or a message without strings): the composition was cancelled.
            if (_imeComposing && !_closed)
            {
                _imeComposing = false;
                _events.OnCompositionEnd();
            }

            return;
        }

        (int selectionStart, int selectionLength) = Selection(window, flags, compositionLength);
        if (!_imeComposing && !_closed)
        {
            EndDeadComposition();
            _imeComposing = true;
            _events.OnCompositionStart();
        }

        if (!_closed)
            _events.OnCompositionUpdate(_composition.AsSpan(0, compositionLength), selectionStart, selectionLength, Clauses(window, flags, compositionLength));
    }

    /// <summary>
    /// The clauses the input method marks: <c>GCS_COMPCLAUSE</c>'s boundaries, each clause the target if its attributes
    /// (<c>GCS_COMPATTR</c>, read by <see cref="Selection"/>) say so; failing boundaries, the runs of equal attributes.
    /// None without attributes: the core then derives the underline from the selection.
    /// </summary>
    private ReadOnlySpan<CompositionClause> Clauses(nint window, uint flags, int length)
    {
        if (_attributeCount == 0)
            return default;
        int offsets = (flags & Imm32.GCS_COMPCLAUSE) != 0 ? _inputMethod.ReadClauses(window, ref _clauseOffsets) : 0;
        int n = 0;
        if (offsets >= 2)
        {
            for (int i = 0; i + 1 < offsets; i++)
            {
                int start = Math.Min((int)_clauseOffsets[i], length);
                int end = Math.Min((int)_clauseOffsets[i + 1], length);
                if (end > start)
                    AddClause(ref n, start, end);
            }
        }
        else
        {
            int start = 0;
            for (int i = 1; i <= _attributeCount; i++)
            {
                if (i == _attributeCount || _attributes[i] != _attributes[start])
                {
                    AddClause(ref n, start, Math.Min(i, length));
                    start = i;
                }
            }
        }

        return new ReadOnlySpan<CompositionClause>(_clauses, 0, n);
    }

    private void AddClause(ref int n, int start, int end)
    {
        bool target = false;
        for (int i = start; i < end && i < _attributeCount; i++)
            target |= _attributes[i] == Imm32.ATTR_TARGET_CONVERTED || _attributes[i] == Imm32.ATTR_TARGET_NOTCONVERTED;
        if (n == _clauses.Length)
            Array.Resize(ref _clauses, n * 2);
        _clauses[n++] = new CompositionClause(start, end - start, target);
    }

    /// <summary>The input method's target clause, if it marks one; otherwise its caret.</summary>
    private (int Start, int Length) Selection(nint window, uint flags, int length)
    {
        _attributeCount = 0;
        if ((flags & Imm32.GCS_COMPATTR) != 0)
        {
            int count = Math.Min(_inputMethod.ReadAttributes(window, ref _attributes), length);
            _attributeCount = count;
            int start = -1, end = -1;
            for (int i = 0; i < count; i++)
            {
                byte attribute = _attributes[i];
                bool target = attribute == Imm32.ATTR_TARGET_CONVERTED || attribute == Imm32.ATTR_TARGET_NOTCONVERTED;
                if (target && start < 0)
                    start = i;
                if (target)
                    end = i + 1;
                else if (start >= 0)
                    break;
            }

            if (start >= 0)
                return (start, end - start);
        }

        int cursor = (flags & Imm32.GCS_CURSORPOS) != 0 ? _inputMethod.ReadCursor(_window) : -1;
        return (cursor < 0 || cursor > length ? length : cursor, 0);
    }

    /// <summary>Cancels any composition, input method or dead key, without reporting it: the core has ended it already, or will.</summary>
    private void DiscardCompositions()
    {
        _deadComposing = false;
        if (!_imeComposing)
            return;
        _imeComposing = false;
        if (_window == 0)
            return;
        // CPS_CANCEL may send WM_IME_COMPOSITION and WM_IME_ENDCOMPOSITION back at once; with the composition
        // already forgotten, an empty update or an end is ignored. Text input stays as it was, so a result is
        // not expected; should an input method send one, the focus or activity checks drop it.
        bool active = _textInput.IsActive;
        _textInput = _textInput with { IsActive = false };
        try
        {
            _inputMethod.Cancel(_window);
        }
        finally
        {
            _textInput = _textInput with { IsActive = active };
        }
    }

    /// <summary>The caret in client device pixels, at least one pixel wide.</summary>
    private RECT CaretInPixels()
    {
        Rect caret = _textInput.CaretBounds;
        return new RECT
        {
            Left = (int)MathF.Floor(caret.X * _scale),
            Top = (int)MathF.Floor(caret.Y * _scale),
            Right = (int)MathF.Ceiling((caret.X + Math.Max(caret.Width, 1 / _scale)) * _scale),
            Bottom = (int)MathF.Ceiling((caret.Y + caret.Height) * _scale),
        };
    }

    private void PlaceInputMethod()
    {
        if (_closed || !_inputMethodEnabled)
            return;
        _inputMethod.Place(_window, CaretInPixels());
    }

    /// <summary><c>IMR_QUERYCHARPOSITION</c>: every character of the composition is placed at the caret, in screen coordinates.</summary>
    private void AnswerCharacterPosition(IMECHARPOSITION* position)
    {
        RECT caret = CaretInPixels();
        POINT origin = new() { X = caret.Left, Y = caret.Top };
        User32.ClientToScreen(_window, &origin);
        RECT client;
        User32.GetClientRect(_window, &client);
        POINT clientOrigin = default;
        User32.ClientToScreen(_window, &clientOrigin);
        position->Point = origin;
        position->LineHeight = (uint)Math.Max(1, caret.Bottom - caret.Top);
        position->Document = new RECT
        {
            Left = clientOrigin.X,
            Top = clientOrigin.Y,
            Right = clientOrigin.X + client.Right,
            Bottom = clientOrigin.Y + client.Bottom,
        };
    }

    // ---- Scrolling ----

    private void OnWheel(nint window, uint message, nint wParam, nint lParam)
    {
        if (_closed)
            return;
        int delta = (short)((wParam >> 16) & 0xFFFF);
        if (delta == 0)
            return;
        POINT point = new() { X = User32.SignedLow(lParam), Y = User32.SignedHigh(lParam) };
        User32.ScreenToClient(window, &point);

        INPUT_MESSAGE_SOURCE source;
        bool touchpad = User32.GetCurrentInputMessageSource(&source) != 0 && source.DeviceType == User32.IMDT_TOUCHPAD;
        if (touchpad)
            EnsureTouchpad(); // From its next contact on, the touchpad's gestures come with their phases (Win32Window.Touchpad.cs).
        float notches = delta / (float)User32.WHEEL_DELTA;
        float dx = 0, dy = 0;
        if (message == User32.WM_MOUSEWHEEL)
        {
            uint lines = 3;
            User32.SystemParametersInfoW(User32.SPI_GETWHEELSCROLLLINES, 0, &lines, 0);
            // Wheel forward (positive) scrolls towards the start: the contract's negative.
            dy = -notches * (lines == User32.WHEEL_PAGESCROLL ? _size.Height : lines * PixelsPerLine);
        }
        else
        {
            uint characters = 3;
            User32.SystemParametersInfoW(User32.SPI_GETWHEELSCROLLCHARS, 0, &characters, 0);
            dx = notches * (characters == User32.WHEEL_PAGESCROLL ? _size.Width : characters * PixelsPerLine);
        }

        if (dx == 0 && dy == 0)
            return; // Scrolling turned off in the settings.
        ScrollEvent scrollEvent = new(new Point(point.X / _scale, point.Y / _scale), dx, dy)
        {
            IsPrecise = touchpad || delta % User32.WHEEL_DELTA != 0,
            Modifiers = MouseModifiers(wParam),
        };
        _events.OnScroll(scrollEvent);
    }

    // ---- Cursor ----

    /// <inheritdoc />
    /// <remarks>Applied at once while the pointer is over the window (or captured by it), and on every <c>WM_SETCURSOR</c> over the client area.</remarks>
    public void SetCursor(CursorShape cursor)
    {
        if (_closed)
            return;
        _cursor = cursor;
        if (_trackingLeave || _buttonsDown != 0)
            ApplyCursor();
    }

    private void ApplyCursor() => User32.SetCursor(Win32Cursors.Get(_cursor));

    // ---- Focus ----

    private void OnSetFocus()
    {
        if (_closed || _focused)
            return;
        _focused = true;
        _accessibility?.OnFocusChanged(true);
        _events.OnFocusChanged(true);
        PlaceInputMethod();
    }

    private void OnKillFocus()
    {
        if (_closed || !_focused)
            return;
        _focused = false;
        DiscardCompositions();
        _pendingHighSurrogate = '\0';
        _accessibility?.OnFocusChanged(false);
        _events.OnFocusChanged(false);
        ReleaseHeldKeys();
    }
}
