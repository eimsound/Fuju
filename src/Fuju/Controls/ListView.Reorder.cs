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
/// Scrolls a list while something is dragged near its start or its end, for as long as the pointer stays there, and tells
/// when it has rested on one place for a while.
/// </summary>
/// <remarks>
/// It runs on the window's clock, since a pointer that does not move sends nothing. Speeds are WinUI's
/// (<c>ListViewBase_Partial_Reorder.cpp</c>): from 1500 px/s at the edge to 150 px/s 100 px from it, after 50 ms.
/// </remarks>
internal sealed class DragScroller(ListNode list) : ISlottedAnimator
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

    int ISlottedAnimator.ClockSlot { get; set; } = -1;

    public bool IsScrolling => ((ISlottedAnimator)this).ClockSlot >= 0;

    /// <summary>The drag is at a point of the list.</summary>
    public void Track(Point pointer)
    {
        _pointer = pointer;
        if (IsScrolling || Speed() == 0 || list.Host is not { } host)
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
        Size viewport = list.ViewportSizeUntracked;
        bool vertical = list.FlowOrientation == Orientation.Vertical;
        float extent = vertical ? viewport.Height : viewport.Width;
        float at = vertical ? _pointer.Y : list.IsRightToLeft ? viewport.Width - _pointer.X : _pointer.X;
        // Ours: a short list keeps half of itself free of scrolling; WinUI's zones may meet.
        float zone = MathF.Min(Zone, extent / 4);
        if (zone <= 0)
            return 0;
        float near = MathF.Min(at, extent - at);
        if (near >= zone)
            return 0;
        bool forward = at > extent / 2;
        if (!list.CanScrollAlong(forward))
            return 0;
        float speed = FastestSpeed + ((SlowestSpeed - FastestSpeed) * MathF.Max(0, near) / zone);
        return forward ? speed : -speed;
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        float speed = Speed();
        if (speed == 0 || !DragSession.InProgressOn(list.Host))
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
        if (list.FlowOrientation == Orientation.Vertical)
            list.ScrollBy(0, speed * seconds);
        else
            list.ScrollBy(speed * seconds, 0);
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
    private readonly Action<DragResult> _dragEndedDelegate;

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
        _dragEndedDelegate = OnDragEnded;

        _list.SetOverlay(_indicator);
        _list
            .DropTarget(DragEffects.Move, ListDragPayload.Format)
            .OnDragEnter(OnDragEnter)
            .OnDragOver(OnDragOver)
            .OnDragLeave(StopHover)
            .OnDrop(OnDrop);
        _list.SetAfterMeasure(OnListMeasured);
        _list.AddItemPrepared((row, index) =>
        {
            T item = _list[index];
            // A drag the row's own node starts comes first.
            if (row.InteractionState?.Tracker is null && !Headers(index))
                row.DragSource(() => StartDrag(item), _dragEndedDelegate);
        });
    }

    /// <summary>Whether the item at an index is a group's header, which stays where it is.</summary>
    private bool Headers(int index) => HasGroups && _list.IsHeaderIndex(index);

    /// <summary>Whether the list's section headers are groups' headers and not items.</summary>
    public bool HasGroups { get; set; }

    /// <summary>The selection a dragged item takes with it when it is part of it.</summary>
    public ItemSelection<TKey>? Selection { get; set; }

    public void UpdateHandlers(
        Action<ListViewReorderEventArgs<T>> reorder,
        Func<T, bool>? canDrag,
        Func<ListViewReorderEventArgs<T>, bool>? canDrop)
    {
        _reorder = reorder;
        _canDrag = canDrag;
        _canDrop = canDrop;
    }

    private DragContent? StartDrag(T item)
    {
        if (!_control.IsEffectivelyEnabled || (_canDrag is not null && !_canDrag(item)))
            return null;

        TKey key = _list.KeyOf(item);
        if (_list.IndexOf(key) < 0)
            return null;

        _payload.Key = key;
        var content = new DragContent { AllowedEffects = DragEffects.Move };
        content.Add(ListDragPayload.Format, () => _payload);
        return content;
    }

    private void OnDragEnded(DragResult _) => StopHover();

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
        _reorder(dropArgs);
    }

    /// <summary>Fills in every item the drag moves: the selection, if the dragged item is in it.</summary>
    private void SetItems(ListViewReorderEventArgs<T> args)
    {
        int insertion = args.TargetIndex <= args.SourceIndex ? args.TargetIndex : args.TargetIndex + 1; // Before anything is removed.
        if (Selection is not { AllowsMultiple: true } selection ||
            Reactive.Untracked(() => selection.Keys) is not { Count: > 1 } keys || !keys.Contains(_list.KeyOf(args.Item)))
        {
            args.SetItems([args.Item], args.TargetIndex);
            return;
        }

        var items = new List<T>(keys.Count);
        int target = insertion;
        for (int i = 0; i < _list.Count; i++)
        {
            T item = _list[i];
            if (!keys.Contains(_list.KeyAt(i)) || Headers(i) || (_canDrag is not null && !_canDrag(item)))
                continue;
            items.Add(item);
            if (i < insertion)
                target--;
        }

        args.SetItems(items, target);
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
