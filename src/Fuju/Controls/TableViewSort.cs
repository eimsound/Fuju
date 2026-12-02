namespace Fuju;

/// <summary>One column of a table's sort: which column, and in which direction.</summary>
public readonly struct TableViewSortColumn : IEquatable<TableViewSortColumn>
{
    /// <summary>Creates a sort column.</summary>
    /// <param name="column">The column's index among the table's columns.</param>
    /// <param name="descending">Whether it sorts from the largest value down.</param>
    public TableViewSortColumn(int column, bool descending)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        Column = column;
        Descending = descending;
    }

    /// <summary>The column's index among the table's columns.</summary>
    public int Column { get; }

    /// <summary>Whether it sorts from the largest value down; ascending otherwise.</summary>
    public bool Descending { get; }

    /// <inheritdoc/>
    public bool Equals(TableViewSortColumn other) => Column == other.Column && Descending == other.Descending;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TableViewSortColumn other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => (Column << 1) | (Descending ? 1 : 0);

    /// <summary>Whether two sort columns are equal.</summary>
    public static bool operator ==(TableViewSortColumn left, TableViewSortColumn right) => left.Equals(right);

    /// <summary>Whether two sort columns differ.</summary>
    public static bool operator !=(TableViewSortColumn left, TableViewSortColumn right) => !left.Equals(right);
}

/// <summary>
/// A table's sort order: the columns it sorts by, the first deciding first. Immutable: clicking a header produces a
/// new one (<see cref="Toggle"/>), which the table reports through its sort binding.
/// </summary>
public sealed class TableViewSort : IEquatable<TableViewSort>
{
    private readonly TableViewSortColumn[] _columns;

    private TableViewSort(TableViewSortColumn[] columns) => _columns = columns;

    /// <summary>No sort: the rows in the source's order.</summary>
    public static TableViewSort None { get; } = new([]);

    /// <summary>A sort by one column.</summary>
    public static TableViewSort By(int column, bool descending = false) => new([new TableViewSortColumn(column, descending)]);

    /// <summary>This sort with another column after the existing ones, deciding where they tie.</summary>
    public TableViewSort ThenBy(int column, bool descending = false)
    {
        if (IndexOf(column) >= 0)
            throw new ArgumentException("The sort already has that column.", nameof(column));
        var next = new TableViewSortColumn[_columns.Length + 1];
        Array.Copy(_columns, next, _columns.Length);
        next[^1] = new TableViewSortColumn(column, descending);
        return new TableViewSort(next);
    }

    /// <summary>How many columns it sorts by.</summary>
    public int Count => _columns.Length;

    /// <summary>The sort column at a position, the first deciding first.</summary>
    public TableViewSortColumn this[int index] => _columns[index];

    /// <summary>Where a column is in the sort, or -1 if it is not sorted by.</summary>
    public int IndexOf(int column)
    {
        for (int i = 0; i < _columns.Length; i++)
        {
            if (_columns[i].Column == column)
                return i;
        }

        return -1;
    }

    /// <summary>
    /// What a click on a column's header makes of this sort: the column cycles ascending, descending, unsorted. Without
    /// <paramref name="add"/> the column becomes the only one (starting ascending unless it was the only one already);
    /// with it (<c>Shift</c> held) the column is added at the end, or cycles where it is, and the others stay.
    /// </summary>
    public TableViewSort Toggle(int column, bool add)
    {
        int at = IndexOf(column);
        if (!add)
        {
            if (_columns.Length == 1 && at == 0)
                return _columns[0].Descending ? None : By(column, descending: true);
            return By(column);
        }

        if (at < 0)
            return ThenBy(column);
        if (!_columns[at].Descending)
        {
            var flipped = (TableViewSortColumn[])_columns.Clone();
            flipped[at] = new TableViewSortColumn(column, descending: true);
            return new TableViewSort(flipped);
        }

        var removed = new TableViewSortColumn[_columns.Length - 1];
        Array.Copy(_columns, removed, at);
        Array.Copy(_columns, at + 1, removed, at, _columns.Length - at - 1);
        return removed.Length == 0 ? None : new TableViewSort(removed);
    }

    /// <inheritdoc/>
    public bool Equals(TableViewSort? other)
    {
        if (other is null || other._columns.Length != _columns.Length)
            return false;
        for (int i = 0; i < _columns.Length; i++)
        {
            if (_columns[i] != other._columns[i])
                return false;
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as TableViewSort);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        int hash = 17;
        foreach (TableViewSortColumn c in _columns)
            hash = (hash * 31) + c.GetHashCode();
        return hash;
    }
}

/// <summary>How a sortable column orders rows in memory: keys read once per sort, compared by index.</summary>
internal abstract class SortKey<T>
{
    /// <summary>Reads the keys of the rows about to be sorted.</summary>
    public abstract void Prepare(List<T> rows);

    /// <summary>Compares the rows at two indices of the prepared rows.</summary>
    public abstract int Compare(int a, int b);

    /// <summary>Drops what <see cref="Prepare"/> kept, apart from its storage.</summary>
    public abstract void Release();
}

internal sealed class ValueSortKey<T, TValue>(Func<T, TValue> key, IComparer<TValue> comparer) : SortKey<T>
{
    private TValue[] _keys = [];

    public override void Prepare(List<T> rows)
    {
        if (_keys.Length < rows.Count)
            _keys = new TValue[rows.Count];
        for (int i = 0; i < rows.Count; i++)
            _keys[i] = key(rows[i]);
    }

    public override int Compare(int a, int b) => comparer.Compare(_keys[a], _keys[b]);

    public override void Release() => Array.Clear(_keys);
}

internal sealed class ComparisonSortKey<T>(Comparison<T> comparison) : SortKey<T>
{
    private List<T>? _rows;

    public override void Prepare(List<T> rows) => _rows = rows;

    public override int Compare(int a, int b) => comparison(_rows![a], _rows[b]);

    public override void Release() => _rows = null;
}

/// <summary>
/// Sorts an index permutation, stably, with a bottom-up merge sort: stable so that a multi-column sort and rows that
/// tie keep the source's order, and written by hand because <c>Array.Sort</c> is neither stable nor small in a Native
/// AOT binary (see the architecture's size table).
/// </summary>
internal static class StableIndexSort
{
    /// <summary>Compares two indices.</summary>
    internal interface IComparer
    {
        int Compare(int a, int b);
    }

    public static void Sort(int[] items, ref int[] scratch, int count, IComparer comparer)
    {
        if (scratch.Length < count)
            scratch = new int[count];

        // Runs of 16 by insertion, then merges of doubling width between the two arrays.
        const int Run = 16;
        for (int start = 0; start < count; start += Run)
        {
            int end = Math.Min(start + Run, count);
            for (int i = start + 1; i < end; i++)
            {
                int item = items[i];
                int j = i - 1;
                while (j >= start && comparer.Compare(items[j], item) > 0)
                {
                    items[j + 1] = items[j];
                    j--;
                }

                items[j + 1] = item;
            }
        }

        int[] from = items;
        int[] to = scratch;
        for (int width = Run; width < count; width *= 2)
        {
            for (int left = 0; left < count; left += 2 * width)
            {
                int mid = Math.Min(left + width, count);
                int right = Math.Min(left + (2 * width), count);
                int i = left, j = mid, k = left;
                while (i < mid && j < right)
                    to[k++] = comparer.Compare(from[j], from[i]) < 0 ? from[j++] : from[i++];
                while (i < mid)
                    to[k++] = from[i++];
                while (j < right)
                    to[k++] = from[j++];
            }

            (from, to) = (to, from);
        }

        if (from != items)
            Array.Copy(from, items, count);
    }
}
