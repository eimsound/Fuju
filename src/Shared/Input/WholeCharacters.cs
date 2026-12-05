namespace Fuju.Input;

/// <summary>
/// A window of a text box's text read for an input method, kept from cutting a surrogate pair: input methods count
/// UTF-16 units, and half a pair is not a character.
/// </summary>
/// <remarks>Shared source: each platform that needs it compiles its own copy (src/Shared/Input).</remarks>
internal static class WholeCharacters
{
    /// <summary>
    /// The part of <paramref name="read"/>, read from <paramref name="start"/> of a text <paramref name="length"/>
    /// units long, that holds whole characters: a surrogate pair cut by either end of the read is left out.
    /// </summary>
    public static (int From, int To) Trim(ReadOnlySpan<char> read, int start, int length)
    {
        int from = 0, to = read.Length;
        if (start > 0 && to > 0 && char.IsLowSurrogate(read[0]))
            from = 1;
        if (start + to < length && to > from && char.IsHighSurrogate(read[to - 1]))
            to--;
        return (from, to);
    }
}
