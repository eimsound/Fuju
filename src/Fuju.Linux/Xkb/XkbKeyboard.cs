using System.Text;
using Fuju.Platform;
using static Fuju.Linux.Xkb.XkbCommon;

namespace Fuju.Linux.Xkb;

/// <summary>What a key press means for text, after the compose table has seen it.</summary>
internal enum ComposeResult
{
    /// <summary>Not part of a sequence: the key's own text (if any) applies.</summary>
    None,

    /// <summary>The key started or continued a sequence; <see cref="XkbKeyboard.ComposingText"/> shows it so far.</summary>
    Composing,

    /// <summary>The sequence is complete; <see cref="XkbKeyboard.ComposedText"/> holds its result.</summary>
    Composed,

    /// <summary>The key cancelled a sequence; nothing is typed.</summary>
    Cancelled,
}

/// <summary>
/// One keyboard's keymap, state and compose state, shared by the Wayland and X11 backends: translates key codes into
/// <see cref="KeyEvent"/>s, text and compose sequences (dead keys and the <c>Compose</c> key).
/// </summary>
/// <remarks>
/// Key codes here are XKB key codes: the Linux key code plus 8 (what X11 reports, and what Wayland's key event plus 8
/// gives). The compose table is the one for the locale in <c>LC_ALL</c>, <c>LC_CTYPE</c> or <c>LANG</c>, falling back to
/// <c>en_US.UTF-8</c>, as GTK and Qt choose it.
/// </remarks>
internal sealed unsafe class XkbKeyboard : IDisposable
{
    private readonly nint _context;
    private nint _keymap;
    private nint _state;
    private nint _composeTable;
    private nint _compose;
    private uint _shift, _control, _alt, _super, _caps, _num, _level3;
    private readonly char[] _composing = new char[16];
    private int _composingLength;
    private char[] _composed = new char[16];
    private int _composedLength;
    private readonly char[] _text = new char[8];

    private XkbKeyboard(nint context) => _context = context;

    /// <summary>Creates a keyboard without a keymap yet; returns null and the reason when libxkbcommon is missing.</summary>
    public static XkbKeyboard? Create(out string? error)
    {
        error = Load();
        if (error is not null)
            return null;
        nint context = ContextNew(0);
        if (context == 0)
        {
            error = "xkb_context_new failed";
            return null;
        }
        XkbKeyboard keyboard = new(context);
        keyboard.LoadCompose();
        return keyboard;
    }

    /// <summary>The libxkbcommon context.</summary>
    public nint Context => _context;

    /// <summary>Whether a keymap has been set.</summary>
    public bool HasKeymap => _state != 0;

    /// <summary>The current state, for the X11 backend's updates.</summary>
    public nint State => _state;

    /// <summary>The text of the sequence being composed (dead keys shown as their spacing accents).</summary>
    public ReadOnlySpan<char> ComposingText => _composing.AsSpan(0, _composingLength);

    /// <summary>The result of the sequence just completed.</summary>
    public ReadOnlySpan<char> ComposedText => _composed.AsSpan(0, _composedLength);

    /// <summary>Whether a compose sequence is in progress.</summary>
    public bool IsComposing => _composingLength > 0;

    /// <summary>Sets the keymap from its text (Wayland's <c>keymap</c> event, format XKB_KEYMAP_FORMAT_TEXT_V1).</summary>
    public bool SetKeymapFromText(byte* text, nuint length)
    {
        if (length > 0 && text[length - 1] == 0)
            length--;
        nint keymap = KeymapNewFromBuffer(_context, text, length, XKB_KEYMAP_FORMAT_TEXT_V1, 0);
        if (keymap == 0)
            return false;
        nint state = StateNew(keymap);
        if (state == 0)
        {
            KeymapUnref(keymap);
            return false;
        }
        Replace(keymap, state);
        return true;
    }

    /// <summary>Sets a keymap and state made elsewhere (X11: from the server's XKB extension); takes ownership.</summary>
    public void SetKeymap(nint keymap, nint state) => Replace(keymap, state);

    /// <summary>Applies the modifier and layout state reported by the window system.</summary>
    public void UpdateMask(uint depressed, uint latched, uint locked, uint depressedLayout, uint latchedLayout, uint lockedLayout)
    {
        if (_state != 0)
            StateUpdateMask(_state, depressed, latched, locked, depressedLayout, latchedLayout, lockedLayout);
    }

    /// <summary>The modifiers and locks in effect.</summary>
    public KeyModifiers Modifiers
    {
        get
        {
            if (_state == 0)
                return KeyModifiers.None;
            KeyModifiers modifiers = KeyModifiers.None;
            if (IsActive(_shift))
                modifiers |= KeyModifiers.Shift;
            if (IsActive(_control))
                modifiers |= KeyModifiers.Control;
            if (IsActive(_alt))
                modifiers |= KeyModifiers.Alt;
            if (IsActive(_super))
                modifiers |= KeyModifiers.Meta;
            if (IsActive(_caps))
                modifiers |= KeyModifiers.CapsLock;
            if (IsActive(_num))
                modifiers |= KeyModifiers.NumLock;
            return modifiers;
        }
    }

    /// <summary>Whether the key repeats while held, by the keymap.</summary>
    public bool Repeats(uint keycode) => _keymap != 0 && KeymapKeyRepeats(_keymap, keycode) != 0;

    /// <summary>The keysym of the key with the current state.</summary>
    public uint Keysym(uint keycode) => _state == 0 ? 0 : StateKeyGetOneSym(_state, keycode);

    /// <summary>
    /// Translates a key event. The modifiers are those in effect when the key event arrives (so a modifier key going
    /// down includes itself once the window system has updated the state, as Wayland and X11 report it).
    /// </summary>
    public KeyEvent Translate(uint keycode, KeyEventKind kind, bool repeat)
    {
        KeyCode code = KeyTables.Code(keycode - 8);
        KeyModifiers modifiers = Modifiers;
        if (_state == 0)
            return new KeyEvent(kind, code, Key.FromNamed(NamedKey.Unidentified), modifiers, repeat);

        uint keysym = StateKeyGetOneSym(_state, keycode);
        NamedKey named = KeyTables.Named(keysym);
        Key key;
        if (named != NamedKey.Unidentified)
        {
            key = Key.FromNamed(named);
        }
        else
        {
            // The keysym's own character: xkb_state_key_get_utf32 would apply the Control transformation (Ctrl+C is
            // U+0003), which the contract does not want.
            uint utf32 = KeysymToUtf32(keysym);
            if ((modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0 && !IsLatin(utf32))
                utf32 = LatinShortcutCharacter(keycode, utf32);
            key = utf32 != 0 && System.Text.Rune.IsValid((int)utf32) && utf32 >= 0x20 && utf32 != 0x7F
                ? Key.FromCodePoint((int)utf32)
                : Key.FromNamed(NamedKey.Unidentified);
        }
        return new KeyEvent(kind, code, key, modifiers, repeat);
    }

    /// <summary>
    /// The text a key press types with the current state (no compose handling): its characters, with the Control
    /// transformation, empty for keys that type nothing or while Control, Alt or Super is held for a shortcut.
    /// </summary>
    public ReadOnlySpan<char> Text(uint keycode)
    {
        if (_state == 0)
            return default;
        KeyModifiers modifiers = Modifiers;
        if ((modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0 && !IsActive(_level3))
            return default;
        uint utf32 = StateKeyGetUtf32(_state, keycode);
        if (utf32 < 0x20 || utf32 == 0x7F || !System.Text.Rune.IsValid((int)utf32))
            return default;
        int length = new System.Text.Rune((int)utf32).EncodeToUtf16(_text);
        return _text.AsSpan(0, length);
    }

    /// <summary>
    /// Feeds a key press to the compose state. Keys that the compose table does not know (modifiers, keys outside any
    /// sequence) return <see cref="ComposeResult.None"/>.
    /// </summary>
    public ComposeResult Compose(uint keycode)
    {
        if (_compose == 0 || _state == 0)
            return ComposeResult.None;
        uint keysym = StateKeyGetOneSym(_state, keycode);
        if (ComposeStateFeed(_compose, keysym) == XKB_COMPOSE_FEED_IGNORED)
            return ComposeResult.None;
        switch (ComposeStateGetStatus(_compose))
        {
            case XKB_COMPOSE_COMPOSING:
                AppendComposing(keysym);
                return ComposeResult.Composing;
            case XKB_COMPOSE_COMPOSED:
            {
                // The result's length is returned as snprintf does: a longer one (a user's Compose file may give any
                // text) is read again whole, never cut inside a character.
                byte* utf8 = stackalloc byte[64];
                int length = ComposeStateGetUtf8(_compose, utf8, 64);
                ReadOnlySpan<byte> bytes = new(utf8, Math.Clamp(length, 0, 63));
                if (length >= 64)
                {
                    byte[] whole = new byte[length + 1];
                    fixed (byte* p = whole)
                        length = ComposeStateGetUtf8(_compose, p, (nuint)whole.Length);
                    bytes = whole.AsSpan(0, Math.Clamp(length, 0, whole.Length - 1));
                }

                int chars = Encoding.UTF8.GetCharCount(bytes);
                if (chars > _composed.Length)
                    _composed = new char[chars];
                _composedLength = Encoding.UTF8.GetChars(bytes, _composed);
                _composingLength = 0;
                ComposeStateReset(_compose);
                return ComposeResult.Composed;
            }
            case XKB_COMPOSE_CANCELLED:
                _composingLength = 0;
                ComposeStateReset(_compose);
                return ComposeResult.Cancelled;
            default:
                bool was = _composingLength > 0;
                _composingLength = 0;
                return was ? ComposeResult.Cancelled : ComposeResult.None;
        }
    }

    /// <summary>Abandons a compose sequence in progress (focus lost, text input stopped).</summary>
    public void ResetCompose()
    {
        _composingLength = 0;
        if (_compose != 0)
            ComposeStateReset(_compose);
    }

    public void Dispose()
    {
        Replace(0, 0);
        if (_compose != 0)
            ComposeStateUnref(_compose);
        if (_composeTable != 0)
            ComposeTableUnref(_composeTable);
        _compose = _composeTable = 0;
        ContextUnref(_context);
    }

    private void Replace(nint keymap, nint state)
    {
        if (_state != 0)
            StateUnref(_state);
        if (_keymap != 0)
            KeymapUnref(_keymap);
        _keymap = keymap;
        _state = state;
        if (keymap == 0)
            return;
        _shift = ModIndex("Shift"u8);
        _control = ModIndex("Control"u8);
        _alt = ModIndex("Mod1"u8);
        _super = ModIndex("Mod4"u8);
        _caps = ModIndex("Lock"u8);
        _num = ModIndex("Mod2"u8);
        _level3 = ModIndex("Mod5"u8);
    }

    private uint ModIndex(ReadOnlySpan<byte> name)
    {
        fixed (byte* p = name)
            return KeymapModGetIndex(_keymap, p);
    }

    private bool IsActive(uint index) => index != XKB_MOD_INVALID && StateModIndexIsActive(_state, index, XKB_STATE_MODS_EFFECTIVE) > 0;

    private static bool IsLatin(uint utf32) => utf32 < 0x250;

    /// <summary>
    /// For shortcuts on layouts without Latin letters: the Latin character of the same key in the first layout of the
    /// keymap that has one (a Russian layout next to a US one gives <c>c</c> for the key of <c>с</c>), as GTK matches
    /// shortcuts. Returns <paramref name="fallback"/> when no layout has one.
    /// </summary>
    private uint LatinShortcutCharacter(uint keycode, uint fallback)
    {
        uint layouts = KeymapNumLayouts(_keymap);
        for (uint layout = 0; layout < layouts; layout++)
        {
            uint* syms;
            int count = KeymapKeyGetSymsByLevel(_keymap, keycode, layout, 0, &syms);
            if (count > 0)
            {
                uint utf32 = KeysymToUtf32(syms[0]);
                if (utf32 is >= 'a' and <= 'z' or >= 'A' and <= 'Z')
                    return utf32;
            }
        }
        return fallback;
    }

    private void AppendComposing(uint keysym)
    {
        char c = KeyTables.DeadKeyCharacter(keysym);
        if (c == '\0')
        {
            uint utf32 = KeysymToUtf32(keysym);
            c = keysym == 0xff20 ? '·' : utf32 is > 0x20 and < 0xFFFF ? (char)utf32 : '\0'; // Multi_key shows a middle dot
        }
        if (c != '\0' && _composingLength < _composing.Length)
            _composing[_composingLength++] = c;
    }

    private void LoadCompose()
    {
        string? locale = FirstSet("LC_ALL") ?? FirstSet("LC_CTYPE") ?? FirstSet("LANG");
        _composeTable = locale is null ? 0 : TableFor(locale);
        if (_composeTable == 0)
            _composeTable = TableFor("en_US.UTF-8");
        if (_composeTable != 0)
            _compose = ComposeStateNew(_composeTable, 0);
    }

    private nint TableFor(string locale)
    {
        Span<byte> name = stackalloc byte[128];
        int length = Encoding.UTF8.GetBytes(locale.AsSpan(0, Math.Min(locale.Length, 100)), name);
        name[length] = 0;
        fixed (byte* p = name)
            return ComposeTableNewFromLocale(_context, p, 0);
    }

    private static string? FirstSet(string variable)
    {
        string? value = Environment.GetEnvironmentVariable(variable);
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
