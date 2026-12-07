using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>Where a dragged list item is positioned relative to the hovered target row.</summary>
public enum ListViewDropPosition : byte
{
    /// <summary>Insert before the target item.</summary>
    Before = 0,

    /// <summary>Insert after the target item.</summary>
    After = 1,
}

/// <summary>Information about a proposed or completed list drag-reorder operation.</summary>
/// <typeparam name="T">The item type.</typeparam>
public sealed class ListViewReorderEventArgs<T>
{
    internal ListViewReorderEventArgs()
    {
    }

    /// <summary>The item being moved.</summary>
    public T Item { get; private set; } = default!;

    /// <summary>The zero-based index of <see cref="Item"/> before removing it.</summary>
    public int SourceIndex { get; private set; }

    /// <summary>The item anchoring the drop location.</summary>
    public T Target { get; private set; } = default!;

    /// <summary>Whether <see cref="Item"/> is dropped before or after <see cref="Target"/>.</summary>
    public ListViewDropPosition Position { get; private set; }

    /// <summary>
    /// The zero-based insertion index in the list after removing <see cref="Item"/> from <see cref="SourceIndex"/>.
    /// </summary>
    public int TargetIndex { get; private set; }

    internal void Set(T item, int sourceIndex, T target, ListViewDropPosition position, int targetIndex)
    {
        Item = item;
        SourceIndex = sourceIndex;
        Target = target;
        Position = position;
        TargetIndex = targetIndex;
    }

    internal void CopyFrom(ListViewReorderEventArgs<T> other)
    {
        Item = other.Item;
        SourceIndex = other.SourceIndex;
        Target = other.Target;
        Position = other.Position;
        TargetIndex = other.TargetIndex;
    }
}

internal sealed class ListDragPayload(ListViewNode owner)
{
    public static readonly DataFormat Format = DataFormat.Custom("dev.fuju.list-reorder");

    public ListViewNode Owner { get; } = owner;

    public object Key { get; set; } = null!;

    public object Item { get; set; } = null!;
}

internal sealed class ListDropIndicator : Node
{
    private readonly ListViewNode _list;
    private bool _hasTarget;
    private Rect _rowBounds;
    private ListViewDropPosition _position;

    public ListDropIndicator(ListViewNode list)
    {
        _list = list;
        ClipsContent = true;
    }

    public void SetTarget(in Rect rowBounds, ListViewDropPosition position)
    {
        if (_hasTarget && _rowBounds == rowBounds && _position == position)
            return;
        _hasTarget = true;
        _rowBounds = rowBounds;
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

    protected internal override bool HitsContent(float x, float y) => false;

    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => constraints.Min;

    protected override void PaintContent(PaintContext context)
    {
        if (!_hasTarget)
            return;

        Theme theme = Host!.PaintEnvironment.Theme;
        Color color = theme.Get(IsEffectivelyEnabled ? ListViewStyles.DropIndicator : ListViewStyles.SelectionIndicatorDisabled);
        Size size = Size;
        bool rtl = IsRightToLeft;

        if (_list.Orientation == Orientation.Vertical)
        {
            float boundaryY = _position == ListViewDropPosition.Before ? _rowBounds.Y : _rowBounds.Y + _rowBounds.Height;
            float lineY = Math.Clamp(boundaryY - 1, 0, MathF.Max(0, size.Height - 2));
            const float inset = 4;
            float lineWidth = MathF.Max(0, _rowBounds.Width - (inset * 2));
            if (lineWidth <= 0)
                return;

            float lineX = _rowBounds.X + inset;
            context.FillQuad(new Rect(lineX, lineY, lineWidth, 2), color, default, default, default);

            float capSize = MathF.Min(6, lineWidth);
            float capX = rtl ? lineX + lineWidth - capSize : lineX;
            float capY = Math.Clamp(boundaryY - (capSize / 2), 0, MathF.Max(0, size.Height - capSize));
            context.FillQuad(new Rect(capX, capY, capSize, capSize), color, default, default, new CornerRadii(capSize / 2));
            return;
        }

        bool beforeRight = rtl;
        float boundaryX = (_position == ListViewDropPosition.Before) == !beforeRight
            ? _rowBounds.X
            : _rowBounds.X + _rowBounds.Width;
        float lineXPos = Math.Clamp(boundaryX - 1, 0, MathF.Max(0, size.Width - 2));
        const float vInset = 4;
        float lineHeight = MathF.Max(0, _rowBounds.Height - (vInset * 2));
        if (lineHeight <= 0)
            return;

        float lineYPos = _rowBounds.Y + vInset;
        context.FillQuad(new Rect(lineXPos, lineYPos, 2, lineHeight), color, default, default, default);

        float vCapSize = MathF.Min(6, lineHeight);
        float vCapX = Math.Clamp(boundaryX - (vCapSize / 2), 0, MathF.Max(0, size.Width - vCapSize));
        context.FillQuad(new Rect(vCapX, lineYPos, vCapSize, vCapSize), color, default, default, new CornerRadii(vCapSize / 2));
    }
}

internal sealed class ListReorderController<T, TKey>
    where TKey : notnull
{
    private const float EdgeScrollZone = 24;
    private const float EdgeScrollStep = 12;

    private readonly ListViewNode<T, TKey> _listView;
    private readonly ListNode<T, TKey> _list;
    private readonly Func<T, TKey> _key;
    private readonly ListDropIndicator _indicator;
    private readonly ListDragPayload _payload;
    private readonly ListViewReorderEventArgs<T> _hoverArgs = new();
    private readonly Action<ListRowNode, T> _attachRowDelegate;
    private readonly Action<DragResult> _dragEndedDelegate;

    private Action<ListViewReorderEventArgs<T>> _reorder;
    private Func<T, bool>? _canDrag;
    private Func<ListViewReorderEventArgs<T>, bool>? _canDrop;
    private bool _hoverActive;
    private Point _lastLocalPoint;

    public ListReorderController(
        ListViewNode<T, TKey> listView,
        Action<ListViewReorderEventArgs<T>> reorder,
        Func<T, bool>? canDrag,
        Func<ListViewReorderEventArgs<T>, bool>? canDrop)
    {
        _listView = listView;
        _list = listView.Items;
        _key = listView.KeySelector;
        _reorder = reorder;
        _canDrag = canDrag;
        _canDrop = canDrop;
        _indicator = new ListDropIndicator(listView);
        _payload = new ListDragPayload(listView);
        _attachRowDelegate = AttachRow;
        _dragEndedDelegate = OnDragEnded;

        listView.SetDropIndicator(_indicator);
        _list
            .DropTarget(DragEffects.Move, ListDragPayload.Format)
            .OnDragEnter(OnDragEnter)
            .OnDragOver(OnDragOver)
            .OnDragLeave(OnDragLeave)
            .OnDrop(OnDrop);
        _list.SetAfterMeasure(OnListMeasured);
        listView.SetReorderHook(_attachRowDelegate);
    }

    public void UpdateHandlers(
        Action<ListViewReorderEventArgs<T>> reorder,
        Func<T, bool>? canDrag,
        Func<ListViewReorderEventArgs<T>, bool>? canDrop)
    {
        _reorder = reorder;
        _canDrag = canDrag;
        _canDrop = canDrop;
    }

    private void AttachRow(ListRowNode row, T item) => row.DragSource(() => StartDrag(item), _dragEndedDelegate);

    private DragContent? StartDrag(T item)
    {
        if (!_listView.IsEffectivelyEnabled || (_canDrag is not null && !_canDrag(item)))
            return null;

        TKey key = _key(item);
        if (_list.IndexOf(key) < 0)
            return null;

        _payload.Key = key;
        _payload.Item = item!;
        var content = new DragContent { AllowedEffects = DragEffects.Move };
        content.Add(ListDragPayload.Format, () => _payload);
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

    private bool IsOwnPayload(DropEventArgs e, out ListDragPayload payload)
    {
        if (e.Data.GetLocal(ListDragPayload.Format) is ListDragPayload p && p.Owner == _listView)
        {
            payload = p;
            return true;
        }

        payload = null!;
        return false;
    }

    private void OnDragEnter(DropEventArgs e)
    {
        if (!IsOwnPayload(e, out ListDragPayload payload) || (e.AllowedEffects & DragEffects.Move) == 0)
        {
            e.Effect = DragEffects.None;
            return;
        }

        e.Effect = DragEffects.Move;
        _hoverActive = true;
        _lastLocalPoint = e.LocalPosition;
        UpdateHoverTarget(e.LocalPosition, payload);
    }

    private void OnDragOver(DropEventArgs e)
    {
        if (!IsOwnPayload(e, out ListDragPayload payload) || (e.AllowedEffects & DragEffects.Move) == 0)
        {
            _hoverActive = false;
            _indicator.Clear();
            e.Effect = DragEffects.None;
            return;
        }

        AutoScrollNearEdge(e.LocalPosition);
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
        if (!IsOwnPayload(e, out ListDragPayload payload) || (e.AllowedEffects & DragEffects.Move) == 0)
            return;

        if (!TryComputeDrop(e.LocalPosition, payload, _hoverArgs, out _, out _))
            return;

        var dropArgs = new ListViewReorderEventArgs<T>();
        dropArgs.CopyFrom(_hoverArgs);
        _reorder(dropArgs);
    }

    private void AutoScrollNearEdge(Point localPos)
    {
        Size viewport = _list.ViewportSizeUntracked;
        if (_listView.Orientation == Orientation.Vertical)
        {
            if (viewport.Height <= EdgeScrollZone * 2)
                return;
            if (localPos.Y < EdgeScrollZone)
                _list.ScrollBy(0, -EdgeScrollStep);
            else if (localPos.Y > viewport.Height - EdgeScrollZone)
                _list.ScrollBy(0, EdgeScrollStep);
            return;
        }

        if (viewport.Width <= EdgeScrollZone * 2)
            return;
        if (localPos.X < EdgeScrollZone)
            _list.ScrollBy(-EdgeScrollStep, 0);
        else if (localPos.X > viewport.Width - EdgeScrollZone)
            _list.ScrollBy(EdgeScrollStep, 0);
    }

    private bool UpdateHoverTarget(Point localPosition, ListDragPayload payload)
    {
        if (TryComputeDrop(localPosition, payload, _hoverArgs, out Rect bounds, out ListViewDropPosition visualPos))
        {
            _indicator.SetTarget(bounds, visualPos);
            return true;
        }

        _indicator.Clear();
        return false;
    }

    private bool TryComputeDrop(
        Point localPos,
        ListDragPayload payload,
        ListViewReorderEventArgs<T> args,
        out Rect targetBounds,
        out ListViewDropPosition visualPosition)
    {
        targetBounds = default;
        visualPosition = default;

        if (_list.Count == 0 || payload.Key is not TKey dragKey)
            return false;

        int dragIndex = _list.IndexOf(dragKey);
        if (dragIndex < 0)
            return false;

        T dragItem = _list[dragIndex];
        int matCount = _list.MaterializedCount;
        if (matCount == 0)
            return false;

        bool vertical = _listView.Orientation == Orientation.Vertical;
        bool rtl = !vertical && _listView.IsRightToLeft;

        int firstSourceIdx = -1;
        Node? firstNode = null;
        int lastSourceIdx = -1;
        Node? lastNode = null;
        int hitSourceIdx = -1;
        Node? hitNode = null;

        float coord = vertical ? localPos.Y : localPos.X;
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

            float start = vertical ? node.Position.Y : node.Position.X;
            float end = start + (vertical ? node.Size.Height : node.Size.Width);
            if (coord >= start && coord < end)
            {
                hitSourceIdx = sourceIdx;
                hitNode = node;
                break;
            }
        }

        if (firstNode is null || lastNode is null)
            return false;

        int anchorIdx;
        ListViewDropPosition rawPos;

        if (hitNode is not null)
        {
            if (hitSourceIdx == dragIndex)
                return false;

            float span = vertical ? hitNode.Size.Height : hitNode.Size.Width;
            float origin = vertical ? hitNode.Position.Y : hitNode.Position.X;
            float rel = span > 0 ? (coord - origin) / span : 0.5f;
            rawPos = rtl ? (rel > 0.5f ? ListViewDropPosition.Before : ListViewDropPosition.After)
                         : (rel < 0.5f ? ListViewDropPosition.Before : ListViewDropPosition.After);
            anchorIdx = hitSourceIdx;
            targetBounds = new Rect(hitNode.Position, hitNode.Size);
        }
        else if (vertical ? coord < firstNode.Position.Y : (rtl ? coord > firstNode.Position.X + firstNode.Size.Width : coord < firstNode.Position.X))
        {
            anchorIdx = firstSourceIdx >= 0 ? firstSourceIdx : 0;
            if (anchorIdx == dragIndex)
                return false;
            rawPos = ListViewDropPosition.Before;
            targetBounds = new Rect(firstNode.Position, firstNode.Size);
        }
        else
        {
            anchorIdx = lastSourceIdx;
            if (anchorIdx == dragIndex)
                return false;
            rawPos = ListViewDropPosition.After;
            targetBounds = new Rect(lastNode.Position, lastNode.Size);
        }

        int rawTargetIndex = rawPos == ListViewDropPosition.After ? anchorIdx + 1 : anchorIdx;
        if (rawTargetIndex == dragIndex || rawTargetIndex == dragIndex + 1)
            return false;

        int adjustedTargetIndex = rawTargetIndex > dragIndex ? rawTargetIndex - 1 : rawTargetIndex;
        visualPosition = rawPos;
        args.Set(dragItem, dragIndex, _list[anchorIdx], rawPos, adjustedTargetIndex);
        return _canDrop is null || _canDrop(args);
    }
}
