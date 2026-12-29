namespace Fuju;

/// <summary>
/// One column of a table's sort: which column, and in which direction. A column that has an id
/// (<see cref="TableViewColumn{T}.WithId"/>) is named by it, so the sort keeps meaning the same column when the columns
/// change; any other is named by its index among <see cref="TableViewNode{T, TKey}.Columns"/>.
/// </summary>
public readonly struct TableViewSortColumn : IEquatable<TableViewSortColumn>
{
    /// <summary>Creates a sort column named by its index.</summary>
    /// <param name="column">The column's index among the table's columns.</param>
    /// <param name="descending">Whether it sorts from the largest value down.</param>
    public TableViewSortColumn(int column, bool descending)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        Column = column;
        Descending = descending;
    }

    /// <summary>Creates a sort column named by its id.</summary>
    /// <param name="columnId">The column's id (<see cref="TableViewColumn{T}.WithId"/>).</param>
    /// <param name="descending">Whether it sorts from the largest value down.</param>
    public TableViewSortColumn(string columnId, bool descending)
    {
        ArgumentNullException.ThrowIfNull(columnId);
        Column = -1;
        ColumnId = columnId;
        Descending = descending;
    }

    /// <summary>The column's index among the table's columns, or -1 when the sort names it by <see cref="ColumnId"/>.</summary>
    public int Column { get; }

    /// <summary>The column's id, or <see langword="null"/> when the sort names it by <see cref="Column"/>.</summary>
    public string? ColumnId { get; }

    /// <summary>Whether it sorts from the largest value down; ascending otherwise.</summary>
    public bool Descending { get; }

    internal bool Names(int column, string? id) => ColumnId is null ? id is null && Column == column : ColumnId == id;

    /// <inheritdoc/>
    public bool Equals(TableViewSortColumn other) =>
        Column == other.Column && Descending == other.Descending && string.Equals(ColumnId, other.ColumnId);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TableViewSortColumn other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => ((ColumnId?.GetHashCode() ?? Column) << 1) | (Descending ? 1 : 0);

    /// <summary>Whether two sort columns are equal.</summary>
    public static bool operator ==(TableViewSortColumn left, TableViewSortColumn right) => left.Equals(right);

    /// <summary>Whether two sort columns differ.</summary>
    public static bool operator !=(TableViewSortColumn left, TableViewSortColumn right) => !left.Equals(right);
}

/// <summary>
/// A table's sort order: the columns it sorts by, the first deciding first. Immutable: clicking a header produces a
/// new one (<see cref="Toggle(int, bool)"/>), which the table reports through its sort binding.
/// </summary>
public sealed class TableViewSort : IEquatable<TableViewSort>
{
    private readonly TableViewSortColumn[] _columns;

    private TableViewSort(TableViewSortColumn[] columns) => _columns = columns;

    /// <summary>No sort: the rows in the source's order.</summary>
    public static TableViewSort None { get; } = new([]);

    /// <summary>A sort by one column.</summary>
    public static TableViewSort By(int column, bool descending = false) => new([new TableViewSortColumn(column, descending)]);

    /// <summary>A sort by the column with an id.</summary>
    public static TableViewSort By(string columnId, bool descending = false) => new([new TableViewSortColumn(columnId, descending)]);

    /// <summary>This sort with another column after the existing ones, deciding where they tie.</summary>
    public TableViewSort ThenBy(int column, bool descending = false)
    {
        if (IndexOf(column) >= 0)
            throw new ArgumentException("The sort already has that column.", nameof(column));
        return Append(new TableViewSortColumn(column, descending));
    }

    /// <summary>This sort with the column with an id after the existing ones, deciding where they tie.</summary>
    public TableViewSort ThenBy(string columnId, bool descending = false)
    {
        if (IndexOf(columnId) >= 0)
            throw new ArgumentException("The sort already has that column.", nameof(columnId));
        return Append(new TableViewSortColumn(columnId, descending));
    }

    private TableViewSort Append(TableViewSortColumn column)
    {
        var next = new TableViewSortColumn[_columns.Length + 1];
        Array.Copy(_columns, next, _columns.Length);
        next[^1] = column;
        return new TableViewSort(next);
    }

    /// <summary>How many columns it sorts by.</summary>
    public int Count => _columns.Length;

    /// <summary>The sort column at a position, the first deciding first.</summary>
    public TableViewSortColumn this[int index] => _columns[index];

    /// <summary>Where the column with an index is in the sort, or -1 if it is not sorted by (or is named by its id).</summary>
    public int IndexOf(int column) => IndexOf(column, null);

    /// <summary>Where the column with an id is in the sort, or -1 if it is not sorted by.</summary>
    public int IndexOf(string columnId)
    {
        ArgumentNullException.ThrowIfNull(columnId);
        return IndexOf(-1, columnId);
    }

    private int IndexOf(int column, string? id)
    {
        for (int i = 0; i < _columns.Length; i++)
        {
            if (_columns[i].Names(column, id))
                return i;
        }

        return -1;
    }

    /// <summary>
    /// What a click on a column's header makes of this sort: the column cycles ascending, descending, unsorted. Without
    /// <paramref name="add"/> the column becomes the only one (starting ascending unless it was the only one already);
    /// with it (<c>Shift</c> held) the column is added at the end, or cycles where it is, and the others stay.
    /// </summary>
    public TableViewSort Toggle(int column, bool add) => Toggle(new TableViewSortColumn(column, false), IndexOf(column), add);

    /// <summary>What a click on the header of the column with an id makes of this sort; see <see cref="Toggle(int, bool)"/>.</summary>
    public TableViewSort Toggle(string columnId, bool add) => Toggle(new TableViewSortColumn(columnId, false), IndexOf(columnId), add);

    private TableViewSort Toggle(TableViewSortColumn ascending, int at, bool add)
    {
        TableViewSortColumn descending = Directed(ascending, true);
        if (!add)
        {
            if (_columns.Length == 1 && at == 0)
                return _columns[0].Descending ? None : new TableViewSort([descending]);
            return new TableViewSort([ascending]);
        }

        if (at < 0)
            return Append(ascending);
        if (!_columns[at].Descending)
        {
            var flipped = (TableViewSortColumn[])_columns.Clone();
            flipped[at] = descending;
            return new TableViewSort(flipped);
        }

        var removed = new TableViewSortColumn[_columns.Length - 1];
        Array.Copy(_columns, removed, at);
        Array.Copy(_columns, at + 1, removed, at, _columns.Length - at - 1);
        return removed.Length == 0 ? None : new TableViewSort(removed);
    }

    private static TableViewSortColumn Directed(TableViewSortColumn column, bool descending) =>
        column.ColumnId is { } id ? new TableViewSortColumn(id, descending) : new TableViewSortColumn(column.Column, descending);

    /// <summary>
    /// This sort over changed columns: a column named by its index gets the index <paramref name="newIndexOf"/> gives its
    /// old one, and a column that has left (-1, or an id <paramref name="hasId"/> does not know) leaves the sort. The same
    /// instance when nothing changes.
    /// </summary>
    internal TableViewSort Remap(ReadOnlySpan<int> newIndexOf, Func<string, bool> hasId)
    {
        List<TableViewSortColumn>? next = null;
        for (int i = 0; i < _columns.Length; i++)
        {
            TableViewSortColumn c = _columns[i];
            bool stays;
            TableViewSortColumn mapped = c;
            if (c.ColumnId is { } id)
            {
                stays = hasId(id);
            }
            else
            {
                int index = c.Column < newIndexOf.Length ? newIndexOf[c.Column] : -1;
                stays = index >= 0;
                if (stays)
                    mapped = new TableViewSortColumn(index, c.Descending);
            }

            if (next is null && stays && mapped == c)
                continue;
            if (next is null)
            {
                next = [];
                for (int k = 0; k < i; k++)
                    next.Add(_columns[k]);
            }

            if (stays)
                next.Add(mapped);
        }

        return next is null ? this : next.Count == 0 ? None : new TableViewSort(next.ToArray());
    }

    /// <summary>This sort with every column that has an id named by it.</summary>
    internal TableViewSort Named(Func<int, string?> idOf)
    {
        TableViewSortColumn[]? next = null;
        for (int i = 0; i < _columns.Length; i++)
        {
            if (_columns[i].ColumnId is null && idOf(_columns[i].Column) is { } id)
                (next ??= (TableViewSortColumn[])_columns.Clone())[i] = new TableViewSortColumn(id, _columns[i].Descending);
        }

        return next is null ? this : new TableViewSort(next);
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
