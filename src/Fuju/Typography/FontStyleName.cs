namespace Fuju.Typography;

/// <summary>
/// Reads the weight, slant and width a face's style name gives (see <see cref="FontDescriptor.FromStyleName"/>).
/// </summary>
internal static class FontStyleName
{
    // Longest first within each list, so that "semibold" is not read as "bold" nor "semicondensed" as "condensed".
    private static readonly (string Word, int Weight)[] s_weights =
    [
        ("extrablack", 950), ("ultrablack", 950),
        ("extralight", 200), ("ultralight", 200), ("extrabold", 800), ("ultrabold", 800),
        ("semilight", 350), ("demilight", 350), ("semibold", 600), ("demibold", 600),
        ("hairline", 100), ("regular", 400), ("standard", 400),
        ("medium", 500), ("normal", 400), ("black", 900), ("heavy", 900), ("light", 300),
        ("thin", 100), ("book", 400), ("roman", 400), ("bold", 700), ("demi", 600),
    ];

    private static readonly (string Word, float Width)[] s_widths =
    [
        ("ultracondensed", 50), ("extracondensed", 62.5f), ("semicondensed", 87.5f),
        ("ultraexpanded", 200), ("extraexpanded", 150), ("semiexpanded", 112.5f),
        ("condensed", 75), ("compressed", 75), ("expanded", 125), ("extended", 125),
        ("narrow", 75), ("wide", 125),
    ];

    /// <summary>Reads a style name: 400, upright and 100 % for null, empty or words it does not know.</summary>
    public static void Parse(string? styleName, out int weight, out bool italic, out float width)
    {
        weight = 400;
        italic = false;
        width = 100;
        if (string.IsNullOrWhiteSpace(styleName))
            return;

        // The words run together, in lower case: "Bold Italic", "Bold-Italic" and "BoldItalic" read alike.
        Span<char> compact = styleName.Length <= 128 ? stackalloc char[styleName.Length] : new char[styleName.Length];
        int length = 0;
        foreach (char c in styleName)
        {
            if (char.IsLetter(c))
                compact[length++] = char.ToLowerInvariant(c);
        }

        ReadOnlySpan<char> words = compact[..length];
        italic = words.Contains("italic", StringComparison.Ordinal) || words.Contains("oblique", StringComparison.Ordinal);
        foreach ((string word, float value) in s_widths)
        {
            int at = words.IndexOf(word, StringComparison.Ordinal);
            if (at < 0)
                continue;
            width = value;
            // A width word is no weight word: "ExtraCondensed Light" is light, not extra anything.
            words = Remove(compact, ref length, at, word.Length);
            break;
        }

        foreach ((string word, int value) in s_weights)
        {
            if (words.Contains(word, StringComparison.Ordinal))
            {
                weight = value;
                break;
            }
        }
    }

    private static ReadOnlySpan<char> Remove(Span<char> text, ref int length, int at, int count)
    {
        text[(at + count)..length].CopyTo(text[at..]);
        length -= count;
        return text[..length];
    }
}
