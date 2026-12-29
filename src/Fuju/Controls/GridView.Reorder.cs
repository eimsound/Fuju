using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

/// <summary>What a grid view's tile carries while it is dragged to another place in its grid.</summary>
internal sealed class GridDragPayload(Node owner)
{
    public static readonly DataFormat Format = DataFormat.Custom("dev.fuju.grid-reorder");

    public Node Owner { get; } = owner;

    public object Key { get; set; } = null!;
}

public sealed partial class GridViewNode<T, TKey>
{
    /// <summary>Drags tiles to other places in the grid, as a list view does its rows: the application moves the item.</summary>
    private sealed class GridReorder
    {
        private const float EdgeScrollZone = 24; // Ours: as a list view's.
        private const float EdgeScrollStep = 12; // Ours: as a list view's.

        private readonly GridViewNode<T, TKey> _grid;
        private readonly GridDragPayload _payload;
        private readonly ListViewReorderEventArgs<T> _hover = new();

        public GridReorder(GridViewNode<T, TKey> grid)
        {
            _grid = grid;
            _payload = new GridDragPayload(grid);
            grid._scroll
                .DropTarget(DragEffects.Move, GridDragPayload.Format)
                .OnDragEnter(e => e.Effect = IsOwn(e) ? DragEffects.Move : DragEffects.None) // The grid is the target; each move says where in it.
                .OnDragOver(OnDragOver)
                .OnDragLeave(() => _grid._surface.Mark(null))
                .OnDrop(OnDrop);
            grid.Drag.Reorder = Payload;
            grid.Drag.ReorderEnded = () => _grid._surface.Mark(null);
        }

        public Action<ListViewReorderEventArgs<T>> Reorder { get; set; } = null!;

        public Func<T, bool>? CanDrag { get; set; }

        public Func<ListViewReorderEventArgs<T>, bool>? CanDrop { get; set; }

        private (DataFormat, object)? Payload(T item)
        {
            // Among groups an item's place says which group it is in, which only the application can change.
            if (_grid._grouping is not null || (CanDrag is { } can && !can(item)))
                return null;
            _payload.Key = _grid._key(item);
            return (GridDragPayload.Format, _payload);
        }

        private bool IsOwn(DropEventArgs e) =>
            e.Data.GetLocal(GridDragPayload.Format) is GridDragPayload payload && payload.Owner == _grid && (e.AllowedEffects & DragEffects.Move) != 0;

        private void OnDragOver(DropEventArgs e)
        {
            if (!IsOwn(e))
            {
                e.Effect = DragEffects.None;
                _grid._surface.Mark(null);
                return;
            }

            float viewport = _grid._scroll.ViewportSizeUntracked.Height;
            if (viewport > EdgeScrollZone * 2)
            {
                if (e.LocalPosition.Y < EdgeScrollZone)
                    _grid._scroll.ScrollBy(0, -EdgeScrollStep);
                else if (e.LocalPosition.Y > viewport - EdgeScrollZone)
                    _grid._scroll.ScrollBy(0, EdgeScrollStep);
            }

            bool allowed = TryPlace(e.LocalPosition, out Rect line);
            _grid._surface.Mark(allowed ? line : null);
            e.Effect = allowed ? DragEffects.Move : DragEffects.None;
        }

        private void OnDrop(DropEventArgs e)
        {
            _grid._surface.Mark(null);
            if (!IsOwn(e) || !TryPlace(e.LocalPosition, out _))
                return;
            var dropped = new ListViewReorderEventArgs<T>();
            dropped.CopyFrom(_hover);
            SetItems(dropped);
            _grid.Drag.Reordered = true;
            Reorder(dropped);
        }

        private void SetItems(ListViewReorderEventArgs<T> args) => ItemDrag.SetItems(args, _grid._navigator.Selection, _grid._key(args.Item), _grid._items.Count,
            i => _grid._keys[i], i => _grid._items[i], i => CanDrag is null || CanDrag(_grid._items[i]));

        /// <summary>Finds the place between tiles nearest to a point in the viewport, and the line that marks it.</summary>
        private bool TryPlace(Point at, out Rect line)
        {
            line = default;
            if (_payload.Key is not TKey key || !_grid._indexByKey.TryGetValue(key, out int source) || _grid._groups.Count == 0)
                return false;
            float width = _grid._itemWidth;
            float stride = width + _grid._spacing;
            Point offset = _grid._scroll.CurrentOffsetUntracked;
            float x = at.X + offset.X;
            if (_grid.IsRightToLeft)
                x = _grid._surface.Size.Width - x;
            int column = Math.Clamp((int)MathF.Floor(x / stride), 0, _grid.LaidOutColumns - 1);
            int target = _grid.ItemNear(at.Y + offset.Y, column);
            if (target == source)
                return false;
            (int targetColumn, float top) = _grid.PlaceOf(target);
            bool after = x > (targetColumn * stride) + (width / 2);
            int insert = after ? target + 1 : target;
            if (insert == source || insert == source + 1)
                return false; // Where it is.

            _hover.Set(_grid._items[source], source, _grid._items[target], after ? ListViewDropPosition.After : ListViewDropPosition.Before, insert > source ? insert - 1 : insert);
            if (CanDrop is { } can)
            {
                SetItems(_hover);
                if (!can(_hover))
                    return false;
            }

            // A 2 px line in the middle of the gap, as a list view's between its rows.
            float middle = (targetColumn * stride) + (after ? width + (_grid._spacing / 2) : -_grid._spacing / 2);
            float left = Math.Clamp(_grid.IsRightToLeft ? _grid._surface.Size.Width - middle - 1 : middle - 1, 0, MathF.Max(0, _grid._surface.Size.Width - 2));
            line = new Rect(left, top, 2, _grid._itemHeight);
            return true;
        }
    }
}
