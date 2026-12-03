using Fuju.Linux.DBus;
using Fuju.Linux.InputMethods;
using Fuju.Linux.Interop;
using Fuju.Linux.Xkb;
using Fuju.Platform;

namespace Fuju.Linux.X11;

/// <summary>
/// The input method of the X11 windows: an IBus input context over IBus's D-Bus interface, which <c>ibus-daemon</c>
/// serves on a bus of its own and Fcitx 5's IBus frontend on the session bus.
/// </summary>
/// <remarks>
/// <para>
/// <b>Start.</b> Nothing happens until a window's text input first becomes active. Then the bus is found as libibus
/// finds it (<see cref="IBusAddress"/>; inside Flatpak, or with <c>IBUS_USE_PORTAL</c>, through
/// <c>org.freedesktop.portal.IBus</c> on the session bus), connected to, and an input context is created
/// asynchronously; until it exists, keys take the path they take without an input method (the compose table and the
/// key's own text). Without a bus, or if the daemon goes away or stops answering, the windows simply have no input
/// method, and a new attempt is made at most every <see cref="RetryInterval"/> milliseconds when text input becomes
/// active again.
/// </para>
/// <para>
/// <b>One context for the display.</b> The context follows the keyboard focus: <c>FocusIn</c> when a window that has the
/// focus takes text, <c>FocusOut</c> when it loses the focus or stops taking text. A password field
/// (<see cref="TextInputPurpose.Password"/>) is treated as not taking text, as the contract has it: input methods are off
/// there. The context asks for <c>IBUS_CAP_PREEDIT_TEXT | IBUS_CAP_FOCUS | IBUS_CAP_SURROUNDING_TEXT</c>, sets
/// <c>ClientCommitPreedit</c>, so that the daemon does not commit a preedit when the focus leaves or the context is reset
/// (the contract discards it), and sets <c>ContentType</c> from the purpose. <c>SetCursorLocation</c> gets the caret in
/// screen pixels: the window's origin on the root window (one <c>TranslateCoordinates</c> round trip after the window was
/// configured) plus the caret bounds times the scale.
/// </para>
/// <para>
/// <b>The text around the caret.</b> While the element shows its text (<see cref="TextInputState.Content"/>),
/// <c>SetSurroundingText</c> gets a window of at most 4000 bytes of UTF-8 around the selection, without the composition,
/// with the caret and the anchor counted in characters (<see cref="SurroundingText"/>): after <c>FocusIn</c>, whenever it
/// changes, and again when the engine asks with <c>RequireSurroundingText</c>. An element that stops showing it is sent
/// an empty text. <c>DeleteSurroundingText</c> (an offset from the caret and a count, in characters) ends the composition,
/// replaces the range through <see cref="IWindowEvents.OnTextReplace"/>, and shows the preedit again if the engine still
/// shows one, since IBus keeps it apart from the text.
/// </para>
/// <para>
/// <b>Keys.</b> A press the core leaves unhandled goes to <c>ProcessKeyEvent(keyval, keycode - 8, state)</c> with the X
/// key event's state (plus <c>IBUS_SUPER_MASK</c> with Mod4, as GTK adds it), and the window waits for the answer, at
/// most <see cref="KeyTimeout"/> milliseconds, dispatching what the daemon sends meanwhile. Waiting keeps the order of
/// keys: the core handles its own keys (Backspace, the arrows) at once, and a printable key answered later would land
/// after a Backspace typed after it; it also types the fallback text with the modifiers of the press. The round trip
/// itself is short; an engine's own work comes on top. A key not answered in time is typed as
/// if the input method had declined it, its late answer is dropped, and after <see cref="TimeoutsBeforeGivingUp"/> time-outs
/// in a row the input method is dropped. Releases are sent without waiting for an answer (some engines act on them).
/// </para>
/// <para>
/// <b>Signals.</b> <c>CommitText</c> types its text (ending a composition); <c>UpdatePreeditText</c> (and
/// <c>UpdatePreeditTextWithMode</c>), <c>ShowPreeditText</c> and <c>HidePreeditText</c> start, update and end the
/// composition, with the IBus cursor (or the highlighted segment) converted from characters to UTF-16 offsets;
/// <c>DeleteSurroundingText</c> and <c>RequireSurroundingText</c> are described above;
/// <c>ForwardKeyEvent</c> reports the key it carries through the window's forwarded-key path, which does not send it back
/// here. Signals are taken only for the context's own object path, and only while a window is focused in; what arrives
/// after a <c>FocusOut</c> belongs to a composition already discarded.
/// </para>
/// <para>
/// <b>Allocation.</b> Sending a key allocates nothing; each message received (the answer, and every signal) allocates
/// what the shared D-Bus client's parser creates: the message object, its body array and its header strings.
/// </para>
/// </remarks>
internal sealed unsafe class X11InputMethod : IDisposable
{
    /// <summary>How long a key press waits for the input method's answer, in milliseconds.</summary>
    internal const int KeyTimeout = 500; // Ours: a protocol wait, short enough that typing never stalls visibly.

    /// <summary>Consecutive key time-outs after which the input method is dropped.</summary>
    internal const int TimeoutsBeforeGivingUp = 3; // Ours: a count, not a design value.

    /// <summary>How long after a failure (no bus, a disconnection) a new connection may be attempted, in milliseconds.</summary>
    internal const int RetryInterval = 3000; // Ours: a reconnection back-off.

    private const int StartTimeout = 1000; // Ours: a protocol wait for the bus at start-up.

    private const string IBusService = "org.freedesktop.IBus";
    private const string IBusPath = "/org/freedesktop/IBus";
    private const string IBusInterface = "org.freedesktop.IBus";
    private const string PortalService = "org.freedesktop.portal.IBus";
    private const string PortalInterface = "org.freedesktop.IBus.Portal";
    private const string ContextInterface = "org.freedesktop.IBus.InputContext";
    private const string PropertiesInterface = "org.freedesktop.DBus.Properties";

    private const uint CapPreeditText = 1 << 0;
    private const uint CapFocus = 1 << 3;
    private const uint CapSurroundingText = 1 << 5;
    private const uint ShiftMask = 1 << 0;
    private const uint LockMask = 1 << 1;
    private const uint ControlMask = 1 << 2;
    private const uint Mod1Mask = 1 << 3;
    private const uint Mod2Mask = 1 << 4;
    private const uint Mod4Mask = 1 << 6;
    private const uint SuperMask = 1 << 26;
    private const uint MetaMask = 1 << 28;
    private const uint ReleaseMask = 1 << 30;

    private readonly X11Display _display;
    private readonly Action<DBusMessage> _onSignal;
    private readonly Action<DBusMessage> _onContextCreated;
    private readonly Action _onDisconnected;
    private readonly IBusText _preedit = new();
    private readonly IBusText _received = new();
    private readonly SurroundingText _surrounding = new();
    private bool _surroundingSent;
    private readonly char[] _keyText = new char[2];

    private DBusConnection? _bus;
    private string _service = IBusService;
    private string? _context;
    private long _lastAttempt = long.MinValue;

    // The window the context is focused in for, and what it was last told.
    private X11Window? _window;
    private bool _focusedIn;
    private bool _haveOrigin;
    private int _originX, _originY;
    private bool _cursorSent;
    private int _cursorX, _cursorY, _cursorWidth, _cursorHeight;
    private bool _contentTypeSent;
    private uint _purpose, _hints;

    private bool _preeditVisible;
    private int _preeditCursor;
    private int _timeouts;

    // The press waiting for its answer, which a ForwardKeyEvent may carry back.
    private bool _processing;
    private uint _processingKeysym;
    private uint _processingKeycode;
    private bool _processingReported;

    public X11InputMethod(X11Display display)
    {
        _display = display;
        _onSignal = OnSignal;
        _onContextCreated = OnContextCreated;
        _onDisconnected = OnDisconnected;
    }

    /// <summary>Why there is no input method, if there is none; for tests and diagnostics.</summary>
    public string? Problem { get; private set; }

    /// <summary>Whether the input context exists.</summary>
    public bool IsReady => _context is not null;

    /// <summary>The input context's object path, once it exists.</summary>
    public string? ContextPath => _context;

    /// <summary>The connection to the input method's bus, for tests.</summary>
    internal DBusConnection? Bus => _bus;

    /// <summary>Whether the context is focused in for a window.</summary>
    public bool IsFocusedIn => _focusedIn;

    /// <summary>The window the context is focused in for.</summary>
    public X11Window? Window => _focusedIn ? _window : null;

    // ---- From the windows ----

    /// <summary>A window's focus or text input state changed: focus the context in or out, and send what changed.</summary>
    public void Update(X11Window window)
    {
        TextInputState state = window.TextInput;
        bool wanted = window.IsFocused && state.IsActive && state.Purpose != TextInputPurpose.Password && !window.IsClosed;
        if (!wanted)
        {
            if (_window == window)
                FocusOut();
            return;
        }
        if (_context is null)
        {
            Start();
            if (_context is null)
                return; // Once the context exists, it focuses in for the focused window.
        }
        try
        {
            if (!_focusedIn || _window != window)
            {
                if (_focusedIn)
                    FocusOut();
                _window = window;
                _focusedIn = true;
                _cursorSent = false;
                _contentTypeSent = false;
                _haveOrigin = false;
                _preedit.Clear();
                _preeditVisible = false;
                _surrounding.Clear();
                _surroundingSent = false;
                CallNoReply("FocusIn", "");
            }
            SendContentType(state.Purpose);
            SendCursor(window, state.CaretBounds);
            SendSurroundingText(window, state.Content);
        }
        catch (Exception e) when (e is IOException or InvalidDataException)
        {
            Drop("the input method's bus failed: " + e.Message);
        }
    }

    /// <summary>
    /// Offers a key to the input method; for a press, waits for its answer and returns whether it took the key.
    /// </summary>
    /// <param name="window">The window the key is for.</param>
    /// <param name="keycode">The X key code.</param>
    /// <param name="keysym">The key's keysym with the current state.</param>
    /// <param name="state">The X key event's state.</param>
    /// <param name="pressed">A press (or repeat), not a release.</param>
    /// <param name="reported">Whether the core has seen the key through <see cref="IWindowEvents.OnKey"/>.</param>
    public bool ProcessKey(X11Window window, uint keycode, uint keysym, uint state, bool pressed, bool reported)
    {
        DBusConnection? bus = _bus;
        if (bus is null || _context is null || !_focusedIn || _window != window || keycode < 8)
            return false;
        try
        {
            if (!_haveOrigin && pressed)
                SendCursor(window, window.TextInput.CaretBounds);
            uint ibusState = (state & 0x1FFF) | ((state & Mod4Mask) != 0 ? SuperMask : 0) | (pressed ? 0 : ReleaseMask);
            DBusWriter body = bus.Body();
            body.UInt32(keysym);
            body.UInt32(keycode - 8);
            body.UInt32(ibusState);
            if (!pressed)
            {
                bus.Call(_service, _context, ContextInterface, "ProcessKeyEvent", "uuu", null);
                return false;
            }
            _processing = true;
            _processingKeysym = keysym;
            _processingKeycode = keycode;
            _processingReported = reported;
            DBusMessage? reply;
            try
            {
                reply = bus.CallAndWait(_service, _context, ContextInterface, "ProcessKeyEvent", "uuu", KeyTimeout);
            }
            finally
            {
                _processing = false;
            }
            if (reply is null)
            {
                if (_bus is not null && ++_timeouts >= TimeoutsBeforeGivingUp)
                    Drop("the input method did not answer " + TimeoutsBeforeGivingUp + " keys in a row within " + KeyTimeout + " ms");
                return false;
            }
            _timeouts = 0;
            if (reply.Type != DBusMessageType.MethodReturn || reply.Signature != "b")
                return false;
            DBusReader reader = reply.Reader();
            return reader.Boolean();
        }
        catch (Exception e) when (e is IOException or InvalidDataException)
        {
            Drop("the input method's bus failed: " + e.Message);
            return false;
        }
    }

    /// <summary>The window discards its composition (text input stopped, focus lost): reset the context.</summary>
    public void Reset(X11Window window)
    {
        if (_window != window || !_focusedIn)
            return;
        _preedit.Clear();
        _preeditVisible = false;
        try
        {
            CallNoReply("Reset", "");
        }
        catch (Exception e) when (e is IOException or InvalidDataException)
        {
            Drop("the input method's bus failed: " + e.Message);
        }
    }

    /// <summary>A window was moved or resized: its origin on the screen is read again before the caret is next sent.</summary>
    public void OnWindowConfigured(X11Window window)
    {
        if (_window == window)
            _haveOrigin = false;
    }

    public void OnWindowDestroyed(X11Window window)
    {
        if (_window != window)
            return;
        FocusOut();
        _window = null;
    }

    public void Dispose() => Drop(null);

    // ---- Connection ----

    private void Start()
    {
        if (_bus is not null)
            return;
        long now = Environment.TickCount64;
        if (_lastAttempt != long.MinValue && now - _lastAttempt < RetryInterval)
            return;
        _lastAttempt = now;

        bool portal = _display.InputMethodUsesPortal ?? IBusAddress.ShouldUsePortal();
        string? address;
        string source;
        if (_display.InputMethodAddress is { } overridden)
        {
            address = overridden;
            source = "the platform's override";
        }
        else if (portal)
        {
            address = DBusConnection.SessionBusAddress();
            source = address is null ? "no session bus for the IBus portal" : "the session bus (IBus portal)";
        }
        else
        {
            address = IBusAddress.Resolve(_display.DisplayName, out source);
        }
        if (address is null)
        {
            Problem = "no input method: " + source;
            return;
        }
        DBusConnection? bus = DBusConnection.Open(address, out string? error, StartTimeout);
        if (bus is null)
        {
            Problem = "the input method's bus could not be reached: " + error;
            return;
        }
        _bus = bus;
        _service = portal ? PortalService : IBusService;
        bus.OnSignal(_onSignal);
        bus.Disconnected = _onDisconnected;
        _display.Platform.Loop.Add(bus);
        try
        {
            // The daemon leaving its name (Fcitx exiting, on a session bus that stays) drops the context too.
            bus.AddMatch("type='signal',sender='org.freedesktop.DBus',interface='org.freedesktop.DBus',member='NameOwnerChanged',arg0='" + _service + "'");
            bus.Body().String("Fuju");
            bus.Call(_service, IBusPath, portal ? PortalInterface : IBusInterface, "CreateInputContext", "s", _onContextCreated);
            Problem = "the input context is being created";
        }
        catch (IOException e)
        {
            Drop("CreateInputContext could not be sent: " + e.Message);
        }
    }

    private void OnContextCreated(DBusMessage reply)
    {
        DBusConnection? bus = _bus;
        if (bus is null)
            return;
        try
        {
            if (reply.Type != DBusMessageType.MethodReturn || reply.Signature != "o")
            {
                Drop("CreateInputContext failed: " + (reply.Type == DBusMessageType.Error ? reply.ErrorText() : "unexpected reply " + reply.Signature));
                return;
            }
            DBusReader reader = reply.Reader();
            string path = reader.String();
            _context = path;
            Problem = null;
            bus.AddMatch("type='signal',interface='" + ContextInterface + "',path='" + path + "'");
            bus.Body().UInt32(CapPreeditText | CapFocus | CapSurroundingText);
            CallNoReply("SetCapabilities", "u");
            DBusWriter body = bus.Body();
            body.String(ContextInterface);
            body.String("ClientCommitPreedit");
            body.Variant("(b)");
            body.BeginStruct();
            body.Boolean(true);
            bus.Call(_service, path, PropertiesInterface, "Set", "ssv", null);
        }
        catch (Exception e) when (e is IOException or InvalidDataException)
        {
            Drop("the input method's bus failed: " + e.Message);
            return;
        }
        if (_display.FocusedWindow is { } focused)
            Update(focused);
    }

    private void OnDisconnected() => Drop("the input method's bus closed");

    /// <summary>Gives up the connection; a composition the input method was showing ends without text.</summary>
    private void Drop(string? problem)
    {
        X11Window? window = _focusedIn ? _window : null;
        bool composing = _preeditVisible && _preedit.Length > 0;
        if (_bus is { } bus)
        {
            bus.Disconnected = null;
            _display.Platform.Loop.Remove(bus);
            bus.Dispose();
        }
        _bus = null;
        _context = null;
        _focusedIn = false;
        _window = null;
        _preedit.Clear();
        _preeditVisible = false;
        _timeouts = 0;
        _lastAttempt = Environment.TickCount64;
        if (problem is not null)
            Problem = problem;
        if (window is not null && composing)
            window.OnInputMethodPreedit(default, 0, 0);
    }

    private void FocusOut()
    {
        if (!_focusedIn)
            return;
        _focusedIn = false;
        // A window that stops taking text or loses the focus has discarded its composition already; one that switches
        // to a password field while composing has not, so the input method's composition ends here (without text).
        if (_window is { IsInputMethodComposing: true } window)
            window.OnInputMethodPreedit(default, 0, 0);
        _preedit.Clear();
        _preeditVisible = false;
        try
        {
            CallNoReply("FocusOut", "");
        }
        catch (Exception e) when (e is IOException or InvalidDataException)
        {
            Drop("the input method's bus failed: " + e.Message);
        }
    }

    /// <summary>Calls a method of the context without waiting for (or asking for) an answer; the body, if any, is written already.</summary>
    private void CallNoReply(string member, string signature)
    {
        if (_bus is { } bus && _context is { } context)
            bus.Call(_service, context, ContextInterface, member, signature, null);
    }

    private void SendContentType(TextInputPurpose purpose)
    {
        (uint ibusPurpose, uint hints) = ContentType(purpose);
        if (_contentTypeSent && ibusPurpose == _purpose && hints == _hints)
            return;
        DBusConnection? bus = _bus;
        if (bus is null || _context is null)
            return;
        DBusWriter body = bus.Body();
        body.String(ContextInterface);
        body.String("ContentType");
        body.Variant("(uu)");
        body.BeginStruct();
        body.UInt32(ibusPurpose);
        body.UInt32(hints);
        bus.Call(_service, _context, PropertiesInterface, "Set", "ssv", null);
        _contentTypeSent = true;
        _purpose = ibusPurpose;
        _hints = hints;
    }

    /// <summary>IBus's input purpose and hints (<c>IBusInputPurpose</c>, <c>IBusInputHints</c> in <c>src/ibustypes.h</c>) for a purpose.</summary>
    internal static (uint Purpose, uint Hints) ContentType(TextInputPurpose purpose) => purpose switch
    {
        TextInputPurpose.MultilineText => (0, 1u << 14), // FREE_FORM, MULTILINE
        TextInputPurpose.Number => (3, 0),
        TextInputPurpose.Phone => (4, 0),
        TextInputPurpose.Url => (5, 0),
        TextInputPurpose.Email => (6, 0),
        TextInputPurpose.Password => (8, 1u << 12), // PASSWORD, HIDDEN_TEXT (never sent: the context is focused out)
        _ => (0, 0),
    };

    private void SendCursor(X11Window window, Rect caret)
    {
        DBusConnection? bus = _bus;
        if (bus is null || _context is null)
            return;
        if (!_haveOrigin)
        {
            (_originX, _originY) = RootOrigin(window);
            _haveOrigin = true;
        }
        float scale = window.Scale;
        int x = _originX + (int)MathF.Floor(caret.X * scale);
        int y = _originY + (int)MathF.Floor(caret.Y * scale);
        int width = Math.Max(1, (int)MathF.Ceiling(caret.Width * scale));
        int height = Math.Max(1, (int)MathF.Ceiling(caret.Height * scale));
        if (_cursorSent && x == _cursorX && y == _cursorY && width == _cursorWidth && height == _cursorHeight)
            return;
        DBusWriter body = bus.Body();
        body.Int32(x);
        body.Int32(y);
        body.Int32(width);
        body.Int32(height);
        bus.Call(_service, _context, ContextInterface, "SetCursorLocation", "iiii", null);
        _cursorSent = true;
        (_cursorX, _cursorY, _cursorWidth, _cursorHeight) = (x, y, width, height);
    }

    /// <summary>Sends the text around the caret if it changed (and an empty one once the element stops showing it).</summary>
    private void SendSurroundingText(X11Window window, in TextInputContent content)
    {
        DBusConnection? bus = _bus;
        if (bus is null || _context is null || !_surrounding.Update(window, content) || _bus != bus || !_focusedIn)
            return;
        if (!_surrounding.IsAvailable && !_surroundingSent)
            return;
        DBusWriter body = bus.Body();
        IBusText.Write(body, _surrounding.Text);
        body.UInt32((uint)_surrounding.CursorCharacters);
        body.UInt32((uint)_surrounding.AnchorCharacters);
        bus.Call(_service, _context, ContextInterface, "SetSurroundingText", "vuu", null);
        _surroundingSent = _surrounding.IsAvailable;
    }

    /// <summary>The cursor location last sent, in screen pixels; for tests.</summary>
    internal (int X, int Y, int Width, int Height)? CursorLocation => _cursorSent ? (_cursorX, _cursorY, _cursorWidth, _cursorHeight) : null;

    private (int X, int Y) RootOrigin(X11Window window)
    {
        // The windowing features' binding of xcb_translate_coordinates, loaded on first use.
        if (!Fuju.Linux.X11.Interop.XcbWindowing.Load())
            return (0, 0);
        nint connection = _display.Connection;
        uint cookie = Fuju.Linux.X11.Interop.XcbWindowing.TranslateCoordinates(connection, window.Id, _display.Root, 0, 0);
        Fuju.Linux.X11.Interop.XcbTranslateCoordinatesReply* reply = Fuju.Linux.X11.Interop.XcbWindowing.TranslateCoordinatesReply(connection, cookie, null);
        if (reply == null)
            return (0, 0);
        (int, int) origin = (reply->DstX, reply->DstY);
        Libc.free(reply);
        return origin;
    }

    // ---- Signals ----

    private void OnSignal(DBusMessage signal)
    {
        if (signal.Member == "NameOwnerChanged" && signal.Interface == "org.freedesktop.DBus" && signal.Signature == "sss")
        {
            OnNameOwnerChanged(signal);
            return;
        }
        if (signal.Path != _context || _context is null || signal.Interface != ContextInterface)
            return;
        X11Window? window = _focusedIn ? _window : null;
        if (window is null || window.IsClosed)
            return;
        try
        {
            DBusReader reader = signal.Reader();
            switch (signal.Member)
            {
                case "CommitText" when signal.Signature == "v":
                    if (_received.Read(ref reader))
                    {
                        _preedit.Clear();
                        _preeditVisible = false;
                        window.OnInputMethodCommit(_received.Text);
                    }
                    return;
                case "UpdatePreeditText" when signal.Signature == "vub":
                case "UpdatePreeditTextWithMode" when signal.Signature == "vubu":
                    if (!_preedit.Read(ref reader))
                        return;
                    _preeditCursor = (int)Math.Min(reader.UInt32(), int.MaxValue);
                    _preeditVisible = reader.Boolean();
                    ShowPreedit(window);
                    return;
                case "ShowPreeditText":
                    _preeditVisible = true;
                    ShowPreedit(window);
                    return;
                case "HidePreeditText":
                    _preeditVisible = false;
                    ShowPreedit(window);
                    return;
                case "DeleteSurroundingText" when signal.Signature == "iu":
                    DeleteSurroundingText(window, reader.Int32(), reader.UInt32());
                    return;
                case "RequireSurroundingText":
                    _surrounding.Clear();
                    try
                    {
                        SendSurroundingText(window, window.TextInput.Content);
                    }
                    catch (IOException e)
                    {
                        Drop("the input method's bus failed: " + e.Message);
                    }
                    return;
                case "ForwardKeyEvent" when signal.Signature == "uuu":
                {
                    uint keyval = reader.UInt32();
                    uint keycode = reader.UInt32();
                    uint state = reader.UInt32();
                    ForwardKey(window, keyval, keycode, state);
                    return;
                }
            }
        }
        catch (InvalidDataException)
        {
            // A malformed body: ignored, as libibus would fail to deserialise it.
        }
    }

    private void OnNameOwnerChanged(DBusMessage signal)
    {
        try
        {
            DBusReader reader = signal.Reader();
            string name = reader.String();
            string previousOwner = reader.String();
            // The owner that served the context left (or was replaced): the context is gone with it.
            if (name == _service && previousOwner.Length > 0 && _bus is not null)
                Drop("the input method left the bus");
        }
        catch (InvalidDataException)
        {
        }
    }

    private void DeleteSurroundingText(X11Window window, int offset, uint count)
    {
        if (!_surrounding.IsAvailable || count == 0)
            return;
        (int start, int length) = _surrounding.CharactersAroundCursor(offset, count);
        if (length == 0)
            return;
        // The composition is part of the element's text; it goes while the range is replaced, and comes back after.
        if (window.IsInputMethodComposing)
            window.OnInputMethodPreedit(default, 0, 0);
        window.ReplaceText(start, length, default);
        if (_focusedIn && _window == window && !window.IsClosed && _preeditVisible && _preedit.Length > 0)
            ShowPreedit(window);
    }

    private void ShowPreedit(X11Window window)
    {
        ReadOnlySpan<char> text = _preedit.Text;
        if (!_preeditVisible || text.Length == 0)
        {
            window.OnInputMethodPreedit(default, 0, 0);
            return;
        }
        int start, length;
        if (_preedit.SelectionStart >= 0)
        {
            start = IBusText.Utf16Offset(text, _preedit.SelectionStart);
            length = IBusText.Utf16Offset(text, _preedit.SelectionEnd) - start;
        }
        else
        {
            start = IBusText.Utf16Offset(text, _preeditCursor);
            length = 0;
        }
        window.OnInputMethodPreedit(text, start, length, _preedit.Clauses());
    }

    private void ForwardKey(X11Window window, uint keysym, uint ibusKeycode, uint state)
    {
        bool released = (state & ReleaseMask) != 0;
        uint keycode = ibusKeycode + 8;
        KeyModifiers modifiers = KeyModifiers.None;
        if ((state & ShiftMask) != 0)
            modifiers |= KeyModifiers.Shift;
        if ((state & ControlMask) != 0)
            modifiers |= KeyModifiers.Control;
        if ((state & Mod1Mask) != 0)
            modifiers |= KeyModifiers.Alt;
        if ((state & (Mod4Mask | SuperMask | MetaMask)) != 0)
            modifiers |= KeyModifiers.Meta;
        if ((state & LockMask) != 0)
            modifiers |= KeyModifiers.CapsLock;
        if ((state & Mod2Mask) != 0)
            modifiers |= KeyModifiers.NumLock;

        NamedKey named = KeyTables.Named(keysym);
        uint utf32 = XkbCommon.KeysymToUtf32 == null ? 0 : XkbCommon.KeysymToUtf32(keysym);
        bool printable = utf32 >= 0x20 && utf32 != 0x7F && System.Text.Rune.IsValid((int)utf32);
        Key key = named != NamedKey.Unidentified ? Key.FromNamed(named)
            : printable ? Key.FromCodePoint((int)utf32)
            : Key.FromNamed(NamedKey.Unidentified);
        KeyEvent keyEvent = new(released ? KeyEventKind.Up : KeyEventKind.Down, KeyTables.Code(ibusKeycode), key, modifiers);

        // The key being processed, sent back as the input method's way of declining it: the core has seen it already
        // unless a composition hid it.
        bool reported = _processing && !released && keysym == _processingKeysym && keycode == _processingKeycode && _processingReported;
        int length = 0;
        if (!released && printable && (modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) == 0)
            length = new System.Text.Rune((int)utf32).EncodeToUtf16(_keyText);
        window.OnInputMethodKey(keyEvent, reported, _keyText.AsSpan(0, length));
    }
}
