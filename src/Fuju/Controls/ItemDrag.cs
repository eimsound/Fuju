using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

/// <summary>
/// The drags that start from the items of one control: to another place among them, for a control whose items are put in
/// order by dragging, and with what the application says they are, to anywhere else. One drag serves both.
/// </summary>
/// <param name="control">The control; disabled, it starts no drag.</param>
/// <param name="dragged">The items a drag of one takes along, that one included, in the control's order.</param>
internal sealed class ItemDrag<T>(Node control, Func<T, IReadOnlyList<T>> dragged)
{
    private IReadOnlyList<T> _items = []; // Those of the drag in progress, if the application offers something for them.

    /// <summary>What the application offers for the items dragged.</summary>
    public Func<IReadOnlyList<T>, DragContent?>? Content { get; set; }

    /// <summary>Called with the items when a drag the application offered something for ends.</summary>
    public Action<IReadOnlyList<T>, DragResult>? Ended { get; set; }

    /// <summary>What the control's own drop target knows the drag by, or <see langword="null"/> for an item that stays where it is.</summary>
    public Func<T, (DataFormat Format, object Payload)?>? Reorder { get; set; }

    /// <summary>Called when any drag ends.</summary>
    public Action? ReorderEnded { get; set; }

    /// <summary>The items were put in another order: they left for nowhere, whatever the system says the drop did.</summary>
    public bool Reordered { private get; set; }

    /// <summary>Has a node start the drags of its item.</summary>
    public void Attach(Node node, Func<T> item) => node.DragSource(() => Start(Reactive.Untracked(item)), End);

    private DragContent? Start(T item)
    {
        if (!control.IsEffectivelyEnabled)
            return null;
        Reordered = false;
        _items = [];
        DragContent? content = null;
        if (Content is { } offer)
        {
            IReadOnlyList<T> items = dragged(item);
            content = offer(items);
            if (content is not null)
                _items = items;
        }

        if (Reorder?.Invoke(item) is not { } own)
            return content;
        content ??= new DragContent { AllowedEffects = DragEffects.Move };
        if (content.IndexOf(own.Format) < 0)
            content.Add(own.Format, () => own.Payload);
        return content;
    }

    private void End(DragResult result)
    {
        ReorderEnded?.Invoke();
        IReadOnlyList<T> items = _items;
        _items = [];
        if (items.Count > 0)
            Ended?.Invoke(items, Reordered ? default : result);
    }
}

/// <summary>The items that go together: the selected ones when one of them is dragged.</summary>
internal static class ItemDrag
{
    /// <summary>The items a drag of one takes along, in order: the selection if it is one of several selected, else itself alone.</summary>
    /// <param name="selection">The selection, if the control has one.</param>
    /// <param name="item">The item under the pointer.</param>
    /// <param name="key">Its key.</param>
    /// <param name="count">The number of places the control shows.</param>
    /// <param name="keyAt">The key at a place.</param>
    /// <param name="itemAt">The item at a place.</param>
    /// <param name="takes">Whether the place holds an item that can go.</param>
    /// <param name="indices">Receives the items' places, if asked for.</param>
    public static List<T> Together<T, TKey>(ItemSelection<TKey>? selection, T item, TKey key, int count, Func<int, TKey> keyAt, Func<int, T> itemAt,
        Func<int, bool>? takes = null, List<int>? indices = null)
        where TKey : notnull
    {
        if (selection is null || Reactive.Untracked(() => Several(selection, key)) is not { } isSelected)
            return [item];
        var items = new List<T>();
        for (int i = 0; i < count; i++)
        {
            if (!isSelected(keyAt(i)) || (takes is not null && !takes(i)))
                continue;
            items.Add(itemAt(i));
            indices?.Add(i);
        }

        return items;
    }

    /// <summary>Whether each item is selected, if one item is and others may be with it.</summary>
    internal static Func<TKey, bool>? Several<TKey>(ItemSelection<TKey> selection, TKey key)
        where TKey : notnull
    {
        if (!selection.AllowsMultiple || !selection.Contains(key))
            return null;
        if (selection.Cascades)
            return k => Reactive.Untracked(() => selection.Contains(k)); // One key may stand for several items.
        IReadOnlySet<TKey> keys = selection.Keys;
        return keys.Count > 1 ? keys.Contains : null;
    }

    /// <summary>
    /// Fills in a move by one place among the items, of the item the keyboard is on and those selected with it: before the
    /// item in front of the first of them, or after the one behind the last.
    /// </summary>
    /// <returns>Whether the item can go and there is a place that way.</returns>
    public static bool Step<T, TKey>(ListViewReorderEventArgs<T> args, ItemSelection<TKey>? selection, int index, bool back, int count, Func<int, TKey> keyAt,
        Func<int, T> itemAt, Func<int, bool> takes)
        where TKey : notnull
    {
        if (!takes(index))
            return false;
        // Source: ListViewBase_Partial_Reorder.cpp, OnKeyboardReorder: the items dragged go together to one place before the first or after the last.
        List<int> indices = [];
        Together(selection, itemAt(index), keyAt(index), count, keyAt, itemAt, takes, indices);
        int target = back ? (indices.Count > 0 ? indices[0] : index) - 1 : (indices.Count > 0 ? indices[^1] : index) + 1;
        if (target < 0 || target >= count)
            return false;
        args.Set(itemAt(index), index, itemAt(target), back ? ListViewDropPosition.Before : ListViewDropPosition.After, target);
        SetItems(args, selection, keyAt(index), count, keyAt, itemAt, takes);
        return true;
    }

    /// <summary>Has the application put items in another order, and applies what it set.</summary>
    /// <param name="reorder">The application's handler.</param>
    /// <param name="args">What was asked of it.</param>
    /// <param name="indexOf">The index of an item now, or -1.</param>
    /// <returns>Whether any of the items is at another index than before: the application may leave them where they are.</returns>
    public static bool Reorder<T>(Action<ListViewReorderEventArgs<T>> reorder, ListViewReorderEventArgs<T> args, Func<T, int> indexOf)
    {
        IReadOnlyList<T> items = args.Items;
        var before = new int[items.Count];
        for (int i = 0; i < before.Length; i++)
            before[i] = indexOf(items[i]);
        reorder(args);
        Reactive.Flush();
        for (int i = 0; i < before.Length; i++)
        {
            if (indexOf(items[i]) != before[i])
                return true;
        }

        return false;
    }

    /// <summary>Fills in every item a reorder moves, and where they go once they are all taken out.</summary>
    public static void SetItems<T, TKey>(ListViewReorderEventArgs<T> args, ItemSelection<TKey>? selection, TKey key, int count, Func<int, TKey> keyAt,
        Func<int, T> itemAt, Func<int, bool> takes)
        where TKey : notnull
    {
        int target = args.TargetIndex <= args.SourceIndex ? args.TargetIndex : args.TargetIndex + 1; // Before anything is removed.
        List<int> indices = [];
        List<T> items = Together(selection, args.Item, key, count, keyAt, itemAt, takes, indices);
        if (indices.Count == 0)
        {
            args.SetItems(items, args.TargetIndex);
            return;
        }

        int insertion = target;
        foreach (int index in indices)
        {
            if (index < insertion)
                target--;
        }

        args.SetItems(items, target);
    }
}
