namespace Fuju;

/// <summary>How the selection of an item reaches the items above and below it, for an <see cref="ItemSelection{TKey}"/> of a hierarchy.</summary>
/// <typeparam name="TKey">The type of the items' keys.</typeparam>
internal abstract class SelectionCascade<TKey>
    where TKey : notnull
{
    /// <summary>Whether it is in effect; tracked.</summary>
    public abstract bool IsOn { get; }

    /// <summary>
    /// The state of an item while <paramref name="keys"/> are selected: selected, not, or <see langword="null"/> for one with
    /// some of the items under it selected. Tracked.
    /// </summary>
    public abstract bool? StateOf(TKey key, IReadOnlySet<TKey> keys);

    /// <summary>Adds items to a set of selected keys, with those under them, and each item above whose every child is selected then.</summary>
    public abstract void Select(HashSet<TKey> keys, IReadOnlyList<TKey> added);

    /// <summary>Takes an item out of a set of selected keys, with those under it and above it.</summary>
    public abstract void Deselect(HashSet<TKey> keys, TKey key);
}

/// <summary>
/// The selection of a tree with check boxes, as WinUI's <c>ViewModel::UpdateSelection</c> has it: an item goes with those
/// under it, and one with only some of them selected is partly so.
/// </summary>
/// <remarks>
/// A list reads the children of the items that are expanded and of no others, so this knows those that were read, and
/// keeps them after the item collapses. A selected key stands for everything under its item, read or not: children that
/// are read later under a selected item are selected, and those of one that is not are not.
/// </remarks>
internal sealed class HierarchyCascade<T, TKey>(HierarchyListNode<T, TKey> list, Func<bool> isOn) : SelectionCascade<TKey>
    where TKey : notnull
{
    private readonly Dictionary<TKey, TKey[]> _children = [];
    private readonly Dictionary<TKey, TKey> _parents = [];
    private readonly Signal<int> _version = new(0);
    private bool _follows;

    public override bool IsOn => isOn();

    // ---- The hierarchy ----

    /// <summary>The children of an item were read.</summary>
    public void Learn(TKey parent, List<T> children)
    {
        if (_children.TryGetValue(parent, out TKey[]? before))
        {
            foreach (TKey child in before)
            {
                if (IsUnder(child, parent))
                    _parents.Remove(child);
            }
        }

        var keys = new TKey[children.Count];
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = list.KeyOf(children[i]);
            _parents[keys[i]] = parent;
        }

        _children[parent] = keys;

        // An item moved under one that was under it: what was between them is read again later, and must not make a circle now.
        TKey at = parent;
        while (_parents.TryGetValue(at, out TKey? above))
        {
            if (IsUnder(above, parent))
            {
                _parents.Remove(at);
                break;
            }

            at = above;
        }

        _version.Value = _version.Peek() + 1;
    }

    /// <summary>The roots were read.</summary>
    public void LearnRoots(List<T> roots)
    {
        bool changed = false;
        foreach (T root in roots)
            changed |= _parents.Remove(list.KeyOf(root));
        if (changed)
            _version.Value = _version.Peek() + 1;
    }

    /// <summary>Asks the list for what it read so far, the first time it matters, and hears of the rest from then on.</summary>
    private void Follow()
    {
        if (_follows)
            return;
        _follows = true;
        list.Follow(this);
    }

    private bool IsUnder(TKey child, TKey parent) =>
        _parents.TryGetValue(child, out TKey? above) && EqualityComparer<TKey>.Default.Equals(above, parent);

    // ---- The states ----

    public override bool? StateOf(TKey key, IReadOnlySet<TKey> keys)
    {
        Follow();
        _ = _version.Value;
        if (keys.Count == 0)
            return false;
        TKey at = key;
        while (true)
        {
            if (keys.Contains(at))
                return true;
            if (!_parents.TryGetValue(at, out TKey? above))
                return Below(key, keys);
            at = above;
        }
    }

    /// <summary>The state of an item that is not selected itself, by the items under it.</summary>
    private bool? Below(TKey key, IReadOnlySet<TKey> keys)
    {
        if (!_children.TryGetValue(key, out TKey[]? children))
            return false;
        bool some = false, others = false;
        foreach (TKey child in children)
        {
            if (!IsUnder(child, key))
                continue; // It moved.
            bool? state = keys.Contains(child) ? true : Below(child, keys);
            if (state is null)
                return null;
            some |= state.Value;
            others |= !state.Value;
            if (some && others)
                return null;
        }

        return some;
    }

    // ---- Changes ----

    public override void Select(HashSet<TKey> keys, IReadOnlyList<TKey> added)
    {
        Follow();
        foreach (TKey key in added)
            AddWithDescendants(keys, key);

        // From the last on, so that the items under one are settled before it.
        var settled = new HashSet<TKey>();
        for (int i = added.Count - 1; i >= 0; i--)
        {
            if (_parents.TryGetValue(added[i], out TKey? parent) && settled.Add(parent))
                Settle(keys, parent);
        }
    }

    public override void Deselect(HashSet<TKey> keys, TKey key)
    {
        Follow();
        var path = new List<TKey> { key }; // From the item up.
        while (_parents.TryGetValue(path[^1], out TKey? above))
            path.Add(above);

        // What a selected item above stood for is from now on said of each of its other children.
        bool selected = false;
        for (int i = path.Count - 1; i > 0; i--)
        {
            selected |= keys.Remove(path[i]);
            if (!selected)
                continue;
            foreach (TKey child in _children[path[i]])
            {
                if (IsUnder(child, path[i]) && !EqualityComparer<TKey>.Default.Equals(child, path[i - 1]))
                    AddWithDescendants(keys, child);
            }
        }

        RemoveWithDescendants(keys, key);
    }

    /// <summary>Selects an item whose every child is selected, and so on above it.</summary>
    private void Settle(HashSet<TKey> keys, TKey key)
    {
        while (!keys.Contains(key) && Below(key, keys) == true)
        {
            keys.Add(key);
            if (!_parents.TryGetValue(key, out TKey? above))
                return;
            key = above;
        }
    }

    private void AddWithDescendants(HashSet<TKey> keys, TKey key)
    {
        keys.Add(key);
        if (!_children.TryGetValue(key, out TKey[]? children))
            return;
        foreach (TKey child in children)
        {
            if (IsUnder(child, key))
                AddWithDescendants(keys, child);
        }
    }

    private void RemoveWithDescendants(HashSet<TKey> keys, TKey key)
    {
        keys.Remove(key);
        if (!_children.TryGetValue(key, out TKey[]? children))
            return;
        foreach (TKey child in children)
        {
            if (IsUnder(child, key))
                RemoveWithDescendants(keys, child);
        }
    }
}
