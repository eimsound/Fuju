namespace Fuju.Typography;

/// <summary>
/// A paragraph's own formatting in a <see cref="TextLayout"/>, over the layout's: alignment, indents, the space above
/// and below it, line height and direction (<see cref="TextSource.ParagraphOptions"/>). The default leaves everything
/// to the layout, so that a rich text editor's paragraphs can be centred, indented as list items and spaced apart in one
/// layout.
/// </summary>
/// <remarks>
/// <para>
/// The start and end are the sides of the layout's direction (<see cref="TextLayoutOptions.IsRightToLeft"/>), as
/// <see cref="TextLayout.Alignment"/>'s are; a paragraph given a <see cref="Direction"/> of its own (other than
/// <see cref="TextDirection.Inherit"/>) takes its sides from its resolved direction instead, so that a right-to-left
/// paragraph in a left-to-right document is indented and aligned from the right.
/// </para>
/// <para>
/// The indents narrow the width lines are broken to (<see cref="TextLayoutOptions.MaxWidth"/>) and
/// <see cref="TextLayout.AlignWidth"/>, the first line by <see cref="FirstLineIndent"/> as well, and move the lines
/// (<see cref="TextLayout.LineLeft"/>). The spacing is part of the paragraph: <see cref="TextLayout.ParagraphTop"/> is
/// the top of the space above it, its lines start below that space, and its height
/// (<see cref="ParagraphLayout.Height"/>) takes in the space below; the spaces of two paragraphs add up and do not
/// collapse. A change of a paragraph's options is a change of the paragraph (<see cref="TextLayout.InvalidateParagraph"/>).
/// </para>
/// </remarks>
public readonly struct ParagraphOptions : IEquatable<ParagraphOptions>
{
    // The alignment and the direction plus one; zero for the layout's.
    private readonly byte _alignment;
    private readonly byte _direction;
    private readonly float _startIndent;
    private readonly float _endIndent;
    private readonly float _firstLineIndent;
    private readonly float _spaceBefore;
    private readonly float _spaceAfter;
    private readonly float _lineHeight;

    /// <summary>How the paragraph's lines are placed across the width, or null (the default) for <see cref="TextLayout.Alignment"/>.</summary>
    /// <remarks><see cref="TextAlignment.Justify"/> stretches the lines only after <see cref="TextLayout.UseJustification"/>.</remarks>
    public TextAlignment? Alignment
    {
        get => _alignment == 0 ? null : (TextAlignment)(_alignment - 1);
        init => _alignment = value is { } alignment ? (byte)((byte)alignment + 1) : (byte)0;
    }

    /// <summary>
    /// The paragraph's base direction, or null (the default) for the layout's (<see cref="TextLayoutOptions.Direction"/>).
    /// One given here also decides which side the indents and the alignment start from.
    /// </summary>
    public TextDirection? Direction
    {
        get => _direction == 0 ? null : (TextDirection)(_direction - 1);
        init => _direction = value is { } direction ? (byte)((byte)direction + 1) : (byte)0;
    }

    /// <summary>
    /// The space between the start edge and the paragraph's lines, in logical pixels: a list item's level, with its
    /// marker drawn in the space (a negative <see cref="FirstLineIndent"/> takes the first line back into it).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Not finite.</exception>
    public float StartIndent
    {
        get => _startIndent;
        init => _startIndent = Finite(value, nameof(StartIndent));
    }

    /// <summary>The space between the paragraph's lines and the end edge, in logical pixels.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Not finite.</exception>
    public float EndIndent
    {
        get => _endIndent;
        init => _endIndent = Finite(value, nameof(EndIndent));
    }

    /// <summary>
    /// How much further the first line is indented than <see cref="StartIndent"/>, in logical pixels; negative for a
    /// hanging indent, whose first line starts before the others.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Not finite.</exception>
    public float FirstLineIndent
    {
        get => _firstLineIndent;
        init => _firstLineIndent = Finite(value, nameof(FirstLineIndent));
    }

    /// <summary>The space above the paragraph's first line, in logical pixels.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Negative or not finite.</exception>
    public float SpaceBefore
    {
        get => _spaceBefore;
        init => _spaceBefore = NotNegative(value, nameof(SpaceBefore));
    }

    /// <summary>The space below the paragraph's last line, in logical pixels.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Negative or not finite.</exception>
    public float SpaceAfter
    {
        get => _spaceAfter;
        init => _spaceAfter = NotNegative(value, nameof(SpaceAfter));
    }

    /// <summary>
    /// The height of each of the paragraph's lines, in logical pixels, or zero (the default) for the layout's
    /// (<see cref="TextLayoutOptions.LineHeight"/>). A line holding a taller inline object still grows to fit it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Negative or not finite.</exception>
    public float LineHeight
    {
        get => _lineHeight;
        init => _lineHeight = NotNegative(value, nameof(LineHeight));
    }

    /// <summary>Whether the options leave everything to the layout.</summary>
    internal bool IsDefault => Equals(default);

    /// <inheritdoc/>
    public bool Equals(ParagraphOptions other) =>
        _alignment == other._alignment && _direction == other._direction && _startIndent.Equals(other._startIndent) &&
        _endIndent.Equals(other._endIndent) && _firstLineIndent.Equals(other._firstLineIndent) && _spaceBefore.Equals(other._spaceBefore) &&
        _spaceAfter.Equals(other._spaceAfter) && _lineHeight.Equals(other._lineHeight);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ParagraphOptions other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        HashCode.Combine(_alignment, _direction, _startIndent, _endIndent, _firstLineIndent, _spaceBefore, _spaceAfter, _lineHeight);

    /// <summary>Whether two sets of options format a paragraph alike.</summary>
    public static bool operator ==(ParagraphOptions left, ParagraphOptions right) => left.Equals(right);

    /// <summary>Whether two sets of options format a paragraph differently.</summary>
    public static bool operator !=(ParagraphOptions left, ParagraphOptions right) => !left.Equals(right);

    private static float Finite(float value, string name) =>
        float.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(name, value, "A length is finite.");

    private static float NotNegative(float value, string name) =>
        float.IsFinite(value) && value >= 0 ? value : throw new ArgumentOutOfRangeException(name, value, "A length here is finite and not negative.");
}
