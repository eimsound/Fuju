using System.Numerics;
using Fuju.Animation;

namespace Fuju;

public sealed partial class GridViewNode<T, TKey>
{
    private Motion? _moveMotion = ItemTransitions.Move;
    private TileSlide? _slide;
    private bool _slidePending; // The items changed, and the next layout finds how far each tile has moved.
    private bool _appearing;    // Tiles were in view before the change: what it brought appears among them.
    private Dictionary<TKey, int> _placesBefore = []; // The items' indices before the change, and their groups' places.
    private readonly List<GroupPlace> _groupsBefore = [];
    private readonly Dictionary<TKey, Point> _rebuilt = []; // Where tiles stood that are made again for a new value.
    private readonly List<GridViewTile> _exiting = [];
    private Action<Node>? _exited;

    /// <summary>
    /// How the tiles in view slide to their new places when a change of the items moves them (others are inserted, removed
    /// or put in another order), while those it adds fade in and those it removes fade out; <see langword="null"/> has
    /// every tile in its place at once. WinUI's 400 ms by default. Nothing slides under reduced motion.
    /// </summary>
    public Motion? MoveMotion
    {
        get => _moveMotion;
        set
        {
            _moveMotion = value;
            if (value is null)
                StopSlide();
        }
    }

    /// <summary>Whether tiles are on their way to their places.</summary>
    internal bool IsSliding => _slide is { IsRunning: true };

    /// <summary>The tiles of removed items still playing their exit, for tests.</summary>
    internal int ExitingCount => _exiting.Count;

    private float SlideRemaining => _slide?.Remaining ?? 0;

    /// <summary>Notes where the tiles are shown, before a change of the items takes effect; it takes the indices with it.</summary>
    private void NotePlaces()
    {
        if (_moveMotion is null || _lastVisible < 0 || Host is not { IsShowing: true } host || host.Clock.ReducesMotion)
        {
            ForgetPlaces();
            return;
        }

        // Of several changes before a layout, the first saw what is on screen.
        if (!_slidePending)
        {
            _placesBefore.Clear();
            (_placesBefore, _indexByKey) = (_indexByKey, _placesBefore);
            _groupsBefore.Clear();
            _groupsBefore.AddRange(_groups);
            _slidePending = true;
        }

        _appearing = false;
        foreach (GridViewTile tile in _tiles.Values)
        {
            if (tile.IsPlaced && float.IsNaN(tile.Shown.X))
                tile.Shown = tile.Position;
            _appearing |= !float.IsNaN(tile.Shown.X) && InView(tile.Shown.Y, _itemHeight, 0);
        }

        foreach (GroupHeader header in _groupHeaders.Values)
        {
            if (header.IsPlaced && float.IsNaN(header.Shown))
                header.Shown = header.Position.Y;
        }
    }

    private void ForgetPlaces()
    {
        _slidePending = false;
        _appearing = false;
        _placesBefore.Clear();
        _rebuilt.Clear();
        foreach (GridViewTile tile in _tiles.Values)
            tile.Shown = new Point(float.NaN, float.NaN);
        foreach (GroupHeader header in _groupHeaders.Values)
            header.Shown = float.NaN;
    }

    private void StopSlide()
    {
        ForgetPlaces();
        _slide?.Stop();
        Slid();
    }

    /// <summary>The slide is over: every tile is in its place, and those that went out of view go.</summary>
    private void Slid()
    {
        bool leaves = false;
        foreach (GridViewTile tile in _tiles.Values)
        {
            tile.Slide = default;
            leaves |= tile.IndexUntracked < _firstVisible || tile.IndexUntracked > _lastVisible;
        }

        foreach (GroupHeader header in _groupHeaders.Values)
            header.Slide = 0;
        _surface.PlaceTiles();
        if (leaves)
            _surface.RequestLayout();
    }

    /// <summary>Whether a tile or a header shows in the viewport, or no further than a distance from it.</summary>
    private bool InView(float top, float height, float within)
    {
        float start = _scroll.CurrentOffsetUntracked.Y;
        return top < start + ResolveViewportHeight() + within && top + height > start - within;
    }

    /// <summary>Whether a tile that is out of the visible rows still has to be there, on its way out of view.</summary>
    private bool IsLeaving(GridViewTile tile)
    {
        if (!_slidePending)
            return IsSliding && tile.Slide != default;
        return !float.IsNaN(tile.Shown.X) && InView(tile.Shown.Y, _itemHeight, 0) && InView(PlaceOf(tile.IndexUntracked).Top, _itemHeight, _itemHeight + _spacing);
    }

    /// <summary>Where a tile made for the layout after a change comes from: nowhere for an added item, or one from further than a row out of view.</summary>
    private bool TryComeFrom(TKey key, out Point from)
    {
        if (_rebuilt.TryGetValue(key, out from))
            return true;
        if (_placesBefore.TryGetValue(key, out int index) && _groupsBefore.Count > 0)
        {
            (int column, float top) = PlaceOf(index, _groupsBefore);
            from = _surface.PointOf(column, top);
            return InView(top, _itemHeight, _itemHeight + _spacing);
        }

        return false;
    }

    /// <summary>After a layout that follows a change of the items: how far each tile is shown from its place.</summary>
    private void BeginSlide()
    {
        if (!_slidePending)
            return;
        bool moves = false;
        foreach (GridViewTile tile in _tiles.Values)
        {
            Point from = tile.Shown;
            Point slide = default;
            if ((!float.IsNaN(from.X) || (_appearing && !tile.Appears && TryComeFrom(tile.Key, out from))) &&
                (InView(from.Y, _itemHeight, 0) || InView(tile.Place.Y, _itemHeight, 0)))
                slide = new Point(from.X - tile.Place.X, from.Y - tile.Place.Y);
            tile.Slide = slide;
            moves |= MathF.Abs(slide.X) >= 0.5f || MathF.Abs(slide.Y) >= 0.5f;
        }

        foreach (GroupHeader header in _groupHeaders.Values)
        {
            header.Slide = float.IsNaN(header.Shown) ? 0 : header.Shown - header.Position.Y;
            moves |= MathF.Abs(header.Slide) >= 0.5f;
        }

        ForgetPlaces();
        if (moves && _moveMotion is { } motion && Host is { } host)
            (_slide ??= new TileSlide(this)).Start(host.Clock, motion);
        else
            _slide?.Stop();
        _surface.PlaceTiles();
    }

    /// <summary>
    /// Starts the exit of the tile of an item that is gone, or that went far from view: it fades out where it is unless it
    /// has an exit of its own. The tile stays until that ends, out of reach of input.
    /// </summary>
    private bool TryExit(GridViewTile tile)
    {
        if (_slidePending && !float.IsNaN(tile.Shown.X) && InView(tile.Shown.Y, _itemHeight, 0))
            ItemTransitions.Leave(tile);
        if (!tile.TryBeginExit(_exited ??= OnExited))
            return false;
        _exiting.Add(tile);
        return true;
    }

    private void OnExited(Node node)
    {
        if (node is GridViewTile tile && _exiting.Remove(tile))
            _surface.Remove(tile);
    }

    /// <summary>Moves the tiles with one clock's animation, by the part of their way that remains.</summary>
    private sealed class TileSlide(GridViewNode<T, TKey> grid) : ISlottedAnimator
    {
        private Track _track;
        private AnimationClock? _clock;

        int ISlottedAnimator.ClockSlot { get; set; } = -1;

        public bool IsRunning => _track.IsActive;

        /// <summary>The part of its way each tile still has to go.</summary>
        public float Remaining => _track.IsActive ? _track.Value.X : 0;

        public void Start(AnimationClock clock, Motion motion)
        {
            _track.StartTween(Vector4.UnitX, Vector4.Zero, motion);
            _track.Value = Vector4.UnitX;
            _clock = clock;
            clock.Add(this);
        }

        public void Stop()
        {
            if (!_track.IsActive)
                return;
            _track.SnapTo(Vector4.Zero);
            _clock?.Remove(this);
        }

        public bool Tick(TimeSpan now, bool reduceMotion)
        {
            bool runs = _track.Advance(now, reduceMotion);
            if (runs)
                grid._surface.PlaceTiles();
            else
                grid.Slid();
            return runs;
        }
    }
}
