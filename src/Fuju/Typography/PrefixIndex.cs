using System.Numerics;

namespace Fuju.Typography;

/// <summary>
/// Prefix sums over a sequence of values with O(log n) update, prefix and search: a Fenwick tree. A large document's
/// paragraph offsets (lengths) and paragraph tops (heights) are kept in one each, so that an edit inside a paragraph
/// updates them in O(log n) instead of walking every paragraph after it. Adding or removing paragraphs rebuilds the tree
/// in one linear pass (<see cref="BeginRebuild"/>).
/// </summary>
/// <typeparam name="T">The value type: <see cref="int"/> for lengths, <see cref="double"/> for heights.</typeparam>
internal sealed class PrefixIndex<T>
    where T : struct, INumber<T>
{
    private T[] _tree = new T[2];
    private T[] _values = new T[1];
    private int _count;
    private int _highBit;

    public int Count => _count;

    /// <summary>The sum of every value.</summary>
    public T Total => Prefix(_count);

    /// <summary>A value.</summary>
    public T this[int index] => _values[index];

    /// <summary>Starts a rebuild with <paramref name="count"/> values: fill the span returned, then call <see cref="EndRebuild"/>.</summary>
    public Span<T> BeginRebuild(int count)
    {
        if (_values.Length < count)
            Array.Resize(ref _values, Math.Max(count, _values.Length * 2));
        _count = count;
        return _values.AsSpan(0, count);
    }

    /// <summary>Builds the tree from the values, in O(n).</summary>
    public void EndRebuild()
    {
        int n = _count;
        if (_tree.Length < n + 1)
            _tree = new T[Math.Max(n + 1, _tree.Length * 2)];
        else
            Array.Clear(_tree, 0, n + 1);
        for (int i = 1; i <= n; i++)
        {
            _tree[i] += _values[i - 1];
            int parent = i + (i & -i);
            if (parent <= n)
                _tree[parent] += _tree[i];
        }

        _highBit = n == 0 ? 0 : 1 << (31 - int.LeadingZeroCount(n));
    }

    /// <summary>
    /// Replaces <paramref name="removed"/> values at <paramref name="index"/> by <paramref name="inserted"/> zeros, shifting
    /// the ones after, and returns the span of the inserted ones to fill; then call <see cref="EndRebuild"/>.
    /// </summary>
    public Span<T> BeginSplice(int index, int removed, int inserted)
    {
        int count = _count - removed + inserted;
        if (_values.Length < count)
            Array.Resize(ref _values, Math.Max(count, _values.Length * 2));
        Array.Copy(_values, index + removed, _values, index + inserted, _count - index - removed);
        _count = count;
        Span<T> span = _values.AsSpan(index, inserted);
        span.Clear();
        return span;
    }

    /// <summary>Sets one value, in O(log n).</summary>
    public void Set(int index, T value)
    {
        T delta = value - _values[index];
        if (delta == T.Zero)
            return;
        _values[index] = value;
        for (int i = index + 1; i <= _count; i += i & -i)
            _tree[i] += delta;
    }

    /// <summary>The sum of the values before <paramref name="index"/>.</summary>
    public T Prefix(int index)
    {
        T sum = T.Zero;
        for (int i = Math.Min(index, _count); i > 0; i -= i & -i)
            sum += _tree[i];
        return sum;
    }

    /// <summary>The last index whose prefix is at or below <paramref name="offset"/> (0 for an offset before the first).</summary>
    public int Find(T offset)
    {
        if (_count == 0)
            return 0;
        int position = 0;
        T sum = T.Zero;
        for (int step = _highBit; step > 0; step >>= 1)
        {
            int next = position + step;
            if (next > _count)
                continue;
            T candidate = sum + _tree[next];
            if (candidate <= offset)
            {
                position = next;
                sum = candidate;
            }
        }

        return Math.Min(position, _count - 1);
    }
}
