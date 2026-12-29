using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Platform;

namespace Fuju.Fluent;

/// <summary>What one item of a strip of choices shows: the parts a <c>SelectorBarItem</c> and a <c>SegmentedItem</c> share.</summary>
internal sealed record ChoiceParts(IItemEntry Entry, ContentSlot Text, IconSlot? Icon, Func<bool>? IsEnabled)
{
    /// <summary>
    /// An item's button, without its look, place in a group or <see cref="IItemEntry"/> hook: the icon centred on the
    /// text's letters, then the text. An item with no text shows its icon alone.
    /// </summary>
    public static RowLayout Button(Func<ChoiceParts> parts, bool changes, float iconSize, float gap)
    {
        var button = new RowLayout();
        button.AlignItems(Align.Baseline).Justify(Justify.Center).Gap(gap);
        if (changes)
        {
            button.Add(UI.Dynamic(() => parts().IconNode(iconSize)));
            button.Add(UI.Dynamic(() => parts().TextNode()));
            button.Enabled(() => parts().IsEnabled?.Invoke() ?? true);
            if (Reactive.Untracked(() => parts().Text.Name) is not null)
                button.AccessibleName(() => parts().Text.Name ?? "");
            return button;
        }

        ChoiceParts fixedParts = parts();
        if (fixedParts.IconNode(iconSize) is { } icon)
            button.Add(icon);
        button.Add(fixedParts.TextNode());
        if (fixedParts.IsEnabled is { } isEnabled)
            button.Enabled(isEnabled);
        if (!fixedParts.Text.IsText)
            button.AccessibleName(fixedParts.Text);
        return button;
    }

    private Node? IconNode(float size) => Icon is { } icon ? UI.Icon(icon).Width(size).Height(size) : null;

    private Node TextNode() => Reactive.Untracked(() =>
    {
        Node node = Text.ToNode(static t => t.MaxLines(1));
        if (Icon is not null && Text.IsText)
            node.Visible(() => Text.Name is not ""); // No gap beside an icon alone.
        return node;
    });
}

/// <summary>
/// The items of a control bound to the application's own list, each keeping its node while its key stays, also when
/// another value arrives with the key: the node follows <see cref="Entry.Value"/>.
/// </summary>
internal sealed class KeyedItems<T, TKey>
    where TKey : notnull
{
    private readonly Signal<Entry[]> _entries = new([]);
    private Dictionary<TKey, Entry> _byKey = [];

    /// <summary>Follows a tracked sequence in the current scope.</summary>
    public KeyedItems(Func<IEnumerable<T>> items, Func<T, TKey> key) => Effect.Start(() =>
    {
        var byKey = new Dictionary<TKey, Entry>();
        var entries = new List<Entry>();
        foreach (T item in items())
        {
            TKey k = key(item);
            if (_byKey.TryGetValue(k, out Entry? entry))
                entry.Item.Value = item;
            else
                entry = new Entry(k, item);
            if (!byKey.TryAdd(k, entry))
                throw new InvalidOperationException("Two items have the same key: " + k + ".");
            entries.Add(entry);
        }

        _byKey = byKey;
        _entries.Value = [.. entries];
    });

    /// <summary>One node per item.</summary>
    public Node For(Func<Entry, Node> template) => UI.For(() => _entries.Value, static e => e, template);

    /// <summary>The index of the item with a key, or -1; tracked.</summary>
    public int IndexOf(TKey? key)
    {
        Entry[] entries = _entries.Value;
        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i].Is(key))
                return i;
        }

        return -1;
    }

    /// <summary>One item while its key is in the sequence.</summary>
    public sealed class Entry(TKey key, T item)
    {
        public TKey Key { get; } = key;

        public Signal<T> Item { get; } = new(item);

        /// <summary>The item; tracked.</summary>
        public T Value => Item.Value;

        public bool Is(TKey? key) => EqualityComparer<TKey?>.Default.Equals(Key, key);
    }
}

/// <summary>Where a strip of choices gets its items and its selection from: fixed items by index, or a list by key.</summary>
internal abstract class ChoiceSource
{
    /// <summary>The selected item's index, or -1; tracked.</summary>
    public abstract int SelectedIndex { get; }

    /// <summary>
    /// The nodes to put in the strip: a button per item, or one <c>For</c> of them.
    /// </summary>
    /// <param name="button">Makes an item's button from its parts (whether they change), whether it is selected, and what selects it.</param>
    public abstract IEnumerable<Node> Nodes(Func<Func<ChoiceParts>, bool, Func<bool>, Action, Node> button);

    /// <summary>The buttons in a strip that <see cref="Nodes"/> were put in.</summary>
    public abstract ReadOnlySpan<Node> Buttons(Node strip);

    public static ChoiceSource Fixed(Func<int> selected, Action<int> select, ChoiceParts[] items) => new Indexed(selected, select, items);

    public static ChoiceSource Keyed<T, TKey>(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, ChoiceParts> parts, Func<TKey?> selected, Action<TKey> select)
        where TKey : notnull =>
        new ByKey<T, TKey>(new KeyedItems<T, TKey>(items, key), parts, selected, select);

    private sealed class Indexed(Func<int> selected, Action<int> select, ChoiceParts[] items) : ChoiceSource
    {
        public override int SelectedIndex => selected() is >= 0 and int i ? Math.Min(i, items.Length - 1) : -1;

        public override IEnumerable<Node> Nodes(Func<Func<ChoiceParts>, bool, Func<bool>, Action, Node> button)
        {
            for (int i = 0; i < items.Length; i++)
            {
                int index = i;
                yield return button(() => items[index], false, () => SelectedIndex == index, () => select(index));
            }
        }

        public override ReadOnlySpan<Node> Buttons(Node strip) => strip.Children;
    }

    private sealed class ByKey<T, TKey>(KeyedItems<T, TKey> items, Func<T, ChoiceParts> parts, Func<TKey?> selected, Action<TKey> select) : ChoiceSource
        where TKey : notnull
    {
        public override int SelectedIndex => items.IndexOf(selected());

        public override IEnumerable<Node> Nodes(Func<Func<ChoiceParts>, bool, Func<bool>, Action, Node> button) =>
        [
            items.For(entry =>
            {
                Signal<ChoiceParts>? current = null;
                Effect.Start(() =>
                {
                    ChoiceParts now = parts(entry.Value);
                    if (current is null)
                        current = new(now);
                    else
                        current.Value = now;
                });
                return button(() => current!.Value, true, () => entry.Is(selected()), () => select(entry.Key));
            }),
        ];

        public override ReadOnlySpan<Node> Buttons(Node strip) => strip.Children[0].Children;
    }
}
