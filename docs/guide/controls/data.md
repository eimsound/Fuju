# Tables and trees

This page covers the data controls: `TableView`, which shows rows under a header of columns, `GridView`, which shows
tiles, `ListView`, which gives a virtualized list Fluent's item visuals, selection and drag reordering, `TreeView`, which
shows a hierarchy, and `HierarchyList`, the lazy list the tree is built on. All five create nodes only for what is in or near
view, so they stay fast over hundreds of thousands of rows. Read [the lazy list](../layout.md#the-lazy-list) first: these
controls take their rows from a tracked, keyed source in the same way. Every option is shown in the
[gallery](../../../samples/Gallery).

## TableView

`TableView(rows, key, columns)` takes a function that returns the rows, a key that identifies a row across changes, and the
columns. The function is tracked: the table follows a `StateList` it returns, or the state a LINQ query in it reads. A
plain `List<T>`, as in the example, is shown as it is; changing it later does not update the table. A column is
`TableViewColumn(header, cell, width)`; name the row's type in the cell's lambda, which is how the column learns it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsData/Orders.cs#table -->
```csharp
public sealed class Order(int id, string customer, int quantity)
{
    public int Id { get; } = id;
    public string Customer { get; } = customer;
    public int Quantity { get; } = quantity;
}

public sealed partial class Orders(List<Order> all) : Component
{
    [State] public partial IReadOnlySet<int> Selected { get; set; } = new HashSet<int>();
    [State] public partial string Opened { get; set; } = "";

    protected override Node Build() =>
        TableView(() => all, o => o.Id,
                TableViewColumn("Customer", (Order o) => Text(o.Customer), Star)
                    .SortBy(o => o.Customer, StringComparer.CurrentCulture),
                TableViewColumn("Quantity", (Order o) => Text($"{o.Quantity}"), 120)
                    .SortBy(o => o.Quantity)
                    .AlignCells(Align.End))
            .SortRows()
            .Selects(SelectionMode.Multiple, () => Selected, s => Selected = s)
            .OnRowInvoked(o => Opened = o.Customer)
            .Grow();
}
```
<!-- endsnippet -->

The table needs a bounded size: give it `.Grow()` in a column or a fixed size. Its look is WinUI's `TableView` at the
standard density: a 32 px header row, 32 px rows, 1 px grid lines, 12 px of padding at each side of a cell.

**Only visible rows and cells are created.** The rows are a lazy list: a cell's function runs when its row comes into
view, and the row is destroyed, with any state in it, when it leaves. When the columns are wider than the table, it
scrolls across and creates only the cells in view. The header stays at the top. With 100,000 rows, a few dozen rows
exist at a time.

### Columns

- **Width.** A number of logical pixels; `Auto` (the default), as wide as the widest cell created so far and the
  header, growing as wider cells appear and never shrinking; or `Star` and its multiples, a share of the width the other
  columns leave.
- **Resizing.** Dragging a header's end edge (an 8 px grip) resizes its column and makes it a fixed width;
  double-clicking the edge fits the column to the widest cell in view. From the keyboard, `Alt`+`Left` and
  `Alt`+`Right` resize the current column by 8 px, 32 px with `Shift`. `.Resizable(false)` turns it off for a column.
- **Alignment.** `.AlignCells(Align.End)` for numbers.
- **Frozen columns.** `.FrozenColumns(n)` keeps the first `n` columns in place while the others scroll across, as long
  as they leave at least 48 px for the others.
- **Row height.** `.RowHeight(40)` gives every row that height. `.RowHeight(float.NaN)` lets each row be as high as its
  tallest cell, measured as rows are created; scrolling positions are then estimates, as in a list of varied items.
- **Header.** Text, tracked text or any content, as [every label](README.md#labels-content-and-icons) takes it.
  `.ShowsHeader(false)` hides the header row.

Columns can change while the table is open. `.Visible(() => ...)` shows and hides one. To add, remove and rearrange them,
pass a function that returns the columns in place of the columns themselves; it is tracked. Give such columns an id with
`.WithId("name")`: the table keeps each column's width, its sort and the current cell by it, and the rows stay where they
were scrolled to.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsData/Orders.cs#table-columns -->
```csharp
public sealed partial class OrderColumns(List<Order> all, Dictionary<string, float> savedWidths) : Component
{
    [State] public partial bool ShowsQuantity { get; set; } = true;
    [State] public partial string Deleted { get; set; } = "";

    protected override Node Build()
    {
        TableViewNode<Order, int> table = TableView(() => all, o => o.Id,
                TableViewColumn(Slot(() => ShowsQuantity ? "Customer" : "Customer only"), (Order o) => Text(o.Customer), Star)
                    .WithId("customer")
                    .CellContainer((o, cell) => cell.ToolTip($"Order {o.Id}")),
                TableViewColumn(Slot(() => Icon(Glyphs.More), "Quantity"), (Order o) => Text($"{o.Quantity}"), 120)
                    .WithId("quantity")
                    .Visible(() => ShowsQuantity)
                    .ItemContainer(header => header.ToolTip("Quantity")))
            .ReorderColumns()
            .OnColumnResized(e => savedWidths[e.ColumnId!] = e.Width)
            .ItemContainer((o, row) => row.ContextMenu(MenuFlyoutItem("Delete", () => Deleted = o.Customer)))
            .Empty(() => Text("No orders"));
        foreach ((string id, float width) in savedWidths)
            table.SetColumnWidth(table.IndexOfColumn(id), width);
        return table.Grow();
    }
}
```
<!-- endsnippet -->

- **Moving columns.** `.ReorderColumns()` lets the user drag a header to another place, or move it with
  `Control`+`Shift`+`Left` and `Right` (`Command` on macOS). A frozen column stays among the frozen ones. The table moves
  the column and then calls the handler you pass, if any; with a function of columns it only calls the handler, and you
  change what the function reads. `table.MoveColumn(from, to)` moves one from code. A
  screen reader hears where a column the user moved went: "Revenue, Moved to position 2 of 5".
- **Saving widths.** `.OnColumnResized(e => ...)` is called when the user has given a column a width, and
  `table.SetColumnWidth(index, width)` restores it. `table.ColumnWidth(index)` is the width shown;
  `table.ColumnWidthOverride(index)` is the one given, or `NaN` while the column has its declared width.
- **Indices.** A column's index, in these calls and in every event, is its place among all the columns, the hidden ones
  included.

### Rows and cells

`.ItemContainer((order, row) => ...)` on the table applies modifiers to a whole row, and `.CellContainer((order, cell) =>
...)` on a column to a whole cell, the empty space in it included: a tooltip, a context menu, `.Enabled(false)`. A column's
own `.ItemContainer(header => ...)` does the same for its header. The menu key opens the menu of the current cell or else
of its row, and a tooltip shows when the keyboard reaches the cell. The arrows pass over a disabled row.

- `.RowStyle(o => ...)` returns a style for a row by its data, or `null` for the usual one, and is tracked.
- `.AlternatingRows(color)` fills every other row; `.GridLines(TableViewGridLines.Horizontal)` chooses the lines.
- `.Density(TableViewDensity.Compact)` makes the header and rows 24 px high, `Comfortable` 40 px. It and `.GridLines(...)`
  also follow a condition: `.Density(() => Dense, TableViewDensity.Compact, TableViewDensity.Standard)`.
- `.Empty(() => ...)` shows content while there are no rows.
- `.Presenter(...)` replaces how one table is drawn with a `TableViewPresenter` of yours: the selection, the lines, the
  mark on the current cell. A design does so for every table through `Design.Tables`.

### Groups

`.GroupBy(o => ...)` shows the rows in groups under headers across the table. The groups come in the order of their first
rows in the source, and a sort orders the rows within each. A second argument creates a header's content.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsData/Orders.cs#table-groups -->
```csharp
public sealed class OrdersByCustomer(List<Order> all) : Component
{
    protected override Node Build() =>
        TableView(() => all, o => o.Id,
                TableViewColumn("Order", (Order o) => Text($"{o.Id}"), Star),
                TableViewColumn("Quantity", (Order o) => Text($"{o.Quantity}"), 120).SortBy(o => o.Quantity))
            .SortRows()
            .GroupBy(o => o.Customer)
            .Grow();
}
```
<!-- endsnippet -->

A click on a header collapses or expands its group. From the keyboard the arrows stop at the headers, where `Enter` and
`Space` do the same, `Right` expands and `Left` collapses. In code, use `ExpandGroup`, `CollapseGroup`,
`ExpandAllGroups` and `CollapseAllGroups`; `.OnGroupToggled(e => ...)` reports a change. Ranges go on from one group to
the next, and like `Control`+`A` they select only rows that show. As with rows of varied height, scrolling positions are estimates.

### Sorting

A click on a sortable column's header cycles it ascending, descending and unsorted; with `Shift` held, it adds the
column to the sort instead of replacing it. The sort is a `TableViewSort`: the columns sorted by, in order, each ascending or
descending. Who orders the rows is your choice:

- `.SortRows()`: the table sorts the rows in memory by the columns' `SortBy` keys. The sort is stable, so equal rows
  keep the source's order. `.SortRows(() => Sort, s => Sort = s)` does the same with the sort in your state.
- `.Sort(() => Sort, s => Sort = s)`: the table only reports the requested sort and shows whatever `Sort` holds; you
  order the rows your source returns, for example in a database query. Mark such columns `.Sortable()` instead of giving
  them a key.

`table.CurrentSort` is the sort shown, and `table.Rows` the list of rows in their shown order.

`.OnColumnMenu(e => ...)` is called when the user asks for a column's menu: the menu key or `Shift`+`F10` on a header,
or a secondary click or a long press on one (`e.ByKeyboard` tells which). Show your own flyout or menu anchored to
`e.Header`.

## GridView

`GridView(items, key, template)` shows items as tiles of one size, as many to a row as fit, and creates only those in
view.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsData/Orders.cs#gridview -->
```csharp
public sealed record Photo(int Id, string Name, DateOnly Day);

public sealed partial class Album(StateList<Photo> photos) : Component
{
    [State] public partial float Zoom { get; set; } = 1;
    [State] public partial bool Choosing { get; set; }
    [State] public partial string Opened { get; set; } = "";

    protected override Node Build() =>
        GridView(() => photos, p => p.Id, p => Text(p.Name), onItemInvoked: p => Opened = p.Name)
            .ItemSize(() => new Size(160 * Zoom, 120 * Zoom))
            .Selects(() => Choosing, SelectionMode.Multiple, SelectionMode.None)
            .GroupBy(p => p.Day, day => Text($"{day:D}"))
            .ItemContainer((p, tile) => tile
                .ToolTip(p.Name)
                .ContextMenu(MenuFlyoutItem("Delete", () => photos.Remove(p))))
            .TypeAheadText(p => p.Name)
            .Grow();
}
```
<!-- endsnippet -->

- **Size.** `.ItemSize(width, height)` and `.ItemSpacing(gap)` set the tiles' size and the gap between them; both also take
  a function. The tiles stay, with the selection, when these change.
- **Groups.** `.GroupBy(key, header)` puts the items under headers that span the grid. The header of the group at the top
  stays there while its items scroll. The arrows and ranges go from one group to the next.
- **Tiles.** `.ItemContainer((item, tile) => ...)` applies modifiers to a whole tile, such as a tooltip, a context menu or
  `.Enabled(false)`. The menu key opens the menu of the tile the keyboard is on, wherever it was attached: to the tile or
  to what the template made.
- **Look.** `.ItemStyle((item, selected) => ...)` returns a tile's style, or `null` for the usual one.
  `.ShowsCheckmark(false)` leaves out the mark on selected tiles, and `.Presenter(...)` replaces both with a
  `GridViewPresenter`. A design does so for every grid through `Design.Grids`.
- **Header and footer.** `.Header(...)` and `.Footer(...)` show content above and below the tiles that scrolls with them.
- **Order.** `.OnReorder(e => ...)` lets the user drag tiles to other places, as in a list view: move the item, or all of
  `e.Items` when several are selected, in your state. `Alt`+`Shift` and an arrow does the same from the keyboard, one
  place at a time, without a change to the handler. A grouped grid does not reorder. `.DragItems(...)` lets tiles be
  [dragged out](#dragging-items-out-and-dropping-between-them).
- **Position.** `grid.ScrollToItem(key)` brings an item into view, `grid.MoveCurrent(key)` also puts the keyboard on it,
  and `grid.CurrentItem` says which one it is on. `grid.Scroll` is the scroll view, for saving and restoring its offset.

`Left` and `Right` move through the tiles, `Up` and `Down` a row, `Page Up` and `Page Down` a viewport, `Home` and `End` to
the first and last one. `Enter` or a double click invokes a tile. With `.TypeAheadText(...)`, letters move to the next item
whose text starts with what was typed.

## ListView

`ListView(items, key, content, orientation)` builds a virtualized, Fluent-styled list on the lazy `List`: each row gets
WinUI's `ListViewItem` backplate and accent selection pill (vertical by default, or along the horizontal axis with
`Orientation.Horizontal`). `.ItemHeight(...)` overrides the 40 px default row height (pass `float.NaN` for content-sized
rows), `.OnItemInvoked(...)` handles clicks and `Enter`, `.TypeAheadText(...)` chooses the text matched by typing, and
`.OnReorder(reorder, canDrag, canDrop)` enables drag-and-drop reordering with an insertion indicator line. Holding a drag
near an end scrolls the list. When the dragged item is one of several selected ones, `Items` holds them all and
`ItemsTargetIndex` says where they go once they are removed; `Item`, `SourceIndex` and `TargetIndex` are always the
dragged item's alone.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsData/Orders.cs#listview -->
```csharp
public sealed partial class Playlist(StateList<string> tracks) : Component
{
    [State] public partial IReadOnlySet<string> Selected { get; set; } = new HashSet<string>();
    [State] public partial string Playing { get; set; } = "";

    protected override Node Build() =>
        ListView(() => tracks, t => t, t => Text(t))
            .Selects(SelectionMode.Multiple, () => Selected, s => Selected = s)
            .OnItemInvoked(t => Playing = t)
            .OnReorder(e =>
            {
                tracks.RemoveAt(e.SourceIndex);
                tracks.Insert(e.TargetIndex, e.Item);
            })
            .Grow();
}
```
<!-- endsnippet -->

### Rows, headers and groups

`.ItemContainer((item, row) => ...)` reaches each whole row with any modifier, as
[elsewhere](README.md#one-items-container): a context menu, which the menu key and `Shift`+`F10` open for the current
row, a tooltip, a test identifier, a drag of its own (in place of reordering), or `.Enter(...)` and `.Exit(...)` for rows
inserted and removed. `.ItemEnabled(...)` says which items can be used; clicks, the keyboard and `Control`+`A` pass over the
others. Say it there rather than with `.Enabled(...)` on the row, since a row out of view does not exist to be asked.

`.Header(...)` and `.Footer(...)` take a [text or any content](README.md#labels-content-and-icons) that scrolls before the
first item and after the last; a `List` has them too. `.GroupHeaders(...)` makes items of the source headers of the groups
they start: pinned while their group scrolls, and not selected, reached or counted.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsData/Rows.cs#row-container -->
```csharp
public sealed partial class Contacts(StateList<Contact> contacts) : Component
{
    [State] public partial string Filter { get; set; } = "";

    protected override Node Build() =>
        ListView(() => contacts.Where(c => c.IsHeader || c.Name.Contains(Filter)), c => c.Name, c => Text(c.Name))
            .Header(Slot(() => TextField(() => Filter, t => Filter = t)))
            .GroupHeaders(c => c.IsHeader)
            .ItemEnabled(c => !c.IsBlocked)
            .ItemContainer((c, row) =>
            {
                if (!c.IsHeader)
                    row.TestId(c.Name).ContextMenu(MenuFlyoutItem("Remove", () => contacts.Remove(c)));
            })
            .Grow();
}
```
<!-- endsnippet -->

Rows in view slide to their new places when items are inserted, removed or put in another order, new ones fade in and
removed ones fade out, as in WinUI, and so do the tiles of a `GridView`. `.ItemMotion(...)` sets another motion, and
`.ItemMotion(null)` has every item in its place at once; `.Enter(...)` and `.Exit(...)` on the item's container replace the fades. A plain
`List` moves its rows only when given one. Nothing slides under reduced motion or while the list scrolls.

### Dragging items out and dropping between them

`.DragItems(content, ended)` lets the items of a list view, a `List`, a grid, a table, a tree or a `HierarchyList` be dragged
to another control, window or application. `content` is given every item the drag takes: the selected ones, in order, when
the one under the pointer is one of several, else that one alone (in a tree, those that have a row). `ended` is given them again with what the drop did, so that a move can
take them out of your state. With `.OnReorder(...)` as well, one drag does both; a drop that only changes the order ends as
one that nothing took.

`DropBetween(container, format, drop)` takes drops between the children of any container: a column of cards, a wrap of
photos, or a list, whose `e.Index` counts all of its items. A line marks the place, and what scrolls does so while the
drag is held near an end. Each lane of this board does both:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsData/Rows.cs#drag-items -->
```csharp
public sealed class Board(StateList<Card> cards) : Component
{
    private static readonly DataFormat s_cards = DataFormat.Custom("com.example.cards");

    protected override Node Build() =>
        Row(Lane("To do"), Lane("Done")).Gap(12).AlignItems(Align.Stretch);

    private Node Lane(string name) =>
        DropBetween(
                ListView(() => cards.Where(c => c.Column == name), c => c.Title, c => Text(c.Title))
                    .Selects(SelectionMode.Multiple)
                    .DragItems(items => new DragContent { Text = () => string.Join("\n", items.Select(c => c.Title)) }
                        .Add(s_cards, () => items)),
                s_cards, e => Move((IReadOnlyList<Card>)e.Drop.Data.GetLocal(s_cards)!, name, e.Index))
            .Grow();

    private void Move(IReadOnlyList<Card> moved, string column, int index)
    {
        List<Card> lane = [.. cards.Where(c => c.Column == column)];
        Card? next = lane.Skip(index).FirstOrDefault(c => !moved.Contains(c)); // What they go before.
        foreach (Card card in moved)
            cards.Remove(card);
        int at = next is null ? cards.Count : cards.IndexOf(next);
        cards.InsertRange(at, moved.Select(c => c with { Column = column }));
    }
}
```
<!-- endsnippet -->

### Another look

`.ItemPresenter(...)` draws the rows of a list view or a tree another way, while the control keeps what they do. A
`ListPresenter` has a small member for each value (the margin, the style, whether the selection indicator shows) and
`Item(item, content)` and `TreeItem(item, content)` for a row built from scratch; the row's state is tracked. A
[design](../styling.md) sets it for every list with `Design.Lists`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsData/Rows.cs#list-presenter -->
```csharp
public sealed class PillRows : ListPresenter
{
    private static readonly Style s_plain = new Style().CornerRadius(12).Hover(s => s.Background(ThemeColors.HoverFill));
    private static readonly Style s_chosen = new Style().CornerRadius(12).Background(ThemeColors.Accent).Foreground(ThemeColors.OnAccent);

    public override bool ShowsSelectionIndicator => false;
    public override Edges ItemMargin(Orientation orientation) => new(8, 1, 8, 1);
    public override Style ItemStyle(ListItemContext item) => item.IsSelected ? s_chosen : s_plain;
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsData/Rows.cs#list-presenter-use -->
```csharp
ListView(() => Mailboxes, m => m, m => Text(m)).ItemPresenter(new PillRows())
```
<!-- endsnippet -->

## TreeView

`TreeView(roots, key, children, content)` shows a keyed hierarchy as WinUI's `TreeView` does. Keys must be unique in the whole
tree; selection and expansion are by key. `children` returns an item's children (or `null`) and is read only for
expanded items, so a collapsed folder is never asked for its contents.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsData/Folders.cs#tree -->
```csharp
public sealed class Folder(string path, params Folder[] children)
{
    public string Path { get; } = path;
    public string Name => Path[(Path.LastIndexOf('/') + 1)..];
    public Folder[] Children { get; } = children;
}

public sealed partial class FolderTree(Folder[] roots) : Component
{
    [State] public partial string Opened { get; set; } = "";

    protected override Node Build() =>
        TreeView(() => roots, f => f.Path, f => f.Children, f => Text(f.Name))
            .TypeAheadText(f => f.Name)
            .OnItemInvoked(f => Opened = f.Path)
            .Grow();
}
```
<!-- endsnippet -->

Rows are 32 px high (`.ItemHeight(...)` sets another height, or `float.NaN` for rows as high as their content) with 16 px
of indentation per level and a chevron for items that have children. Like the table,
the tree creates rows only for what is in view: it is a lazy list of the visible rows. Every item starts collapsed;
the tree keeps the expansion, or `.Expanded(item => isOpen, (item, open) => ...)` binds it to your state. `Rows` gives
the list of visible rows, with `SetExpanded(item, open)`, `ExpandAll(item)` and `IsExpanded(item)` for code.

`.OnItemInvoked(...)` runs on a click or `Enter`. `.TypeAheadText(...)` is the text that typing matches (the item's
`ToString()` otherwise). `hasChildren` (an optional last argument) says whether an item can be expanded when that is
cheaper to know than its children. `.OnReorder(e => ...)` enables drag-and-drop reordering within the tree, reporting
`SourceParent`/`SourceIndex`, `Target`, `Position` (`Before`, `After` or `Into`), and post-removal `TargetParent` and
`TargetIndex`, with optional `canDrag` and `canDrop` predicates. Holding a drag over a collapsed item for a second expands
it, and near an end scrolls; a dragged selection is in `Items` and `ItemsTargetIndex`, as in a list view.
`.ItemContainer(...)`, `.ItemEnabled(...)` and `.ItemPresenter(...)` are the list view's.

In `SelectionMode.Toggle` the check boxes go with those under them, as in WinUI: checking an item checks everything under
it, it is checked once all of its children are, and it shows a dash while only some are. Since the tree reads the children
of expanded items only, a key in `SelectedKeys` stands for everything under its item: children read later are checked with
it, and unchecking one replaces the parent's key by those of the other children. `.CascadeSelection(false)` has each item
selected on its own.

### Children loaded asynchronously

Pass a function that returns a task instead of the children, and they are loaded the first time an item is expanded:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsData/Folders.cs#tree-async -->
```csharp
public sealed class RemoteFolders(Func<string, CancellationToken, Task<IEnumerable<string>>> listFolder) : Component
{
    protected override Node Build() =>
        TreeView(() => ["/"], path => path, listFolder, path => Text(path), hasChildren: path => path.EndsWith('/'))
            .Grow();
}
```
<!-- endsnippet -->

While a load runs, a row with a progress ring stands under the item. The function's awaits resume on the UI thread, and
its token is cancelled when the tree goes. Loaded children are kept: collapsing and expanding again does not load
them again; `tree.Rows.Reload(item)` does. `.LoadingContent(item => ...)` puts something else under the item meanwhile. A
failed load collapses the item and calls `.OnLoadFailed((item, error) => ...)`, or without it the application's handler
of unobserved errors. Without `hasChildren`, every item shows a chevron until it is loaded.

## HierarchyList

`HierarchyList(roots, key, children, template)` is the lazy list the tree is built on, for a hierarchy shown your own
way. It flattens the hierarchy to its visible rows (the roots and, under each expanded item, its children) and creates
nodes only for the rows in view. The template receives a `HierarchyEntry` with the `Item` and its `Depth`. As with
the tree, the list keeps the expansion itself unless `.Expanded(isExpanded, setExpanded)` binds it to your state.
`TreeChevron(isExpanded, canExpand, toggle)` is the tree's chevron for such rows: it points to the end edge or down,
mirrored in right-to-left layout, and keeps its place without a glyph where the item cannot expand. With `toggle`, a
press on it expands or collapses without clicking the row; without, the press is the row's.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsData/Folders.cs#hierarchy-list -->
```csharp
public sealed class Outline(Folder[] roots) : Component
{
    public StateList<string> OpenPaths { get; } = [];

    protected override Node Build()
    {
        return HierarchyList(() => roots, f => f.Path, f => f.Children,
                row => Row(
                        TreeChevron(() => OpenPaths.Contains(row.Item.Path), () => row.Item.Children.Length > 0).Width(20).Height(20),
                        Text(row.Item.Name))
                    .Padding(start: 16 * row.Depth)
                    .Clickable(() => Toggle(row.Item.Path)))
            .Expanded(f => OpenPaths.Contains(f.Path), (f, _) => Toggle(f.Path))
            .Grow();
    }

    private void Toggle(string path)
    {
        if (!OpenPaths.Remove(path))
            OpenPaths.Add(path);
    }
}
```
<!-- endsnippet -->

It has no look of its own, and no selection or keyboard until `.ItemNavigation(...)`
[gives it a tree's](#selection-and-the-keyboard-for-rows-of-your-own); `.OnReorder(...)` is the tree's as well. Expanding or collapsing an item inserts or removes its descendants'
rows in one step, whatever the size of the whole hierarchy. It has the same asynchronous form as the tree, with a
placeholder row (`HierarchyEntry.IsPlaceholder`) under an item whose children are loading.

## Selection

The table, the grid view, the list view and the tree select by key. `.Selects(mode)` sets how many items can be selected, the control keeping the
selection; `.Selects(mode, () => Selected, s => Selected = s)` binds it to an `IReadOnlySet<TKey>` in your state. Every
change writes a new set, so an ordinary state property holds it. `SelectedKeys` reads it either way. For one item at most,
they all bind its key alone as well, `null` for none:
`.Selects(() => Chosen, k => Chosen = k)`, with `Chosen` a `string?` for `string` keys and an `int?` for `int` keys.

| `SelectionMode` | Behaviour |
|---|---|
| `None` | clicks and keys move the current item only |
| `Single` (the default) | a click, `Space` or moving with the arrows selects the item; `Control` (`Command` on macOS) with a click or `Space` deselects it |
| `Multiple` | a click or an arrow selects one item; `Control` (`Command` on macOS) with a click or `Space` adds or removes one, and with the arrows moves without selecting; `Shift` selects the range from the last item selected without it; `Control`+`A` selects everything |
| `Toggle` | for touch: a click or `Space` adds or removes one item, the arrows only move, `Shift` adds the range. Rows of a list view and a tree show a check box unless `.CheckBoxes(false)`; those of a table and a grid show none |

## Keyboard

Each control is one `Tab` stop with a current item (the table: a current cell). Left and right are mirrored in
right-to-left layout.

| Keys | TableView | ListView | TreeView |
|---|---|---|---|
| `Up`, `Down` | the previous or next row; `Up` from the first row reaches the header | the previous or next item (vertical) | the previous or next row |
| `Left`, `Right` | the previous or next cell | the previous or next item (horizontal) | `Right` expands a collapsed item or moves to its first child; `Left` collapses an expanded item or moves to its parent |
| `Home`, `End` | the row's first or last cell; with `Control`, the first or last row | the first or last item | the first or last row |
| `Page Up`, `Page Down` | a viewport up or down | the same | the same |
| `Enter` | invokes the row; on a header, sorts | invokes the item | invokes the item |
| `Space` | selects; on a header, sorts | selects | selects |
| `*` | | | expands every sibling of the current item |
| `Alt`+`Shift` and an arrow | | with `.OnReorder(...)`, moves the item, and the others selected with it, one place back or on | with `.OnReorder(...)`, collapses the item and moves it one place back or on among its siblings |
| letters | | the next item whose text starts with what was typed within a second | the next item whose text starts with what was typed within a second |

The tree's `Left` and `Right` are WinUI's; `*` and type-ahead come from the WAI-ARIA tree pattern, since WinUI's tree
has neither. Once an item is at its new place, moved with the keyboard or dragged, a screen reader hears where it went.
Typing follows WinUI's combo box everywhere: characters add up, a repeated one too, so `m` twice looks for
"mm"; leading spaces of a text do not count, and `Space` goes on with a text being typed. Screen readers see a grid with row and column counts and a tree with each item's level and position.

### Selection and the keyboard for rows of your own

A `List`, a `HierarchyList` or a `For` whose rows are your own gets all of this from an `ItemNavigator`: one `Tab` stop, the
keys above, the selection modes, and the roles and states of the list and its items. The rows read it for their look.
The current row has the `.FocusVisible(...)` state while the keyboard is on the list, although the list keeps the focus.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsData/Rows.cs#item-navigation -->
```csharp
public sealed partial class Sidebar(string[] places) : Component
{
    private readonly ItemNavigator<string> _navigator = new();

    [State] public partial string Opened { get; set; } = "";

    protected override Node Build() =>
        List(() => places, p => p, p => Text(p).Padding(12, 8)
                .Background(() => _navigator.IsSelected(p) ? ThemeColors.PressedFill : ThemeColors.WindowBackground)
                .FocusVisible(s => s.FocusVisual()))
            .ItemNavigation(_navigator, invoked: p => Opened = p)
            .Grow();
}
```
<!-- endsnippet -->

For a `For`, the container takes the focus, and the arrows go to the nearest item that way, however the items lie:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsData/Rows.cs#item-navigation-for -->
```csharp
public sealed class Tags(string[] tags) : Component
{
    public ItemNavigator<string> Navigator { get; } = new(SelectionMode.Toggle);

    protected override Node Build()
    {
        ForNode<string, string> items = For(() => tags, t => t, t => Text(() => Navigator.IsSelected(t) ? "✓ " + t : t).Padding(8, 4));
        return Wrap(items).Gap(8).ItemNavigation(Navigator, items);
    }
}
```
<!-- endsnippet -->

The navigator keeps the selection, or is given your state as `.Selects(...)` is; `list.Navigator` is a list view's own. A
control with an arrangement the core does not know derives an `ItemSource` (what the items are, and which lies where),
attaches the navigator to itself with it, and passes each item's node to `AttachItem`. `TypeAhead` is the search by typing
alone, for a control with a keyboard of its own.

## SemanticZoom

`SemanticZoom(zoomedInView, zoomedOutView)` keeps both views of a grouped collection mounted so scroll state is
preserved, and switches between the item list and group index via two-finger touch pinch, `Control`/`Command` + wheel,
keyboard (`Control`/`Command` + `-`/`+`, `Escape` when zoomed out), clickable group headers (`ZoomOut`/`ZoomIn`), or the
bottom-end toggle button (`.ShowsZoomToggle(false)` leaves it out).

`ZoomOut(group)` and `ZoomIn(group)` name the group a switch is about. A pinch, the wheel, a shortcut and the toggle
button name none, so `.GroupAt(...)` asks the view being left, from where the pointer is or what has focus. Scroll the
view being shown to the group in `.OnViewChanged(...)`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsData/Orders.cs#semantic-zoom -->
```csharp
public sealed class GroupedContacts : Component
{
    private static readonly (string Letter, string[] Members)[] Groups =
    [
        ("A", ["Aaron", "Alice", "Amber"]),
        ("B", ["Bella", "Ben", "Brian"]),
        ("C", ["Caleb", "Clara", "Colin"]),
    ];

    protected override Node Build()
    {
        ScrollViewNode scroller = null!;
        var anchors = new Dictionary<string, Node>();

        return SemanticZoom(
                zoom =>
                {
                    var rows = Column().Gap(4).Padding(12).AlignItems(Align.Stretch);
                    foreach ((string letter, string[] members) in Groups)
                    {
                        string key = letter;
                        Node header = Row(Text($"Group {key}"))
                            .Style(SemanticZoomStyles.GroupHeader)
                            .Clickable(() => zoom.ZoomOut(key));
                        anchors[key] = header;
                        rows.Add(header);
                        foreach (string member in members)
                            rows.Add(Text(member).Padding(new Insets(12, 6)));
                    }

                    return scroller = ScrollView(rows).Grow();
                },
                zoom =>
                {
                    var tiles = Wrap().Gap(8).Padding(12);
                    foreach ((string letter, _) in Groups)
                    {
                        string key = letter;
                        tiles.Add(
                            Row(Text(key))
                                .Width(56)
                                .Height(48)
                                .AlignItems(Align.Center)
                                .Justify(Justify.Center)
                                .Style(SemanticZoomStyles.GroupTile)
                                .Clickable(() => zoom.ZoomIn(key)));
                    }

                    return tiles;
                })
            .GroupAt(request =>
            {
                if (!request.IsSourceZoomedInView)
                    return null;
                // The group of the last header at or above where the user is.
                float y = scroller.PointToWindow(request.Position ?? default).Y;
                return Groups.LastOrDefault(g => anchors[g.Letter].BoundsInWindow.Y <= y).Letter;
            })
            .OnViewChanged(e =>
            {
                if (!e.IsSourceZoomedInView && e.Group is string key && anchors.TryGetValue(key, out Node? header))
                    scroller.ScrollIntoView(header, ScrollAlignment.Start);
            })
            .Grow();
    }
}
```
<!-- endsnippet -->

Next: [containers](containers.md), [popups, menus and dialogs](overlays.md).
