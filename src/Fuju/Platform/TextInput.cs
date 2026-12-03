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
/// The text of the element that takes text, as an input method sees it: its length, the selection, the composition and
/// a version that changes with every edit. The characters themselves are read when the input method asks, through
/// <see cref="IWindowEvents.ReadText"/>; changes the input method makes come back through
/// <see cref="IWindowEvents.OnTextReplace"/> and <see cref="IWindowEvents.OnTextSelect"/>.
/// </summary>
/// <remarks>
/// <para>
/// Offsets are in UTF-16 code units from the start of the element's text, line breaks counting as one <c>\n</c>. A
/// composition in progress is part of the text, between <see cref="CompositionStart"/> and <see cref="CompositionEnd"/>,
/// as the systems' own text views keep their marked text.
/// </para>
/// <para>
/// This is what each system's input method asks of a text view: UIKit's <c>UITextInput</c> (<c>textInRange:</c>,
/// <c>selectedTextRange</c>, <c>replaceRange:withText:</c>), Android's <c>InputConnection</c>
/// (<c>getTextBeforeCursor</c>, <c>setComposingRegion</c>, <c>commitCorrection</c>, <c>InputMethodManager.updateSelection</c>),
/// AppKit's <c>NSTextInputClient</c> (<c>attributedSubstringForProposedRange:</c>, <c>selectedRange</c>,
/// <c>insertText:replacementRange:</c>), Windows' reconversion (<c>IMR_RECONVERTSTRING</c>) and text services, and
/// Wayland's <c>text-input-v3</c> (<c>set_surrounding_text</c>, <c>delete_surrounding_text</c>).
/// </para>
/// <para>
/// The default value is not available (<see cref="IsAvailable"/> is false): the element keeps its text to itself, as a
/// password box does, and the input method sees nothing but its own composition. A platform then turns off what would
/// act on text it cannot see (suggestions, autocorrection, automatic capitals).
/// </para>
/// </remarks>
public readonly struct TextInputContent : IEquatable<TextInputContent>
{
    /// <summary>Creates the content of an element that shows its text to input methods.</summary>
    /// <param name="length">The length of the text.</param>
    /// <param name="anchor">The selection's fixed end: where it started.</param>
    /// <param name="caret">The selection's moving end, where the caret is; equal to <paramref name="anchor"/> for a caret.</param>
    /// <param name="compositionStart">Where the composition starts, or -1 while there is none.</param>
    /// <param name="compositionLength">The composition's length; zero while there is none.</param>
    /// <param name="version">A number that changes whenever the text changes.</param>
    public TextInputContent(int length, int anchor, int caret, int compositionStart, int compositionLength, int version)
    {
        IsAvailable = true;
        Length = length;
        Anchor = anchor;
        Caret = caret;
        CompositionStart = compositionLength > 0 ? compositionStart : -1;
        CompositionLength = compositionLength > 0 ? compositionLength : 0;
        Version = version;
    }

    /// <summary>Whether the element shows its text to input methods.</summary>
    public bool IsAvailable { get; }

    /// <summary>The length of the text, in UTF-16 code units.</summary>
    public int Length { get; }

    /// <summary>The selection's fixed end.</summary>
    public int Anchor { get; }

    /// <summary>The selection's moving end, where the caret is.</summary>
    public int Caret { get; }

    /// <summary>The start of the selection: the lesser of <see cref="Anchor"/> and <see cref="Caret"/>.</summary>
    public int SelectionStart => Math.Min(Anchor, Caret);

    /// <summary>The end of the selection: the greater of <see cref="Anchor"/> and <see cref="Caret"/>.</summary>
    public int SelectionEnd => Math.Max(Anchor, Caret);

    /// <summary>Where the composition starts, or -1 while there is none.</summary>
    public int CompositionStart { get; }

    /// <summary>The composition's length; zero while there is none.</summary>
    public int CompositionLength { get; }

    /// <summary>Where the composition ends, or -1 while there is none.</summary>
    public int CompositionEnd => CompositionLength > 0 ? CompositionStart + CompositionLength : -1;

    /// <summary>
    /// A number that changes whenever the text changes, whoever changed it, so that a platform can tell an edit that
    /// leaves the length and the selection as they were (a word replaced by one as long) from no edit.
    /// </summary>
    public int Version { get; }

    /// <inheritdoc/>
    public bool Equals(TextInputContent other) =>
        IsAvailable == other.IsAvailable && Length == other.Length && Anchor == other.Anchor && Caret == other.Caret &&
        CompositionStart == other.CompositionStart && CompositionLength == other.CompositionLength && Version == other.Version;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextInputContent other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(IsAvailable, Length, Anchor, Caret, CompositionStart, CompositionLength, Version);

    /// <summary>Whether two contents are equal.</summary>
    public static bool operator ==(TextInputContent left, TextInputContent right) => left.Equals(right);

    /// <summary>Whether two contents differ.</summary>
    public static bool operator !=(TextInputContent left, TextInputContent right) => !left.Equals(right);
}

/// <summary>
/// What the core tells a window about text input: whether the focused element takes text and, if so,
/// where its caret is, so that the platform can enable its input method, show an on-screen keyboard and
/// place an input method's candidate window next to the caret, and what of its text the input method may see
/// (<see cref="Content"/>).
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

    /// <summary>
    /// The element's text as the input method sees it: its length, selection, composition and version. Not available
    /// (the default) for an element that keeps its text to itself, a password box among them.
    /// </summary>
    public TextInputContent Content { get; init; }

    /// <inheritdoc/>
    public bool Equals(TextInputState other) =>
        IsActive == other.IsActive && CaretBounds.Equals(other.CaretBounds) && Purpose == other.Purpose && Content == other.Content;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextInputState other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(IsActive, CaretBounds, (int)Purpose, Content);

    /// <summary>Whether two states are equal.</summary>
    public static bool operator ==(TextInputState left, TextInputState right) => left.Equals(right);

    /// <summary>Whether two states differ.</summary>
    public static bool operator !=(TextInputState left, TextInputState right) => !left.Equals(right);
}
