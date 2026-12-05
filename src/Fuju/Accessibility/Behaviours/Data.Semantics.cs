using Fuju.Accessibility;

namespace Fuju;

// The data controls' semantics: a table is a grid of rows of cells under column
// headers, a tree a tree of items, both virtualised. Counts and positions are those of the whole source, not of the
// rows that exist.

public sealed partial class TableViewSemantics : ISemanticBehaviour
{
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics) =>
        semantics.Role(SemanticRole.Grid).TableSize(RowCount + 1, ColumnCount).Multiselectable(SelectionMode == SelectionMode.Multiple);

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
}

public sealed partial class TableViewRowSemantics : ISemanticBehaviour
{
    // A row's index counts the header row as row 0, as UI Automation's grid does.
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics) =>
        semantics.Role(SemanticRole.Row).RowIndex(Index + 1).Selected(IsSelected).Actions(SemanticActions.Click);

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
        semantics.Role(SemanticRole.ColumnHeader).Name(Name).Cell(0, Column);
        if (IsSortable)
        {
            semantics.Actions(SemanticActions.Click);
            if (SortsDescending is { } descending)
                semantics.Description(descending ? ControlStrings.Current.SortedDescending : ControlStrings.Current.SortedAscending); // The adapters read no state description.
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
    // A cell has no object of its own: its column is its own, its row its line's.
    /// <inheritdoc/>
    protected internal override SemanticRole SemanticRoleHint => SemanticRole.GridCell;

    /// <inheritdoc/>
    protected internal override void DescribeSemantics(SemanticsBuilder semantics)
    {
        int row = Parent?.InteractionState?.Semantics is TableViewRowSemantics line ? line.Index + 1 : 0;
        semantics.Cell(row, Column);
    }
}

public sealed partial class TreeViewSemantics : ISemanticBehaviour
{
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics) =>
        semantics.Role(SemanticRole.Tree).Multiselectable(SelectionMode == SelectionMode.Multiple);

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
}

public sealed partial class TreeViewItemSemantics : ISemanticBehaviour
{
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        (int position, int size) = PositionInSet;
        semantics.Role(SemanticRole.TreeItem).Level(Level).PositionInSet(position, size).Selected(IsSelected).Busy(IsLoading)
            .Actions(SemanticActions.Click);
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
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        SelectionMode mode = SelectionMode;
        semantics.Role(mode == SelectionMode.None ? SemanticRole.List : SemanticRole.ListBox).Multiselectable(mode == SelectionMode.Multiple);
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
