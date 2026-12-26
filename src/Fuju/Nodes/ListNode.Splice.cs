namespace Fuju;

public abstract partial class ListNode
{
    private Action? _afterMeasure;

    internal void SetAfterMeasure(Action? callback) => _afterMeasure = callback;

    private void NotifyMeasured() => _afterMeasure?.Invoke();

    private protected void ResetLastChangeCounts()
    {
        LastCreated = 0;
        LastDestroyed = 0;
    }

    internal bool TryGetMaterializedAt(int position, out int sourceIndex, out Node node)
    {
        Item item = _items[position];
        if (item.Stamp != _pass)
        {
            sourceIndex = -1;
            node = null!;
            return false;
        }

        sourceIndex = item.Index;
        node = item.Node;
        return true;
    }

    internal Node? FindMaterializedNode(int sourceIndex) =>
        FindItem(sourceIndex) is { } item && item.Stamp == _pass ? item.Node : null;

    // ---- For text selection ----

    /// <summary>Whether the items are controls that take presses (a table's or a tree's rows), whose text no selection includes.</summary>
    internal bool ItemsTakePresses { get; set; }

    /// <summary>The source key at a selection endpoint, even if its item has never been built.</summary>
    internal abstract object SelectionKeyAt(int index);

    /// <summary>The index of the item with a key given by <see cref="SelectionKeyAt"/>, or -1 if there is none.</summary>
    internal abstract int SelectionIndexOf(object key);

    /// <summary>The number of materialised items, including one kept outside the range because it holds focus.</summary>
    internal int LiveItemCount => _items.Count;

    /// <summary>The materialised item at a position among them, in index order.</summary>
    internal Node LiveItemAt(int position, out int index)
    {
        Item item = _items[position];
        index = item.Index;
        return item.Node;
    }

    /// <summary>The node of the item at an index, if it is materialised.</summary>
    internal Node? LiveItemNode(int index) => FindItem(index)?.Node;

    /// <summary>
    /// Builds the item at an index from the template without materialising it: in a scope of its own, not mounted, not
    /// laid out, with the components in it built, for reading its content (a copy of a selection through items out of
    /// view). The caller disposes <paramref name="scope"/>, which ends everything the build started.
    /// </summary>
    internal Node BuildDetached(int index, out Scope scope)
    {
        scope = new Scope(_owner ?? Host?.RootScope, this);
        Scope.Activation activation = scope.Enter();
        try
        {
            Node node = CreateItemNode(index) ?? throw new InvalidOperationException("A List template returned null.");
            BuildComponents(node);
            return node;
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    private static void BuildComponents(Node node)
    {
        if (node is Component component)
            component.BuildDetached();
        foreach (Node child in node.Children)
            BuildComponents(child);
    }

    /// <summary>
    /// Appends what an item copies as when all of it is selected, straight from its data (<c>.SelectionText(...)</c>,
    /// <c>.SelectionItemContent(...)</c>); false when the list has neither and the item is read from its nodes.
    /// </summary>
    internal virtual bool AppendSelectionOf(int index, SelectionContent content) => false;

    /// <inheritdoc/>
    protected override void OnMount() => ListSelection.Installed?.Mounted(this);

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        ListSelection.Installed?.Unmounted(this);
        base.OnUnmount();
    }
}

public sealed partial class ListNode<T, TKey>
{
    private List<TKey> _keys = [];
    private List<TKey> _nextKeys = [];
    private StateList<T>? _trackedList;
    private long _trackedVersion;
    private bool _indexDirty;
    private List<StateListSegment>? _segments;
    private List<int>? _removedOldIndices;
    private Func<T, string>? _selectionText;
    private Action<T, SelectionContent>? _selectionContent;

    /// <summary>Gives the text a wholly selected item copies as straight from its data (<c>.SelectionText(...)</c>).</summary>
    internal void SetSelectionText(Func<T, string>? text)
    {
        _selectionText = text;
        _selectionContent = null;
    }

    /// <summary>Gives what a wholly selected item copies as, text and other formats, straight from its data (<c>.SelectionItemContent(...)</c>).</summary>
    internal void SetSelectionContent(Action<T, SelectionContent>? content)
    {
        _selectionContent = content;
        _selectionText = null;
    }

    internal override object SelectionKeyAt(int index) => _keys[index];

    internal override int SelectionIndexOf(object key) => key is TKey k ? IndexOf(k) : -1;

    internal override bool AppendSelectionOf(int index, SelectionContent content)
    {
        if ((uint)index >= (uint)_values.Count)
            return false;
        if (_selectionContent is { } write)
            write(_values[index], content);
        else if (_selectionText is { } text)
            content.Append(text(_values[index]));
        else
            return false;
        return true;
    }

    private void EnsureIndexValid()
    {
        if (!_indexDirty)
            return;
        _index.Clear();
        _index.EnsureCapacity(_keys.Count);
        for (int i = 0; i < _keys.Count; i++)
            _index[_keys[i]] = i;
        _indexDirty = false;
    }

    private void EnsureSourcesCapacity(int count)
    {
        if (_sources.Length < count)
            _sources = new int[Math.Max(count, _sources.Length * 2)];
    }

    private bool TryUpdateFromStateList(IEnumerable<T> values)
    {
        if (values is not StateList<T> state)
        {
            _trackedList = null;
            _trackedVersion = 0;
            return false;
        }

        state.TrackStructure();
        Computation? tracking = Computation.Current;
        Computation.Current = null;
        try
        {
            if (!ReferenceEquals(state, _trackedList))
            {
                state.BeginSpliceTracking();
                _trackedList = state;
                _trackedVersion = state.ChangeVersion;
                _next.Clear();
                state.CopyTo(_next);
                Reconcile();
                return true;
            }

            long version = state.ChangeVersion;
            if (version == _trackedVersion)
            {
                ResetLastChangeCounts();
                return true;
            }

            if (state.TryGetSingleChange(_trackedVersion, out StateListChange single) &&
                TryApplySingle(state, single))
            {
                _trackedVersion = version;
                return true;
            }

            if (state.TryCopyChanges(_trackedVersion, StateListSplice.SharedBuffer, out int changeCount) &&
                TryApplyBatch(state, changeCount))
            {
                _trackedVersion = version;
                return true;
            }

            _trackedVersion = version;
            _next.Clear();
            state.CopyTo(_next);
            Reconcile();
            return true;
        }
        finally
        {
            Computation.Current = tracking;
        }
    }

    private bool TryApplySingle(StateList<T> state, StateListChange change)
    {
        switch (change.Kind)
        {
            case StateListChangeKind.Insert:
            {
                if (change.Count != 1)
                    return false;
                int index = change.Index;
                T item = state.ItemAt(index);
                TKey key = _key(item);
                if (!_index.TryAdd(key, index))
                    throw new InvalidOperationException("List received the same key twice: " + key.ToString());

                if (index < _keys.Count)
                    _indexDirty = true;
                _values.Insert(index, item);
                _keys.Insert(index, key);
                ApplySplice(index, 0, 1);
                return true;
            }

            case StateListChangeKind.Remove:
            {
                int index = change.Index;
                int count = change.Count;
                if (index + count < _keys.Count)
                    _indexDirty = true;
                for (int i = 0; i < count; i++)
                    _index.Remove(_keys[index + i]);

                _values.RemoveRange(index, count);
                _keys.RemoveRange(index, count);
                ApplySplice(index, count, 0);
                return true;
            }

            case StateListChangeKind.Move:
            {
                int from = change.Index;
                int to = change.ToIndex;
                T item = _values[from];
                TKey key = _keys[from];
                _values.RemoveAt(from);
                _values.Insert(to, item);
                _keys.RemoveAt(from);
                _keys.Insert(to, key);
                _indexDirty = true;

                int count = _values.Count;
                EnsureSourcesCapacity(count);
                for (int j = 0; j < count; j++)
                    _sources[j] = j;
                if (from < to)
                {
                    for (int j = from; j < to; j++)
                        _sources[j] = j + 1;
                }
                else
                {
                    for (int j = to + 1; j <= from; j++)
                        _sources[j] = j - 1;
                }

                _sources[to] = from;
                ApplySourceChange(count, new ReadOnlySpan<int>(_sources, 0, count));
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
                    T oldItem = _values[index];
                    _values[index] = newItem;
                    ResetLastChangeCounts();
                    bool headerChanged = RefreshHeaderFlag(index);
                    if (!EqualityComparer<T>.Default.Equals(oldItem, newItem))
                        Rematerialize(index);
                    else if (headerChanged)
                        InvalidateScroll();
                    return true;
                }

                if (_index.ContainsKey(newKey))
                    throw new InvalidOperationException("List received the same key twice: " + newKey.ToString());

                _index.Remove(oldKey);
                _index.Add(newKey, index);
                _values[index] = newItem;
                _keys[index] = newKey;
                ApplySplice(index, 1, 1);
                return true;
            }

            default:
                return false;
        }
    }

    private bool TryApplyBatch(StateList<T> state, int changeCount)
    {
        int oldCount = _values.Count;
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

        EnsureSourcesCapacity(newCount);
        Dictionary<TKey, int> reclaimed = _nextIndex;
        reclaimed.Clear();
        for (int i = 0; i < removedOldIndices.Count; i++)
        {
            int oldIdx = removedOldIndices[i];
            TKey oldKey = _keys[oldIdx];
            _index.Remove(oldKey);
            reclaimed.TryAdd(oldKey, oldIdx);
        }

        _next.Clear();
        _next.EnsureCapacity(newCount);
        _nextKeys.Clear();
        _nextKeys.EnsureCapacity(newCount);

        int j = 0;
        for (int s = 0; s < segments.Count; s++)
        {
            StateListSegment seg = segments[s];
            if (seg.OldStart >= 0)
            {
                int oldStart = seg.OldStart;
                for (int k = 0; k < seg.Length; k++)
                {
                    int oldIdx = oldStart + k;
                    _next.Add(_values[oldIdx]);
                    _nextKeys.Add(_keys[oldIdx]);
                    _sources[j++] = oldIdx;
                }

                continue;
            }

            for (int k = 0; k < seg.Length; k++)
            {
                T item = state.ItemAt(j);
                TKey key = _key(item);
                if (!_index.TryAdd(key, j))
                {
                    reclaimed.Clear();
                    _next.Clear();
                    _nextKeys.Clear();
                    _indexDirty = true;
                    throw new InvalidOperationException("List received the same key twice: " + key.ToString());
                }

                _next.Add(item);
                _nextKeys.Add(key);
                int source = reclaimed.Remove(key, out int reclaimedOld) ? reclaimedOld : -1;
                _sources[j] = source;
                if (source >= 0 && !EqualityComparer<T>.Default.Equals(_values[source], item))
                    (_replaced ??= []).Add(j);
                j++;
            }
        }

        reclaimed.Clear();
        (_values, _next) = (_next, _values);
        (_keys, _nextKeys) = (_nextKeys, _keys);
        _next.Clear();
        _nextKeys.Clear();
        _indexDirty = _keys.Count > 0;
        ApplySourceChange(newCount, new ReadOnlySpan<int>(_sources, 0, newCount));
        if (_replaced is { Count: > 0 } replaced)
        {
            foreach (int replacedIndex in replaced)
            {
                RefreshHeaderFlag(replacedIndex);
                Rematerialize(replacedIndex);
            }
            replaced.Clear();
        }
        return true;
    }
}
