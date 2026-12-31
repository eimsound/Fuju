using Fuju.Accessibility;
using Fuju.Input;

namespace Fuju;

/// <summary>What the sources of the lists share: the items' text for typing, and what invoking one does.</summary>
internal abstract class TemplateItemSource<T, TKey> : ItemSource<TKey>
    where TKey : notnull
{
    /// <summary>What typing matches, the item's <c>ToString()</c> by default.</summary>
    public Func<T, string> Text { get; set; } = static item => item?.ToString() ?? "";

    /// <summary>Called when an item is invoked.</summary>
    public Action<T>? Invoked { get; set; }

    /// <summary>Whether an item can be used, by the item itself: a list knows it of the rows it has not made too.</summary>
    public Func<T, bool>? Enabled { get; set; }

    /// <summary>The item at an index.</summary>
    protected abstract T ItemAt(int index);

    /// <inheritdoc/>
    public override string? TextOf(int index) => Text(ItemAt(index));

    /// <inheritdoc/>
    public override bool Invoke(int index)
    {
        if (Invoked is not { } invoked)
            return false;
        invoked(ItemAt(index));
        return true;
    }

    /// <summary>
    /// Whether an item can be used: by <see cref="Enabled"/> and by its node, if it has one, since the application may have
    /// disabled that with <c>.Enabled(...)</c>.
    /// </summary>
    protected bool IsItemEnabled(int index) => NodeOf(index) is not { IsEnabled: false } && (Enabled is not { } enabled || enabled(ItemAt(index)));

    /// <summary>Has an item's node be disabled while the item is.</summary>
    public void BindEnabled(Node node, T item)
    {
        if (Enabled is { } enabled)
            node.Enabled(() => enabled(item));
    }

    /// <summary>The items a page key passes: a viewport's, less one, of rows as high as the list says or as most lists' are.</summary>
    protected static int PageOf(ListNode list)
    {
        Size viewport = list.ViewportSizeUntracked;
        float extent = list.FixedItemExtent > 0 ? list.FixedItemExtent : ListViewNode.DefaultItemHeight;
        return Math.Max(1, (int)((list.FlowOrientation == Orientation.Vertical ? viewport.Height : viewport.Width) / extent) - 1);
    }

    /// <summary>Scrolls an item into view, and to the very start for the first one, so that a header before it shows as well.</summary>
    protected static void RevealIn(ListNode list, int index, bool isFirst)
    {
        if (isFirst)
            list.ScrollToTopFor(index);
        else
            list.ScrollToIndex(index, ScrollAlignment.Nearest);
    }
}

/// <summary>The items of a <c>List</c>, along its axis.</summary>
internal sealed class ListItemSource<T, TKey>(ListNode<T, TKey> list) : TemplateItemSource<T, TKey>
    where TKey : notnull
{
    /// <summary>Whether the list's section headers are passed over; a list view decides which items are headers itself.</summary>
    public bool SkipsHeaders { get; set; } = true;

    public override int Count => list.Count;

    public override int FirstVisibleIndex => list.FirstVisibleIndex;

    public override TKey KeyAt(int index) => list.KeyAt(index);

    public override int IndexOf(TKey key) => list.IndexOf(key);

    protected override T ItemAt(int index) => list[index];

    public override Node? NodeOf(int index) => list.MaterializedNode(index);

    public override bool IsEnabled(int index) => !(SkipsHeaders && list.IsHeaderIndex(index)) && IsItemEnabled(index);

    public override void Reveal(int index) => RevealIn(list, index, NextEnabled(0, 1) == index);

    public override int Move(int index, ItemMove move)
    {
        if (list.FlowOrientation == Orientation.Vertical)
            return MoveAlong(index, move, ItemMove.Up, ItemMove.Down, PageOf(list));
        return list.IsRightToLeft
            ? MoveAlong(index, move, ItemMove.Right, ItemMove.Left, PageOf(list))
            : MoveAlong(index, move, ItemMove.Left, ItemMove.Right, PageOf(list));
    }

    internal override bool CanReorder => list.Reorder is not null;

    internal override bool Reorder(int index, ItemMove move)
    {
        // Source: ListViewBase_Partial_Reorder.cpp, OnKeyboardReorder: right-to-left layout turns the arrows of a horizontal panel only.
        bool back = move is ItemMove.Up or ItemMove.Left;
        return list.Reorder!.Step(index, back != (list.FlowOrientation == Orientation.Horizontal && list.IsRightToLeft));
    }

    public override (int Position, int Size) PositionInSet(int index) => SkipsHeaders
        ? (index + 1 - list.HeadersBefore(index), list.Count - list.HeadersBefore(list.Count))
        : (index + 1, list.Count);
}

/// <summary>The visible items of a <c>HierarchyList</c>, with the keys a tree expands and collapses with.</summary>
internal sealed class HierarchyItemSource<T, TKey>(HierarchyListNode<T, TKey> list) : TemplateItemSource<T, TKey>
    where TKey : notnull
{
    /// <summary>The navigator that moves over the items, for the keys that move to a parent or a child.</summary>
    public ItemNavigator<TKey>? Navigator { get; set; }

    public override int Count => list.Count;

    public override int FirstVisibleIndex => list.FirstVisibleIndex;

    public override TKey KeyAt(int index) => list.KeyAt(index);

    public override int IndexOf(TKey key) => list.IndexOf(key);

    protected override T ItemAt(int index) => list[index].Item;

    public override Node? NodeOf(int index) => list.MaterializedNode(index);

    public override bool IsEnabled(int index) => !list[index].IsPlaceholder && IsItemEnabled(index);

    public override void Reveal(int index) => RevealIn(list, index, NextEnabled(0, 1) == index);

    public override int Move(int index, ItemMove move) => MoveAlong(index, move, ItemMove.Up, ItemMove.Down, PageOf(list));

    internal override bool CanReorder => list.Reorder is not null;

    internal override bool Reorder(int index, ItemMove move) => list.Reorder!.Step(index, back: move is ItemMove.Up or ItemMove.Left);

    /// <summary>Its place among its siblings.</summary>
    public override (int Position, int Size) PositionInSet(int index)
    {
        int depth = list[index].Depth;
        int position = 0, size = 0;
        for (int i = list.ParentIndexOf(index) + 1; i < list.Count && list[i].Depth >= depth; i++)
        {
            if (list[i].Depth != depth || list[i].IsPlaceholder)
                continue;
            size++;
            if (i <= index)
                position++;
        }

        return (position, size);
    }

    public override bool OnKey(int index, KeyEventArgs e)
    {
        if (e.Key.IsCharacter && e.Key.CodePoint == '*' && (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) == 0)
        {
            ExpandSiblings(index);
            return true;
        }

        if (e.Key.Named is not (NamedKey.ArrowLeft or NamedKey.ArrowRight) || e.Modifiers != KeyModifiers.None)
            return false;
        T item = list[index].Item;
        bool expanded = Reactive.Untracked(() => list.IsExpanded(item));
        int to;
        if ((e.Key.Named == NamedKey.ArrowLeft) != list.IsRightToLeft)
        {
            if (expanded)
            {
                list.SetExpanded(item, false);
                return true;
            }

            to = list.ParentIndexOf(index);
        }
        else
        {
            if (!expanded)
            {
                if (!Reactive.Untracked(() => list.CanExpand(item)))
                    return false;
                list.SetExpanded(item, true);
                return true;
            }

            to = index + 1 < list.Count && list[index + 1].Depth > list[index].Depth ? index + 1 : -1;
        }

        if (to < 0 || !IsEnabled(to))
            return false;
        Navigator!.MoveTo(to, shift: false, control: false);
        return true;
    }

    /// <summary><c>*</c>: expands every sibling of an item that can be expanded.</summary>
    private void ExpandSiblings(int index)
    {
        int depth = list[index].Depth;
        var siblings = new List<T>();
        for (int i = list.ParentIndexOf(index) + 1; i < list.Count && list[i].Depth >= depth; i++)
        {
            if (list[i].Depth == depth && !list[i].IsPlaceholder)
                siblings.Add(list[i].Item);
        }

        foreach (T sibling in siblings)
        {
            if (Reactive.Untracked(() => list.CanExpand(sibling)))
                list.SetExpanded(sibling, true);
        }
    }

    internal override void DescribeOwner(SemanticsBuilder semantics, SelectionMode mode) => semantics.Role(SemanticRole.Tree);

    internal override void DescribeItem(int index, SemanticsBuilder semantics, SelectionMode mode)
    {
        HierarchyEntry<T> row = list[index];
        semantics.Role(SemanticRole.TreeItem).Level(row.Depth + 1).Busy(list.IsLoading(row.Item));
        if (list.CanExpand(row.Item))
        {
            bool expanded = list.IsExpanded(row.Item);
            semantics.Expanded(expanded).Actions(expanded ? SemanticActions.Collapse : SemanticActions.Expand);
        }
    }

    internal override bool PerformItem(int index, SemanticAction action)
    {
        if (action is not (SemanticAction.Expand or SemanticAction.Collapse))
            return false;
        list.SetExpanded(list[index].Item, action == SemanticAction.Expand);
        return true;
    }
}

/// <summary>
/// The items of a <c>For</c>, wherever their container puts them: the arrows go to the nearest item that way, so a column, a
/// row and rows that wrap all work as they look.
/// </summary>
internal sealed class ForItemSource<T, TKey>(Node container, ForNode<T, TKey> items) : TemplateItemSource<T, TKey>
    where TKey : notnull
{
    public override int Count => items.Count;

    public override TKey KeyAt(int index) => items.KeyAt(index);

    public override int IndexOf(TKey key) => items.IndexOf(key);

    protected override T ItemAt(int index) => items.ItemAt(index);

    public override Node? NodeOf(int index) => items.NodeAt(index);

    public override bool IsEnabled(int index) => items.NodeAt(index) is { IsVisible: true, IsEnabled: true };

    private Rect BoundsOf(int index) => items.NodeAt(index).SettledBoundsIn(container);

    public override int Move(int index, ItemMove move)
    {
        switch (move)
        {
            case ItemMove.First:
                return NextEnabled(0, 1);
            case ItemMove.Last:
                return NextEnabled(Count - 1, -1);
            case ItemMove.PageUp:
            case ItemMove.PageDown:
                return Page(index, move == ItemMove.PageDown);
        }

        bool vertical = move is ItemMove.Up or ItemMove.Down;
        float sign = move is ItemMove.Down or ItemMove.Right ? 1 : -1;
        Rect from = BoundsOf(index);
        int best = -1;
        float bestAlong = 0, bestAcross = 0;
        bool spread = false; // Whether the items lie along this axis at all.
        for (int i = 0; i < Count; i++)
        {
            if (i == index || !IsEnabled(i))
                continue;
            Rect to = BoundsOf(i);
            float along = sign * (Middle(to, vertical) - Middle(from, vertical));
            float half = Extent(from, vertical) / 2;
            spread |= MathF.Abs(along) > half;
            if (along <= half)
                continue;
            float across = MathF.Abs(Middle(to, !vertical) - Middle(from, !vertical));
            // The nearest line of items first, then the item of it nearest across.
            float line = Extent(to, vertical) / 2;
            if (best < 0 || along < bestAlong - line || (along <= bestAlong + line && across < bestAcross))
            {
                best = i;
                bestAlong = along;
                bestAcross = across;
            }
        }

        return best >= 0 ? best : spread ? index : -1;
    }

    /// <summary>The furthest item within a viewport of the scroller around, along the axis the items lie on.</summary>
    private int Page(int index, bool on)
    {
        Size page = container.Size;
        for (Node? node = container; node is not null; node = node.Parent)
        {
            if (node is Scroller scroller)
            {
                page = scroller.ViewportSizeUntracked;
                break;
            }
        }

        Rect first = BoundsOf(0), last = BoundsOf(Count - 1), from = BoundsOf(index);
        bool vertical = MathF.Abs(last.Y - first.Y) >= first.Height / 2;
        float extent = vertical ? page.Height : page.Width;
        int best = index;
        for (int i = index + (on ? 1 : -1); i >= 0 && i < Count; i += on ? 1 : -1)
        {
            if (MathF.Abs(Middle(BoundsOf(i), vertical) - Middle(from, vertical)) > extent - Extent(from, vertical))
                break;
            if (IsEnabled(i))
                best = i;
        }

        return best;
    }

    private static float Middle(in Rect rect, bool vertical) => vertical ? rect.Y + (rect.Height / 2) : rect.X + (rect.Width / 2);

    private static float Extent(in Rect rect, bool vertical) => vertical ? rect.Height : rect.Width;
}
