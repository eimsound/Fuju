using System.Text;
using Fuju.Platform;

namespace Fuju;

/// <summary>
/// A key that does not produce a character, as the layout and the system interpret it. Modelled on the
/// named <c>key</c> values of the W3C UI Events specification; each member's name is the value that
/// specification uses. Keys that produce characters are <see cref="Key"/>s holding the character.
/// </summary>
public enum NamedKey : ushort
{
    /// <summary>The platform could not identify the key.</summary>
    Unidentified,

    /// <summary>The key produces a character; see <see cref="Key.CodePoint"/>.</summary>
    Character,

    /// <summary>A dead key: it produces nothing itself and changes the character typed next (<c>´</c> then <c>e</c> gives <c>é</c>).</summary>
    Dead,

    /// <summary>An input method is processing the key.</summary>
    Process,

    // ---- Modifiers ----

    /// <summary><c>Alt</c>; <c>Option</c> on Apple keyboards.</summary>
    Alt,

    /// <summary><c>AltGr</c>.</summary>
    AltGraph,

    /// <summary><c>CapsLock</c>.</summary>
    CapsLock,

    /// <summary><c>Control</c>.</summary>
    Control,

    /// <summary><c>Fn</c>.</summary>
    Fn,

    /// <summary>The Windows, <c>Command</c> or Super key.</summary>
    Meta,

    /// <summary><c>NumLock</c>.</summary>
    NumLock,

    /// <summary><c>ScrollLock</c>.</summary>
    ScrollLock,

    /// <summary><c>Shift</c>.</summary>
    Shift,

    // ---- Whitespace (the space bar produces the character U+0020) ----

    /// <summary><c>Enter</c> or <c>Return</c>, including the keypad's.</summary>
    Enter,

    /// <summary><c>Tab</c>.</summary>
    Tab,

    // ---- Navigation ----

    /// <summary>The down arrow.</summary>
    ArrowDown,

    /// <summary>The left arrow.</summary>
    ArrowLeft,

    /// <summary>The right arrow.</summary>
    ArrowRight,

    /// <summary>The up arrow.</summary>
    ArrowUp,

    /// <summary><c>End</c>.</summary>
    End,

    /// <summary><c>Home</c>.</summary>
    Home,

    /// <summary><c>Page Down</c>.</summary>
    PageDown,

    /// <summary><c>Page Up</c>.</summary>
    PageUp,

    // ---- Editing ----

    /// <summary><c>Backspace</c>; <c>Delete</c> on Apple keyboards.</summary>
    Backspace,

    /// <summary><c>Clear</c>.</summary>
    Clear,

    /// <summary>Forward delete.</summary>
    Delete,

    /// <summary><c>Insert</c>.</summary>
    Insert,

    // ---- User interface ----

    /// <summary>The context menu key.</summary>
    ContextMenu,

    /// <summary><c>Escape</c>.</summary>
    Escape,

    /// <summary><c>Help</c>.</summary>
    Help,

    /// <summary><c>Pause</c>.</summary>
    Pause,

    /// <summary><c>PrintScreen</c>.</summary>
    PrintScreen,

    // ---- Input methods ----

    /// <summary>Starts composing a character.</summary>
    Compose,

    /// <summary><c>変換</c>.</summary>
    Convert,

    /// <summary><c>英数</c>: alphanumeric mode.</summary>
    Eisu,

    /// <summary><c>한/영</c>: switches between Hangul and Latin.</summary>
    HangulMode,

    /// <summary><c>한자</c>: converts to Hanja.</summary>
    HanjaMode,

    /// <summary><c>かな</c>, <c>カタカナ/ひらがな</c>: kana mode.</summary>
    KanaMode,

    /// <summary>Cycles through input modes.</summary>
    ModeChange,

    /// <summary><c>無変換</c>.</summary>
    NonConvert,

    // ---- Function keys ----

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

    // ---- Media and system ----

    /// <summary>Volume down.</summary>
    AudioVolumeDown,

    /// <summary>Mute.</summary>
    AudioVolumeMute,

    /// <summary>Volume up.</summary>
    AudioVolumeUp,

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
    LaunchApplication1,

    /// <summary>Launches the second application.</summary>
    LaunchApplication2,

    /// <summary>Launches mail.</summary>
    LaunchMail,

    /// <summary>Play or pause.</summary>
    MediaPlayPause,

    /// <summary>Stop.</summary>
    MediaStop,

    /// <summary>Next track.</summary>
    MediaTrackNext,

    /// <summary>Previous track.</summary>
    MediaTrackPrevious,

    /// <summary>Power.</summary>
    Power,

    /// <summary>Sleep.</summary>
    Standby,

    /// <summary>Wake up.</summary>
    WakeUp,
}

/// <summary>
/// A logical key: what a key press means with the current layout. Either a <see cref="NamedKey"/> or one
/// Unicode character. It is a small value and is never a string, so reporting one allocates nothing.
/// </summary>
/// <remarks>
/// <para>
/// For a key that produces a character, the character is the one the layout produces with the current
/// <c>Shift</c> and <c>AltGr</c>/<c>Option</c> state, as in the W3C <c>key</c> attribute: <c>Shift</c>+<c>1</c>
/// on a US layout is <c>!</c>. The space bar is the character U+0020, as in that specification.
/// </para>
/// <para>
/// While <c>Control</c> or <c>Meta</c> is held, platforms report the character the system uses for shortcuts
/// instead of a control character: <c>Control</c>+<c>C</c> is <c>c</c>, not U+0003, and on layouts without
/// Latin letters it is the Latin letter the system matches shortcuts against, where the system has one.
/// When a key produces more than one character, the first is reported; the text itself arrives through
/// <see cref="IWindowEvents.OnTextInput"/>.
/// </para>
/// </remarks>
public readonly struct Key : IEquatable<Key>
{
    private readonly int _codePoint;

    private Key(NamedKey named, int codePoint)
    {
        Named = named;
        _codePoint = codePoint;
    }

    /// <summary>What kind of key this is; <see cref="NamedKey.Character"/> for a key that produces a character.</summary>
    public NamedKey Named { get; }

    /// <summary>The character as a Unicode scalar value, or zero for a named key.</summary>
    public int CodePoint => _codePoint;

    /// <summary>Whether the key produces a character.</summary>
    public bool IsCharacter => Named == NamedKey.Character;

    /// <summary><c>Enter</c>.</summary>
    public static Key Enter => new(NamedKey.Enter, 0);

    /// <summary><c>Tab</c>.</summary>
    public static Key Tab => new(NamedKey.Tab, 0);

    /// <summary>The space bar: the character U+0020.</summary>
    public static Key Space => new(NamedKey.Character, ' ');

    /// <summary><c>Escape</c>.</summary>
    public static Key Escape => new(NamedKey.Escape, 0);

    /// <summary><c>Backspace</c>.</summary>
    public static Key Backspace => new(NamedKey.Backspace, 0);

    /// <summary>Forward delete.</summary>
    public static Key Delete => new(NamedKey.Delete, 0);

    /// <summary>The left arrow (<see cref="NamedKey.ArrowLeft"/>; the start side in left-to-right text).</summary>
    public static Key ArrowLeft => new(NamedKey.ArrowLeft, 0);

    /// <summary>The right arrow (<see cref="NamedKey.ArrowRight"/>).</summary>
    public static Key ArrowRight => new(NamedKey.ArrowRight, 0);

    /// <summary>The up arrow (<see cref="NamedKey.ArrowUp"/>).</summary>
    public static Key ArrowUp => new(NamedKey.ArrowUp, 0);

    /// <summary>The down arrow (<see cref="NamedKey.ArrowDown"/>).</summary>
    public static Key ArrowDown => new(NamedKey.ArrowDown, 0);

    /// <summary><c>Home</c>.</summary>
    public static Key Home => new(NamedKey.Home, 0);

    /// <summary><c>End</c>.</summary>
    public static Key End => new(NamedKey.End, 0);

    /// <summary><c>Page Up</c>.</summary>
    public static Key PageUp => new(NamedKey.PageUp, 0);

    /// <summary><c>Page Down</c>.</summary>
    public static Key PageDown => new(NamedKey.PageDown, 0);

    /// <summary>A named key.</summary>
    public static Key FromNamed(NamedKey named) =>
        named == NamedKey.Character ? throw new ArgumentException("A character key needs its character; use FromCodePoint.", nameof(named)) : new Key(named, 0);

    /// <summary>A key that produces a character.</summary>
    /// <param name="codePoint">The character, a Unicode scalar value.</param>
    public static Key FromCodePoint(int codePoint)
    {
        if (!Rune.IsValid(codePoint))
            throw new ArgumentOutOfRangeException(nameof(codePoint), "Not a Unicode scalar value.");
        return new Key(NamedKey.Character, codePoint);
    }

    /// <summary>A named key.</summary>
    public static implicit operator Key(NamedKey named) => FromNamed(named);

    /// <summary>A key that produces a character. Surrogates are not characters and are rejected.</summary>
    public static implicit operator Key(char character) => FromCodePoint(character);

    /// <summary>
    /// Whether two keys are the same, comparing characters without regard to case (by the invariant
    /// simple case mapping), so that <c>z</c> and <c>Z</c> match. Shortcuts compare keys this way.
    /// </summary>
    public bool EqualsIgnoringCase(Key other)
    {
        if (Named != other.Named)
            return false;
        if (_codePoint == other._codePoint)
            return true;
        return Named == NamedKey.Character &&
               Rune.ToLowerInvariant(new Rune(_codePoint)) == Rune.ToLowerInvariant(new Rune(other._codePoint));
    }

    /// <inheritdoc/>
    public bool Equals(Key other) => Named == other.Named && _codePoint == other._codePoint;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Key other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => ((int)Named << 21) ^ _codePoint;

    /// <summary>Whether two keys are the same.</summary>
    public static bool operator ==(Key left, Key right) => left.Equals(right);

    /// <summary>Whether two keys differ.</summary>
    public static bool operator !=(Key left, Key right) => !left.Equals(right);
}

/// <summary>Modifier keys and lock states.</summary>
[Flags]
public enum KeyModifiers : ushort
{
    /// <summary>No modifiers.</summary>
    None = 0,

    /// <summary><c>Shift</c>.</summary>
    Shift = 1 << 0,

    /// <summary><c>Control</c>.</summary>
    Control = 1 << 1,

    /// <summary><c>Alt</c>; <c>Option</c> on Apple keyboards. <c>AltGr</c> is reported as <c>Control</c>+<c>Alt</c> where the system does so.</summary>
    Alt = 1 << 2,

    /// <summary>The Windows key, <c>Command</c> on Apple keyboards, Super on Linux.</summary>
    Meta = 1 << 3,

    /// <summary>
    /// The modifier that the platform's own shortcuts use: <see cref="Meta"/> (<c>Command</c>) on Apple
    /// systems and <see cref="Control"/> elsewhere (see <see cref="IPlatform.PrimaryModifier"/>). It only
    /// appears in shortcut chords, which resolve it when they are matched; events never carry it.
    /// </summary>
    Primary = 1 << 4,

    /// <summary>Caps Lock is on. A lock state, ignored when shortcuts are matched.</summary>
    CapsLock = 1 << 8,

    /// <summary>Num Lock is on. A lock state, ignored when shortcuts are matched.</summary>
    NumLock = 1 << 9,
}
