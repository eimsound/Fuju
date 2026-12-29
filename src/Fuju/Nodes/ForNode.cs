namespace Fuju;

/// <summary>
/// Maps a tracked sequence to one node per item, matched by key. Created with <c>UI.For</c>.
/// </summary>
/// <remarks>
/// <para>
/// When the sequence changes, items whose key survives with an equal value
/// (<see cref="EqualityComparer{T}.Default"/>: the same instance for a class, equal members for a record) keep
/// their node and its state; new keys get a node from the template, built in a scope of its own; vanished keys have
/// their node removed and their scope disposed. A surviving key whose value is not equal (a record replaced with
/// <c>with</c>) gets a new node from the template in the old one's place, without an exit or an entrance, because
/// the old node's template captured the old value; state inside the item starts afresh. To keep an item's node while
/// its contents change, make the item an <see cref="Observable"/> and change it in place. Only the evaluation of the
/// source is tracked, not the templates.
/// </para>
/// <para>
/// Surviving nodes that keep their relative order stay put; the others count as moved. Which ones stay
/// is a longest increasing subsequence of their old positions, so the number of moves is the minimum.
/// The node is transparent to layout: its items are laid out as children of its parent.
/// </para>
/// <para>
/// An item whose root has an exit animation (<c>.Exit(...)</c>) stays where it was while it plays, out of reach
/// of input, and is removed when it ends; its scope is disposed at once. If its key comes back meanwhile, the
/// item is created again, as a new key's is, and takes the exiting node's place, starting from where its exit had
/// got to, so the exit appears to reverse.
/// </para>
/// </remarks>
public abstract class ForNode : Node
{
    private readonly Scope? _owner;
    private int[] _sources = [];
    private int[] _tails = [];
    // Items playing their exit animation and the child index each is kept at. Two arrays rather than a list of
    // (Node, int) tuples: sorting such a list takes a Comparison<(Node, int)>, and a delegate over a ValueTuple
    // holding a reference type makes ILC keep the run-time type loader (about 300 KB, FUJU0203; see
    // "Constructs that pull large runtime components into a binary" in docs/architecture.md).
    private Node[] _exitingNodes = [];
    private int[] _exitingIndices = [];
    private int _exitingCount;
    private Node[] _merged = [];
    private Action<Node>? _exited;

    private protected Node[] _nodes = [];
    private protected Scope[] _scopes = [];
    private protected Node[] _nextNodes = [];
    private protected Scope[] _nextScopes = [];
    private protected int _count;

    private protected ForNode()
    {
        _owner = Scope.Current;
        MarkAsFragment();
    }

    /// <summary>The number of items as of the last update.</summary>
    public int Count => _count;

    /// <summary>Nodes created by the last update; for tests and diagnostics.</summary>
    internal int LastCreated { get; private set; }

    /// <summary>Nodes removed by the last update; for tests and diagnostics.</summary>
    internal int LastRemoved { get; private set; }

    /// <summary>Surviving nodes that changed relative order in the last update; for tests and diagnostics.</summary>
    internal int LastMoved { get; private set; }

    private protected void Start() => new SourceComputation(this).Run();

    private protected abstract void Update();

    private protected void EnsureCapacity(int count)
    {
        if (_nextNodes.Length >= count)
            return;
        int size = Math.Max(count, _nextNodes.Length * 2);
        Array.Resize(ref _nextNodes, size);
        Array.Resize(ref _nextScopes, size);
        Array.Resize(ref _sources, size);
        Array.Resize(ref _tails, size);
    }

    private protected void EnsureCurrentCapacity(int count)
    {
        if (_nodes.Length >= count)
            return;
        int size = Math.Max(count, Math.Max(4, _nodes.Length * 2));
        Array.Resize(ref _nodes, size);
        Array.Resize(ref _scopes, size);
    }

    private protected void SetLastCounts(int created, int removed, int moved)
    {
        LastCreated = created;
        LastRemoved = removed;
        LastMoved = moved;
    }

    private protected bool HasExitingChildren => _exitingCount > 0;

    private protected Action<Node> ExitedHandler => _exited ??= OnExited;

    private protected void AddExitingChild(Node node, int index) => AddExiting(node, index);

    /// <summary>Creates an item's scope.</summary>
    private protected Scope NewItemScope() => new(_owner ?? Host?.RootScope, this);

    /// <summary>Records where the new item at <paramref name="index"/> came from: its old index, or -1 if new.</summary>
    private protected void SetSource(int index, int oldIndex) => _sources[index] = oldIndex;

    /// <summary>
    /// Finishes an update once the next arrays hold the new items in order and every old item that was
    /// kept has been cleared from <see cref="_nodes"/>: removes what is left, counts the moves and
    /// installs the new order.
    /// </summary>
    private protected void Commit(int count, int created)
    {
        int removed = 0;
        for (int i = 0; i < _count; i++)
        {
            Node? node = _nodes[i];
            if (node is null)
                continue;
            _scopes[i].Dispose();
            removed++;
            if (node.TryBeginExit(_exited ??= OnExited))
            {
                AddExiting(node, IndexOfChild(node));
                OnItemExiting(i, node);
                continue;
            }

            Detach(node);
        }

        int survivors = count - created;
        int stable = LongestIncreasingRun(count);
        LastCreated = created;
        LastRemoved = removed;
        LastMoved = survivors - stable;

        bool unchanged = created == 0 && removed == 0 && count == _count;
        for (int i = 0; unchanged && i < count; i++)
            unchanged = _sources[i] == i;

        if (!unchanged)
        {
            ReplaceChildren(WithExiting(count));
            if (_merged.Length > 0)
                Array.Clear(_merged);
        }

        // The next arrays become the current ones; the old ones are cleared for reuse.
        Array.Clear(_nodes, 0, _count);
        Array.Clear(_scopes, 0, _count);
        (_nodes, _nextNodes) = (_nextNodes, _nodes);
        (_scopes, _nextScopes) = (_nextScopes, _scopes);
        _count = count;
        int capacity = Math.Max(_nodes.Length, _nextNodes.Length);
        if (_nextNodes.Length < capacity)
            Array.Resize(ref _nextNodes, capacity);
        if (_nextScopes.Length < capacity)
            Array.Resize(ref _nextScopes, capacity);
        if (_sources.Length < capacity)
            Array.Resize(ref _sources, capacity);
        if (_tails.Length < capacity)
            Array.Resize(ref _tails, capacity);
    }

    /// <summary>The new items with the exiting ones kept at their positions, as far as the new sequence allows.</summary>
    private ReadOnlySpan<Node> WithExiting(int count)
    {
        int exiting = _exitingCount;
        if (exiting == 0)
            return new ReadOnlySpan<Node>(_nextNodes, 0, count);

        int total = count + exiting;
        if (_merged.Length < total)
            _merged = new Node[Math.Max(total, _merged.Length * 2)];
        SortExiting();
        int next = 0, e = 0;
        for (int i = 0; i < total; i++)
        {
            if (e < exiting && (_exitingIndices[e] <= i || next == count))
            {
                _merged[i] = _exitingNodes[e];
                _exitingIndices[e] = i;
                e++;
            }
            else
            {
                _merged[i] = _nextNodes[next++];
            }
        }

        return new ReadOnlySpan<Node>(_merged, 0, total);
    }

    private void AddExiting(Node node, int index)
    {
        if (_exitingCount == _exitingNodes.Length)
        {
            int size = Math.Max(4, _exitingCount * 2);
            Array.Resize(ref _exitingNodes, size);
            Array.Resize(ref _exitingIndices, size);
        }
        _exitingNodes[_exitingCount] = node;
        _exitingIndices[_exitingCount] = index;
        _exitingCount++;
    }

    /// <summary>Orders the exiting items by index: an insertion sort, as there are few and they are mostly in order.</summary>
    private void SortExiting()
    {
        for (int i = 1; i < _exitingCount; i++)
        {
            Node node = _exitingNodes[i];
            int index = _exitingIndices[i];
            int j = i - 1;
            for (; j >= 0 && _exitingIndices[j] > index; j--)
            {
                _exitingNodes[j + 1] = _exitingNodes[j];
                _exitingIndices[j + 1] = _exitingIndices[j];
            }
            _exitingNodes[j + 1] = node;
            _exitingIndices[j + 1] = index;
        }
    }

    /// <summary>Removes the exiting item at <paramref name="i"/> from the arrays, keeping the others in order.</summary>
    private void RemoveExitingAt(int i)
    {
        int last = --_exitingCount;
        Array.Copy(_exitingNodes, i + 1, _exitingNodes, i, last - i);
        Array.Copy(_exitingIndices, i + 1, _exitingIndices, i, last - i);
        _exitingNodes[last] = null!;
    }

    /// <summary>The old item at <paramref name="oldIndex"/> started its exit animation.</summary>
    private protected abstract void OnItemExiting(int oldIndex, Node node);

    /// <summary>An item's exit animation ended, or the item was dropped.</summary>
    private protected abstract void OnItemExited(Node node);

    /// <summary>
    /// Lets <paramref name="replacement"/>, the new node of a key that came back, take over from <paramref name="exiting"/>,
    /// the node of that key still playing its exit: the replacement starts from where the exit has got to, and the
    /// exiting node is dropped from the children the next commit installs.
    /// </summary>
    private protected void TakeOver(Node exiting, Node replacement)
    {
        for (int i = 0; i < _exitingCount; i++)
        {
            if (_exitingNodes[i] != exiting)
                continue;
            replacement.ContinueFrom(exiting);
            RemoveExitingAt(i);
            Detach(exiting);
            return;
        }
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        // Unmounting ended every exit in progress; an exiting item must not come back if this node is mounted again.
        if (_exitingCount == 0)
            return;
        for (int i = 0; i < _exitingCount; i++)
        {
            Node node = _exitingNodes[i];
            int index = IndexOfChild(node);
            if (index >= 0)
                RemoveChildAt(index);
            OnItemExited(node);
        }

        Array.Clear(_exitingNodes, 0, _exitingCount);
        _exitingCount = 0;
    }

    private void OnExited(Node node)
    {
        for (int i = 0; i < _exitingCount; i++)
        {
            if (_exitingNodes[i] == node)
            {
                RemoveExitingAt(i);
                OnItemExited(node);
                break;
            }
        }

        int index = IndexOfChild(node);
        if (index >= 0)
            RemoveChildAt(index);
        if (_merged.Length > 0)
            Array.Clear(_merged);
    }

    /// <summary>
    /// The length of the longest strictly increasing subsequence of the surviving old indices, by
    /// patience sorting in O(n log n). Only the length is needed: the new order is installed in one
    /// pass, and the survivors outside the subsequence are the ones that moved.
    /// </summary>
    private int LongestIncreasingRun(int count)
    {
        int[] sources = _sources;
        int[] tails = _tails;
        int length = 0;
        for (int j = 0; j < count; j++)
        {
            int value = sources[j];
            if (value < 0)
                continue;
            int lo = 0;
            int hi = length;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (sources[tails[mid]] < value)
                    lo = mid + 1;
                else
                    hi = mid;
            }

            tails[lo] = j;
            if (lo == length)
                length++;
        }

        return length;
    }

    private sealed class SourceComputation(ForNode node) : Computation
    {
        private protected override void Execute() => node.Update();
    }
}

/// <summary>A <see cref="ForNode"/> over items of type <typeparamref name="T"/> keyed by <typeparamref name="TKey"/>.</summary>
/// <typeparam name="T">The item type.</typeparam>
/// <typeparam name="TKey">The key type. Keys must be unique within the sequence.</typeparam>
public sealed class ForNode<T, TKey> : ForNode
    where TKey : notnull
{
    private readonly Func<IEnumerable<T>> _source;
    private readonly Func<T, TKey> _key;
    private readonly Func<T, Node> _template;
    private readonly List<T> _buffer = [];
    private TKey[] _keys = [];
    private TKey[] _nextKeys = [];
    private T[] _values = [];
    private T[] _nextValues = [];
    private Dictionary<TKey, int> _index = [];
    private Dictionary<TKey, int> _nextIndex = [];
    private StateList<T>? _trackedList;
    private long _trackedVersion;
    private bool _indexDirty;
    private List<StateListSegment>? _segments;
    private List<int>? _removedOldIndices;

    // The keys of the items playing their exit, beside their nodes; allocated by the first exit. A linear search, as
    // only a few items exit at a time.
    private TKey[]? _exitKeys;
    private Node?[]? _exitNodes;
    private int _exitCount;

    internal ForNode(Func<IEnumerable<T>> source, Func<T, TKey> key, Func<T, Node> template)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(template);
        _source = source;
        _key = key;
        _template = template;
        Start();
    }

    private protected override void Update()
    {
        // Tracked: evaluate the source. A lazy sequence is enumerated here so
        // that what its filters read is recorded.
        IEnumerable<T> values = _source();
        if (values is StateList<T> state)
        {
            state.TrackStructure();
            Computation? stateTracking = Computation.Current;
            Computation.Current = null;
            try
            {
                UpdateFromStateList(state);
            }
            finally
            {
                Computation.Current = stateTracking;
            }

            return;
        }

        _trackedList = null;
        _trackedVersion = 0;

        _buffer.Clear();
        foreach (T value in values)
            _buffer.Add(value);

        Computation? tracking = Computation.Current;
        Computation.Current = null;
        try
        {
            EnsureIndexValid();
            Reconcile();
        }
        finally
        {
            Computation.Current = tracking;
        }
    }

    private void UpdateFromStateList(StateList<T> state)
    {
        if (!ReferenceEquals(state, _trackedList))
        {
            state.BeginSpliceTracking();
            _trackedList = state;
            _trackedVersion = state.ChangeVersion;
            _buffer.Clear();
            state.CopyTo(_buffer);
            EnsureIndexValid();
            Reconcile();
            return;
        }

        long version = state.ChangeVersion;
        if (version == _trackedVersion)
        {
            SetLastCounts(0, 0, 0);
            return;
        }

        if (state.TryGetSingleChange(_trackedVersion, out StateListChange single) &&
            TryApplySingle(state, single))
        {
            _trackedVersion = version;
            return;
        }

        if (state.TryCopyChanges(_trackedVersion, StateListSplice.SharedBuffer, out int changeCount) &&
            TryApplyBatch(state, changeCount))
        {
            _trackedVersion = version;
            return;
        }

        _trackedVersion = version;
        _buffer.Clear();
        state.CopyTo(_buffer);
        EnsureIndexValid();
        Reconcile();
    }

    private void EnsureIndexValid()
    {
        if (!_indexDirty)
            return;
        _index.Clear();
        for (int i = 0; i < _count; i++)
            _index[_keys[i]] = i;
        _indexDirty = false;
    }

    private bool TryApplySingle(StateList<T> state, StateListChange change)
    {
        if (HasExitingChildren || _exitCount > 0)
            return false;

        switch (change.Kind)
        {
            case StateListChangeKind.Insert:
            {
                if (change.Count != 1)
                    return false;
                int index = change.Index;
                T item = state.ItemAt(index);
                TKey key = _key(item);
                if (_index.ContainsKey(key))
                    throw new InvalidOperationException("For received the same key twice: " + key.ToString());

                Scope scope = NewItemScope();
                Node node = CreateTemplateNode(scope, item);

                _index.Add(key, index);
                if (index < _count)
                    _indexDirty = true;

                EnsureCurrentCapacity(_count + 1);
                if (_keys.Length < _count + 1)
                {
                    Array.Resize(ref _keys, Math.Max(_count + 1, Math.Max(4, _keys.Length * 2)));
                    Array.Resize(ref _values, _keys.Length);
                }

                if (index < _count)
                {
                    int tail = _count - index;
                    Array.Copy(_nodes, index, _nodes, index + 1, tail);
                    Array.Copy(_scopes, index, _scopes, index + 1, tail);
                    Array.Copy(_keys, index, _keys, index + 1, tail);
                    Array.Copy(_values, index, _values, index + 1, tail);
                }

                _nodes[index] = node;
                _scopes[index] = scope;
                _keys[index] = key;
                _values[index] = item;
                _count++;
                InsertChild(index, node);
                SetLastCounts(1, 0, 0);
                return true;
            }

            case StateListChangeKind.Remove:
            {
                if (change.Count != 1)
                    return false;
                int index = change.Index;
                _index.Remove(_keys[index]);
                if (index < _count - 1)
                    _indexDirty = true;

                Node removed = _nodes[index];
                _scopes[index].Dispose();
                if (removed.TryBeginExit(ExitedHandler))
                {
                    AddExitingChild(removed, index);
                    OnItemExiting(index, removed);
                }
                else
                {
                    RemoveChildAt(index);
                }

                int tail = _count - index - 1;
                if (tail > 0)
                {
                    Array.Copy(_nodes, index + 1, _nodes, index, tail);
                    Array.Copy(_scopes, index + 1, _scopes, index, tail);
                    Array.Copy(_keys, index + 1, _keys, index, tail);
                    Array.Copy(_values, index + 1, _values, index, tail);
                }

                _count--;
                _nodes[_count] = null!;
                _scopes[_count] = null!;
                _keys[_count] = default!;
                _values[_count] = default!;
                SetLastCounts(0, 1, 0);
                return true;
            }

            case StateListChangeKind.Move:
            {
                int from = change.Index;
                int to = change.ToIndex;
                Node node = _nodes[from];
                Scope scope = _scopes[from];
                TKey key = _keys[from];
                T value = _values[from];
                if (from < to)
                {
                    int len = to - from;
                    Array.Copy(_nodes, from + 1, _nodes, from, len);
                    Array.Copy(_scopes, from + 1, _scopes, from, len);
                    Array.Copy(_keys, from + 1, _keys, from, len);
                    Array.Copy(_values, from + 1, _values, from, len);
                }
                else
                {
                    int len = from - to;
                    Array.Copy(_nodes, to, _nodes, to + 1, len);
                    Array.Copy(_scopes, to, _scopes, to + 1, len);
                    Array.Copy(_keys, to, _keys, to + 1, len);
                    Array.Copy(_values, to, _values, to + 1, len);
                }

                _nodes[to] = node;
                _scopes[to] = scope;
                _keys[to] = key;
                _values[to] = value;
                _indexDirty = true;
                ReplaceChildren(new ReadOnlySpan<Node>(_nodes, 0, _count));
                SetLastCounts(0, 0, 1);
                return true;
            }

            case StateListChangeKind.Replace:
            {
                int index = change.Index;
                T newItem = state.ItemAt(index);
                TKey newKey = _key(newItem);
                TKey oldKey = _keys[index];
                if (EqualityComparer<TKey>.Default.Equals(newKey, oldKey))
                {
                    if (EqualityComparer<T>.Default.Equals(_values[index], newItem))
                    {
                        _values[index] = newItem;
                        SetLastCounts(0, 0, 0);
                        return true;
                    }

                    // The same key with a different value: rebuild in place without exit or entrance.
                    _scopes[index].Dispose();
                    Scope replacedScope = NewItemScope();
                    Node replacedNode = CreateTemplateNode(replacedScope, newItem);
                    if (replacedNode.StyleDataOrNull is { } style)
                        style.PendingEnter = false;
                    RemoveChildAt(index);
                    InsertChild(index, replacedNode);
                    _nodes[index] = replacedNode;
                    _scopes[index] = replacedScope;
                    _values[index] = newItem;
                    SetLastCounts(1, 0, 0);
                    return true;
                }

                if (_index.ContainsKey(newKey))
                    throw new InvalidOperationException("For received the same key twice: " + newKey.ToString());

                Scope scope = NewItemScope();
                Node node = CreateTemplateNode(scope, newItem);

                _index.Remove(oldKey);
                _index.Add(newKey, index);

                Node oldNode = _nodes[index];
                _scopes[index].Dispose();
                if (oldNode.TryBeginExit(ExitedHandler))
                {
                    AddExitingChild(oldNode, index);
                    OnItemExiting(index, oldNode);
                    InsertChild(index + 1, node);
                }
                else
                {
                    RemoveChildAt(index);
                    InsertChild(index, node);
                }

                _nodes[index] = node;
                _scopes[index] = scope;
                _keys[index] = newKey;
                _values[index] = newItem;
                SetLastCounts(1, 1, 0);
                return true;
            }

            default:
                return false;
        }
    }

    private bool TryApplyBatch(StateList<T> state, int changeCount)
    {
        int oldCount = _count;
        int newCount = state.RawCount;
        List<StateListSegment> segments = _segments ??= [];
        List<int> removedOldIndices = _removedOldIndices ??= [];
        if (!StateListSplice.TryBuildSegments(
                oldCount,
                new ReadOnlySpan<StateListChange>(StateListSplice.SharedBuffer, 0, changeCount),
                segments,
                removedOldIndices))
        {
            return false;
        }

        EnsureCapacity(newCount);
        if (_nextKeys.Length < newCount)
        {
            Array.Resize(ref _nextKeys, Math.Max(newCount, _nextKeys.Length * 2));
            Array.Resize(ref _nextValues, _nextKeys.Length);
        }

        Dictionary<TKey, int> reclaimed = _nextIndex;
        reclaimed.Clear();
        for (int i = 0; i < removedOldIndices.Count; i++)
        {
            int oldIdx = removedOldIndices[i];
            TKey oldKey = _keys[oldIdx];
            _index.Remove(oldKey);
            reclaimed.TryAdd(oldKey, oldIdx);
        }

        int j = 0;
        for (int s = 0; s < segments.Count; s++)
        {
            StateListSegment seg = segments[s];
            if (seg.OldStart >= 0)
            {
                j += seg.Length;
                continue;
            }

            for (int k = 0; k < seg.Length; k++)
            {
                T item = state.ItemAt(j);
                TKey key = _key(item);
                if (!_index.TryAdd(key, j))
                    throw new InvalidOperationException("For received the same key twice: " + key.ToString());
                _nextKeys[j] = key;
                _nextValues[j] = item;
                j++;
            }
        }

        int created = 0;
        j = 0;
        for (int s = 0; s < segments.Count; s++)
        {
            StateListSegment seg = segments[s];
            if (seg.OldStart >= 0)
            {
                int oldStart = seg.OldStart;
                int len = seg.Length;
                Array.Copy(_nodes, oldStart, _nextNodes, j, len);
                Array.Copy(_scopes, oldStart, _nextScopes, j, len);
                Array.Copy(_keys, oldStart, _nextKeys, j, len);
                Array.Copy(_values, oldStart, _nextValues, j, len);
                Array.Clear(_nodes, oldStart, len);
                for (int k = 0; k < len; k++)
                    SetSource(j + k, oldStart + k);
                j += len;
                continue;
            }

            for (int k = 0; k < seg.Length; k++)
            {
                TKey key = _nextKeys[j];
                T value = _nextValues[j];
                Node? replaced = null;
                if (reclaimed.Remove(key, out int oldIdx))
                {
                    if (EqualityComparer<T>.Default.Equals(_values[oldIdx], value))
                    {
                        _nextNodes[j] = _nodes[oldIdx];
                        _nextScopes[j] = _scopes[oldIdx];
                        _nodes[oldIdx] = null!;
                        SetSource(j, oldIdx);
                        j++;
                        continue;
                    }

                    replaced = _nodes[oldIdx];
                    _scopes[oldIdx].Dispose();
                    _nodes[oldIdx] = null!;
                }

                Scope scope = NewItemScope();
                Node node = CreateTemplateNode(scope, value);
                if (replaced is not null)
                {
                    Detach(replaced);
                    if (node.StyleDataOrNull is { } style)
                        style.PendingEnter = false;
                }
                else if (_exitCount > 0 && TakeExiting(key) is { } exiting)
                {
                    TakeOver(exiting, node);
                }

                _nextNodes[j] = node;
                _nextScopes[j] = scope;
                SetSource(j, -1);
                created++;
                j++;
            }
        }

        reclaimed.Clear();
        Commit(newCount, created);

        Array.Clear(_keys, 0, oldCount);
        Array.Clear(_values, 0, oldCount);
        (_keys, _nextKeys) = (_nextKeys, _keys);
        (_values, _nextValues) = (_nextValues, _values);
        if (_nextKeys.Length < _keys.Length)
        {
            Array.Resize(ref _nextKeys, _keys.Length);
            Array.Resize(ref _nextValues, _keys.Length);
        }
        _indexDirty = _count > 0;
        return true;
    }

    private Action<Node, T>? _itemPrepared;

    /// <summary>
    /// Runs a callback on every item's root node when it is made, in the item's scope; on those there are already now. An
    /// item made of a fragment gets a box to be its root.
    /// </summary>
    internal void SetItemPrepared(Action<Node, T> prepare)
    {
        _itemPrepared = prepare;
        for (int i = 0; i < _count; i++)
        {
            Node node = _nodes[i];
            if (node.IsFragment)
            {
                int at = IndexOfChild(node);
                RemoveChildAt(at);
                _nodes[i] = node = Wrap(node);
                InsertChild(at, node);
            }

            Scope.Activation activation = _scopes[i].Enter();
            try
            {
                prepare(node, _values[i]);
            }
            finally
            {
                Scope.Exit(activation);
            }
        }
    }

    private static StackLayout Wrap(Node fragment)
    {
        var wrapper = new StackLayout();
        wrapper.Add(fragment);
        return wrapper;
    }

    internal T ItemAt(int index) => _values[index];

    internal TKey KeyAt(int index) => _keys[index];

    internal Node NodeAt(int index) => _nodes[index];

    internal TKey KeyOf(T item) => _key(item);

    internal int IndexOf(TKey key)
    {
        EnsureIndexValid();
        return _index.TryGetValue(key, out int index) ? index : -1;
    }

    private Node CreateTemplateNode(Scope scope, T value)
    {
        Scope.Activation activation = scope.Enter();
        try
        {
            Node node = _template(value) ?? throw new InvalidOperationException("A For template returned null.");
            if (_itemPrepared is not null)
            {
                if (node.IsFragment)
                    node = Wrap(node);
                _itemPrepared(node, value);
            }

            return node;
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    private void Reconcile()
    {
        int count = _buffer.Count;
        EnsureCapacity(count);
        if (_nextKeys.Length < count)
        {
            Array.Resize(ref _nextKeys, Math.Max(count, _nextKeys.Length * 2));
            Array.Resize(ref _nextValues, _nextKeys.Length);
        }

        Dictionary<TKey, int> nextIndex = _nextIndex;
        nextIndex.Clear();
        int created = 0;
        for (int j = 0; j < count; j++)
        {
            T value = _buffer[j];
            TKey key = _key(value);
            if (!nextIndex.TryAdd(key, j))
                throw new InvalidOperationException("For received the same key twice: " + key.ToString());
            _nextKeys[j] = key;
            _nextValues[j] = value;

            Node? replaced = null;
            if (_index.TryGetValue(key, out int old))
            {
                if (EqualityComparer<T>.Default.Equals(_values[old], value))
                {
                    _nextNodes[j] = _nodes[old];
                    _nextScopes[j] = _scopes[old];
                    _nodes[old] = null!; // Kept; what remains in _nodes is removed by Commit.
                    SetSource(j, old);
                    continue;
                }

                // The same key with a different value: the template captured the old one, so the item is built
                // again from the new one, in its place, without an exit or an entrance.
                replaced = _nodes[old];
                _scopes[old].Dispose();
                _nodes[old] = null!;
            }

            Scope scope = NewItemScope();
            Node node = CreateTemplateNode(scope, value);

            if (replaced is not null)
            {
                Detach(replaced);
                if (node.StyleDataOrNull is { } style)
                    style.PendingEnter = false;
            }
            else if (_exitCount > 0 && TakeExiting(key) is { } exiting)
            {
                TakeOver(exiting, node);
            }

            _nextNodes[j] = node;
            _nextScopes[j] = scope;
            SetSource(j, -1);
            created++;
        }

        _buffer.Clear();
        int oldCount = _count;
        Commit(count, created);

        Array.Clear(_keys, 0, oldCount);
        Array.Clear(_values, 0, oldCount);
        (_keys, _nextKeys) = (_nextKeys, _keys);
        (_values, _nextValues) = (_nextValues, _values);
        if (_nextKeys.Length < _keys.Length)
        {
            Array.Resize(ref _nextKeys, _keys.Length);
            Array.Resize(ref _nextValues, _keys.Length);
        }
        (_index, _nextIndex) = (_nextIndex, _index);
        _indexDirty = false;
    }

    private protected override void OnItemExiting(int oldIndex, Node node)
    {
        if (_exitKeys is null || _exitCount == _exitKeys.Length)
        {
            Array.Resize(ref _exitKeys, Math.Max(4, _exitCount * 2));
            Array.Resize(ref _exitNodes, _exitKeys.Length);
        }

        _exitKeys[_exitCount] = _keys[oldIndex];
        _exitNodes![_exitCount] = node;
        _exitCount++;
    }

    private protected override void OnItemExited(Node node)
    {
        for (int i = 0; i < _exitCount; i++)
        {
            if (_exitNodes![i] == node)
            {
                RemoveExit(i);
                return;
            }
        }
    }

    /// <summary>Takes the node of a key that is playing its exit out of the record, if there is one.</summary>
    private Node? TakeExiting(TKey key)
    {
        EqualityComparer<TKey> comparer = EqualityComparer<TKey>.Default;
        for (int i = 0; i < _exitCount; i++)
        {
            if (comparer.Equals(_exitKeys![i], key))
            {
                Node node = _exitNodes![i]!;
                RemoveExit(i);
                return node;
            }
        }

        return null;
    }

    private void RemoveExit(int index)
    {
        _exitCount--;
        _exitKeys![index] = _exitKeys[_exitCount];
        _exitNodes![index] = _exitNodes[_exitCount];
        _exitKeys[_exitCount] = default!;
        _exitNodes[_exitCount] = null;
    }
}
