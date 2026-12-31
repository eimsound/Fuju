namespace Fuju;

/// <summary>One row of a <see cref="HierarchyListNode{T, TKey}"/>: an item at a depth, or the placeholder shown under an item whose children are loading.</summary>
/// <typeparam name="T">The item type.</typeparam>
public readonly struct HierarchyEntry<T>
{
    internal HierarchyEntry(T item, int depth, bool isPlaceholder)
    {
        Item = item;
        Depth = depth;
        IsPlaceholder = isPlaceholder;
    }

    /// <summary>The item; for a placeholder, the item whose children are loading.</summary>
    public T Item { get; }

    /// <summary>How deep the row is: 0 for the roots.</summary>
    public int Depth { get; }

    /// <summary>Whether this is the placeholder under an item whose children are loading.</summary>
    public bool IsPlaceholder { get; }
}

/// <summary>
/// A lazy list over a hierarchy flattened to its visible rows: the roots, and under each expanded item its children,
/// recursively. Only rows in or near the viewport get nodes, as with <c>List</c>. Created with <c>UI.HierarchyList</c>;
/// the tree control is built on it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Changes.</b> Expanding or collapsing an item inserts or removes its descendants' rows as one splice, which the list
/// applies without matching keys (the fast path for a source that reports its own changes): the cost is the number of
/// rows changed plus one pass over the visible rows' indices, whatever the size of the whole hierarchy, and items
/// that are not under an expanded item are never asked for their children. Rows above the viewport inserted or removed
/// leave the visible content where it was.
/// </para>
/// <para>
/// <b>Tracking.</b> The roots and each expanded item's children are read by computations of their own: when a
/// children collection that reports changes (a <c>StateList</c>, an observable property) changes, only that item's
/// rows are rebuilt, matched by key so that surviving rows keep their nodes; as in <c>List</c>, a key that survives with a
/// value that is not equal (a record replaced with <c>with</c>), or at another depth, has its row built again from the new
/// one, and its children read from it. Expansion is kept by the list, or read
/// from the application (<see cref="Modifiers.Expanded{T, TKey}(HierarchyListNode{T, TKey}, Func{T, bool}, Action{T, bool})"/>), in which case those reads are tracked the same way.
/// </para>
/// <para>
/// <b>Asynchronous children.</b> With a loader, an item's children are loaded the first time it is expanded, in the
/// list's scope, with the scope's cancellation token: meanwhile a placeholder row stands under it, and the loaded
/// children are kept until <see cref="Reload"/>. A failed load collapses the item again and tells
/// <c>.OnLoadFailed(...)</c>, or without it the application's handler of unobserved errors.
/// </para>
/// </remarks>
/// <typeparam name="T">The item type.</typeparam>
/// <typeparam name="TKey">The key type. Keys must be unique in the whole hierarchy.</typeparam>
public sealed class HierarchyListNode<T, TKey> : ListNode
    where TKey : notnull
{
    private readonly Func<IEnumerable<T>> _roots;
    private readonly Func<T, TKey> _key;
    private readonly Func<T, IEnumerable<T>?>? _children;
    private readonly Loader? _load;
    private readonly Func<T, bool>? _hasChildren;
    private readonly Func<HierarchyEntry<T>, Node> _template;
    private readonly Scope? _scope;
    private readonly Dictionary<TKey, ItemState> _states = [];
    private readonly HashSet<TKey> _keptExpanded = [];
    private Func<T, bool>? _isExpanded;
    private Action<T, bool>? _setExpanded;

    private List<Row> _rows = [];
    private List<Row> _spare = [];
    private List<Row> _spareRows = [];
    private readonly Dictionary<TKey, int> _index = [];
    private int _indexValid; // _index holds the rows before this index.
    private readonly List<T> _rootItems = [];
    private int[] _sources = [];
    private List<int>? _replaced; // New indices whose key survived with a different value or depth; allocated on first use.
    private int _version;
    private bool _building;

    internal HierarchyListNode(Func<IEnumerable<T>> roots, Func<T, TKey> key, Func<T, IEnumerable<T>?>? children,
        Loader? load, Func<T, bool>? hasChildren, Func<HierarchyEntry<T>, Node> template)
        : base(Orientation.Vertical)
    {
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(template);
        if ((children is null) == (load is null))
            throw new ArgumentException("A hierarchy takes either a children function or a loader.");
        _roots = roots;
        _key = key;
        _children = children;
        _load = load;
        _hasChildren = hasChildren;
        _template = template;
        _scope = Scope.Current;
        _rootWatch = new RootWatch(this);
        _rootWatch.Run();
    }

    private RootWatch _rootWatch;

    /// <summary>The row at an index, as of the last change.</summary>
    public HierarchyEntry<T> this[int index]
    {
        get
        {
            Row row = _rows[index];
            return new HierarchyEntry<T>(row.Item, row.Depth, row.IsPlaceholder);
        }
    }

    /// <summary>Changes whenever any row is expanded, collapsed or starts or stops loading. Tracked.</summary>
    public int ExpansionVersion => Get(ref _version);

    /// <summary>
    /// Reads expansion from the application instead of keeping it: <paramref name="isExpanded"/> is read (tracked) for
    /// every visible item that can have children, and the list calls <paramref name="setExpanded"/> when the user
    /// expands or collapses one; the rows follow when the state the getter read changes.
    /// </summary>
    internal void BindExpansion(Func<T, bool> isExpanded, Action<T, bool> setExpanded)
    {
        ArgumentNullException.ThrowIfNull(isExpanded);
        ArgumentNullException.ThrowIfNull(setExpanded);
        _isExpanded = isExpanded;
        _setExpanded = setExpanded;
        _rootWatch.Dispose();
        foreach (ItemState state in _states.Values)
        {
            state.Watch?.Dispose();
            state.Watch = null;
        }

        Scope? previous = Scope.Current;
        Scope.Current = _scope;
        try
        {
            _rootWatch = new RootWatch(this);
        }
        finally
        {
            Scope.Current = previous;
        }

        _rootWatch.Run();
    }

    /// <summary>The index of the row of an item, or -1 if it is not visible (under a collapsed item, or unknown).</summary>
    public int IndexOf(TKey key)
    {
        EnsureIndex(_rows.Count);
        return _index.TryGetValue(key, out int index) ? index : -1;
    }

    /// <summary>The index of the row's parent, or -1 for a root.</summary>
    public int ParentIndexOf(int index)
    {
        int depth = _rows[index].Depth;
        for (int i = index - 1; i >= 0; i--)
        {
            if (_rows[i].Depth < depth)
                return i;
        }

        return -1;
    }

    /// <summary>The key of a row's item.</summary>
    public TKey KeyAt(int index) => _rows[index].Key;

    internal TKey KeyOf(T item) => _key(item);

    /// <summary>What reorders the items by dragging, once <c>.OnReorder(...)</c> asked for it.</summary>
    internal TreeReorderController<T, TKey>? Reorder { get; set; }

    /// <summary>The selection of the items, once they have one: a dragged item takes it along.</summary>
    internal ItemSelection<TKey>? ItemSelection { get; set; }

    private HierarchyCascade<T, TKey>? _cascade;

    /// <summary>Tells a cascade of the children read so far, and from now on of those read.</summary>
    internal void Follow(HierarchyCascade<T, TKey> cascade)
    {
        _cascade = cascade;
        foreach (KeyValuePair<TKey, ItemState> state in _states)
        {
            if (state.Value.Children is { } children)
                cascade.Learn(state.Key, children);
        }
    }

    private ItemDrag<T>? _drag;

    /// <summary>The drags of the items; asking for it makes the rows drag sources.</summary>
    internal ItemDrag<T> Drag
    {
        get
        {
            if (_drag is { } existing)
                return existing;
            var drag = _drag = new ItemDrag<T>(this, item => Fuju.ItemDrag.Together(ItemSelection, item, _key(item), Count, KeyAt, i => _rows[i].Item, i => !_rows[i].IsPlaceholder));
            AddItemPrepared((row, index) =>
            {
                T item = _rows[index].Item;
                // A drag the row's own node starts comes first.
                if (row.InteractionState?.Tracker is null && !_rows[index].IsPlaceholder)
                    drag.Attach(row, () => item);
            });
            return drag;
        }
    }

    /// <summary>
    /// Told when loading an item's children failed, with the item and what was thrown; the item is collapsed again.
    /// Without it the application's handler of unobserved errors is told.
    /// </summary>
    internal Action<T, Exception>? LoadFailed { get; set; }

    internal override object SelectionKeyAt(int index) => KeyAt(index);

    internal override int SelectionIndexOf(object key) => key is TKey k ? IndexOf(k) : -1;

    /// <summary>Whether an item is expanded. Tracked through <see cref="ExpansionVersion"/> (or the bound getter).</summary>
    public bool IsExpanded(T item)
    {
        _ = ExpansionVersion;
        return ReadExpanded(item);
    }

    /// <summary>An item's children as they are now, or <see langword="null"/> if they are not known; not tracked.</summary>
    internal List<T>? ChildrenOf(T item) => Reactive.Untracked(() =>
        _children is { } read
            ? read(item) is { } children ? new List<T>(children) : null
            : _states.TryGetValue(_key(item), out ItemState? state) ? state.Children : null);

    /// <summary>Whether an item can have children: it has some, or the <c>hasChildren</c> function says so before they are loaded.</summary>
    public bool CanExpand(T item)
    {
        _ = ExpansionVersion;
        TKey key = _key(item);
        if (_states.TryGetValue(key, out ItemState? state) && state.Children is { } children)
            return children.Count > 0;
        if (_hasChildren is not null)
            return _hasChildren(item);
        if (_children is not null)
        {
            IEnumerable<T>? list = _children(item);
            if (list is null)
                return false;
            // Not a test for IReadOnlyCollection<T>, whose covariant interface keeps its type data for every list and array type.
            if (list is T[] array)
                return array.Length > 0;
            if (list is List<T> items)
                return items.Count > 0;
            if (list is StateList<T> stateList)
                return stateList.Count > 0;
            using IEnumerator<T> e = list.GetEnumerator();
            return e.MoveNext();
        }

        return true; // Loaded on demand: unknown until expanded.
    }

    /// <summary>Whether an item's children are loading. Tracked through <see cref="ExpansionVersion"/>.</summary>
    public bool IsLoading(T item)
    {
        _ = ExpansionVersion;
        return _states.TryGetValue(_key(item), out ItemState? state) && state.Loading is not null;
    }

    /// <summary>Expands or collapses an item, as the user would: through the bound setter if there is one.</summary>
    public void SetExpanded(T item, bool expanded)
    {
        if (ReadExpandedUntracked(item) == expanded)
            return;
        if (_setExpanded is not null)
        {
            _setExpanded(item, expanded);
            return; // The rows follow when the bound state changes.
        }

        TKey key = _key(item);
        if (expanded)
            _keptExpanded.Add(key);
        else
            _keptExpanded.Remove(key);
        int index = IndexOf(key);
        if (index >= 0)
            RebuildItem(index);
        Bump();
    }

    /// <summary>Expands an item and every item under it, recursively (its loaded descendants, for a loader).</summary>
    public void ExpandAll(T item)
    {
        var stack = new Stack<T>();
        stack.Push(item);
        while (stack.Count > 0)
        {
            T current = stack.Pop();
            SetExpanded(current, true);
            if (_states.TryGetValue(_key(current), out ItemState? state) && state.Children is { } children)
            {
                foreach (T child in children)
                    stack.Push(child);
            }
        }
    }

    /// <summary>Forgets an item's loaded children and loads them again if it is expanded.</summary>
    public void Reload(T item)
    {
        TKey key = _key(item);
        if (!_states.TryGetValue(key, out ItemState? state))
            return;
        if (state.Loading is not null)
            _load?.Cancel(state);
        state.Loading = null;
        state.Children = null;
        int index = IndexOf(key);
        if (index >= 0)
            RebuildItem(index);
        Bump();
    }

    // ---- The list ----

    private protected override Node CreateItemNode(int index)
    {
        Row row = _rows[index];
        return _template(new HierarchyEntry<T>(row.Item, row.Depth, row.IsPlaceholder));
    }

    private bool ReadExpanded(T item) => _isExpanded is not null ? _isExpanded(item) : _keptExpanded.Contains(_key(item));

    private bool ReadExpandedUntracked(T item) => _isExpanded is not null ? Reactive.Untracked(() => _isExpanded(item)) : _keptExpanded.Contains(_key(item));

    private void Bump() => Set(ref _version, _version + 1);

    private void EnsureIndex(int upTo)
    {
        for (int i = _indexValid; i < upTo; i++)
        {
            Row row = _rows[i];
            if (!row.IsPlaceholder)
                _index[row.Key] = i;
        }

        _indexValid = Math.Max(_indexValid, upTo);
    }

    /// <summary>Appends an item's row and, if it is expanded, its descendants' rows, to a list.</summary>
    private void Flatten(T item, int depth, List<Row> output)
    {
        TKey key = _key(item);
        output.Add(new Row(item, key, depth, isPlaceholder: false));
        if (!ReadExpanded(item))
        {
            StopWatching(key);
            return;
        }

        // A key that survived with a different value: its watch reads the old value's children.
        if (_states.TryGetValue(key, out ItemState? existing) && !EqualityComparer<T>.Default.Equals(existing.Item, item))
            StopWatching(key);
        ItemState state = StateOf(key, item);
        if (state.Children is null && _load is not null)
        {
            if (state.Loading is null)
                _load.Start(this, item, state);
            output.Add(new Row(item, key, depth + 1, isPlaceholder: true));
            return;
        }

        if (state.Watch is null && _children is not null)
        {
            state.Watch = CreateWatch(item);
            state.Watch.RunQuietly();
        }

        if (state.Children is { } children)
        {
            foreach (T child in children)
                Flatten(child, depth + 1, output);
        }
    }

    private ItemState StateOf(TKey key, T item)
    {
        if (!_states.TryGetValue(key, out ItemState? state))
        {
            state = new ItemState();
            _states[key] = state;
        }

        state.Item = item;
        return state;
    }

    private void StopWatching(TKey key)
    {
        if (_states.TryGetValue(key, out ItemState? state) && state.Watch is { } watch)
        {
            watch.Dispose();
            state.Watch = null;
            if (_children is not null)
                state.Children = null;
        }
    }

    private ChildrenWatch CreateWatch(T item)
    {
        Scope? previous = Scope.Current;
        Scope.Current = _scope;
        try
        {
            return new ChildrenWatch(this, item);
        }
        finally
        {
            Scope.Current = previous;
        }
    }

    // ---- Rebuilding ----

    /// <summary>Rebuilds every row from the roots, matching rows by key.</summary>
    private void RebuildAll()
    {
        List<Row> next = _spare;
        next.Clear();
        Computation? tracking = Computation.Current;
        Computation.Current = null; // The root watch read the roots and their expansion itself; deeper items have their own.
        _building = true;
        try
        {
            foreach (T root in _rootItems)
                Flatten(root, 0, next);
            Install(0, _rows.Count, next, 0);
        }
        finally
        {
            _building = false;
            Computation.Current = tracking;
        }
    }

    /// <summary>Rebuilds the rows under the item at <paramref name="index"/> (its own row stays).</summary>
    private void RebuildItem(int index)
    {
        Row row = _rows[index];
        int end = index + 1;
        while (end < _rows.Count && _rows[end].Depth > row.Depth)
            end++;

        List<Row> next = _spare;
        next.Clear();
        Computation? tracking = Computation.Current;
        Computation.Current = null;
        try
        {
            if (ReadExpanded(row.Item))
            {
                // The item's own row is not part of the replaced range; flatten its children only.
                List<Row> scratch = _flatScratch;
                scratch.Clear();
                Flatten(row.Item, row.Depth, scratch);
                for (int i = 1; i < scratch.Count; i++)
                    next.Add(scratch[i]);
                scratch.Clear();
            }
            else
            {
                StopWatching(row.Key);
            }

            // Rows that leave stop watching their children; a set of the new keys keeps this linear.
            HashSet<TKey> kept = _keptScratch;
            kept.Clear();
            foreach (Row row2 in next)
            {
                if (!row2.IsPlaceholder)
                    kept.Add(row2.Key);
            }

            for (int i = index + 1; i < end; i++)
            {
                if (!_rows[i].IsPlaceholder && !kept.Contains(_rows[i].Key))
                    StopWatching(_rows[i].Key);
            }

            kept.Clear();

            Install(index + 1, end - (index + 1), next, index + 1);
        }
        finally
        {
            Computation.Current = tracking;
        }
    }

    private readonly HashSet<TKey> _keptScratch = [];
    private readonly List<Row> _flatScratch = [];

    /// <summary>
    /// Replaces <paramref name="removed"/> rows at <paramref name="start"/> with <paramref name="inserted"/>, telling the
    /// list which old row each new one is: rows outside the range keep their order, rows inside are matched by key.
    /// </summary>
    private void Install(int start, int removed, List<Row> inserted, int indexFrom)
    {
        int oldCount = _rows.Count;
        int count = oldCount - removed + inserted.Count;
        if (_sources.Length < count)
            _sources = new int[Math.Max(count, _sources.Length * 2)];

        // The old range's keys, to find surviving rows in it.
        EnsureIndex(oldCount);
        bool matched = false;
        for (int j = 0; j < inserted.Count; j++)
        {
            Row row = inserted[j];
            int old = -1;
            if (!row.IsPlaceholder && _index.TryGetValue(row.Key, out int at) && at >= start && at < start + removed && !_rows[at].IsPlaceholder)
                old = at;
            if (old >= 0 && (_rows[old].Depth != row.Depth || !EqualityComparer<T>.Default.Equals(_rows[old].Item, row.Item)))
                (_replaced ??= []).Add(start + j);
            _sources[start + j] = old;
            matched |= old >= 0;
        }

        // Rebuild the row list, into the spare one: the prefix, the new range, the suffix.
        List<Row> rows = _spareRows;
        rows.Clear();
        rows.EnsureCapacity(count);
        for (int i = 0; i < start; i++)
        {
            rows.Add(_rows[i]);
            _sources[i] = i;
        }

        rows.AddRange(inserted);
        for (int i = start + removed; i < oldCount; i++)
        {
            rows.Add(_rows[i]);
            _sources[i - removed + inserted.Count] = i;
        }

        for (int i = start; i < start + removed; i++)
        {
            if (!_rows[i].IsPlaceholder)
                _index.Remove(_rows[i].Key);
        }

        _spareRows = _rows;
        _spareRows.Clear();
        _rows = rows;
        _indexValid = Math.Min(_indexValid, indexFrom);
        inserted.Clear();
        if (!matched)
            ApplySplice(start, removed, count - (oldCount - removed));
        else
            ApplySourceChange(count, new ReadOnlySpan<int>(_sources, 0, count));

        // A key that survived with a different value, or at another depth: its template captured the old row, so it is built again.
        if (_replaced is { Count: > 0 } replaced)
        {
            foreach (int j in replaced)
                Rematerialize(j);
            replaced.Clear();
        }
    }

    // ---- Loading ----

    /// <summary>
    /// Loads children asynchronously. A separate object, created only by the factory that takes a loader, so that a
    /// hierarchy with synchronous children links none of the task, cancellation and thread pool code.
    /// </summary>
    internal abstract class Loader
    {
        public abstract void Start(HierarchyListNode<T, TKey> list, T item, ItemState state);

        public abstract void Cancel(ItemState state);
    }

    /// <summary>Loads children with the application's asynchronous function, in the list's scope.</summary>
    internal sealed class AsyncLoader(Func<T, CancellationToken, Task<IEnumerable<T>>> load) : Loader
    {
        public override void Start(HierarchyListNode<T, TKey> list, T item, ItemState state)
        {
            var cancel = new CancellationTokenSource();
            state.Loading = cancel;
            CancellationToken scopeToken = list._scope?.CancellationToken ?? CancellationToken.None;
            CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(scopeToken, cancel.Token);
            _ = LoadAsync(list, item, state, cancel, linked);
        }

        public override void Cancel(ItemState state) => (state.Loading as CancellationTokenSource)?.Cancel();

        private async Task LoadAsync(HierarchyListNode<T, TKey> list, T item, ItemState state, CancellationTokenSource cancel, CancellationTokenSource linked)
        {
            IEnumerable<T> loaded;
            try
            {
                loaded = await load(item, linked.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception error)
            {
                if (state.Loading != cancel || list._scope is { IsDisposed: true })
                    return;
                state.Loading = null;
                if (list._isExpanded is null)
                    list._keptExpanded.Remove(list._key(item));
                else
                    list._setExpanded?.Invoke(item, false);
                list.OnLoaded(item);
                if (list.LoadFailed is { } failed)
                    failed(item, error);
                else
                    AsyncErrors.Report(error);
                return;
            }
            finally
            {
                linked.Dispose();
            }

            if (state.Loading != cancel || list._scope is { IsDisposed: true })
                return;
            state.Loading = null;
            List<T> children = [.. loaded];
            state.Children = children;
            list._cascade?.Learn(list._key(item), children);
            list.OnLoaded(item);
        }
    }

    private void OnLoaded(T item)
    {
        int index = IndexOf(_key(item));
        if (index >= 0)
            RebuildItem(index);
        Bump();
    }

    // ---- Watching ----

    /// <summary>Reads the roots (and their expansion), tracked, and rebuilds every row when they change.</summary>
    private sealed class RootWatch(HierarchyListNode<T, TKey> list) : Computation
    {
        private protected override void Execute()
        {
            list._rootItems.Clear();
            foreach (T root in list._roots())
                list._rootItems.Add(root);
            list._cascade?.LearnRoots(list._rootItems);
            if (list._isExpanded is not null)
            {
                foreach (T root in list._rootItems)
                    list._isExpanded(root);
            }

            list.RebuildAll();
        }
    }

    /// <summary>Reads an expanded item's children (and their expansion), tracked, and rebuilds its rows when they change.</summary>
    internal sealed class ChildrenWatch(HierarchyListNode<T, TKey> list, T item) : Computation
    {
        private bool _quiet;

        /// <summary>Runs while the rows are being built: records the children without rebuilding.</summary>
        public void RunQuietly()
        {
            _quiet = true;
            try
            {
                Run();
            }
            finally
            {
                _quiet = false;
            }
        }

        private protected override void Execute()
        {
            ItemState state = list._states[list._key(item)];
            var children = new List<T>();
            if (list._children!(item) is { } source)
            {
                foreach (T child in source)
                    children.Add(child);
            }

            if (list._isExpanded is not null)
            {
                foreach (T child in children)
                    list._isExpanded(child);
            }

            state.Children = children;
            list._cascade?.Learn(list._key(item), children);
            if (_quiet || list._building)
                return;
            int index = list.IndexOf(list._key(item));
            if (index >= 0)
                list.RebuildItem(index);
            list.Bump();
        }
    }

    internal sealed class ItemState
    {
        public T Item = default!;
        public List<T>? Children;
        public ChildrenWatch? Watch;
        public object? Loading; // The pending load's token source, while loading.
    }

    private readonly struct Row(T item, TKey key, int depth, bool isPlaceholder)
    {
        public readonly T Item = item;
        public readonly TKey Key = key;
        public readonly int Depth = depth;
        public readonly bool IsPlaceholder = isPlaceholder;
    }
}
