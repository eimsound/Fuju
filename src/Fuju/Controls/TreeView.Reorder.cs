using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>Where a dragged tree item is positioned relative to the hovered target row.</summary>
public enum TreeViewDropPosition : byte
{
    /// <summary>Insert before the target item as its sibling.</summary>
    Before = 0,

    /// <summary>Insert after the target item as its sibling.</summary>
    After = 1,

    /// <summary>Move into the target item as its child.</summary>
    Into = 2,
}

/// <summary>Information about a proposed or completed tree drag-reorder operation.</summary>
/// <typeparam name="T">The item type.</typeparam>
public sealed class TreeViewReorderEventArgs<T>
{
    internal TreeViewReorderEventArgs()
    {
    }

    /// <summary>The item being moved.</summary>
    public T Item { get; private set; } = default!;

    /// <summary>Whether <see cref="Item"/> currently has a parent item rather than being a root.</summary>
    public bool HasSourceParent { get; private set; }

    /// <summary>The current parent of <see cref="Item"/>, or <see langword="default"/> when it is a root.</summary>
    public T? SourceParent { get; private set; }

    /// <summary>The zero-based index of <see cref="Item"/> among its current parent's children (or roots).</summary>
    public int SourceIndex { get; private set; }

    /// <summary>The item anchoring the drop location.</summary>
    public T Target { get; private set; } = default!;

    /// <summary>Where <see cref="Item"/> is dropped relative to <see cref="Target"/>.</summary>
    public TreeViewDropPosition Position { get; private set; }

    /// <summary>Whether the destination is inside a parent item rather than at the root level.</summary>
    public bool HasTargetParent { get; private set; }

    /// <summary>The destination parent item, or <see langword="default"/> when dropping at the root level.</summary>
    public T? TargetParent { get; private set; }

    /// <summary>
    /// The zero-based insertion index among <see cref="TargetParent"/>'s children (or roots) after removing
    /// <see cref="Item"/> from its source position. When <see cref="Position"/> is <see cref="TreeViewDropPosition.Into"/>,
    /// this is the number of currently expanded direct children of <see cref="TargetParent"/> (or <c>0</c> if collapsed or empty).
    /// </summary>
    public int TargetIndex { get; private set; }

    /// <summary>
    /// Every item the drag moves, in the tree's order: the selected ones when <see cref="Item"/> is one of several, else
    /// <see cref="Item"/> alone. Items under another of them, which move with it, are left out, as are those that cannot be
    /// dragged and those the destination is in.
    /// </summary>
    public IReadOnlyList<T> Items { get; private set; } = [];

    /// <summary>
    /// The zero-based insertion index among <see cref="TargetParent"/>'s children (or roots) after removing every one of
    /// <see cref="Items"/> from where it is.
    /// </summary>
    public int ItemsTargetIndex { get; private set; }

    internal void SetItems(IReadOnlyList<T> items, int targetIndex)
    {
        Items = items;
        ItemsTargetIndex = targetIndex;
    }

    internal void Set(
        T item,
        bool hasSourceParent,
        T? sourceParent,
        int sourceIndex,
        T target,
        TreeViewDropPosition position,
        bool hasTargetParent,
        T? targetParent,
        int targetIndex)
    {
        Item = item;
        HasSourceParent = hasSourceParent;
        SourceParent = sourceParent;
        SourceIndex = sourceIndex;
        Target = target;
        Position = position;
        HasTargetParent = hasTargetParent;
        TargetParent = targetParent;
        TargetIndex = targetIndex;
    }

    internal void CopyFrom(TreeViewReorderEventArgs<T> other)
    {
        Item = other.Item;
        HasSourceParent = other.HasSourceParent;
        SourceParent = other.SourceParent;
        SourceIndex = other.SourceIndex;
        Target = other.Target;
        Position = other.Position;
        HasTargetParent = other.HasTargetParent;
        TargetParent = other.TargetParent;
        TargetIndex = other.TargetIndex;
    }
}

/// <summary>Local-only drag payload identifying the source tree and dragged item.</summary>
internal sealed class TreeDragPayload(object owner)
{
    public static readonly DataFormat Format = DataFormat.Custom("dev.fuju.tree-reorder");

    public object Owner { get; } = owner;

    public object Key { get; set; } = null!;
}

/// <summary>Drop insertion line / target outline painted above a tree's list.</summary>
internal sealed class TreeDropIndicator : Node
{
    private bool _hasTarget;
    private Rect _rowBounds;
    private int _depth;
    private TreeViewDropPosition _position;
    private readonly Func<ListPresenter> _presenter;

    public TreeDropIndicator(Func<ListPresenter> presenter)
    {
        _presenter = presenter;
        ClipsContent = true;
    }

    public void SetTarget(in Rect rowBounds, int depth, TreeViewDropPosition position)
    {
        if (_hasTarget && _rowBounds == rowBounds && _depth == depth && _position == position)
            return;
        _hasTarget = true;
        _rowBounds = rowBounds;
        _depth = depth;
        _position = position;
        InvalidateOwnPaint();
    }

    public void Clear()
    {
        if (!_hasTarget)
            return;
        _hasTarget = false;
        InvalidateOwnPaint();
    }

    /// <inheritdoc/>
    protected internal override bool HitsContent(float x, float y) => false;

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => constraints.Min;

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        if (!_hasTarget)
            return;

        Theme theme = Host!.PaintEnvironment.Theme;
        ListPresenter presenter = _presenter();
        var row = new Rect(_rowBounds.X - Position.X, _rowBounds.Y - Position.Y, _rowBounds.Width, _rowBounds.Height);
        if (_position == TreeViewDropPosition.Into)
        {
            Edges margin = presenter.ItemMargin(Orientation.Vertical);
            var inner = new Rect(row.X + margin.Left, row.Y + margin.Top, row.Width - margin.Left - margin.Right, row.Height - margin.Top - margin.Bottom);
            if (inner.Width > 0 && inner.Height > 0)
                presenter.PaintDropTarget(context, theme, inner);
            return;
        }

        float boundary = _position == TreeViewDropPosition.Before ? row.Y : row.Bottom;
        float start = 4 + (_depth * TreeViewNode.Indentation);
        const float end = 4;
        float width = row.Width - start - end;
        if (width <= 0)
            return;
        bool rtl = IsRightToLeft;
        var line = new Rect(row.X + (rtl ? end : start), Math.Clamp(boundary - 1, 0, MathF.Max(0, Size.Height - 2)), width, 2);
        presenter.PaintInsertionLine(context, theme, line, Orientation.Vertical, rtl);
    }
}

/// <summary>Handles drag initiation, target hit-testing, indicator updates and drop commits for one tree.</summary>
internal sealed class TreeReorderController<T, TKey> : IAnimator
    where TKey : notnull
{
    // Source: TreeViewItem.cpp:15, c_dragOverInterval: a collapsed item expands when something is held over it for 1 s.
    private const long ExpandDelay = TimeSpan.TicksPerSecond;

    private readonly Node _control;
    private readonly HierarchyListNode<T, TKey> _list;
    private readonly TreeDropIndicator _indicator;
    private readonly DragScroller _scroller;
    private readonly TreeDragPayload _payload;
    private readonly TreeViewReorderEventArgs<T> _hoverArgs = new();

    private Action<TreeViewReorderEventArgs<T>> _reorder = null!;
    private Func<T, bool>? _canDrag;
    private Func<TreeViewReorderEventArgs<T>, bool>? _canDrop;
    private bool _hoverActive;
    private Point _lastLocalPoint;
    private TKey _restingOn = default!; // The collapsed item the pointer is over, which expands if it stays.
    private bool _isResting;
    private WindowHost? _restingHost;

    /// <param name="control">The control the list is in, or the list itself.</param>
    /// <param name="list">The hierarchy.</param>
    /// <param name="presenter">Draws the insertion line and the outline.</param>
    public TreeReorderController(Node control, HierarchyListNode<T, TKey> list, Func<ListPresenter> presenter)
    {
        _control = control;
        _list = list;
        _indicator = new TreeDropIndicator(presenter);
        _scroller = new DragScroller(list);
        _payload = new TreeDragPayload(this);

        _list.SetOverlay(_indicator);
        _list
            .DropTarget(DragEffects.Move, TreeDragPayload.Format)
            .OnDragEnter(OnDragEnter)
            .OnDragOver(OnDragOver)
            .OnDragLeave(StopHover)
            .OnDrop(OnDrop);
        _list.SetAfterMeasure(OnListMeasured);
        _list.Drag.Reorder = Payload;
        _list.Drag.ReorderEnded = StopHover;
    }

    public void UpdateHandlers(
        Action<TreeViewReorderEventArgs<T>> reorder,
        Func<T, bool>? canDrag,
        Func<TreeViewReorderEventArgs<T>, bool>? canDrop)
    {
        _reorder = reorder;
        _canDrag = canDrag;
        _canDrop = canDrop;
    }

    private (DataFormat, object)? Payload(T item)
    {
        if (!_control.IsEffectivelyEnabled || (_canDrag is not null && !_canDrag(item)))
            return null;

        TKey key = _list.KeyOf(item);
        if (_list.IndexOf(key) < 0)
            return null;

        _payload.Key = key;
        return (TreeDragPayload.Format, _payload);
    }

    private void StopHover()
    {
        _hoverActive = false;
        _scroller.Stop();
        StopResting();
        _indicator.Clear();
    }

    private void OnListMeasured()
    {
        if (!_hoverActive)
            return;
        if (DragSession.InProgressOn(_list.Host))
        {
            UpdateHoverTarget(_lastLocalPoint, _payload);
            RestOn(_lastLocalPoint); // Another row may have come under the pointer.
        }
        else
        {
            StopHover();
        }
    }

    // ---- Expanding the item something is held over ----

    private void RestOn(Point position)
    {
        int index = -1;
        for (int m = 0; m < _list.MaterializedCount; m++)
        {
            if (_list.TryGetMaterializedAt(m, out int at, out Node node) && position.Y >= node.Position.Y && position.Y < node.Position.Y + node.Size.Height)
            {
                index = at;
                break;
            }
        }

        if (index < 0 || _list[index].IsPlaceholder || (_payload.Key is TKey dragged && EqualityComparer<TKey>.Default.Equals(_list.KeyAt(index), dragged)))
        {
            StopResting();
            return;
        }

        TKey key = _list.KeyAt(index);
        if (_isResting && EqualityComparer<TKey>.Default.Equals(key, _restingOn))
            return;
        StopResting();
        T item = _list[index].Item;
        if (_list.Host is not { } host || Reactive.Untracked(() => _list.IsExpanded(item) || !_list.CanExpand(item)))
            return;
        _restingOn = key;
        _isResting = true;
        _restingHost = host;
        host.Delays.WakeAt(this, host.Delays.Now + ExpandDelay);
    }

    private void StopResting()
    {
        if (!_isResting)
            return;
        _isResting = false;
        _restingHost?.Delays.Cancel(this);
        _restingHost = null;
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        bool rested = _isResting && _hoverActive && DragSession.InProgressOn(_list.Host);
        _isResting = false;
        _restingHost = null;
        if (rested && _list.IndexOf(_restingOn) is >= 0 and int index)
            _list.SetExpanded(_list[index].Item, true);
        return false;
    }

    private bool IsOwnPayload(DropEventArgs e, out TreeDragPayload payload)
    {
        if (e.Data.GetLocal(TreeDragPayload.Format) is TreeDragPayload p && p.Owner == this)
        {
            payload = p;
            return true;
        }

        payload = null!;
        return false;
    }

    private void OnDragEnter(DropEventArgs e)
    {
        if (!IsOwnPayload(e, out TreeDragPayload payload) || (e.AllowedEffects & DragEffects.Move) == 0)
        {
            e.Effect = DragEffects.None;
            return;
        }

        // Accept on enter so moving from the dragged row itself onto another row stays routed to this tree.
        e.Effect = DragEffects.Move;
        _hoverActive = true;
        _lastLocalPoint = e.LocalPosition;
        _scroller.Track(e.LocalPosition);
        RestOn(e.LocalPosition);
        UpdateHoverTarget(e.LocalPosition, payload);
    }

    private void OnDragOver(DropEventArgs e)
    {
        if (!IsOwnPayload(e, out TreeDragPayload payload) || (e.AllowedEffects & DragEffects.Move) == 0)
        {
            StopHover();
            e.Effect = DragEffects.None;
            return;
        }

        _hoverActive = true;
        _lastLocalPoint = e.LocalPosition;
        _scroller.Track(e.LocalPosition);
        RestOn(e.LocalPosition);
        e.Effect = UpdateHoverTarget(e.LocalPosition, payload) ? DragEffects.Move : DragEffects.None;
    }

    private void OnDrop(DropEventArgs e)
    {
        StopHover();
        if (!IsOwnPayload(e, out TreeDragPayload payload) || (e.AllowedEffects & DragEffects.Move) == 0)
            return;

        if (!TryComputeDrop(e.LocalPosition, payload, _hoverArgs, out _, out _, out _))
            return;

        var dropArgs = new TreeViewReorderEventArgs<T>();
        dropArgs.CopyFrom(_hoverArgs);
        SetItems(dropArgs);
        _list.Drag.Reordered = true;
        Commit(dropArgs);
    }

    /// <summary>Has the application move the items, and says where among its siblings the one the user moved went if it did.</summary>
    private void Commit(TreeViewReorderEventArgs<T> args)
    {
        IReadOnlyList<T> items = args.Items;
        var before = new (int Index, int Count, TKey? Parent)[items.Count];
        for (int i = 0; i < before.Length; i++)
            before[i] = PlaceOf(items[i], args);
        Node? node = _list.IndexOf(_list.KeyOf(args.Item)) is >= 0 and int source ? _list.MaterializedNode(source) : null;
        _reorder(args);
        Reactive.Flush();
        bool moved = false;
        for (int i = 0; i < before.Length && !moved; i++)
        {
            (int index, _, TKey? parent) = PlaceOf(items[i], args);
            moved = index != before[i].Index || !EqualityComparer<TKey?>.Default.Equals(parent, before[i].Parent);
        }

        if (!moved || PlaceOf(args.Item, args) is not (>= 0 and int at, var count, _))
            return;
        if (_list.IndexOf(_list.KeyOf(args.Item)) is >= 0 and int row)
            node = _list.MaterializedNode(row) ?? node;
        MoveAnnouncement.Announce(_control, null, node, at, count);
    }

    /// <summary>
    /// Where an item is among its siblings, how many those are, and its parent's key: from its row, or, when it has gone
    /// into an item that is collapsed, from that item's children. The index is -1 if it is in neither.
    /// </summary>
    private (int Index, int Count, TKey? Parent) PlaceOf(T item, TreeViewReorderEventArgs<T> args)
    {
        TKey key = _list.KeyOf(item);
        if (_list.IndexOf(key) is >= 0 and int row)
        {
            int depth = _list[row].Depth, parent = _list.ParentIndexOf(row), count = 0;
            for (int i = parent + 1; i < _list.Count && _list[i].Depth >= depth; i++)
            {
                if (_list[i].Depth == depth && !_list[i].IsPlaceholder)
                    count++;
            }

            return (SiblingIndex(row, depth, parent), count, parent >= 0 ? _list.KeyAt(parent) : default);
        }

        if (!args.HasTargetParent || _list.ChildrenOf(args.TargetParent!) is not { } children)
            return (-1, 0, default);
        int index = children.FindIndex(child => EqualityComparer<TKey>.Default.Equals(_list.KeyOf(child), key));
        return (index, children.Count, _list.KeyOf(args.TargetParent!));
    }

    /// <summary>Moves an item by one place among its siblings, collapsing it first.</summary>
    /// <returns>Whether the application was asked to.</returns>
    public bool Step(int index, bool back)
    {
        // Source: TreeViewItem.cpp, HandleReorder: the item alone, among its siblings, collapsed, whatever the layout direction.
        HierarchyEntry<T> entry = _list[index];
        if (entry.IsPlaceholder || (_canDrag is not null && !_canDrag(entry.Item)))
            return false;
        int sibling = index + (back ? -1 : 1);
        while ((uint)sibling < (uint)_list.Count && _list[sibling].Depth > entry.Depth)
            sibling += back ? -1 : 1;
        if ((uint)sibling >= (uint)_list.Count || _list[sibling].Depth < entry.Depth || _list[sibling].IsPlaceholder)
            return false;

        int parent = _list.ParentIndexOf(index);
        var args = new TreeViewReorderEventArgs<T>();
        if (!TryPopulateCandidate(entry.Item, parent >= 0, parent >= 0 ? _list[parent].Item : default, parent, SiblingIndex(index, entry.Depth, parent), index,
                entry.Depth, sibling, back ? TreeViewDropPosition.Before : TreeViewDropPosition.After, args))
            return false;
        args.SetItems([entry.Item], args.TargetIndex);
        if (_canDrop is not null && !_canDrop(args))
            return false;
        if (Reactive.Untracked(() => _list.IsExpanded(entry.Item)))
            _list.SetExpanded(entry.Item, false);
        Commit(args);
        return true;
    }

    private bool Allows(TreeViewReorderEventArgs<T> args)
    {
        if (_canDrop is null)
            return true;
        SetItems(args);
        return _canDrop(args);
    }

    /// <summary>
    /// Fills in every item the drag moves: the selected ones, if the dragged item is one of them, without those another
    /// takes along (its descendants) and those the target is in.
    /// </summary>
    private void SetItems(TreeViewReorderEventArgs<T> args)
    {
        if (_list.ItemSelection is not { } selection || Reactive.Untracked(() => ItemDrag.Several(selection, _list.KeyOf(args.Item))) is not { } isSelected)
        {
            args.SetItems([args.Item], args.TargetIndex);
            return;
        }

        int parent = args.HasTargetParent ? _list.IndexOf(_list.KeyOf(args.TargetParent!)) : -1;
        int childDepth = parent < 0 ? 0 : _list[parent].Depth + 1;
        bool sameParent = args.HasSourceParent == args.HasTargetParent &&
            (!args.HasSourceParent || EqualityComparer<TKey>.Default.Equals(_list.KeyOf(args.SourceParent!), _list.KeyOf(args.TargetParent!)));
        int insertion = args.TargetIndex; // Among the target's children, before anything is removed.
        if (sameParent && args.Position != TreeViewDropPosition.Into && insertion >= args.SourceIndex)
            insertion++;

        var items = new List<T>();
        int target = insertion;
        for (int i = 0; i < _list.Count;)
        {
            HierarchyEntry<T> entry = _list[i];
            int end = i + 1;
            while (end < _list.Count && _list[end].Depth > entry.Depth)
                end++;
            if (entry.IsPlaceholder || !isSelected(_list.KeyAt(i)) || (parent >= i && parent < end) || (_canDrag is not null && !_canDrag(entry.Item)))
            {
                i++;
                continue;
            }

            items.Add(entry.Item);
            if (entry.Depth == childDepth && _list.ParentIndexOf(i) == parent && SiblingIndex(i, entry.Depth, parent) < insertion)
                target--;
            i = end;
        }

        args.SetItems(items, target);
    }

    private bool UpdateHoverTarget(Point localPosition, TreeDragPayload payload)
    {
        if (TryComputeDrop(localPosition, payload, _hoverArgs, out Rect bounds, out int depth, out TreeViewDropPosition visualPos))
        {
            _indicator.SetTarget(bounds, depth, visualPos);
            return true;
        }

        _indicator.Clear();
        return false;
    }

    private bool TryComputeDrop(
        Point localPos,
        TreeDragPayload payload,
        TreeViewReorderEventArgs<T> args,
        out Rect targetBounds,
        out int targetDepth,
        out TreeViewDropPosition visualPosition)
    {
        targetBounds = default;
        targetDepth = 0;
        visualPosition = default;

        if (_list.Count == 0 || payload.Key is not TKey dragKey)
            return false;

        int dragIndex = _list.IndexOf(dragKey);
        if (dragIndex < 0 || _list[dragIndex].IsPlaceholder)
            return false;

        int dragDepth = _list[dragIndex].Depth;
        T dragItem = _list[dragIndex].Item;
        int srcParentIdx = _list.ParentIndexOf(dragIndex);
        bool hasSrcParent = srcParentIdx >= 0;
        T? srcParent = hasSrcParent ? _list[srcParentIdx].Item : default;
        int srcChildIndex = SiblingIndex(dragIndex, dragDepth, srcParentIdx);

        int matCount = _list.MaterializedCount;
        if (matCount == 0)
            return false;

        int firstSourceIdx = -1;
        Node? firstNode = null;
        int lastSourceIdx = -1;
        Node? lastNode = null;
        int hitSourceIdx = -1;
        Node? hitNode = null;

        float y = localPos.Y;
        for (int m = 0; m < matCount; m++)
        {
            if (!_list.TryGetMaterializedAt(m, out int sourceIdx, out Node node))
                continue;

            if (firstNode is null)
            {
                firstSourceIdx = sourceIdx;
                firstNode = node;
            }

            lastSourceIdx = sourceIdx;
            lastNode = node;

            float top = node.Position.Y;
            float bottom = top + node.Size.Height;
            if (y >= top && y < bottom)
            {
                hitSourceIdx = sourceIdx;
                hitNode = node;
                break;
            }
        }

        if (firstNode is null || lastNode is null)
            return false;

        int anchorIdx;
        TreeViewDropPosition rawPos;
        Node? anchorNode;

        if (hitNode is not null)
        {
            if (_list[hitSourceIdx].IsPlaceholder || IsSelfOrDescendant(hitSourceIdx, dragIndex, dragDepth))
                return false;

            float height = hitNode.Size.Height;
            float relY = height > 0 ? (y - hitNode.Position.Y) / height : 0.5f;

            bool allowInto = !(hasSrcParent && srcParentIdx == hitSourceIdx) &&
                TryPopulateCandidate(dragItem, hasSrcParent, srcParent, srcParentIdx, srcChildIndex, dragIndex, dragDepth,
                    hitSourceIdx, TreeViewDropPosition.Into, args) &&
                Allows(args);

            if (allowInto && relY >= 0.25f && relY <= 0.75f)
            {
                targetBounds = new Rect(hitNode.Position, hitNode.Size);
                targetDepth = _list[hitSourceIdx].Depth;
                visualPosition = TreeViewDropPosition.Into;
                return true;
            }

            rawPos = (allowInto ? relY < 0.25f : relY < 0.5f) ? TreeViewDropPosition.Before : TreeViewDropPosition.After;
            anchorIdx = hitSourceIdx;
            anchorNode = hitNode;

            // Bottom edge of an expanded parent visually sits immediately above its first visible child.
            int anchorDepth = _list[anchorIdx].Depth;
            if (rawPos == TreeViewDropPosition.After &&
                anchorIdx + 1 < _list.Count &&
                _list[anchorIdx + 1].Depth > anchorDepth &&
                !_list[anchorIdx + 1].IsPlaceholder)
            {
                anchorIdx = anchorIdx + 1;
                rawPos = TreeViewDropPosition.Before;
                if (IsSelfOrDescendant(anchorIdx, dragIndex, dragDepth))
                    return false;
                anchorNode = _list.FindMaterializedNode(anchorIdx);
            }

            targetBounds = anchorNode is not null
                ? new Rect(anchorNode.Position, anchorNode.Size)
                : new Rect(hitNode.Position.X, hitNode.Position.Y + hitNode.Size.Height, hitNode.Size.Width, hitNode.Size.Height);
            targetDepth = _list[anchorIdx].Depth;
            visualPosition = rawPos;
        }
        else if (y < firstNode.Position.Y)
        {
            anchorIdx = firstSourceIdx >= 0 ? firstSourceIdx : 0;
            rawPos = TreeViewDropPosition.Before;
            if (_list[anchorIdx].IsPlaceholder || IsSelfOrDescendant(anchorIdx, dragIndex, dragDepth))
                return false;
            targetBounds = new Rect(firstNode.Position, firstNode.Size);
            targetDepth = _list[anchorIdx].Depth;
            visualPosition = rawPos;
        }
        else
        {
            if (lastSourceIdx == _list.Count - 1)
            {
                int lastRootIdx = _list.Count - 1;
                while (lastRootIdx > 0 && _list[lastRootIdx].Depth > 0)
                    lastRootIdx--;
                anchorIdx = lastRootIdx;
                rawPos = TreeViewDropPosition.After;
            }
            else
            {
                anchorIdx = lastSourceIdx;
                rawPos = TreeViewDropPosition.After;
            }

            if (_list[anchorIdx].IsPlaceholder || IsSelfOrDescendant(anchorIdx, dragIndex, dragDepth))
                return false;

            targetBounds = new Rect(lastNode.Position, lastNode.Size);
            targetDepth = _list[anchorIdx].Depth;
            visualPosition = rawPos;
        }

        if (!TryPopulateCandidate(dragItem, hasSrcParent, srcParent, srcParentIdx, srcChildIndex, dragIndex, dragDepth,
                anchorIdx, rawPos, args))
        {
            return false;
        }

        return Allows(args);
    }

    private bool TryPopulateCandidate(
        T dragItem,
        bool hasSrcParent,
        T? srcParent,
        int srcParentIdx,
        int srcChildIndex,
        int dragIndex,
        int dragDepth,
        int targetRowIdx,
        TreeViewDropPosition position,
        TreeViewReorderEventArgs<T> args)
    {
        if (IsSelfOrDescendant(targetRowIdx, dragIndex, dragDepth))
            return false;

        int targetDepth = _list[targetRowIdx].Depth;
        T targetItem = _list[targetRowIdx].Item;

        if (position == TreeViewDropPosition.Into)
        {
            if (hasSrcParent && srcParentIdx == targetRowIdx)
                return false;

            int childCount = CountVisibleDirectChildren(targetRowIdx, targetDepth);
            args.Set(dragItem, hasSrcParent, srcParent, srcChildIndex, targetItem, TreeViewDropPosition.Into,
                hasTargetParent: true, targetParent: targetItem, targetIndex: childCount);
            return true;
        }

        int dstParentIdx = _list.ParentIndexOf(targetRowIdx);
        bool hasDstParent = dstParentIdx >= 0;
        T? dstParent = hasDstParent ? _list[dstParentIdx].Item : default;
        int targetSiblingIdx = SiblingIndex(targetRowIdx, targetDepth, dstParentIdx);
        int rawDstIndex = position == TreeViewDropPosition.After ? targetSiblingIdx + 1 : targetSiblingIdx;

        bool sameParent = hasSrcParent == hasDstParent && (!hasSrcParent || srcParentIdx == dstParentIdx);
        int adjustedDstIndex = rawDstIndex;
        if (sameParent)
        {
            if (rawDstIndex == srcChildIndex || rawDstIndex == srcChildIndex + 1)
                return false;
            if (rawDstIndex > srcChildIndex)
                adjustedDstIndex--;
        }

        args.Set(dragItem, hasSrcParent, srcParent, srcChildIndex, targetItem, position,
            hasTargetParent: hasDstParent, targetParent: dstParent, targetIndex: adjustedDstIndex);
        return true;
    }

    private bool IsSelfOrDescendant(int candidateIdx, int dragIdx, int dragDepth)
    {
        if (candidateIdx == dragIdx)
            return true;
        if (candidateIdx < dragIdx)
            return false;
        for (int i = dragIdx + 1; i <= candidateIdx; i++)
        {
            if (_list[i].Depth <= dragDepth)
                return false;
        }

        return true;
    }

    private int SiblingIndex(int itemIdx, int depth, int parentIdx)
    {
        int index = 0;
        for (int i = parentIdx + 1; i < itemIdx; i++)
        {
            HierarchyEntry<T> entry = _list[i];
            if (entry.Depth == depth && !entry.IsPlaceholder)
                index++;
        }

        return index;
    }

    private int CountVisibleDirectChildren(int parentIdx, int parentDepth)
    {
        int count = 0;
        int childDepth = parentDepth + 1;
        for (int i = parentIdx + 1; i < _list.Count; i++)
        {
            HierarchyEntry<T> entry = _list[i];
            if (entry.Depth <= parentDepth)
                break;
            if (entry.Depth == childDepth && !entry.IsPlaceholder)
                count++;
        }

        return count;
    }
}
