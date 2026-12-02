using System.Text;
using Fuju.Platform;

namespace Fuju.Input;

/// <summary>
/// A key combination that triggers a shortcut: modifiers and either a logical key (what the layout
/// produces) or a physical key (where it is).
/// </summary>
/// <remarks>
/// <para>
/// Write platform conventions once with <see cref="KeyModifiers.Primary"/>:
/// <c>new KeyChord('s', KeyModifiers.Primary)</c> is <c>Command</c>+<c>S</c> on Apple systems and
/// <c>Control</c>+<c>S</c> elsewhere.
/// </para>
/// <para>Matching rules:</para>
/// <list type="bullet">
/// <item>The modifiers held must be exactly the chord's, after <see cref="KeyModifiers.Primary"/> is resolved. Lock states are ignored.</item>
/// <item>
/// A logical chord compares characters without regard to case, so <c>Primary</c>+<c>Shift</c>+<c>z</c>
/// matches the <c>Z</c> that <c>Shift</c> produces. For a character that has no case (<c>?</c>, <c>+</c>),
/// <c>Shift</c> may be held without being listed, because the layout may need it to produce the character.
/// </item>
/// <item>A physical chord compares <see cref="KeyEvent.Code"/>, whatever the layout.</item>
/// </list>
/// </remarks>
public readonly struct KeyChord : IEquatable<KeyChord>
{
    private const KeyModifiers ChordModifiers = KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Primary;
    private const KeyModifiers HeldModifiers = KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta;

    /// <summary>A chord on a logical key.</summary>
    /// <param name="key">The key, as the layout produces it.</param>
    /// <param name="modifiers">The modifiers; lock states are ignored.</param>
    public KeyChord(Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        Key = key;
        Modifiers = modifiers & ChordModifiers;
    }

    private KeyChord(KeyCode code, KeyModifiers modifiers)
    {
        Code = code;
        Modifiers = modifiers & ChordModifiers;
    }

    /// <summary>A chord on a physical key, matched by position whatever the layout.</summary>
    /// <param name="code">The physical key.</param>
    /// <param name="modifiers">The modifiers; lock states are ignored.</param>
    public static KeyChord Physical(KeyCode code, KeyModifiers modifiers = KeyModifiers.None)
    {
        if (code == KeyCode.Unidentified)
            throw new ArgumentException("A physical chord needs an identified key.", nameof(code));
        return new KeyChord(code, modifiers);
    }

    /// <summary>The logical key, for a chord that is not physical.</summary>
    public Key Key { get; }

    /// <summary>The physical key, for a physical chord; otherwise <see cref="KeyCode.Unidentified"/>.</summary>
    public KeyCode Code { get; }

    /// <summary>The modifiers, possibly including <see cref="KeyModifiers.Primary"/>.</summary>
    public KeyModifiers Modifiers { get; }

    /// <summary>Whether the chord matches by physical key.</summary>
    public bool IsPhysical => Code != KeyCode.Unidentified;

    /// <summary>The chord's modifiers with <see cref="KeyModifiers.Primary"/> replaced by the platform's modifier.</summary>
    internal KeyModifiers Resolve(KeyModifiers primary) =>
        (Modifiers & KeyModifiers.Primary) == 0 ? Modifiers : (Modifiers & ~KeyModifiers.Primary) | primary;

    /// <summary>Whether a key press triggers this chord.</summary>
    /// <param name="keyEvent">The event; releases never match.</param>
    /// <param name="primary">What <see cref="KeyModifiers.Primary"/> stands for on this platform.</param>
    public bool Matches(in KeyEvent keyEvent, KeyModifiers primary)
    {
        if (keyEvent.Kind != KeyEventKind.Down)
            return false;
        KeyModifiers wanted = Resolve(primary);
        KeyModifiers held = keyEvent.Modifiers & HeldModifiers;
        if (IsPhysical)
            return held == wanted && keyEvent.Code == Code;
        if (!Key.EqualsIgnoringCase(keyEvent.Key))
            return false;
        if (held == wanted)
            return true;

        // Shift may be needed to produce a character without case; it does not have to be listed.
        return (wanted & KeyModifiers.Shift) == 0 && held == (wanted | KeyModifiers.Shift) && Key.IsCharacter && IsCaseless(Key.CodePoint);
    }

    private static bool IsCaseless(int codePoint)
    {
        var rune = new Rune(codePoint);
        return Rune.ToLowerInvariant(rune) == rune && Rune.ToUpperInvariant(rune) == rune;
    }

    /// <inheritdoc/>
    public bool Equals(KeyChord other) => Key == other.Key && Code == other.Code && Modifiers == other.Modifiers;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is KeyChord other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Key, (int)Code, (int)Modifiers);

    /// <summary>Whether two chords are the same.</summary>
    public static bool operator ==(KeyChord left, KeyChord right) => left.Equals(right);

    /// <summary>Whether two chords differ.</summary>
    public static bool operator !=(KeyChord left, KeyChord right) => !left.Equals(right);
}
