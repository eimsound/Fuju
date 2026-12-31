using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

public static partial class Modifiers
{
    /// <summary>
    /// Binds how far a table is scrolled two ways to reactive state, as
    /// <see cref="ScrollOffset{T}(T, Func{Point}, Action{Point}?)"/> does for a list: the first value is where it opens, a
    /// changed one scrolls it there at once, and a scroll of any kind reports the new offset. The rows follow the vertical part, the columns the horizontal one.
    /// </summary>
    public static TableViewNode<T, TKey> ScrollOffset<T, TKey>(this TableViewNode<T, TKey> table, Func<Point> offset, Action<Point>? onChanged = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(table);
        ScrollOffsetBinding.Start(table.Rows, offset, onChanged);
        return table;
    }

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

    /// <summary>
    /// Selects one row at most and binds its key to the application's state, <see langword="null"/> for none
    /// (<c>.Selects(() =&gt; Chosen, k =&gt; Chosen = k)</c>).
    /// </summary>
    /// <param name="table">The control.</param>
    /// <param name="selected">The selected row's key; tracked. A key no row has selects none.</param>
    /// <param name="select">Stores the key of the row the user selects, or <see langword="null"/> when they deselect it.</param>
    public static TableViewNode<T, TKey> Selects<T, TKey>(this TableViewNode<T, TKey> table, Func<TKey?> selected, Action<TKey?> select)
        where TKey : class
    {
        table.SelectionKind = SelectionMode.Single;
        table.BindSelection(SingleSelection.OfReference(selected), SingleSelection.ToReference(select));
        return table;
    }

    /// <summary>
    /// Selects one row at most and binds its key to the application's state, <see langword="null"/> for none
    /// (<c>.Selects(() =&gt; Chosen, k =&gt; Chosen = k)</c>, with <c>Chosen</c> an <c>int?</c> for <c>int</c> keys).
    /// </summary>
    /// <param name="table">The control.</param>
    /// <param name="selected">The selected row's key; tracked. A key no row has selects none.</param>
    /// <param name="select">Stores the key of the row the user selects, or <see langword="null"/> when they deselect it.</param>
    public static TableViewNode<T, TKey> Selects<T, TKey>(this TableViewNode<T, TKey> table, Func<TKey?> selected, Action<TKey?> select)
        where TKey : struct
    {
        table.SelectionKind = SelectionMode.Single;
        table.BindSelection(SingleSelection.OfValue(selected), SingleSelection.ToValue(select));
        return table;
    }

    /// <summary>
    /// Lets the rows of a table be dragged out of it, to another control, window or application: every selected one when
    /// the row under the pointer is one of several selected, else that one alone.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="content">
    /// What a drag of these rows offers, or <see langword="null"/> not to drag them out: called when the drag starts, with
    /// the rows in the table's order. Rows of collapsed groups stay behind.
    /// </param>
    /// <param name="ended">
    /// Called when the drag ends, with the rows and what the drop did: after <see cref="DragEffects.Move"/> the application
    /// removes them.
    /// </param>
    public static TableViewNode<T, TKey> DragItems<T, TKey>(this TableViewNode<T, TKey> table, Func<IReadOnlyList<T>, DragContent?> content,
        Action<IReadOnlyList<T>, DragResult>? ended = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(content);
        table.SetDragged(content, ended);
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

    /// <summary>
    /// Lets the user put the columns in another order: by dragging a header, or with <c>Ctrl</c>+<c>Shift</c>+<c>←</c> or
    /// <c>→</c> (<c>Cmd</c> on macOS) on it. A column in the frozen part moves within it, and one outside it stays outside.
    /// </summary>
    /// <remarks>
    /// A table given its columns directly moves the column itself, then reports it. With a function of columns it reports only:
    /// move the column in the state the function reads.
    /// </remarks>
    /// <param name="table">The table.</param>
    /// <param name="reordered">Called when the user has moved a column.</param>
    public static TableViewNode<T, TKey> ReorderColumns<T, TKey>(this TableViewNode<T, TKey> table, Action<TableViewColumnReorderedEventArgs>? reordered = null)
        where TKey : notnull
    {
        table.EnableReorder(reordered);
        return table;
    }

    /// <summary>
    /// Calls a handler when the user has given a column a width, by dragging its edge, double-clicking it or with the
    /// keyboard: the moment to save it. <see cref="TableViewNode.SetColumnWidth"/> restores it.
    /// </summary>
    public static TableViewNode<T, TKey> OnColumnResized<T, TKey>(this TableViewNode<T, TKey> table, Action<TableViewColumnResizedEventArgs> resized)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(resized);
        table.SetResized(resized);
        return table;
    }

    /// <summary>Sets which lines show between the cells; <see cref="TableViewGridLines.All"/> by default.</summary>
    public static TableViewNode<T, TKey> GridLines<T, TKey>(this TableViewNode<T, TKey> table, TableViewGridLines lines)
        where TKey : notnull
    {
        table.GridLineKind = lines;
        return table;
    }

    /// <summary>Sets which lines show between the cells as a tracked condition holds (<c>.GridLines(() =&gt; Plain, TableViewGridLines.None, TableViewGridLines.All)</c>).</summary>
    /// <param name="table">The table.</param>
    /// <param name="when">The tracked condition.</param>
    /// <param name="then">What applies while it holds.</param>
    /// <param name="otherwise">What applies while it does not.</param>
    public static TableViewNode<T, TKey> GridLines<T, TKey>(this TableViewNode<T, TKey> table, Func<bool> when, TableViewGridLines then, TableViewGridLines otherwise)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(when);
        Binding<bool>.Start(table, when, (n, v) => ((TableViewNode<T, TKey>)n).GridLineKind = v ? then : otherwise);
        return table;
    }

    /// <summary>Sets how closely the header and the rows are set; <see cref="TableViewDensity.Standard"/> by default. A <c>.RowHeight(…)</c> decides the rows' height instead.</summary>
    public static TableViewNode<T, TKey> Density<T, TKey>(this TableViewNode<T, TKey> table, TableViewDensity density)
        where TKey : notnull
    {
        table.Density = density;
        return table;
    }

    /// <summary>Sets how closely the header and the rows are set as a tracked condition holds (<c>.Density(() =&gt; Dense, TableViewDensity.Compact, TableViewDensity.Standard)</c>).</summary>
    /// <param name="table">The table.</param>
    /// <param name="when">The tracked condition.</param>
    /// <param name="then">What applies while it holds.</param>
    /// <param name="otherwise">What applies while it does not.</param>
    public static TableViewNode<T, TKey> Density<T, TKey>(this TableViewNode<T, TKey> table, Func<bool> when, TableViewDensity then, TableViewDensity otherwise)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(when);
        Binding<bool>.Start(table, when, (n, v) => ((TableViewNode<T, TKey>)n).Density = v ? then : otherwise);
        return table;
    }

    /// <summary>Shows or hides the header row; it shows by default.</summary>
    public static TableViewNode<T, TKey> ShowsHeader<T, TKey>(this TableViewNode<T, TKey> table, bool shows)
        where TKey : notnull
    {
        table.ShowsHeader = shows;
        return table;
    }

    /// <summary>Shows or hides the header row as a tracked condition holds.</summary>
    public static TableViewNode<T, TKey> ShowsHeader<T, TKey>(this TableViewNode<T, TKey> table, Func<bool> shows)
        where TKey : notnull
    {
        Binding<bool>.Start(table, shows, static (n, v) => ((TableViewNode<T, TKey>)n).ShowsHeader = v);
        return table;
    }

    /// <summary>Fills every other row, from the second, with a colour (WinUI's <c>AlternatingRowBackground</c>); <see langword="null"/> for none.</summary>
    public static TableViewNode<T, TKey> AlternatingRows<T, TKey>(this TableViewNode<T, TKey> table, ColorToken? fill)
        where TKey : notnull
    {
        table.SetAlternate(fill);
        return table;
    }

    /// <summary>
    /// Styles rows by their data: a tracked function that returns a row's style, or <see langword="null"/> for the table's
    /// own (<see cref="TableViewPresenter.Row"/>). The style's background lies behind the row's selection, and its
    /// foreground reaches the row's cells.
    /// </summary>
    public static TableViewNode<T, TKey> RowStyle<T, TKey>(this TableViewNode<T, TKey> table, Func<T, Style?> style)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(style);
        table.SetRowStyle(style);
        return table;
    }

    /// <summary>
    /// Changes the node of each row, with any modifier: <c>.ItemContainer((o, row) =&gt; row.ToolTip(o.Notes)
    /// .ContextMenu(MenuFlyoutItem("Delete", () =&gt; Delete(o))))</c>. The node is the whole row, the space beside its cells
    /// included. Called again, it adds to what was said before.
    /// </summary>
    /// <remarks>
    /// The function runs once for each row created, as the cells' functions do, and is not tracked. The menu key opens the
    /// menu of the current row, and a row disabled here is neither clicked nor stopped at by the arrows. For one column's
    /// cells, see <see cref="TableViewColumn{T}.CellContainer"/>.
    /// </remarks>
    /// <param name="table">The table.</param>
    /// <param name="configure">Changes a row's node, given its item.</param>
    public static TableViewNode<T, TKey> ItemContainer<T, TKey>(this TableViewNode<T, TKey> table, Action<T, Node> configure)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(configure);
        table.AddRowConfiguration(configure);
        return table;
    }

    /// <summary>Gives this table a look of its own instead of the design's (<see cref="Theming.Design.Tables"/>).</summary>
    public static TableViewNode<T, TKey> Presenter<T, TKey>(this TableViewNode<T, TKey> table, TableViewPresenter presenter)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(presenter);
        table.SetPresenter(presenter);
        return table;
    }

    /// <summary>Shows content in the middle of the rows' area while the table has no rows; it is made each time that begins.</summary>
    public static TableViewNode<T, TKey> Empty<T, TKey>(this TableViewNode<T, TKey> table, Func<Node> content)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(content);
        table.SetEmpty(content);
        return table;
    }

    /// <summary>
    /// Sets how many rows can be selected as a tracked condition holds (<c>.Selects(() =&gt; Editing, SelectionMode.Multiple,
    /// SelectionMode.None)</c>). The selection stays when the mode changes, except that a mode that allows fewer keeps fewer.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="when">The tracked condition.</param>
    /// <param name="then">The mode while it holds.</param>
    /// <param name="otherwise">The mode while it does not.</param>
    public static TableViewNode<T, TKey> Selects<T, TKey>(this TableViewNode<T, TKey> table, Func<bool> when, SelectionMode then, SelectionMode otherwise)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(when);
        Binding<bool>.Start(table, when, (n, v) => ((TableViewNode<T, TKey>)n).SelectionKind = v ? then : otherwise);
        return table;
    }

    /// <summary>
    /// Shows the rows in groups, each under a header across the table that expands and collapses it (WinUI's
    /// <c>TableView</c> with a grouped source). The groups come in the order of their first rows in the source; a sort
    /// orders the rows of each group.
    /// </summary>
    /// <remarks>
    /// The arrows stop at the headers: there <c>Enter</c> and <c>Space</c> expand or collapse the group, <c>→</c> expands
    /// and <c>←</c> collapses it. A range and <c>Ctrl</c>+<c>A</c> select rows that show. Call this while the table is
    /// built. The list then measures its rows as it shows them, so the scroll bar's length is an estimate.
    /// </remarks>
    /// <param name="table">The table.</param>
    /// <param name="group">What the rows of a group have in common, such as a status; tracked.</param>
    /// <param name="header">
    /// Creates a group's header content; by default its text and the number of its rows, which
    /// <see cref="TableViewNode{T, TKey}.GroupCount"/> gives.
    /// </param>
    /// <param name="startExpanded">Whether groups show their rows until the user or the application collapses them.</param>
    public static TableViewNode<T, TKey> GroupBy<T, TKey, TGroup>(this TableViewNode<T, TKey> table, Func<T, TGroup> group,
        Func<TGroup, Node>? header = null, bool startExpanded = true)
        where TKey : notnull
        where TGroup : notnull
    {
        ArgumentNullException.ThrowIfNull(group);
        table.SetGrouping(new ItemGrouping<T, TGroup>(group, header), startExpanded);
        return table;
    }

    /// <summary>
    /// Calls a handler when a group has been expanded or collapsed, by the user or with
    /// <see cref="TableViewNode{T, TKey}.ExpandGroup"/> and <see cref="TableViewNode{T, TKey}.CollapseGroup"/>; not for all of them at once.
    /// </summary>
    public static TableViewNode<T, TKey> OnGroupToggled<T, TKey>(this TableViewNode<T, TKey> table, Action<TableViewGroupToggledEventArgs> toggled)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(toggled);
        table.SetGroupToggled(toggled);
        return table;
    }
}
