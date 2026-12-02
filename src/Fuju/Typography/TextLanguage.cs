namespace Fuju.Typography;

/// <summary>Checks and normalises the language tags that text carries (<see cref="ShapingRun.Language"/>).</summary>
internal static class TextLanguage
{
    /// <summary>
    /// Finds the language of text at a node (<see cref="Node.LanguageAt"/>); null until something states a language
    /// (<see cref="Use"/>), so that an application that never does carries none of the lookup.
    /// </summary>
    public static Func<Node, string?>? Resolver;

    /// <summary>Turns the lookup on: called by everything that states a language.</summary>
    public static void Use() => Resolver ??= static node => node.LanguageAt();

    /// <summary>
    /// The tag in the form text systems receive: <see langword="null"/> for none (null, empty or white space), with
    /// underscores turned into hyphens and the subtags in BCP 47's canonical case (<c>ZH_hant_tw</c> becomes
    /// <c>zh-Hant-TW</c>: the language in lower case, a four-letter script in title case, a two-letter region in upper
    /// case), so that tags compare ordinally.
    /// </summary>
    /// <exception cref="ArgumentException">The tag has characters other than ASCII letters, digits, hyphens and underscores, or is longer than 35.</exception>
    public static string? Normalize(string? tag)
    {
        Use();
        if (string.IsNullOrWhiteSpace(tag))
            return null;
        tag = tag.Trim();
        if (tag.Length > 35)
            throw new ArgumentException("A language tag is at most 35 characters long.", nameof(tag));
        Span<char> chars = stackalloc char[tag.Length];
        int subtag = 0, start = 0;
        for (int i = 0; i <= tag.Length; i++)
        {
            if (i < tag.Length && tag[i] != '_' && tag[i] != '-')
            {
                if (!char.IsAsciiLetterOrDigit(tag[i]))
                    throw new ArgumentException("A language tag (BCP 47, such as \"ja\" or \"zh-Hant\") has only ASCII letters, digits and hyphens.", nameof(tag));
                continue;
            }

            int length = i - start;
            for (int j = start; j < i; j++)
            {
                char c = tag[j];
                bool upper = subtag > 0 && (length == 2 || (length == 4 && j == start));
                chars[j] = upper ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c);
            }

            if (i < tag.Length)
                chars[i] = '-';
            subtag++;
            start = i + 1;
        }

        string result = new(chars);
        return string.Equals(result, tag, StringComparison.Ordinal) ? tag : result;
    }

    /// <summary>Whether two normalised tags are the same; they are canonical, so ordinally.</summary>
    public static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.Ordinal);
}
