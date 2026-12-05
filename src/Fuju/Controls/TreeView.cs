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
            static depth => new TreeLoadingRow(depth));
    }
}

/// <summary>The non-generic part of a tree, for its rows.</summary>
public abstract class TreeViewNode : Node
{
    /// <summary>A row's height: <c>TreeViewItemMinHeight</c> (28) and the backplate's 2 px margins.</summary>
    public const float RowHeight = 32;

    /// <summary>The indentation per level (<c>TreeViewItem::UpdateIndentation</c>).</summary>
    public const float Indentation = 16;

    /// <summary>The chevron area's width: a 12 px box with 14 px of padding on each side.</summary>
    public const float ChevronWidth = 40;

    /// <summary>The chevron's size (<c>GlyphSize</c>).</summary>
    public const float GlyphSize = 8;

    private protected TreeViewNode()
    {
    }

    internal abstract bool IsSelected(object item);

    internal abstract bool ShowsFocus(object item);

    internal abstract bool IsExpandedItem(object item);

    internal abstract bool CanExpandItem(object item);

    internal abstract void Toggle(object item);

    internal abstract void OnItemPressed(object item, KeyModifiers modifiers, int clickCount);

    internal abstract Node CreateContent(object item);

    internal abstract void OnFocusStateChanged();

    internal abstract ListNode Body { get; }

    internal abstract SelectionMode SelectionModeUntyped { get; }

    internal abstract bool IsLoadingItem(object item);

    internal abstract void SelectOnly(object item);

    internal abstract (int Position, int Size) PositionInSet(object item);
}

/// <summary>A tree; see <see cref="UI.TreeView{T, TKey}(Func{IEnumerable{T}}, Func{T, TKey}, Func{T, IEnumerable{T}?}, Func{T, Node}, Func{T, bool}?)"/>.</summary>
/// <typeparam name="T">The item type.</typeparam>
/// <typeparam name="TKey">The key type.</typeparam>
public sealed partial class TreeViewNode<T, TKey> : TreeViewNode
    where TKey : notnull
{
    /// <summary>
    /// How long typed characters add up for type-ahead. Ours: WinUI's tree has no type-ahead and the WAI-ARIA tree pattern
    /// names no time; this is WinUI's combo box's 1 s (<c>ComboBox::HasSearchStringTimedOut</c>).
    /// </summary>
    public static readonly TimeSpan TypeAheadTimeout = TimeSpan.FromSeconds(1);

    private readonly Func<T, TKey> _key;
    private readonly Func<T, Node> _content;
    private readonly HierarchyListNode<T, TKey> _list;
    private readonly ItemSelection<TKey> _selection = new();
    private readonly Func<int, TKey> _keyAt;
    private readonly Func<TKey, int> _indexOf;
    private readonly FocusWatcher _watcher;
    private Func<T, string> _textOf = static item => item?.ToString() ?? "";
    private Action<T>? _invoked;
    private Action<TreeRowNode, T>? _prepareReorderRow;
    private Node? _dropIndicator;
    private readonly Func<int, Node>? _placeholder; // The loading row, only for a tree that loads its children.

    private TKey _currentKey = default!;
    private bool _hasCurrent;
    private bool _focusVisible;
    private int _currentVersion;
    private string _typed = "";
    private TimeSpan _typedAt;

    internal TreeViewNode(Func<IEnumerable<T>> roots, Func<T, TKey> key, Func<T, IEnumerable<T>?>? children,
        HierarchyListNode<T, TKey>.Loader? load, Func<T, Node> content, Func<T, bool>? hasChildren, Func<int, Node>? placeholder)
    {
        _key = key;
        _placeholder = placeholder;
        _content = content;
        _list = new HierarchyListNode<T, TKey>(roots, key, children, load, hasChildren, CreateRow);
        _list.Role(SemanticRole.GenericContainer); // Items are the tree's, not a list's.
        _list.ItemsTakePresses = true; // Rows are pressed, not selected as text.
        _list.FixedItemExtent = RowHeight;
        NodeInput.Of(_list).Focusability = Focusability.NotFocusable;
        _keyAt = i => _list.KeyAt(i);
        _indexOf = k => _list.IndexOf(k);
        _watcher = new FocusWatcher(this);
        AddChild(_list);
        AddChild(_watcher);

        NodeInput input = NodeInput.Of(this);
        input.Focusability = Focusability.Focusable;
        NodeInput.AddBehaviorKeyDown(this, OnKey);
        Interaction.AddFollower(_watcher);
        Interaction.Semantics = new TreeViewSemantics(this);
    }

    internal override ListNode Body => _list;

    internal override SelectionMode SelectionModeUntyped => _selection.Mode;

    internal override bool IsLoadingItem(object item) => _list.IsLoading((T)item);

    internal override void SelectOnly(object item)
    {
        TKey key = _key((T)item);
        SetCurrent(key);
        _selection.SelectOnly(key);
    }

    internal override (int Position, int Size) PositionInSet(object item)
    {
        int index = _list.IndexOf(_key((T)item));
        if (index < 0)
            return (0, 0);
        int depth = _list[index].Depth;
        int parent = _list.ParentIndexOf(index);
        int position = 0, size = 0;
        for (int i = parent + 1; i < _list.Count && _list[i].Depth >= depth; i++)
        {
            if (_list[i].Depth != depth || _list[i].IsPlaceholder)
                continue;
            size++;
            if (i <= index)
                position++;
        }

        return (position, size);
    }

    /// <summary>The list of visible rows inside the tree: its rows, scroll position and visible range.</summary>
    public HierarchyListNode<T, TKey> Rows => _list;

    /// <summary>How many items can be selected.</summary>
    public SelectionMode SelectionKind
    {
        get => _selection.Mode;
        set => _selection.Mode = value;
    }

    /// <summary>The selected items' keys; tracked.</summary>
    public IReadOnlySet<TKey> SelectedKeys => _selection.Keys;

    /// <summary>The current item's key, if there is one; tracked.</summary>
    public (bool HasItem, TKey Key) CurrentItem
    {
        get
        {
            Get(ref _currentVersion);
            return (_hasCurrent, _currentKey);
        }
    }

    internal Func<T, TKey> KeySelector => _key;

    internal object? ReorderController { get; set; }

    internal void SetDropIndicator(Node indicator)
    {
        if (_dropIndicator is not null)
            throw new InvalidOperationException("Drop indicator is already installed.");
        _dropIndicator = indicator;
        AddChild(indicator);
    }

    internal void SetReorderHook(Action<TreeRowNode, T> attachRow)
    {
        _prepareReorderRow = attachRow;
        int matCount = _list.MaterializedCount;
        for (int i = 0; i < matCount; i++)
        {
            if (_list.TryGetMaterializedAt(i, out _, out Node node) && node is TreeRowNode row)
                attachRow(row, (T)row.Item);
        }
    }

    internal void BindSelection(Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select) => _selection.Bind(selected, select);

    internal void SetInvoked(Action<T> invoked) => _invoked = invoked;

    internal void SetTextOf(Func<T, string> textOf) => _textOf = textOf;

    /// <summary>Makes an item current and scrolls it into view; it must be visible (its ancestors expanded).</summary>
    public void MoveCurrent(TKey key)
    {
        int index = _list.IndexOf(key);
        if (index < 0)
            throw new ArgumentException("No visible item has the key.", nameof(key));
        SetCurrent(key);
        _list.ScrollToIndex(index, ScrollAlignment.Nearest);
    }

    // ---- Rows ----

    private Node CreateRow(HierarchyEntry<T> entry)
    {
        if (entry.IsPlaceholder)
            return _placeholder!(entry.Depth);
        var row = new TreeRowNode(this, entry.Item!, entry.Depth);
        _prepareReorderRow?.Invoke(row, entry.Item!);

        // WinUI's TreeView (TreeView.xaml) gives its items ContentThemeTransition, ReorderThemeTransition and
        // EntranceThemeTransition (no stagger). Rows added or removed by expanding and collapsing are an add or delete
        // context, in which none of the three runs (LayoutTransition_partial.cpp: Reorder only in reorder contexts,
        // Content only in a content transition, Entrance only in the Entrance context), so they appear and go at once.
        // Not reproduced: the Entrance of the rows there when the tree first loads (28 px from below, Windows'
        // TAS_ENTERPAGE, 667 ms), because a list gives no entrance to the rows it starts with.
        return row;
    }

    internal override Node CreateContent(object item) => _content((T)item) ?? throw new InvalidOperationException("A tree's content returned null.");

    internal override bool IsSelected(object item) => _selection.Contains(_key((T)item));

    internal override bool ShowsFocus(object item)
    {
        Get(ref _currentVersion);
        return _hasCurrent && _focusVisible && EqualityComparer<TKey>.Default.Equals(_currentKey, _key((T)item));
    }

    internal override bool IsExpandedItem(object item) => _list.IsExpanded((T)item);

    internal override bool CanExpandItem(object item) => _list.CanExpand((T)item);

    internal override void Toggle(object item)
    {
        T value = (T)item;
        _list.SetExpanded(value, !Reactive.Untracked(() => _list.IsExpanded(value)));
    }

    internal override void OnItemPressed(object item, KeyModifiers modifiers, int clickCount)
    {
        T value = (T)item;
        TKey key = _key(value);
        int index = _list.IndexOf(key);
        if (index < 0)
            return;
        SetCurrent(key);
        KeyModifiers primary = Host?.Input.PrimaryModifier ?? KeyModifiers.Control;
        bool toggle = (modifiers & primary) != 0;
        bool range = (modifiers & KeyModifiers.Shift) != 0;
        if (range)
            _selection.SelectRange(index, _list.Count, _keyAt, _indexOf, add: toggle);
        else if (toggle)
            _selection.Toggle(key);
        else
            _selection.SelectOnly(key);
        if (!range && !toggle)
            _invoked?.Invoke(value);
    }

    internal override void OnFocusStateChanged()
    {
        bool visible = InteractionState is { IsFocusVisible: true };
        if (visible == _focusVisible)
            return;
        _focusVisible = visible;
        if (visible && (!_hasCurrent || _list.IndexOf(_currentKey) < 0))
        {
            int first = NextItem(Math.Min(_list.FirstVisibleIndex, _list.Count - 1) - 1, 1);
            if (first >= 0)
            {
                _currentKey = _list.KeyAt(first);
                _hasCurrent = true;
            }
        }

        Set(ref _currentVersion, _currentVersion + 1);
    }

    private void SetCurrent(TKey key)
    {
        _currentKey = key;
        _hasCurrent = true;
        Set(ref _currentVersion, _currentVersion + 1);
    }

    // ---- Keyboard ----

    /// <summary>The next row from <paramref name="index"/> in a direction that is an item, not a placeholder, or -1.</summary>
    private int NextItem(int index, int step)
    {
        for (int i = index + step; i >= 0 && i < _list.Count; i += step)
        {
            if (!_list[i].IsPlaceholder)
                return i;
        }

        return -1;
    }

    private void OnKey(KeyEventArgs e)
    {
        if (e.Target != this || _list.Count == 0)
            return;
        KeyModifiers modifiers = e.Modifiers;
        KeyModifiers primary = Host?.Input.PrimaryModifier ?? KeyModifiers.Control;
        bool shift = (modifiers & KeyModifiers.Shift) != 0;
        bool control = (modifiers & primary) != 0;
        if ((modifiers & KeyModifiers.Alt) != 0)
            return;
        int count = _list.Count;
        int index = _hasCurrent ? _list.IndexOf(_currentKey) : -1;
        if (index < 0)
            index = NextItem(Math.Min(_list.FirstVisibleIndex, count - 1) - 1, 1);
        if (index < 0)
            return;
        T item = _list[index].Item;
        bool rtl = IsRightToLeft;
        int page = Math.Max(1, (int)(_list.ViewportSizeUntracked.Height / RowHeight) - 1);
        Key key = e.Key;

        switch (key.Named)
        {
            case NamedKey.ArrowUp:
                MoveTo(NextItem(index, -1), shift, control);
                break;
            case NamedKey.ArrowDown:
                MoveTo(NextItem(index, 1), shift, control);
                break;
            case NamedKey.PageUp:
                MoveTo(NextItem(Math.Max(-1, index - page - 1), 1), shift, control);
                break;
            case NamedKey.PageDown:
                MoveTo(NextItem(Math.Min(count, index + page + 1), -1), shift, control);
                break;
            case NamedKey.Home:
                MoveTo(NextItem(-1, 1), shift, control);
                break;
            case NamedKey.End:
                MoveTo(NextItem(count, -1), shift, control);
                break;
            case NamedKey.ArrowLeft when !shift && !control:
            case NamedKey.ArrowRight when !shift && !control:
            {
                bool collapse = (key.Named == NamedKey.ArrowLeft) != rtl;
                bool expanded = Reactive.Untracked(() => _list.IsExpanded(item));
                if (collapse)
                {
                    if (expanded)
                    {
                        _list.SetExpanded(item, false);
                        break;
                    }

                    int parent = _list.ParentIndexOf(index);
                    if (parent < 0)
                        return;
                    MoveTo(parent, false, false);
                    break;
                }

                if (!expanded)
                {
                    if (!Reactive.Untracked(() => _list.CanExpand(item)))
                        return;
                    _list.SetExpanded(item, true);
                    break;
                }

                int child = index + 1 < count && _list[index + 1].Depth > _list[index].Depth && !_list[index + 1].IsPlaceholder ? index + 1 : -1;
                if (child < 0)
                    return;
                MoveTo(child, false, false);
                break;
            }

            case NamedKey.Enter:
                if (_invoked is null)
                    return;
                _invoked(item);
                break;
            default:
                if (key == Key.Space)
                {
                    TKey k = _key(item);
                    SetCurrent(k);
                    if (shift)
                        _selection.SelectRange(index, count, _keyAt, _indexOf, add: control);
                    else if (control)
                        _selection.Toggle(k);
                    else
                        _selection.SelectOnly(k);
                    break;
                }

                if (control && !shift && key.IsCharacter && (key.CodePoint == 'a' || key.CodePoint == 'A'))
                {
                    _selection.SelectAll(count, _keyAt);
                    break;
                }

                if ((modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0 || !key.IsCharacter)
                    return;
                if (key.CodePoint == '*')
                {
                    ExpandSiblings(index);
                    break;
                }

                if (key.CodePoint > ' ' && TypeAhead(index, key.CodePoint))
                    break;
                return;
        }

        e.Handled = true;
    }

    private void MoveTo(int index, bool shift, bool control)
    {
        if (index < 0)
            return;
        TKey key = _list.KeyAt(index);
        SetCurrent(key);
        _list.ScrollToIndex(index, ScrollAlignment.Nearest);
        if (shift)
            _selection.SelectRange(index, _list.Count, _keyAt, _indexOf, add: control);
        else if (!control)
            _selection.SelectOnly(key);
    }

    /// <summary><c>*</c>: expands every sibling of the item at an index that can be expanded.</summary>
    private void ExpandSiblings(int index)
    {
        int parent = _list.ParentIndexOf(index);
        int depth = _list[index].Depth;
        var siblings = new List<T>();
        for (int i = parent + 1; i < _list.Count && _list[i].Depth >= depth; i++)
        {
            if (_list[i].Depth == depth && !_list[i].IsPlaceholder)
                siblings.Add(_list[i].Item);
        }

        TKey current = _list.KeyAt(index);
        foreach (T sibling in siblings)
        {
            if (Reactive.Untracked(() => _list.CanExpand(sibling)))
                _list.SetExpanded(sibling, true);
        }

        SetCurrent(current);
    }

    /// <summary>Type-ahead: moves to the next item whose text starts with the characters typed lately.</summary>
    private bool TypeAhead(int index, int codePoint)
    {
        TimeSpan now = Host?.Clock.Now ?? TimeSpan.Zero;
        string typed = char.ConvertFromUtf32(codePoint);
        bool continuing = _typed.Length > 0 && now - _typedAt < TypeAheadTimeout;
        _typed = continuing ? _typed + typed : typed;
        _typedAt = now;

        // A new search starts after the current item; a longer prefix may still match the current one. Repeating one
        // character cycles through the items starting with it.
        bool repeated = _typed.Length > typed.Length && _typed.Replace(typed, "", StringComparison.Ordinal).Length == 0; // By code point: a key outside the BMP is two units.
        string prefix = repeated ? typed : _typed;
        int start = continuing && !repeated ? index : index + 1;
        int count = _list.Count;
        for (int n = 0; n < count; n++)
        {
            int i = (start + n) % count;
            if (_list[i].IsPlaceholder)
                continue;
            if (_textOf(_list[i].Item).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                MoveTo(i, false, false);
                return true;
            }
        }

        return true; // Typed characters are the tree's, even when nothing matches.
    }

    // ---- Layout ----

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        Size size = _list.Measure(pass, constraints);
        _list.SetPosition(new Point(padding.Left, padding.Top));
        _watcher.Measure(pass, Constraints.Tight(default));
        if (_dropIndicator is not null)
        {
            _dropIndicator.Measure(pass, Constraints.Tight(size));
            _dropIndicator.SetPosition(new Point(padding.Left, padding.Top));
        }

        return size;
    }

    /// <summary>Told when the tree's focus state changes, through the follower link; has no size.</summary>
    private sealed class FocusWatcher(TreeViewNode tree) : Node
    {
        /// <inheritdoc/>
        protected internal override void OnStateSourceChanged() => tree.OnFocusStateChanged();

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;
    }
}

/// <summary>A tree row: the backplate inset in the row, holding the indentation, the chevron and the content.</summary>
internal sealed class TreeRowNode : Node
{
    private readonly TreeViewNode _tree;
    private readonly object _item;
    private readonly TreeBackplate _plate;

    public TreeRowNode(TreeViewNode tree, object item, int depth)
    {
        _tree = tree;
        _item = item;
        Depth = depth;
        _plate = new TreeBackplate(this, tree, item, depth);
        AddChild(_plate);
        NodeInput.Of(this).Focusability = Focusability.NotFocusable;
        Interaction.Click = OnClicked;
        Interaction.Semantics = new TreeViewItemSemantics(tree, item, depth);
        _plate.InteractionStateFrom(this);
    }

    public object Item => _item;

    public int Depth { get; }

    internal TreeBackplate Plate => _plate;

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        float width = constraints.MaxWidth;
        float height = constraints.HasBoundedHeight ? constraints.MaxHeight : TreeViewNode.RowHeight;
        _plate.Measure(pass, Constraints.Tight(new Size(MathF.Max(0, width - 8), MathF.Max(0, height - 4))));
        _plate.SetPosition(new Point(padding.Left + 4, padding.Top + 2)); // TreeViewItemPresenterMargin: symmetric, so not mirrored.
        return new Size(width, height);
    }

    private void OnClicked()
    {
        WindowHost? host = Host;
        _tree.OnItemPressed(_item, host?.PressModifiers ?? KeyModifiers.None, host is { PressClickCount: > 0 } ? host.PressClickCount : 1);
    }
}

/// <summary>A row's backplate: states, selection indicator, focus visual, indentation, chevron and content.</summary>
internal sealed class TreeBackplate : Node
{
    private readonly TreeViewNode _tree;
    private readonly TreeChevron _chevron;
    private readonly Node _content;
    private readonly int _depth;
    private bool _selected;
    private bool _focused;

    public TreeBackplate(TreeRowNode row, TreeViewNode tree, object item, int depth)
    {
        _tree = tree;
        _depth = depth;
        _chevron = new TreeChevron(tree, item);
        Node content = tree.CreateContent(item);
        if (content.IsFragment)
        {
            var wrapper = new StackLayout();
            wrapper.Add(content);
            content = wrapper;
        }

        _content = content;
        AddChild(_chevron);
        AddChild(content);
        ClipsContent = true;
        this.Style(() => tree.IsSelected(item) ? TreeViewStyles.ItemSelected : TreeViewStyles.Item);
        Binding<bool>.Start(this, () => tree.IsSelected(item), static (n, v) => ((TreeBackplate)n).SetSelected(v));
        Binding<bool>.Start(this, () => tree.ShowsFocus(item), static (n, v) => ((TreeBackplate)n).SetFocused(v));
    }

    internal bool IsSelected => _selected;

    internal bool ShowsFocus => _focused;

    internal TreeChevron Chevron => _chevron;

    private void SetSelected(bool selected)
    {
        if (selected == _selected)
            return;
        _selected = selected;
        InvalidateOwnPaint();
    }

    private void SetFocused(bool focused)
    {
        if (focused == _focused)
            return;
        _focused = focused;
        InvalidateOwnPaint();
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        float width = constraints.MaxWidth;
        float height = constraints.MaxHeight;
        float indent = _depth * TreeViewNode.Indentation;
        bool rtl = pass.RightToLeft;
        _chevron.Measure(pass, Constraints.Tight(new Size(TreeViewNode.ChevronWidth, height)));
        _chevron.SetPosition(new Point(rtl ? width - indent - TreeViewNode.ChevronWidth : indent, 0));

        // TreeViewItemPresenterPadding: 3 above, 5 below; the content at least 20 high, centred in what is left.
        float start = indent + TreeViewNode.ChevronWidth;
        float available = MathF.Max(0, width - start);
        Size size = _content.IsVisible ? _content.Measure(pass, new Constraints(0, available, 0, MathF.Max(0, height - 8))) : default;
        float y = 3 + ((MathF.Max(20, height - 8) - size.Height) / 2);
        _content.SetPosition(new Point(rtl ? width - start - size.Width : start, y));
        return new Size(width, height);
    }

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        Theme theme = Host!.PaintEnvironment.Theme;
        Size size = Size;
        if (_selected)
        {
            // The selection indicator: 3 × 16, at the backplate's start edge, centred, rounded 2 (RadiusX/Y).
            float x = IsRightToLeft ? size.Width - 3 : 0;
            Color color = theme.Get(IsEffectivelyEnabled ? TreeViewStyles.SelectionIndicator : TreeViewStyles.SelectionIndicatorDisabled);
            context.FillQuad(new Rect(x, (size.Height - 16) / 2, 3, 16), color, default, default, new CornerRadii(1.5f));
        }

        if (_focused)
        {
            // Fluent's focus visual inside the backplate: 2 px outer, 1 px inner.
            Color outer = theme.Get(ThemeColors.FocusOuter);
            Color inner = theme.Get(ThemeColors.FocusInner);
            context.FillQuad(new Rect(0, 0, size.Width, size.Height), default, outer, new Edges(2, 2, 2, 2), new CornerRadii(4));
            context.FillQuad(new Rect(2, 2, MathF.Max(0, size.Width - 4), MathF.Max(0, size.Height - 4)), default, inner, new Edges(1, 1, 1, 1), new CornerRadii(2));
        }
    }
}

/// <summary>The chevron area: a press expands or collapses the item; the glyph points to the end edge or down.</summary>
internal sealed class TreeChevron : Node, IPointerTracker
{
    private readonly TreeViewNode _tree;
    private readonly object _item;
    private readonly IconNode _glyph;
    private bool _expanded;

    public TreeChevron(TreeViewNode tree, object item)
    {
        _tree = tree;
        _item = item;
        _glyph = UI.Icon(Glyphs.ChevronEnd);
        _glyph.Width(TreeViewNode.GlyphSize).Height(TreeViewNode.GlyphSize);
        AddChild(_glyph);
        Binding<bool>.Start(this, () => tree.IsExpandedItem(item), static (n, v) => ((TreeChevron)n).SetExpanded(v));
        Binding<bool>.Start(this, () => tree.CanExpandItem(item), static (n, v) => ((TreeChevron)n).SetCanExpand(v));
    }

    internal bool IsExpanded => _expanded;

    internal bool ShowsGlyph => _glyph.IsVisible;

    private void SetExpanded(bool expanded)
    {
        _expanded = expanded;
        _glyph.IconPath = expanded ? Glyphs.ChevronDown : Glyphs.ChevronEnd;
    }

    private void SetCanExpand(bool canExpand) => _glyph.IsVisible = canExpand; // GlyphOpacity 0 for a leaf.

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        Size own = constraints.Min;
        _glyph.Measure(pass, Constraints.Tight(new Size(TreeViewNode.GlyphSize, TreeViewNode.GlyphSize)));
        _glyph.SetPosition(new Point((own.Width - TreeViewNode.GlyphSize) / 2, (own.Height - TreeViewNode.GlyphSize) / 2));
        return own;
    }

    public bool TracksPointer => _glyph.IsVisible && IsEffectivelyEnabled; // A leaf, or a disabled tree, takes no press here.

    public void PointerPressed(Point position) => _tree.Toggle(_item);

    public void PointerMoved(Point position)
    {
    }

    public bool PointerReleased(Point position) => true; // The press expanded or collapsed: no click, no selection.

    public void PointerCancelled()
    {
    }
}

/// <summary>The row under an item whose children are loading: the design's loading indicator where the children will be.</summary>
internal sealed class TreeLoadingRow : Node
{
    private readonly Node _ring;
    private readonly int _depth;

    public TreeLoadingRow(int depth)
    {
        _depth = depth;
        _ring = AppTheme.Design.LoadingIndicator(16);
        AddChild(_ring);
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        float width = constraints.MaxWidth;
        float height = constraints.HasBoundedHeight ? constraints.MaxHeight : TreeViewNode.RowHeight;
        _ring.Measure(pass, Constraints.Tight(new Size(16, 16)));
        float x = 4 + (_depth * TreeViewNode.Indentation) + TreeViewNode.ChevronWidth;
        _ring.SetPosition(new Point(pass.RightToLeft ? width - x - 16 : x, (height - 16) / 2));
        return new Size(width, height);
    }
}
