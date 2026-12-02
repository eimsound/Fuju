using System.Runtime.CompilerServices;

namespace Fuju.Typography.Unicode;

/// <summary>UTF-16 decoding for the text algorithms.</summary>
/// <remarks>
/// An unpaired surrogate decodes to its own value (U+D800..U+DFFF) and takes one code unit, so every algorithm
/// gives it the properties the Unicode Character Database lists for surrogate code points instead of failing.
/// </remarks>
internal static class CodePoints
{
    /// <summary>Decodes the code point that starts at <paramref name="index"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int DecodeAt(ReadOnlySpan<char> text, int index, out int length)
    {
        char c = text[index];
        if (char.IsHighSurrogate(c) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
        {
            length = 2;
            return char.ConvertToUtf32(c, text[index + 1]);
        }

        length = 1;
        return c;
    }

    /// <summary>Decodes the code point that ends just before <paramref name="end"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int DecodeBefore(ReadOnlySpan<char> text, int end, out int length)
    {
        char c = text[end - 1];
        if (char.IsLowSurrogate(c) && end >= 2 && char.IsHighSurrogate(text[end - 2]))
        {
            length = 2;
            return char.ConvertToUtf32(text[end - 2], c);
        }

        length = 1;
        return c;
    }

    /// <summary>Whether <paramref name="index"/> falls between the two code units of a surrogate pair.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsInsidePair(ReadOnlySpan<char> text, int index) =>
        index > 0 && index < text.Length && char.IsLowSurrogate(text[index]) && char.IsHighSurrogate(text[index - 1]);
}
