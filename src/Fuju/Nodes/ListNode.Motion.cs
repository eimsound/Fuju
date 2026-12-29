using System.Numerics;
using Fuju.Animation;
using Fuju.Styling;

namespace Fuju;

public abstract partial class ListNode
{
    // WinUI's added items wait 166 ms and fade in over 333 ms (TAS_ADDTOGRID), when the others have made room.
    // Ours: the same 499 ms as one curve that stays near nothing for its first third.
    private static readonly Motion s_appear = Motion.Milliseconds(499, Easing.CubicBezier(0.7f, 0, 1, 1));

    private Motion? _moveMotion;
    private ItemSlide? _slide;
    private bool _slidePending; // The source changed, and the next layout finds how far each item has moved.
    private bool _appearing;    // Items were in view before the change: what it added appears among them.
    private bool _rtl;
    private List<(int Index, float Shown)>? _rebuilt; // Where items stood that are built again for a new value.

    /// <summary>
    /// How items in view slide to their new places when a change of the source moves them (others are inserted, removed or
    /// put in another order), while those it adds fade in; <see langword="null"/>, the default of a plain list, has every
    /// item in its place at once. Nothing slides under reduced motion, or when the list scrolls at the same time.
    /// </summary>
    public Motion? MoveMotion
    {
        get => _moveMotion;
        set
        {
            _moveMotion = value;
            if (value is not null || !IsSliding)
                return;
            StopSlide();
            InvalidateScroll();
        }
    }

    /// <summary>Whether items are on their way to their places.</summary>
    internal bool IsSliding => _slide is { IsRunning: true };

    /// <summary>Notes where the items are shown, before a change of the source takes effect.</summary>
    private void NotePlaces()
    {
        _rebuilt?.Clear();
        if (_moveMotion is null || _startAtTop || Host is not { IsShowing: true } host || host.Clock.ReducesMotion)
        {
            ForgetPlaces();
            return;
        }

        float remaining = _slide?.Remaining ?? 0;
        foreach (Item item in _items)
        {
            // Of several changes before a layout, the first saw what is on screen.
            if (float.IsNaN(item.Shown) && item.Stamp == _pass && item != _pinnedItem)
                item.Shown = item.Start + (item.Slide * remaining);
        }

        _slidePending = true;
    }

    /// <summary>Once the items have their new indices: whether any that was in view is still there.</summary>
    private void NoteSurvivors()
    {
        _appearing = false;
        if (!_slidePending)
            return;
        foreach (Item item in _items)
            _appearing |= !float.IsNaN(item.Shown) && InView(item.Shown, item.Extent);
    }

    private void ForgetPlaces()
    {
        _slidePending = false;
        _appearing = false;
        foreach (Item item in _items)
            item.Shown = float.NaN;
    }

    private void StopSlide()
    {
        ForgetPlaces();
        _slide?.Stop();
        foreach (Item item in _items)
            item.Slide = 0;
    }

    private bool InView(float start, float extent) => start < _viewport && start + extent > 0;

    /// <summary>After a layout that follows a change of the source: how far each item is shown from its place.</summary>
    private void BeginSlide()
    {
        if (!_slidePending)
            return;
        float remaining = _slide?.Remaining ?? 0;
        bool moves = false;
        foreach (Item item in _items)
        {
            float slide = float.IsNaN(item.Shown) ? 0 : item.Shown - item.Start;
            if (item == _pinnedItem || !(InView(item.Start, item.Extent) || InView(item.Start + slide, item.Extent)))
                slide = 0;
            item.Slide = slide;
        }

        // What was not laid out before comes in with its neighbour, if that has it start outside the viewport.
        for (int i = 1; i < _items.Count; i++)
            FollowNeighbour(_items[i], _items[i - 1]);
        for (int i = _items.Count - 2; i >= 0; i--)
            FollowNeighbour(_items[i], _items[i + 1]);

        foreach (Item item in _items)
        {
            item.Shown = float.NaN;
            moves |= MathF.Abs(item.Slide) >= 0.5f;
        }

        _slidePending = false;
        _appearing = false;
        if (moves && _moveMotion is { } motion && Host is { } host)
            (_slide ??= new ItemSlide(this)).Start(host.Clock, motion);
        else if (remaining > 0)
            StopSlide();
    }

    private void FollowNeighbour(Item item, Item neighbour)
    {
        if (!float.IsNaN(item.Shown) || item.Slide != 0 || neighbour.Slide == 0 || item == _pinnedItem ||
            Math.Abs(item.Index - neighbour.Index) != 1 || IsAdded(item.Index) || !InView(item.Start, item.Extent) ||
            InView(item.Start + neighbour.Slide, item.Extent))
            return;
        item.Slide = neighbour.Slide;
    }

    private bool IsAdded(int index) => _hasAdded && index < _added.Length && _added[index];

    /// <summary>Fades in the node of an item the change added, unless it enters in a way of its own.</summary>
    private void Appear(Node node)
    {
        if (!_appearing || node.StyleDataOrNull is { Enter: not null })
            return;
        node.Enter(static s => s.Opacity(0));
        node.StyleData.EnterSpec = new TransitionSpec { Motion = s_appear };
    }

    /// <summary>Moves the items with one clock's animation, by the part of their way that remains.</summary>
    private sealed class ItemSlide(ListNode list) : ISlottedAnimator
    {
        private Track _track;
        private AnimationClock? _clock;

        int ISlottedAnimator.ClockSlot { get; set; } = -1;

        public bool IsRunning => _track.IsActive;

        /// <summary>The part of its way each item still has to go.</summary>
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
            list.PlaceItems(list._rtl, list._crossSize, list._padding);
            return runs;
        }
    }
}
