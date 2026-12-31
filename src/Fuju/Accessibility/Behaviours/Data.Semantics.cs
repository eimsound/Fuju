using Fuju.Accessibility;

namespace Fuju;

// The data controls' semantics: a table is a grid of rows of cells under a row of column
// headers, a tree a tree of items, both virtualised. Counts and positions are those of the whole source, not of the
// rows that exist. A row or item carries a selected state only when its control selects at all: to the adapters an
// element with one, even false, is selectable, and UI Automation's no longer offers it Invoke.

public sealed partial class TableViewSemantics : ISemanticBehaviour
{
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics) =>
        semantics.Role(SemanticRole.Grid).TableSize(RowCount + 1, ColumnCount).Multiselectable(SelectionMode is SelectionMode.Multiple or SelectionMode.Toggle);

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
}

public sealed partial class TableViewRowSemantics : ISemanticBehaviour
{
    // A row's index counts the header row as row 0, as UI Automation's grid does.
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        semantics.Role(SemanticRole.Row).RowIndex(Index + 1).Actions(SemanticActions.Click);
        if (IsSelectable)
            semantics.Selected(IsSelected);
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        if (request.Action != SemanticAction.Click)
            return false;
        Select();
        return true;
    }
}

public sealed partial class TableViewColumnHeaderSemantics : ISemanticBehaviour
{
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        semantics.Role(SemanticRole.ColumnHeader).Cell(0, Column);
        if (_table.HeaderNameOf(Column) is { } name)
            semantics.Name(name); // Other content names the header by the text in it.
        if (IsSortable)
        {
            semantics.Actions(SemanticActions.Click);
            if (SortsDescending is { } descending)
                semantics.Sort(descending ? SortDirection.Descending : SortDirection.Ascending);
        }
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        if (request.Action != SemanticAction.Click || !IsSortable)
            return false;
        Invoke();
        return true;
    }
}

internal partial class TableCell
{
    // A cell has no object of its own: its column is its own, its row and its selection its line's (the row the strip
    // holding it is in). The row's selection is the cell's too: UI Automation's adapter reads selection only on a grid
    // cell, and reads every grid cell as selectable, so a cell without the state would be read "not selected".
    /// <inheritdoc/>
    protected internal override SemanticRole SemanticRoleHint => SemanticRole.GridCell;

    /// <inheritdoc/>
    protected internal override void DescribeSemantics(SemanticsBuilder semantics)
    {
        TableViewRowSemantics? line = null;
        for (Node? node = Parent; node is not null; node = node.Parent)
        {
            if (node is TableLine)
            {
                line = node.InteractionState?.Semantics as TableViewRowSemantics;
                break;
            }
        }

        semantics.Cell(line is null ? 0 : line.Index + 1, Column);
        if (line is { IsSelectable: true })
            semantics.Selected(line.IsSelected);
    }
}

internal sealed partial class TableHeaderRow
{
    // The row of column headers: row 0 of the grid, as ARIA's columnheader needs a row around it.
    /// <inheritdoc/>
    protected internal override SemanticRole SemanticRoleHint => SemanticRole.Row;

    /// <inheritdoc/>
    protected internal override void DescribeSemantics(SemanticsBuilder semantics) => semantics.RowIndex(0);
}

public sealed partial class TreeViewSemantics : ISemanticBehaviour
{
    // The rows do not take the focus: the tree has it and names the current one, which moves without the selection too.
    private Node? ActiveItem => _tree.ActiveRow;

    void ISemanticBehaviour.Describe(SemanticsBuilder semantics) =>
        semantics.Role(SemanticRole.Tree).Multiselectable(SelectionMode is SelectionMode.Multiple or SelectionMode.Toggle)
            .ActiveDescendant(ActiveItem);

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
}

public sealed partial class TreeViewItemSemantics : ISemanticBehaviour
{
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        (int position, int size) = PositionInSet;
        semantics.Role(SemanticRole.TreeItem).Level(Level).PositionInSet(position, size).Busy(IsLoading).Actions(SemanticActions.Click);
        if (IsSelectable)
            semantics.Selected(IsSelected);
        if (IsCheckable)
            semantics.Toggled(IsChecked);
        if (CanExpand)
        {
            bool expanded = IsExpanded;
            semantics.Expanded(expanded).Actions(expanded ? SemanticActions.Collapse : SemanticActions.Expand);
        }
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        switch (request.Action)
        {
            case SemanticAction.Expand:
                SetExpanded(true);
                return true;
            case SemanticAction.Collapse:
                SetExpanded(false);
                return true;
            case SemanticAction.Click:
                Select();
                return true;
            default:
                return false;
        }
    }
}

// A list whose items can be selected is a list box of options (ARIA's listbox; UI Automation's List with Selection, the
// options' SelectionItem; NSAccessibility's list with selected children): the selected state is read only on options and
// the other items the adapters treat as selectable. A list without selection is a plain list of items, which carry no
// selected state at all: an item with one, even false, is selectable to the adapters, and loses Invoke on Windows.
public sealed partial class ListViewSemantics : ISemanticBehaviour
{
    private Node? ActiveItem => _list.ActiveRow;

    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        SelectionMode mode = SelectionMode;
        semantics.Role(mode == SelectionMode.None ? SemanticRole.List : SemanticRole.ListBox).Multiselectable(mode is SelectionMode.Multiple or SelectionMode.Toggle)
            .ActiveDescendant(ActiveItem);
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
}

public sealed partial class ListViewItemSemantics : ISemanticBehaviour
{
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        (int position, int size) = PositionInSet;
        semantics.PositionInSet(position, size).Actions(SemanticActions.Click);
        if (IsSelectable)
            semantics.Role(SemanticRole.ListBoxOption).Selected(IsSelected);
        else
            semantics.Role(SemanticRole.ListItem);
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        if (request.Action != SemanticAction.Click)
            return false;
        Select();
        return true;
    }
}
