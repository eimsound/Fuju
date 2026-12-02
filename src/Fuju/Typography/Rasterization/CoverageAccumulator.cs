using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;

namespace Fuju.Typography.Rasterization;

/// <summary>
/// Exact-area coverage by signed-area accumulation, in fixed point. Each line deposits, into the cells of
/// every row it crosses, the signed area it adds to the cells to its right; a running sum along each row
/// then gives every pixel's covered area weighted by winding number.
/// </summary>
/// <remarks>
/// <para>
/// Deposits are integers in units of <see cref="One"/> per pixel. Endpoint y coordinates are multiples of
/// 1/<see cref="OutlineRasterizer.YSnap"/>, so the total a line deposits into a row (its height in that
/// row, times <see cref="One"/>) is an exact integer, and the deposits of a closed contour cancel exactly
/// at the end of every row. Inside a row, the deposits are differences of rounded running totals, so the
/// partial sums are off by at most half a unit per line. Because integer addition is associative, the
/// vector and scalar running sums are bit-identical.
/// </para>
/// <para>
/// The accumulation buffer has <c>stride</c> cells per row, at least two more than the mask width: a line
/// on the right edge of the box deposits into the two cells past it. <see cref="Resolve"/> reads every
/// cell and leaves the buffer zeroed.
/// </para>
/// </remarks>
internal static class CoverageAccumulator
{
    /// <summary>The fixed-point value of a fully covered pixel.</summary>
    internal const int One = 1 << 16;

    /// <summary>
    /// Adds one line, in box coordinates (0 to <paramref name="width"/>, 0 to <paramref name="height"/>,
    /// y a multiple of 1/<see cref="OutlineRasterizer.YSnap"/>), to the accumulation buffer, and records
    /// which monotone chains of the outline pass through each cell.
    /// </summary>
    /// <param name="cells">The accumulation buffer.</param>
    /// <param name="owners">Per cell: which lines pass through it, as the codes of <see cref="LineChains"/>; -1 where the cell needs the exact pass.</param>
    /// <param name="runs">Per cell: the first line of the run of lines its code names, if any.</param>
    /// <param name="mixedRows">Per row: set to 1 when a cell of the row becomes -1 in <paramref name="owners"/>.</param>
    /// <param name="chains">The monotone chains of the outline's lines.</param>
    /// <param name="line">The line's number (the index of its end point); -1 to skip the tracking.</param>
    /// <param name="stride">Cells per row.</param>
    /// <param name="width">The box width.</param>
    /// <param name="height">The box height.</param>
    /// <param name="x0">The start x.</param>
    /// <param name="y0">The start y.</param>
    /// <param name="x1">The end x.</param>
    /// <param name="y1">The end y.</param>
    internal static void AddLine(Span<int> cells, Span<int> owners, Span<int> runs, Span<byte> mixedRows, scoped in LineChains chains, int line, int stride, int width, int height, float x0, float y0, float x1, float y1)
    {
        if (y0 == y1)
        {
            // No area, but inside a row it still separates regions of different winding number in the
            // cells it runs through. On a row boundary it is on the edge of every cell it touches.
            int row = (int)y0;
            if (line >= 0 && row != y0 && row < height)
            {
                Mark(owners.Slice(row * stride, stride), runs.Slice(row * stride, stride), mixedRows, in chains, row, line, Math.Clamp(Math.Min(x0, x1), 0, width), Math.Clamp(Math.Max(x0, x1), 0, width));
            }

            return;
        }

        int dir = 1;
        if (y0 > y1)
        {
            (x0, x1) = (x1, x0);
            (y0, y1) = (y1, y0);
            dir = -1;
        }

        float dxdy = (x1 - x0) / (y1 - y0);
        int rowEnd = Math.Min(height, (int)MathF.Ceiling(y1));
        for (int row = (int)y0; row < rowEnd; row++)
        {
            float top = Math.Max(row, y0);
            float bottom = Math.Min(row + 1, y1);
            float dy = bottom - top;
            if (dy <= 0)
            {
                continue;
            }

            float xa = Math.Clamp(x0 + ((top - y0) * dxdy), 0, width);
            float xb = Math.Clamp(x0 + ((bottom - y0) * dxdy), 0, width);
            if (xa > xb)
            {
                (xa, xb) = (xb, xa);
            }

            // Exact: dy is a multiple of 1/YSnap and One is a multiple of YSnap.
            int d = (int)(dy * One) * dir;
            AddRowSpan(cells.Slice(row * stride, stride), xa, xb, d);

            if (line >= 0)
            {
                Mark(owners.Slice(row * stride, stride), runs.Slice(row * stride, stride), mixedRows, in chains, row, line, xa, xb);
            }
        }
    }

    /// <summary>
    /// Records that <paramref name="line"/> passes through the cells of a row from the one holding
    /// <paramref name="xa"/> to the one holding <paramref name="xb"/> (a line ending on a cell boundary does
    /// not enter the next cell).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Mark(Span<int> rowOwners, Span<int> rowRuns, Span<byte> mixedRows, scoped in LineChains chains, int row, int line, float xa, float xb)
    {
        int firstCell = (int)xa;
        int lastCell = Math.Max(firstCell, (int)MathF.Ceiling(xb) - 1);
        bool mixed = false;
        for (int k = firstCell; k <= lastCell; k++)
        {
            int owner = rowOwners[k];
            if (owner == 0)
            {
                // The usual case, kept out of LineChains.Add: the first line through the cell.
                rowOwners[k] = line + 1;
                rowRuns[k] = line;
            }
            else if (owner != -1)
            {
                int next = chains.Add(owner, ref rowRuns[k], line, k, row);
                rowOwners[k] = next;
                mixed |= next == -1;
            }
        }

        if (mixed)
        {
            mixedRows[row] = 1;
        }
    }

    /// <summary>
    /// The piece of a line inside one row, in the row's coordinates (y from 0 at the row's top to 1),
    /// computed exactly as <see cref="AddLine"/> computes it. Returns false where the line does not enter the row
    /// (a horizontal line inside the row gives a piece of no height and no direction).
    /// </summary>
    internal static bool ClipToRow(int row, int width, float x0, float y0, float x1, float y1, out RowSegment segment)
    {
        segment = default;
        if (y0 == y1)
        {
            // A horizontal edge inside the row is kept, with no direction, as a breakpoint for the exact pass.
            if ((int)y0 != row || y0 == row)
            {
                return false;
            }

            segment = new RowSegment(Math.Clamp(x0, 0, width), y0 - row, Math.Clamp(x1, 0, width), y0 - row, 0);
            return true;
        }

        int dir = 1;
        if (y0 > y1)
        {
            (x0, x1) = (x1, x0);
            (y0, y1) = (y1, y0);
            dir = -1;
        }

        float top = Math.Max(row, y0);
        float bottom = Math.Min(row + 1, y1);
        if (bottom - top <= 0)
        {
            return false;
        }

        float dxdy = (x1 - x0) / (y1 - y0);
        segment = new RowSegment(
            Math.Clamp(x0 + ((top - y0) * dxdy), 0, width), top - row,
            Math.Clamp(x0 + ((bottom - y0) * dxdy), 0, width), bottom - row,
            dir);
        return true;
    }

    /// <summary>Deposits one row's piece of a line that spans <paramref name="xa"/> to <paramref name="xb"/> (sorted) with signed height <paramref name="d"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void AddRowSpan(Span<int> row, float xa, float xb, int d)
    {
        float xaFloor = MathF.Floor(xa);
        int first = (int)xaFloor;
        float xbCeiling = MathF.Ceiling(xb);
        int last = (int)xbCeiling;

        if (last <= first + 1)
        {
            // Within one column: the area to the right of the line in that cell is d times the distance
            // from the line's midpoint to the cell's right edge; the rest carries into the next cell.
            float mid = (0.5f * (xa + xb)) - xaFloor;
            int right = (int)MathF.Round(d * mid);
            row[first] += d - right;
            row[first + 1] += right;
            return;
        }

        // Across several columns: running totals of the deposited fraction at the right edge of each cell,
        // rounded, so that every partial sum is within half a unit of exact and the last one is exactly d.
        float s = 1 / (xb - xa);
        float fa = xa - xaFloor;
        float fb = xb - xbCeiling + 1;
        float firstTotal = 0.5f * s * (1 - fa) * (1 - fa);
        float lastPart = 0.5f * s * fb * fb;

        int previous = (int)MathF.Round(d * firstTotal);
        row[first] += previous;
        if (last > first + 2)
        {
            float secondTotal = s * (1.5f - fa);
            int q = (int)MathF.Round(d * secondTotal);
            row[first + 1] += q - previous;
            previous = q;
            for (int k = first + 2; k < last - 1; k++)
            {
                q = (int)MathF.Round(d * (secondTotal + ((k - first - 1) * s)));
                row[k] += q - previous;
                previous = q;
            }
        }

        int beforeLast = (int)MathF.Round(d * (1 - lastPart));
        row[last - 1] += beforeLast - previous;
        row[last] += d - beforeLast;
    }

    /// <summary>
    /// Turns <paramref name="rows"/> rows of the accumulation buffer into 8-bit coverage (the non-zero
    /// rule: the absolute accumulated area, clamped to one pixel; the even-odd rule: that area folded about
    /// every odd number of pixels, so that 1.25 and 2.75 give 0.75) and zeroes the buffer.
    /// </summary>
    /// <param name="cells">The accumulation buffer; <c>rows * stride</c> cells are read and cleared.</param>
    /// <param name="mask">Receives <c>rows * stride</c> coverage values.</param>
    /// <param name="stride">Cells per row; a multiple of 16.</param>
    /// <param name="rows">The number of rows.</param>
    /// <param name="useVectors">Whether to use the 128-bit vector path when the hardware has one.</param>
    /// <param name="evenOdd">Whether to apply the even-odd rule instead of the non-zero rule.</param>
    internal static void Resolve(Span<int> cells, Span<byte> mask, int stride, int rows, bool useVectors, bool evenOdd = false)
    {
        if (useVectors && Vector128.IsHardwareAccelerated)
        {
            ResolveVector(cells, mask, stride, rows, evenOdd);
        }
        else
        {
            ResolveScalar(cells, mask, stride, rows, evenOdd);
        }
    }

    /// <summary>The scalar form of <see cref="Resolve"/>.</summary>
    internal static void ResolveScalar(Span<int> cells, Span<byte> mask, int stride, int rows, bool evenOdd = false)
    {
        for (int r = 0; r < rows; r++)
        {
            Span<int> row = cells.Slice(r * stride, stride);
            Span<byte> output = mask.Slice(r * stride, stride);
            int sum = 0;
            for (int i = 0; i < row.Length; i++)
            {
                sum += row[i];
                row[i] = 0;
                int sign = sum >> 31;
                int a = (sum ^ sign) - sign;
                if (evenOdd)
                {
                    a &= (2 * One) - 1;
                    a = Math.Min(a, (2 * One) - a);
                }

                a = Math.Min(a, One);
                output[i] = (byte)(((a * 255) + (One / 2)) >>> 16);
            }
        }
    }

    /// <summary>The vector form of <see cref="Resolve"/>: sixteen cells per step, four lanes of running sum each.</summary>
    internal static void ResolveVector(Span<int> cells, Span<byte> mask, int stride, int rows, bool evenOdd = false)
    {
        ref int cell = ref cells[0];
        ref byte output = ref mask[0];
        int count = rows * stride;
        Vector128<int> one = Vector128.Create(One);
        Vector128<int> half = Vector128.Create(One / 2);
        Vector128<int> fold = evenOdd ? Vector128.Create((2 * One) - 1) : Vector128<int>.AllBitsSet;
        Vector128<int> mirror = Vector128.Create(evenOdd ? 2 * One : int.MaxValue);
        Vector128<int> carry = Vector128<int>.Zero;
        for (int i = 0; i < count; i += 16)
        {
            if (i % stride == 0)
            {
                carry = Vector128<int>.Zero;
            }

            Vector128<int> a = PrefixSum(Vector128.LoadUnsafe(ref cell, (nuint)i)) + carry;
            carry = Broadcast3(a);
            Vector128<int> b = PrefixSum(Vector128.LoadUnsafe(ref cell, (nuint)(i + 4))) + carry;
            carry = Broadcast3(b);
            Vector128<int> c = PrefixSum(Vector128.LoadUnsafe(ref cell, (nuint)(i + 8))) + carry;
            carry = Broadcast3(c);
            Vector128<int> d = PrefixSum(Vector128.LoadUnsafe(ref cell, (nuint)(i + 12))) + carry;
            carry = Broadcast3(d);

            Vector128<int>.Zero.StoreUnsafe(ref cell, (nuint)i);
            Vector128<int>.Zero.StoreUnsafe(ref cell, (nuint)(i + 4));
            Vector128<int>.Zero.StoreUnsafe(ref cell, (nuint)(i + 8));
            Vector128<int>.Zero.StoreUnsafe(ref cell, (nuint)(i + 12));

            Vector128<short> low = Vector128.Narrow(ToByteRange(a, one, half, fold, mirror), ToByteRange(b, one, half, fold, mirror));
            Vector128<short> high = Vector128.Narrow(ToByteRange(c, one, half, fold, mirror), ToByteRange(d, one, half, fold, mirror));
            Vector128.Narrow(low.AsUInt16(), high.AsUInt16()).StoreUnsafe(ref output, (nuint)i);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<int> ToByteRange(Vector128<int> sum, Vector128<int> one, Vector128<int> half, Vector128<int> fold, Vector128<int> mirror)
    {
        // Even-odd: |sum| modulo 2 * One (fold), reflected about One (mirror is 2 * One). Non-zero: fold is all
        // ones and mirror the largest int, so both leave |sum| as it is.
        Vector128<int> a = Vector128.Abs(sum) & fold;
        a = Vector128.Min(Vector128.Min(a, mirror - a), one);
        return Vector128.ShiftRightLogical((a * 255) + half, 16);
    }

    /// <summary>The running sum of four lanes: lane i becomes the sum of lanes 0 to i.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<int> PrefixSum(Vector128<int> v)
    {
        v += ShiftLanes(v, 1);
        return v + ShiftLanes(v, 2);
    }

    /// <summary>Moves every lane up by <paramref name="lanes"/> (1 or 2), filling with zero.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<int> ShiftLanes(Vector128<int> v, byte lanes)
    {
        if (AdvSimd.IsSupported)
        {
            // EXT takes the top lanes of the first operand followed by the low lanes of the second.
            return lanes == 1
                ? AdvSimd.ExtractVector128(Vector128<int>.Zero, v, 3)
                : AdvSimd.ExtractVector128(Vector128<int>.Zero, v, 2);
        }

        if (Sse2.IsSupported)
        {
            return lanes == 1
                ? Sse2.ShiftLeftLogical128BitLane(v, 4)
                : Sse2.ShiftLeftLogical128BitLane(v, 8);
        }

        // Out-of-range indices select zero.
        return lanes == 1
            ? Vector128.Shuffle(v, Vector128.Create(-1, 0, 1, 2))
            : Vector128.Shuffle(v, Vector128.Create(-1, -1, 0, 1));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<int> Broadcast3(Vector128<int> v) =>
        AdvSimd.IsSupported ? AdvSimd.DuplicateSelectedScalarToVector128(v, 3) : Vector128.Create(v.GetElement(3));
}

/// <summary>
/// The piece of a line inside one pixel row: top end, bottom end (top y below bottom y, both 0 to 1) and
/// winding direction; or a horizontal line, with equal heights and direction 0.
/// </summary>
internal readonly struct RowSegment
{
    public RowSegment(float xTop, float yTop, float xBottom, float yBottom, int direction)
    {
        XTop = xTop;
        YTop = yTop;
        XBottom = xBottom;
        YBottom = yBottom;
        Direction = direction;
        Slope = ((double)xBottom - xTop) / ((double)yBottom - yTop);
        MinX = Math.Min(xTop, xBottom);
        MaxX = Math.Max(xTop, xBottom);
    }

    public float XTop { get; }

    public float YTop { get; }

    public float XBottom { get; }

    public float YBottom { get; }

    public int Direction { get; }

    /// <summary>The change of x per unit of y.</summary>
    public double Slope { get; }

    public float MinX { get; }

    public float MaxX { get; }

    /// <summary>The segment's x at a height inside its span.</summary>
    public double XAt(double y) => XTop + (Slope * (y - YTop));
}
