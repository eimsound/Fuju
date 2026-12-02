using System.Runtime.Intrinsics;

namespace Fuju.Typography.Rasterization;

/// <summary>
/// Turns a glyph outline into an anti-aliased 8-bit coverage mask under the non-zero fill rule, with
/// exact area coverage and no hinting. Reusable: it keeps its scratch buffers between glyphs, so once
/// they have grown to the largest glyph, rasterising allocates only the returned mask.
/// </summary>
/// <remarks>
/// <para>
/// <b>Use.</b> Call <see cref="Begin"/> with the transform from outline coordinates to device pixels,
/// feed the outline with <see cref="MoveTo"/>, <see cref="LineTo"/>, <see cref="QuadTo"/>,
/// <see cref="CubicTo"/> and <see cref="Close"/> (or in bulk with <see cref="Append"/>), then call
/// <see cref="Finish"/>. A font back end can be the sink directly: the commands take outline coordinates
/// and the rasteriser applies the transform. Contours left open are closed; a line or curve with no
/// current contour starts one at the current point.
/// </para>
/// <para>
/// <b>Placement.</b> The result follows the <see cref="GlyphBitmap"/> convention: device space has its
/// origin at the glyph origin on the baseline, x to the right and y down, and the transform's
/// <see cref="OutlineTransform.OffsetX"/> carries the horizontal subpixel offset
/// (<see cref="OutlineTransform.ForFontUnits"/> puts it there). Pixel column <c>i</c> of the mask covers
/// device x from <c>Left + i</c> to <c>Left + i + 1</c>; row <c>j</c> covers y from <c>Top + j</c>. The
/// mask is tight: its first and last rows and columns each contain a nonzero value.
/// </para>
/// <para>
/// <b>Coverage.</b> Curves are flattened to lines that stay within <see cref="FlatteningTolerance"/>
/// device pixels of the curve. Each pixel's value is the area of the pixel inside the outline, as a
/// fraction of 255, rounded; it is linear in area, with no gamma, contrast or darkening applied (those
/// depend on the text colour and the target and belong to the caller).
/// </para>
/// <para>
/// <b>Method.</b> Coverage comes from signed-area accumulation (as in font-rs and FreeType's smooth
/// rasteriser), which is exact wherever the winding number inside a pixel takes only two values that
/// differ by one. That provably holds in a pixel that only one y-monotone chain of the outline passes
/// through, or one connected run of consecutive lines that does not cross itself, or two straight lines
/// in a suitable arrangement (see <see cref="MonotoneChains"/>). Other pixels, where overlapping or
/// self-intersecting contours (common in variable fonts) can mix winding numbers 0 and 2 and accumulated
/// area would be too dark, are computed exactly from their edges under the non-zero rule instead (see
/// <see cref="ResolvesOverlaps"/>). The result is exact area coverage of the flattened outline for any input.
/// </para>
/// <para>
/// <b>Limits and bad input.</b> A glyph whose mask would be wider or taller than <see cref="MaxDimension"/>
/// pixels, or with any coordinate that is not finite or lies more than a million pixels from the origin,
/// yields an empty mask, as does an outline with no area.
/// </para>
/// <para>Not thread-safe: use one instance per thread.</para>
/// </remarks>
public sealed partial class OutlineRasterizer : Fuju.Graphics.IOutlineSink
{
    /// <summary>The largest width or height of a mask, in pixels.</summary>
    public const int MaxDimension = 4096;

    /// <summary>How far, in device pixels, a flattened curve may deviate from the true curve.</summary>
    /// <remarks>
    /// The coverage error this causes in a pixel is at most the deviation times the length of curve inside
    /// the pixel, so 1/128 pixel keeps it within about one level of 255 while needing, for a 48-pixel
    /// glyph, a few lines per curve.
    /// </remarks>
    public const float FlatteningTolerance = 1f / 128;

    /// <summary>Endpoint y coordinates are rounded to multiples of 1/<c>YSnap</c> pixel (see <see cref="CoverageAccumulator"/>).</summary>
    internal const float YSnap = 1024;

    private const float CoordinateLimit = 1_000_000f;
    private const int MaxSegmentsPerCurve = 1024;

    private OutlineTransform _transform = new(1, 0, 0, 1, 0, 0);
    private float[] _points = new float[512];        // x, y pairs in device space
    private int _pointCount;
    private int[] _contourStarts = new int[32];
    private int _contourCount;
    private bool _contourOpen;
    private bool _invalid;
    private float _currentX, _currentY;              // device space
    private float _startX, _startY;                  // device space, the current contour's first point

    private int[] _cells = [];
    private int[] _owners = [];
    private int[] _runs = [];
    private byte[] _mask = [];
    private byte[] _mixedRows = [];
    private int[] _rowHeads = [];
    private RowSegment[] _segments = [];
    private int[] _segmentNext = [];
    private readonly ExactCellCoverage.Scratch _cellScratch = new();
    private readonly MonotoneChains _chains = new();
    private byte[]? _output;

    /// <summary>Creates a rasteriser with an identity transform (outline coordinates are device pixels, y down).</summary>
    public OutlineRasterizer()
    {
    }

    /// <summary>
    /// Whether pixels where accumulated area may be wrong get their exact coverage under the non-zero rule.
    /// On by default.
    /// </summary>
    /// <remarks>
    /// Turning it off uses accumulated area everywhere, as FreeType's rasteriser does: correct for glyphs
    /// whose contours neither overlap nor cross themselves, too dark where edges of overlapping parts meet.
    /// It saves finding those pixels and the exact pass, which together cost about as much again as the
    /// rest (more for small glyphs with many contours), so
    /// a text system may turn it off for fonts whose outlines are known to have no overlaps, such as static
    /// fonts built with overlaps removed.
    /// </remarks>
    public bool ResolvesOverlaps { get; set; } = true;

    /// <summary>
    /// Whether the outline is filled under the even-odd rule instead of the non-zero rule (for paths; glyphs are
    /// always non-zero). Accumulated area is folded instead of clamped, and the exact pass counts parity: both are
    /// exact under the same condition as for the non-zero rule, two winding numbers that differ by one in a pixel.
    /// </summary>
    internal bool EvenOdd { get; set; }

    /// <summary>Whether the coverage pass uses 128-bit vector instructions; on by default where the hardware has them. For tests.</summary>
    internal bool UseVectors { get; set; } = Vector128.IsHardwareAccelerated;

    /// <summary>Starts a new glyph, discarding any outline fed since the last <see cref="Finish"/>.</summary>
    /// <param name="transform">The map from the coordinates the commands will use to device pixels.</param>
    public void Begin(in OutlineTransform transform)
    {
        _transform = transform;
        Reset();
    }

    /// <summary>Starts a new contour at a point, closing the current one.</summary>
    public void MoveTo(float x, float y)
    {
        Map(x, y, out float dx, out float dy);
        StartContour(dx, dy);
    }

    /// <summary>Adds a straight line from the current point.</summary>
    public void LineTo(float x, float y)
    {
        EnsureContour();
        Map(x, y, out float dx, out float dy);
        AddPoint(dx, dy);
    }

    /// <summary>Adds a quadratic Bézier curve from the current point.</summary>
    /// <param name="cx">The control point's x.</param>
    /// <param name="cy">The control point's y.</param>
    /// <param name="x">The end point's x.</param>
    /// <param name="y">The end point's y.</param>
    public void QuadTo(float cx, float cy, float x, float y)
    {
        EnsureContour();
        float x0 = _currentX, y0 = _currentY;
        Map(cx, cy, out float x1, out float y1);
        Map(x, y, out float x2, out float y2);
        if (_invalid)
        {
            return;
        }

        // The second derivative is constant, 2(P0 - 2P1 + P2); a chord over a parameter step h deviates
        // from the curve by at most |B''| h^2 / 8.
        float ddx = x0 - (2 * x1) + x2, ddy = y0 - (2 * y1) + y2;
        int n = SegmentCount(MathF.Sqrt((ddx * ddx) + (ddy * ddy)) / (4 * FlatteningTolerance));
        float step = 1f / n;
        for (int i = 1; i < n; i++)
        {
            float t = i * step, mt = 1 - t;
            float a = mt * mt, b = 2 * mt * t, c = t * t;
            AddPoint((a * x0) + (b * x1) + (c * x2), (a * y0) + (b * y1) + (c * y2));
        }

        AddPoint(x2, y2);
    }

    /// <summary>Adds a cubic Bézier curve from the current point.</summary>
    /// <param name="c1x">The first control point's x.</param>
    /// <param name="c1y">The first control point's y.</param>
    /// <param name="c2x">The second control point's x.</param>
    /// <param name="c2y">The second control point's y.</param>
    /// <param name="x">The end point's x.</param>
    /// <param name="y">The end point's y.</param>
    public void CubicTo(float c1x, float c1y, float c2x, float c2y, float x, float y)
    {
        EnsureContour();
        float x0 = _currentX, y0 = _currentY;
        Map(c1x, c1y, out float x1, out float y1);
        Map(c2x, c2y, out float x2, out float y2);
        Map(x, y, out float x3, out float y3);
        if (_invalid)
        {
            return;
        }

        // The second derivative, 6((1 - t)(P0 - 2P1 + P2) + t(P1 - 2P2 + P3)), is largest at an end.
        float ax = x0 - (2 * x1) + x2, ay = y0 - (2 * y1) + y2;
        float bx = x1 - (2 * x2) + x3, by = y1 - (2 * y2) + y3;
        float m = 6 * MathF.Sqrt(Math.Max((ax * ax) + (ay * ay), (bx * bx) + (by * by)));
        int n = SegmentCount(m / (8 * FlatteningTolerance));
        float step = 1f / n;
        for (int i = 1; i < n; i++)
        {
            float t = i * step, mt = 1 - t;
            float a = mt * mt * mt, b = 3 * mt * mt * t, c = 3 * mt * t * t, d = t * t * t;
            AddPoint((a * x0) + (b * x1) + (c * x2) + (d * x3), (a * y0) + (b * y1) + (c * y2) + (d * y3));
        }

        AddPoint(x3, y3);
    }

    /// <summary>Closes the current contour; the current point returns to its first point.</summary>
    public void Close()
    {
        if (_contourOpen)
        {
            _contourOpen = false;
            _currentX = _startX;
            _currentY = _startY;
        }
    }

    /// <summary>Feeds a whole outline at once, for back ends that produce a command buffer.</summary>
    /// <remarks>
    /// The commands are bytes holding <see cref="OutlineVerb"/> values rather than a span of the enumeration:
    /// under Native AOT, an array of an enumeration type, or a span of one over native or stack memory, makes
    /// the compiler keep the base library's enumeration formatting, so a back end should keep its command buffer as
    /// bytes.
    /// </remarks>
    /// <param name="verbs">The commands, one <see cref="OutlineVerb"/> value per byte.</param>
    /// <param name="coordinates">The commands' coordinates in order, x before y: two for a move or line, four for a quadratic curve, six for a cubic one.</param>
    /// <exception cref="ArgumentException">There are fewer coordinates than the commands need, or a command is not a defined <see cref="OutlineVerb"/>.</exception>
    public void Append(ReadOnlySpan<byte> verbs, ReadOnlySpan<float> coordinates)
    {
        int c = 0;
        foreach (byte value in verbs)
        {
            var verb = (OutlineVerb)value;
            int needed = verb switch
            {
                OutlineVerb.MoveTo or OutlineVerb.LineTo => 2,
                OutlineVerb.QuadTo => 4,
                OutlineVerb.CubicTo => 6,
                OutlineVerb.Close => 0,
                _ => throw new ArgumentException("The outline contains an undefined command.", nameof(verbs)),
            };
            if (coordinates.Length - c < needed)
            {
                throw new ArgumentException("The outline has fewer coordinates than its commands need.", nameof(coordinates));
            }

            ReadOnlySpan<float> p = coordinates.Slice(c, needed);
            switch (verb)
            {
                case OutlineVerb.MoveTo: MoveTo(p[0], p[1]); break;
                case OutlineVerb.LineTo: LineTo(p[0], p[1]); break;
                case OutlineVerb.QuadTo: QuadTo(p[0], p[1], p[2], p[3]); break;
                case OutlineVerb.CubicTo: CubicTo(p[0], p[1], p[2], p[3], p[4], p[5]); break;
                default: Close(); break;
            }

            c += needed;
        }
    }

    /// <summary>Rasterises the outline fed since <see cref="Begin"/> and clears it, keeping the transform.</summary>
    /// <returns>The coverage mask; empty (zero by zero, no data) if the outline covers no pixel.</returns>
    public GlyphBitmap Finish() => FinishInto(null);

    /// <summary>
    /// As <see cref="Finish"/>, but writes the mask into <paramref name="buffer"/> when it is large enough, so that a
    /// caller that uses the mask at once and keeps nothing of it (the path cache copying it into a texture, a colour
    /// font compositor using it as a clip) allocates nothing once its buffer has grown.
    /// </summary>
    /// <param name="buffer">
    /// Where to write the mask, or null to allocate as <see cref="Finish"/> does. Used when it holds at least
    /// <c>Width * Height</c> bytes; otherwise a new array of exactly that size is returned in the result, which the
    /// caller may keep as its buffer for the next mask.
    /// </param>
    /// <returns>
    /// The coverage mask, rows of <c>Width</c> bytes from the start of <see cref="GlyphBitmap.Coverage"/>, which is then
    /// <paramref name="buffer"/> (and may be longer than <c>Width * Height</c>) or a new array; empty if the outline
    /// covers no pixel. The mask is valid until the buffer is used again.
    /// </returns>
    public GlyphBitmap FinishInto(byte[]? buffer)
    {
        _output = buffer;
        try
        {
            return Rasterize();
        }
        finally
        {
            _output = null;
            Reset();
        }
    }

    private GlyphBitmap Rasterize()
    {
        if (HasWindow && !_invalid)
        {
            ClipToWindow();
        }

        if (_invalid || _pointCount < 3)
        {
            return Empty();
        }

        Span<float> points = _points.AsSpan(0, _pointCount * 2);
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < points.Length; i += 2)
        {
            minX = Math.Min(minX, points[i]);
            maxX = Math.Max(maxX, points[i]);
            minY = Math.Min(minY, points[i + 1]);
            maxY = Math.Max(maxY, points[i + 1]);
        }

        if (_hasExtent)
        {
            minX = Math.Min(minX, _extentMinX);
            maxX = Math.Max(maxX, _extentMaxX);
            minY = Math.Min(minY, _extentMinY);
            maxY = Math.Max(maxY, _extentMaxY);
        }

        float left = MathF.Floor(minX), top = MathF.Floor(minY);
        float widthF = MathF.Ceiling(maxX) - left, heightF = MathF.Ceiling(maxY) - top;
        if (widthF <= 0 || heightF <= 0 || widthF > MaxDimension || heightF > MaxDimension)
        {
            return Empty();
        }

        int width = (int)widthF, height = (int)heightF;
        int stride = (width + 2 + 15) & ~15;
        int cellCount = stride * height;
        if (_cells.Length < cellCount)
        {
            int size = Math.Max(cellCount, _cells.Length * 2);
            _cells = new int[size];
            _owners = new int[size];
            _runs = new int[size];
            _mask = new byte[size];
        }

        if (_mixedRows.Length < height)
        {
            _mixedRows = new byte[Math.Max(height, _mixedRows.Length * 2)];
        }

        // Box coordinates; y snapped so that every row's deposits are exact integers.
        for (int i = 0; i < points.Length; i += 2)
        {
            points[i] -= left;
            points[i + 1] = MathF.Round((points[i + 1] - top) * YSnap) / YSnap;
        }

        Span<int> cells = _cells.AsSpan(0, cellCount);
        Span<int> owners = _owners.AsSpan(0, cellCount);
        Span<int> runs = _runs.AsSpan(0, cellCount);
        Span<byte> mixedRows = _mixedRows.AsSpan(0, height);

        // Lines are tagged with their y-monotone chains, which find the cells where accumulated area may
        // be wrong (see MonotoneChains).
        bool tracking = ResolvesOverlaps;
        if (tracking)
        {
            _chains.Build(points, _contourStarts.AsSpan(0, _contourCount), _pointCount);
        }

        LineChains lines = tracking ? _chains.Lines(points) : default;
        for (int c = 0; c < _contourCount; c++)
        {
            ContourRange(c, out int start, out int end);
            if (end - start < 2)
            {
                continue;
            }

            float px = points[(end - 1) * 2], py = points[((end - 1) * 2) + 1];
            for (int i = start; i < end; i++)
            {
                float x = points[i * 2], y = points[(i * 2) + 1];
                CoverageAccumulator.AddLine(cells, owners, runs, mixedRows, in lines, tracking ? i : -1, stride, width, height, px, py, x, y);
                px = x;
                py = y;
            }
        }

        Span<byte> mask = _mask.AsSpan(0, cellCount);
        CoverageAccumulator.Resolve(cells, mask, stride, height, UseVectors, EvenOdd);
        if (tracking)
        {
            if (mixedRows.IndexOf((byte)1) >= 0)
            {
                ResolveMixedCells(points, owners, mixedRows, mask, stride, width);
                mixedRows.Clear();
            }

            owners.Clear();
        }

        return Extract(mask, stride, width, height, (int)left, (int)top, _output, whole: _hasExtent);
    }

    /// <summary>
    /// Replaces the accumulated coverage of every cell marked -1 (see <see cref="LineChains"/>) with its
    /// exact non-zero coverage (see <see cref="ExactCellCoverage"/>).
    /// </summary>
    private void ResolveMixedCells(ReadOnlySpan<float> points, ReadOnlySpan<int> owners, ReadOnlySpan<byte> mixedRows, Span<byte> mask, int stride, int width)
    {
        int height = mixedRows.Length;
        if (_rowHeads.Length < height)
        {
            _rowHeads = new int[Math.Max(height, _rowHeads.Length * 2)];
        }

        // Bucket the line pieces of the mixed rows by row, as linked lists through _segmentNext.
        Span<int> heads = _rowHeads.AsSpan(0, height);
        heads.Fill(-1);
        int count = 0;
        for (int c = 0; c < _contourCount; c++)
        {
            ContourRange(c, out int start, out int end);
            if (end - start < 2)
            {
                continue;
            }

            float px = points[(end - 1) * 2], py = points[((end - 1) * 2) + 1];
            for (int i = start; i < end; i++)
            {
                float x = points[i * 2], y = points[(i * 2) + 1];
                int firstRow = (int)Math.Min(py, y), lastRow = Math.Min(height, (int)MathF.Ceiling(Math.Max(py, y)));
                for (int row = firstRow; row < lastRow; row++)
                {
                    if (mixedRows[row] != 0 && CoverageAccumulator.ClipToRow(row, width, px, py, x, y, out RowSegment piece))
                    {
                        if (count == _segments.Length)
                        {
                            Array.Resize(ref _segments, Math.Max(64, count * 2));
                            Array.Resize(ref _segmentNext, _segments.Length);
                        }

                        _segments[count] = piece;
                        _segmentNext[count] = heads[row];
                        heads[row] = count++;
                    }
                }

                px = x;
                py = y;
            }
        }

        for (int row = 0; row < height; row++)
        {
            if (mixedRows[row] == 0)
            {
                continue;
            }

            // Gather the row's pieces after the buckets, in the same array.
            int n = 0;
            for (int k = heads[row]; k >= 0; k = _segmentNext[k])
            {
                n++;
            }

            if (count + n > _segments.Length)
            {
                Array.Resize(ref _segments, Math.Max(count + n, _segments.Length * 2));
                Array.Resize(ref _segmentNext, _segments.Length);
            }

            int at = count;
            for (int k = heads[row]; k >= 0; k = _segmentNext[k])
            {
                _segments[at++] = _segments[k];
            }

            _cellScratch.Ensure(n);
            ReadOnlySpan<RowSegment> pieces = _segments.AsSpan(count, n);
            ReadOnlySpan<int> rowOwners = owners.Slice(row * stride, width);
            Span<byte> rowMask = mask.Slice(row * stride, width);
            for (int cell = rowOwners.IndexOf(-1); cell >= 0 && cell < width; cell++)
            {
                if (rowOwners[cell] == -1)
                {
                    double coverage = ExactCellCoverage.Coverage(pieces, cell, _cellScratch, EvenOdd);
                    rowMask[cell] = (byte)(int)((coverage * 255) + 0.5);
                }
            }
        }
    }

    private void ContourRange(int contour, out int start, out int end)
    {
        start = _contourStarts[contour];
        end = contour + 1 < _contourCount ? _contourStarts[contour + 1] : _pointCount;
    }

    /// <summary>
    /// Copies the smallest rectangle that holds every nonzero value into a new mask; with <paramref name="whole"/> (an extent
    /// was included, see <see cref="Include"/>), all of it.
    /// </summary>
    private static GlyphBitmap Extract(ReadOnlySpan<byte> mask, int stride, int width, int height, int left, int top, byte[]? buffer, bool whole = false)
    {
        int firstRow = -1, lastRow = -1, firstColumn = width, lastColumn = -1;
        if (whole)
        {
            (firstRow, lastRow, firstColumn, lastColumn) = (0, height - 1, 0, width - 1);
            height = 0; // Nothing to look for.
        }

        for (int r = 0; r < height; r++)
        {
            ReadOnlySpan<byte> row = mask.Slice(r * stride, width);
            int first = row.IndexOfAnyExcept((byte)0);
            if (first < 0)
            {
                continue;
            }

            if (firstRow < 0)
            {
                firstRow = r;
            }

            lastRow = r;
            firstColumn = Math.Min(firstColumn, first);
            lastColumn = Math.Max(lastColumn, row.LastIndexOfAnyExcept((byte)0));
        }

        if (firstRow < 0)
        {
            return Empty();
        }

        int w = lastColumn - firstColumn + 1, h = lastRow - firstRow + 1;
        byte[] coverage = buffer is not null && buffer.Length >= w * h ? buffer : new byte[w * h];
        for (int r = 0; r < h; r++)
        {
            mask.Slice(((firstRow + r) * stride) + firstColumn, w).CopyTo(coverage.AsSpan(r * w, w));
        }

        return new GlyphBitmap(w, h, left + firstColumn, top + firstRow, coverage);
    }

    private static GlyphBitmap Empty() => new(0, 0, 0, 0, []);

    private static int SegmentCount(float squared)
    {
        float n = MathF.Ceiling(MathF.Sqrt(squared));
        if (!(n <= MaxSegmentsPerCurve))
        {
            return MaxSegmentsPerCurve;   // huge or NaN
        }

        return n < 1 ? 1 : (int)n;
    }

    private void Map(float x, float y, out float dx, out float dy)
    {
        OutlineTransform t = _transform;
        dx = (t.M11 * x) + (t.M21 * y) + t.OffsetX;
        dy = (t.M12 * x) + (t.M22 * y) + t.OffsetY;
        if (!(MathF.Abs(dx) <= CoordinateLimit && MathF.Abs(dy) <= CoordinateLimit))
        {
            _invalid = true;
        }
    }

    /// <summary>
    /// Makes the bitmap cover a point (in the coordinates the commands use) whether or not the outline does: for a mask whose
    /// extent must not change while its shape does (a progress ring's turning arc).
    /// </summary>
    internal void Include(float x, float y)
    {
        Map(x, y, out float dx, out float dy);
        if (!_hasExtent)
        {
            _extentMinX = _extentMaxX = dx;
            _extentMinY = _extentMaxY = dy;
            _hasExtent = true;
            return;
        }

        _extentMinX = Math.Min(_extentMinX, dx);
        _extentMaxX = Math.Max(_extentMaxX, dx);
        _extentMinY = Math.Min(_extentMinY, dy);
        _extentMaxY = Math.Max(_extentMaxY, dy);
    }

    private bool _hasExtent;
    private float _extentMinX;
    private float _extentMinY;
    private float _extentMaxX;
    private float _extentMaxY;

    private void Reset()
    {
        _hasExtent = false;
        _pointCount = 0;
        _contourCount = 0;
        _contourOpen = false;
        _invalid = false;
        _currentX = _startX = _transform.OffsetX;
        _currentY = _startY = _transform.OffsetY;
    }

    private void EnsureContour()
    {
        if (!_contourOpen)
        {
            StartContour(_currentX, _currentY);
        }
    }

    private void StartContour(float x, float y)
    {
        if (_contourCount == _contourStarts.Length)
        {
            Array.Resize(ref _contourStarts, _contourStarts.Length * 2);
        }

        _contourStarts[_contourCount++] = _pointCount;
        _contourOpen = true;
        _startX = x;
        _startY = y;
        AppendPoint(x, y);
    }

    private void AddPoint(float x, float y)
    {
        if (x == _currentX && y == _currentY)
        {
            return;
        }

        AppendPoint(x, y);
    }

    private void AppendPoint(float x, float y)
    {
        if ((_pointCount * 2) + 2 > _points.Length)
        {
            Array.Resize(ref _points, _points.Length * 2);
        }

        _points[_pointCount * 2] = x;
        _points[(_pointCount * 2) + 1] = y;
        _pointCount++;
        _currentX = x;
        _currentY = y;
    }
}
