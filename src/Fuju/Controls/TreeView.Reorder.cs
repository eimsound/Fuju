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
internal sealed class TreeDragPayload(TreeViewNode owner)
{
    public static readonly DataFormat Format = DataFormat.Custom("dev.fuju.tree-reorder");

    public TreeViewNode Owner { get; } = owner;

    public object Key { get; set; } = null!;

    public object Item { get; set; } = null!;
}

/// <summary>Drop insertion line / target outline painted above a tree's list.</summary>
internal sealed class TreeDropIndicator : Node
{
    private bool _hasTarget;
    private Rect _rowBounds;
    private int _depth;
    private TreeViewDropPosition _position;

    public TreeDropIndicator()
    {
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
        Color color = theme.Get(IsEffectivelyEnabled ? TreeViewStyles.DropIndicator : TreeViewStyles.SelectionIndicatorDisabled);
        Size size = Size;

        if (_position == TreeViewDropPosition.Into)
        {
            float insetWidth = MathF.Max(0, _rowBounds.Width - 8);
            float insetHeight = MathF.Max(0, _rowBounds.Height - 4);
            if (insetWidth <= 0 || insetHeight <= 0)
                return;
            // Match TreeBackplate's (4, 2) margin and 4 px corner radius.
            var outline = new Rect(_rowBounds.X + 4, _rowBounds.Y + 2, insetWidth, insetHeight);
            context.FillQuad(outline, default, color, new Edges(2, 2, 2, 2), new CornerRadii(4));
            return;
        }

        float boundaryY = _position == TreeViewDropPosition.Before ? _rowBounds.Y : _rowBounds.Y + _rowBounds.Height;
        float lineY = Math.Clamp(boundaryY - 1, 0, MathF.Max(0, size.Height - 2));
        float startInset = 4 + (_depth * TreeViewNode.Indentation);
        const float endInset = 4;
        float lineWidth = MathF.Max(0, _rowBounds.Width - startInset - endInset);
        if (lineWidth <= 0)
            return;

        bool rtl = IsRightToLeft;
        float lineX = rtl ? _rowBounds.X + endInset : _rowBounds.X + startInset;
        context.FillQuad(new Rect(lineX, lineY, lineWidth, 2), color, default, default, default);

        float capSize = MathF.Min(6, lineWidth);
        if (capSize > 0)
        {
            float capX = rtl ? lineX + lineWidth - capSize : lineX;
            float capY = Math.Clamp(boundaryY - (capSize / 2), 0, MathF.Max(0, size.Height - capSize));
            context.FillQuad(new Rect(capX, capY, capSize, capSize), color, default, default, new CornerRadii(capSize / 2));
        }
    }
}

/// <summary>Handles drag initiation, target hit-testing, indicator updates and drop commits for one tree.</summary>
internal sealed class TreeReorderController<T, TKey>
    where TKey : notnull
{
    private readonly TreeViewNode<T, TKey> _tree;
    private readonly HierarchyListNode<T, TKey> _list;
    private readonly Func<T, TKey> _key;
    private readonly TreeDropIndicator _indicator;
    private readonly TreeDragPayload _payload;
    private readonly TreeViewReorderEventArgs<T> _hoverArgs = new();
    private readonly Action<TreeRowNode, T> _attachRowDelegate;
    private readonly Action<DragResult> _dragEndedDelegate;

    private Action<TreeViewReorderEventArgs<T>> _reorder;
    private Func<T, bool>? _canDrag;
    private Func<TreeViewReorderEventArgs<T>, bool>? _canDrop;
    private bool _hoverActive;
    private Point _lastLocalPoint;

    public TreeReorderController(
        TreeViewNode<T, TKey> tree,
        Action<TreeViewReorderEventArgs<T>> reorder,
        Func<T, bool>? canDrag,
        Func<TreeViewReorderEventArgs<T>, bool>? canDrop)
    {
        _tree = tree;
        _list = tree.Rows;
        _key = tree.KeySelector;
        _reorder = reorder;
        _canDrag = canDrag;
        _canDrop = canDrop;
        _indicator = new TreeDropIndicator();
        _payload = new TreeDragPayload(tree);
        _attachRowDelegate = AttachRow;
        _dragEndedDelegate = OnDragEnded;

        tree.SetDropIndicator(_indicator);
        _list
            .DropTarget(DragEffects.Move, TreeDragPayload.Format)
            .OnDragEnter(OnDragEnter)
            .OnDragOver(OnDragOver)
            .OnDragLeave(OnDragLeave)
            .OnDrop(OnDrop);
        _list.SetAfterMeasure(OnListMeasured);
        tree.SetReorderHook(_attachRowDelegate);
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

    private void AttachRow(TreeRowNode row, T item)
    {
        // Selection lives on Interaction.Click, so attaching DragSource to Interaction.Tracker leaves click selection intact.
        row.DragSource(() => StartDrag(item), _dragEndedDelegate);
    }

    private DragContent? StartDrag(T item)
    {
        if (!_tree.IsEffectivelyEnabled || (_canDrag is not null && !_canDrag(item)))
            return null;

        TKey key = _key(item);
        if (_list.IndexOf(key) < 0)
            return null;

        _payload.Key = key;
        _payload.Item = item!;
        var content = new DragContent { AllowedEffects = DragEffects.Move };
        content.Add(TreeDragPayload.Format, () => _payload);
        return content;
    }

    private void OnDragEnded(DragResult _)
    {
        _hoverActive = false;
        _indicator.Clear();
    }

    private void OnListMeasured()
    {
        if (!_hoverActive)
            return;
        if (DragSession.InProgressOn(_list.Host))
        {
            UpdateHoverTarget(_lastLocalPoint, _payload);
        }
        else
        {
            _hoverActive = false;
            _indicator.Clear();
        }
    }

    private bool IsOwnPayload(DropEventArgs e, out TreeDragPayload payload)
    {
        if (e.Data.GetLocal(TreeDragPayload.Format) is TreeDragPayload p && p.Owner == _tree)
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
        UpdateHoverTarget(e.LocalPosition, payload);
    }

    private void OnDragOver(DropEventArgs e)
    {
        if (!IsOwnPayload(e, out TreeDragPayload payload) || (e.AllowedEffects & DragEffects.Move) == 0)
        {
            _hoverActive = false;
            _indicator.Clear();
            e.Effect = DragEffects.None;
            return;
        }

        _hoverActive = true;
        _lastLocalPoint = e.LocalPosition;
        e.Effect = UpdateHoverTarget(e.LocalPosition, payload) ? DragEffects.Move : DragEffects.None;
    }

    private void OnDragLeave()
    {
        _hoverActive = false;
        _indicator.Clear();
    }

    private void OnDrop(DropEventArgs e)
    {
        _hoverActive = false;
        _indicator.Clear();
        if (!IsOwnPayload(e, out TreeDragPayload payload) || (e.AllowedEffects & DragEffects.Move) == 0)
            return;

        if (!TryComputeDrop(e.LocalPosition, payload, _hoverArgs, out _, out _, out _))
            return;

        var dropArgs = new TreeViewReorderEventArgs<T>();
        dropArgs.CopyFrom(_hoverArgs);
        _reorder(dropArgs);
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
                (_canDrop is null || _canDrop(args));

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

        return _canDrop is null || _canDrop(args);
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
