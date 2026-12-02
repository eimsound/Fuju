namespace Fuju.Typography.Rasterization;

/// <summary>
/// The exact non-zero coverage of one pixel from the line pieces of its row, for the pixels where
/// accumulated area may be wrong: those where the lines passing through may leave more than two winding
/// numbers (see <see cref="MonotoneChains"/>).
/// </summary>
/// <remarks>
/// Inside a pixel the covered width at height y is piecewise linear in y: it can only bend where a piece
/// starts or ends, where a piece crosses the pixel's left or right side (changing the winding number at
/// the left side, or the clipping), or where two pieces inside the pixel cross. Between consecutive such
/// heights the midpoint rule is exact, so the coverage is the sum over those intervals of the covered
/// width at the midpoint, found by walking the crossings there from the winding number at the left side.
/// Pieces wholly to the left only add to that winding number, which changes only where an edge reaches
/// the left side; pieces wholly to the right do not matter. Horizontal edges have no piece of area but
/// are breakpoints, since the winding number changes across them.
/// </remarks>
internal static class ExactCellCoverage
{
    /// <summary>The covered fraction, 0 to 1, of the cell from <paramref name="cell"/> to <c>cell + 1</c>.</summary>
    /// <param name="segments">Every line piece of the cell's row.</param>
    /// <param name="cell">The cell's column.</param>
    /// <param name="scratch">Scratch space, grown by the caller for <paramref name="segments"/>' length.</param>
    /// <param name="evenOdd">Whether a point is inside where its winding number is odd, instead of non-zero.</param>
    internal static double Coverage(ReadOnlySpan<RowSegment> segments, int cell, Scratch scratch, bool evenOdd = false)
    {
        double left = cell, right = cell + 1;
        Span<double> heights = scratch.Heights;
        Span<int> inside = scratch.Inside;
        Span<int> leftPartial = scratch.LeftPartial;
        int baseWinding = 0, count = 0, h = 0, partial = 0;
        heights[h++] = 0;
        heights[h++] = 1;
        for (int i = 0; i < segments.Length; i++)
        {
            RowSegment s = segments[i];
            double minX = s.MinX, maxX = s.MaxX;
            if (minX >= right)
            {
                continue;
            }

            if (s.Direction == 0)
            {
                // A horizontal edge: no height, but the winding number changes across it.
                if (maxX > left)
                {
                    heights[h++] = s.YTop;
                }

                continue;
            }

            if (maxX <= left)
            {
                // Wholly to the left: it adds to the winding number at the left side while it spans the
                // height there. Its ends are no breakpoints: that winding number only changes where an
                // edge reaches the left side, and every such edge is one of the others.
                if (s.YTop <= 0 && s.YBottom >= 1)
                {
                    baseWinding += s.Direction;
                }
                else
                {
                    leftPartial[partial++] = i;
                }

                continue;
            }

            inside[count++] = i;
            if (s.YTop > 0)
            {
                heights[h++] = s.YTop;
            }

            if (s.YBottom < 1)
            {
                heights[h++] = s.YBottom;
            }

            if (minX < left)
            {
                heights[h++] = HeightAtX(s, left);
            }

            if (maxX > right)
            {
                heights[h++] = HeightAtX(s, right);
            }

            for (int j = 0; j < count - 1; j++)
            {
                if (TryIntersect(s, segments[inside[j]], out double y))
                {
                    heights[h++] = y;
                }
            }
        }

        Span<double> sorted = heights[..h];
        SortHeights(sorted);
        ReadOnlySpan<int> pieces = inside[..count];
        ReadOnlySpan<int> leftPieces = leftPartial[..partial];
        double covered = 0;
        for (int k = 1; k < sorted.Length; k++)
        {
            double y0 = sorted[k - 1], y1 = sorted[k];
            if (y1 - y0 <= 1e-12)
            {
                continue;
            }

            double mid = 0.5 * (y0 + y1);
            int winding = baseWinding;
            foreach (int index in leftPieces)
            {
                RowSegment s = segments[index];
                if (mid >= s.YTop && mid < s.YBottom)
                {
                    winding += s.Direction;
                }
            }

            covered += WidthAt(segments, pieces, winding, left, right, mid, scratch.Crossings, scratch.Directions, evenOdd ? 1 : -1) * (y1 - y0);
        }

        return Math.Clamp(covered, 0, 1);
    }

    // insideMask: -1 for the non-zero rule (inside where any bit of the winding number is set), 1 for even-odd (where the lowest is).
    private static double WidthAt(ReadOnlySpan<RowSegment> segments, ReadOnlySpan<int> pieces, int winding, double left, double right, double y, Span<double> crossings, Span<int> directions, int insideMask)
    {
        int n = 0;
        foreach (int index in pieces)
        {
            RowSegment s = segments[index];
            if (y < s.YTop || y >= s.YBottom)
            {
                continue;
            }

            double x = s.XAt(y);
            if (x < left)
            {
                winding += s.Direction;
            }
            else if (x < right)
            {
                // Insertion sort: a pixel holds few crossings.
                int at = n++;
                while (at > 0 && crossings[at - 1] > x)
                {
                    crossings[at] = crossings[at - 1];
                    directions[at] = directions[at - 1];
                    at--;
                }

                crossings[at] = x;
                directions[at] = s.Direction;
            }
        }

        double width = 0, from = left;
        for (int i = 0; i < n; i++)
        {
            if ((winding & insideMask) != 0)
            {
                width += crossings[i] - from;
            }

            winding += directions[i];
            from = crossings[i];
        }

        if ((winding & insideMask) != 0)
        {
            width += right - from;
        }

        return width;
    }

    /// <summary>Insertion sort: a generic sort would add its own instantiation to the binary for one short list.</summary>
    private static void SortHeights(Span<double> values)
    {
        for (int i = 1; i < values.Length; i++)
        {
            double v = values[i];
            int at = i;
            while (at > 0 && values[at - 1] > v)
            {
                values[at] = values[at - 1];
                at--;
            }

            values[at] = v;
        }
    }

    private static double HeightAtX(RowSegment s, double x) => s.YTop + ((x - s.XTop) / s.Slope);

    private static bool TryIntersect(RowSegment a, RowSegment b, out double y)
    {
        // On each, x = XTop + Slope (y - YTop); solve for y and check that it lies on both spans.
        y = 0;
        if (a.Slope == b.Slope)
        {
            return false;
        }

        y = ((b.XTop - (b.Slope * b.YTop)) - (a.XTop - (a.Slope * a.YTop))) / (a.Slope - b.Slope);
        return y > Math.Max(a.YTop, b.YTop) && y < Math.Min(a.YBottom, b.YBottom);
    }

    /// <summary>Scratch space for <see cref="Coverage"/>, reused across cells and glyphs.</summary>
    internal sealed class Scratch
    {
        public double[] Heights { get; private set; } = [];

        public int[] Inside { get; private set; } = [];

        public int[] LeftPartial { get; private set; } = [];

        public double[] Crossings { get; private set; } = [];

        public int[] Directions { get; private set; } = [];

        /// <summary>Grows the buffers for a row of <paramref name="pieces"/> pieces.</summary>
        public void Ensure(int pieces)
        {
            // The row's top and bottom; per piece two ends and two side crossings; one per pair of pieces.
            int heights = 2 + (4 * pieces) + (pieces * (pieces - 1) / 2);
            if (Heights.Length < heights)
            {
                Heights = new double[Math.Max(heights, Heights.Length * 2)];
            }

            if (Inside.Length < pieces)
            {
                int size = Math.Max(pieces, Inside.Length * 2);
                Inside = new int[size];
                Crossings = new double[size];
                Directions = new int[size];
                LeftPartial = new int[size];
            }
        }
    }
}
