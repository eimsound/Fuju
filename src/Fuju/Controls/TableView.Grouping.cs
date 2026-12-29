using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>What a table reports when a group has been expanded or collapsed; see <c>.OnGroupToggled(…)</c>.</summary>
public sealed class TableViewGroupToggledEventArgs
{
    internal TableViewGroupToggledEventArgs(object group, bool isExpanded)
    {
        Group = group;
        IsExpanded = isExpanded;
    }

    /// <summary>What the group's rows have in common: the value the <c>.GroupBy(…)</c> function returned for them.</summary>
    public object Group { get; }

    /// <summary>Whether the group's rows show now.</summary>
    public bool IsExpanded { get; }
}

public sealed partial class TableViewNode<T, TKey>
{
    // The rows' groups in the order shown, and where each begins in the list. The list holds the rows of the expanded
    // groups and the first row of each collapsed one, whose node shows the group's header alone.
    private readonly List<ItemGroup> _groups = [];
    private readonly List<int> _groupStarts = [];
    private readonly Dictionary<object, int> _groupByKey = [];
    private readonly List<T> _groupedRows = [];
    private readonly List<T> _shownRows = [];
    private readonly List<int> _rowIndices = []; // The list's indices that show a row, for ranges.
    private ItemGrouping<T>? _grouping;
    private bool _groupsStartCollapsed;
    private readonly HashSet<object> _toggledGroups = []; // Those that are not as groups start.
    private int _groupingVersion;
    private int _groupsVersion;
    private bool _groupCurrent; // Whether the current row's group header is what the keyboard is on.
    private Action<TableViewGroupToggledEventArgs>? _groupToggled;

    internal void SetGrouping(ItemGrouping<T> grouping, bool startExpanded)
    {
        if (_grouping is null && _list.MaterializedCount > 0)
            throw new InvalidOperationException("Group a table's rows before it is shown.");
        _grouping = grouping;
        _groupsStartCollapsed = !startExpanded;
        _toggledGroups.Clear();
        ApplyRowExtent();
        Set(ref _groupingVersion, _groupingVersion + 1);
    }

    internal void SetGroupToggled(Action<TableViewGroupToggledEventArgs> toggled) => _groupToggled = toggled;

    /// <summary>Whether a group's rows show; tracked.</summary>
    /// <param name="group">The value the <c>.GroupBy(…)</c> function returns for its rows.</param>
    public bool IsGroupExpanded(object group)
    {
        ArgumentNullException.ThrowIfNull(group);
        Get(ref _groupingVersion);
        return _groupsStartCollapsed == _toggledGroups.Contains(group);
    }

    /// <summary>How many rows a group has, shown or not; 0 for one that is not there. Tracked.</summary>
    /// <param name="group">The value the <c>.GroupBy(…)</c> function returns for its rows.</param>
    public int GroupCount(object group)
    {
        ArgumentNullException.ThrowIfNull(group);
        Get(ref _groupsVersion);
        return _groupByKey.TryGetValue(group, out int g) ? _groups[g].Count : 0;
    }

    /// <summary>Shows a group's rows.</summary>
    /// <param name="group">The value the <c>.GroupBy(…)</c> function returns for its rows.</param>
    public void ExpandGroup(object group) => SetExpanded(group, true);

    /// <summary>Hides a group's rows, leaving its header. They stay selected.</summary>
    /// <param name="group">The value the <c>.GroupBy(…)</c> function returns for its rows.</param>
    public void CollapseGroup(object group) => SetExpanded(group, false);

    /// <summary>Shows the rows of every group, also of those yet to come.</summary>
    public void ExpandAllGroups() => SetAll(collapsed: false);

    /// <summary>Hides the rows of every group, also of those yet to come.</summary>
    public void CollapseAllGroups() => SetAll(collapsed: true);

    private void SetAll(bool collapsed)
    {
        if (collapsed)
        {
            // The keyboard goes to the header of the group it is in.
            if (_grouping is not null && CurrentIndex is >= 0 and int index)
                GoToGroup(_groups[GroupAt(index)].Key);
        }

        _groupsStartCollapsed = collapsed;
        _toggledGroups.Clear();
        Set(ref _groupingVersion, _groupingVersion + 1);
    }

    private void SetExpanded(object group, bool expanded)
    {
        ArgumentNullException.ThrowIfNull(group);
        if (_grouping is null)
            throw new InvalidOperationException("The table's rows are not grouped.");
        if (Reactive.Untracked(() => IsGroupExpanded(group)) == expanded)
            return;
        if (!expanded && CurrentIndex is >= 0 and int index && _groups[GroupAt(index)].Key.Equals(group))
            GoToGroup(group);
        if (expanded == _groupsStartCollapsed)
            _toggledGroups.Add(group);
        else
            _toggledGroups.Remove(group);
        Set(ref _groupingVersion, _groupingVersion + 1);
        _groupToggled?.Invoke(new TableViewGroupToggledEventArgs(group, expanded));
    }

    internal override void ToggleGroup(object group) => SetExpanded(group, !Reactive.Untracked(() => IsGroupExpanded(group)));

    internal override bool IsGroupOpen(object group) => IsGroupExpanded(group);

    /// <summary>Puts the keyboard on a group's header.</summary>
    internal override void GoToGroup(object group)
    {
        if (!_groupByKey.TryGetValue(group, out int g))
            return;
        SetCurrent(_key(_list[_groupStarts[g]]), _currentColumn, header: false);
        _groupCurrent = true;
    }

    /// <summary>Puts the rows of each group together, those of a collapsed one left out but for its first.</summary>
    private IEnumerable<T> Grouped(ItemGrouping<T> grouping)
    {
        List<T> rows = _groupedRows;
        CopyRows(_source(), rows);
        grouping.Arrange(rows, _groups);

        // The groups stay in the source's order; a sort orders the rows of each.
        IEnumerable<T> ordered = Ordered(rows);
        if (!ReferenceEquals(ordered, rows))
        {
            CopyRows(ordered, rows);
            grouping.Arrange(rows, _groups, keepOrder: true);
        }

        _groupStarts.Clear();
        _groupByKey.Clear();
        _shownRows.Clear();
        _rowIndices.Clear();
        for (int g = 0; g < _groups.Count; g++)
        {
            ItemGroup group = _groups[g];
            _groupByKey.Add(group.Key, g);
            _groupStarts.Add(_shownRows.Count);
            bool expanded = IsGroupExpanded(group.Key);
            for (int i = 0; i < (expanded ? group.Count : 1); i++)
            {
                if (expanded)
                    _rowIndices.Add(_shownRows.Count);
                _shownRows.Add(rows[group.Start + i]);
            }
        }

        rows.Clear();
        Set(ref _groupsVersion, _groupsVersion + 1);
        return _shownRows;
    }

    /// <summary>The group a row of the list is in.</summary>
    private int GroupAt(int index)
    {
        int g = _groupStarts.BinarySearch(index);
        return g >= 0 ? g : ~g - 1;
    }

    private bool StartsGroup(int index) => _grouping is not null && _groupStarts.BinarySearch(index) >= 0;

    /// <summary>Whether a place in the list shows a group's header and no row.</summary>
    private bool IsHeaderOnly(int index) => _grouping is not null && (uint)index < (uint)_list.Count && _rowIndices.BinarySearch(index) < 0;

    /// <summary>Whether the keyboard is on the header of the current row's group.</summary>
    private bool OnGroupHeader(int index) => index >= 0 && StartsGroup(index) && (_groupCurrent || IsHeaderOnly(index));

    /// <summary>The group whose header the list's row with a key shows, or null; tracked.</summary>
    internal override object? GroupStartingAt(object row)
    {
        Get(ref _groupsVersion);
        int index = _list.IndexOf(_key((T)row));
        return index >= 0 && _groupStarts.BinarySearch(index) is >= 0 and int g ? _groups[g].Key : null;
    }

    internal override bool IsGroupFocused(object group)
    {
        Get(ref _currentVersion);
        Get(ref _groupsVersion);
        return _hasCurrent && !_headerCurrent && _focusVisible && CurrentIndex is >= 0 and int index && OnGroupHeader(index)
            && _groups[GroupAt(index)].Key.Equals(group);
    }

    internal override Node CreateGroupHeader(object group) => _grouping!.HasHeader
        ? _grouping.Header(group)
        : UI.Row(_grouping.Header(group),
                UI.Text(() => "(" + GroupCount(group).ToString(System.Globalization.CultureInfo.CurrentCulture) + ")").Opacity(0.7f)) // Source: TableView_themeresources.xaml, TableViewGroupHeaderCountOpacity (0.7).
            .Gap(8) // Source: TableView.xaml, the group header's count is 8 px after its text.
            .AlignItems(Align.Center);

    internal override float GroupExtent => DensityHeight;

    internal override float RowExtentNow => _rowHeight;

    // ---- The keyboard ----

    /// <summary>Handles a key while the rows are grouped; false leaves it to the table's rows.</summary>
    private bool OnGroupedKey(Key key, int index, int column, bool shift, bool control, bool rtl)
    {
        bool onGroup = OnGroupHeader(index);
        switch (key.Named)
        {
            case NamedKey.ArrowUp:
            case NamedKey.ArrowDown:
                bool down = key.Named == NamedKey.ArrowDown;
                if (!down && index == 0 && onGroup && !shift && !control && _showsHeader)
                {
                    SetCurrent(_currentKey, column, header: true);
                    return true;
                }

                int to = index;
                bool toGroup = onGroup;
                do
                {
                    if (down && toGroup && !IsHeaderOnly(to))
                    {
                        toGroup = false;
                    }
                    else if (!down && !toGroup && StartsGroup(to))
                    {
                        toGroup = true;
                    }
                    else
                    {
                        to += down ? 1 : -1;
                        toGroup = down ? StartsGroup(to) : IsHeaderOnly(to);
                    }

                    if ((uint)to >= (uint)_list.Count)
                        return true;
                }
                while (!toGroup && !IsRowEnabled(to));

                if (toGroup)
                    ShowGroupCurrent(to, column);
                else
                    MoveTo(to, column, shift, control);
                return true;
        }

        if (!onGroup)
            return false;
        object group = _groups[GroupAt(index)].Key;
        switch (key.Named)
        {
            case NamedKey.ArrowLeft:
            case NamedKey.ArrowRight:
                SetExpanded(group, (key.Named == NamedKey.ArrowRight) != rtl);
                return true;
            case NamedKey.Enter:
                ToggleGroup(group);
                return true;
            default:
                if (key != Key.Space)
                    return false;
                ToggleGroup(group);
                return true;
        }
    }

    private void ShowGroupCurrent(int index, int column)
    {
        SetCurrent(_key(_list[index]), column, header: false);
        _groupCurrent = true;
        _list.ScrollToIndex(index, ScrollAlignment.Nearest);
    }

    /// <summary>Puts the keyboard at a place in the list: on the header of the group that begins there, else on its row.</summary>
    private void ShowRowOrGroup(int index, int column)
    {
        if (StartsGroup(index))
            ShowGroupCurrent(index, column);
        else
            MoveTo(index, column, false, false);
    }

    // ---- Ranges: over the rows shown, which are all the list's when nothing is collapsed ----

    private int SelectableCount => _grouping is null ? _list.Count : _rowIndices.Count;

    private TKey SelectableKeyAt(int index) => _key(_list[_grouping is null ? index : _rowIndices[index]]);

    private int SelectableIndex(int listIndex) => _grouping is null || listIndex < 0 ? listIndex : Math.Max(-1, _rowIndices.BinarySearch(listIndex));
}

/// <summary>A row of a grouped table's list: the header of the group it begins, if it does, over the row unless the group is collapsed.</summary>
internal sealed class TableGroupedRow : Node, ICrossScrollFollower
{
    private readonly TableViewNode _table;
    private readonly Scope? _ownerScope;
    private TableGroupHeader? _header;
    private float _clipHeight = float.PositiveInfinity;

    public TableGroupedRow(TableViewNode table, object row)
    {
        _table = table;
        _ownerScope = Scope.Current;
        Row = new TableRowNode(table, row);
        AddChild(Row);
        Binding<object?>.Start(this, () => table.GroupStartingAt(row), static (n, v) => ((TableGroupedRow)n).SetGroup(v));
        Binding<bool>.Start(this, () => table.GroupStartingAt(row) is { } group && !table.IsGroupOpen(group), static (n, v) => ((TableGroupedRow)n).SetCollapsed(v));
    }

    public TableRowNode Row { get; }

    public TableGroupHeader? Header => _header;

    /// <summary>The table row in a node of the table's list.</summary>
    public static TableRowNode? In(Node? node) => node as TableRowNode ?? (node as TableGroupedRow)?.Row;

    private void SetGroup(object? group)
    {
        if (_header is not null)
        {
            _header.DisposeScope();
            RemoveChildAt(IndexOfChild(_header));
            _header = null;
        }

        if (group is not null)
        {
            _header = new TableGroupHeader(_table, _ownerScope, group);
            InsertChild(0, _header);
        }

        InvalidateLayout();
    }

    private void SetCollapsed(bool collapsed)
    {
        Row.IsVisible = !collapsed;
        InvalidateLayout();
    }

    public void OnCrossWindow(float offset, float viewport) => Row.OnCrossWindow(offset, viewport);

    /// <summary>Ends what is painted at a height in the list, where a scroll bar beside the rows begins.</summary>
    public void UpdateViewportClip(float height)
    {
        float clip = Position.Y + Size.Height <= height + 0.001f ? float.PositiveInfinity : MathF.Max(0, height - Position.Y);
        if (clip == _clipHeight)
            return;
        _clipHeight = clip;
        InvalidateOwnPaint();
    }

    /// <inheritdoc/>
    protected internal override void PaintChildren(PaintContext context)
    {
        if (float.IsPositiveInfinity(_clipHeight))
        {
            base.PaintChildren(context);
        }
        else if (_clipHeight > 0 && context.PushClip(new Rect(0, 0, Size.Width, _clipHeight), default))
        {
            base.PaintChildren(context);
            context.PopClip();
        }
    }

    /// <inheritdoc/>
    protected internal override Node? HitTestChildren(float lx, float ly) => ly < _clipHeight ? base.HitTestChildren(lx, ly) : null;

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        float width = constraints.MaxWidth;
        float y = 0;
        if (_header is { } header)
        {
            y = _table.GroupExtent;
            header.Measure(pass, Constraints.Tight(new Size(width, y)));
            header.SetPosition(default);
        }

        if (Row.IsVisible)
        {
            float extent = _table.RowExtentNow;
            Size size = Row.Measure(pass, float.IsNaN(extent) ? new Constraints(width, width, 0, float.PositiveInfinity) : Constraints.Tight(new Size(width, extent)));
            Row.SetPosition(new Point(0, y));
            y += size.Height;
        }

        return new Size(width, y);
    }
}

/// <summary>The header of a group of a table's rows, across the table: a click expands or collapses the group.</summary>
internal sealed class TableGroupHeader : Node
{
    // Source: TableView.xaml, StrongTableViewGroupHeaderStyle: a 12 px chevron in the gutter a cell's padding leaves, and 12 px at the end.
    private const float ChevronSize = 12;
    private const float Gap = 8;

    private readonly TableViewNode _table;
    private readonly object _group;
    private readonly Scope _scope;
    private readonly IconNode _chevron;
    private readonly Node _content;
    private bool _showsFocus;

    public TableGroupHeader(TableViewNode table, Scope? owner, object group)
    {
        _table = table;
        _group = group;
        _scope = new Scope(owner ?? table.Host?.RootScope, table);
        Scope.Activation activation = _scope.Enter();
        try
        {
            _chevron = UI.Icon(() => table.IsGroupOpen(group) ? Glyphs.ChevronDown : Glyphs.ChevronEnd);
            _chevron.Width(ChevronSize).Height(ChevronSize).AccessibilityHidden();
            _content = UI.Stack(table.CreateGroupHeader(group)).AlignItems(Align.Center);
            AddChild(_chevron);
            AddChild(_content);
            this.Style(() => table.Look.GroupHeader);
            Interaction.Tracker = new Press(this);
            Interaction.Semantics = new Semantics(this);
            Binding<bool>.Start(this, () => table.IsGroupFocused(group), static (n, v) => ((TableGroupHeader)n).SetFocused(v));
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    public object Group => _group;

    public void DisposeScope() => _scope.Dispose();

    private void SetFocused(bool focused)
    {
        _showsFocus = focused;
        InvalidateOwnPaint();
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        Size size = constraints.Constrain(default);
        bool rtl = pass.RightToLeft;
        float start = TableViewNode.CellPadding;
        _chevron.Measure(pass, Constraints.Tight(new Size(ChevronSize, ChevronSize)));
        _chevron.SetPosition(new Point(rtl ? size.Width - start - ChevronSize : start, (size.Height - ChevronSize) / 2));
        start += ChevronSize + Gap;
        Size content = _content.Measure(pass, Constraints.Loose(new Size(MathF.Max(0, size.Width - start - TableViewNode.CellPadding), size.Height)));
        _content.SetPosition(new Point(rtl ? size.Width - start - content.Width : start, (size.Height - content.Height) / 2));
        return size;
    }

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        Theme theme = Host!.PaintEnvironment.Theme;
        _table.Look.PaintGroupHeader(context, theme, Size);
        if (_showsFocus)
            _table.Look.PaintCurrentCell(context, theme, Size);
    }

    private sealed class Press(TableGroupHeader header) : IPointerTracker
    {
        public void PointerPressed(Point position)
        {
        }

        public void PointerMoved(Point position)
        {
        }

        public bool PointerReleased(Point position)
        {
            Point local = PointerTracking.ToLocal(header, position);
            if (local.X < 0 || local.Y < 0 || local.X >= header.Size.Width || local.Y >= header.Size.Height)
                return false;
            header._table.GoToGroup(header._group);
            header._table.ToggleGroup(header._group);
            return false;
        }

        public void PointerCancelled()
        {
        }
    }

    /// <summary>A button named by the header's text that says whether the group is expanded.</summary>
    private sealed class Semantics(TableGroupHeader header) : ISemanticBehaviour
    {
        public void Describe(SemanticsBuilder semantics) =>
            semantics.Role(SemanticRole.Button).Expanded(header._table.IsGroupOpen(header._group)).Actions(SemanticActions.Click);

        public bool Perform(Node node, in SemanticActionRequest request)
        {
            if (request.Action != SemanticAction.Click || !node.IsEffectivelyEnabled)
                return false;
            header._table.ToggleGroup(header._group);
            return true;
        }
    }
}
