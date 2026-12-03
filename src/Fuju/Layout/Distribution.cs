namespace Fuju;

/// <summary>
/// Shares space between items in proportion to their weights while honouring each item's minimum
/// and maximum: the rule behind growing children of rows and columns and behind star tracks of grids.
/// </summary>
internal static class Distribution
{
    /// <summary>
    /// Divides <paramref name="free"/> between the items in proportion to their weights, then
    /// repeatedly fixes the items whose share breaks a limit at that limit and divides what is left
    /// between the others. When the shares that are too small outweigh those that are too large, the
    /// too-small ones are fixed at their minimums first; otherwise the too-large ones at their maximums.
    /// </summary>
    /// <param name="weights">Each item's weight; positive.</param>
    /// <param name="mins">Each item's minimum.</param>
    /// <param name="maxs">Each item's maximum; at least its minimum.</param>
    /// <param name="free">The space to share; finite and not negative.</param>
    /// <param name="result">Receives each item's share.</param>
    /// <param name="frozen">Scratch, as long as the others.</param>
    /// <param name="grid">The device pixel grid every share is put on.</param>
    /// <remarks>
    /// The shares sum to <paramref name="free"/> unless the limits make that impossible, in which case
    /// every item ends at the limit that blocked it. The space and the limits are rounded to the grid first, and the
    /// shares last, each ending where the running total of the exact shares, rounded, ends: they still add up to the
    /// space, and a share held at a limit stays at it.
    /// </remarks>
    public static void Share(
        ReadOnlySpan<float> weights, Span<float> mins, Span<float> maxs, float free, Span<float> result, Span<bool> frozen, PixelGrid grid)
    {
        int count = weights.Length;
        free = grid.Round(free);
        for (int i = 0; i < count; i++)
        {
            mins[i] = grid.Round(mins[i]);
            maxs[i] = grid.Round(maxs[i]);
        }

        Divide(weights, mins, maxs, free, result, frozen);
        grid.SnapParts(result[..count]);
    }

    private static void Divide(
        ReadOnlySpan<float> weights, ReadOnlySpan<float> mins, ReadOnlySpan<float> maxs, float free, Span<float> result, Span<bool> frozen)
    {
        int count = weights.Length;
        frozen[..count].Clear();
        for (int iteration = 0; iteration <= count; iteration++)
        {
            float remaining = free;
            float weight = 0;
            for (int i = 0; i < count; i++)
            {
                if (frozen[i])
                    remaining -= result[i];
                else
                    weight += weights[i];
            }

            if (weight <= 0)
                return;

            float violation = 0;
            for (int i = 0; i < count; i++)
            {
                if (frozen[i])
                    continue;
                float raw = MathF.Max(0, remaining) * weights[i] / weight;
                float clamped = MathF.Min(MathF.Max(raw, mins[i]), maxs[i]);
                violation += clamped - raw;
                result[i] = raw;
            }

            if (violation == 0)
                return;

            for (int i = 0; i < count; i++)
            {
                if (frozen[i])
                    continue;
                float raw = result[i];
                if (violation > 0 ? raw < mins[i] : raw > maxs[i])
                {
                    result[i] = violation > 0 ? mins[i] : maxs[i];
                    frozen[i] = true;
                }
            }
        }
    }
}
