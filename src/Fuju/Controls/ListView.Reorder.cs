using Fuju.Accessibility;
using Fuju.Animation;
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

    /// <summary>
    /// Every item the drag moves, in the list's order: the selected ones when <see cref="Item"/> is one of several, else
    /// <see cref="Item"/> alone. An item that cannot be dragged is left out.
    /// </summary>
    public IReadOnlyList<T> Items { get; private set; } = [];

    /// <summary>The zero-based insertion index in the list after removing every one of <see cref="Items"/>.</summary>
    public int ItemsTargetIndex { get; private set; }

    internal void SetItems(IReadOnlyList<T> items, int targetIndex)
    {
        Items = items;
        ItemsTargetIndex = targetIndex;
    }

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

internal sealed class ListDragPayload(object owner)
{
    public static readonly DataFormat Format = DataFormat.Custom("dev.fuju.list-reorder");

    public object Owner { get; } = owner;

    public object Key { get; set; } = null!;
}

/// <summary>The insertion line painted over a list's rows; the presenter draws it.</summary>
internal sealed class ListDropIndicator : Node
{
    private readonly ListNode _list;
    private readonly Func<ListPresenter> _presenter;
    private bool _hasTarget;
    private Rect _rowBounds;
    private ListViewDropPosition _position;

    public ListDropIndicator(ListNode list, Func<ListPresenter> presenter)
    {
        _list = list;
        _presenter = presenter;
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
        Size size = Size;
        bool rtl = IsRightToLeft;
        var row = new Rect(_rowBounds.X - Position.X, _rowBounds.Y - Position.Y, _rowBounds.Width, _rowBounds.Height);
        bool before = _position == ListViewDropPosition.Before;
        const float inset = 4;
        Rect line;
        if (_list.FlowOrientation == Orientation.Vertical)
        {
            float y = Math.Clamp((before ? row.Y : row.Bottom) - 1, 0, MathF.Max(0, size.Height - 2));
            line = new Rect(row.X + inset, y, row.Width - (2 * inset), 2);
        }
        else
        {
            float x = Math.Clamp((before != rtl ? row.X : row.Right) - 1, 0, MathF.Max(0, size.Width - 2));
            line = new Rect(x, row.Y + inset, 2, row.Height - (2 * inset));
        }

        if (line.Width > 0 && line.Height > 0)
            _presenter().PaintInsertionLine(context, Host!.PaintEnvironment.Theme, line, _list.FlowOrientation, rtl);
    }
}

/// <summary>
/// Scrolls a list, or another scrolling container along one of its axes, while something is dragged near its start or its
/// end, for as long as the pointer stays there.
/// </summary>
/// <remarks>
/// It runs on the window's clock, since a pointer that does not move sends nothing. Speeds are WinUI's
/// (<c>ListViewBase_Partial_Reorder.cpp</c>): from 1500 px/s at the edge to 150 px/s 100 px from it, after 50 ms.
/// </remarks>
internal sealed class DragScroller(Scroller scroller, bool vertical) : ISlottedAnimator
{
    // Source: ListViewBase_Partial_Reorder.cpp:40-48.
    private const float Zone = 100;
    private const float FastestSpeed = 1500;
    private const float SlowestSpeed = 150;
    private const long StartDelay = 50 * TimeSpan.TicksPerMillisecond; // Source: as above.

    private AnimationClock? _clock;
    private Point _pointer;
    private long _last = -1;
    private long _since = -1;

    public DragScroller(ListNode list)
        : this(list, list.FlowOrientation == Orientation.Vertical)
    {
    }

    /// <summary>
    /// Called each frame that scrolls, for an owner that follows what comes under the pointer. Such an owner takes drags from
    /// other applications as well, and stops the scrolling when one leaves; without it, it ends with the application's own drag.
    /// </summary>
    public Action? Scrolled { get; init; }

    int ISlottedAnimator.ClockSlot { get; set; } = -1;

    public bool IsScrolling => ((ISlottedAnimator)this).ClockSlot >= 0;

    /// <summary>The drag is at a point of the window.</summary>
    public void TrackWindow(Point pointer) => Track(scroller.PointFromWindow(pointer));

    /// <summary>The drag is at a point of the container.</summary>
    public void Track(Point pointer)
    {
        _pointer = pointer;
        if (IsScrolling || Speed() == 0 || scroller.Host is not { } host)
            return;
        _last = _since = -1;
        _clock = host.Clock;
        _clock.Add(this);
    }

    public void Stop()
    {
        _clock?.Remove(this);
        _last = _since = -1;
    }

    /// <summary>How fast to scroll, in logical pixels a second along the axis; 0 away from the edges and at an end.</summary>
    private float Speed()
    {
        Size viewport = scroller.ViewportSizeUntracked;
        float extent = vertical ? viewport.Height : viewport.Width;
        float at = vertical ? _pointer.Y : scroller.IsRightToLeft ? viewport.Width - _pointer.X : _pointer.X;
        // Ours: a short container keeps half of itself free of scrolling; WinUI's zones may meet.
        float zone = MathF.Min(Zone, extent / 4);
        if (zone <= 0)
            return 0;
        float near = MathF.Min(at, extent - at);
        if (near >= zone)
            return 0;
        bool forward = at > extent / 2;
        if (!CanScroll(forward))
            return 0;
        float speed = FastestSpeed + ((SlowestSpeed - FastestSpeed) * MathF.Max(0, near) / zone);
        return forward ? speed : -speed;
    }

    private bool CanScroll(bool forward)
    {
        if (scroller is ListNode list && vertical == (list.FlowOrientation == Orientation.Vertical))
            return list.CanScrollAlong(forward); // It knows its ends, not its length.
        Point offset = scroller.CurrentOffsetUntracked;
        Size viewport = scroller.ViewportSizeUntracked;
        Size content = scroller.ContentSizeUntracked;
        return vertical
            ? (forward ? offset.Y < content.Height - viewport.Height - 0.01f : offset.Y > 0.01f)
            : (forward ? offset.X < content.Width - viewport.Width - 0.01f : offset.X > 0.01f);
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        float speed = Speed();
        if (speed == 0 || (Scrolled is null && !DragSession.InProgressOn(scroller.Host)))
        {
            _last = _since = -1;
            return false;
        }

        if (_since < 0)
            _since = now.Ticks;
        float seconds = _last < 0 ? 0 : (now.Ticks - _last) / (float)TimeSpan.TicksPerSecond;
        _last = now.Ticks;
        if (now.Ticks - _since < StartDelay || seconds <= 0)
            return true;
        scroller.ScrollBy(vertical ? 0 : speed * seconds, vertical ? speed * seconds : 0);
        Scrolled?.Invoke();
        return true;
    }
}

internal sealed class ListReorderController<T, TKey>
    where TKey : notnull
{
    private readonly Node _control;
    private readonly ListNode<T, TKey> _list;
    private readonly ListDropIndicator _indicator;
    private readonly DragScroller _scroller;
    private readonly ListDragPayload _payload;
    private readonly ListViewReorderEventArgs<T> _hoverArgs = new();

    private Action<ListViewReorderEventArgs<T>> _reorder = null!;
    private Func<T, bool>? _canDrag;
    private Func<ListViewReorderEventArgs<T>, bool>? _canDrop;
    private bool _hoverActive;
    private Point _lastLocalPoint;

    /// <param name="control">The control the list is in, or the list itself.</param>
    /// <param name="list">The list.</param>
    /// <param name="presenter">Draws the insertion line.</param>
    public ListReorderController(Node control, ListNode<T, TKey> list, Func<ListPresenter> presenter)
    {
        _control = control;
        _list = list;
        _indicator = new ListDropIndicator(list, presenter);
        _scroller = new DragScroller(list);
        _payload = new ListDragPayload(this);

        _list.SetOverlay(_indicator);
        _list
            .DropTarget(DragEffects.Move, ListDragPayload.Format)
            .OnDragEnter(OnDragEnter)
            .OnDragOver(OnDragOver)
            .OnDragLeave(StopHover)
            .OnDrop(OnDrop);
        _list.SetAfterMeasure(OnListMeasured);
        ItemDrag<T> drag = _list.Drag;
        drag.Reorder = Payload;
        drag.ReorderEnded = StopHover;
    }

    /// <summary>Whether the item at an index is a group's header, which stays where it is.</summary>
    private bool Headers(int index) => !_list.HeadersAreItems && _list.IsHeaderIndex(index);

    public void UpdateHandlers(
        Action<ListViewReorderEventArgs<T>> reorder,
        Func<T, bool>? canDrag,
        Func<ListViewReorderEventArgs<T>, bool>? canDrop)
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
        return (ListDragPayload.Format, _payload);
    }

    private void StopHover()
    {
        _hoverActive = false;
        _scroller.Stop();
        _indicator.Clear();
    }

    private void OnListMeasured()
    {
        if (!_hoverActive)
            return;
        if (DragSession.InProgressOn(_list.Host))
            UpdateHoverTarget(_lastLocalPoint, _payload);
        else
            StopHover();
    }

    private bool IsOwnPayload(DropEventArgs e, out ListDragPayload payload)
    {
        if (e.Data.GetLocal(ListDragPayload.Format) is ListDragPayload p && p.Owner == this)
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
        _scroller.Track(e.LocalPosition);
        UpdateHoverTarget(e.LocalPosition, payload);
    }

    private void OnDragOver(DropEventArgs e)
    {
        if (!IsOwnPayload(e, out ListDragPayload payload) || (e.AllowedEffects & DragEffects.Move) == 0)
        {
            StopHover();
            e.Effect = DragEffects.None;
            return;
        }

        _hoverActive = true;
        _lastLocalPoint = e.LocalPosition;
        _scroller.Track(e.LocalPosition);
        e.Effect = UpdateHoverTarget(e.LocalPosition, payload) ? DragEffects.Move : DragEffects.None;
    }

    private void OnDrop(DropEventArgs e)
    {
        StopHover();
        if (!IsOwnPayload(e, out ListDragPayload payload) || (e.AllowedEffects & DragEffects.Move) == 0)
            return;

        if (!TryComputeDrop(e.LocalPosition, payload, _hoverArgs, out _, out _))
            return;

        var dropArgs = new ListViewReorderEventArgs<T>();
        dropArgs.CopyFrom(_hoverArgs);
        SetItems(dropArgs);
        _list.Drag.Reordered = true;
        Commit(dropArgs);
    }

    /// <summary>Has the application move the items, and says where the one the user moved went if it did.</summary>
    private void Commit(ListViewReorderEventArgs<T> args)
    {
        Node? before = _list.MaterializedNode(args.SourceIndex);
        if (!ItemDrag.Reorder(_reorder, args, item => _list.IndexOf(_list.KeyOf(item))) || _list.IndexOf(_list.KeyOf(args.Item)) is not (>= 0 and int at))
            return;
        (int index, int count) = _list.HeadersAreItems ? (at, _list.Count) : (at - _list.HeadersBefore(at), _list.Count - _list.HeadersBefore(_list.Count));
        MoveAnnouncement.Announce(_control, null, _list.MaterializedNode(at) ?? before, index, count);
    }

    /// <summary>Moves an item, and those selected with it, by one place.</summary>
    /// <returns>Whether the application was asked to.</returns>
    public bool Step(int index, bool back)
    {
        var args = new ListViewReorderEventArgs<T>();
        if (!ItemDrag.Step(args, _list.ItemSelection, index, back, _list.Count, _list.KeyAt, i => _list[i], i => !Headers(i) && (_canDrag is null || _canDrag(_list[i]))) ||
            (back && args.Position == ListViewDropPosition.Before && _list.IndexOf(_list.KeyOf(args.Target)) == 0 && Headers(0)) || // Nothing goes above the first group.
            (_canDrop is not null && !_canDrop(args)))
            return false;
        Commit(args);
        return true;
    }

    /// <summary>Fills in every item the drag moves: the selection, if the dragged item is in it.</summary>
    private void SetItems(ListViewReorderEventArgs<T> args) => ItemDrag.SetItems(args, _list.ItemSelection, _list.KeyOf(args.Item), _list.Count,
        _list.KeyAt, i => _list[i], i => !Headers(i) && (_canDrag is null || _canDrag(_list[i])));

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

        bool vertical = _list.FlowOrientation == Orientation.Vertical;
        bool rtl = !vertical && _list.IsRightToLeft;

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
        if (_canDrop is null)
            return true;
        SetItems(args);
        return _canDrop(args);
    }
}
