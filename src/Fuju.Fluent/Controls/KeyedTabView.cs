using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

public static partial class FluentUI
{
    /// <summary>
    /// Tabs made from the application's own list: WinUI's <c>TabView</c> with an items source. The application removes a
    /// tab (its close button calls the <see cref="TabViewItem"/>'s close request), reorders the list (a tab dragged along the
    /// strip calls <paramref name="move"/>) and adds to it (the add button calls <paramref name="add"/>); the strip follows.
    /// </summary>
    /// <param name="items">The tabs' items, as <c>For</c> takes them; tracked.</param>
    /// <param name="key">Identifies an item across changes; keys must be unique.</param>
    /// <param name="tab">
/// Makes an item's tab (<see cref="TabViewItem(string, Func{Node}, Action?)"/>): once per key, and again, tracked, when what it
/// read changes or another item arrives with the same key, which updates the header's text and the close request.
/// </param>
    /// <param name="selected">The selected item's key; tracked.</param>
    /// <param name="select">Selects an item by key.</param>
    /// <param name="move">Called when a tab is dropped at another place: the item and its new index. Without it tabs cannot be dragged.</param>
    /// <param name="add">Called by the add button; without it there is none.</param>
    /// <remarks>
    /// <para>
    /// Look and keyboard as <see cref="TabView(Func{int}, Action{int}, TabViewItem[])"/>; when tabs exceed the strip width,
    /// 32 x 24 scroll buttons appear at the strip's ends (before the add button if present), scrolling 50 px per press
    /// and every 100 ms after 50 ms while held, and keeping the selected tab scrolled into view. The add button is
    /// WinUI's: 32 x 24, radius 4, a 12 px plus, the subtle fills, 3 px after the strip.
    /// </para>
    /// <para>
    /// A dragged tab follows the pointer at 80 % opacity (WinUI's reorder opacity) once it has moved twice the system's
    /// drag threshold (WinUI's <c>TabViewItem::IsOutsideDragRectangle</c>: <c>SM_CXDRAG</c> x 2), while displaced
    /// neighbouring tabs shift aside to open the target insertion slot and reset on drop or cancel.
    /// </para>
    /// <para>
    /// When the selected tab goes away, the tab at its index (or the new last one) is selected, as WinUI does. A tab's
    /// content is created when it is selected and destroyed when another is.
    /// </para>
    /// <para>
    /// Tabs can also be torn out vertically into new top-level windows with
    /// <see cref="FluentModifiers.OnTabTearOut{T, TKey}"/> or <see cref="FluentModifiers.TearOutToWindow{T, TKey}"/>.
    /// </para>
    /// <para>Not reproduced: a keyboard shortcut to move a tab (none in WinUI's sources).</para>
    /// </remarks>
    public static KeyedTabViewNode<T, TKey> TabView<T, TKey>(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, TabViewItem> tab, Func<TKey> selected,
        Action<TKey> select, Action<T, int>? move = null, Action? add = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(tab);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(select);
        return new KeyedTabViewNode<T, TKey>(items, key, tab, selected, select, move, add);
    }
}

/// <summary>The tabs made by <see cref="FluentUI.TabView{T, TKey}"/>.</summary>
public sealed partial class KeyedTabViewNode<T, TKey> : Layout
    where TKey : notnull
{
    private const float DragThreshold = 8; // 2 x 4, the drag threshold of a platform without drag and drop (the test platform's).

    private readonly Func<IEnumerable<T>> _items;
    private readonly Func<T, TKey> _key;
    private readonly Func<T, TabViewItem> _tab;
    private readonly Func<TKey> _selected;
    private readonly Action<TKey> _select;
    private readonly Action<T, int>? _move;
    private readonly List<Entry> _entries = [];
    private readonly List<Entry> _next = [];
    private readonly RowLayout _row = new();
    private readonly ScrollViewNode _scroll;
    private readonly StackLayout _back;
    private readonly StackLayout _forward;
    private readonly StackLayout? _add;
    private readonly StackLayout _content;
    private int _selectedIndex = -1;
    private readonly Signal<bool> _selectedPresent = new(false);
    private float _lastStripWidth;
    private bool _hasArranged;
    private bool _pendingScrollSelected;
    private Entry? _dragging;
    private int _dragFromIndex = -1;
    private int _dropIndex = -1;
    private Action<TabTearOutEventArgs<T>>? _tearOut;
    private Func<T, bool>? _canTearOut;
    private float _tearOutThreshold = DefaultTearOutThreshold;
    private bool _tearingOut;

    /// <summary>The default vertical distance outside the tab strip that begins tearing a tab out, in logical pixels.</summary>
    public const float DefaultTearOutThreshold = 40f;

    /// <summary>Whether a tab is currently being dragged past the tear-out threshold outside the strip.</summary>
    public bool IsTearingOut => _tearingOut;

    internal KeyedTabViewNode(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, TabViewItem> tab, Func<TKey> selected, Action<TKey> select,
        Action<T, int>? move, Action? add)
    {
        _items = items;
        _key = key;
        _tab = tab;
        _selected = selected;
        _select = select;
        _move = move;
        _scroll = UI.ScrollView(_row, ScrollAxes.Horizontal).ScrollBars(false);
        _scroll.Focusable(false);
        _back = ScrollButton(-1);
        _forward = ScrollButton(1);
        AddChild(_back);
        AddChild(_scroll);
        AddChild(_forward);
        if (add is not null)
        {
            _add = UI.Stack(UI.Icon(Glyphs.Add).Width(12).Height(12)).AlignItems(Align.Center).Width(32).Height(24)
                .Style(TabViewStyles.CloseButton).Clickable(add).Semantics(static s => s.Name(ControlStrings.Current.AddNewTab)); // Source: TabView Resources.resw, TabViewAddButtonName.
            _add.ContentPadding = default;
            AddChild(_add);
        }

        _content = new StackLayout();
        _content.Style(TabViewStyles.Content).AlignItems(Align.Stretch);
        Effect.Start(Reconcile);
        _content.Add(UI.Dynamic(() =>
        {
            // Rebuilt when the selection changes, or when the selected item comes or goes; not on other changes.
            TKey current = _selected();
            _ = _selectedPresent.Value;
            int index = IndexOf(current);
            return index < 0 ? null : Reactive.Untracked(_entries[index].Tab.Content);
        }));
        AddChild(_content);
        this.OnControlKeyDown(OnKey);
        Binding<int>.Start(this, () => IndexOf(_selected()), static (n, i) => ((KeyedTabViewNode<T, TKey>)n).OnSelected(i));
        Binding<Point>.Start(this, () => _scroll.ScrollOffset, static (n, _) => ((KeyedTabViewNode<T, TKey>)n).InvalidatePaint());
        SemanticBehaviour = this;
    }

    /// <summary>The tab headers in order, for tests and styling.</summary>
    public Node[] Headers
    {
        get
        {
            var headers = new Node[_entries.Count];
            for (int i = 0; i < headers.Length; i++)
                headers[i] = _entries[i].Header;
            return headers;
        }
    }

    /// <summary>The add button, if there is one.</summary>
    public Node? AddButton => _add;

    /// <summary>The index of the selected tab, or -1.</summary>
    public int SelectedIndex => _selectedIndex;

    internal ScrollViewNode Strip => _scroll;

    internal (Node Back, Node Forward) ScrollButtons => (_back, _forward);

    private int IndexOf(TKey key)
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i] is { } e && EqualityComparer<TKey>.Default.Equals(e.Key, key))
                return i;
        }

        return -1;
    }

    /// <summary>The items changed: headers are kept by key, created for new keys, removed for gone ones, and put in order.</summary>
    private void Reconcile()
    {
        int oldSelected = _selectedIndex;
        TKey? selectedKey = oldSelected >= 0 && oldSelected < _entries.Count ? _entries[oldSelected].Key : default;
        _next.Clear();
        foreach (T item in _items())
        {
            TKey k = _key(item);
            Entry? entry = null;
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i] is { } e && EqualityComparer<TKey>.Default.Equals(e.Key, k))
                {
                    entry = e;
                    _entries[i] = null!;
                    break;
                }
            }

            for (int i = 0; i < _next.Count; i++)
            {
                if (EqualityComparer<TKey>.Default.Equals(_next[i].Key, k))
                    throw new InvalidOperationException("TabView received the same key twice.");
            }

            if (entry is null)
                entry = NewEntryInScope(item, k);
            else
                entry.Item.Value = item; // Its header is made again from the new item.
            _next.Add(entry);
        }

        // Gone headers leave the row; the rest are put in the new order, keeping their nodes and state.
        Entry? dragging = _dragging;
        bool draggedGone = false;
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i] is { } gone)
            {
                if (gone == dragging)
                    draggedGone = true;
                gone.Dragged.Value = false;
                gone.TearingOut.Value = false;
                gone.Shift = 0;
                gone.Header.Translate(0, 0);
                _row.Detach(gone.Header);
                gone.Scope?.Dispose(); // Its bindings stop with it.
            }
        }

        _entries.Clear();
        _entries.AddRange(_next);
        var order = new Node[_entries.Count];
        for (int i = 0; i < order.Length; i++)
            order[i] = _entries[i].Header;
        _row.ReplaceChildren(order);
        if (draggedGone)
        {
            _dragging = null;
            _dragFromIndex = -1;
            _dropIndex = -1;
            _tearingOut = false;
            ResetSiblingShifts();
        }
        else if (_dragging is not null)
        {
            _dragFromIndex = _entries.IndexOf(_dragging);
            if (_dragFromIndex < 0 || _entries.Count == 0)
            {
                _dragging = null;
                _dragFromIndex = -1;
                _dropIndex = -1;
                _tearingOut = false;
            }
            else if (_tearingOut)
            {
                ResetSiblingShifts();
            }
            else
            {
                _dropIndex = Math.Clamp(_dropIndex, 0, _entries.Count - 1);
                UpdateSiblingShifts(_dragFromIndex, _dropIndex);
            }
        }

        // The selected tab's index follows the changes before it (the binding updates it only when the key changes).
        TKey currentSelected = Reactive.Untracked(_selected);
        _selectedIndex = IndexOf(currentSelected);
        _selectedPresent.Value = _selectedIndex >= 0;
        if (_selectedIndex >= 0 && (_selectedIndex != oldSelected || selectedKey is null || !EqualityComparer<TKey>.Default.Equals(selectedKey, _entries[_selectedIndex].Key)))
            _pendingScrollSelected = true;
        _next.Clear();
        InvalidateLayout();
        InvalidatePaint();

        // The selected tab went away: WinUI selects the one at its index, or the new last one.
        if (oldSelected >= 0 && selectedKey is not null && IndexOf(selectedKey) < 0 && _entries.Count > 0)
        {
            TKey replacement = _entries[Math.Min(oldSelected, _entries.Count - 1)].Key;
            _select(replacement);
        }
    }

    /// <summary>A new tab, built in a scope of its own (as <c>For</c> gives each item), disposed when the tab goes.</summary>
    private Entry NewEntryInScope(T item, TKey k)
    {
        var scope = new Scope(Scope.Current);
        try
        {
            Entry entry = scope.Run(() => Reactive.Untracked(() => NewEntry(item, k)));
            entry.Scope = scope;
            return entry;
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }

    private Entry NewEntry(T item, TKey k)
    {
        var entry = new Entry(k, item);
        // The template runs here, tracked: again when what it read changes or the key's item is replaced.
        TextNode text = UI.Text(() => (entry.Tab = _tab(entry.Item.Value!) ?? throw new InvalidOperationException("A tab template returned null.")).Header);
        TabViewItem tab = entry.Tab;
        text.FontSize(12).FontWeight(() => EqualityComparer<TKey>.Default.Equals(_selected(), k) ? 600 : 400).MaxLines(1);
        RowLayout header = UI.Row(text.Grow()).AlignItems(Align.Center).MinHeight(TabViewNode.TabHeight);
        header.Padding(start: 8, top: 3, end: tab.OnClose is null ? 8 : 4, bottom: 3)
            .Style(TabViewStyles.Header)
            .Style(() => EqualityComparer<TKey>.Default.Equals(_selected(), k) ? TabViewStyles.SelectedHeader : TabViewStyles.UnselectedHeader)
            .Selectable(() => EqualityComparer<TKey>.Default.Equals(_selected(), k), () => _select(k), enterSelects: true)
            .Role(SemanticRole.Tab)
            .TabStop(() => EqualityComparer<TKey>.Default.Equals(_selected(), k));
        header.BorderWidths = new Insets(1, 1, 1, 0);
        header.Opacity(() => entry.TearingOut.Value ? 0.55f : (_move is not null && entry.Dragged.Value ? 0.8f : 1f));
        if (tab.OnClose is { } close)
        {
            StackLayout button = UI.Stack(UI.Icon(Glyphs.Clear).Width(12).Height(12)).AlignItems(Align.Center).Width(32).Height(24)
                .Style(TabViewStyles.CloseButton).Clickable(() => (entry.Tab.OnClose ?? close)()).Focusable(false).Semantics(static s => s.Name(ControlStrings.Current.CloseTab));
            button.ContentPadding = default;
            header.Add(UI.Stack(button).Padding(start: 4));
        }

        if (_move is not null || _tearOut is not null)
        {
            entry.HasDrag = true;
            header.Draggable(e => OnDrag(entry, e), DragThreshold, systemMultiple: 2, pointers: DragPointers.Mouse | DragPointers.Pen | DragPointers.HeldTouch);
        }

        header.AddInteractionFollower(this);
        entry.Header = header;
        return entry;
    }

    internal void ConfigureTearOut(Action<TabTearOutEventArgs<T>> handler, Func<T, bool>? canTearOut, float threshold)
    {
        if (float.IsNaN(threshold) || threshold < 0f)
            throw new ArgumentOutOfRangeException(nameof(threshold), "Tear-out threshold must be non-negative.");
        _tearOut = handler;
        _canTearOut = canTearOut;
        _tearOutThreshold = threshold;
        for (int i = 0; i < _entries.Count; i++)
        {
            Entry entry = _entries[i];
            if (!entry.HasDrag)
            {
                entry.HasDrag = true;
                entry.Header.Draggable(e => OnDrag(entry, e), DragThreshold, systemMultiple: 2, pointers: DragPointers.Mouse | DragPointers.Pen | DragPointers.HeldTouch);
            }
        }
    }

    private StackLayout ScrollButton(int direction)
    {
        // Source: microsoft-ui-xaml TabView.xaml, ScrollDecreaseButton / ScrollIncreaseButton (32 x 24, CaretStart / CaretEnd, Delay 50 ms, Interval 100 ms).
        Node glyph = UI.Icon(direction < 0 ? Glyphs.CaretStart : Glyphs.CaretEnd).Width(14).Height(14);
        StackLayout button = UI.Stack(glyph).AlignItems(Align.Center).Width(32).Height(24)
            .Style(TabViewStyles.ScrollButton)
            .Repeating(() => _scroll.ScrollBy(direction * TabViewNode.ScrollStep, 0, animate: true), 50, 100)
            .Focusable(false)
            .Semantics(direction < 0
                ? static s => s.Name(ControlStrings.Current.ScrollTabListBackward) // Source: TabView Resources.resw, TabViewScrollDecreaseButtonTooltip.
                : static s => s.Name(ControlStrings.Current.ScrollTabListForward)) // Source: TabView Resources.resw, TabViewScrollIncreaseButtonTooltip.
            .Visible(() => _scroll.MaxScrollOffset.X > 0.5f);
        return button;
    }

    /// <inheritdoc/>
    protected override void OnStateSourceChanged() => InvalidatePaint();

    private void OnSelected(int index)
    {
        _selectedIndex = index;
        if (index >= 0 && index < _entries.Count)
        {
            Node header = _entries[index].Header;
            if (!_hasArranged)
                _pendingScrollSelected = true;
            else
                _scroll.ScrollIntoView(header);
        }

        InvalidatePaint();
    }

    private void OnDrag(Entry entry, DragEventArgs e)
    {
        switch (e.Phase)
        {
            case DragPhase.Started:
                _dragging = entry;
                _dragFromIndex = _entries.IndexOf(entry);
                entry.Dragged.Value = true;
                UpdateDrag(entry, e);
                break;
            case DragPhase.Moved:
                if (_dragging == entry)
                    UpdateDrag(entry, e);
                break;
            case DragPhase.Ended:
            {
                bool wasTearingOut = _tearingOut;
                T? item = entry.Item.Value;
                TabViewItem tab = entry.Tab;
                int from = _entries.IndexOf(entry);
                int to = DropIndex(e.WindowPosition.X);
                Point startLocal = e.StartPosition;
                Point windowPos = e.WindowPosition;
                WindowHost? host = WindowHost;
                EndDrag();

                if (wasTearingOut && _tearOut is not null && item is not null && host is not null)
                {
                    Point origin = host.Window.Position;
                    Point screenPos = new(origin.X + windowPos.X - startLocal.X, origin.Y + windowPos.Y - startLocal.Y);
                    _tearOut(new TabTearOutEventArgs<T>(item, tab, windowPos, screenPos, host));
                }
                else if (!wasTearingOut && _move is not null && from >= 0 && to >= 0 && to != from && item is not null)
                {
                    _move(item, to);
                }

                break;
            }
            case DragPhase.Cancelled:
                EndDrag();
                break;
        }
    }

    private void UpdateDrag(Entry entry, DragEventArgs e)
    {
        Rect strip = _scroll.BoundsInWindow;
        float outsideY = e.WindowPosition.Y < strip.Y
            ? strip.Y - e.WindowPosition.Y
            : (e.WindowPosition.Y > strip.Bottom ? e.WindowPosition.Y - strip.Bottom : 0f);
        bool canTear = _tearOut is not null && entry.Item.Value is { } item && (_canTearOut is null || _canTearOut(item));
        bool tearingOut = canTear && outsideY >= _tearOutThreshold;

        int from = _entries.IndexOf(entry);
        _dragFromIndex = from;

        if (tearingOut)
        {
            bool changed = !_tearingOut;
            _tearingOut = true;
            entry.TearingOut.Value = true;
            entry.Header.Translate(e.Total.X, e.Total.Y);
            if (changed)
            {
                ResetSiblingShifts();
                _dropIndex = from;
                InvalidatePaint();
            }

            return;
        }

        if (_tearingOut)
        {
            _tearingOut = false;
            entry.TearingOut.Value = false;
            InvalidatePaint();
        }

        if (_move is null)
        {
            entry.Header.Translate(0, 0);
            _dropIndex = from;
            return;
        }

        entry.Header.Translate(e.Total.X, 0);
        int to = DropIndex(e.WindowPosition.X);
        bool slotChanged = to != _dropIndex;
        _dropIndex = to;
        UpdateSiblingShifts(from, to);
        if (slotChanged || (_selectedIndex >= 0 && _selectedIndex < _entries.Count && _entries[_selectedIndex] == entry))
            InvalidatePaint();
    }

    private void ResetSiblingShifts()
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i] is { } entry && entry.Shift != 0)
            {
                entry.Shift = 0;
                entry.Header.Translate(0, 0);
            }
        }
    }

    private void UpdateSiblingShifts(int from, int to)
    {
        if (from < 0 || to < 0)
            return;
        float draggedWidth = _entries[from].Header.Bounds.Size.Width;
        float dir = IsRightToLeft ? -1f : 1f;
        for (int i = 0; i < _entries.Count; i++)
        {
            if (i == from)
                continue;
            Entry entry = _entries[i];
            float shift = 0;
            if (to > from && i > from && i <= to)
                shift = -draggedWidth * dir;
            else if (to < from && i >= to && i < from)
                shift = draggedWidth * dir;

            if (shift != entry.Shift)
            {
                entry.Shift = shift;
                entry.Header.Translate(shift, 0);
            }
        }
    }

    private void EndDrag()
    {
        if (_dragging is { } dragged)
        {
            dragged.Header.Translate(0, 0);
            dragged.Dragged.Value = false;
            dragged.TearingOut.Value = false;
            dragged.Shift = 0;
        }

        _dragging = null;
        _dragFromIndex = -1;
        _dropIndex = -1;
        _tearingOut = false;
        ResetSiblingShifts();
        InvalidatePaint();
    }

    /// <summary>The index a dragged tab would be dropped at: the one whose header the pointer is over, by halves.</summary>
    private int DropIndex(float windowX)
    {
        if (_entries.Count == 0)
            return -1;
        float x = windowX;
        for (Node? n = _row; n is not null; n = n.Parent)
            x -= n.Bounds.Origin.X;
        // The header under the pointer (positions are physical, so this holds mirrored too), else the nearer end.
        int nearest = 0;
        float best = float.MaxValue;
        for (int i = 0; i < _entries.Count; i++)
        {
            Node h = _entries[i].Header;
            if (x >= h.Bounds.Origin.X && x < h.Bounds.Origin.X + h.Bounds.Size.Width)
                return i;
            float distance = Math.Min(Math.Abs(x - h.Bounds.Origin.X), Math.Abs(x - (h.Bounds.Origin.X + h.Bounds.Size.Width)));
            if (distance < best)
            {
                best = distance;
                nearest = i;
            }
        }

        return nearest;
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        float width = constraints.HasBoundedWidth ? constraints.MaxWidth : 600;
        float height = constraints.HasBoundedHeight ? constraints.MaxHeight : 300;
        float addWidth = _add is null ? 0 : 3 + 32 + 8;
        int count = Math.Max(1, _entries.Count);
        float available = MathF.Max(0, width - 8 - addWidth);
        float tabWidth = Math.Clamp(children.Grid.RoundDown(available / count), 100, 240); // On the grid, so that the tabs still fit.
        for (int i = 0; i < _entries.Count; i++)
            _entries[i].Header.FixedWidth = tabWidth;
        bool overflow = _entries.Count > 0 && (tabWidth * _entries.Count) > available + 0.5f;
        float buttons = overflow ? 43 : 0; // Each scroll button's container: 32 plus 8 and 3 of padding.
        float stripWidth = overflow
            ? MathF.Max(0, available - (2 * buttons))
            : Math.Min(available, tabWidth * _entries.Count);
        float stripStart = 4 + buttons;
        float strip = TabViewNode.StripTop + TabViewNode.TabHeight;
        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            Node node = child.Node;
            if (node == _scroll)
            {
                child.Measure(Constraints.Tight(new Size(stripWidth, TabViewNode.TabHeight)));
                child.Place(stripStart, TabViewNode.StripTop); // Arranged left to right; the container mirrors it.
            }
            else if (node == _back || node == _forward)
            {
                child.Measure(new Constraints(0, 32, 0, 24));
                float x = node == _back ? 8 : stripStart + stripWidth + 4 + 3;
                child.Place(x, strip - 3 - 24);
            }
            else if (node == _add)
            {
                child.Measure(new Constraints(0, 32, 0, 24));
                float x = overflow
                    ? stripStart + stripWidth + 4 + 3 + 32 + 8 + 3
                    : stripStart + stripWidth + 3;
                child.Place(x, strip - 3 - 24);
            }
            else
            {
                child.Measure(Constraints.Tight(new Size(width, MathF.Max(0, height - strip))));
                child.Place(0, strip);
            }
        }

        bool stripShrank = _hasArranged && stripWidth < _lastStripWidth - 0.5f;
        _lastStripWidth = stripWidth;
        _hasArranged = true;
        if ((stripShrank || _pendingScrollSelected) && _selectedIndex >= 0 && _selectedIndex < _entries.Count)
        {
            _pendingScrollSelected = false;
            _scroll.ScrollIntoView(_entries[_selectedIndex].Header);
        }
        else
        {
            _pendingScrollSelected = false;
        }

        if (_dragging is not null && _dragFromIndex >= 0 && _dropIndex >= 0)
            UpdateSiblingShifts(_dragFromIndex, _dropIndex);

        return constraints.Constrain(new Size(width, height));
    }

    private bool TryGetSelectedBounds(out float left, out float right)
    {
        if (_selectedIndex < 0 || _selectedIndex >= _entries.Count)
        {
            left = right = 0;
            return false;
        }

        Entry selected = _entries[_selectedIndex];
        if (selected == _dragging)
        {
            left = right = 0;
            return false;
        }

        left = _scroll.Bounds.Origin.X + _row.Bounds.Origin.X + selected.Header.Bounds.Origin.X + selected.Shift;
        right = left + selected.Header.Bounds.Size.Width;
        return true;
    }

    private bool ShowsSeparator(int index)
    {
        Entry entry = _entries[index];
        if (entry == _dragging)
            return false;
        if (_dragging is null)
        {
            if (index == _selectedIndex || index + 1 == _selectedIndex)
                return false;
            bool hovered = entry.Header.GetInteraction() is { IsHovered: true } ||
                           (index + 1 < _entries.Count && _entries[index + 1].Header.GetInteraction() is { IsHovered: true });
            return !hovered;
        }

        int from = _dragFromIndex;
        int to = _dropIndex;
        int vis = KeyedTabViewPainter.VisualSlot(index, from, to);
        int selVis = _selectedIndex >= 0 && _selectedIndex != from ? KeyedTabViewPainter.VisualSlot(_selectedIndex, from, to) : -1;
        if (vis == selVis || vis + 1 == selVis)
            return false;
        if (entry.Header.GetInteraction() is { IsHovered: true })
            return false;
        int nextIndex = KeyedTabViewPainter.EntryAtVisualSlot(vis + 1, _entries.Count, from, to);
        return nextIndex < 0 || _entries[nextIndex].Header.GetInteraction() is not { IsHovered: true };
    }

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        bool hasSelected = TryGetSelectedBounds(out float left, out float right);
        KeyedTabViewPainter.PaintStrip(context, context.Theme, Bounds.Size.Width,
            new Rect(_scroll.Bounds.Origin.X, _scroll.Bounds.Origin.Y, _scroll.Bounds.Size.Width, _scroll.Bounds.Size.Height),
            hasSelected, left, right);
    }

    /// <inheritdoc/>
    protected override void PaintChildren(PaintContext context)
    {
        base.PaintChildren(context);
        Theme theme = context.Theme;
        var viewport = new Rect(_scroll.Bounds.Origin.X, _scroll.Bounds.Origin.Y, _scroll.Bounds.Size.Width, _scroll.Bounds.Size.Height);
        Color separator = theme.Get(TabViewStyles.Separator);
        bool rtl = IsRightToLeft;
        bool clipped = context.PushClip(viewport, default);
        if (clipped)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                if (ShowsSeparator(i))
                {
                    Entry entry = _entries[i];
                    float x = viewport.X + _row.Bounds.Origin.X + entry.Header.Bounds.Origin.X + entry.Shift;
                    context.FillRect(new Rect(rtl ? x : x + entry.Header.Bounds.Size.Width - 1, viewport.Y + 8, 1, 16), separator);
                }
            }

            context.PopClip();
        }

        if (TryGetSelectedBounds(out float left, out float right))
            KeyedTabViewPainter.PaintSelectedEars(context, theme, Bounds.Size.Width, viewport, left, right);
    }

    private void OnKey(KeyEventArgs e)
    {
        if (e.Key.Named == NamedKey.Escape && _dragging is not null)
        {
            WindowHost?.CancelPress();
            e.Handled = true;
            return;
        }

        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        int count = _entries.Count;
        if (count == 0)
            return;
        int selected = Math.Max(0, Reactive.Untracked(() => IndexOf(_selected())));
        if (e.Key == Key.Tab && (mods & ~KeyModifiers.Shift) == KeyModifiers.Control)
        {
            _select(_entries[((selected + ((mods & KeyModifiers.Shift) != 0 ? count - 1 : 1)) % count + count) % count].Key);
            e.Handled = true;
            return;
        }

        if (e.Key.Named == NamedKey.F4 && mods == KeyModifiers.Control)
        {
            _entries[selected].Tab.OnClose?.Invoke();
            e.Handled = true;
            return;
        }

        int focused = -1;
        for (int i = 0; i < count; i++)
        {
            if (_entries[i].Header == e.Target)
                focused = i;
        }

        if (focused < 0 || mods != KeyModifiers.None)
            return;
        bool rtl = IsRightToLeft;
        int next = e.Key.Named switch
        {
            NamedKey.ArrowRight => focused + (rtl ? -1 : 1),
            NamedKey.ArrowLeft => focused + (rtl ? 1 : -1),
            NamedKey.Home => 0,
            NamedKey.End => count - 1,
            _ => int.MinValue,
        };
        if (next == int.MinValue)
            return;
        e.Handled = true;
        _entries[((next % count) + count) % count].Header.Focus();
    }

    private sealed class Entry(TKey key, T item)
    {
        public TKey Key { get; } = key;

        /// <summary>What the template made of the item last.</summary>
        public TabViewItem Tab { get; set; } = null!;

        /// <summary>The key's item, which may be replaced by another with the same key.</summary>
        public Signal<T> Item { get; } = new(item);

        public RowLayout Header { get; set; } = null!;

        public Signal<bool> Dragged { get; } = new(false);

        public Signal<bool> TearingOut { get; } = new(false);

        public bool HasDrag { get; set; }

        public float Shift { get; set; }

        public Scope? Scope { get; set; }
    }
}

/// <summary>Provides data when a tab is dragged outside a <see cref="KeyedTabViewNode{T, TKey}"/> strip to tear out into a window.</summary>
/// <typeparam name="T">The tab item type.</typeparam>
public sealed class TabTearOutEventArgs<T>
{
    internal TabTearOutEventArgs(T item, TabViewItem tab, Point windowPosition, Point screenPosition, WindowHost sourceWindow)
    {
        Item = item;
        Tab = tab;
        WindowPosition = windowPosition;
        ScreenPosition = screenPosition;
        SourceWindow = sourceWindow;
    }

    /// <summary>The item whose tab was torn out.</summary>
    public T Item { get; }

    /// <summary>The tab descriptor generated for <see cref="Item"/>.</summary>
    public TabViewItem Tab { get; }

    /// <summary>The release position relative to the source window's content, in logical pixels.</summary>
    public Point WindowPosition { get; }

    /// <summary>The suggested top-left screen position for the torn-out window, accounting for the drag grab offset.</summary>
    public Point ScreenPosition { get; }

    /// <summary>The window from which the tab was torn out.</summary>
    public WindowHost SourceWindow { get; }

    /// <summary>Whether the tear-out request was handled by the callback.</summary>
    public bool Handled { get; set; }
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Enables tearing tabs vertically outside the strip of a <see cref="KeyedTabViewNode{T, TKey}"/> and calls
    /// <paramref name="onTearOut"/> on drop when the pointer is at least <paramref name="threshold"/> logical pixels
    /// outside the strip bounds.
    /// </summary>
    public static KeyedTabViewNode<T, TKey> OnTabTearOut<T, TKey>(
        this KeyedTabViewNode<T, TKey> tabs,
        Action<TabTearOutEventArgs<T>> onTearOut,
        Func<T, bool>? canTearOut = null,
        float threshold = KeyedTabViewNode<T, TKey>.DefaultTearOutThreshold)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(onTearOut);
        tabs.ConfigureTearOut(onTearOut, canTearOut, threshold);
        return tabs;
    }

    /// <summary>
    /// Configures a <see cref="KeyedTabViewNode{T, TKey}"/> so dragging a tab outside the strip removes it from the
    /// source collection via <paramref name="removeFromSource"/> and opens it in a new top-level window via
    /// <see cref="WindowHost.OpenWindow"/>. Where the application can open no other window (<see cref="WindowHost.CanOpenWindows"/>:
    /// an iPhone, an Android phone showing one application) no tab tears out.
    /// </summary>
    public static KeyedTabViewNode<T, TKey> TearOutToWindow<T, TKey>(
        this KeyedTabViewNode<T, TKey> tabs,
        Action<T> removeFromSource,
        Func<TabTearOutEventArgs<T>, Window>? createWindow = null,
        Size? defaultWindowSize = null,
        Func<T, bool>? canTearOut = null,
        Action<T, WindowHost>? onWindowOpened = null,
        float threshold = KeyedTabViewNode<T, TKey>.DefaultTearOutThreshold)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(removeFromSource);

        return tabs.OnTabTearOut(e =>
        {
            removeFromSource(e.Item);
            Window window = createWindow is not null
                ? createWindow(e)
                : new Window(e.Tab.Header, defaultWindowSize ?? e.SourceWindow.Size, e.Tab.Content)
                {
                    Position = e.ScreenPosition,
                    Direction = e.SourceWindow.Direction,
                };
            WindowHost opened = e.SourceWindow.OpenWindow(window);
            onWindowOpened?.Invoke(e.Item, opened);
            e.Handled = true;
        }, item => tabs.WindowHost?.CanOpenWindows != false && (canTearOut is null || canTearOut(item)), threshold);
    }
}

/// <summary>Non-generic painting and drag-slot math shared across <see cref="KeyedTabViewNode{T, TKey}"/> instantiations.</summary>
file static class KeyedTabViewPainter
{
    // Source: microsoft-ui-xaml TabView.xaml, LeftRadiusRenderArc and RightRadiusRenderArc (4 x 4, bottom-aligned with
    // the item, filled with TabViewBorderBrush, 4 px outside the selected item on either side).
    private const float EarSize = 4;
    private static readonly VectorPath s_leftEar = VectorPath.Parse("M4 0C4 1.19469 3.47624 2.26706 2.64582 3H0C1.65685 3 3 1.65685 3 0H4Z");
    private static readonly VectorPath s_rightEar = VectorPath.Parse("M0 0C0 1.19469 0.523755 2.26706 1.35418 3H4C2.34315 3 1 1.65685 1 0H0Z");

    // Source: microsoft-ui-xaml TabViewItem.cpp, UpdateTabGeometry: the selected item's concave background flare pieces.
    private static readonly VectorPath s_leftFlare = VectorPath.Parse("M0 4A4 4 0 0 0 4 0V4Z");
    private static readonly VectorPath s_rightFlare = VectorPath.Parse("M0 0A4 4 0 0 0 4 4H0Z");

    public static int VisualSlot(int index, int from, int to)
    {
        if (to > from && index > from && index <= to)
            return index - 1;
        if (to < from && index >= to && index < from)
            return index + 1;
        return index;
    }

    public static int EntryAtVisualSlot(int vis, int count, int from, int to)
    {
        if (vis < 0 || vis >= count || vis == to)
            return -1;
        if (to > from)
            return vis >= from && vis < to ? vis + 1 : vis;
        if (to < from)
            return vis > to && vis <= from ? vis - 1 : vis;
        return vis;
    }

    public static void PaintStrip(PaintContext context, Theme theme, float totalWidth, Rect viewport,
        bool hasSelected, float selectedLeft, float selectedRight)
    {
        Color line = theme.Get(TabViewStyles.Line);
        float y = TabViewNode.StripTop + TabViewNode.TabHeight - 1;
        if (!hasSelected)
        {
            context.FillRect(new Rect(0, y, totalWidth, 1), line);
            return;
        }

        float left = Math.Clamp(selectedLeft, viewport.X, viewport.Right);
        float right = Math.Clamp(selectedRight, viewport.X, viewport.Right);
        context.FillRect(new Rect(0, y, left, 1), line);
        context.FillRect(new Rect(right, y, totalWidth - right, 1), line);
    }

    public static void PaintSelectedEars(PaintContext context, Theme theme, float totalWidth, Rect viewport, float left, float right)
    {
        Color line = theme.Get(TabViewStyles.Line);
        Color flare = theme.Get(TabViewStyles.SelectedBackground);
        float y = TabViewNode.StripTop + TabViewNode.TabHeight - 1;
        if (left >= viewport.X && left < viewport.Right && left - EarSize >= 0)
        {
            context.FillPath(s_leftFlare, new Point(left - EarSize, y + 1 - EarSize), 1, flare);
            context.FillPath(s_leftEar, new Point(left - EarSize, y + 1 - EarSize), 1, line);
        }

        if (right > viewport.X && right <= viewport.Right && right + EarSize <= totalWidth)
        {
            context.FillPath(s_rightFlare, new Point(right, y + 1 - EarSize), 1, flare);
            context.FillPath(s_rightEar, new Point(right, y + 1 - EarSize), 1, line);
        }
    }
}
