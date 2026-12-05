namespace Fuju.Typography.Unicode;

/// <summary>
/// Extended grapheme cluster boundaries (UAX #29, section 3): what a user sees as one character, for caret movement
/// and deletion, and for any cut of text that is shown (initials, a title shortened with an ellipsis).
/// </summary>
/// <remarks>
/// <para>
/// Implements the extended grapheme cluster rules GB1 to GB999 of Unicode <see cref="UnicodeProperties.Version"/>
/// with no tailoring, verified against <c>GraphemeBreakTest.txt</c>. Positions are UTF-16 indexes; a position
/// between the two halves of a surrogate pair is never a boundary.
/// </para>
/// <para>
/// The base library's <see cref="System.Globalization.StringInfo"/> is not used: its data follows an older Unicode
/// version, which would disagree with the line breaking and bidi data in the same application.
/// </para>
/// <para>
/// All members are static and allocation-free. <see cref="Next"/> scans forward once; <see cref="Previous"/> and
/// <see cref="IsBoundary"/> look back over the context the rules need (a run of regional indicators, an emoji
/// or conjunct sequence), so their cost grows with the length of such a run.
/// </para>
/// </remarks>
public static class GraphemeClusters
{
    private const int PictographicFlag = 0x10;

    /// <summary>Whether a grapheme cluster boundary falls at <paramref name="index"/>.</summary>
    /// <param name="text">The text.</param>
    /// <param name="index">A position from 0 to <c>text.Length</c>.</param>
    public static bool IsBoundary(ReadOnlySpan<char> text, int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, text.Length);
        if (index == 0 || index == text.Length)
        {
            return true;   // GB1, GB2
        }

        if (CodePoints.IsInsidePair(text, index))
        {
            return false;
        }

        State state = StateBefore(text, index);
        return Breaks(ref state, GraphemeTable.Get((uint)CodePoints.DecodeAt(text, index, out _)));
    }

    /// <summary>The first boundary after <paramref name="index"/>, or <c>text.Length</c> if there is none.</summary>
    /// <param name="text">The text.</param>
    /// <param name="index">A position from 0 to <c>text.Length</c>; need not be a boundary.</param>
    public static int Next(ReadOnlySpan<char> text, int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, text.Length);
        if (index >= text.Length)
        {
            return text.Length;
        }

        if (CodePoints.IsInsidePair(text, index))
        {
            index--;
        }

        State state;
        int position = index;
        if (index == 0)
        {
            byte first = GraphemeTable.Get((uint)CodePoints.DecodeAt(text, 0, out int firstLength));
            state = default;
            Advance(ref state, first);
            position = firstLength;
        }
        else
        {
            state = StateBefore(text, index);
            byte value = GraphemeTable.Get((uint)CodePoints.DecodeAt(text, index, out int length));
            Breaks(ref state, value);
            position = index + length;
        }

        while (position < text.Length)
        {
            byte value = GraphemeTable.Get((uint)CodePoints.DecodeAt(text, position, out int length));
            if (Breaks(ref state, value))
            {
                return position;
            }

            position += length;
        }

        return text.Length;
    }

    /// <summary>
    /// Sets <paramref name="mark"/> in <paramref name="flags"/> at every position of <paramref name="text"/> that is not
    /// a grapheme cluster boundary, in one forward pass that takes the start of the text as a boundary: linear however
    /// long a run of regional indicators or pictographs is.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="flags">One entry per UTF-16 code unit of <paramref name="text"/>.</param>
    /// <param name="mark">The bits to set.</param>
    internal static void MarkInteriors(ReadOnlySpan<char> text, Span<byte> flags, byte mark)
    {
        if (text.IsEmpty)
        {
            return;
        }

        var state = default(State);
        int position = 0;
        while (position < text.Length)
        {
            byte value = GraphemeTable.Get((uint)CodePoints.DecodeAt(text, position, out int length));
            if (!Breaks(ref state, value))
            {
                flags[position] |= mark;
            }

            for (int k = 1; k < length; k++)
            {
                flags[position + k] |= mark;
            }

            position += length;
        }
    }

    /// <summary>The last boundary before <paramref name="index"/>, or 0 if there is none.</summary>
    /// <param name="text">The text.</param>
    /// <param name="index">A position from 0 to <c>text.Length</c>; need not be a boundary.</param>
    public static int Previous(ReadOnlySpan<char> text, int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, text.Length);
        if (index == 0)
        {
            return 0;
        }

        if (CodePoints.IsInsidePair(text, index))
        {
            index++;
        }

        int position = index;
        do
        {
            CodePoints.DecodeBefore(text, position, out int length);
            position -= length;
        }
        while (position > 0 && !IsBoundary(text, position));

        return position;
    }

    /// <summary>The context the rules need about the text before a position.</summary>
    private struct State
    {
        /// <summary>The Grapheme_Cluster_Break of the previous code point, or -1 at the start of text.</summary>
        public int Previous;

        /// <summary>The previous code points end a run of an odd number of regional indicators (GB12, GB13).</summary>
        public bool OddRegionalIndicators;

        /// <summary>0: none; 1: after ExtPict Extend*; 2: after ExtPict Extend* ZWJ (GB11).</summary>
        public int Emoji;

        /// <summary>After InCB=Linker InCB=Extend* (GB9c).</summary>
        public bool Linker;
    }

    /// <summary>Applies the rules to the boundary before a code point with table value <paramref name="next"/>, then moves the state past it.</summary>
    /// <returns>Whether there is a boundary before the code point.</returns>
    private static bool Breaks(ref State state, byte next)
    {
        bool breaks = Decide(in state, next);
        Advance(ref state, next);
        return breaks;
    }

    private static bool Decide(in State state, byte next)
    {
        var previous = (GraphemeClusterBreak)state.Previous;
        var current = (GraphemeClusterBreak)(next & 0x0F);
        if (state.Previous < 0)
        {
            return true;   // GB1
        }

        if (previous == GraphemeClusterBreak.CR && current == GraphemeClusterBreak.LF)
        {
            return false;   // GB3
        }

        if (previous is GraphemeClusterBreak.Control or GraphemeClusterBreak.CR or GraphemeClusterBreak.LF)
        {
            return true;   // GB4
        }

        if (current is GraphemeClusterBreak.Control or GraphemeClusterBreak.CR or GraphemeClusterBreak.LF)
        {
            return true;   // GB5
        }

        switch (previous)
        {
            case GraphemeClusterBreak.L when current is GraphemeClusterBreak.L or GraphemeClusterBreak.V or GraphemeClusterBreak.LV or GraphemeClusterBreak.LVT:
            case GraphemeClusterBreak.LV or GraphemeClusterBreak.V when current is GraphemeClusterBreak.V or GraphemeClusterBreak.T:
            case GraphemeClusterBreak.LVT or GraphemeClusterBreak.T when current is GraphemeClusterBreak.T:
                return false;   // GB6, GB7, GB8
        }

        if (current is GraphemeClusterBreak.Extend or GraphemeClusterBreak.ZWJ or GraphemeClusterBreak.SpacingMark)
        {
            return false;   // GB9, GB9a
        }

        if (previous == GraphemeClusterBreak.Prepend)
        {
            return false;   // GB9b
        }

        if (state.Linker && (IndicConjunctBreak)(next >> 5) == IndicConjunctBreak.Consonant)
        {
            return false;   // GB9c
        }

        if (state.Emoji == 2 && (next & PictographicFlag) != 0)
        {
            return false;   // GB11
        }

        if (state.OddRegionalIndicators && current == GraphemeClusterBreak.RegionalIndicator)
        {
            return false;   // GB12, GB13
        }

        return true;   // GB999
    }

    private static void Advance(ref State state, byte next)
    {
        var current = (GraphemeClusterBreak)(next & 0x0F);
        state.OddRegionalIndicators = current == GraphemeClusterBreak.RegionalIndicator && !state.OddRegionalIndicators;
        state.Emoji = (next & PictographicFlag) != 0 ? 1
            : current == GraphemeClusterBreak.Extend && state.Emoji == 1 ? 1
            : current == GraphemeClusterBreak.ZWJ && state.Emoji == 1 ? 2
            : 0;
        var conjunct = (IndicConjunctBreak)(next >> 5);
        state.Linker = conjunct == IndicConjunctBreak.Linker || (conjunct == IndicConjunctBreak.Extend && state.Linker);
        state.Previous = (int)current;
    }

    /// <summary>Reconstructs the state at a position from the text before it.</summary>
    private static State StateBefore(ReadOnlySpan<char> text, int index)
    {
        var state = new State { Previous = -1 };
        if (index == 0)
        {
            return state;
        }

        byte previous = GraphemeTable.Get((uint)CodePoints.DecodeBefore(text, index, out _));
        state.Previous = previous & 0x0F;

        // Regional indicators: the parity of the run that ends here.
        int position = index;
        bool odd = false;
        while (position > 0)
        {
            byte value = GraphemeTable.Get((uint)CodePoints.DecodeBefore(text, position, out int length));
            if ((GraphemeClusterBreak)(value & 0x0F) != GraphemeClusterBreak.RegionalIndicator)
            {
                break;
            }

            odd = !odd;
            position -= length;
        }

        state.OddRegionalIndicators = odd;

        // Emoji: ExtPict Extend* (ZWJ)? ending here.
        position = index;
        bool zwj = false;
        if ((GraphemeClusterBreak)(previous & 0x0F) == GraphemeClusterBreak.ZWJ)
        {
            zwj = true;
            CodePoints.DecodeBefore(text, position, out int length);
            position -= length;
        }

        while (position > 0)
        {
            byte value = GraphemeTable.Get((uint)CodePoints.DecodeBefore(text, position, out int length));
            if ((value & PictographicFlag) != 0)
            {
                state.Emoji = zwj ? 2 : 1;
                break;
            }

            if ((GraphemeClusterBreak)(value & 0x0F) != GraphemeClusterBreak.Extend)
            {
                break;
            }

            position -= length;
        }

        // Conjuncts: InCB=Linker InCB=Extend* ending here.
        position = index;
        while (position > 0)
        {
            byte value = GraphemeTable.Get((uint)CodePoints.DecodeBefore(text, position, out int length));
            var conjunct = (IndicConjunctBreak)(value >> 5);
            if (conjunct == IndicConjunctBreak.Linker)
            {
                state.Linker = true;
                break;
            }

            if (conjunct != IndicConjunctBreak.Extend)
            {
                break;
            }

            position -= length;
        }

        return state;
    }
}
