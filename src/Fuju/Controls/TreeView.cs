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
    /// A tree: WinUI's <c>TreeView</c> over a keyed hierarchy, creating only the rows in or near view (a lazy list of the
    /// visible rows, <see cref="HierarchyListNode{T, TKey}"/>), so that it stays fast over millions of items.
    /// </summary>
    /// <param name="roots">The tracked roots.</param>
    /// <param name="key">Identifies an item across changes; keys must be unique in the whole tree. Selection and expansion are by key.</param>
    /// <param name="children">An item's children, or <see langword="null"/>; read (tracked) only for expanded items.</param>
    /// <param name="content">Creates an item's content, each time its row is created: <c>i =&gt; Text(i.Name)</c>.</param>
    /// <param name="hasChildren">Whether an item can be expanded, if that is cheaper to know than its children.</param>
    /// <remarks>
    /// <para>
    /// <b>Look</b> (<c>TreeViewItem.xaml</c>, <c>TreeView_themeresources.xaml</c>): rows 32 px high, the backplate inset
    /// 4 px at the sides and 2 px above and below, rounded 4 px; 16 px of indentation per level; a 40 px chevron area
    /// (14 px either side of a 12 px box) with an 8 px chevron that points to the end edge while collapsed and down while
    /// expanded, hidden for items without children; the subtle fills under the pointer, pressed and selected, with a
    /// 3 × 16 px accent indicator at the start of a selected row. Rows appear and go at once when an item expands or
    /// collapses, as in WinUI, whose reorder transition does not run for expansion.
    /// </para>
    /// <para>
    /// <b>Input</b>: a press on the chevron expands or collapses; a click selects (see <see cref="SelectionMode"/>; single
    /// by default) and invokes (<c>.OnItemInvoked(…)</c>). The tree is one <c>Tab</c> stop with a current row. The keys
    /// are WinUI's <c>TreeViewItem.HandleExpandCollapse</c>: <c>Right</c> expands a collapsed item or moves to its first
    /// child, <c>Left</c> collapses an expanded one or moves to its parent (mirrored in right-to-left layout); and
    /// ListView's: <c>Up</c>, <c>Down</c>, <c>Page Up</c>, <c>Page Down</c>, <c>Home</c>, <c>End</c>, with <c>Shift</c> and
    /// <c>Control</c> as for selection, <c>Space</c> selects, <c>Enter</c> invokes, <c>Control</c>+<c>A</c> selects all.
    /// WinUI's sources define neither of the last two; they follow the WAI-ARIA tree pattern: <c>*</c> expands every
    /// sibling of the current item, and typing characters moves to the next item whose text starts with them (typed
    /// within a second of each other).
    /// </para>
    /// <para>
    /// Accessibility: role tree (Selection pattern with its mode); each row a tree item (ExpandCollapse: expanded,
    /// collapsed or leaf; SelectionItem unless the tree selects nothing; level, position in its set and set size, as UI Automation's
    /// <c>Level</c>/<c>PositionInSet</c>/<c>SizeOfSet</c>); a loading row is busy.
    /// </para>
    /// </remarks>
    public static TreeViewNode<T, TKey> TreeView<T, TKey>(Func<IEnumerable<T>> roots, Func<T, TKey> key, Func<T, IEnumerable<T>?> children,
        Func<T, Node> content, Func<T, bool>? hasChildren = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(children);
        ArgumentNullException.ThrowIfNull(content);
        return new TreeViewNode<T, TKey>(roots, key, children, null, content, hasChildren, null);
    }

    /// <summary>
    /// A tree whose children are loaded asynchronously, the first time an item is expanded, with a progress ring under it
    /// meanwhile; see <see cref="TreeView{T, TKey}(Func{IEnumerable{T}}, Func{T, TKey}, Func{T, IEnumerable{T}?}, Func{T, Node}, Func{T, bool}?)"/>.
    /// </summary>
    /// <param name="roots">The tracked roots.</param>
    /// <param name="key">Identifies an item across changes; keys must be unique in the whole tree.</param>
    /// <param name="loadChildren">Loads an item's children; its awaits resume on the UI thread, and its token is cancelled when the tree goes.</param>
    /// <param name="content">Creates an item's content.</param>
    /// <param name="hasChildren">Whether an item can be expanded before its children are loaded; every item can if <see langword="null"/>.</param>
    public static TreeViewNode<T, TKey> TreeView<T, TKey>(Func<IEnumerable<T>> roots, Func<T, TKey> key, Func<T, CancellationToken, Task<IEnumerable<T>>> loadChildren,
        Func<T, Node> content, Func<T, bool>? hasChildren = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(loadChildren);
        ArgumentNullException.ThrowIfNull(content);
        return new TreeViewNode<T, TKey>(roots, key, null, new HierarchyListNode<T, TKey>.AsyncLoader(loadChildren), content, hasChildren,
            static (presenter, depth, content) => presenter.LoadingItem(depth, content));
    }
}

/// <summary>The non-generic part of a tree, for its rows.</summary>
public abstract class TreeViewNode : Node, IItemHost
{
    /// <summary>A row's height: <c>TreeViewItemMinHeight</c> (28) and the backplate's 2 px margins.</summary>
    public const float RowHeight = 32;

    /// <summary>The indentation per level (<c>TreeViewItem::UpdateIndentation</c>).</summary>
    public const float Indentation = 16;

    /// <summary>The chevron area's width: a 12 px box with 14 px of padding on each side.</summary>
    public const float ChevronWidth = 40;

    /// <summary>The chevron's size (<c>GlyphSize</c>).</summary>
    public const float GlyphSize = 8;

    private ListPresenter? _presenter;
    private bool _showsCheckBoxes = true;
    private bool _cascadesSelection = true;

    private protected TreeViewNode()
    {
    }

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
    /// tree does in its <c>Multiple</c> mode; they do by default.
    /// </summary>
    public bool ShowsCheckBoxes
    {
        get => Get(ref _showsCheckBoxes);
        set => Set(ref _showsCheckBoxes, value);
    }

    /// <summary>
    /// Whether an item goes with those under it while a click adds or removes one (<see cref="SelectionMode.Toggle"/>):
    /// selecting it selects them, it is selected once they all are, and it is partly selected while only some are. WinUI's
    /// tree does so in its <c>Multiple</c> mode, and this one does by default.
    /// </summary>
    public bool CascadesSelection
    {
        get => Get(ref _cascadesSelection);
        set => Set(ref _cascadesSelection, value);
    }

    internal abstract bool IsSelected(object item);

    internal abstract bool IsPartiallySelected(object item);

    internal abstract bool ShowsFocus(object item);

    internal abstract bool IsExpandedItem(object item);

    internal abstract bool CanExpandItem(object item);

    internal abstract void Toggle(object item);

    internal abstract void OnItemPressed(object item, KeyModifiers modifiers);

    internal abstract ListNode Body { get; }

    internal abstract SelectionMode SelectionModeUntyped { get; }

    /// <summary>The current row while the tree has the focus; tracked.</summary>
    internal abstract Node? ActiveRow { get; }

    internal abstract bool IsLoadingItem(object item);

    internal abstract void SelectOnly(object item);

    internal abstract (int Position, int Size) PositionInSet(object item);

    bool IItemHost.IsSelected(object item) => IsSelected(item);

    bool IItemHost.IsPartiallySelected(object item) => IsPartiallySelected(item);

    bool IItemHost.ShowsFocus(object item) => ShowsFocus(item);

    bool IItemHost.ShowsCheckBox => SelectionModeUntyped == SelectionMode.Toggle && ShowsCheckBoxes;
}

/// <summary>A tree; see <see cref="UI.TreeView{T, TKey}(Func{IEnumerable{T}}, Func{T, TKey}, Func{T, IEnumerable{T}?}, Func{T, Node}, Func{T, bool}?)"/>.</summary>
/// <typeparam name="T">The item type.</typeparam>
/// <typeparam name="TKey">The key type.</typeparam>
public sealed partial class TreeViewNode<T, TKey> : TreeViewNode
    where TKey : notnull
{
    /// <summary>How long typed characters add up for type-ahead (1 second).</summary>
    public static readonly TimeSpan TypeAheadTimeout = TypeAhead.Timeout;

    private readonly Func<T, TKey> _key;
    private readonly Func<T, Node> _content;
    private readonly HierarchyListNode<T, TKey> _list;
    private readonly HierarchyItemSource<T, TKey> _source;
    private readonly ItemNavigator<TKey> _navigator = new();
    private Action<T, Node>? _configure;
    private readonly Func<ListPresenter, int, Node, Node>? _placeholder; // The loading row, only for a tree that loads its children.
    private Func<T, Node>? _loadingContent;

    internal TreeViewNode(Func<IEnumerable<T>> roots, Func<T, TKey> key, Func<T, IEnumerable<T>?>? children,
        HierarchyListNode<T, TKey>.Loader? load, Func<T, Node> content, Func<T, bool>? hasChildren, Func<ListPresenter, int, Node, Node>? placeholder)
    {
        _key = key;
        _placeholder = placeholder;
        _content = content;
        _list = new HierarchyListNode<T, TKey>(roots, key, children, load, hasChildren, CreateRow);
        _list.Role(SemanticRole.GenericContainer); // Items are the tree's, not a list's.
        _list.ItemsTakePresses = true; // Rows are pressed, not selected as text.
        _list.FixedItemExtent = RowHeight;
        NodeInput.Of(_list).Focusability = Focusability.NotFocusable;
        AddChild(_list);

        _source = new HierarchyItemSource<T, TKey>(_list) { Navigator = _navigator };
        Interaction.Semantics = new TreeViewSemantics(this);
        _navigator.Attach(this, _source);
        _list.ItemSelection = _navigator.Selection;
        _navigator.Selection.Cascade = new HierarchyCascade<T, TKey>(_list, () => CascadesSelection);
    }

    internal override ListNode Body => _list;

    internal override SelectionMode SelectionModeUntyped => _navigator.Selection.Mode;

    internal override Node? ActiveRow => _navigator.ActiveNode;

    internal override bool IsLoadingItem(object item) => _list.IsLoading((T)item);

    internal override void SelectOnly(object item) => _navigator.Select(_list.IndexOf(_key((T)item)));

    internal override (int Position, int Size) PositionInSet(object item) =>
        _list.IndexOf(_key((T)item)) is >= 0 and int index ? _source.PositionInSet(index) : (0, 0);

    /// <summary>The list of visible rows inside the tree: its rows, scroll position and visible range.</summary>
    public HierarchyListNode<T, TKey> Rows => _list;

    /// <summary>The selection and the current item, as a hierarchy list of the application's own rows has them.</summary>
    public ItemNavigator<TKey> Navigator => _navigator;

    /// <summary>How many items can be selected.</summary>
    public SelectionMode SelectionKind
    {
        get => _navigator.Selection.Mode;
        set => _navigator.Selection.Mode = value;
    }

    /// <summary>
    /// The selected items' keys; tracked. While <see cref="TreeViewNode.CascadesSelection"/> is in effect, a key stands for everything
    /// under its item: what the user selects adds the keys of the items under it that the tree has read, and children read
    /// later are selected without a key of their own.
    /// </summary>
    public IReadOnlySet<TKey> SelectedKeys => _navigator.Selection.Keys;

    /// <summary>The current item's key, if there is one; tracked.</summary>
    public (bool HasItem, TKey Key) CurrentItem => _navigator.CurrentItem;

    /// <summary>
    /// The height of every row, <see cref="TreeViewNode.RowHeight"/> by default, or <see cref="float.NaN"/> for rows as high
    /// as their content, and at least that.
    /// </summary>
    public float ItemExtent
    {
        get => _list.FixedItemExtent;
        set => _list.FixedItemExtent = value;
    }

    internal void BindSelection(Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select) => _navigator.Selection.Bind(selected, select);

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

    internal void SetLoadingContent(Func<T, Node> content)
    {
        _loadingContent = content;
        _list.RebuildItems();
    }

    /// <summary>Makes an item current and scrolls it into view; it must be visible (its ancestors expanded).</summary>
    public void MoveCurrent(TKey key) => _navigator.MoveCurrent(key);

    // ---- Rows ----

    private Node CreateRow(HierarchyEntry<T> entry)
    {
        if (entry.IsPlaceholder)
            return _placeholder!(ItemPresenter, entry.Depth, ListPresenter.Boxed(_loadingContent?.Invoke(entry.Item) ?? AppTheme.Design.LoadingIndicator(16)));
        Node content = _content(entry.Item) ?? throw new InvalidOperationException("A tree's content returned null.");
        var row = new TreeRowNode(this, entry.Item!, entry.Depth, content);
        _navigator.NodeCreated(_key(entry.Item), row);
        _source.BindEnabled(row, entry.Item);
        _configure?.Invoke(entry.Item, row);

        // WinUI's TreeView (TreeView.xaml) gives its items ContentThemeTransition, ReorderThemeTransition and
        // EntranceThemeTransition (no stagger). Rows added or removed by expanding and collapsing are an add or delete
        // context, in which none of the three runs (LayoutTransition_partial.cpp: Reorder only in reorder contexts,
        // Content only in a content transition, Entrance only in the Entrance context), so they appear and go at once.
        // Not reproduced: the Entrance of the rows there when the tree first loads (28 px from below, Windows'
        // TAS_ENTERPAGE, 667 ms), because a list gives no entrance to the rows it starts with.
        return row;
    }

    internal override bool IsSelected(object item) => _navigator.IsSelected(_key((T)item));

    internal override bool IsPartiallySelected(object item) => _navigator.Selection.ContainsSome(_key((T)item));

    internal override bool ShowsFocus(object item) => _navigator.ShowsFocus(_key((T)item));

    internal override bool IsExpandedItem(object item) => _list.IsExpanded((T)item);

    internal override bool CanExpandItem(object item) => _list.CanExpand((T)item);

    internal override void Toggle(object item)
    {
        T value = (T)item;
        _list.SetExpanded(value, !Reactive.Untracked(() => _list.IsExpanded(value)));
    }

    internal override void OnItemPressed(object item, KeyModifiers modifiers) => _navigator.Press(_list.IndexOf(_key((T)item)), modifiers);

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        Size size = _list.Measure(pass, constraints);
        _list.SetPosition(new Point(padding.Left, padding.Top));
        return size;
    }
}

/// <summary>A row of a tree: what is clicked and what assistive technologies read, around the look the presenter gives it.</summary>
internal sealed class TreeRowNode : Node
{
    private readonly TreeViewNode _tree;
    private readonly object _item;
    private readonly Node _look;
    private readonly Edges _margin;

    public TreeRowNode(TreeViewNode tree, object item, int depth, Node content)
    {
        _tree = tree;
        _item = item;
        Depth = depth;
        Interaction.Click = OnClicked;
        Interaction.Semantics = new TreeViewItemSemantics(tree, item, depth);
        ListPresenter presenter = tree.ItemPresenter;
        _margin = presenter.ItemMargin(Orientation.Vertical);
        _look = ListPresenter.Boxed(presenter.TreeItem(new TreeItemContext(tree, this, item, depth), ListPresenter.Boxed(content)));
        AddChild(_look);
    }

    public object Item => _item;

    public int Depth { get; }

    /// <summary>What the presenter made of the row.</summary>
    internal Node Look => _look;

    /// <summary>The default look's backplate.</summary>
    internal TreeBackplate Plate => (TreeBackplate)_look;

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        float width = constraints.MaxWidth;
        float inner = MathF.Max(0, width - _margin.Left - _margin.Right), down = _margin.Top + _margin.Bottom;
        _look.SetPosition(new Point(padding.Left + _margin.Left, padding.Top + _margin.Top));
        if (constraints.HasBoundedHeight)
        {
            _look.Measure(pass, Constraints.Tight(new Size(inner, MathF.Max(0, constraints.MaxHeight - down))));
            return new Size(width, constraints.MaxHeight);
        }

        float least = MathF.Max(0, TreeViewNode.RowHeight - down);
        return new Size(width, _look.Measure(pass, new Constraints(inner, inner, least, float.PositiveInfinity)).Height + down);
    }

    private void OnClicked() => _tree.OnItemPressed(_item, Host?.PressModifiers ?? KeyModifiers.None);
}
