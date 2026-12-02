namespace Fuju.Platform;

/// <summary>
/// A physical key: where the key is on the keyboard, whatever the layout prints on it. Modelled on the
/// <c>code</c> values of the W3C UI Events specification; each member's name is the value that
/// specification uses.
/// </summary>
/// <remarks>
/// A physical code names the key at that position on a US keyboard: on a French AZERTY keyboard the key
/// that prints <c>A</c> reports <see cref="KeyQ"/>. Use it for keys whose meaning is their position
/// (game controls, the key beside <c>Shift</c>); use <see cref="Key"/> for keys whose meaning is what they
/// produce. Platforms report <see cref="Unidentified"/> for keys this enumeration does not name.
/// </remarks>
public enum KeyCode : ushort
{
    /// <summary>A key the platform could not identify.</summary>
    Unidentified,

    // ---- Writing system keys ----

    /// <summary><c>`~</c> on a US keyboard.</summary>
    Backquote,

    /// <summary><c>\|</c> on a US keyboard.</summary>
    Backslash,

    /// <summary><c>[{</c> on a US keyboard.</summary>
    BracketLeft,

    /// <summary><c>]}</c> on a US keyboard.</summary>
    BracketRight,

    /// <summary><c>,&lt;</c> on a US keyboard.</summary>
    Comma,

    /// <summary><c>0)</c> on a US keyboard.</summary>
    Digit0,

    /// <summary><c>1!</c> on a US keyboard.</summary>
    Digit1,

    /// <summary><c>2@</c> on a US keyboard.</summary>
    Digit2,

    /// <summary><c>3#</c> on a US keyboard.</summary>
    Digit3,

    /// <summary><c>4$</c> on a US keyboard.</summary>
    Digit4,

    /// <summary><c>5%</c> on a US keyboard.</summary>
    Digit5,

    /// <summary><c>6^</c> on a US keyboard.</summary>
    Digit6,

    /// <summary><c>7&amp;</c> on a US keyboard.</summary>
    Digit7,

    /// <summary><c>8*</c> on a US keyboard.</summary>
    Digit8,

    /// <summary><c>9(</c> on a US keyboard.</summary>
    Digit9,

    /// <summary><c>=+</c> on a US keyboard.</summary>
    Equal,

    /// <summary>The key between the left <c>Shift</c> and <c>Z</c> on ISO keyboards.</summary>
    IntlBackslash,

    /// <summary><c>ろ</c> on a Japanese keyboard.</summary>
    IntlRo,

    /// <summary><c>¥</c> on a Japanese keyboard.</summary>
    IntlYen,

    /// <summary><c>A</c> on a US keyboard.</summary>
    KeyA,

    /// <summary><c>B</c> on a US keyboard.</summary>
    KeyB,

    /// <summary><c>C</c> on a US keyboard.</summary>
    KeyC,

    /// <summary><c>D</c> on a US keyboard.</summary>
    KeyD,

    /// <summary><c>E</c> on a US keyboard.</summary>
    KeyE,

    /// <summary><c>F</c> on a US keyboard.</summary>
    KeyF,

    /// <summary><c>G</c> on a US keyboard.</summary>
    KeyG,

    /// <summary><c>H</c> on a US keyboard.</summary>
    KeyH,

    /// <summary><c>I</c> on a US keyboard.</summary>
    KeyI,

    /// <summary><c>J</c> on a US keyboard.</summary>
    KeyJ,

    /// <summary><c>K</c> on a US keyboard.</summary>
    KeyK,

    /// <summary><c>L</c> on a US keyboard.</summary>
    KeyL,

    /// <summary><c>M</c> on a US keyboard.</summary>
    KeyM,

    /// <summary><c>N</c> on a US keyboard.</summary>
    KeyN,

    /// <summary><c>O</c> on a US keyboard.</summary>
    KeyO,

    /// <summary><c>P</c> on a US keyboard.</summary>
    KeyP,

    /// <summary><c>Q</c> on a US keyboard.</summary>
    KeyQ,

    /// <summary><c>R</c> on a US keyboard.</summary>
    KeyR,

    /// <summary><c>S</c> on a US keyboard.</summary>
    KeyS,

    /// <summary><c>T</c> on a US keyboard.</summary>
    KeyT,

    /// <summary><c>U</c> on a US keyboard.</summary>
    KeyU,

    /// <summary><c>V</c> on a US keyboard.</summary>
    KeyV,

    /// <summary><c>W</c> on a US keyboard.</summary>
    KeyW,

    /// <summary><c>X</c> on a US keyboard.</summary>
    KeyX,

    /// <summary><c>Y</c> on a US keyboard.</summary>
    KeyY,

    /// <summary><c>Z</c> on a US keyboard.</summary>
    KeyZ,

    /// <summary><c>-_</c> on a US keyboard.</summary>
    Minus,

    /// <summary><c>.&gt;</c> on a US keyboard.</summary>
    Period,

    /// <summary><c>'"</c> on a US keyboard.</summary>
    Quote,

    /// <summary><c>;:</c> on a US keyboard.</summary>
    Semicolon,

    /// <summary><c>/?</c> on a US keyboard.</summary>
    Slash,

    // ---- Functional keys ----

    /// <summary>The left <c>Alt</c> key; <c>Option</c> on Apple keyboards.</summary>
    AltLeft,

    /// <summary>The right <c>Alt</c> key; <c>AltGr</c> on many layouts, <c>Option</c> on Apple keyboards.</summary>
    AltRight,

    /// <summary><c>Backspace</c>; <c>Delete</c> on Apple keyboards.</summary>
    Backspace,

    /// <summary><c>CapsLock</c>.</summary>
    CapsLock,

    /// <summary>The context menu key.</summary>
    ContextMenu,

    /// <summary>The left <c>Control</c> key.</summary>
    ControlLeft,

    /// <summary>The right <c>Control</c> key.</summary>
    ControlRight,

    /// <summary><c>Enter</c> or <c>Return</c>.</summary>
    Enter,

    /// <summary>The left Windows, <c>Command</c> or Super key.</summary>
    MetaLeft,

    /// <summary>The right Windows, <c>Command</c> or Super key.</summary>
    MetaRight,

    /// <summary>The left <c>Shift</c> key.</summary>
    ShiftLeft,

    /// <summary>The right <c>Shift</c> key.</summary>
    ShiftRight,

    /// <summary>The space bar.</summary>
    Space,

    /// <summary><c>Tab</c>.</summary>
    Tab,

    /// <summary><c>変換</c> on a Japanese keyboard.</summary>
    Convert,

    /// <summary><c>カタカナ/ひらがな/ローマ字</c> on a Japanese keyboard.</summary>
    KanaMode,

    /// <summary><c>한/영</c> on a Korean keyboard, <c>かな</c> on an Apple Japanese keyboard.</summary>
    Lang1,

    /// <summary><c>한자</c> on a Korean keyboard, <c>英数</c> on an Apple Japanese keyboard.</summary>
    Lang2,

    /// <summary><c>無変換</c> on a Japanese keyboard.</summary>
    NonConvert,

    // ---- Control pad ----

    /// <summary>Forward delete.</summary>
    Delete,

    /// <summary><c>End</c>.</summary>
    End,

    /// <summary><c>Help</c>.</summary>
    Help,

    /// <summary><c>Home</c>.</summary>
    Home,

    /// <summary><c>Insert</c>.</summary>
    Insert,

    /// <summary><c>Page Down</c>.</summary>
    PageDown,

    /// <summary><c>Page Up</c>.</summary>
    PageUp,

    // ---- Arrow pad ----

    /// <summary>The down arrow.</summary>
    ArrowDown,

    /// <summary>The left arrow.</summary>
    ArrowLeft,

    /// <summary>The right arrow.</summary>
    ArrowRight,

    /// <summary>The up arrow.</summary>
    ArrowUp,

    // ---- Numeric keypad ----

    /// <summary><c>NumLock</c>; <c>Clear</c> on Apple keyboards.</summary>
    NumLock,

    /// <summary>Keypad <c>0</c>.</summary>
    Numpad0,

    /// <summary>Keypad <c>1</c>.</summary>
    Numpad1,

    /// <summary>Keypad <c>2</c>.</summary>
    Numpad2,

    /// <summary>Keypad <c>3</c>.</summary>
    Numpad3,

    /// <summary>Keypad <c>4</c>.</summary>
    Numpad4,

    /// <summary>Keypad <c>5</c>.</summary>
    Numpad5,

    /// <summary>Keypad <c>6</c>.</summary>
    Numpad6,

    /// <summary>Keypad <c>7</c>.</summary>
    Numpad7,

    /// <summary>Keypad <c>8</c>.</summary>
    Numpad8,

    /// <summary>Keypad <c>9</c>.</summary>
    Numpad9,

    /// <summary>Keypad <c>+</c>.</summary>
    NumpadAdd,

    /// <summary>Keypad <c>,</c> (Brazilian and Japanese keyboards).</summary>
    NumpadComma,

    /// <summary>Keypad <c>.</c>.</summary>
    NumpadDecimal,

    /// <summary>Keypad <c>/</c>.</summary>
    NumpadDivide,

    /// <summary>Keypad <c>Enter</c>.</summary>
    NumpadEnter,

    /// <summary>Keypad <c>=</c>.</summary>
    NumpadEqual,

    /// <summary>Keypad <c>*</c>.</summary>
    NumpadMultiply,

    /// <summary>Keypad <c>-</c>.</summary>
    NumpadSubtract,

    // ---- Function section ----

    /// <summary><c>Escape</c>.</summary>
    Escape,

    /// <summary><c>F1</c>.</summary>
    F1,

    /// <summary><c>F2</c>.</summary>
    F2,

    /// <summary><c>F3</c>.</summary>
    F3,

    /// <summary><c>F4</c>.</summary>
    F4,

    /// <summary><c>F5</c>.</summary>
    F5,

    /// <summary><c>F6</c>.</summary>
    F6,

    /// <summary><c>F7</c>.</summary>
    F7,

    /// <summary><c>F8</c>.</summary>
    F8,

    /// <summary><c>F9</c>.</summary>
    F9,

    /// <summary><c>F10</c>.</summary>
    F10,

    /// <summary><c>F11</c>.</summary>
    F11,

    /// <summary><c>F12</c>.</summary>
    F12,

    /// <summary><c>F13</c>.</summary>
    F13,

    /// <summary><c>F14</c>.</summary>
    F14,

    /// <summary><c>F15</c>.</summary>
    F15,

    /// <summary><c>F16</c>.</summary>
    F16,

    /// <summary><c>F17</c>.</summary>
    F17,

    /// <summary><c>F18</c>.</summary>
    F18,

    /// <summary><c>F19</c>.</summary>
    F19,

    /// <summary><c>F20</c>.</summary>
    F20,

    /// <summary><c>F21</c>.</summary>
    F21,

    /// <summary><c>F22</c>.</summary>
    F22,

    /// <summary><c>F23</c>.</summary>
    F23,

    /// <summary><c>F24</c>.</summary>
    F24,

    /// <summary><c>Fn</c>, where the system reports it.</summary>
    Fn,

    /// <summary><c>PrintScreen</c>.</summary>
    PrintScreen,

    /// <summary><c>ScrollLock</c>.</summary>
    ScrollLock,

    /// <summary><c>Pause</c>.</summary>
    Pause,

    // ---- Media and system keys ----

    /// <summary>Browser back.</summary>
    BrowserBack,

    /// <summary>Browser favourites.</summary>
    BrowserFavorites,

    /// <summary>Browser forward.</summary>
    BrowserForward,

    /// <summary>Browser home.</summary>
    BrowserHome,

    /// <summary>Browser refresh.</summary>
    BrowserRefresh,

    /// <summary>Browser search.</summary>
    BrowserSearch,

    /// <summary>Browser stop.</summary>
    BrowserStop,

    /// <summary>Eject.</summary>
    Eject,

    /// <summary>Launches the first application.</summary>
    LaunchApp1,

    /// <summary>Launches the second application.</summary>
    LaunchApp2,

    /// <summary>Launches mail.</summary>
    LaunchMail,

    /// <summary>Play or pause.</summary>
    MediaPlayPause,

    /// <summary>Selects media.</summary>
    MediaSelect,

    /// <summary>Stop.</summary>
    MediaStop,

    /// <summary>Next track.</summary>
    MediaTrackNext,

    /// <summary>Previous track.</summary>
    MediaTrackPrevious,

    /// <summary>Power.</summary>
    Power,

    /// <summary>Sleep.</summary>
    Sleep,

    /// <summary>Volume down.</summary>
    AudioVolumeDown,

    /// <summary>Mute.</summary>
    AudioVolumeMute,

    /// <summary>Volume up.</summary>
    AudioVolumeUp,

    /// <summary>Wake up.</summary>
    WakeUp,
}

/// <summary>The kind of a key event.</summary>
public enum KeyEventKind : byte
{
    /// <summary>A key went down, or repeats while held (<see cref="KeyEvent.IsRepeat"/>).</summary>
    Down,

    /// <summary>A key was released.</summary>
    Up,
}

/// <summary>A key press or release delivered to a window.</summary>
/// <remarks>
/// Text typed on the keyboard does not arrive here but through <see cref="IWindowEvents.OnTextInput"/>
/// and the composition callbacks, after the key event has gone unhandled.
/// </remarks>
public readonly struct KeyEvent : IEquatable<KeyEvent>
{
    /// <summary>Creates a key event.</summary>
    /// <param name="Kind">Whether the key went down or up.</param>
    /// <param name="Code">The physical key.</param>
    /// <param name="Key">What the key means with the current layout.</param>
    /// <param name="Modifiers">The modifiers held, including the key itself if it is a modifier going down.</param>
    /// <param name="IsRepeat">Whether this is an automatic repeat of a key that is being held.</param>
    public KeyEvent(KeyEventKind Kind, KeyCode Code, Key Key, KeyModifiers Modifiers, bool IsRepeat = false)
    {
        this.Kind = Kind;
        this.Code = Code;
        this.Key = Key;
        this.Modifiers = Modifiers;
        this.IsRepeat = IsRepeat;
    }

    /// <summary>Whether the key went down or up.</summary>
    public KeyEventKind Kind { get; init; }

    /// <summary>The physical key.</summary>
    public KeyCode Code { get; init; }

    /// <summary>What the key means with the current layout.</summary>
    public Key Key { get; init; }

    /// <summary>The modifiers held, including the key itself if it is a modifier going down.</summary>
    public KeyModifiers Modifiers { get; init; }

    /// <summary>Whether this is an automatic repeat of a key that is being held.</summary>
    public bool IsRepeat { get; init; }

    /// <inheritdoc/>
    public bool Equals(KeyEvent other) =>
        Kind == other.Kind && Code == other.Code && Key == other.Key && Modifiers == other.Modifiers && IsRepeat == other.IsRepeat;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is KeyEvent other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Kind, (int)Code, Key, (int)Modifiers, IsRepeat);

    /// <summary>Whether two events are equal.</summary>
    public static bool operator ==(KeyEvent left, KeyEvent right) => left.Equals(right);

    /// <summary>Whether two events differ.</summary>
    public static bool operator !=(KeyEvent left, KeyEvent right) => !left.Equals(right);
}
