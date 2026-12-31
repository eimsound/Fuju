using Fuju.Graphics;

namespace Fuju;

/// <summary>
/// A lazily materialising, keyed, scrolling list: like <c>For</c>, it maps a tracked sequence to one
/// node per item matched by key, but it creates only the items in or near its viewport. Created with
/// <c>UI.List(source, key, template)</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Materialisation.</b> Each layout creates the items that overlap the viewport extended by
/// <see cref="OverscanExtent"/> on both sides, and destroys the others: their scope is disposed and
/// their state is lost, so state that must survive scrolling belongs in the items' data, not in their
/// nodes. Items are measured once per layout, unbounded along the axis and, across it, with the list's
/// constraints (forced to its width or height while their alignment stretches, the default).
/// </para>
/// <para>
/// <b>Estimates and anchoring.</b> Items that have never been measured count as the average extent of
/// those that have (<see cref="EstimatedItemExtent"/> before any has). The scroll position is kept as an
/// <i>anchor</i>: the first visible item and how far the viewport's start is into it. Layout places the
/// anchor first and its neighbours from their measured extents, so when an item is measured for the
/// first time, or changes size, only content on its far side of the anchor moves: scrolling in either
/// direction never makes visible content jump. <see cref="Scroller.ScrollOffset"/> and
/// <see cref="Scroller.ContentSize"/> are derived from the estimates; they become exact as items are
/// measured, and only the scroll bar reflects the corrections. A jump to a distant offset (dragging the
/// thumb, <see cref="Scroller.ScrollTo(float, float)"/>) lands where the estimates say.
/// </para>
/// <para>
/// <b>Changes to the source</b> are matched by key, as <c>For</c> does: surviving items with an equal value keep
/// their node and state, a surviving key with a value that is not equal is built again from the new value when it
/// is next laid out (without an entrance), removed ones are destroyed (a node with an exit animation, <c>.Exit(...)</c>, stays until it has
/// played, out of reach of input), moves reorder nodes without recreating them, and measured
/// extents follow their keys. The anchor follows its key, so inserting or removing items above the
/// viewport leaves the visible content where it was; if the anchor itself is removed, the first
/// surviving item that was materialised keeps its place on screen. If a removal takes the whole viewport,
/// the list shows the nearest surviving item after it, or the last survivor before it. A list scrolled to its very top stays there, and
/// items inserted before the first show (a pull to refresh's new items), unless <see cref="KeepsItemsInViewAtStart"/>
/// asks for the items in view to stay there too (a conversation that loads its older messages).
/// </para>
/// <para>
/// <b>Focus.</b> The item that contains keyboard focus is never destroyed by scrolling: it stays
/// materialised outside the viewport (clipped, at its estimated position) until focus leaves it or the
/// item leaves the source, and is destroyed afterwards like any other. Only materialised items take
/// part in <c>Tab</c> order. When the focused item is removed from the source, focus moves to the
/// list, which is focusable.
/// </para>
/// <para>
/// <b>Layout.</b> The list needs a bounded size along its axis (give it <c>.Grow()</c> in a column or a
/// fixed size); it throws otherwise. It fills that axis, and fills the cross axis when it is bounded,
/// else takes the widest materialised item. Wheel, trackpad, keyboard and scroll bar handling are
/// those of <see cref="Scroller"/>; the cross axis scrolls only when <see cref="ContentCrossExtent"/> is set.
/// </para>
/// <para>
/// <b>Invalidation.</b> Scrolling, <see cref="ScrollToIndex(int, ScrollAlignment)"/> and source changes lay out the list on
/// its own with its last constraints when its size cannot change (its cross axis is bounded), and
/// through its ancestors otherwise. Items already measured under unchanged constraints are only moved.
/// </para>
/// </remarks>
public abstract partial class ListNode : Scroller
{
    private readonly Scope? _owner;
    private readonly bool _vertical;
    private readonly ExtentIndex _extents = new();
    private readonly List<Item> _items = [];
    private readonly Stack<Item> _pool = new();
    private int[] _newOf = [];
    private Node[] _order = [];

    // Enter and exit animations: which indices the last source change added (they enter when they are materialised
    // next), and the removed items' nodes still playing their exit.
    private bool[] _added = [];
    private bool _hasAdded;
    private List<Node>? _exiting;
    private Action<Node>? _exited;

    private float _gap;
    private float _overscan = 120;
    private float _estimate = 40;
    private Align _alignItems = Align.Stretch;

    private int _anchor;
    private float _anchorOffset;
    private float _pendingDelta;
    private int _revealIndex = -1;
    private bool _placesStale; // The source changed since the last layout: the items' starts are where they were before it.
    private ScrollAlignment _revealAlignment;
    private float _revealStart;
    private float _revealLength = float.NaN;
    private float _revealPosition = float.NaN; // A place inside the item, as a fraction of its extent; NaN: _revealStart.
    private bool _placed; // The place was laid out and has not been painted: measured again, it is found again.
    private Point? _firstOffset; // Where to open at the first layout, which measures the items that tell where that is.
    private bool _onTrial; // Measured to learn a size (HoldPlace): the items' extents then are not those of the layout to come.
    private float _placeDelta; // What was scrolled after the place was asked for and before it was laid out.
    private bool _crossBounded;
    private bool _atStart = true;
    private bool _atEnd = true;
    private uint _pass;
    private float _viewport;
    private int _firstVisible;
    private int _lastVisible = -1;
    private int _count;

    // The fixed-extent path: every item takes exactly this extent along the axis (NaN: measured, through the index).
    private float _fixed = float.NaN;

    // Scrolling across the axis: the content's cross extent (NaN: the list does not scroll across), the offset, the
    // viewport across, and the nodes told about it besides the items.
    private float _crossExtent = float.NaN;
    private float _crossOffset;
    private float _crossViewport;
    private List<ICrossScrollFollower>? _crossFollowers;

    // Sticky group headers: pay-for-play (unused when _hasStickyHeaders is false).
    private bool _hasStickyHeaders;
    private bool[] _headerFlags = [];
    private bool[] _headerSpare = [];
    private List<int>? _headerIndices;
    private bool _headersDirty;
    private int _pinnedIndex = -1;
    private Item? _pinnedItem;
    private float _pinnedStart;
    private float _pinnedBottom;
    private float _pinnedFlowStart = float.NaN;
    private float _crossSize;

    private protected ListNode(Orientation orientation)
        : base(orientation == Orientation.Vertical ? ScrollAxes.Vertical : ScrollAxes.Horizontal)
    {
        _owner = Scope.Current;
        _vertical = orientation == Orientation.Vertical;
        AddBars();
    }

    /// <summary>The axis the items follow each other along.</summary>
    public Orientation FlowOrientation => _vertical ? Orientation.Vertical : Orientation.Horizontal;

    /// <summary>The number of items in the source as of the last update.</summary>
    public int Count => _count;

    /// <summary>The index of the first item visible in the viewport, as of the last layout. Tracked.</summary>
    public int FirstVisibleIndex => Get(ref _firstVisible);

    /// <summary>
    /// The index of the last item visible in the viewport, as of the last layout, or -1 when the list is empty.
    /// Tracked. With <see cref="FirstVisibleIndex"/> it is the visible range: what a screen reader announces as the
    /// rows on screen, or what an application loads data for.
    /// </summary>
    public int LastVisibleIndex => Get(ref _lastVisible);

    /// <summary>
    /// The source index of the section header currently pinned at the start edge of the viewport, as of the last
    /// layout, or -1 if none. Tracked.
    /// </summary>
    public int PinnedHeaderIndex => Get(ref _pinnedIndex);

    /// <summary>
    /// The extent every item takes along the axis, in logical pixels, or <see cref="float.NaN"/> (the default) for
    /// items that size themselves. With a fixed extent the list measures items with exactly that extent, positions are
    /// computed rather than summed, and a jump to any offset lands exactly: the path for very long uniform lists.
    /// </summary>
    public float FixedItemExtent
    {
        get => _fixed;
        set
        {
            if (!float.IsNaN(value))
                ArgumentOutOfRangeException.ThrowIfNegative(value);
            if (value.Equals(_fixed))
                return;
            bool wasFixed = !float.IsNaN(_fixed);
            _fixed = value;
            if (wasFixed && float.IsNaN(value))
                _extents.Reset(_count); // Nothing was recorded while the extent was fixed.
            foreach (Item item in _items)
                item.Measured = 0;
            InvalidateLayout();
        }
    }

    /// <summary>
    /// The extent of the content across the axis (its width, for a vertical list), in logical pixels, or
    /// <see cref="float.NaN"/> (the default) for a list that does not scroll across. When it is set, the list scrolls
    /// across too, with a second scroll bar, wheel and trackpad deltas, <c>Shift</c> with the wheel and the arrow keys
    /// across the axis; <see cref="Scroller.ScrollOffset"/> then has both components.
    /// </summary>
    /// <remarks>
    /// An ordinary item is measured with the content's cross extent (at least the viewport's) and moved as the list
    /// scrolls across. A node that follows the cross axis itself (a table row, which creates only the cells in view)
    /// is measured with the viewport's cross extent instead and told the visible part, so that it can create, destroy
    /// and place its content: that is how horizontal virtualisation is built on the list.
    /// </remarks>
    public float ContentCrossExtent
    {
        get => _crossExtent;
        set
        {
            if (!float.IsNaN(value))
                ArgumentOutOfRangeException.ThrowIfNegative(value);
            if (value.Equals(_crossExtent))
                return;
            _crossExtent = value;
            if (!float.IsNaN(value))
                AddHorizontalAxis();
            InvalidateLayout();
        }
    }

    /// <summary>How far the content is scrolled across the axis, from its start edge, as of the last layout or scroll.</summary>
    internal float CrossOffsetUntracked => _crossOffset;

    /// <summary>The viewport's extent across the axis, as of the last layout.</summary>
    internal float CrossViewportUntracked => _crossViewport;

    /// <summary>
    /// Has a node that is not an item (a table's header row, above the list) follow the list's cross axis: it is told
    /// the visible part whenever that changes, during the list's layout, so that it moves in the same frame.
    /// </summary>
    internal void AddCrossFollower(ICrossScrollFollower follower)
    {
        (_crossFollowers ??= []).Add(follower);
        follower.OnCrossWindow(_crossOffset, _crossViewport);
    }

    /// <summary>The space between adjacent items, in logical pixels.</summary>
    public float Spacing
    {
        get => _gap;
        set
        {
            if (value == _gap)
                return;
            _gap = value;
            InvalidateLayout();
        }
    }

    /// <summary>How far beyond each end of the viewport items are created, in logical pixels.</summary>
    public float OverscanExtent
    {
        get => _overscan;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            if (value == _overscan)
                return;
            _overscan = value;
            InvalidateScroll();
        }
    }

    /// <summary>
    /// Whether a list scrolled to its very top keeps the items in view where they are when items are inserted before the
    /// first, as it does anywhere else: for a list that loads earlier items as its top is reached (a conversation's
    /// older messages), where what the user was reading must not be pushed away. False by default: the list stays at
    /// its top and what was inserted shows.
    /// </summary>
    /// <remarks>
    /// Source: the default is the convention of scroll anchoring (CSS Scroll Anchoring, suppression triggers: "The
    /// scroll offset of the scrollable element being zero") and of a UIKit table view, whose offset stays zero; this is
    /// WinUI's <c>ItemsUpdatingScrollMode.KeepItemsInView</c>, "Adjusts the scroll offset to keep the first visible item
    /// in the viewport when items are added to the ItemsSource".
    /// </remarks>
    public bool KeepsItemsInViewAtStart { get; set; }

    /// <summary>The extent assumed for unmeasured items until any item has been measured, in logical pixels.</summary>
    public float EstimatedItemExtent
    {
        get => _estimate;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            if (value == _estimate)
                return;
            _estimate = value;
            InvalidateScroll();
        }
    }

    /// <summary>How items are placed across the axis, unless they set their own alignment. Stretches by default.</summary>
    public Align ItemAlignment
    {
        get => _alignItems;
        set
        {
            if (value == _alignItems)
                return;
            _alignItems = value;
            InvalidateLayout();
        }
    }

    /// <summary>Scrolls so that an item is visible, aligned as asked, at the next layout.</summary>
    /// <param name="index">The item's index in the source.</param>
    /// <param name="alignment">Where to put it.</param>
    public void ScrollToIndex(int index, ScrollAlignment alignment = ScrollAlignment.Start)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        StopAnimation();
        Reveal(index, alignment, 0, float.NaN);
    }

    /// <summary>
    /// Scrolls so that a place inside an item is visible, aligned as asked, at the next layout: for an item longer than
    /// the viewport, or a place that lists whose items have other sizes or another order must agree on.
    /// </summary>
    /// <param name="index">The item's index in the source.</param>
    /// <param name="alignment">Where to put the place. <see cref="ScrollAlignment.Nearest"/> scrolls only if it is out of view.</param>
    /// <param name="position">
    /// The place, as a fraction of the item's extent along the axis: 0 is its start (the top, or the start edge, which is
    /// the right one in right-to-left layout) and 1 its end.
    /// </param>
    /// <remarks>
    /// The item need not have been created or measured: the layout that brings it in measures it and places it by its real
    /// extent, so the first frame that shows it is right. As with <see cref="ScrollToIndex(int, ScrollAlignment)"/>, a place
    /// near an end of the list stops where the content does, and the start of the viewport is below a pinned header.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">No item has the index, or the position is not from 0 to 1.</exception>
    public void ScrollToIndex(int index, ScrollAlignment alignment, float position)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        if (!(position >= 0 && position <= 1)) // NaN too.
            throw new ArgumentOutOfRangeException(nameof(position), "A position inside an item is from 0, its start, to 1, its end.");
        StopAnimation();
        Reveal(index, alignment, 0, 0, position);
    }

    /// <summary>
    /// The node that shows an item, while the list has it built: an item in or near the viewport, the section header
    /// pinned at its start (<see cref="PinnedHeaderIndex"/>), the item that holds focus out of view. Otherwise
    /// <see langword="null"/>, for an index without an item too. Its bounds are those of the last layout.
    /// </summary>
    /// <param name="index">The item's index in the source.</param>
    /// <remarks>
    /// The node lives while the list keeps the item built: a layout that no longer needs it destroys it, so look it up
    /// when it is needed instead of keeping it. A node playing its exit after its item left the source is not the item's.
    /// </remarks>
    public Node? MaterializedNode(int index) => FindItem(index)?.Node;

    // ---- For tests and diagnostics ----

    /// <summary>The index of the item a materialised node shows, or -1.</summary>
    internal int IndexOfNode(Node node)
    {
        foreach (Item item in _items)
        {
            if (item.Node == node)
                return item.Index;
        }

        return -1;
    }

    /// <summary>The materialised items as (index, node) pairs in index order.</summary>
    internal IEnumerable<(int Index, Node Node)> Materialized
    {
        get
        {
            foreach (Item item in _items)
                yield return (item.Index, item.Node);
        }
    }

    /// <summary>The number of materialised items.</summary>
    internal int MaterializedCount => _items.Count;

    /// <summary>Items created by the last layout.</summary>
    internal int LastCreated { get; private set; }

    /// <summary>Items destroyed by the last layout or source change.</summary>
    internal int LastDestroyed { get; private set; }

    /// <summary>Where an item starts in the viewport along the axis, as of the last layout, if it is materialised.</summary>
    internal float? ViewportStartOf(int index) => FindItem(index) is { } item && item.Stamp == _pass ? item.Start : null;

    /// <summary>The anchor: the first visible item and how far the viewport's start is into it.</summary>
    internal (int Index, float Offset) Anchor => (_anchor, _anchorOffset);

    // ---- For the typed list ----

    /// <summary>Creates the node for an item; called inside the item's own scope.</summary>
    private protected abstract Node CreateItemNode(int index);

    /// <summary>Whether the item at <paramref name="index"/> acts as a sticky section header.</summary>
    private protected virtual bool ComputeIsHeader(int index) => false;

    private protected bool HasStickyHeaders => _hasStickyHeaders;

    private protected void EnableStickyHeaders(bool enabled)
    {
        if (!enabled)
        {
            if (!_hasStickyHeaders)
                return;
            _hasStickyHeaders = false;
            _headerIndices?.Clear();
            _headersDirty = false;
            _pinnedItem = null;
            _pinnedStart = 0;
            _pinnedBottom = 0;
            _pinnedFlowStart = float.NaN;
            Set(ref _pinnedIndex, -1);
            InvalidatePaint();
            InvalidateLayout();
            return;
        }

        _hasStickyHeaders = true;
        int count = _count;
        if (_headerFlags.Length < count)
            _headerFlags = new bool[Math.Max(count, 4)];
        for (int i = 0; i < count; i++)
            _headerFlags[i] = ComputeIsHeader(i);
        _headersDirty = true;
        _pinnedItem = null;
        _pinnedFlowStart = float.NaN;
        InvalidatePaint();
        InvalidateLayout();
    }

    private protected bool RefreshHeaderFlag(int index)
    {
        if (!_hasStickyHeaders)
            return false;
        bool next = ComputeIsHeader(index);
        if (_headerFlags[index] == next)
            return false;
        _headerFlags[index] = next;
        _headersDirty = true;
        return true;
    }

    private void RemapHeaders(int count, ReadOnlySpan<int> sources)
    {
        if (_headerSpare.Length < count)
            _headerSpare = new bool[Math.Max(count, Math.Max(4, _headerFlags.Length * 2))];
        for (int j = 0; j < count; j++)
        {
            int old = sources[j];
            _headerSpare[j] = old >= 0 && old < _count ? _headerFlags[old] : ComputeIsHeader(j);
        }

        (_headerFlags, _headerSpare) = (_headerSpare, _headerFlags);
        _headersDirty = true;
    }

    private void EnsureHeaderIndex()
    {
        if (!_headersDirty)
            return;
        List<int> indices = _headerIndices ??= [];
        indices.Clear();
        for (int i = 0; i < _count; i++)
        {
            if (_headerFlags[i])
                indices.Add(i);
        }

        _headersDirty = false;
    }

    private bool IsHeaderAt(int index) => _hasStickyHeaders && (uint)index < (uint)_count && _headerFlags[index];

    private int FindPrevHeader(int maxIndex)
    {
        if (maxIndex < 0 || !_hasStickyHeaders)
            return -1;
        EnsureHeaderIndex();
        List<int>? indices = _headerIndices;
        if (indices is null || indices.Count == 0)
            return -1;
        int pos = SearchHeaderIndex(indices, maxIndex);
        return pos >= 0 ? indices[pos] : (~pos - 1 >= 0 ? indices[~pos - 1] : -1);
    }

    private int FindNextHeader(int index)
    {
        if (!_hasStickyHeaders)
            return -1;
        EnsureHeaderIndex();
        List<int>? indices = _headerIndices;
        if (indices is null || indices.Count == 0)
            return -1;
        int pos = SearchHeaderIndex(indices, index);
        int nextPos = pos >= 0 ? pos + 1 : ~pos;
        return nextPos < indices.Count ? indices[nextPos] : -1;
    }

    private static int SearchHeaderIndex(List<int> indices, int target)
    {
        int lo = 0;
        int hi = indices.Count - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) >> 1;
            int value = indices[mid];
            if (value == target)
                return mid;
            if (value < target)
                lo = mid + 1;
            else
                hi = mid - 1;
        }

        return ~lo;
    }

    /// <summary>
    /// Installs a new version of the source: item <c>j</c> is old item <c>sources[j]</c>, or new if that is
    /// negative. Keeps surviving items, destroys removed ones and keeps the anchor in place.
    /// </summary>
    private protected void ApplySourceChange(int count, ReadOnlySpan<int> sources)
    {
        int oldCount = _count;
        NotePlaces();
        if (_newOf.Length < oldCount)
            _newOf = new int[Math.Max(oldCount, _newOf.Length * 2)];
        Array.Fill(_newOf, -1, 0, oldCount);
        for (int j = 0; j < count; j++)
        {
            if (sources[j] >= 0)
                _newOf[sources[j]] = j;
        }

        // The anchor follows its key; if it went, the first surviving materialised item keeps its place. A reordering
        // that should show the new order from its start (a table's sort) asked to begin at the top instead.
        if (_startAtTop)
        {
            _startAtTop = false;
            _anchor = 0;
            _anchorOffset = 0;
            _pendingDelta = 0;
            _revealIndex = -1;
        }
        else if (oldCount > 0 && !KeepsItemsInViewAtStart && _anchor == 0 && _anchorOffset + _pendingDelta <= -_lead)
        {
            // At the very top the list stays at the top, so what was inserted above the first item shows, as a table view
            // scrolled to the top shows it in UIKit (its offset stays zero): a pull to refresh's new items come into view.
        }
        else if (oldCount > 0)
        {
            int anchor = Math.Min(_anchor, oldCount - 1);
            if (_newOf[anchor] >= 0)
            {
                _anchor = _newOf[anchor];
            }
            else
            {
                // The nearest survivor after the anchor, else the nearest before it; items are in index order.
                Item? keep = null;
                foreach (Item item in _items)
                {
                    if (_newOf[item.Index] < 0 || item.Stamp != _pass)
                        continue;
                    keep = item;
                    if (item.Index > anchor)
                        break;
                }

                if (keep is not null)
                {
                    float keepStart = keep == _pinnedItem
                        ? (!float.IsNaN(_pinnedFlowStart) ? _pinnedFlowStart : EstimatedStart(keep.Index))
                        : keep.Start;
                    _anchor = _newOf[keep.Index];
                    _anchorOffset = -keepStart;
                }
                else
                {
                    // A large trim can take the entire materialised range. The old index then points
                    // far beyond the rows the reader was looking at, possibly into newly appended data.
                    ReadOnlySpan<int> map = _newOf.AsSpan(0, oldCount);
                    int next = map[anchor..].IndexOfAnyExcept(-1);
                    int survivor = next >= 0 ? anchor + next : map[..anchor].LastIndexOfAnyExcept(-1);
                    _anchor = survivor >= 0 ? map[survivor] : 0;
                    _anchorOffset = 0;
                }
            }
        }

        _placesStale = true;
        if (_revealIndex >= 0)
            _revealIndex = _revealIndex < oldCount ? _newOf[_revealIndex] : -1;

        // Surviving items take their new index; removed ones are destroyed, or play their exit first.
        int destroyed = 0;
        for (int k = _items.Count - 1; k >= 0; k--)
        {
            Item item = _items[k];
            int index = _newOf[item.Index];
            if (index >= 0)
            {
                item.Index = index;
                continue;
            }

            if (!TryExit(k))
                Destroy(k);
            destroyed++;
        }

        // Items the change added enter when they are materialised; those that scrolling brings in do not.
        if (_added.Length < count)
            _added = new bool[Math.Max(count, _added.Length * 2)];
        _hasAdded = false;
        for (int j = 0; j < count; j++)
        {
            bool added = sources[j] < 0 && oldCount > 0;
            _added[j] = added;
            _hasAdded |= added;
        }

        LastDestroyed = destroyed;
        SortItems();
        NoteSurvivors();
        if (_hasStickyHeaders)
            RemapHeaders(count, sources);
        _count = count;
        if (float.IsNaN(_fixed))
            _extents.Remap(count, sources);
        if (count == 0)
            _anchor = 0;
        InvalidateScroll();
        ListSelection.Installed?.SourceChanged(this, new ReadOnlySpan<int>(_newOf, 0, oldCount), count);
    }

    /// <summary>
    /// The fast path for a source that reports its own changes: <paramref name="removed"/> items at
    /// <paramref name="index"/> were replaced by <paramref name="inserted"/> new ones, and every other item kept its
    /// relative order. Equivalent to <see cref="ApplySourceChange"/> with the mapping this implies, without matching
    /// keys.
    /// </summary>
    private protected void ApplySplice(int index, int removed, int inserted)
    {
        int oldCount = _count;
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index + removed, oldCount);
        int count = oldCount - removed + inserted;
        if (_splice.Length < count)
            _splice = new int[Math.Max(count, _splice.Length * 2)];
        for (int j = 0; j < index; j++)
            _splice[j] = j;
        for (int j = index; j < index + inserted; j++)
            _splice[j] = -1;
        for (int j = index + inserted; j < count; j++)
            _splice[j] = j - inserted + removed;
        ApplySourceChange(count, new ReadOnlySpan<int>(_splice, 0, count));
    }

    private int[] _splice = [];
    private bool _startAtTop;

    /// <summary>
    /// Has the next change of the source show the list from its first item, instead of keeping the anchor item in place:
    /// for a change that reorders everything, such as a sort, where staying on the same item would show an arbitrary part.
    /// </summary>
    internal void StartAtTopOnNextChange() => _startAtTop = true;

    /// <summary>
    /// Records a reveal to perform at the next layout: of a span of an item, or, with a <paramref name="position"/>, of
    /// the place at that fraction of the item's extent, which only that layout may know.
    /// </summary>
    private void Reveal(int index, ScrollAlignment alignment, float start, float length, float position = float.NaN)
    {
        if (alignment == ScrollAlignment.Nearest)
        {
            // Resolved now, from the last layout: no scrolling if it is fully visible.
            Item? item = FindItem(index);
            if (item is not null && item.Stamp == _pass && !item.Node.NeedsLayout)
            {
                float extent = float.IsNaN(length) ? MainOf(item.Node.Size) : length;
                if (!float.IsNaN(position))
                    start = position * item.Extent;
                float top = (_placesStale ? EstimatedStart(index) : item.Start) + start - _pendingDelta;
                float minTop = RevealMinStart(index);
                if (top >= minTop && top + extent <= _viewport)
                {
                    // The list stays as it was last laid out, not where an earlier request that waits for the next layout
                    // would take it, if either request is for a place inside an item.
                    if (!_placed && !(float.IsNaN(position) && float.IsNaN(_revealPosition)))
                        _revealIndex = -1;
                    return;
                }

                alignment = top < minTop || extent > _viewport - minTop ? ScrollAlignment.Start : ScrollAlignment.End;
            }
            else
            {
                alignment = index < _anchor ? ScrollAlignment.Start : ScrollAlignment.End;
            }
        }

        _firstOffset = null;
        _revealIndex = index;
        _revealsTail = false;
        _revealAlignment = alignment;
        _revealStart = start;
        _revealLength = length;
        _revealPosition = position;
        _placed = false;
        _placeDelta = 0;
        _pendingDelta = 0;
        InvalidateScroll();
    }

    /// <summary>
    /// A place inside an item is held where it was asked for until it is painted or something scrolls the list. Until
    /// then the list may be measured again at another width (<see cref="LayoutPass.AllowRemeasure"/>, for its own scroll
    /// bar or one around it), where the item has another extent.
    /// </summary>
    private void ReleasePlace()
    {
        if (!_placed)
            return;
        _placed = false;
        _revealIndex = -1;
    }

    /// <summary>
    /// Whether the next layout is to find a place inside an item. What is scrolled until then counts from that place, not
    /// from where the list was last laid out.
    /// </summary>
    private bool AwaitsPlace => _revealIndex >= 0 && !_placed && !float.IsNaN(_revealPosition);

    /// <inheritdoc/>
    private protected sealed override bool OffsetIsPending(bool vertical) => vertical == _vertical && AwaitsPlace;

    /// <inheritdoc/>
    private protected sealed override bool AwaitsFirstLayout => !IsLaidOut;

    /// <inheritdoc/>
    private protected sealed override bool KeepsUnscrolledAxis => !IsLaidOut;

    /// <inheritdoc/>
    private protected sealed override void CancelPendingOffset()
    {
        if (_revealIndex < 0 || _placed)
            return;
        _revealIndex = -1;
        _placeDelta = 0;
    }

    /// <inheritdoc/>
    private protected sealed override Point ReachedOffset
    {
        get
        {
            float offset = _vertical ? CurrentOffsetUntracked.Y : CurrentOffsetUntracked.X;
            // Within float error of the start the recorded offset is 0, though the items are not there yet: a glide that
            // ends here has still to land.
            bool offStart = _atStart && _anchor == 0 && _anchorOffset != -_lead;
            if (_count > 0 && (_pendingDelta != 0 || NeedsLayout || offStart))
            {
                float limit = _vertical ? ContentSizeUntracked.Height - ViewportSizeUntracked.Height : ContentSizeUntracked.Width - ViewportSizeUntracked.Width;
                offset = Math.Clamp((float)(PrefixOf(_anchor, Estimate) + _anchorOffset + _lead + _pendingDelta), 0, MathF.Max(0, limit));
            }

            return _vertical ? new Point(_crossOffset, offset) : new Point(offset, _crossOffset);
        }
    }

    /// <inheritdoc/>
    private protected sealed override bool IsNearEdge(bool vertical, bool forward)
    {
        if (vertical != _vertical)
            return base.IsNearEdge(vertical, forward);
        if (Count == 0 || (_revealIndex >= 0 && !_placed) ||
            (float.IsNaN(_fixed) && !(forward ? _extents.AreMeasured(_anchor, Count) : _extents.AreMeasured(0, _anchor))))
            return false;
        float left = forward
            ? EstimatedStart(Count) - Gap + _tail - _viewport - _pendingDelta
            : _lead - EstimatedStart(0) + _pendingDelta;
        return MathF.Abs(left) <= EdgeTolerance;
    }

    /// <summary>
    /// Whether the place that the next layout is to find, with what was scrolled since it was asked for, is away from the
    /// edge the list was last laid out at. A place that is not leaves what is scrolled towards the edge to the containers
    /// around.
    /// </summary>
    private bool PlaceLeavesEdge(bool forward)
    {
        if (FindItem(_revealIndex) is not { } item || item.Stamp != _pass)
            return true;
        float minStart = RevealMinStart(_revealIndex);
        float target = _revealAlignment switch
        {
            ScrollAlignment.End => _viewport,
            ScrollAlignment.Center => (minStart + _viewport) / 2,
            _ => minStart,
        };
        float moved = item.Start + (_revealPosition * item.Extent) - target;
        return forward ? MathF.Min(0, moved) + _placeDelta < -0.01f : MathF.Max(0, moved) + _placeDelta > 0.01f;
    }

    private float RevealMinStart(int index)
    {
        if (!_hasStickyHeaders || IsHeaderAt(index))
            return 0;
        int prevHeader = FindPrevHeader(index - 1);
        if (prevHeader < 0)
            return 0;
        if (prevHeader == _pinnedIndex && _pinnedItem is { } pinned)
        {
            float extent = pinned.Node.IsVisible ? pinned.Extent : 0;
            return extent < _viewport ? extent : 0;
        }

        if (FindItem(prevHeader) is { } header && header.Stamp == _pass)
        {
            float extent = header.Node.IsVisible ? header.Extent : 0;
            return extent < _viewport ? extent : 0;
        }

        return 0;
    }

    // ---- Scroller ----

    /// <inheritdoc/>
    protected sealed override void ScrollToCore(Point offset)
    {
        if (!IsLaidOut && float.IsFinite(offset.X) && float.IsFinite(offset.Y))
        {
            _firstOffset = offset;
            _revealIndex = -1; // The last call wins.
            return;
        }

        ScrollAcross(_vertical ? offset.X : offset.Y, relative: false);
        int count = Count;
        if (count == 0)
            return;
        float target = _vertical ? offset.Y : offset.X;
        Point current = ReachedOffset;
        if (!float.IsNaN(_crossExtent) && target == (_vertical ? current.Y : current.X) && _revealIndex < 0)
            return; // Only the cross axis moved.
        Size content = ContentSizeUntracked;
        Size viewport = ViewportSizeUntracked;
        float limit = _vertical ? content.Height - viewport.Height : content.Width - viewport.Width;
        if (target > 0 && (!float.IsFinite(target) || target >= limit - EdgeTolerance))
        {
            // The end, by the estimates: align the last item's end exactly instead.
            Reveal(count - 1, ScrollAlignment.End, 0, float.NaN);
            _revealsTail = true;
            return;
        }

        target = MathF.Max(0, target) - _lead;
        if (target < 0)
        {
            _anchor = 0;
            _anchorOffset = target; // Within the header.
            _pendingDelta = 0;
            _revealIndex = -1;
            InvalidateScroll();
            return;
        }

        double estimate = Estimate;
        int anchor = FindOffset(target, estimate);
        _anchor = anchor;
        _anchorOffset = (float)(target - PrefixOf(anchor, estimate));
        _pendingDelta = 0;
        _revealIndex = -1;
        InvalidateScroll();
    }

    /// <inheritdoc/>
    protected sealed override void ScrollByCore(float dx, float dy)
    {
        if (!IsLaidOut && _revealIndex < 0)
        {
            _firstOffset = (_firstOffset ?? default).Offset(dx, dy);
            return;
        }

        ScrollAcross(_vertical ? dx : dy, relative: true);
        float delta = _vertical ? dy : dx;
        if (delta == 0)
            return;
        ReleasePlace();
        if (AwaitsPlace)
            _placeDelta += delta;
        else
            _pendingDelta += delta;
        InvalidateScroll();
    }

    // The list applies a move at layout, possibly after several more input events. Charge only
    // the distance from the pending anchor to the edge, so a reversal never has to pay it back. That distance is known
    // once every item up to the edge has been measured; until then, and from a place that the next layout is to find away
    // from the edge, the list takes the whole step and layout finds the edge.
    private protected sealed override Point ScrollStep(float dx, float dy)
    {
        float delta = _vertical ? dy : dx;
        float across = _vertical ? dx : dy;
        float before = _crossOffset;
        float used = 0;
        if (delta != 0 && Count > 0)
        {
            if (AwaitsPlace)
            {
                used = CanScroll(_vertical, delta > 0) ? delta : 0;
            }
            else if (float.IsNaN(_fixed) && !(delta < 0 ? _extents.AreMeasured(0, _anchor) : _extents.AreMeasured(_anchor, Count)))
            {
                used = delta;
            }
            else if (delta < 0)
            {
                float toStart = _atStart ? 0 : _lead - EstimatedStart(0);
                used = MathF.Max(delta, -MathF.Max(0, toStart + _pendingDelta));
            }
            else
            {
                float toEnd = _atEnd ? 0 : EstimatedStart(Count) - Gap + _tail - _viewport;
                used = MathF.Min(delta, MathF.Max(0, toEnd - _pendingDelta));
            }
        }

        ScrollByCore(_vertical ? across : used, _vertical ? used : across);
        across -= _crossOffset - before;
        float left = delta - used;
        return _vertical ? new Point(across, left) : new Point(left, across);
    }

    /// <inheritdoc/>
    protected sealed override bool KnowsExtents => false;

    /// <summary>Moves across the axis, clamped to the content, and lays out to follow.</summary>
    private void ScrollAcross(float amount, bool relative)
    {
        if (float.IsNaN(_crossExtent))
            return;
        float target = Math.Clamp(relative ? _crossOffset + amount : amount, 0, MathF.Max(0, _crossExtent - _crossViewport));
        if (target == _crossOffset)
            return;
        _crossOffset = target;
        InvalidateScroll();
    }

    /// <inheritdoc/>
    protected sealed override bool CanScroll(bool vertical, bool forward)
    {
        if (vertical != _vertical)
        {
            if (float.IsNaN(_crossExtent))
                return false;
            return forward ? _crossOffset < _crossExtent - _crossViewport - 0.01f : _crossOffset > 0.01f;
        }

        if (AwaitsPlace && _atStart != _atEnd && (forward ? _atEnd : _atStart))
            return PlaceLeavesEdge(forward);
        return forward ? !_atEnd || _pendingDelta < 0 : !_atStart || _pendingDelta > 0;
    }

    /// <inheritdoc/>
    protected sealed override void RevealCore(Node descendant, ScrollAlignment alignment)
    {
        Node? child = descendant;
        while (child is not null && child.Parent != this)
            child = child.Parent;
        if (child is null || child is ScrollBar)
            return;
        if (child == _header || child == _footer)
        {
            RevealEdge(descendant, child);
            return;
        }

        Item? item = null;
        foreach (Item candidate in _items)
        {
            if (candidate.Node == child)
            {
                item = candidate;
                break;
            }
        }

        if (item is null)
            return;
        if (descendant == child)
        {
            Reveal(item.Index, alignment, 0, float.NaN);
            return;
        }

        Rect bounds = descendant.SettledBoundsIn(child);
        float start = _vertical ? bounds.Y : (IsRightToLeft ? child.Size.Width - bounds.Right : bounds.X);
        Reveal(item.Index, alignment, start, _vertical ? bounds.Height : bounds.Width);
    }

    // ---- Layout ----

    /// <inheritdoc/>
    protected internal override Action HoldPlace()
    {
        (int anchor, float anchorOffset, float pending, float lead, float cross) = (_anchor, _anchorOffset, _pendingDelta, _lead, _crossOffset);
        (int reveal, bool placed, Point? first) = (_revealIndex, _placed, _firstOffset);
        uint before = _pass;
        _onTrial = true;
        return () =>
        {
            _onTrial = false;
            if (_pass == before)
                return; // Not measured, so nothing changed.
            (_anchor, _anchorOffset, _pendingDelta, _lead, _crossOffset) = (anchor, anchorOffset, pending, lead, cross);
            (_revealIndex, _placed, _firstOffset) = (reveal, placed, first);
            InvalidateLayout();
        };
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        // A bar beside the content (ScrollBarMode.AlwaysBeside) takes its space across the list while the items
        // overflow. Measure with the space as it was kept last time, and again if the result needs the other: the
        // decision rarely changes, so this is one pass almost always. A third pass settles on keeping the space if
        // keeping it and not keeping it each ask for the other.
        float space = BesideSpace(_vertical ? VerticalBar : HorizontalBar);
        if (space <= 0)
        {
            _besideKept = _besideKnown = false;
            Size size = MeasureFromFirstOffset(pass, constraints, padding, false);
            _firstOffset = null;
            NotifyMeasured();
            return size;
        }

        // The first guess, before anything is measured, is the estimates' own: whether the items would overflow.
        float along = _vertical ? constraints.MaxHeight : constraints.MaxWidth;
        bool beside = _besideKnown ? _besideKept : Count * Estimate > along;
        _besideKnown = true;
        for (int attempt = 0; ; attempt++)
        {
            float r = beside ? space : 0;
            Constraints inner = _vertical
                ? new Constraints(MathF.Max(0, constraints.MinWidth - r), MathF.Max(0, constraints.MaxWidth - r), constraints.MinHeight, constraints.MaxHeight)
                : new Constraints(constraints.MinWidth, constraints.MaxWidth, MathF.Max(0, constraints.MinHeight - r), MathF.Max(0, constraints.MaxHeight - r));
            Edges kept = !_vertical ? padding with { Bottom = padding.Bottom + r }
                : pass.RightToLeft ? padding with { Left = padding.Left + r } : padding with { Right = padding.Right + r };
            Size size = MeasureFromFirstOffset(pass, inner, kept, beside);
            Size viewport = ViewportSizeUntracked, content = ContentSizeUntracked;
            bool needed = _vertical ? content.Height > viewport.Height + 0.5f : content.Width > viewport.Width + 0.5f;
            if (needed == beside || attempt == 2)
            {
                _besideKept = beside;
                _firstOffset = null;
                NotifyMeasured();
                return _vertical ? new Size(size.Width + r, size.Height) : new Size(size.Width, size.Height + r);
            }

            beside = attempt == 1 || needed;
            pass.AllowRemeasure();
        }
    }

    private bool _besideKept;
    private bool _besideKnown;

    /// <summary>The space a bar beside the items took across the list at its last layout (none unless <see cref="ScrollBarMode.AlwaysBeside"/>).</summary>
    internal float KeptBesideSpace => _besideKept ? BesideSpace(_vertical ? VerticalBar : HorizontalBar) : 0;

    /// <summary>
    /// Lays the list out, the first time at the offset it was given before (<see cref="_firstOffset"/>): by the estimates,
    /// and again while the items measured there put the offset elsewhere.
    /// </summary>
    private Size MeasureFromFirstOffset(LayoutPass pass, in Constraints constraints, in Edges padding, bool beside)
    {
        if (_firstOffset is not { } first || Count == 0)
            return MeasureList(pass, constraints, padding, beside);
        const int Attempts = 4; // Ours: the second is exact for items of one size; others settle near where they were.
        float target = MathF.Max(0, _vertical ? first.Y : first.X);
        for (int attempt = 1; ; attempt++)
        {
            double estimate = Estimate;
            float along = target - _lead;
            _anchor = along <= 0 ? 0 : FindOffset(along, estimate);
            _anchorOffset = along <= 0 ? along : (float)(along - PrefixOf(_anchor, estimate));
            _pendingDelta = 0;
            _crossOffset = MathF.Max(0, _vertical ? first.X : first.Y);
            Size size = MeasureList(pass, constraints, padding, beside);
            float reached = _vertical ? CurrentOffsetUntracked.Y : CurrentOffsetUntracked.X;
            if (attempt == Attempts || MathF.Abs(reached - target) <= EdgeTolerance || (_atEnd && reached < target))
                return size;
            pass.AllowRemeasure();
        }
    }

    private Size MeasureList(LayoutPass pass, in Constraints constraints, in Edges padding, bool beside)
    {
        float viewport = _vertical ? constraints.MaxHeight : constraints.MaxWidth;
        if (!float.IsFinite(viewport))
            throw new InvalidOperationException(
                "A List needs a bounded " + (_vertical ? "height" : "width") +
                ": give it .Grow() in a " + (_vertical ? "column" : "row") + ", a fixed size, or put it where its size is limited.");

        float crossMax = _vertical ? constraints.MaxWidth : constraints.MaxHeight;
        float crossMin = _vertical ? constraints.MinWidth : constraints.MinHeight;
        _crossBounded = float.IsFinite(crossMax);
        _viewport = viewport;
        bool crossScrolls = !float.IsNaN(_crossExtent);
        if (crossScrolls)
        {
            if (!_crossBounded)
                throw new InvalidOperationException("A List that scrolls across its axis needs a bounded " + (_vertical ? "width" : "height") + ".");
            _crossViewport = crossMax;
            _crossOffset = Math.Clamp(_crossOffset, 0, MathF.Max(0, _crossExtent - crossMax));
            if (_crossFollowers is { } followers)
            {
                foreach (ICrossScrollFollower follower in followers)
                    follower.OnCrossWindow(_crossOffset, _crossViewport);
            }
        }
        else
        {
            _crossViewport = crossMax;
            _crossOffset = 0;
        }

        uint stamp = ++_pass;
        _placesStale = false;
        bool rtl = pass.RightToLeft;
        int count = Count;
        int created = 0;

        float crossSize = _crossBounded ? crossMax : 0;
        float lead = MeasureEdge(pass, _header, crossMax);
        if (lead != _lead && _anchor == 0 && _anchorOffset == -_lead)
            _anchorOffset = -lead; // At the very top the list stays at the header's top.
        _lead = lead;
        _tail = MeasureEdge(pass, _footer, crossMax);
        int first = 0;
        int last = -1;
        float end = 0;
        if (_slidePending && (_revealIndex >= 0 || _pendingDelta != 0))
            StopSlide(); // The list scrolls as well: how far an item moved says nothing.

        if (count > 0)
        {
            double estimate = Estimate;
            int a = Math.Clamp(_anchor, 0, count - 1);
            float o = _anchorOffset + _pendingDelta;
            _pendingDelta = 0;

            bool revealing = _revealIndex >= 0 && _revealIndex < count;
            if (revealing)
            {
                a = _revealIndex;
                o = _revealStart;
            }
            else
            {
                // Move the anchor over items whose extent is known, without creating them.
                while (o > 0 && a < count - 1)
                {
                    float extent = ExtentOf(a, estimate) + Gap;
                    if (o < extent)
                        break;
                    o -= extent;
                    a++;
                }

                // Far above the viewport: walk back over estimates; nothing there is on screen yet.
                while (o < 0 && a > 0 && -o >= viewport + _overscan)
                {
                    a--;
                    o += ExtentOf(a, estimate) + Gap;
                }

                if (a == 0 && o < -_lead)
                    o = -_lead;
            }

            // The anchor first, so that a reveal can align it by its real extent.
            Item anchorItem = Materialize(a, stamp, ref created);
            float anchorExtent = MeasureItem(pass, anchorItem, crossMax);
            if (revealing)
            {
                float minStart = 0;
                if (_hasStickyHeaders && _revealAlignment is ScrollAlignment.Start or ScrollAlignment.Center && !IsHeaderAt(a))
                {
                    int prevHeader = FindPrevHeader(a - 1);
                    if (prevHeader >= 0)
                    {
                        Item headerItem = Materialize(prevHeader, stamp, ref created);
                        float headerExtent = MeasureItem(pass, headerItem, crossMax);
                        if (headerItem.Node.IsVisible && headerExtent < viewport)
                            minStart = headerExtent;
                    }
                }

                float length = float.IsNaN(_revealLength) ? anchorExtent : _revealLength;
                float place = float.IsNaN(_revealPosition) ? _revealStart : _revealPosition * anchorExtent;
                o = _revealAlignment switch
                {
                    ScrollAlignment.End => place + length + (_revealsTail ? _tail : 0) - viewport,
                    ScrollAlignment.Center => place + (length / 2) - ((minStart + viewport) / 2),
                    _ => place - minStart,
                };
                _placed = !float.IsNaN(_revealPosition);
                if (!_placed)
                    _revealIndex = -1;
            }

            anchorItem.Start = -o;
            first = a;
            last = a;
            end = -o + anchorExtent;

            FillForward(pass, ref last, ref end, viewport, crossMax, stamp, ref created);

            // Never leave space after the last item while there is content before the first.
            if (last == count - 1 && end + _tail < viewport)
            {
                float shift = viewport - _tail - end;
                ShiftRange(first, last, shift);
                end += shift;
            }

            float start = FindItem(first)!.Start;
            while (first > 0 && start > -_overscan)
            {
                first--;
                Item item = Materialize(first, stamp, ref created);
                float extent = MeasureItem(pass, item, crossMax);
                start -= Gap + extent;
                item.Start = start;
            }

            // Never leave space before the first item, but the header's.
            if (first == 0 && start > _lead)
            {
                ShiftRange(first, last, _lead - start);
                end -= start - _lead;
                FillForward(pass, ref last, ref end, viewport, crossMax, stamp, ref created);
            }

            // Re-anchor on the first visible item, and find the last.
            _anchor = last;
            _anchorOffset = -FindItem(last)!.Start;
            int lastVisible = last;
            for (int i = last; i > first; i--)
            {
                if (FindItem(i)!.Start < viewport)
                    break;
                lastVisible = i - 1;
            }

            Set(ref _lastVisible, lastVisible);
            for (int i = first; i <= last; i++)
            {
                Item item = FindItem(i)!;
                if (item.Start + item.Extent > 0 || i == last)
                {
                    _anchor = i;
                    _anchorOffset = -item.Start;
                    break;
                }
            }

            _atStart = _anchor == 0 && _anchorOffset <= 0.01f - _lead;
            _atEnd = last == count - 1 && end + _tail <= viewport + 0.01f;
        }
        else
        {
            _anchor = 0;
            _anchorOffset = 0;
            _atStart = _atEnd = true;
            Set(ref _lastVisible, -1);
        }

        int pinnedIndex = -1;
        Item? pinnedItem = null;
        float pinnedStart = 0;
        float pinnedBottom = 0;
        float pinnedFlowStart = float.NaN;
        if (_hasStickyHeaders && count > 0)
        {
            Item anchorItem = FindItem(_anchor)!;
            pinnedIndex = IsHeaderAt(_anchor) && anchorItem.Start <= 0
                ? _anchor
                : FindPrevHeader(_anchor - 1);
            if (pinnedIndex >= 0)
            {
                pinnedFlowStart = pinnedIndex >= first && pinnedIndex <= last ? FindItem(pinnedIndex)!.Start : float.NaN;
                pinnedItem = Materialize(pinnedIndex, stamp, ref created);
                float pinnedExtent = MeasureItem(pass, pinnedItem, crossMax);
                int nextHeader = FindNextHeader(pinnedIndex);
                if (nextHeader >= 0 && nextHeader <= last && FindItem(nextHeader) is { } nextItem && nextItem.Stamp == stamp)
                    pinnedStart = MathF.Min(0, nextItem.Start - pinnedExtent);
                pinnedBottom = pinnedItem.Node.IsVisible ? MathF.Max(0, pinnedStart + pinnedExtent) : 0;
            }
        }

        // Items outside the range go, except the one holding focus.
        int destroyed = 0;
        Node? focused = Host?.FocusedNode;
        for (int k = _items.Count - 1; k >= 0; k--)
        {
            Item item = _items[k];
            if (item.Stamp == stamp)
                continue;
            if (focused is not null && item.Node.IsAncestorOrSelf(focused) && item.Index < count)
            {
                MeasureItem(pass, item, crossMax);
                item.Start = EstimatedStart(item.Index);
                continue;
            }

            Destroy(k);
            destroyed++;
        }

        LastCreated = created;
        LastDestroyed = destroyed;
        // Before pinning moves an item from its place in the flow.
        Item? wasPinned = _pinnedItem;
        _pinnedItem = pinnedItem;
        BeginSlide();
        if (_hasAdded)
        {
            Array.Clear(_added);
            _hasAdded = false;
        }

        if (!_crossBounded)
        {
            foreach (Item item in _items)
                crossSize = MathF.Max(crossSize, CrossOf(item.Node.Size));
            if (_header is { IsVisible: true })
                crossSize = MathF.Max(crossSize, CrossOf(_header.Size));
            if (_footer is { IsVisible: true })
                crossSize = MathF.Max(crossSize, CrossOf(_footer.Size));
            crossSize = MathF.Max(crossSize, crossMin);
        }

        // Where the header goes, from the first item's place in the flow, before pinning moves that item.
        float headerStart = count == 0 ? 0 : (first == 0 ? FindItem(0)!.Start : EstimatedStart(0)) - _lead;
        if (pinnedItem is not null)
            pinnedItem.Start = pinnedStart;

        // Physical positions.
        _rtl = rtl;
        PlaceItems(rtl, crossSize, padding);
        PlaceEdge(_header, headerStart, rtl, crossSize, padding);
        PlaceEdge(_footer, count > 0 ? (last == count - 1 ? end : EstimatedStart(count) - Gap) : _lead, rtl, crossSize, padding);
        if (_overlay is not null)
        {
            _overlay.Measure(pass, Constraints.Tight(_vertical ? new Size(crossSize, viewport) : new Size(viewport, crossSize)));
            _overlay.SetPosition(new Point(padding.Left, padding.Top));
        }

        // Tracked metrics, from the estimates; consistent with the edges actually reached.
        Size viewportSize = _vertical ? new Size(crossSize, viewport) : new Size(viewport, crossSize);
        float offset = 0;
        float total = 0;
        if (count > 0)
        {
            double estimate = Estimate;
            offset = _atStart ? 0 : (float)(PrefixOf(_anchor, estimate) + _anchorOffset + _lead);
            if (_atStart && _atEnd)
            {
                // Everything is materialised and fits: the content is exactly what was laid out.
                total = MathF.Max(0, end + _tail);
            }
            else if (_atEnd)
            {
                // The estimates may disagree with the end actually reached; the end wins.
                total = offset + viewport;
            }
            else
            {
                // More is known to follow, so the content reaches past the viewport whatever the estimates say.
                total = MathF.Max((float)(PrefixOf(count, estimate) - Gap + _lead + _tail), offset + viewport + 1);
            }
        }
        else
        {
            total = MathF.Min(viewport, _lead + _tail);
        }

        float crossContent = crossScrolls ? MathF.Max(_crossExtent, crossSize) : crossSize;
        Point offsetPoint = _vertical ? new Point(_crossOffset, offset) : new Point(offset, _crossOffset);
        Size contentSize = _vertical ? new Size(crossContent, MathF.Max(total, 0)) : new Size(MathF.Max(total, 0), crossContent);
        SetMetrics(offsetPoint, viewportSize, contentSize);
        Set(ref _firstVisible, count > 0 ? _anchor : 0);
        if (!ReferenceEquals(wasPinned, pinnedItem) || _pinnedStart != pinnedStart || _pinnedBottom != pinnedBottom)
            InvalidatePaint();
        _crossSize = crossSize;
        _pinnedStart = pinnedStart;
        _pinnedBottom = pinnedBottom;
        _pinnedFlowStart = pinnedFlowStart;
        Set(ref _pinnedIndex, pinnedIndex);
        LayoutBars(pass, new Size(viewportSize.Width + padding.Horizontal, viewportSize.Height + padding.Vertical), _vertical && beside, !_vertical && beside);
        _padding = padding;
        if (!_placed || _revealIndex < 0 || _placeDelta == 0)
            return viewportSize;

        // Scrolled after the place was asked for: on from where the list came to, as if a frame had passed in between.
        int held = _revealIndex;
        _revealIndex = -1;
        _pendingDelta = _placeDelta;
        pass.AllowRemeasure();
        viewportSize = MeasureList(pass, constraints, padding, beside);
        if (_placed)
            _revealIndex = held;
        return viewportSize;
    }

    private Edges _padding;

    /// <inheritdoc/>
    protected override Point ViewportOrigin => new(_padding.Left, _padding.Top);

    private Rect ContentViewportRect() => _vertical
        ? new Rect(_padding.Left, _padding.Top, _crossSize, _viewport)
        : new Rect(_padding.Left, _padding.Top, _viewport, _crossSize);

    private Rect BodyClipRect(in Rect viewportRect)
    {
        if (_pinnedBottom <= 0)
            return viewportRect;
        if (_vertical)
            return new Rect(viewportRect.X, viewportRect.Y + _pinnedBottom, viewportRect.Width, MathF.Max(0, viewportRect.Height - _pinnedBottom));
        float remaining = MathF.Max(0, viewportRect.Width - _pinnedBottom);
        return IsRightToLeft
            ? new Rect(viewportRect.X, viewportRect.Y, remaining, viewportRect.Height)
            : new Rect(viewportRect.X + _pinnedBottom, viewportRect.Y, remaining, viewportRect.Height);
    }

    private CornerRadii ClipRadiiFor(in Rect sub, in CornerRadii radii)
    {
        if (radii == default)
            return default;
        Size size = Size;
        bool left = sub.X <= 0;
        bool top = sub.Y <= 0;
        bool right = sub.Right >= size.Width;
        bool bottom = sub.Bottom >= size.Height;
        return new CornerRadii(
            top && left ? radii.TopLeft : 0,
            top && right ? radii.TopRight : 0,
            bottom && right ? radii.BottomRight : 0,
            bottom && left ? radii.BottomLeft : 0);
    }

    private static bool Contains(in Rect rect, float x, float y) =>
        x >= rect.X && y >= rect.Y && x < rect.Right && y < rect.Bottom;

    /// <inheritdoc/>
    protected internal override void PaintChildren(PaintContext context)
    {
        ReleasePlace();
        bool shifted = IsOverscrolled;
        if (!_hasStickyHeaders)
        {
            if (shifted)
                PaintShifted(context);
            else
                base.PaintChildren(context);
            return;
        }

        ReadOnlySpan<Node> children = Children;
        int itemCount = _items.Count;
        Node? pinnedNode = _pinnedItem?.Node;
        Rect viewportRect = ContentViewportRect();
        Rect bodyRect = BodyClipRect(viewportRect);
        CornerRadii outerRadii = StyleDataOrNull is { } style ? style.Current.RadiiFor(IsRightToLeft) : default;
        bool needViewportClip = !ClipsContent || viewportRect.X > 0 || viewportRect.Y > 0 ||
            viewportRect.Right < Size.Width || viewportRect.Bottom < Size.Height;
        bool needBodyClip = needViewportClip || _pinnedBottom > 0;
        if (!needBodyClip && pinnedNode is null)
        {
            if (shifted)
                PaintShifted(context);
            else
                base.PaintChildren(context);
            return;
        }

        bool bodyClipped = false;
        bool paintBody = true;
        if (needBodyClip)
        {
            bodyClipped = context.PushClip(bodyRect, ClipRadiiFor(bodyRect, outerRadii));
            paintBody = bodyClipped;
        }

        if (paintBody)
        {
            // Inside the clip, which stays on the viewport while the items are pulled past an edge.
            PaintContext.TransformState body = shifted ? PushOverscroll(context) : default;
            for (int i = 0; i < itemCount; i++)
            {
                Node child = children[i];
                if (child != pinnedNode)
                    child.PaintTree(context);
            }

            for (int i = itemCount; i < children.Length; i++)
            {
                Node child = children[i];
                if (MovesWithItems(child))
                    child.PaintTree(context);
            }

            if (shifted)
                context.PopTransform(body);
            if (bodyClipped)
                context.PopClip();
        }

        if (pinnedNode is not null)
        {
            if (needViewportClip)
            {
                if (context.PushClip(viewportRect, ClipRadiiFor(viewportRect, outerRadii)))
                {
                    PaintPinned(context, pinnedNode, shifted);
                    context.PopClip();
                }
            }
            else
            {
                PaintPinned(context, pinnedNode, shifted);
            }
        }

        for (int i = itemCount; i < children.Length; i++)
        {
            Node child = children[i];
            if (!MovesWithItems(child))
                child.PaintTree(context);
        }
    }

    /// <summary>Paints the items pulled past an edge (<see cref="Scroller.OverscrollMap"/>), and the bars where they are.</summary>
    private void PaintShifted(PaintContext context)
    {
        ReadOnlySpan<Node> children = Children;
        int itemCount = _items.Count;
        PaintContext.TransformState saved = PushOverscroll(context);
        for (int i = 0; i < itemCount; i++)
            children[i].PaintTree(context);
        for (int i = itemCount; i < children.Length; i++)
        {
            if (MovesWithItems(children[i]))
                children[i].PaintTree(context);
        }

        context.PopTransform(saved);
        for (int i = itemCount; i < children.Length; i++)
        {
            if (!MovesWithItems(children[i]))
                children[i].PaintTree(context);
        }
    }

    // Pulled past the start, the header moves with the items; past the end, it stays pinned over the body's clip.
    private void PaintPinned(PaintContext context, Node pinnedNode, bool shifted)
    {
        if (!shifted || !PulledPastStart)
        {
            pinnedNode.PaintTree(context);
            return;
        }

        PaintContext.TransformState saved = PushOverscroll(context);
        pinnedNode.PaintTree(context);
        context.PopTransform(saved);
    }

    /// <inheritdoc/>
    protected internal override Node? HitTestChildren(float lx, float ly)
    {
        if (!_hasStickyHeaders && !IsOverscrolled)
            return base.HitTestChildren(lx, ly);

        ReadOnlySpan<Node> children = Children;
        int itemCount = _items.Count;

        for (int i = children.Length - 1; i >= itemCount; i--)
        {
            if (!MovesWithItems(children[i]) && children[i].HitTest(lx, ly) is { } barHit)
                return barHit;
        }

        // The clips stay on the viewport; what they show is pulled past an edge.
        Point pulled = FromOverscroll(lx, ly);
        float sx = pulled.X;
        float sy = pulled.Y;
        if (!_hasStickyHeaders)
        {
            for (int i = itemCount - 1; i >= 0; i--)
            {
                if (children[i].HitTest(sx, sy) is { } shiftedHit)
                    return shiftedHit;
            }

            return HitTestEdges(sx, sy);
        }

        Rect viewportRect = ContentViewportRect();
        Node? pinnedNode = _pinnedItem?.Node;
        if (pinnedNode is not null && Contains(viewportRect, lx, ly))
        {
            if ((PulledPastStart ? pinnedNode.HitTest(sx, sy) : pinnedNode.HitTest(lx, ly)) is { } headerHit)
                return headerHit;
        }

        Rect bodyRect = BodyClipRect(viewportRect);
        if (Contains(bodyRect, lx, ly))
        {
            for (int i = itemCount - 1; i >= 0; i--)
            {
                Node child = children[i];
                if (child == pinnedNode)
                    continue;
                if (child.HitTest(sx, sy) is { } itemHit)
                    return itemHit;
            }

            return HitTestEdges(sx, sy);
        }

        return null;
    }

    /// <summary>
    /// Places the materialised items at their physical positions: along the axis from their starts, across it aligned,
    /// or moved by the cross offset when the list scrolls across and the item does not follow the cross axis itself.
    /// </summary>
    private void PlaceItems(bool rtl, float crossSize, in Edges padding)
    {
        bool crossScrolls = !float.IsNaN(_crossExtent);
        float remaining = _slide?.Remaining ?? 0;
        foreach (Item item in _items)
        {
            float start = item.Start + (item == _pinnedItem ? 0 : item.Slide * remaining);
            Size size = item.Node.Size;
            Align alignment = (_vertical ? item.Node.HorizontalSelfAlignment : item.Node.VerticalSelfAlignment) ?? _alignItems;
            float across = LinearLayout.AlignOffset(alignment, crossSize, CrossOf(size));
            if (crossScrolls && item.Node is not ICrossScrollFollower)
                across = -_crossOffset;
            if (_vertical)
            {
                float x = rtl ? crossSize - across - size.Width : across;
                item.Node.SetPosition(new Point(padding.Left + x, padding.Top + start));
            }
            else
            {
                float x = rtl ? _viewport - start - size.Width : start;
                item.Node.SetPosition(new Point(padding.Left + x, padding.Top + across));
            }
        }
    }

    private void FillForward(LayoutPass pass, ref int last, ref float end, float viewport, float crossMax, uint stamp, ref int created)
    {
        int count = Count;
        while (last < count - 1 && end + Gap < viewport + _overscan)
        {
            last++;
            Item item = Materialize(last, stamp, ref created);
            float extent = MeasureItem(pass, item, crossMax);
            item.Start = end + Gap;
            end = item.Start + extent;
        }
    }

    private void ShiftRange(int first, int last, float shift)
    {
        for (int i = first; i <= last; i++)
            FindItem(i)!.Start += shift;
    }

    /// <summary>Where an item off the materialised range would start in the viewport, by the estimates.</summary>
    private float EstimatedStart(int index)
    {
        double estimate = Estimate;
        return (float)(PrefixOf(index, estimate) - PrefixOf(_anchor, estimate) - _anchorOffset);
    }

    // The gap and the fixed extent on the window's device pixel grid, as every item's measured extent is, so that items
    // that touch in layout touch on screen.
    private float Gap => LayoutGrid.Round(_gap);

    private float Fixed => LayoutGrid.Round(_fixed);

    private double Estimate => !float.IsNaN(_fixed) ? Fixed : _extents.MeasuredCount > 0 ? _extents.MeasuredTotal / _extents.MeasuredCount : _estimate;

    // The extents, through the index or, on the fixed path, by arithmetic.

    private float ExtentOf(int index, double estimate) => !float.IsNaN(_fixed) ? Fixed : _extents.ExtentOrEstimate(index, (float)estimate);

    private double PrefixOf(int index, double estimate) =>
        !float.IsNaN(_fixed) ? index * ((double)Fixed + Gap) : _extents.Prefix(index, estimate, Gap);

    private int FindOffset(double offset, double estimate)
    {
        if (float.IsNaN(_fixed))
            return _extents.Find(offset, estimate, Gap);
        double step = (double)Fixed + Gap;
        return step <= 0 ? 0 : (int)Math.Clamp(Math.Floor(offset / step), 0, Math.Max(0, _count - 1));
    }

    private float MeasureItem(LayoutPass pass, Item item, float crossMax)
    {
        if (item.Measured == _pass)
            return item.Extent;
        item.Measured = _pass;
        item.Stamp = _pass;
        Node node = item.Node;
        float extent = 0;
        bool fixedExtent = !float.IsNaN(_fixed);
        if (node is ICrossScrollFollower follower)
            follower.OnCrossWindow(_crossOffset, _crossViewport);
        else if (!float.IsNaN(_crossExtent))
            crossMax = MathF.Max(_crossExtent, _crossViewport); // Scrolled across as a whole: as wide as the content.
        if (node.IsVisible)
        {
            Align alignment = (_vertical ? node.HorizontalSelfAlignment : node.VerticalSelfAlignment) ?? _alignItems;
            float crossMin = alignment == Align.Stretch && float.IsFinite(crossMax) ? crossMax : 0;
            float mainMin = fixedExtent ? Fixed : 0;
            float mainMax = fixedExtent ? Fixed : float.PositiveInfinity;
            Size size = node.Measure(pass, _vertical
                ? new Constraints(crossMin, crossMax, mainMin, mainMax)
                : new Constraints(mainMin, mainMax, crossMin, crossMax));
            extent = MainOf(size);
        }

        item.Extent = extent;
        if (!fixedExtent && !_onTrial)
            _extents.Set(item.Index, extent);
        return extent;
    }

    /// <summary>The materialised item at an index, creating it (mounted, in its own scope) if needed.</summary>
    private Item Materialize(int index, uint stamp, ref int created)
    {
        int position = Search(index);
        if (position >= 0)
        {
            Item existing = _items[position];
            existing.Stamp = stamp;
            return existing;
        }

        position = ~position;
        bool added = IsAdded(index);
        var scope = new Scope(_owner ?? Host?.RootScope, this);
        Node node;
        Scope.Activation activation = scope.Enter();
        try
        {
            node = CreateItemNode(index) ?? throw new InvalidOperationException("A List template returned null.");
            if (node.IsFragment)
            {
                var wrapper = new StackLayout();
                wrapper.Add(node);
                node = wrapper;
            }

            _itemPrepared?.Invoke(node, index);
            if (added)
                Appear(node);
        }
        finally
        {
            Scope.Exit(activation);
        }

        Item item = _pool.Count > 0 ? _pool.Pop() : new Item();
        item.Index = index;
        item.Node = node;
        item.Scope = scope;
        item.Stamp = stamp;
        item.Measured = 0;
        item.Slide = 0;
        item.Shown = float.NaN;
        if (_rebuilt is { Count: > 0 } rebuilt)
        {
            foreach ((int was, float shown) in rebuilt)
            {
                if (was == index)
                    item.Shown = shown;
            }
        }

        _items.Insert(position, item);
        InsertChild(position, node);
        if (!added)
            SkipEntrances(node); // Scrolled into view, or there from the start: no entrance, of the item or in it.
        created++;
        return item;
    }

    /// <summary>
    /// Starts the exit animation of a removed item's node, if it has one or the list moves its items: the item leaves the list's items at once (its
    /// scope is disposed, as with <c>For</c>), and the node stays, painted where it was and out of reach of input,
    /// after the scroll bars until the animation ends.
    /// </summary>
    private bool TryExit(int position)
    {
        Item item = _items[position];
        Node node = item.Node;
        if (_slidePending && !float.IsNaN(item.Shown) && InView(item.Shown, item.Extent))
            ItemTransitions.Leave(node);
        if (node.StyleDataOrNull is not { Exit: not null } || !node.TryBeginExit(_exited ??= OnExited))
            return false;
        if (item == _pinnedItem)
        {
            _pinnedItem = null;
            _pinnedBottom = 0;
            _pinnedFlowStart = float.NaN;
            InvalidatePaint();
        }
        _items.RemoveAt(position);
        item.Scope.Dispose();
        item.Node = null!;
        item.Scope = null!;
        _pool.Push(item);
        (_exiting ??= []).Add(node);

        // Moved behind the bars without unmounting it, so that the items keep the first positions of the children.
        ReadOnlySpan<Node> children = Children;
        if (_order.Length < children.Length)
            _order = new Node[Math.Max(children.Length, _order.Length * 2)];
        int k = 0;
        foreach (Node child in children)
        {
            if (child != node)
                _order[k++] = child;
        }

        _order[k++] = node;
        ReplaceChildren(new ReadOnlySpan<Node>(_order, 0, k));
        Array.Clear(_order, 0, k);
        return true;
    }

    private void OnExited(Node node)
    {
        if (_exiting is null || !_exiting.Remove(node))
            return;
        int index = IndexOfChild(node);
        if (index >= 0)
            RemoveChildAt(index);
    }

    /// <summary>The nodes of removed items still playing their exit, for tests.</summary>
    internal int ExitingCount => _exiting?.Count ?? 0;

    /// <summary>
    /// Destroys the materialised item at <paramref name="index"/>, if there is one, so that the next layout creates it
    /// again from its template, without an entrance: its key survived a source change with a different value.
    /// </summary>
    private protected void Rematerialize(int index)
    {
        int position = Search(index);
        if (position < 0)
            return;
        if (_slidePending && _items[position].Shown is var shown && !float.IsNaN(shown))
            (_rebuilt ??= []).Add((index, shown));
        Destroy(position);
        InvalidateScroll();
    }

    private void Destroy(int position)
    {
        Item item = _items[position];
        if (item == _pinnedItem)
        {
            _pinnedItem = null;
            _pinnedBottom = 0;
            _pinnedFlowStart = float.NaN;
            InvalidatePaint();
        }
        item.Scope.Dispose();
        RemoveChildAt(position); // Unmounted while still an item, so that what leaves can tell where it was.
        _items.RemoveAt(position);
        item.Node = null!;
        item.Scope = null!;
        _pool.Push(item);
    }

    /// <summary>Restores index order after a source change, in the items and in the children.</summary>
    private void SortItems()
    {
        bool moved = false;
        for (int i = 1; i < _items.Count; i++)
        {
            Item item = _items[i];
            int j = i - 1;
            while (j >= 0 && _items[j].Index > item.Index)
            {
                _items[j + 1] = _items[j];
                j--;
                moved = true;
            }

            _items[j + 1] = item;
        }

        if (!moved)
            return;

        ReadOnlySpan<Node> children = Children;
        if (_order.Length < children.Length)
            _order = new Node[Math.Max(children.Length, _order.Length * 2)];
        int k = 0;
        foreach (Item item in _items)
            _order[k++] = item.Node;
        for (int i = _items.Count; i < children.Length; i++)
            _order[k++] = children[i]; // The scroll bars stay last.
        ReplaceChildren(new ReadOnlySpan<Node>(_order, 0, k));
        Array.Clear(_order, 0, k);
    }

    private Item? FindItem(int index)
    {
        int position = Search(index);
        return position >= 0 ? _items[position] : null;
    }

    private int Search(int index)
    {
        int lo = 0;
        int hi = _items.Count - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) >> 1;
            int value = _items[mid].Index;
            if (value == index)
                return mid;
            if (value < index)
                lo = mid + 1;
            else
                hi = mid - 1;
        }

        return ~lo;
    }

    private protected void InvalidateScroll()
    {
        if (_crossBounded)
            InvalidateOwnLayout();
        else
            InvalidateLayout();
    }

    private float MainOf(Size size) => _vertical ? size.Height : size.Width;

    private float CrossOf(Size size) => _vertical ? size.Width : size.Height;

    /// <summary>One materialised item.</summary>
    private sealed class Item
    {
        public int Index;
        public Node Node = null!;
        public Scope Scope = null!;

        /// <summary>The layout pass that last kept it.</summary>
        public uint Stamp;

        /// <summary>The layout pass that last measured it.</summary>
        public uint Measured;

        public float Extent;

        /// <summary>Where it starts in the viewport along the axis, start-relative.</summary>
        public float Start;

        /// <summary>Where it was shown when the source changed, until the layout that follows; NaN otherwise.</summary>
        public float Shown = float.NaN;

        /// <summary>How far from its place it started to slide there.</summary>
        public float Slide;
    }
}

/// <summary>A <see cref="ListNode"/> over items of type <typeparamref name="T"/> keyed by <typeparamref name="TKey"/>.</summary>
/// <typeparam name="T">The item type.</typeparam>
/// <typeparam name="TKey">The key type. Keys must be unique within the sequence.</typeparam>
public sealed partial class ListNode<T, TKey> : ListNode
    where TKey : notnull
{
    private readonly Func<IEnumerable<T>> _source;
    private readonly Func<T, TKey> _key;
    private readonly Func<T, Node> _template;
    private List<T> _values = [];
    private List<T> _next = [];
    private List<int>? _replaced; // New indices whose key survived with a different value; allocated on first use.
    private Dictionary<TKey, int> _index = [];
    private Dictionary<TKey, int> _nextIndex = [];
    private int[] _sources = [];
    private Func<T, bool>? _isHeader;

    internal ListNode(Func<IEnumerable<T>> source, Func<T, TKey> key, Func<T, Node> template, Orientation orientation)
        : base(orientation)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(template);
        _source = source;
        _key = key;
        _template = template;
        new SourceComputation(this).Run();
    }

    /// <summary>The item at an index, as of the last update.</summary>
    public T this[int index] => _values[index];

    /// <summary>The index of the item with a key, or -1 if there is none.</summary>
    public int IndexOf(TKey key)
    {
        EnsureIndexValid();
        return _index.TryGetValue(key, out int index) ? index : -1;
    }

    /// <summary>Scrolls so that the item with a key is visible, aligned as asked, at the next layout.</summary>
    /// <param name="key">The item's key.</param>
    /// <param name="alignment">Where to put it.</param>
    /// <exception cref="ArgumentException">No item has the key.</exception>
    public void ScrollToItem(TKey key, ScrollAlignment alignment = ScrollAlignment.Start)
    {
        int index = IndexOf(key);
        if (index < 0)
            throw new ArgumentException("No item has the key " + key.ToString() + ".", nameof(key));
        ScrollToIndex(index, alignment);
    }

    /// <summary>
    /// Scrolls so that a place inside the item with a key is visible, aligned as asked, at the next layout, whether or not
    /// the item has been created (see <see cref="ListNode.ScrollToIndex(int, ScrollAlignment, float)"/>).
    /// </summary>
    /// <param name="key">The item's key.</param>
    /// <param name="alignment">Where to put the place. <see cref="ScrollAlignment.Nearest"/> scrolls only if it is out of view.</param>
    /// <param name="position">The place, as a fraction of the item's extent along the axis: 0 is its start and 1 its end.</param>
    /// <exception cref="ArgumentException">No item has the key.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The position is not from 0 to 1.</exception>
    public void ScrollToItem(TKey key, ScrollAlignment alignment, float position)
    {
        int index = IndexOf(key);
        if (index < 0)
            throw new ArgumentException("No item has the key " + key.ToString() + ".", nameof(key));
        ScrollToIndex(index, alignment, position);
    }

    private protected override Node CreateItemNode(int index) => _template(_values[index]);

    private protected override bool ComputeIsHeader(int index) => _isHeader!(_values[index]);

    internal void SetStickyHeaders(Func<T, bool>? isHeader)
    {
        _isHeader = isHeader;
        EnableStickyHeaders(isHeader is not null);
    }

    private void Update()
    {
        // Tracked: evaluate the source. A lazy sequence is enumerated here so that its filters are tracked.
        IEnumerable<T> values = _source();
        if (TryUpdateFromStateList(values))
            return;

        List<T> next = _next;
        next.Clear();
        // Arrays and lists are copied directly. A test for IReadOnlyList<T> would do the same for more types, but a
        // cast to that covariant interface keeps its type data for every list and array type (about 14 KB).
        if (values is T[] array)
        {
            next.AddRange(array);
        }
        else if (values is List<T> list)
        {
            next.AddRange(list);
        }
        else
        {
            foreach (T value in values)
                next.Add(value);
        }

        Computation? tracking = Computation.Current;
        Computation.Current = null;
        try
        {
            Reconcile();
        }
        finally
        {
            Computation.Current = tracking;
        }
    }

    private void Reconcile()
    {
        EnsureIndexValid();
        int count = _next.Count;
        EnsureSourcesCapacity(count);

        _nextKeys.Clear();
        _nextKeys.EnsureCapacity(count);

        Dictionary<TKey, int> nextIndex = _nextIndex;
        nextIndex.Clear();
        nextIndex.EnsureCapacity(count);
        for (int j = 0; j < count; j++)
        {
            TKey key = _key(_next[j]);
            if (!nextIndex.TryAdd(key, j))
                throw new InvalidOperationException("List received the same key twice: " + key.ToString());
            _nextKeys.Add(key);
            int old = _index.TryGetValue(key, out int at) ? at : -1;
            _sources[j] = old;
            if (old >= 0 && !EqualityComparer<T>.Default.Equals(_values[old], _next[j]))
                (_replaced ??= []).Add(j);
        }

        (_values, _next) = (_next, _values);
        (_keys, _nextKeys) = (_nextKeys, _keys);
        (_index, _nextIndex) = (_nextIndex, _index);
        _next.Clear();
        _nextKeys.Clear();
        _indexDirty = false;
        ApplySourceChange(count, new ReadOnlySpan<int>(_sources, 0, count));

        // A key that survived with a different value: its template captured the old value, so it is built again.
        if (_replaced is { Count: > 0 } replaced)
        {
            foreach (int j in replaced)
            {
                RefreshHeaderFlag(j);
                Rematerialize(j);
            }
            replaced.Clear();
        }
    }

    private sealed class SourceComputation(ListNode<T, TKey> node) : Computation
    {
        private protected override void Execute() => node.Update();
    }
}

/// <summary>
/// A node that follows a lazy list's cross axis itself (see <see cref="ListNode.ContentCrossExtent"/>): an item that creates only
/// the part of its content in view, or a header that scrolls across with the list.
/// </summary>
internal interface ICrossScrollFollower
{
    /// <summary>
    /// The visible part across the axis: <paramref name="offset"/> from the content's start edge, <paramref name="viewport"/>
    /// long. Called before an item is measured and whenever the list scrolls across; a follower that must create or
    /// destroy content invalidates its layout, one that only moves its content invalidates its paint.
    /// </summary>
    void OnCrossWindow(float offset, float viewport);
}
