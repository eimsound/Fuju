namespace Fuju;

/// <summary>Consecutive items under one header, in the order a control shows its items.</summary>
internal struct ItemGroup
{
    /// <summary>What the items have in common.</summary>
    public object Key;

    /// <summary>The first item's index.</summary>
    public int Start;

    public int Count;
}

/// <summary>Orders items by group, for the controls that show them under headers.</summary>
/// <typeparam name="T">The items' type.</typeparam>
internal abstract class ItemGrouping<T>
{
    /// <summary>
    /// Puts the items of each group together, the groups in the order of their first items and the items of each in the
    /// order they had, and lists the groups. Reads the application's function, tracked.
    /// </summary>
    /// <param name="items">The items, arranged in place.</param>
    /// <param name="groups">Receives the groups.</param>
    /// <param name="keepOrder">Keeps the groups in the order of the last call, for the same items in another order.</param>
    public abstract void Arrange(List<T> items, List<ItemGroup> groups, bool keepOrder = false);

    /// <summary>Whether the application makes the headers.</summary>
    public abstract bool HasHeader { get; }

    /// <summary>A group's header content.</summary>
    public abstract Node Header(object key);
}

/// <summary>Groups by an application's function.</summary>
/// <typeparam name="T">The items' type.</typeparam>
/// <typeparam name="TGroup">The type of what the items of a group have in common.</typeparam>
internal sealed class ItemGrouping<T, TGroup>(Func<T, TGroup> group, Func<TGroup, Node>? header) : ItemGrouping<T>
    where TGroup : notnull
{
    private readonly Dictionary<TGroup, int> _indexOf = [];
    private readonly List<int> _groupOf = [];
    private T[] _arranged = [];

    public override bool HasHeader => header is not null;

    public override void Arrange(List<T> items, List<ItemGroup> groups, bool keepOrder = false)
    {
        if (!keepOrder)
        {
            groups.Clear();
            _indexOf.Clear();
        }

        for (int g = 0; g < groups.Count; g++)
            groups[g] = new ItemGroup { Key = groups[g].Key };
        _groupOf.Clear();
        foreach (T item in items)
        {
            TGroup key = group(item);
            if (!_indexOf.TryGetValue(key, out int index))
            {
                index = groups.Count;
                _indexOf.Add(key, index);
                groups.Add(new ItemGroup { Key = key });
            }

            ItemGroup counted = groups[index];
            counted.Count++;
            groups[index] = counted;
            _groupOf.Add(index);
        }

        int start = 0;
        for (int g = 0; g < groups.Count; g++)
        {
            ItemGroup placed = groups[g];
            placed.Start = start;
            start += placed.Count;
            placed.Count = 0; // Counted again below, as the items are put in place.
            groups[g] = placed;
        }

        if (_arranged.Length < items.Count)
            _arranged = new T[Math.Max(items.Count, _arranged.Length * 2)];
        for (int i = 0; i < items.Count; i++)
        {
            ItemGroup filled = groups[_groupOf[i]];
            _arranged[filled.Start + filled.Count++] = items[i];
            groups[_groupOf[i]] = filled;
        }

        for (int i = 0; i < items.Count; i++)
            items[i] = _arranged[i];
        Array.Clear(_arranged, 0, items.Count);
    }

    public override Node Header(object key) => header is null
        ? UI.Text(key.ToString() ?? "")
        : header((TGroup)key) ?? throw new InvalidOperationException("A group's header returned null.");
}
