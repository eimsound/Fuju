namespace Fuju;

/// <summary>
/// Moving to an item by typing the start of its text: the characters typed so far and the search for the item they lead
/// to. A control that shows items keeps one and passes it each character typed.
/// </summary>
/// <remarks>
/// Lists, trees, combo boxes and menus search by these rules, which are those of WinUI's <c>ComboBox</c> (<c>ComboBox_Partial.cpp</c>: <c>HasSearchStringTimedOut</c>,
/// <c>AppendCharToSearchString</c>, <c>SearchItemSourceIndex</c>). Characters typed within a second of each other add up
/// to one text, a repeated character included, so typing <c>m</c> twice looks for "mm"; after a second the next one starts
/// again. A new search starts at the item after the current one, and one that goes on at the current item, which may still
/// match; both wrap round. An item matches if its text, without the white space before it, starts with what was typed, as
/// <see cref="Comparison"/> compares them. Nothing is found when no item matches, and what was typed is kept for the character after.
/// </remarks>
public sealed class TypeAhead
{
    /// <summary>How long typed characters add up to one text: 1 second.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1); // Source: ComboBox_Partial.cpp, ComboBox::HasSearchStringTimedOut (1 s).

    private string _typed = "";
    private long _typedAt;

    /// <summary>How an item's text is compared with what was typed; without regard to case by character code by default.</summary>
    public StringComparison Comparison { get; init; } = StringComparison.OrdinalIgnoreCase;

    /// <summary>What has been typed so far.</summary>
    public string Text => _typed;

    /// <summary>
    /// Whether a search goes on, so that a character now adds to it. A control for which <c>Space</c> does something else
    /// passes it here while this is <see langword="true"/>, for texts with spaces in them.
    /// </summary>
    /// <param name="now">The time now, on the clock given to <see cref="Find"/>.</param>
    public bool IsSearching(TimeSpan now) => _typed.Length > 0 && now.Ticks - _typedAt < Timeout.Ticks;

    /// <summary>Adds a typed character and finds the item it leads to.</summary>
    /// <param name="codePoint">The character, a Unicode code point.</param>
    /// <param name="now">The time now, on any clock that only goes forward, such as the window's.</param>
    /// <param name="count">The number of items.</param>
    /// <param name="current">The index of the current item, or -1 if there is none.</param>
    /// <param name="textAt">The text of the item at an index, or <see langword="null"/> for one that is passed over.</param>
    /// <param name="canChoose">
    /// Whether the item at an index can be chosen; one that cannot is passed over. It is asked only of items whose text
    /// matches, so it may cost more than <paramref name="textAt"/>.
    /// </param>
    /// <returns>The index of the item, or -1 if none matches.</returns>
    public int Find(int codePoint, TimeSpan now, int count, int current, Func<int, string?> textAt, Func<int, bool>? canChoose = null)
    {
        ArgumentNullException.ThrowIfNull(textAt);
        bool continuing = IsSearching(now);
        string typed = char.ConvertFromUtf32(codePoint);
        _typed = continuing ? _typed + typed : typed;
        _typedAt = now.Ticks;
        int start = Math.Max(0, continuing ? current : current + 1);
        for (int n = 0; n < count; n++)
        {
            int i = (int)(((long)start + n) % count);
            if (textAt(i) is { } text && text.AsSpan().TrimStart().StartsWith(_typed, Comparison) && (canChoose is null || canChoose(i)))
                return i;
        }

        return -1;
    }

    /// <summary>Forgets what was typed: the next character starts a new search.</summary>
    public void Reset() => _typed = "";
}
