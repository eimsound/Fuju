namespace Fuju.Accessibility;

/// <summary>What a <see cref="TextAnnotation"/> says about its range of text.</summary>
public enum TextAnnotationKind : byte
{
    /// <summary>A word the spelling checker does not know.</summary>
    SpellingError,

    /// <summary>A grammar error.</summary>
    GrammarError,

    /// <summary>A match of the search in progress (a find bar's).</summary>
    SearchMatch,

    /// <summary>A change that is proposed and not yet made (a completion shown in place, a reviewer's suggestion).</summary>
    Suggestion,

    /// <summary>A problem that stops the text from being valid: a compiler's or a validator's error.</summary>
    Error,

    /// <summary>A problem that does not: a warning.</summary>
    Warning,

    /// <summary>A remark about the text: a hint, a message.</summary>
    Information,
}

/// <summary>
/// Something said about a range of the text a node exposes through <see cref="SemanticText"/>: a spelling or grammar
/// error, a search match, a suggestion, or a diagnostic with its message. An editor gives the annotations of each
/// exposed paragraph (<see cref="SemanticText.GetAnnotations"/>).
/// </summary>
public readonly struct TextAnnotation : IEquatable<TextAnnotation>
{
    /// <summary>Creates an annotation.</summary>
    /// <param name="start">The index of the range's first character in the whole text.</param>
    /// <param name="end">The index after its last; a range may cross lines and paragraphs.</param>
    /// <param name="kind">What it says about the range.</param>
    /// <param name="note">What is said in words (a diagnostic's message, a suggested replacement), or <see langword="null"/>.</param>
    public TextAnnotation(int start, int end, TextAnnotationKind kind, string? note = null)
    {
        Start = start;
        End = end;
        Kind = kind;
        Note = note;
    }

    /// <summary>The index of the range's first character in the whole text.</summary>
    public int Start { get; }

    /// <summary>The index after the range's last character.</summary>
    public int End { get; }

    /// <summary>What the annotation says about the range.</summary>
    public TextAnnotationKind Kind { get; }

    /// <summary>What is said in words (a diagnostic's message, a suggested replacement), or <see langword="null"/>.</summary>
    public string? Note { get; }

    /// <inheritdoc/>
    public bool Equals(TextAnnotation other) =>
        Start == other.Start && End == other.End && Kind == other.Kind && string.Equals(Note, other.Note, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextAnnotation other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Start, End, (int)Kind, Note);

    /// <summary>Whether two annotations are the same.</summary>
    public static bool operator ==(TextAnnotation left, TextAnnotation right) => left.Equals(right);

    /// <summary>Whether two annotations differ.</summary>
    public static bool operator !=(TextAnnotation left, TextAnnotation right) => !left.Equals(right);
}
