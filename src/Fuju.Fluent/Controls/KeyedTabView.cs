using Fuju.Accessibility;
using Fuju.Platform;

namespace Fuju.Fluent;

public static partial class FluentUI
{
    /// <summary>
    /// Tabs made from the application's own list: WinUI's <c>TabView</c> with an items source. The application removes a
    /// tab (its close button calls the <see cref="TabViewItem"/>'s close request), reorders the list (a tab dragged along the
    /// strip calls <paramref name="move"/>) and adds to it (the add button calls <paramref name="add"/>); the strip follows.
    /// </summary>
    /// <param name="items">The tabs' items, as <c>For</c> takes them; tracked.</param>
    /// <param name="key">Identifies an item across changes; keys must be unique.</param>
    /// <param name="tab">
    /// Makes an item's tab (<see cref="TabViewItem(ContentSlot, Func{Node}, Action?, IconSlot?)"/>): once per key, and again, tracked, when what it
    /// read changes or another item arrives with the same key, which updates the header and the close request.
    /// </param>
    /// <param name="selected">The selected item's key; tracked.</param>
    /// <param name="select">Selects an item by key.</param>
    /// <param name="move">Called when a tab is dropped at another place: the item and its new index. Without it tabs cannot be dragged.</param>
    /// <param name="add">Called by the add button; without it there is none.</param>
    /// <remarks>
    /// <para>
    /// Look and keyboard as <see cref="TabView(Func{int}, Action{int}, TabViewItem[])"/>; with <paramref name="move"/>,
    /// <c>Alt</c>+<c>Shift</c>+an arrow also moves the focused tab one place that way. The add button is WinUI's: 32 x 24,
    /// radius 4, a 12 px plus, the subtle fills, 3 px after the strip.
    /// </para>
    /// <para>
    /// A dragged tab follows the pointer at 80 % opacity (WinUI's reorder opacity) once it has moved twice the system's
    /// drag threshold (WinUI's <c>TabViewItem::IsOutsideDragRectangle</c>: <c>SM_CXDRAG</c> x 2), while the tabs it passes
    /// slide aside to open the place it would drop at. Held beyond an end of a strip that overflows, it scrolls the strip.
    /// </para>
    /// <para>
    /// When the selected tab goes away, the tab at its index (or the new last one) is selected, as WinUI does. A tab's
    /// content is created when it is selected and destroyed when another is. Tabs that change places slide there
    /// (<see cref="FluentMotion.PointToPoint"/>) and a new one fades in; a removed one goes at once, as in a WinUI strip
    /// with an items source, which drops its add and delete transitions (<c>UpdateListViewItemContainerTransitions</c>).
    /// </para>
    /// <para>
    /// Tabs can also be torn out vertically into new top-level windows with
    /// <see cref="FluentModifiers.OnTabTearOut{T, TKey}"/> or <see cref="FluentModifiers.TearOutToWindow{T, TKey}"/>, and
    /// dropped on another tab view's strip with <see cref="FluentModifiers.OnTabStripDrop{T, TKey}"/>.
    /// </para>
    /// </remarks>
    public static KeyedTabViewNode<T, TKey> TabView<T, TKey>(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, TabViewItem> tab, Func<TKey> selected,
        Action<TKey> select, Action<T, int>? move = null, Action? add = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(tab);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(select);
        return new KeyedTabViewNode<T, TKey>(items, key, tab, selected, select, move, add);
    }
}

/// <summary>The tabs made by <see cref="FluentUI.TabView{T, TKey}"/>.</summary>
public sealed class KeyedTabViewNode<T, TKey> : TabViewBase, ISemanticBehaviour, ITabDropSite<T>
    where TKey : notnull
{
    private const float DragThreshold = 8; // 2 x 4, the drag threshold of a platform without drag and drop (the test platform's).

    private readonly Func<IEnumerable<T>> _items;
    private readonly Func<T, TKey> _key;
    private readonly Func<T, TabViewItem> _tab;
    private readonly Func<TKey> _selected;
    private readonly Action<TKey> _select;
    private readonly Action<T, int>? _move;
    private readonly List<Entry> _next = [];
    private readonly Signal<bool> _selectedPresent = new(false);
    private int _selectedIndex = -1;
    private Action<T, Node>? _itemContainer;
    private Action<TabTearOutEventArgs<T>>? _tearOut;
    private Func<T, bool>? _canTearOut;
    private Func<T, bool>? _canLeave;
    private float _tearOutThreshold = DefaultTearOutThreshold;
    private bool _tearingOut;
    private Action<T>? _removeDropped;
    private Action<TabDragStartingEventArgs<T>>? _dragStarting;
    private Action<TabDragCompletedEventArgs<T>>? _dragCompleted;
    private ITabDropSite<T>? _over;                 // The other strip the dragged tab is held over.
    private Action<TabStripDropEventArgs<T>>? _drop;
    private Func<TabStripDropEventArgs<T>, bool>? _canDrop;
    private TabStripDropEventArgs<T>? _offered;     // The tab held over this strip, and whether it may be dropped.
    private bool _offerAccepted;
    private float _offeredWidth;

    /// <summary>The default vertical distance outside the tab strip that begins tearing a tab out, in logical pixels.</summary>
    public const float DefaultTearOutThreshold = 40f;

    /// <summary>Whether a tab is currently being dragged past the tear-out threshold outside the strip.</summary>
    public bool IsTearingOut => _tearingOut;

    internal KeyedTabViewNode(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, TabViewItem> tab, Func<TKey> selected, Action<TKey> select,
        Action<T, int>? move, Action? add)
    {
        _items = items;
        _key = key;
        _tab = tab;
        _selected = selected;
        _select = select;
        _move = move;
        if (add is not null)
            SetAdd(add);
        Effect.Start(Reconcile);
        Start(() =>
        {
            // Rebuilt when the selection changes, or when the selected item comes or goes; not on other changes.
            TKey current = _selected();
            _ = _selectedPresent.Value;
            int index = IndexOf(current);
            return index < 0 ? null : Reactive.Untracked(Tabs[index].Tab.Peek().Content);
        });
    }

    /// <summary>The tab headers in order, for tests and styling.</summary>
    public Node[] Headers
    {
        get
        {
            var headers = new Node[Tabs.Count];
            for (int i = 0; i < headers.Length; i++)
                headers[i] = Tabs[i].Header;
            return headers;
        }
    }

    /// <summary>The index of the selected tab, or -1.</summary>
    public int SelectedIndex => _selectedIndex;

    internal override int CurrentIndex => IndexOf(_selected());

    internal override void OnSelected(int index)
    {
        _selectedIndex = index;
        base.OnSelected(index);
    }

    internal override bool CanMoveTabs => _move is not null;

    internal override void MoveTab(TabHeader tab, int index)
    {
        if (((Entry)tab).Item.Peek() is { } item)
            _move?.Invoke(item, index);
    }

    private int IndexOf(TKey key)
    {
        for (int i = 0; i < Tabs.Count; i++)
        {
            if (EqualityComparer<TKey>.Default.Equals(((Entry)Tabs[i]).Key, key))
                return i;
        }

        return -1;
    }

    /// <summary>The items changed: headers are kept by key, created for new keys, removed for gone ones, and put in order.</summary>
    private void Reconcile()
    {
        int oldSelected = _selectedIndex;
        TKey? selectedKey = oldSelected >= 0 && oldSelected < Tabs.Count ? ((Entry)Tabs[oldSelected]).Key : default;
        RememberPlaces();
        _next.Clear();
        foreach (T item in _items())
        {
            TKey k = _key(item);
            for (int i = 0; i < _next.Count; i++)
            {
                if (EqualityComparer<TKey>.Default.Equals(_next[i].Key, k))
                    throw new InvalidOperationException("TabView received the same key twice.");
            }

            int kept = IndexOf(k);
            Entry entry;
            if (kept < 0)
            {
                entry = NewEntryInScope(item, k);
            }
            else
            {
                entry = (Entry)Tabs[kept];
                entry.Item.Value = item; // Its header is made again from the new item.
            }

            _next.Add(entry);
        }

        // Gone headers leave the row; the rest are put in the new order, keeping their nodes and state.
        for (int i = 0; i < Tabs.Count; i++)
        {
            var old = (Entry)Tabs[i];
            if (_next.Contains(old))
                continue;
            DetachHeader(old);
            old.Scope?.Dispose(); // Its bindings stop with it.
        }

        Tabs.Clear();
        Tabs.AddRange(_next);
        _next.Clear();
        ArrangeHeaders();
        AfterTabsChanged();
        if (Dragging is null)
            LeaveDrag();

        // The selected tab's index follows the changes before it (the binding updates it only when the key changes).
        _selectedIndex = IndexOf(Reactive.Untracked(_selected));
        _selectedPresent.Value = _selectedIndex >= 0;
        if (_selectedIndex >= 0 && (_selectedIndex != oldSelected || selectedKey is null ||
            !EqualityComparer<TKey>.Default.Equals(selectedKey, ((Entry)Tabs[_selectedIndex]).Key)))
        {
            Reveal(Tabs[_selectedIndex]);
        }

        // The selected tab went away: WinUI selects the one at its index, or the new last one.
        if (oldSelected >= 0 && selectedKey is not null && IndexOf(selectedKey) < 0 && Tabs.Count > 0)
            _select(((Entry)Tabs[Math.Min(oldSelected, Tabs.Count - 1)]).Key);
    }

    /// <summary>A new tab, built in a scope of its own (as <c>For</c> gives each item), disposed when the tab goes.</summary>
    private Entry NewEntryInScope(T item, TKey k)
    {
        var scope = new Scope(Scope.Current);
        try
        {
            Entry entry = scope.Run(() => Reactive.Untracked(() => NewEntry(item, k)));
            entry.Scope = scope;
            return entry;
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }

    private Entry NewEntry(T item, TKey k)
    {
        // The template runs here, tracked: again when what it read changes or the key's item is replaced.
        var current = new Signal<T>(item);
        Entry? entry = null;
        Effect.Start(() =>
        {
            TabViewItem tab = _tab(current.Value!) ?? throw new InvalidOperationException("A tab template returned null.");
            if (entry is null)
                entry = new Entry(k, current, tab, () => _select(k));
            else
                entry.Tab.Value = tab;
        });
        Entry made = entry!;
        BuildHeader(made, () => EqualityComparer<TKey>.Default.Equals(_selected(), k), made.Select);
        if (HasArranged)
            made.Header.Enter(static s => s.Opacity(0), FluentMotion.ControlFaster); // Beside those that slide aside for it.
        FollowDrags(made);
        made.Tab.Peek().ApplyItemContainer(made.Header);
        _itemContainer?.Invoke(item, made.Header);
        return made;
    }

    private void FollowDrags(Entry entry)
    {
        if (entry.HasDrag || (_move is null && _tearOut is null && !CanDropElsewhere))
            return;
        entry.HasDrag = true;
        entry.Header.Draggable(e => OnDrag(entry, e), DragThreshold, systemMultiple: 2,
            pointers: DragPointers.Mouse | DragPointers.Pen | DragPointers.HeldTouch);
    }

    private void FollowDrags()
    {
        for (int i = 0; i < Tabs.Count; i++)
            FollowDrags((Entry)Tabs[i]);
    }

    // ---- Configuration ----

    internal void ConfigureItemContainer(Action<T, Node> configure)
    {
        _itemContainer += configure;
        for (int i = 0; i < Tabs.Count; i++)
        {
            var entry = (Entry)Tabs[i];
            entry.Scope!.Run(() => configure(entry.Item.Peek()!, entry.Header));
        }
    }

    internal void ConfigureTearOut(Action<TabTearOutEventArgs<T>> handler, Func<T, bool>? canTearOut, float threshold)
    {
        if (float.IsNaN(threshold) || threshold < 0f)
            throw new ArgumentOutOfRangeException(nameof(threshold), "Tear-out threshold must be non-negative.");
        _tearOut = handler;
        _canTearOut = _canLeave = canTearOut;
        _tearOutThreshold = threshold;
        FollowDrags();
    }

    /// <summary>What takes a tab dropped on another strip out of this one's items, and which tabs may go there.</summary>
    internal void ConfigureRemoval(Action<T> remove, Func<T, bool>? canLeave)
    {
        _removeDropped = remove;
        _canLeave = canLeave;
        FollowDrags();
    }

    internal void ConfigureDragStarting(Action<TabDragStartingEventArgs<T>> handler) => _dragStarting = handler;

    internal void ConfigureDragCompleted(Action<TabDragCompletedEventArgs<T>> handler)
    {
        _dragCompleted = handler;
        FollowDrags();
    }

    internal void ConfigureDrop(Action<TabStripDropEventArgs<T>> drop, Func<TabStripDropEventArgs<T>, bool>? canDrop)
    {
        _drop = drop;
        _canDrop = canDrop;
        if (IsMounted)
            TabDropSites.Add(this);
    }

    /// <inheritdoc/>
    protected override void OnMount()
    {
        base.OnMount();
        if (_drop is not null)
            TabDropSites.Add(this);
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        TabDropSites.Remove(this);
        base.OnUnmount();
    }

    // ---- Dragging a tab of this strip ----

    /// <summary>Whether something takes a tab dropped on another strip out of this one.</summary>
    private bool CanDropElsewhere => _removeDropped is not null || _dragCompleted is not null;

    private void OnDrag(Entry entry, DragEventArgs e)
    {
        if (e.Phase == DragPhase.Started)
        {
            if (_dragStarting is { } starting && entry.Item.Peek() is { } dragged)
            {
                var args = new TabDragStartingEventArgs<T>(dragged, entry.Tab.Peek());
                starting(args);
                if (args.Cancel)
                    return;
            }

            BeginDrag(entry, e);
            return;
        }

        if (Dragging != entry)
            return;
        if (e.Phase == DragPhase.Moved)
        {
            DragTo(e.WindowPosition, e.Total);
            return;
        }

        bool ended = e.Phase == DragPhase.Ended;
        if (ended)
            DragTo(e.WindowPosition, e.Total); // Where it is released.
        bool tearingOut = _tearingOut;
        ITabDropSite<T>? over = _over;
        int from = Tabs.IndexOf(entry), to = DropIndex;
        TabViewItem tab = entry.Tab.Peek();
        WindowHost? host = WindowHost;
        TabStripDropEventArgs<T>? drop = ended ? over?.Take() : null;
        LeaveDrag();
        EndDrag();
        if (entry.Item.Peek() is not { } item)
            return;
        TabDragResult result = TabDragResult.None;
        if (drop is not null)
        {
            result = TabDragResult.DroppedOnStrip;
            over!.Drop(drop);
            _removeDropped?.Invoke(item);
        }
        else if (ended && tearingOut && _tearOut is not null && host is not null)
        {
            result = TabDragResult.DroppedOutside;
            Point at = e.WindowPosition, start = e.StartPosition;
            Point origin = host.Window.Position;
            _tearOut(new TabTearOutEventArgs<T>(item, tab, at, new Point(origin.X + at.X - start.X, origin.Y + at.Y - start.Y), host));
        }
        else if (ended && _move is not null && from >= 0 && to >= 0 && to != from)
        {
            result = TabDragResult.Reordered;
            _move(item, to);
        }

        _dragCompleted?.Invoke(new TabDragCompletedEventArgs<T>(item, tab, result));
    }

    internal override bool DragsOut(TabHeader tab, Point window)
    {
        bool may = ((Entry)tab).Item.Peek() is { };
        T item = ((Entry)tab).Item.Peek();
        bool overOther = may && CanDropElsewhere && !IsOverStrip(window) && (_canLeave is null || _canLeave(item)) && Offer((Entry)tab, item, window);
        if (!overOther)
        {
            _over?.Leave();
            _over = null;
        }

        Rect strip = Strip.BoundsInWindow;
        float outside = window.Y < strip.Y ? strip.Y - window.Y : window.Y > strip.Bottom ? window.Y - strip.Bottom : 0;
        _tearingOut = !overOther && may && _tearOut is not null && outside >= _tearOutThreshold && (_canTearOut is null || _canTearOut(item));
        return overOther || _tearingOut;
    }

    /// <summary>Offers a dragged tab to the strip the pointer is over, in this window or another.</summary>
    private bool Offer(Entry entry, T item, Point window)
    {
        if (WindowHost is not { } host)
            return false;
        List<TabViewBase> sites = TabDropSites.All;
        for (int i = sites.Count - 1; i >= 0; i--)
        {
            if (sites[i] == this || sites[i] is not ITabDropSite<T> site || sites[i].WindowHost is not { IsClosed: false } other)
                continue;
            Point at = window;
            if (other != host)
            {
                // What is over this window is this window's. Windows at one position are those of a system that does not
                // say where its windows are.
                Point mine = host.Window.Position, theirs = other.Window.Position;
                if (mine == theirs || (window.X >= 0 && window.X < host.Size.Width && window.Y >= 0 && window.Y < host.Size.Height))
                    continue;
                at = new Point(window.X + mine.X - theirs.X, window.Y + mine.Y - theirs.Y);
            }

            if (!sites[i].IsOverStrip(at) || !site.Hold(item, entry.Tab.Peek(), this, at, entry.Header.Bounds.Size.Width))
                continue;
            if (_over != site)
                _over?.Leave();
            _over = site;
            return true;
        }

        return false;
    }

    private void LeaveDrag()
    {
        _over?.Leave();
        _over = null;
        _tearingOut = false;
    }

    // The strip and its headers describe themselves: the node adds nothing.
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;

    // ---- A tab of another strip ----

    bool ITabDropSite<T>.Hold(T item, TabViewItem tab, TabViewBase source, Point window, float width)
    {
        int index = InsertionIndex(window);
        if (_offered is not { } offered || offered.Index != index || offered.Source != source || offered.Tab != tab)
        {
            _offered = new TabStripDropEventArgs<T>(item, tab, index, source);
            _offerAccepted = _canDrop is null || _canDrop(_offered);
        }

        _offeredWidth = width;
        SetGap(_offerAccepted ? index : -1, width);
        return _offerAccepted;
    }

    internal override void OnGapScrolled()
    {
        if (_offered is { } offered)
            ((ITabDropSite<T>)this).Hold(offered.Item, offered.Tab, offered.Source, GapPoint, _offeredWidth);
    }

    void ITabDropSite<T>.Leave()
    {
        _offered = null;
        SetGap(-1);
    }

    TabStripDropEventArgs<T>? ITabDropSite<T>.Take() => _offerAccepted ? _offered : null;

    void ITabDropSite<T>.Drop(TabStripDropEventArgs<T> e) => _drop?.Invoke(e);

    private sealed class Entry(TKey key, Signal<T> item, TabViewItem tab, Action select) : TabHeader(tab, select)
    {
        public TKey Key { get; } = key;

        /// <summary>The key's item, which may be replaced by another with the same key.</summary>
        public Signal<T> Item { get; } = item;

        public bool HasDrag { get; set; }

        public Scope? Scope { get; set; }
    }
}

/// <summary>A strip that takes tabs of others: what the strip a tab is dragged from tells it.</summary>
internal interface ITabDropSite<T>
{
    /// <summary>A tab is held over the strip at a point of its window. Returns whether it may be dropped there.</summary>
    bool Hold(T item, TabViewItem tab, TabViewBase source, Point window, float width);

    /// <summary>The tab is no longer held over the strip.</summary>
    void Leave();

    /// <summary>What to drop, if the tab may be.</summary>
    TabStripDropEventArgs<T>? Take();

    /// <summary>The tab is dropped.</summary>
    void Drop(TabStripDropEventArgs<T> e);
}

/// <summary>The strips on screen that take tabs of others: only those given <see cref="FluentModifiers.OnTabStripDrop{T, TKey}"/>.</summary>
file static class TabDropSites
{
    [ThreadStatic]
    private static List<TabViewBase>? t_all; // Windows live on the UI thread.

    public static List<TabViewBase> All => t_all ??= [];

    public static void Add(TabViewBase site)
    {
        if (!All.Contains(site))
            All.Add(site);
    }

    public static void Remove(TabViewBase site) => t_all?.Remove(site);
}

/// <summary>What became of a dragged tab: <see cref="TabDragCompletedEventArgs{T}.Result"/>.</summary>
public enum TabDragResult : byte
{
    /// <summary>Nothing: the drag was cancelled, or the tab dropped where it was.</summary>
    None,

    /// <summary>It was dropped at another place of its strip.</summary>
    Reordered,

    /// <summary>It was dropped on another tab view's strip, which took it.</summary>
    DroppedOnStrip,

    /// <summary>It was torn out: dropped outside every strip.</summary>
    DroppedOutside,
}

/// <summary>A tab that is about to be dragged (WinUI's <c>TabDragStarting</c>).</summary>
/// <typeparam name="T">The tab item type.</typeparam>
public sealed class TabDragStartingEventArgs<T>
{
    internal TabDragStartingEventArgs(T item, TabViewItem tab)
    {
        Item = item;
        Tab = tab;
    }

    /// <summary>The item whose tab is dragged.</summary>
    public T Item { get; }

    /// <summary>The tab descriptor generated for <see cref="Item"/>.</summary>
    public TabViewItem Tab { get; }

    /// <summary>Set it to leave the tab where it is.</summary>
    public bool Cancel { get; set; }
}

/// <summary>A tab whose drag ended (WinUI's <c>TabDragCompleted</c>).</summary>
/// <typeparam name="T">The tab item type.</typeparam>
public sealed class TabDragCompletedEventArgs<T>
{
    internal TabDragCompletedEventArgs(T item, TabViewItem tab, TabDragResult result)
    {
        Item = item;
        Tab = tab;
        Result = result;
    }

    /// <summary>The item whose tab was dragged.</summary>
    public T Item { get; }

    /// <summary>The tab descriptor generated for <see cref="Item"/>.</summary>
    public TabViewItem Tab { get; }

    /// <summary>What became of the tab.</summary>
    public TabDragResult Result { get; }
}

/// <summary>A tab of another strip held over or dropped on a strip (WinUI's <c>TabStripDragOver</c> and <c>TabStripDrop</c>).</summary>
/// <typeparam name="T">The tab item type.</typeparam>
public sealed class TabStripDropEventArgs<T>
{
    internal TabStripDropEventArgs(T item, TabViewItem tab, int index, TabViewBase source)
    {
        Item = item;
        Tab = tab;
        Index = index;
        Source = source;
    }

    /// <summary>The item whose tab is dragged.</summary>
    public T Item { get; }

    /// <summary>The tab descriptor its own tab view generated for <see cref="Item"/>.</summary>
    public TabViewItem Tab { get; }

    /// <summary>Where to insert the item among this strip's.</summary>
    public int Index { get; }

    /// <summary>The tab view the tab comes from.</summary>
    public TabViewBase Source { get; }
}

/// <summary>Provides data when a tab is dragged outside a <see cref="KeyedTabViewNode{T, TKey}"/> strip to tear out into a window.</summary>
/// <typeparam name="T">The tab item type.</typeparam>
public sealed class TabTearOutEventArgs<T>
{
    internal TabTearOutEventArgs(T item, TabViewItem tab, Point windowPosition, Point screenPosition, WindowHost sourceWindow)
    {
        Item = item;
        Tab = tab;
        WindowPosition = windowPosition;
        ScreenPosition = screenPosition;
        SourceWindow = sourceWindow;
    }

    /// <summary>The item whose tab was torn out.</summary>
    public T Item { get; }

    /// <summary>The tab descriptor generated for <see cref="Item"/>.</summary>
    public TabViewItem Tab { get; }

    /// <summary>The release position relative to the source window's content, in logical pixels.</summary>
    public Point WindowPosition { get; }

    /// <summary>The suggested top-left screen position for the torn-out window, accounting for the drag grab offset.</summary>
    public Point ScreenPosition { get; }

    /// <summary>The window from which the tab was torn out.</summary>
    public WindowHost SourceWindow { get; }

    /// <summary>Whether the tear-out request was handled by the callback.</summary>
    public bool Handled { get; set; }
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Reaches the header of every tab, those added later included, with any modifier: a context menu, a tooltip, a test
    /// identifier. <paramref name="configure"/> gets the tab's item and its header, once for each key, after the
    /// tab's own <c>.ItemContainer(...)</c>; it is not tracked.
    /// </summary>
    /// <param name="tabs">The tab view.</param>
    /// <param name="configure">Sets modifiers on an item's header; give one a function for what follows state.</param>
    public static KeyedTabViewNode<T, TKey> ItemContainer<T, TKey>(this KeyedTabViewNode<T, TKey> tabs, Action<T, Node> configure)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(configure);
        tabs.ConfigureItemContainer(configure);
        return tabs;
    }

    /// <summary>
    /// Enables tearing tabs vertically outside the strip of a <see cref="KeyedTabViewNode{T, TKey}"/> and calls
    /// <paramref name="onTearOut"/> on drop when the pointer is at least <paramref name="threshold"/> logical pixels
    /// outside the strip bounds.
    /// </summary>
    public static KeyedTabViewNode<T, TKey> OnTabTearOut<T, TKey>(
        this KeyedTabViewNode<T, TKey> tabs,
        Action<TabTearOutEventArgs<T>> onTearOut,
        Func<T, bool>? canTearOut = null,
        float threshold = KeyedTabViewNode<T, TKey>.DefaultTearOutThreshold)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(onTearOut);
        tabs.ConfigureTearOut(onTearOut, canTearOut, threshold);
        return tabs;
    }

    /// <summary>
    /// Configures a <see cref="KeyedTabViewNode{T, TKey}"/> so dragging a tab outside the strip removes it from the
    /// source collection via <paramref name="removeFromSource"/> and opens it in a new top-level window via
    /// <see cref="WindowHost.OpenWindow"/>. Where the application can open no other window (<see cref="WindowHost.CanOpenWindows"/>:
    /// an iPhone, an Android phone showing one application) no tab tears out.
    /// </summary>
    public static KeyedTabViewNode<T, TKey> TearOutToWindow<T, TKey>(
        this KeyedTabViewNode<T, TKey> tabs,
        Action<T> removeFromSource,
        Func<TabTearOutEventArgs<T>, Window>? createWindow = null,
        Size? defaultWindowSize = null,
        Func<T, bool>? canTearOut = null,
        Action<T, WindowHost>? onWindowOpened = null,
        float threshold = KeyedTabViewNode<T, TKey>.DefaultTearOutThreshold)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(removeFromSource);

        tabs.OnTabTearOut(e =>
        {
            removeFromSource(e.Item);
            Window window = createWindow is not null
                ? createWindow(e)
                : new Window(e.Tab.Header, defaultWindowSize ?? e.SourceWindow.Size, e.Tab.Content)
                {
                    Position = e.ScreenPosition,
                    Direction = e.SourceWindow.Direction,
                };
            WindowHost opened = e.SourceWindow.OpenWindow(window);
            onWindowOpened?.Invoke(e.Item, opened);
            e.Handled = true;
        }, item => tabs.WindowHost?.CanOpenWindows != false && (canTearOut is null || canTearOut(item)), threshold);
        tabs.ConfigureRemoval(removeFromSource, canTearOut);
        return tabs;
    }

    /// <summary>
    /// Takes tabs dragged from other strips of the same item type, in this window or another of the application's: WinUI's
    /// <c>TabStripDrop</c>. While a tab is held over the strip the tabs make room where it would be inserted.
    /// </summary>
    /// <param name="tabs">The tab view that takes tabs.</param>
    /// <param name="drop">
    /// Called when a tab is dropped on the strip: inserts its item at <see cref="TabStripDropEventArgs{T}.Index"/> and
    /// usually selects it. The strip it comes from is told after.
    /// </param>
    /// <param name="canDrop">Whether the tab may be dropped at an index; without it every tab may.</param>
    /// <remarks>
    /// A tab goes only from a tab view that can give it up: one with <see cref="TearOutToWindow{T, TKey}"/>, whose
    /// <c>removeFromSource</c> then removes it, or with <see cref="OnTabDragCompleted{T, TKey}"/>, which removes it when the
    /// result is <see cref="TabDragResult.DroppedOnStrip"/>; its <c>canTearOut</c> says which tabs may go. Where the system
    /// does not tell an application where its windows are (Wayland), only strips in the same window take it.
    /// </remarks>
    public static KeyedTabViewNode<T, TKey> OnTabStripDrop<T, TKey>(
        this KeyedTabViewNode<T, TKey> tabs,
        Action<TabStripDropEventArgs<T>> drop,
        Func<TabStripDropEventArgs<T>, bool>? canDrop = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(drop);
        tabs.ConfigureDrop(drop, canDrop);
        return tabs;
    }

    /// <summary>Calls <paramref name="handler"/> when a tab is about to be dragged, which it can cancel: WinUI's <c>TabDragStarting</c>.</summary>
    public static KeyedTabViewNode<T, TKey> OnTabDragStarting<T, TKey>(
        this KeyedTabViewNode<T, TKey> tabs, Action<TabDragStartingEventArgs<T>> handler)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(handler);
        tabs.ConfigureDragStarting(handler);
        return tabs;
    }

    /// <summary>
    /// Calls <paramref name="handler"/> when a tab's drag has ended, with what became of the tab: WinUI's
    /// <c>TabDragCompleted</c>. It lets tabs be dropped on other strips (<see cref="OnTabStripDrop{T, TKey}"/>).
    /// </summary>
    public static KeyedTabViewNode<T, TKey> OnTabDragCompleted<T, TKey>(
        this KeyedTabViewNode<T, TKey> tabs, Action<TabDragCompletedEventArgs<T>> handler)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(handler);
        tabs.ConfigureDragCompleted(handler);
        return tabs;
    }
}
