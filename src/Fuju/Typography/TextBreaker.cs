using Fuju.Typography.Unicode;

namespace Fuju.Typography;

/// <summary>
/// Where text may be broken: line break opportunities, grapheme clusters and words. Layout reaches it only through
/// this abstract type; the Unicode implementation is created only by what needs it (wrapping, selection, editing),
/// so an application that shows only unwrapped text does not carry the line breaking and grapheme tables (unless a
/// feature that cuts text for display uses <see cref="GraphemeClusters"/> directly).
/// </summary>
internal abstract class TextBreaker
{
    /// <summary>
    /// Writes one value per code unit: entry <c>i</c> is a <see cref="LineBreakOpportunity"/> for the position between
    /// code units <c>i</c> and <c>i + 1</c>.
    /// </summary>
    public abstract void GetLineBreaks(ReadOnlySpan<char> text, Span<byte> opportunities);

    /// <summary>The first grapheme cluster boundary after <paramref name="index"/>, or <c>text.Length</c>.</summary>
    public abstract int NextGrapheme(ReadOnlySpan<char> text, int index);

    /// <summary>The last grapheme cluster boundary before <paramref name="index"/>, or 0.</summary>
    public abstract int PreviousGrapheme(ReadOnlySpan<char> text, int index);

    /// <summary>Whether a grapheme cluster boundary falls at <paramref name="index"/>.</summary>
    public abstract bool IsGraphemeBoundary(ReadOnlySpan<char> text, int index);

    /// <summary>
    /// Sets <paramref name="mark"/> in <paramref name="flags"/> (one entry per code unit) at every position that is not a
    /// grapheme cluster boundary, taking the start of the text as one; in time linear in the text.
    /// </summary>
    public abstract void MarkGraphemeInteriors(ReadOnlySpan<char> text, Span<byte> flags, byte mark);
}

/// <summary>The Unicode rules: UAX #14 line breaking and UAX #29 extended grapheme clusters.</summary>
internal sealed class UnicodeTextBreaker : TextBreaker
{
    private static UnicodeTextBreaker? s_instance;

    private UnicodeTextBreaker()
    {
    }

    /// <summary>The shared instance.</summary>
    public static UnicodeTextBreaker Instance => s_instance ??= new UnicodeTextBreaker();

    /// <inheritdoc/>
    public override void GetLineBreaks(ReadOnlySpan<char> text, Span<byte> opportunities) => LineBreaker.GetOpportunities(text, opportunities);

    /// <inheritdoc/>
    public override int NextGrapheme(ReadOnlySpan<char> text, int index) => GraphemeClusters.Next(text, index);

    /// <inheritdoc/>
    public override int PreviousGrapheme(ReadOnlySpan<char> text, int index) => GraphemeClusters.Previous(text, index);

    /// <inheritdoc/>
    public override bool IsGraphemeBoundary(ReadOnlySpan<char> text, int index) => GraphemeClusters.IsBoundary(text, index);

    /// <inheritdoc/>
    public override void MarkGraphemeInteriors(ReadOnlySpan<char> text, Span<byte> flags, byte mark) => GraphemeClusters.MarkInteriors(text, flags, mark);
}
