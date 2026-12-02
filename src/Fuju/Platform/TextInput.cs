namespace Fuju.Platform;

/// <summary>
/// What kind of text the focused element takes, for on-screen keyboards and input methods to adapt to.
/// </summary>
public enum TextInputPurpose : byte
{
    /// <summary>Free text.</summary>
    Text,

    /// <summary>Free text over several lines; <c>Enter</c> inserts a line break.</summary>
    MultilineText,

    /// <summary>A password: input methods, prediction and autocorrection are off.</summary>
    Password,

    /// <summary>A number.</summary>
    Number,

    /// <summary>A telephone number.</summary>
    Phone,

    /// <summary>An e-mail address.</summary>
    Email,

    /// <summary>A URL.</summary>
    Url,

    /// <summary>A search query.</summary>
    Search,
}

/// <summary>
/// One clause of an input method's composition, as the input method marks it: the parts it converts separately (the
/// words of a Japanese phrase), one of which is the target the candidate window applies to. Text boxes underline each
/// clause thinly and the target thickly, with a gap between clauses, as the system's own text views do.
/// </summary>
/// <remarks>
/// macOS reports them in the marked text's attributes (<c>NSMarkedClauseSegment</c>, <c>NSUnderlineStyle</c>: thick for
/// the selected clause); Windows in <c>GCS_COMPCLAUSE</c> and <c>GCS_COMPATTR</c> (<c>ATTR_TARGET_CONVERTED</c> and
/// <c>ATTR_TARGET_NOTCONVERTED</c> mark the target). Linux reports none yet (Wayland's <c>text-input-v3</c> has a preedit
/// cursor but no clauses; IBus and Fcitx have attributes the platform does not read), so a composition there is one
/// clause; the web's composition events carry none either.
/// </remarks>
public readonly struct CompositionClause
{
    /// <summary>Creates a clause.</summary>
    /// <param name="start">Where it starts in the composition, in UTF-16 code units.</param>
    /// <param name="length">Its length.</param>
    /// <param name="isTarget">Whether it is the clause being converted, which the candidate window applies to.</param>
    public CompositionClause(int start, int length, bool isTarget)
    {
        Start = start;
        Length = length;
        IsTarget = isTarget;
    }

    /// <summary>Where the clause starts in the composition, in UTF-16 code units.</summary>
    public int Start { get; }

    /// <summary>The clause's length.</summary>
    public int Length { get; }

    /// <summary>Whether it is the input method's target clause.</summary>
    public bool IsTarget { get; }
}

/// <summary>
/// What the core tells a window about text input: whether the focused element takes text and, if so,
/// where its caret is, so that the platform can enable its input method, show an on-screen keyboard and
/// place an input method's candidate window next to the caret.
/// </summary>
public readonly struct TextInputState : IEquatable<TextInputState>
{
    /// <summary>Creates a text input state.</summary>
    /// <param name="IsActive">Whether the focused element takes text.</param>
    /// <param name="CaretBounds">The caret (or the selection's first line), in logical window coordinates.</param>
    /// <param name="Purpose">What kind of text it takes.</param>
    public TextInputState(bool IsActive, Rect CaretBounds, TextInputPurpose Purpose)
    {
        this.IsActive = IsActive;
        this.CaretBounds = CaretBounds;
        this.Purpose = Purpose;
    }

    /// <summary>The state while nothing takes text.</summary>
    public static TextInputState Inactive => default;

    /// <summary>
    /// Whether the focused element takes text. While it does not, the platform keeps its input method
    /// out of the way: key presses are reported through <see cref="IWindowEvents.OnKey"/> only, and no
    /// text or composition is reported.
    /// </summary>
    public bool IsActive { get; init; }

    /// <summary>
    /// The caret, or the first line of the selection, in logical pixels relative to the top-left of the
    /// window's content. Candidate windows are placed next to it.
    /// </summary>
    public Rect CaretBounds { get; init; }

    /// <summary>What kind of text the element takes.</summary>
    public TextInputPurpose Purpose { get; init; }

    /// <inheritdoc/>
    public bool Equals(TextInputState other) => IsActive == other.IsActive && CaretBounds.Equals(other.CaretBounds) && Purpose == other.Purpose;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextInputState other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(IsActive, CaretBounds, (int)Purpose);

    /// <summary>Whether two states are equal.</summary>
    public static bool operator ==(TextInputState left, TextInputState right) => left.Equals(right);

    /// <summary>Whether two states differ.</summary>
    public static bool operator !=(TextInputState left, TextInputState right) => !left.Equals(right);
}
