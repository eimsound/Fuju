namespace Fuju;

public static partial class Modifiers
{
    /// <summary>Keeps the first <paramref name="count"/> columns in place while the table scrolls across.</summary>
    /// <remarks>Columns stay frozen only while they leave at least 48 px for the others; beyond that they scroll.</remarks>
    public static TableViewNode<T, TKey> FrozenColumns<T, TKey>(this TableViewNode<T, TKey> table, int count)
        where TKey : notnull
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        table.FrozenColumnCount = count;
        return table;
    }

    /// <summary>
    /// Sets the rows' height, 32 px by default (WinUI's <c>TableViewRowMinHeightMedium</c>). Every row then has exactly that height, which keeps scrolling and jumps
    /// exact over any number of rows; <see cref="float.NaN"/> lets each row be as high as its tallest cell, measured as
    /// rows are created (the lazy list's estimating path).
    /// </summary>
    public static TableViewNode<T, TKey> RowHeight<T, TKey>(this TableViewNode<T, TKey> table, float height)
        where TKey : notnull
    {
        if (!float.IsNaN(height))
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        table.RowExtent = height;
        return table;
    }

    /// <summary>
    /// Binds the sort the table shows: a click on a sortable header calls <paramref name="setSort"/> with the requested
    /// sort, and the application orders the rows its source returns (it may sort a query on a server). The headers show
    /// whatever <paramref name="sort"/> returns.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="sort">The sort shown; tracked.</param>
    /// <param name="setSort">Receives the sort the user asks for.</param>
    public static TableViewNode<T, TKey> Sort<T, TKey>(this TableViewNode<T, TKey> table, Func<TableViewSort> sort, Action<TableViewSort> setSort)
        where TKey : notnull
    {
        table.BindSort(sort, setSort, sortsRows: false);
        return table;
    }

    /// <summary>
    /// Has the table order the rows itself, in memory, by the sort columns' <c>SortBy</c> keys (stably, so equal rows
    /// keep the source's order), keeping the sort state itself.
    /// </summary>
    public static TableViewNode<T, TKey> SortRows<T, TKey>(this TableViewNode<T, TKey> table)
        where TKey : notnull
    {
        table.KeepSort(sortsRows: true);
        return table;
    }

    /// <summary>Has the table order the rows itself, as <see cref="SortRows{T, TKey}(TableViewNode{T, TKey})"/>, by a sort the application keeps.</summary>
    public static TableViewNode<T, TKey> SortRows<T, TKey>(this TableViewNode<T, TKey> table, Func<TableViewSort> sort, Action<TableViewSort> setSort)
        where TKey : notnull
    {
        table.BindSort(sort, setSort, sortsRows: true);
        return table;
    }

    /// <summary>Sets how many rows can be selected, the table keeping the selection.</summary>
    public static TableViewNode<T, TKey> Selects<T, TKey>(this TableViewNode<T, TKey> table, SelectionMode mode)
        where TKey : notnull
    {
        table.SelectionKind = mode;
        return table;
    }

    /// <summary>
    /// Sets how many rows can be selected and binds the selection to the application's state: the selected rows' keys,
    /// replaced by a new set on every change (<c>.Selects(SelectionMode.Multiple, () =&gt; Selected, s =&gt; Selected = s)</c>).
    /// </summary>
    public static TableViewNode<T, TKey> Selects<T, TKey>(this TableViewNode<T, TKey> table, SelectionMode mode,
        Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select)
        where TKey : notnull
    {
        table.SelectionKind = mode;
        table.BindSelection(selected, select);
        return table;
    }

    /// <summary>Calls a handler when a row is invoked: <c>Enter</c> on the current row, or a double click.</summary>
    public static TableViewNode<T, TKey> OnRowInvoked<T, TKey>(this TableViewNode<T, TKey> table, Action<T> invoked)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(invoked);
        table.SetInvoked(invoked);
        return table;
    }

    /// <summary>
    /// Calls a handler when the user asks for a column's menu: the menu key or <c>Shift</c>+<c>F10</c> on a header, a
    /// secondary click or a long press on one (<see cref="TableViewColumnMenuEventArgs.ByKeyboard"/> tells which). The extension
    /// point for a column menu, which the application shows in a flyout anchored to the header.
    /// </summary>
    public static TableViewNode<T, TKey> OnColumnMenu<T, TKey>(this TableViewNode<T, TKey> table, Action<TableViewColumnMenuEventArgs> menu)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(menu);
        table.SetColumnMenu(menu);
        return table;
    }
}
