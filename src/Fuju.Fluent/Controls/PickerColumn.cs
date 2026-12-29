using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Typography;

namespace Fuju.Fluent;

/// <summary>
/// A scrollable column of choices of which one is selected, the wheel of WinUI's <c>LoopingSelector</c> without the
/// looping: what the flyouts of <see cref="DatePickerNode"/> and <see cref="TimePickerNode"/> are made of, for a picker
/// of an application's own. Made by <see cref="FluentUI.PickerColumn(Func{int}, Func{int, ContentSlot}, Func{int}, Action{int}, Action{int, Node})"/>.
/// </summary>
/// <remarks>
/// <para>
/// Only the rows in and near view are built. The arrows move the selection with the focus, <c>Page Up</c> and
/// <c>Page Down</c> by five, <c>Home</c> and <c>End</c> to the ends; the left and right arrows move to the next column in
/// the same row of nodes (<see cref="FluentUI.PickerColumns"/>), mirrored in right-to-left layout.
/// </para>
/// <para>Accessibility: a list box of options, each with its place in the list; one tab stop, on the selected one.</para>
/// </remarks>
public sealed partial class PickerColumnNode : Layout
{
    private const int PageRows = 5;

    private readonly Func<int> _count;
    private readonly Func<int, ContentSlot> _item;
    private readonly Func<int> _selectedIndex;
    private readonly Action<int> _select;
    private readonly Action<int, Node>? _itemContainer;
    private readonly ListNode<int, int> _list;
    private readonly Signal<bool> _focusInside = new(false);
    private int _pending = -1;
    private int _pendingLayouts;
    private bool _pendingFocus;
    private ScrollAlignment _pendingAlignment;

    internal PickerColumnNode(Func<int> count, Func<int, ContentSlot> item, Func<int> selectedIndex, Action<int> select,
        Action<int, Node>? itemContainer)
    {
        ArgumentNullException.ThrowIfNull(count);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(selectedIndex);
        ArgumentNullException.ThrowIfNull(select);
        _count = count;
        _item = item;
        _selectedIndex = selectedIndex;
        _select = select;
        _itemContainer = itemContainer;

        _list = UI.List(() => Enumerable.Range(0, count()), static i => i, BuildRow)
            .ItemExtent(DatePickerStyles.FlyoutItemHeight + 4);
        _list.Focusable(false);
        _list.Role(SemanticRole.ListBox);
        AddChild(_list);
        this.Height(DatePickerStyles.FlyoutColumnHeight).MinWidth(64);
        Binding<int>.Start(this, count, static (n, _) => ((PickerColumnNode)n).OnCountChanged());
    }

    // What closes the flyout the column is in, for the keys that close a picker's.
    internal Action? Close { get; set; }

    /// <summary>The selected item's index; tracked.</summary>
    public int SelectedIndex => _selectedIndex();

    /// <summary>Scrolls the selected item to the middle of the column, as at the next layout.</summary>
    public void ScrollToSelected()
    {
        int index = EntryIndex();
        if (index >= 0)
            Reach(index, ScrollAlignment.Center, focus: false);
    }

    /// <summary>Scrolls to the selected item and gives it focus.</summary>
    /// <returns>Whether the column has an item to focus.</returns>
    public bool FocusSelected()
    {
        int index = EntryIndex();
        if (index < 0)
            return false;
        Reach(index, ScrollAlignment.Center, focus: true);
        return true;
    }

    internal bool IsFocusInside() => WindowHost?.FocusedNode?.Parent is PickerRow row && row.Column == this;

    private void OnCountChanged()
    {
        if (!IsMounted)
            return;
        bool focus = IsFocusInside();
        Reactive.Untracked(() =>
        {
            int index = EntryIndex();
            if (index >= 0)
                Reach(index, ScrollAlignment.Center, focus);
            return true;
        });
    }

    private PickerRow BuildRow(int index)
    {
        ContentSlot slot = Reactive.Untracked(() => _item(index));
        Node content = slot.ToNode(static t => t.FontFeatures(FontFeatures.TabularFigures).MaxLines(1));
        StackLayout item = UI.Stack(content)
            .AlignItems(Align.Center)
            .Height(DatePickerStyles.FlyoutItemHeight)
            .Style(() => _selectedIndex() == index ? DatePickerStyles.SelectedFlyoutItem : DatePickerStyles.FlyoutItem)
            .Selectable(() => _selectedIndex() == index, () => _select(index), enterSelects: true)
            .Role(SemanticRole.ListBoxOption)
            .TabStop(() => !_focusInside.Value && EntryIndex() == index)
            .OnFocusChanged(focused => _focusInside.Value = focused || IsFocusInside())
            .Semantics(s => s.PositionInSet(index + 1, _count()));
        if (!slot.IsText)
            item.AccessibleName(slot);
        item.Clickable(() => _select(index));
        _itemContainer?.Invoke(index, item);
        // On the row, inside the list, which would otherwise take the arrows to scroll.
        var row = new PickerRow(this, index, item);
        row.OnControlKeyDown(e => OnKeyDown(row, e));
        return row;
    }

    // The selected item, or the first where the selection is outside the column.
    private int EntryIndex()
    {
        int count = _count();
        int selected = _selectedIndex();
        return (uint)selected < (uint)count ? selected : count > 0 ? 0 : -1;
    }

    // Scrolls to an item and, asked to, focuses it: now where its row is laid out, else after a layout has given the list
    // its items and its size, before which a request to scroll is lost.
    private void Reach(int index, ScrollAlignment alignment, bool focus)
    {
        _pending = -1;
        if (index < _list.Count)
        {
            _list.ScrollToIndex(index, alignment);
            if (_list.MaterializedNode(index) is PickerRow row && row.Bounds.Height > 0)
            {
                if (focus)
                    row.Item.Focus(FocusOrigin.Keyboard);
                return;
            }
        }

        _pending = index;
        _pendingAlignment = alignment;
        _pendingFocus = focus;
        _pendingLayouts = 0;
        Await();
    }

    private void Await()
    {
        if (WindowHost is not { } host)
            return;
        host.GetOrCreateExtension(PendingColumns.Slot, static _ => new PendingColumns()).Add(this);
        InvalidatePaint(); // Asks for the frame whose layout this waits for.
    }

    private void AfterLayout()
    {
        int index = _pending;
        if (index < 0)
            return;
        if (index < _list.Count)
        {
            _list.ScrollToIndex(index, _pendingAlignment);
            if (_list.MaterializedNode(index) is PickerRow row && row.Bounds.Height > 0)
            {
                _pending = -1;
                if (_pendingFocus)
                    row.Item.Focus(FocusOrigin.Keyboard);
                return;
            }
        }

        // Given up on after a few frames: the column is hidden, or the items went away.
        if (++_pendingLayouts < 4)
            Await();
    }

    // The columns of a window that wait for a layout.
    private sealed class PendingColumns : WindowExtension
    {
        public static readonly WindowExtensionSlot<PendingColumns> Slot = new();
        private readonly List<PickerColumnNode> _waiting = [];

        public void Add(PickerColumnNode column)
        {
            if (!_waiting.Contains(column))
                _waiting.Add(column);
        }

        public override void OnAfterLayout()
        {
            if (_waiting.Count == 0)
                return;
            PickerColumnNode[] columns = [.. _waiting];
            _waiting.Clear();
            foreach (PickerColumnNode column in columns)
                column.AfterLayout();
        }
    }

    private void MoveTo(int start, int step)
    {
        int count = _list.Count;
        for (int i = Math.Clamp(start, 0, count - 1); (uint)i < (uint)count; i += step)
        {
            // A row the application disabled is passed over; one not built yet cannot be asked.
            if (_list.MaterializedNode(i) is PickerRow row && !row.Item.IsEffectivelyEnabled)
                continue;
            _select(i);
            Reach(i, ScrollAlignment.Nearest, focus: true);
            return;
        }
    }

    private void OnKeyDown(PickerRow row, KeyEventArgs e)
    {
        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        if (Close is { } close && PickerHelpers.IsOpenToggleChord(e))
        {
            close();
            e.Handled = true;
            return;
        }

        if (mods != KeyModifiers.None)
            return;

        int focused = row.Index;
        switch (e.Key.Named)
        {
            case NamedKey.ArrowUp:
                MoveTo(focused - 1, -1);
                break;
            case NamedKey.ArrowDown:
                MoveTo(focused + 1, 1);
                break;
            case NamedKey.PageUp:
                MoveTo(focused - PageRows, -1);
                break;
            case NamedKey.PageDown:
                MoveTo(focused + PageRows, 1);
                break;
            case NamedKey.Home:
                MoveTo(0, 1);
                break;
            case NamedKey.End:
                MoveTo(_list.Count - 1, -1);
                break;
            case NamedKey.ArrowLeft:
                Sibling(ResolvedDirection == LayoutDirection.RightToLeft ? 1 : -1)?.FocusSelected();
                break;
            case NamedKey.ArrowRight:
                Sibling(ResolvedDirection == LayoutDirection.RightToLeft ? -1 : 1)?.FocusSelected();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    // The next column shown in that direction among the parent's children.
    private PickerColumnNode? Sibling(int step)
    {
        if (Parent is not { } parent)
            return null;
        for (int i = parent.IndexOfChild(this) + step; (uint)i < (uint)parent.Children.Length; i += step)
        {
            if (parent.Children[i] is PickerColumnNode { IsVisible: true } column)
                return column;
        }

        return null;
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        LayoutChild list = children[0];
        Size size = list.Measure(constraints);
        list.Place(0, 0);
        return constraints.Constrain(size);
    }

    // One row of the list: the space around an item.
    private sealed class PickerRow : Layout
    {
        public PickerRow(PickerColumnNode column, int index, StackLayout item)
        {
            Column = column;
            Index = index;
            Item = item;
            AddChild(item);
            this.Padding(4, 2, 4, 2);
        }

        public PickerColumnNode Column { get; }

        public int Index { get; }

        public StackLayout Item { get; }

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            LayoutChild item = children[0];
            Size size = item.Measure(constraints);
            item.Place(0, 0);
            return constraints.Constrain(size);
        }
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A column of choices to pick one from, as the columns of a date or time picker: for a duration, a dose, a picker
    /// that no other control covers. <see cref="PickerColumns"/> puts several side by side and
    /// <see cref="PickerActions"/> gives them the accept and dismiss bar, for a <c>.Flyout(...)</c> on any button.
    /// </summary>
    /// <param name="count">Reads how many items there are; tracked.</param>
    /// <param name="item">What an item shows, by its index, built as the item comes into view.</param>
    /// <param name="selectedIndex">Reads the selected item's index; tracked.</param>
    /// <param name="select">Takes the index the user chose.</param>
    /// <param name="itemContainer">Applies modifiers to each item's own node as it is built: its index, then the node.</param>
    public static PickerColumnNode PickerColumn(Func<int> count, Func<int, ContentSlot> item, Func<int> selectedIndex,
        Action<int> select, Action<int, Node>? itemContainer = null) =>
        new(count, item, selectedIndex, select, itemContainer);

    /// <summary>A column of the given items.</summary>
    /// <param name="items">What the items show.</param>
    /// <param name="selectedIndex">Reads the selected item's index; tracked.</param>
    /// <param name="select">Takes the index the user chose.</param>
    /// <param name="itemContainer">Applies modifiers to each item's own node as it is built: its index, then the node.</param>
    public static PickerColumnNode PickerColumn(IReadOnlyList<ContentSlot> items, Func<int> selectedIndex, Action<int> select,
        Action<int, Node>? itemContainer = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new PickerColumnNode(() => items.Count, i => items[i], selectedIndex, select, itemContainer);
    }

    /// <summary>Puts picker columns side by side with a divider between them; each takes an equal share of the width.</summary>
    /// <param name="columns">The columns, from the start.</param>
    public static RowLayout PickerColumns(params PickerColumnNode[] columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var row = new RowLayout();
        row.AlignItems(Align.Stretch);
        for (int i = 0; i < columns.Length; i++)
        {
            if (i > 0)
                row.Add(Fluent.PickerHelpers.FlyoutVerticalDivider());
            row.Add(columns[i].Grow());
        }

        return row;
    }

    /// <summary>
    /// The accept and dismiss buttons under a picker's columns, as the date and time pickers have. Closing the flyout is
    /// the handlers' part.
    /// </summary>
    /// <param name="accept">Takes what the columns hold.</param>
    /// <param name="dismiss">Leaves the value as it was.</param>
    public static RowLayout PickerActions(Action accept, Action dismiss)
    {
        ArgumentNullException.ThrowIfNull(accept);
        ArgumentNullException.ThrowIfNull(dismiss);
        return Fluent.PickerHelpers.ActionBar(accept, dismiss);
    }
}
