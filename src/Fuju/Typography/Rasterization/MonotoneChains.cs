namespace Fuju.Typography.Rasterization;

/// <summary>
/// Splits each contour into y-monotone chains of lines and records, for every line that ends a chain, the
/// line that starts the next one. The rasteriser uses them to find the cells that need the exact pass.
/// </summary>
/// <remarks>
/// <para>
/// A chain runs from one turn of the outline between going down and going up to the next; horizontal
/// lines belong to the chain before them. A chain is a function x(y) and cannot cross itself: every
/// crossing of it from one side to the other changes the winding number by the same amount, so a cell that
/// only one chain passes through holds at most two winding numbers that differ by one, where accumulated
/// area is exact.
/// </para>
/// <para>
/// Two straight lines of different chains may also share a cell on their own, if they do not cross inside
/// it (lines that meet at a turn share only that vertex) and the region between them is on the same side
/// of each, taking their directions into account: then the winding number between them differs by the
/// same amount from both sides, and the cell holds two winding numbers. That is decided locally with two
/// cross products, and covers the turns at the top and bottom of every curve and both sides of thin stems,
/// which would otherwise send nearly every small glyph through the exact pass. Any other mixture of lines
/// from two chains takes the exact pass: overlapping contours, or two lines that each cross a cell without
/// touching but leave three winding numbers in it.
/// </para>
/// <para>
/// Each contour is numbered from a turn, so that its last and first chains are different runs.
/// </para>
/// </remarks>
internal sealed class MonotoneChains
{
    private int[] _chain = [];      // per line (the line ending at a point): its chain, from 1
    private int[] _lineStart = [];  // per line: the point it starts from

    /// <summary>The chains of the lines of <paramref name="points"/>, for <see cref="CoverageAccumulator.AddLine"/>.</summary>
    public LineChains Lines(ReadOnlySpan<float> points) => new(points, _chain, _lineStart);

    /// <summary>Numbers the chains of every contour.</summary>
    /// <param name="points">x, y pairs.</param>
    /// <param name="contourStarts">The first point of each contour.</param>
    /// <param name="pointCount">The number of points.</param>
    public void Build(ReadOnlySpan<float> points, ReadOnlySpan<int> contourStarts, int pointCount)
    {
        if (_chain.Length < pointCount)
        {
            int size = Math.Max(pointCount, _chain.Length * 2);
            _chain = new int[size];
            _lineStart = new int[size];
        }

        int chains = 0;
        for (int c = 0; c < contourStarts.Length; c++)
        {
            int start = contourStarts[c];
            int n = (c + 1 < contourStarts.Length ? contourStarts[c + 1] : pointCount) - start;
            if (n < 2)
            {
                continue;
            }

            // Start at a turn: the first line whose direction differs from the last direction before it.
            int previous = 0;
            for (int j = n - 1; j >= 0 && previous == 0; j--)
            {
                previous = Direction(points, start, n, j);
            }

            int rotation = 0;
            for (int j = 0; j < n; j++)
            {
                int d = Direction(points, start, n, j);
                if (d != 0 && d != previous)
                {
                    rotation = j;
                    break;
                }

                previous = d != 0 ? d : previous;
            }

            int current = 0;
            for (int k = 0, j = rotation; k < n; k++, j = j + 1 == n ? 0 : j + 1)
            {
                int line = start + j;
                int d = Direction(points, start, n, j);
                if (k == 0 || (d != 0 && d != current))
                {
                    chains++;
                    current = d != 0 ? d : current;
                }

                _chain[line] = chains;
                _lineStart[line] = start + (j == 0 ? n - 1 : j - 1);
            }
        }
    }

    /// <summary>The direction in y of the line ending at point <paramref name="j"/> of a contour: 1 down, -1 up, 0 horizontal.</summary>
    private static int Direction(ReadOnlySpan<float> points, int start, int n, int j)
    {
        float y = points[((start + j) * 2) + 1];
        float before = points[((start + (j == 0 ? n - 1 : j - 1)) * 2) + 1];
        return y > before ? 1 : y < before ? -1 : 0;
    }
}

/// <summary>
/// Per line, its chain and its ends (see <see cref="MonotoneChains"/>), with the codes
/// <see cref="CoverageAccumulator.AddLine"/> keeps per cell.
/// </summary>
/// <remarks>
/// A cell's code is 0 if no line passes through it; <c>last + 1</c> if a run of consecutive lines of one
/// contour, from a first line kept beside the code to <c>last</c>, does: a polyline that is connected in
/// the cell and does not cross itself, so it cuts the cell into two regions; <c>-(2 + chain)</c> if
/// several lines of one chain do; <see cref="TwoLines"/> if exactly two lines of different chains do and
/// they may share the cell; and -1 otherwise, when the cell takes the exact pass.
/// </remarks>
internal readonly ref struct LineChains
{
    /// <summary>The code for two lines of different chains that may share a cell.</summary>
    private const int TwoLines = int.MinValue;

    /// <summary>The longest run of lines of several chains kept as a run; longer ones take the exact pass.</summary>
    private const int MaxRun = 16;

    /// <summary>In a run description, the bits of its first line.</summary>
    private const int FirstMask = (1 << 28) - 1;

    /// <summary>In a run description: two consecutive lines of the run meet outside the cell.</summary>
    private const int Disconnected = 1 << 28;

    /// <summary>In a run description: the run's lines belong to more than one chain.</summary>
    private const int SeveralChains = 1 << 29;

    private readonly ReadOnlySpan<float> _points;
    private readonly ReadOnlySpan<int> _chain;
    private readonly ReadOnlySpan<int> _lineStart;

    public LineChains(ReadOnlySpan<float> points, ReadOnlySpan<int> chain, ReadOnlySpan<int> lineStart)
    {
        _points = points;
        _chain = chain;
        _lineStart = lineStart;
    }

    /// <summary>
    /// The code of the cell at (<paramref name="column"/>, <paramref name="row"/>) after <paramref name="line"/>
    /// passes through it, from its code before. <paramref name="run"/> describes the run of lines a
    /// positive code names: its first line, plus <see cref="Disconnected"/> if two consecutive lines of it
    /// meet outside the cell, plus <see cref="SeveralChains"/> if its lines belong to more than one chain.
    /// </summary>
    public int Add(int code, ref int run, int line, int column, int row)
    {
        if (code == 0)
        {
            run = line;
            return line + 1;
        }

        if (code == -1 || code == TwoLines)
        {
            return -1;
        }

        int chain = _chain[line];
        if (code > 0)
        {
            int last = code - 1;
            if (last == line)
            {
                return code;
            }

            int first = run & FirstMask;
            bool disconnected = (run & Disconnected) != 0, severalChains = (run & SeveralChains) != 0;
            if (_lineStart[line] == last)
            {
                // The next line of the contour. Lines of one chain need nothing more (a chain cannot cross
                // itself); with another chain, the run must be one connected polyline that does not cross itself.
                bool here = InCell(last, column, row);
                if (!severalChains && chain == _chain[last])
                {
                    run = first | (disconnected || !here ? Disconnected : 0);
                    return line + 1;
                }

                if (!disconnected && here && !CrossesRun(first, last, line))
                {
                    run = first | SeveralChains;
                    return line + 1;
                }

                return -1;
            }

            if (!severalChains && chain == _chain[last])
            {
                return -(2 + chain);
            }

            return first == last && MayShare(last, line, column, row) ? TwoLines : -1;
        }

        // Several lines of one chain: only more lines of that chain keep it.
        return code == -(2 + chain) ? code : -1;
    }

    /// <summary>Whether a line touches any line of a run but the run's last (which it continues), or the run is too long to check.</summary>
    private bool CrossesRun(int first, int last, int line)
    {
        int steps = 0;
        for (int m = last; m != first;)
        {
            m = _lineStart[m];
            if (++steps > MaxRun || Touch(m, line))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether two lines meet, counting touching and collinear overlap.</summary>
    private bool Touch(int a, int b)
    {
        double ax = X(_lineStart[a]), ay = Y(_lineStart[a]), bx = X(a), by = Y(a);
        double cx = X(_lineStart[b]), cy = Y(_lineStart[b]), dx = X(b), dy = Y(b);
        if (Math.Max(ax, bx) < Math.Min(cx, dx) || Math.Max(cx, dx) < Math.Min(ax, bx) ||
            Math.Max(ay, by) < Math.Min(cy, dy) || Math.Max(cy, dy) < Math.Min(ay, by))
        {
            return false;
        }

        double d1 = Cross(cx, cy, dx, dy, ax, ay), d2 = Cross(cx, cy, dx, dy, bx, by);
        double d3 = Cross(ax, ay, bx, by, cx, cy), d4 = Cross(ax, ay, bx, by, dx, dy);
        return !((d1 > 0 && d2 > 0) || (d1 < 0 && d2 < 0) || (d3 > 0 && d4 > 0) || (d3 < 0 && d4 < 0));
    }

    private static double Cross(double ox, double oy, double px, double py, double qx, double qy) =>
        ((px - ox) * (qy - oy)) - ((py - oy) * (qx - ox));

    private bool InCell(int point, int column, int row)
    {
        float x = X(point), y = Y(point);
        return x >= column && x <= column + 1 && y >= row && y <= row + 1;
    }

    /// <summary>
    /// Whether two lines of different chains, alone in a cell, leave only two winding numbers in it: they
    /// do not cross inside the cell (apart from a vertex they share), and the region between them is on
    /// the same side of each, relative to its direction.
    /// </summary>
    private bool MayShare(int a, int b, int column, int row)
    {
        float ax0 = X(_lineStart[a]), ay0 = Y(_lineStart[a]), ax1 = X(a), ay1 = Y(a);
        float bx0 = X(_lineStart[b]), by0 = Y(_lineStart[b]), bx1 = X(b), by1 = Y(b);
        float adx = ax1 - ax0, ady = ay1 - ay0, bdx = bx1 - bx0, bdy = by1 - by0;

        // Where the two lines (extended) cross: if inside the closed cell, it must be a shared vertex.
        double denominator = ((double)adx * bdy) - ((double)ady * bdx);
        if (denominator != 0)
        {
            double t = ((((double)bx0 - ax0) * bdy) - (((double)by0 - ay0) * bdx)) / denominator;
            double cx = ax0 + (t * adx), cy = ay0 + (t * ady);
            if (cx >= column && cx <= column + 1 && cy >= row && cy <= row + 1)
            {
                bool shared = (_lineStart[b] == a && t >= 1 - 1e-9) || (_lineStart[a] == b && t <= 1e-9);
                if (!shared)
                {
                    return false;
                }
            }
        }

        // A point of each inside the cell, and which side of the other line it is on.
        if (!Midpoint(ax0, ay0, ax1, ay1, column, row, out double amx, out double amy) ||
            !Midpoint(bx0, by0, bx1, by1, column, row, out double bmx, out double bmy))
        {
            return false;
        }

        double sideOfB = (adx * (bmy - ay0)) - (ady * (bmx - ax0));
        double sideOfA = (bdx * (amy - by0)) - (bdy * (amx - bx0));
        return sideOfB != 0 && sideOfA != 0 && (sideOfB > 0) == (sideOfA > 0);
    }

    /// <summary>The midpoint of the part of a line inside a cell; false if that part is a single point or empty.</summary>
    private static bool Midpoint(float x0, float y0, float x1, float y1, int column, int row, out double mx, out double my)
    {
        // Liang-Barsky clipping of the parameter range to the cell.
        double t0 = 0, t1 = 1, dx = x1 - x0, dy = y1 - y0;
        mx = my = 0;
        if (!Clip(-dx, x0 - column, ref t0, ref t1) || !Clip(dx, column + 1 - x0, ref t0, ref t1) ||
            !Clip(-dy, y0 - row, ref t0, ref t1) || !Clip(dy, row + 1 - y0, ref t0, ref t1) || t1 - t0 <= 1e-12)
        {
            return false;
        }

        double t = 0.5 * (t0 + t1);
        mx = x0 + (t * dx);
        my = y0 + (t * dy);
        return true;
    }

    private static bool Clip(double p, double q, ref double t0, ref double t1)
    {
        if (p == 0)
        {
            return q >= 0;
        }

        double r = q / p;
        if (p < 0)
        {
            if (r > t1)
            {
                return false;
            }

            t0 = Math.Max(t0, r);
        }
        else
        {
            if (r < t0)
            {
                return false;
            }

            t1 = Math.Min(t1, r);
        }

        return true;
    }

    private float X(int point) => _points[point * 2];

    private float Y(int point) => _points[(point * 2) + 1];
}
