namespace Fuju;

/// <summary>Turns state that holds the one selected key, or none, into the set of keys a selection is bound to.</summary>
internal static class SingleSelection
{
    /// <summary>Reads the key as a set, made again only when the key changes.</summary>
    public static Func<IReadOnlySet<TKey>> Get<TKey>(Func<KeyOrNone<TKey>> selected)
        where TKey : notnull
    {
        KeyOrNone<TKey> last = default;
        HashSet<TKey> keys = [];
        return () =>
        {
            KeyOrNone<TKey> now = selected();
            if (now.HasKey != last.HasKey || (now.HasKey && !EqualityComparer<TKey>.Default.Equals(now.Key, last.Key)))
            {
                keys = now.HasKey ? [now.Key] : [];
                last = now;
            }

            return keys;
        };
    }

    public static Func<IReadOnlySet<TKey>> OfReference<TKey>(Func<TKey?> selected)
        where TKey : class
    {
        ArgumentNullException.ThrowIfNull(selected);
        return Get(() => selected() is { } key ? new KeyOrNone<TKey>(key) : default);
    }

    public static Func<IReadOnlySet<TKey>> OfValue<TKey>(Func<TKey?> selected)
        where TKey : struct
    {
        ArgumentNullException.ThrowIfNull(selected);
        return Get(() => selected() is { } key ? new KeyOrNone<TKey>(key) : default);
    }

    public static Action<IReadOnlySet<TKey>> ToReference<TKey>(Action<TKey?> select)
        where TKey : class
    {
        ArgumentNullException.ThrowIfNull(select);
        return keys => select(keys.FirstOrDefault());
    }

    public static Action<IReadOnlySet<TKey>> ToValue<TKey>(Action<TKey?> select)
        where TKey : struct
    {
        ArgumentNullException.ThrowIfNull(select);
        return keys => select(keys.Count > 0 ? keys.First() : null);
    }
}

/// <summary>The one selected key, or none.</summary>
internal readonly struct KeyOrNone<TKey>(TKey key)
{
    public readonly bool HasKey = true;
    public readonly TKey Key = key;
}
