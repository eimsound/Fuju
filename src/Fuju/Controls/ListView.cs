using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

public static partial class UI
{
    /// <summary>
    /// A list view in Fluent's item look: WinUI's <c>ListView</c> built on the virtualized <see cref="ListNode{T, TKey}"/>,
    /// supporting single or extended multi-selection, keyboard navigation, type-ahead, and optional drag-and-drop reordering.
    /// </summary>
    /// <param name="items">The tracked sequence of items; it may be a LINQ query.</param>
    /// <param name="key">Identifies each item across updates; keys must be unique.</param>
    /// <param name="content">Creates an item's inner content each time its row is materialized.</param>
    /// <param name="orientation">The axis items flow along; <see cref="Orientation.Vertical"/> by default.</param>
    /// <remarks>
    /// Accessibility: role <see cref="SemanticRole.ListBox"/> (Selection pattern, multiselectable with
    /// <see cref="SelectionMode.Multiple"/> and <see cref="SelectionMode.Toggle"/>) whose rows are <see cref="SemanticRole.ListBoxOption"/>s with their selected
    /// state (SelectionItem) and 1-based position in set; with <see cref="SelectionMode.None"/> a
    /// <see cref="SemanticRole.List"/> of <see cref="SemanticRole.ListItem"/>s with their position and no selected state.
    /// </remarks>
    public static ListViewNode<T, TKey> ListView<T, TKey>(
        Func<IEnumerable<T>> items,
        Func<T, TKey> key,
        Func<T, Node> content,
        Orientation orientation = Orientation.Vertical)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(content);
        if (orientation is not Orientation.Horizontal and not Orientation.Vertical)
            throw new ArgumentOutOfRangeException(nameof(orientation), "Unknown Orientation value.");
        return new ListViewNode<T, TKey>(items, key, content, orientation);
    }
}

/// <summary>The non-generic base class of a <see cref="ListViewNode{T, TKey}"/>.</summary>
public abstract class ListViewNode : Node, IItemHost
{
    /// <summary>The default height of a vertical item row, in logical pixels (WinUI's <c>ListViewItemMinHeight</c>).</summary>
    public const float DefaultItemHeight = 40;

    private ListPresenter? _presenter;
    private bool _showsCheckBoxes = true;

    private protected ListViewNode()
    {
    }

    /// <summary>The flow axis of items in the list.</summary>
    public Orientation Orientation => Body.FlowOrientation;

    /// <summary>How the rows look: the design's (<see cref="Design.Lists"/>) unless set. Setting it builds the rows again.</summary>
    public ListPresenter ItemPresenter
    {
        get => _presenter ?? AppTheme.Design.Lists;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _presenter = value;
            Body.RebuildItems();
        }
    }

    /// <summary>
    /// Whether rows show a check box while a click adds or removes one item (<see cref="SelectionMode.Toggle"/>), as WinUI's
    /// <c>IsMultiSelectCheckBoxEnabled</c>; they do by default.
    /// </summary>
    public bool ShowsCheckBoxes
    {
        get => Get(ref _showsCheckBoxes);
        set => Set(ref _showsCheckBoxes, value);
    }

    internal abstract ListNode Body { get; }

    internal abstract SelectionMode SelectionModeUntyped { get; }

    /// <summary>The extent of a row the list leaves to it, along the axis; NaN for its content's.</summary>
    internal abstract float RowExtent { get; }

    /// <summary>The current row while the list has the focus; tracked.</summary>
    internal abstract Node? ActiveRow { get; }

    internal abstract bool IsSelected(object item);

    internal abstract bool ShowsFocus(object item);

    internal abstract void OnItemPressed(object item, KeyModifiers modifiers);

    internal abstract void SelectOnly(object item);

    internal abstract (int Position, int Size) PositionInSet(object item);

    bool IItemHost.IsSelected(object item) => IsSelected(item);

    bool IItemHost.ShowsFocus(object item) => ShowsFocus(item);

    bool IItemHost.ShowsCheckBox => SelectionModeUntyped == SelectionMode.Toggle && ShowsCheckBoxes;
}

/// <summary>
/// A virtualized Fluent 2 list view; see <see cref="UI.ListView{T, TKey}(Func{IEnumerable{T}}, Func{T, TKey}, Func{T, Node}, Orientation)"/>.
/// </summary>
/// <typeparam name="T">The item type.</typeparam>
/// <typeparam name="TKey">The key type.</typeparam>
public sealed partial class ListViewNode<T, TKey> : ListViewNode
    where TKey : notnull
{
    /// <summary>How long typed characters combine for type-ahead (1 second).</summary>
    public static readonly TimeSpan TypeAheadTimeout = TypeAhead.Timeout;

    private readonly Func<T, TKey> _key;
    private readonly Func<T, Node> _content;
    private readonly ListNode<T, TKey> _list;
    private readonly ListItemSource<T, TKey> _source;
    private readonly ItemNavigator<TKey> _navigator = new();
    private Action<T, Node>? _configure;
    private Func<T, bool>? _isHeader;
    private float _rowExtent = float.NaN; // The extent asked for, while group headers keep the list from using it for every item.

    internal ListViewNode(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, Node> content, Orientation orientation)
    {
        _key = key;
        _content = content;
        _list = new ListNode<T, TKey>(items, key, CreateRow, orientation);
        _list.Role(SemanticRole.GenericContainer);
        _list.ItemsTakePresses = true;
        // Source: a ListView's ItemContainerTransitions (generic.xaml) has AddDeleteThemeTransition and ReorderThemeTransition,
        // whose affected items move as TAS_ADDTOGRID says: 400 ms, cubic-bezier(0.1, 0.9, 0.2, 1).
        _list.MoveMotion = Animation.Motion.Milliseconds(400, Animation.Easing.CubicBezier(0.1f, 0.9f, 0.2f, 1));
        _list.FixedItemExtent = orientation == Orientation.Vertical ? DefaultItemHeight : float.NaN;
        NodeInput.Of(_list).Focusability = Focusability.NotFocusable;
        AddChild(_list);

        _list.HeadersAreItems = true;
        _list.ItemSelection = _navigator.Selection;
        _source = new ListItemSource<T, TKey>(_list) { SkipsHeaders = false };
        Interaction.Semantics = new ListViewSemantics(this);
        _navigator.Attach(this, _source);
    }

    /// <summary>The underlying virtualized list: its materialized rows, scroll position, and visible range.</summary>
    public ListNode<T, TKey> Items => _list;

    /// <summary>The selection and the current item, as a list of the application's own rows has them.</summary>
    public ItemNavigator<TKey> Navigator => _navigator;

    /// <summary>How many items can be selected at once.</summary>
    public SelectionMode SelectionKind
    {
        get => _navigator.Selection.Mode;
        set => _navigator.Selection.Mode = value;
    }

    /// <summary>The currently selected item keys; tracked.</summary>
    public IReadOnlySet<TKey> SelectedKeys => _navigator.Selection.Keys;

    /// <summary>The current focused item key, if any; tracked.</summary>
    public (bool HasItem, TKey Key) CurrentItem => _navigator.CurrentItem;

    /// <summary>
    /// The fixed extent of each item along the flow axis, or <see cref="float.NaN"/> to size items to content. Group headers
    /// are as high as their content whatever it is.
    /// </summary>
    public float ItemExtent
    {
        get => _isHeader is null ? _list.FixedItemExtent : _rowExtent;
        set
        {
            if (_isHeader is null)
            {
                _list.FixedItemExtent = value;
                return;
            }

            if (_rowExtent.Equals(value))
                return;
            _rowExtent = value;
            _list.EstimatedItemExtent = float.IsNaN(value) ? DefaultItemHeight : value;
            _list.RebuildItems();
        }
    }

    internal override ListNode Body => _list;

    internal override float RowExtent => _rowExtent;

    internal override Node? ActiveRow => _navigator.ActiveNode;

    internal override SelectionMode SelectionModeUntyped => _navigator.Selection.Mode;

    internal void BindSelection(Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select) =>
        _navigator.Selection.Bind(selected, select);

    internal void SetItemContainer(Action<T, Node> configure)
    {
        _configure = configure;
        _list.RebuildItems();
    }

    internal void SetItemEnabled(Func<T, bool> isEnabled)
    {
        _source.Enabled = isEnabled;
        _list.RebuildItems();
    }

    internal void SetInvoked(Action<T> invoked) => _source.Invoked = invoked;

    internal void SetTextOf(Func<T, string> textOf) => _source.Text = textOf;

    /// <summary>
    /// Makes some items the headers of the groups they start: pinned while their group scrolls, without a row's look, and
    /// not to be selected, reached or counted.
    /// </summary>
    internal void SetGroupHeaders(Func<T, bool>? isHeader)
    {
        float extent = ItemExtent;
        _isHeader = isHeader;
        _source.SkipsHeaders = isHeader is not null;
        _list.HeadersAreItems = isHeader is null;
        _list.StickyHeaders(isHeader);
        if (isHeader is null)
            _rowExtent = float.NaN;
        else
            _list.FixedItemExtent = float.NaN; // A header is higher than a row.
        ItemExtent = extent;
        _list.RebuildItems();
    }

    internal void Reorder(Action<ListViewReorderEventArgs<T>> reorder, Func<T, bool>? canDrag, Func<ListViewReorderEventArgs<T>, bool>? canDrop)
    {
        _list.Reorder ??= new ListReorderController<T, TKey>(this, _list, () => ItemPresenter);
        _list.Reorder.UpdateHandlers(reorder, canDrag, canDrop);
    }

    /// <summary>Makes an item current and scrolls it into view.</summary>
    public void MoveCurrent(TKey key) => _navigator.MoveCurrent(key);

    private Node CreateRow(T item)
    {
        Node content = _content(item) ?? throw new InvalidOperationException("A list view's content returned null.");
        if (_isHeader is { } isHeader && isHeader(item))
        {
            Node header = ListPresenter.Boxed(ItemPresenter.GroupHeader(ListPresenter.Boxed(content)));
            header.Interaction.Semantics ??= new GroupHeaderSemantics();
            _configure?.Invoke(item, header);
            return header;
        }

        var row = new ListRowNode(this, item!, content);
        _navigator.NodeCreated(_key(item), row);
        _source.BindEnabled(row, item);
        _configure?.Invoke(item, row);
        return row;
    }

    internal override bool IsSelected(object item) => _navigator.IsSelected(_key((T)item));

    internal override bool ShowsFocus(object item) => _navigator.ShowsFocus(_key((T)item));

    internal override (int Position, int Size) PositionInSet(object item) =>
        _list.IndexOf(_key((T)item)) is >= 0 and int index ? _source.PositionInSet(index) : (0, 0);

    internal override void SelectOnly(object item) => _navigator.Select(_list.IndexOf(_key((T)item)));

    internal override void OnItemPressed(object item, KeyModifiers modifiers) => _navigator.Press(_list.IndexOf(_key((T)item)), modifiers);

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        Size size = _list.Measure(pass, constraints);
        _list.SetPosition(new Point(padding.Left, padding.Top));
        return size;
    }
}

/// <summary>A group's header in a list: a heading, not one of the items.</summary>
internal sealed class GroupHeaderSemantics : ISemanticBehaviour
{
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics) => semantics.Role(SemanticRole.Heading).Level(2).PositionInSet(0, 0);

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
}

/// <summary>A row of a list view: what is clicked and what assistive technologies read, around the look the presenter gives it.</summary>
internal sealed class ListRowNode : Node
{
    private readonly ListViewNode _list;
    private readonly object _item;
    private readonly Node _look;
    private readonly Edges _margin;

    public ListRowNode(ListViewNode list, object item, Node content)
    {
        _list = list;
        _item = item;
        Interaction.Click = OnClicked;
        Interaction.Semantics = new ListViewItemSemantics(list, item);
        ListPresenter presenter = list.ItemPresenter;
        _margin = presenter.ItemMargin(list.Orientation);
        _look = ListPresenter.Boxed(presenter.Item(new ListItemContext(list, this, item, list.Orientation), ListPresenter.Boxed(content)));
        AddChild(_look);
    }

    public object Item => _item;

    /// <summary>What the presenter made of the row.</summary>
    internal Node Look => _look;

    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        float across = _margin.Left + _margin.Right, down = _margin.Top + _margin.Bottom;
        _look.SetPosition(new Point(padding.Left + _margin.Left, padding.Top + _margin.Top));
        if (_list.Orientation == Orientation.Vertical)
        {
            float width = constraints.MaxWidth;
            float inner = MathF.Max(0, width - across);
            float height = constraints.HasBoundedHeight ? constraints.MaxHeight : _list.RowExtent;
            if (float.IsFinite(height))
            {
                _look.Measure(pass, Constraints.Tight(new Size(inner, MathF.Max(0, height - down))));
                return new Size(width, height);
            }

            return new Size(width, _look.Measure(pass, new Constraints(inner, inner, 0, float.PositiveInfinity)).Height + down);
        }

        float h = constraints.HasBoundedHeight ? constraints.MaxHeight : ListViewNode.DefaultItemHeight;
        float w = constraints.HasBoundedWidth ? constraints.MaxWidth : _list.RowExtent;
        if (float.IsFinite(w))
        {
            _look.Measure(pass, Constraints.Tight(new Size(MathF.Max(0, w - across), MathF.Max(0, h - down))));
            return new Size(w, h);
        }

        return new Size(_look.Measure(pass, new Constraints(0, float.PositiveInfinity, MathF.Max(0, h - down), MathF.Max(0, h - down))).Width + across, h);
    }

    private void OnClicked() => _list.OnItemPressed(_item, Host?.PressModifiers ?? KeyModifiers.None);
}
