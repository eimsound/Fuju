namespace Fuju;

/// <summary>
/// The main-axis extent of every item of a lazy list, measured or estimated, with prefix sums and
/// offset lookup in O(log n).
/// </summary>
/// <remarks>
/// Two Fenwick trees hold the measured extents and the number of measured items. An item that has
/// not been measured counts as the current estimate, so a change of estimate costs nothing:
/// <c>prefix(i) = measured(i) + (i - measuredCount(i)) * estimate + i * gap</c>. Sums are kept in double
/// precision, since a hundred thousand items reach millions of pixels.
/// </remarks>
internal sealed class ExtentIndex
{
    private float[] _extent = [];
    private float[] _spare = [];
    private double[] _sum = [1];
    private int[] _measured = [1];
    private int _count;
    private int _highBit;

    /// <summary>The number of items.</summary>
    public int Count => _count;

    /// <summary>The sum of all measured extents.</summary>
    public double MeasuredTotal { get; private set; }

    /// <summary>The number of measured items.</summary>
    public int MeasuredCount { get; private set; }

    /// <summary>An item's measured extent, or <see cref="float.NaN"/> if it has not been measured.</summary>
    public float this[int index] => _extent[index];

    /// <summary>The extent to assume for an item: measured, else the estimate.</summary>
    public float ExtentOrEstimate(int index, float estimate)
    {
        float extent = _extent[index];
        return float.IsNaN(extent) ? estimate : extent;
    }

    /// <summary>
    /// Replaces the items: item <c>j</c> takes the extent of old item <c>sources[j]</c>, or none if that is
    /// negative. Rebuilds the trees in O(n).
    /// </summary>
    public void Remap(int count, ReadOnlySpan<int> sources)
    {
        if (_spare.Length < count)
            _spare = new float[Math.Max(count, _extent.Length * 2)];
        for (int j = 0; j < count; j++)
        {
            int old = sources[j];
            _spare[j] = old >= 0 && old < _count ? _extent[old] : float.NaN;
        }

        (_extent, _spare) = (_spare, _extent);
        _count = count;
        Rebuild();
    }

    /// <summary>Forgets every measurement and holds <paramref name="count"/> unmeasured items.</summary>
    public void Reset(int count)
    {
        if (_extent.Length < count)
            _extent = new float[count];
        Array.Fill(_extent, float.NaN, 0, count);
        _count = count;
        Rebuild();
    }

    /// <summary>Records an item's measured extent.</summary>
    public void Set(int index, float extent)
    {
        float old = _extent[index];
        if (old.Equals(extent))
            return;
        _extent[index] = extent;
        bool wasMeasured = !float.IsNaN(old);
        double delta = extent - (wasMeasured ? old : 0);
        int countDelta = wasMeasured ? 0 : 1;
        MeasuredTotal += delta;
        MeasuredCount += countDelta;
        for (int i = index + 1; i <= _count; i += i & -i)
        {
            _sum[i] += delta;
            _measured[i] += countDelta;
        }
    }

    /// <summary>Whether every item from <paramref name="first"/> up to <paramref name="end"/>, not included, has been measured.</summary>
    public bool AreMeasured(int first, int end) => MeasuredBefore(end) - MeasuredBefore(first) == end - first;

    private int MeasuredBefore(int index)
    {
        int measured = 0;
        for (int i = index; i > 0; i -= i & -i)
            measured += _measured[i];
        return measured;
    }

    /// <summary>Where item <paramref name="index"/> starts: the extents and gaps of the items before it.</summary>
    public double Prefix(int index, double estimate, float gap)
    {
        double sum = 0;
        int measured = 0;
        for (int i = index; i > 0; i -= i & -i)
        {
            sum += _sum[i];
            measured += _measured[i];
        }

        return sum + ((index - measured) * estimate) + (index * (double)gap);
    }

    /// <summary>The item that contains an offset: the last one that starts at or before it.</summary>
    public int Find(double offset, double estimate, float gap)
    {
        if (_count == 0)
            return 0;
        int position = 0;
        double sum = 0;
        int measured = 0;
        for (int step = _highBit; step > 0; step >>= 1)
        {
            int next = position + step;
            if (next > _count)
                continue;
            double candidate = sum + _sum[next] + ((next - measured - _measured[next]) * estimate) + (next * (double)gap);
            if (candidate <= offset)
            {
                position = next;
                sum += _sum[next];
                measured += _measured[next];
            }
        }

        return Math.Min(position, _count - 1);
    }

    private void Rebuild()
    {
        int n = _count;
        if (_sum.Length < n + 1)
        {
            int size = Math.Max(n + 1, _sum.Length * 2);
            _sum = new double[size];
            _measured = new int[size];
        }
        else
        {
            Array.Clear(_sum, 0, n + 1);
            Array.Clear(_measured, 0, n + 1);
        }

        double total = 0;
        int count = 0;
        for (int i = 1; i <= n; i++)
        {
            float extent = _extent[i - 1];
            if (!float.IsNaN(extent))
            {
                _sum[i] += extent;
                _measured[i] += 1;
                total += extent;
                count++;
            }

            int parent = i + (i & -i);
            if (parent <= n)
            {
                _sum[parent] += _sum[i];
                _measured[parent] += _measured[i];
            }
        }

        MeasuredTotal = total;
        MeasuredCount = count;
        _highBit = n == 0 ? 0 : 1 << (31 - int.LeadingZeroCount(n));
    }
}
