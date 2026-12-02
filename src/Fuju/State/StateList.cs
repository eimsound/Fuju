using System.Collections;

namespace Fuju;

/// <summary>A list that reports changes. Every read (count, indexer, enumeration) is tracked as one dependency.</summary>
/// <remarks>
/// The list is observed as a whole: any change schedules every computation that read any part of it.
/// Item-level state belongs in the items themselves, as properties of <see cref="Observable"/> objects.
/// Like every state, the list belongs to the UI thread; in development builds using it from another
/// thread throws.
/// </remarks>
/// <typeparam name="T">The type of the items.</typeparam>
public sealed class StateList<T> : Observable, IReadOnlyList<T>
{
    private readonly List<T> _items;
    private long _version;
    private long _validFromVersion;
    private StateListChange[]? _changes;
    private bool _trackSplices;

    /// <summary>Creates an empty list.</summary>
    public StateList()
    {
        _items = [];
    }

    /// <summary>Creates a list holding a copy of a sequence.</summary>
    public StateList(IEnumerable<T> items)
    {
        _items = [.. items];
    }

    /// <summary>The number of items.</summary>
    public int Count
    {
        get
        {
            Track(ref _version);
            return _items.Count;
        }
    }

    /// <summary>Gets or replaces the item at an index.</summary>
    public T this[int index]
    {
        get
        {
            Track(ref _version);
            return _items[index];
        }
        set
        {
            VerifyAccess();
            if (EqualityComparer<T>.Default.Equals(_items[index], value))
                return;
            _items[index] = value;
            Bump(StateListChange.Replace(index));
        }
    }

    /// <summary>Adds an item at the end.</summary>
    public void Add(T item)
    {
        VerifyAccess();
        int index = _items.Count;
        _items.Add(item);
        Bump(StateListChange.Insert(index, 1));
    }

    /// <summary>Adds a sequence of items at the end.</summary>
    public void AddRange(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        VerifyAccess();
        int start = _items.Count;
        if (items is StateList<T> other)
        {
            other.TrackStructure();
            if (ReferenceEquals(other, this))
            {
                _items.EnsureCapacity(start * 2);
                for (int i = 0; i < start; i++)
                    _items.Add(_items[i]);
            }
            else
            {
                _items.AddRange(other._items);
            }
        }
        else
        {
            _items.AddRange(items);
        }

        int inserted = _items.Count - start;
        if (inserted > 0)
            Bump(StateListChange.Insert(start, inserted));
    }

    /// <summary>Inserts an item at an index.</summary>
    public void Insert(int index, T item)
    {
        VerifyAccess();
        _items.Insert(index, item);
        Bump(StateListChange.Insert(index, 1));
    }

    /// <summary>Inserts a sequence of items at an index.</summary>
    public void InsertRange(int index, IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        VerifyAccess();
        int before = _items.Count;
        if (items is StateList<T> other)
        {
            other.TrackStructure();
            if (ReferenceEquals(other, this))
                _items.InsertRange(index, _items.ToArray());
            else
                _items.InsertRange(index, other._items);
        }
        else
        {
            _items.InsertRange(index, items);
        }

        int inserted = _items.Count - before;
        if (inserted > 0)
            Bump(StateListChange.Insert(index, inserted));
    }

    /// <summary>Removes the first occurrence of an item.</summary>
    /// <returns>Whether the item was found.</returns>
    public bool Remove(T item)
    {
        VerifyAccess();
        int index = _items.IndexOf(item);
        if (index < 0)
            return false;
        _items.RemoveAt(index);
        Bump(StateListChange.Remove(index, 1));
        return true;
    }

    /// <summary>Removes the item at an index.</summary>
    public void RemoveAt(int index)
    {
        VerifyAccess();
        _items.RemoveAt(index);
        Bump(StateListChange.Remove(index, 1));
    }

    /// <summary>Removes a range of items starting at an index.</summary>
    public void RemoveRange(int index, int count)
    {
        VerifyAccess();
        _items.RemoveRange(index, count);
        if (count > 0)
            Bump(StateListChange.Remove(index, count));
    }

    /// <summary>Removes every item.</summary>
    public void Clear()
    {
        VerifyAccess();
        if (_items.Count == 0)
            return;
        _items.Clear();
        Bump(StateListChange.ResetChange);
    }

    /// <summary>Replaces every item with a new sequence.</summary>
    public void ReplaceAll(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        VerifyAccess();
        if (ReferenceEquals(items, this))
            return;

        if (items is T[] array)
        {
            if (_items.Count == 0 && array.Length == 0)
                return;
            _items.Clear();
            _items.AddRange(array);
        }
        else if (items is List<T> list)
        {
            if (_items.Count == 0 && list.Count == 0)
                return;
            if (ReferenceEquals(list, _items))
                return;
            _items.Clear();
            _items.AddRange(list);
        }
        else if (items is StateList<T> other)
        {
            other.TrackStructure();
            if (_items.Count == 0 && other._items.Count == 0)
                return;
            _items.Clear();
            _items.AddRange(other._items);
        }
        else
        {
            List<T> copy = [.. items];
            if (_items.Count == 0 && copy.Count == 0)
                return;
            _items.Clear();
            _items.AddRange(copy);
        }

        Bump(StateListChange.ResetChange);
    }

    /// <summary>Moves the item at one index to another.</summary>
    public void Move(int from, int to)
    {
        VerifyAccess();
        if (from == to)
            return;
        T item = _items[from];
        _ = _items[to];
        _items.RemoveAt(from);
        _items.Insert(to, item);
        Bump(StateListChange.Move(from, to));
    }

    /// <summary>Sorts the items using the default comparer.</summary>
    public void Sort() => Sort((IComparer<T>?)null);

    /// <summary>Sorts the items using a comparer.</summary>
    public void Sort(IComparer<T>? comparer)
    {
        VerifyAccess();
        if (_items.Count <= 1)
            return;
        _items.Sort(comparer);
        Bump(StateListChange.ResetChange);
    }

    /// <summary>Sorts the items using a comparison delegate.</summary>
    public void Sort(Comparison<T> comparison)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        VerifyAccess();
        if (_items.Count <= 1)
            return;
        _items.Sort(comparison);
        Bump(StateListChange.ResetChange);
    }

    /// <summary>The index of the first occurrence of an item, or -1.</summary>
    public int IndexOf(T item)
    {
        Track(ref _version);
        return _items.IndexOf(item);
    }

    /// <summary>Whether the list contains an item.</summary>
    public bool Contains(T item)
    {
        Track(ref _version);
        return _items.Contains(item);
    }

    /// <summary>Returns an enumerator over the items. The read is tracked once, when this is called.</summary>
    public List<T>.Enumerator GetEnumerator()
    {
        Track(ref _version);
        return _items.GetEnumerator();
    }

    IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    internal long ChangeVersion => _version;

    internal int RawCount => _items.Count;

    internal T ItemAt(int index) => _items[index];

    internal void CopyTo(List<T> destination) => destination.AddRange(_items);

    internal void TrackStructure() => Track(ref _version);

    internal void BeginSpliceTracking() => _trackSplices = true;

    internal bool TryGetSingleChange(long fromVersion, out StateListChange change)
    {
        if (_version - fromVersion != 1 || fromVersion < _validFromVersion || _changes is null)
        {
            change = default;
            return false;
        }

        change = _changes[(int)(fromVersion & StateListSplice.RingMask)];
        return change.Kind != StateListChangeKind.Reset;
    }

    internal bool TryCopyChanges(long fromVersion, Span<StateListChange> destination, out int count)
    {
        long delta = _version - fromVersion;
        if (delta <= 0 || delta > destination.Length || fromVersion < _validFromVersion || _changes is null)
        {
            count = 0;
            return false;
        }

        int n = (int)delta;
        for (int i = 0; i < n; i++)
        {
            StateListChange change = _changes[(int)((fromVersion + i) & StateListSplice.RingMask)];
            if (change.Kind == StateListChangeKind.Reset)
            {
                count = 0;
                return false;
            }

            destination[i] = change;
        }

        count = n;
        return true;
    }

    private void Bump(StateListChange change)
    {
        if (!_trackSplices || change.Kind == StateListChangeKind.Reset)
        {
            _version++;
            _validFromVersion = _version;
        }
        else
        {
            _changes ??= new StateListChange[StateListSplice.RingSize];
            _changes[(int)(_version & StateListSplice.RingMask)] = change;
            _version++;
            if (_version - _validFromVersion > StateListSplice.RingSize)
                _validFromVersion = _version - StateListSplice.RingSize;
        }

        Changed(ref _version);
    }
}
