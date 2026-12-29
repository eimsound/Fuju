using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Controls;
using Fuju.Editing;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>How wide a tab view's tabs are (WinUI's <c>TabViewWidthMode</c>): <see cref="FluentModifiers.TabWidthMode{T}"/>.</summary>
public enum TabViewWidthMode : byte
{
    /// <summary>Every tab has the same width: the strip's, shared out between 100 and 240 px.</summary>
    Equal,

    /// <summary>Every tab is as wide as its header.</summary>
    SizeToContent,

    /// <summary>
    /// The selected tab is as wide as its header, and the others show only their icon; one without an icon shows its header.
    /// </summary>
    Compact,
}

/// <summary>When a closable tab shows its close button (WinUI's <c>TabViewCloseButtonOverlayMode</c>): <see cref="FluentModifiers.CloseButtonMode{T}"/>.</summary>
public enum TabViewCloseButtonMode : byte
{
    /// <summary>The control decides, which is always, as in WinUI.</summary>
    Auto,

    /// <summary>While the tab is selected or under the pointer.</summary>
    OnPointerOver,

    /// <summary>Always.</summary>
    Always,
}

/// <summary>
/// What both forms of the tab view share (<see cref="TabViewNode"/> and <see cref="KeyedTabViewNode{T, TKey}"/>): the
/// strip of headers with its scroll buttons, add button and slots, above the selected tab's content.
/// </summary>
public abstract class TabViewBase : Layout
{
    private const float StripHeight = TabViewNode.StripTop + TabViewNode.TabHeight;

    private readonly RowLayout _row = new();
    private readonly ScrollViewNode _scroll;
    private readonly StackLayout _back;
    private readonly StackLayout _forward;
    private readonly StackLayout _content = new();
    private readonly Signal<bool> _focusInside = new(false);
    private readonly Signal<bool> _closeOnHover = new(false);
    private readonly Signal<bool> _compact = new(false);
    private readonly Signal<bool> _contentOverflows = new(false); // Of a strip whose tabs size to their content.
    private readonly Signal<float> _slideExtent = new(0); // How far along the strip tabs are drawn while they slide back into a shorter one.
    private readonly Signal<int> _order = new(0);         // Changes with the headers and their order.
    private readonly Animated<float> _slide = Animated.Create(1f);
    private readonly EdgeScroller _edge;
    private Node? _stripHeader;
    private Node? _stripFooter;
    private StackLayout? _add;
    private Action? _addAction;
    private TabViewWidthMode _widthMode;
    private TabHeader? _middlePressed;
    private TabHeader? _reveal; // Scrolled into view by the next layout.
    private float _lastStripWidth;
    private float _addStart = float.NaN; // The add button's place from the start edge; NaN while there is none.
    private float _addPlace = float.NaN; // Where the add button was drawn before the tabs changed places, from the start edge.
    private float _addSlideFrom;
    private float _addOffset;
    private bool _moved;        // The headers may have changed places: the next layout slides them there.

    // A tab dragged along the strip, and one of another strip held over this one.
    private TabHeader? _dragging;
    private int _dropIndex = -1;
    private float _dragOrigin;
    private Point _dragPoint;
    private Point _dragTotal;
    private StackLayout? _gap;
    private int _gapIndex = -1;
    private Point _gapPoint;

    private protected TabViewBase()
    {
        _row.Role(SemanticRole.TabList);
        SemanticStandIn = _row; // The tab list reports the tab view's test identifier.
        _scroll = UI.ScrollView(_row, ScrollAxes.Horizontal).ScrollBars(false);
        _scroll.Focusable(false);
        _edge = new EdgeScroller(_row, OnEdgeScrolled);
        _back = ScrollButton(-1);
        _forward = ScrollButton(1);
        _content.Style(TabViewStyles.Content).AlignItems(Align.Stretch).Role(SemanticRole.TabPanel);
        AddChild(_back);
        AddChild(_scroll);
        AddChild(_forward);
        AddChild(_content);
        this.OnControlKeyDown(OnKey);
    }

    /// <summary>The strip's scrolling container.</summary>
    public ScrollViewNode Strip => _scroll;

    /// <summary>The scroll buttons, shown while the strip overflows.</summary>
    public (Node Back, Node Forward) ScrollButtons => (_back, _forward);

    /// <summary>The add button, if there is one.</summary>
    public Node? AddButton => _add;

    // ---- What a form provides ----

    /// <summary>The headers in order.</summary>
    internal List<TabHeader> Tabs { get; } = [];

    /// <summary>The selected tab's index, or -1; tracked.</summary>
    internal abstract int CurrentIndex { get; }

    /// <summary>Whether tabs can be put in another order.</summary>
    internal virtual bool CanMoveTabs => false;

    /// <summary>Asks the application to move a tab to an index.</summary>
    internal virtual void MoveTab(TabHeader tab, int index)
    {
    }

    /// <summary>Whether a tab dragged to a point leaves the strip, to a window of its own or to another strip.</summary>
    internal virtual bool DragsOut(TabHeader tab, Point window) => false;

    /// <summary>A tab of another strip is held over this one, and the strip scrolled under it.</summary>
    internal virtual void OnGapScrolled()
    {
    }

    internal bool HasArranged { get; private set; }

    internal TabHeader? Dragging => _dragging;

    internal int DropIndex => _dropIndex;

    private int CurrentIndexUntracked => Reactive.Untracked(() => CurrentIndex);

    /// <summary>
    /// Starts what follows the selection, once the form has made its tabs: the content (<paramref name="content"/>, a
    /// tracked block of its own) and the painted parts.
    /// </summary>
    private protected void Start(Func<Node?> content)
    {
        _content.Add(UI.Dynamic(content));
        Binding<int>.Start(this, () => CurrentIndex, static (n, i) => ((TabViewBase)n).OnSelected(i));
        Binding<Point>.Start(this, () => _scroll.ScrollOffset, static (n, _) => ((TabViewBase)n).InvalidatePaint());
        Binding<bool>.Start(this, () => _contentOverflows.Value, static (n, _) => ((TabViewBase)n).InvalidateLayout());
        Binding<float>.Start(this, () => _slideExtent.Value, static (n, _) => ((TabViewBase)n).InvalidateLayout());
        Binding<float>.Start(this, () => _slide.Value, static (n, v) => ((TabViewBase)n).ApplySlide(v));
    }

    // ---- Configuration ----

    internal void SetStripHeader(Node content)
    {
        if (_stripHeader is { } old)
            RemoveChildAt(IndexOfChild(old));
        _stripHeader = content;
        InsertChild(0, content);
    }

    internal void SetStripFooter(Node content)
    {
        if (_stripFooter is { } old)
            RemoveChildAt(IndexOfChild(old));
        _stripFooter = content;
        InsertChild(IndexOfChild(_content), content);
    }

    internal void SetAdd(Action add)
    {
        _addAction = add;
        if (_add is not null)
            return;
        _add = UI.Stack(UI.Icon(Glyphs.Add).Width(12).Height(12)).AlignItems(Align.Center).Width(32).Height(24)
            .Style(TabViewStyles.CloseButton).Clickable(() => _addAction())
            .Semantics(static s => s.Name(ControlStrings.Current.AddNewTab)); // Source: TabView Resources.resw, TabViewAddButtonName.
        _add.ContentPadding = default;
        InsertChild(IndexOfChild(_forward) + 1, _add);
    }

    internal void SetWidthMode(TabViewWidthMode mode)
    {
        if (_widthMode == mode)
            return;
        _widthMode = mode;
        _compact.Value = mode == TabViewWidthMode.Compact;
        _reveal ??= TabAt(CurrentIndexUntracked);
        InvalidateLayout();
    }

    internal void SetCloseButtonMode(TabViewCloseButtonMode mode) => _closeOnHover.Value = mode == TabViewCloseButtonMode.OnPointerOver;

    private TabHeader? TabAt(int index) => index >= 0 && index < Tabs.Count ? Tabs[index] : null;

    // ---- Headers ----

    /// <summary>
    /// Builds a tab's header. <see cref="TabHeader.Tab"/> is set already, and is read tracked: the header follows another
    /// description put there, its close request included.
    /// </summary>
    private protected void BuildHeader(TabHeader tab, Func<bool> isSelected, Action select)
    {
        // Source: microsoft-ui-xaml TabViewItem.cpp, UpdateWidthModeVisualState, and TabView.xaml, Compact: the header is
        // collapsed and the icon loses its margin. Ours: a tab without an icon keeps its header, or it would show nothing.
        bool IsCompact() => _compact.Value && !isSelected() && tab.Tab.Value.IconContent is not null;
        RowLayout header = UI.Row().AlignItems(Align.Center).MinHeight(TabViewNode.TabHeight)
            .FontSize(12).FontWeight(() => isSelected() ? 600 : 400);
        tab.Header = header;
        header.Style(TabViewStyles.Header)
            .Style(() => isSelected() ? TabViewStyles.SelectedHeader : TabViewStyles.UnselectedHeader)
            .Selectable(isSelected, select, enterSelects: true)
            .Role(SemanticRole.Tab)
            .TabStop(() => !_focusInside.Value && IsTabStopTab(tab))
            .OnFocusChanged(focused => _focusInside.Value = focused || IsFocusInStrip())
            .OnPointerPressed(e =>
            {
                if (e.Button == PointerButton.Middle)
                    _middlePressed = tab;
            })
            .OnPointerReleased(e =>
            {
                // Source: microsoft-ui-xaml TabViewItem.cpp, OnPointerReleased: the middle button closes on its release over the tab it pressed.
                if (e.Button != PointerButton.Middle || _middlePressed is not { } pressed)
                    return;
                _middlePressed = null;
                if (pressed == tab)
                    tab.Tab.Peek().OnClose?.Invoke();
            });
        header.BorderWidths = new Insets(1, 1, 1, 0);
        header.Opacity(() => tab.Leaving.Value ? 0.55f : tab.Dragged.Value ? 0.8f : 1f);

        StackLayout close = UI.Stack(UI.Icon(Glyphs.Clear).Width(12).Height(12)).AlignItems(Align.Center).Width(32).Height(24)
            .Style(TabViewStyles.CloseButton).Clickable(() => tab.Tab.Peek().OnClose?.Invoke()).Focusable(false)
            .Semantics(static s => s.Name(ControlStrings.Current.CloseTab));
        close.ContentPadding = default;
        bool ShowsClose() => !_closeOnHover.Value || tab.Hovered.Value || isSelected();
        StackLayout closeHost = UI.Stack(close).Padding(start: 4).Visible(ShowsClose);
        Binding<bool>.Start(header, () => tab.Tab.Value.OnClose is not null, (n, closable) =>
        {
            tab.Close = closable ? closeHost : null;
            PlaceParts(tab);
        });

        // A text or an icon's path is set on the node there is; other content is built again with the tab's description.
        Scope? scope = Scope.Current;
        Binding<ContentSlot>.Start(header, () => tab.Tab.Value.HeaderContent, (n, slot) =>
        {
            if (slot.IsText && tab.Title is TextNode)
                return;
            Swap(ref tab.TitleScope, scope, () => tab.Title = slot.IsText
                ? UI.Text(() => tab.Tab.Value.Header).MaxLines(1).Grow().Visible(() => !IsCompact())
                : UI.Row(slot.ToNode()).AlignItems(Align.Center).Grow().Visible(() => !IsCompact()));
            PlaceParts(tab);
        });
        Binding<IconSlot?>.Start(header, () => tab.Tab.Value.IconContent, (n, slot) =>
        {
            VectorPath? path = slot is null ? null : Reactive.Untracked(() => slot.Path);
            if (slot is null ? tab.Icon is null : path is not null && path == tab.IconPath)
                return;
            tab.IconPath = path;
            Swap(ref tab.IconScope, scope, () =>
            {
                if (slot is null)
                {
                    tab.Icon = null;
                    return;
                }

                // Source: microsoft-ui-xaml TabView_themeresources.xaml, TabViewItemHeaderIconSize and TabViewItemHeaderIconMargin.
                StackLayout host = UI.Stack(UI.Icon(slot).Width(16).Height(16));
                Binding<bool>.Start(host, IsCompact, static (h, compact) => ((StackLayout)h).Padding(end: compact ? 0 : 10));
                tab.Icon = host;
            });
            PlaceParts(tab);
        });
        Binding<string?>.Start(header, () => tab.Tab.Value.HeaderContent is var slot && slot.IsText && !IsCompact() ? null : slot.Name,
            static (n, name) => ((Node)n).AccessibleName(name)); // A text that shows names the tab by itself.
        Binding<bool>.Start(header, () => tab.Tab.Value.OnClose is not null && ShowsClose(),
            static (n, close) => ((RowLayout)n).Padding(start: 8, top: 3, end: close ? 4 : 8, bottom: 3));
        header.AddInteractionFollower(this);
    }

    /// <summary>Builds a part of a header in a scope of its own, and ends the one it takes the place of.</summary>
    private static void Swap(ref Scope? part, Scope? parent, Action build)
    {
        Scope? old = part;
        part = new Scope(parent);
        part.Run(build);
        old?.Dispose();
    }

    /// <summary>Puts a header's parts in its row: the icon, the title and the close button, as far as there are any.</summary>
    private static void PlaceParts(TabHeader tab)
    {
        if (tab.Title is null)
            return; // Still being built.
        Node?[] parts = [tab.Icon, tab.Title, tab.Close];
        foreach (Node child in tab.Header.Children.ToArray())
        {
            if (Array.IndexOf(parts, child) < 0)
                tab.Header.Detach(child);
        }

        tab.Header.ReplaceChildren(Array.FindAll(parts, static p => p is not null)!);
    }

    /// <summary>The one <c>Tab</c> stop of the strip while focus is outside it: the selected tab, else the first that takes focus.</summary>
    private bool IsTabStopTab(TabHeader tab)
    {
        _ = _order.Value;
        int current = CurrentIndex;
        return tab == (TabAt(current) is { } selected && IsAvailable(selected) ? selected : TabAt(NextAvailable(-1, 1)));
    }

    private static bool IsAvailable(TabHeader tab) => tab.Header.IsEnabled && tab.Header.IsVisible;

    /// <summary>The next tab from an index, wrapping, that is not disabled or hidden; -1 for none.</summary>
    private int NextAvailable(int from, int step)
    {
        int count = Tabs.Count;
        for (int i = 0, at = from; i < count; i++)
        {
            at = (at + step + count) % count;
            if (IsAvailable(Tabs[at]))
                return at;
        }

        return -1;
    }

    private bool IsFocusInStrip() => WindowHost?.FocusedNode is { } focused && _row.IsAncestorOrSelf(focused);

    private StackLayout ScrollButton(int direction)
    {
        // Source: microsoft-ui-xaml TabView.xaml, ScrollDecreaseButton / ScrollIncreaseButton (32 x 24, Delay 50 ms, Interval 100 ms).
        // They draw CaretLeftSolid8 and CaretRightSolid8 (U+EDD9, U+EDDA) at TabViewItemScrollButonFontSize 8; the official
        // 12 px carets fill half their box where those fill most of their em, so they are drawn 14 px wide to take the
        // same space (as the scroll bar's).
        Node glyph = UI.Icon(direction < 0 ? Glyphs.CaretStart : Glyphs.CaretEnd).Width(14).Height(14);
        return UI.Stack(glyph).AlignItems(Align.Center).Width(32).Height(24)
            .Style(TabViewStyles.ScrollButton)
            .Repeating(() => _scroll.ScrollBy(direction * TabViewNode.ScrollStep, 0, animate: true), 50, 100)
            .Focusable(false)
            .Semantics(direction < 0
                ? static s => s.Name(ControlStrings.Current.ScrollTabListBackward) // Source: TabView Resources.resw, TabViewScrollDecreaseButtonTooltip.
                : static s => s.Name(ControlStrings.Current.ScrollTabListForward)) // Source: TabView Resources.resw, TabViewScrollIncreaseButtonTooltip.
            .Visible(() => _scroll.MaxScrollOffset.X > 0.5f);
    }

    /// <inheritdoc/>
    protected override void OnStateSourceChanged()
    {
        for (int i = 0; i < Tabs.Count; i++)
            Tabs[i].Hovered.Value = Tabs[i].Header.GetInteraction().IsHovered;
        InvalidatePaint(); // The separators beside a hovered tab are hidden.
    }

    /// <summary>Another tab is selected, or the selected one changed its index.</summary>
    internal virtual void OnSelected(int index)
    {
        // Source: microsoft-ui-xaml TabViewItem.cpp, OnIsSelectedPropertyChanged: a selected tab is brought into view.
        if (TabAt(index) is { } tab)
            Reveal(tab);
        InvalidatePaint();
    }

    /// <summary>Scrolls a tab into view, after the next layout if one is due.</summary>
    private protected void Reveal(TabHeader tab)
    {
        _reveal = tab;
        InvalidateLayout();
    }

    /// <summary>
    /// Puts the headers of <see cref="Tabs"/>, and the gap for a tab held over the strip, in the row; those that change
    /// places slide there. A header that is gone was detached already.
    /// </summary>
    private protected void ArrangeHeaders()
    {
        int gap = _gap is null ? -1 : Math.Min(_gapIndex, Tabs.Count);
        var order = new Node[Tabs.Count + (gap < 0 ? 0 : 1)];
        int at = 0;
        for (int i = 0; i <= Tabs.Count; i++)
        {
            if (i == gap)
                order[at++] = _gap!;
            if (i < Tabs.Count)
                order[at++] = Tabs[i].Header;
        }

        _row.ReplaceChildren(order);
        _order.Value = _order.Peek() + 1;
        InvalidateLayout();
        InvalidatePaint();
    }

    private protected void DetachHeader(TabHeader tab)
    {
        if (tab == _dragging)
            AbandonDrag();
        tab.Dragged.Value = false;
        tab.Leaving.Value = false;
        tab.Header.Translate(0, 0);
        _row.Detach(tab.Header);
    }

    /// <summary>The headers were changed around: brings a drag in progress up to date.</summary>
    private protected void AfterTabsChanged()
    {
        _focusInside.Value = IsFocusInStrip();
        if (_dragging is not { } dragged)
            return;
        int from = Tabs.IndexOf(dragged);
        ShiftNeighbours(from, dragged.Leaving.Peek() ? from : Math.Clamp(_dropIndex, 0, Tabs.Count - 1));
    }

    // ---- Sliding ----
    //
    // A header is drawn beside its place while it makes room for a dragged tab or moves to a new place. Offsets run
    // from the start edge, so that they hold in either direction.

    private float StartOf(TabHeader tab)
    {
        Rect bounds = tab.Header.Bounds;
        return IsRightToLeft ? _row.Bounds.Size.Width - bounds.Origin.X - bounds.Size.Width : bounds.Origin.X;
    }

    /// <summary>Remembers where the headers are drawn, before a change that may move them.</summary>
    private protected void RememberPlaces()
    {
        if (_moved || !HasArranged)
            return;
        _moved = true;
        for (int i = 0; i < Tabs.Count; i++)
            Tabs[i].Place = StartOf(Tabs[i]) + Tabs[i].Offset;
        _addPlace = _addStart + _addOffset;
    }

    private void SetOffset(TabHeader tab, float offset, float y = 0)
    {
        tab.Offset = offset;
        tab.Header.Translate(IsRightToLeft ? -offset : offset, y);
    }

    private void ApplySlide(float progress)
    {
        for (int i = 0; i < Tabs.Count; i++)
        {
            TabHeader tab = Tabs[i];
            if (tab == _dragging)
                continue;
            float offset = tab.SlideFrom + ((tab.SlideTo - tab.SlideFrom) * progress);
            if (offset != tab.Offset)
                SetOffset(tab, offset);
        }

        _addOffset = _addSlideFrom * (1 - progress);
        _add?.Translate(IsRightToLeft ? -_addOffset : _addOffset, 0);
        if (progress == 1)
        {
            _addSlideFrom = 0;
            _slideExtent.Value = 0;
        }

        InvalidatePaint();
    }

    /// <summary>Slides every header from its <see cref="TabHeader.SlideFrom"/> to its <see cref="TabHeader.SlideTo"/>.</summary>
    private void Slide()
    {
        bool moves = MathF.Abs(_addSlideFrom) > 0.01f;
        for (int i = 0; i < Tabs.Count; i++)
            moves |= Tabs[i] != _dragging && MathF.Abs(Tabs[i].SlideFrom - Tabs[i].SlideTo) > 0.01f;
        if (!moves || WindowHost is not { IsShowing: true } host || host.Clock.ReducesMotion)
        {
            _slide.SnapTo(1);
            ApplySlide(1);
            return;
        }

        _slide.SnapTo(0);
        ApplySlide(0);
        _ = _slide.AnimateTo(1, host.Theme.Get(FluentMotion.PointToPoint));
    }

    /// <summary>Has the tabs between a dragged tab's place and where it would be dropped make room for it.</summary>
    private void ShiftNeighbours(int from, int to)
    {
        _dropIndex = to;
        if (from < 0 || to < 0)
            return;
        float room = Tabs[from].Header.Bounds.Size.Width;
        bool changed = false;
        for (int i = 0; i < Tabs.Count; i++)
        {
            float shift = i > from && i <= to ? -room : i < from && i >= to ? room : 0;
            changed |= i != from && shift != Tabs[i].SlideTo;
        }

        if (!changed)
            return;
        for (int i = 0; i < Tabs.Count; i++)
        {
            Tabs[i].SlideFrom = Tabs[i].Offset;
            Tabs[i].SlideTo = i > from && i <= to ? -room : i < from && i >= to ? room : 0;
        }

        _addSlideFrom = 0;
        Slide();
    }

    // ---- Dragging a tab ----

    private protected void BeginDrag(TabHeader tab, DragEventArgs e)
    {
        _dragging = tab;
        _dropIndex = Tabs.IndexOf(tab);
        _dragOrigin = _row.Bounds.Origin.X + tab.Header.Bounds.Origin.X;
        tab.Dragged.Value = CanMoveTabs;
        DragTo(e.WindowPosition, e.Total);
    }

    private protected void DragTo(Point window, Point total)
    {
        _dragPoint = window;
        _dragTotal = total;
        UpdateDrag();
    }

    private void UpdateDrag()
    {
        if (_dragging is not { } tab)
            return;
        int from = Tabs.IndexOf(tab);

        // Where the pointer has taken it from where it is laid out now, which scrolls with the strip.
        float moved = _dragTotal.X + _dragOrigin - (_row.Bounds.Origin.X + tab.Header.Bounds.Origin.X);
        bool leaving = DragsOut(tab, _dragPoint);
        if (leaving != tab.Leaving.Peek())
        {
            tab.Leaving.Value = leaving;
            InvalidatePaint();
        }

        if (leaving)
        {
            _edge.Stop();
            SetOffset(tab, IsRightToLeft ? -moved : moved, _dragTotal.Y);
            ShiftNeighbours(from, from);
        }
        else if (!CanMoveTabs)
        {
            SetOffset(tab, 0);
        }
        else
        {
            SetOffset(tab, IsRightToLeft ? -moved : moved);
            int to = TabUnder(TrackEdge(_dragPoint).X);
            if (to != _dropIndex || from == CurrentIndexUntracked)
                InvalidatePaint();
            ShiftNeighbours(from, to);
        }
    }

    // Only along the strip: a pointer above or below it scrolls nothing around.
    private Point TrackEdge(Point window)
    {
        Rect strip = _scroll.BoundsInWindow;
        return _edge.Track(new Point(window.X, strip.Y + (strip.Height / 2)));
    }

    private void OnEdgeScrolled(Point point)
    {
        if (_dragging is not null)
            UpdateDrag();
        else if (_gap is not null)
            OnGapScrolled();
    }

    /// <summary>Ends a drag, the headers sliding back to their places from where they are drawn.</summary>
    private protected void EndDrag()
    {
        _edge.Stop();
        if (_dragging is { } dragged)
        {
            dragged.Dragged.Value = false;
            dragged.Leaving.Value = false;
        }

        AbandonDrag();
        for (int i = 0; i < Tabs.Count; i++)
        {
            Tabs[i].SlideFrom = Tabs[i].Offset;
            Tabs[i].SlideTo = 0;
        }

        _addSlideFrom = 0;
        Slide();
        InvalidatePaint();
    }

    private void AbandonDrag()
    {
        _edge.Stop();
        _dragging = null;
        _dropIndex = -1;
        for (int i = 0; i < Tabs.Count; i++)
            Tabs[i].SlideTo = 0;
    }

    /// <summary>The index of the tab laid out under the pointer, else the nearer end's.</summary>
    private int TabUnder(float windowX)
    {
        // Positions are physical, so this holds mirrored too.
        float x = _row.PointFromWindow(new Point(windowX, 0)).X;
        int nearest = -1;
        float best = float.MaxValue;
        for (int i = 0; i < Tabs.Count; i++)
        {
            Rect h = Tabs[i].Header.Bounds;
            float distance = x < h.X ? h.X - x : x >= h.Right ? x - h.Right : -1;
            if (distance < best)
            {
                best = distance;
                nearest = i;
            }
        }

        return nearest;
    }

    // ---- A tab of another strip held over this one ----

    /// <summary>Whether a point in this window is over the strip.</summary>
    internal bool IsOverStrip(Point window)
    {
        if (!IsEffectivelyVisible)
            return false;
        Point p = PointFromWindow(window);
        return p.X >= 0 && p.X < Bounds.Size.Width && p.Y >= 0 && p.Y < StripHeight;
    }

    /// <summary>The index a tab dropped at a point in this window takes: before the tab whose first half is there, after the one whose second half is.</summary>
    internal int InsertionIndex(Point window)
    {
        // Source: microsoft-ui-xaml TabView.cpp, GetTabInsertionIndex.
        _gapPoint = window;
        float x = _row.PointFromWindow(TrackEdge(window)).X;
        if (_gap is { } gap && _gapIndex >= 0 && x >= gap.Bounds.X && x < gap.Bounds.Right)
            return _gapIndex; // Over the room made for it.
        int index = 0;
        while (index < Tabs.Count)
        {
            Rect h = Tabs[index].Header.Bounds;
            float middle = h.X + (h.Width / 2);
            if (IsRightToLeft ? x > middle : x < middle)
                break;
            index++;
        }

        return index;
    }

    /// <summary>Where the pointer holds the tab over this strip, in this window.</summary>
    internal Point GapPoint => _gapPoint;

    /// <summary>Makes room for a tab at an index; -1 for none.</summary>
    internal void SetGap(int index, float width = 0)
    {
        if (index < 0)
            _edge.Stop();
        if (index == _gapIndex)
            return;
        RememberPlaces();
        _gapIndex = index;
        if (index < 0)
        {
            if (_gap is { } gone)
                _row.Detach(gone);
            _gap = null;
        }
        else
        {
            _gap ??= UI.Stack().Height(TabViewNode.TabHeight);
            _gap.FixedWidth = width;
        }

        ArrangeHeaders();
    }

    // ---- Layout ----

    private static float PlaceSlot(in LayoutChild child, float width, float height, float x)
    {
        // Centred in the strip unless it asks for its whole height, as a part that drags the window does.
        bool stretches = child.Node.VerticalSelfAlignment == Align.Stretch;
        Size size = child.Measure(new Constraints(0, width, stretches ? height : 0, height));
        child.Place(x, (height - size.Height) / 2);
        return size.Width;
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        float width = constraints.HasBoundedWidth ? constraints.MaxWidth : 600;
        float height = constraints.HasBoundedHeight ? constraints.MaxHeight : 300;
        float before = 0, after = 0, add = 0;
        int footer = -1;
        _addStart = float.NaN;
        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            if (child.Node == _stripHeader)
            {
                before = PlaceSlot(child, width, StripHeight, 0);
            }
            else if (child.Node == _add)
            {
                add = 3 + 32 + 8;
            }
            else if (child.Node == _stripFooter)
            {
                if (child.Grow > 0)
                {
                    footer = i; // Measured with what the tabs leave.
                    after = child.Node.MinimumWidth;
                }
                else
                {
                    after = child.Measure(new Constraints(0, MathF.Max(0, width - before),
                        child.Node.VerticalSelfAlignment == Align.Stretch ? StripHeight : 0, StripHeight)).Width;
                    child.Place(width - after, (StripHeight - child.Size.Height) / 2);
                }
            }
        }

        // The 4 px header and footer of WinUI's strip's list take their share.
        float available = MathF.Max(0, width - 8 - before - after - add);
        bool equal = _widthMode == TabViewWidthMode.Equal;
        int count = _gap is null ? 0 : 1;
        for (int i = 0; i < Tabs.Count; i++)
            count += Tabs[i].Header.IsVisible ? 1 : 0;
        float tabWidth = float.NaN;
        bool overflow = _contentOverflows.Peek();
        if (equal)
        {
            tabWidth = Math.Clamp(children.Grid.RoundDown(available / Math.Max(1, count)), 100, 240); // On the grid, so that the tabs still fit.
            overflow = count > 0 && tabWidth * count > available + 0.5f;
            if (_gap is not null)
                _gap.FixedWidth = tabWidth;
        }

        for (int i = 0; i < Tabs.Count; i++)
            Tabs[i].Header.FixedWidth = tabWidth;
        float buttons = overflow ? 43 : 0; // Each scroll button's container: 32 plus 8 and 3 of padding.
        float stripWidth = overflow ? MathF.Max(0, available - (2 * buttons)) : equal ? Math.Min(available, tabWidth * count) : available;
        float stripStart = before + 4 + buttons;
        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            if (child.Node != _scroll)
                continue;
            float room = stripWidth;
            if (equal && !overflow)
            {
                // Tabs that slide back from beyond the strip's new end are not cut off there.
                if (_moved)
                {
                    float extent = 0;
                    for (int t = 0; t < Tabs.Count; t++)
                        extent = MathF.Max(extent, float.IsNaN(Tabs[t].Place) ? 0 : Tabs[t].Place + tabWidth);
                    _slideExtent.Value = extent > stripWidth + 0.5f ? extent : 0;
                }

                room = Math.Clamp(_slideExtent.Peek(), stripWidth, available);
            }

            float measured = child.Measure(new Constraints(equal ? room : 0, room, TabViewNode.TabHeight, TabViewNode.TabHeight)).Width;
            if (!equal)
                stripWidth = measured;
            child.Place(stripStart, TabViewNode.StripTop); // Arranged from the start edge; the container mirrors it.
        }

        if (!equal)
            _contentOverflows.Value = _row.Bounds.Size.Width > available + 0.5f; // The buttons' room is taken in the layout after.
        float end = stripStart + stripWidth;
        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            Node node = child.Node;
            if (node == _back || node == _forward)
            {
                child.Measure(new Constraints(0, 32, 0, 24));
                child.Place(node == _back ? before + 8 : end + 4 + 3, StripHeight - 3 - 24);
            }
            else if (node == _add)
            {
                child.Measure(new Constraints(0, 32, 0, 24));
                _addStart = overflow ? end + 4 + 3 + 32 + 8 + 3 : end + 3;
                child.Place(_addStart, StripHeight - 3 - 24);
            }
            else if (i == footer)
            {
                float start = MathF.Min(end + 4 + buttons + add, width - after);
                float room = MathF.Max(0, width - start);
                Size size = child.Measure(new Constraints(room, room, node.VerticalSelfAlignment == Align.Stretch ? StripHeight : 0, StripHeight));
                child.Place(start, (StripHeight - size.Height) / 2);
            }
            else if (node == _content)
            {
                child.Measure(Constraints.Tight(new Size(width, MathF.Max(0, height - StripHeight))));
                child.Place(0, StripHeight);
            }
        }

        SettleHeaders(stripWidth);
        return constraints.Constrain(new Size(width, height));
    }

    /// <summary>After a layout of the strip: the selected tab is kept in view, and headers slide to their new places.</summary>
    private void SettleHeaders(float stripWidth)
    {
        bool moved = _moved;
        _moved = false;
        if (moved)
        {
            for (int i = 0; i < Tabs.Count; i++)
            {
                if (Tabs[i] != _dragging)
                    SetOffset(Tabs[i], 0); // What scrolls into view is the header's place.
            }
        }

        TabHeader? reveal = _reveal;
        _reveal = null;
        if (reveal is null && HasArranged && stripWidth < _lastStripWidth - 0.5f)
            reveal = TabAt(CurrentIndexUntracked);
        _lastStripWidth = stripWidth;
        HasArranged = true;
        if (reveal is not null && reveal != _dragging && Tabs.Contains(reveal))
            _scroll.ScrollIntoView(reveal.Header);
        if (!moved)
            return;
        for (int i = 0; i < Tabs.Count; i++)
        {
            TabHeader tab = Tabs[i];
            tab.SlideFrom = float.IsNaN(tab.Place) ? tab.SlideTo : tab.Place - StartOf(tab);
            tab.Place = float.NaN;
        }

        _addSlideFrom = float.IsNaN(_addPlace - _addStart) ? 0 : _addPlace - _addStart;
        Slide();
    }

    // ---- Painting ----

    // Source: microsoft-ui-xaml TabView.xaml, LeftRadiusRenderArc and RightRadiusRenderArc (4 x 4, bottom-aligned with
    // the item, filled with TabViewBorderBrush, 4 px outside the selected item on either side).
    private const float EarSize = 4;
    private static readonly VectorPath s_leftEar = VectorPath.Parse("M4 0C4 1.19469 3.47624 2.26706 2.64582 3H0C1.65685 3 3 1.65685 3 0H4Z");
    private static readonly VectorPath s_rightEar = VectorPath.Parse("M0 0C0 1.19469 0.523755 2.26706 1.35418 3H4C2.34315 3 1 1.65685 1 0H0Z");

    // Source: microsoft-ui-xaml TabViewItem.cpp, UpdateTabGeometry: the selected item's background (SelectedBackgroundPath,
    // TabViewItemHeaderBackgroundSelected) is the tab's rounded top widened by 4 px either side in its bottom 4 px, each
    // side curving out concavely ("a 4,4 0 0 0 4,-4" and "a 4,4 0 0 0 4,4", centred 4 px outside the item and 4 px above
    // its bottom). The header fills the tab itself; these are the two corner pieces outside it, just inside the ears.
    private static readonly VectorPath s_leftFlare = VectorPath.Parse("M0 4A4 4 0 0 0 4 0V4Z");
    private static readonly VectorPath s_rightFlare = VectorPath.Parse("M0 0A4 4 0 0 0 4 4H0Z");

    /// <summary>Where a header is drawn, in this node's coordinates.</summary>
    private float LeftOf(TabHeader tab) =>
        _scroll.Bounds.Origin.X + _row.Bounds.Origin.X + tab.Header.Bounds.Origin.X + (IsRightToLeft ? -tab.Offset : tab.Offset);

    /// <summary>The selected tab's edges, unless there is none or it is being dragged.</summary>
    private bool TryGetSelectedEdges(out float left, out float right)
    {
        left = right = 0;
        if (TabAt(CurrentIndexUntracked) is not { } tab || tab == _dragging)
            return false;
        left = LeftOf(tab);
        right = left + tab.Header.Bounds.Size.Width;
        return true;
    }

    /// <summary>Whether a tab's separator shows: not beside the selected tab, nor at a tab under the pointer, as the tabs are drawn.</summary>
    internal bool ShowsSeparator(int index)
    {
        if (Tabs[index] == _dragging || Tabs[index].Hovered.Peek())
            return false;
        int from = _dragging is null ? 0 : Tabs.IndexOf(_dragging);
        int to = _dragging is null ? 0 : _dropIndex;
        int selected = CurrentIndexUntracked;
        if (index == selected)
            return false;
        int next = TabAtSlot(SlotOf(index, from, to) + 1, Tabs.Count, from, to);
        return next < 0 || Tabs[next] == _dragging || (next != selected && !Tabs[next].Hovered.Peek());
    }

    /// <summary>The slot a tab is shown in while the tab at <paramref name="from"/> is dragged to <paramref name="to"/>.</summary>
    private static int SlotOf(int index, int from, int to)
    {
        if (to > from && index > from && index <= to)
            return index - 1;
        if (to < from && index >= to && index < from)
            return index + 1;
        return index;
    }

    /// <summary>The tab shown in a slot; -1 for the dragged tab's, or none.</summary>
    private static int TabAtSlot(int slot, int count, int from, int to)
    {
        if (slot < 0 || slot >= count)
            return -1;
        if (from == to)
            return slot;
        if (slot == to)
            return -1;
        if (to > from)
            return slot >= from && slot < to ? slot + 1 : slot;
        return slot > to && slot <= from ? slot - 1 : slot;
    }

    /// <summary>Paints the strip's bottom border line, opening under the selected tab.</summary>
    /// <param name="context">What to paint into.</param>
    protected override void PaintContent(PaintContext context)
    {
        Color line = context.Theme.Get(TabViewStyles.Line);
        const float y = StripHeight - 1;
        float width = Bounds.Size.Width;
        if (!TryGetSelectedEdges(out float left, out float right))
        {
            context.FillRect(new Rect(0, y, width, 1), line);
            return;
        }

        Rect viewport = _scroll.Bounds;
        left = Math.Clamp(left, viewport.X, viewport.Right);
        right = Math.Clamp(right, viewport.X, viewport.Right);
        context.FillRect(new Rect(0, y, left, 1), line);
        context.FillRect(new Rect(right, y, width - right, 1), line);
    }

    /// <summary>
    /// Paints the separators and the selected tab's concave ears and outward-flared background above the headers, so that
    /// opaque adjacent headers (in high contrast, or under the pointer) do not cover them.
    /// </summary>
    /// <param name="context">What to paint into.</param>
    protected override void PaintChildren(PaintContext context)
    {
        base.PaintChildren(context);
        Theme theme = context.Theme;
        Rect viewport = _scroll.Bounds;
        Color separator = theme.Get(TabViewStyles.Separator);
        bool rtl = IsRightToLeft;
        if (context.PushClip(viewport, default))
        {
            for (int i = 0; i < Tabs.Count; i++)
            {
                if (!ShowsSeparator(i))
                    continue;

                // A 1 x 16 px separator at the tab's end edge.
                float x = LeftOf(Tabs[i]);
                context.FillRect(new Rect(rtl ? x : x + Tabs[i].Header.Bounds.Size.Width - 1, viewport.Y + 8, 1, 16), separator);
            }

            context.PopClip();
        }

        if (!TryGetSelectedEdges(out float left, out float right))
            return;
        Color line = theme.Get(TabViewStyles.Line);
        Color flare = theme.Get(TabViewStyles.SelectedBackground);
        const float y = StripHeight - EarSize;
        if (left >= viewport.X && left < viewport.Right && left - EarSize >= 0)
        {
            context.FillPath(s_leftFlare, new Point(left - EarSize, y), 1, flare);
            context.FillPath(s_leftEar, new Point(left - EarSize, y), 1, line);
        }

        if (right > viewport.X && right <= viewport.Right && right + EarSize <= Bounds.Size.Width)
        {
            context.FillPath(s_rightFlare, new Point(right, y), 1, flare);
            context.FillPath(s_rightEar, new Point(right, y), 1, line);
        }
    }

    // ---- Keyboard ----

    private void OnKey(KeyEventArgs e)
    {
        if (e.Key.Named == NamedKey.Escape && _dragging is not null)
        {
            WindowHost?.CancelPress();
            e.Handled = true;
            return;
        }

        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        int count = Tabs.Count;
        if (count == 0)
            return;
        int selected = CurrentIndexUntracked;
        if (e.Key == Key.Tab && (mods & ~KeyModifiers.Shift) == KeyModifiers.Control)
        {
            bool back = (mods & KeyModifiers.Shift) != 0;
            TabAt(NextAvailable(selected < 0 && back ? 0 : selected, back ? -1 : 1))?.Select(); // Source: microsoft-ui-xaml TabView.cpp, MoveSelection.
            e.Handled = true;
            return;
        }

        if (e.Key.Named == NamedKey.F4 && mods == KeyModifiers.Control)
        {
            TabAt(selected)?.Tab.Peek().OnClose?.Invoke();
            e.Handled = true;
            return;
        }

        int focused = -1;
        for (int i = 0; i < count; i++)
        {
            if (Tabs[i].Header == e.Target)
                focused = i;
        }

        if (focused < 0)
            return;
        int step = e.Key.Named switch
        {
            NamedKey.ArrowRight => IsRightToLeft ? -1 : 1,
            NamedKey.ArrowLeft => IsRightToLeft ? 1 : -1,
            _ => 0,
        };

        // Source: microsoft-ui-xaml TabViewItem.cpp, OnKeyDown: Alt+Shift+arrow reorders, by the list the tabs are in.
        if (mods == (KeyModifiers.Alt | KeyModifiers.Shift) && step != 0 && CanMoveTabs)
        {
            e.Handled = true;
            int to = focused + step;
            if (to < 0 || to >= count || _dragging is not null)
                return;
            TabHeader tab = Tabs[focused];
            MoveTab(tab, to);
            Reveal(tab);
            return;
        }

        if (mods != KeyModifiers.None)
            return;
        if (step == 0 && e.Key.Named is not (NamedKey.Home or NamedKey.End))
            return;
        e.Handled = true;
        int next = step != 0 ? NextAvailable(focused, step) : e.Key.Named == NamedKey.Home ? NextAvailable(-1, 1) : NextAvailable(0, -1);
        TabAt(next)?.Header.Focus(); // Focus only: selection does not follow it.
    }
}

/// <summary>One tab's header in a <see cref="TabViewBase"/>.</summary>
internal class TabHeader(TabViewItem tab, Action select)
{
    /// <summary>The tab as last described.</summary>
    public Signal<TabViewItem> Tab { get; } = new(tab);

    public Action Select { get; } = select;

    public RowLayout Header { get; set; } = null!;

    /// <summary>What the header shows as its title, and what else is in its row; see <see cref="TabViewBase"/>.</summary>
    public Node? Title { get; set; }

    public Node? Icon { get; set; }

    public VectorPath? IconPath { get; set; }

    public Node? Close { get; set; }

    // Fields: passed by reference to what replaces the part.
    public Scope? TitleScope;
    public Scope? IconScope;

    public Signal<bool> Hovered { get; } = new(false);

    /// <summary>Dragged along the strip.</summary>
    public Signal<bool> Dragged { get; } = new(false);

    /// <summary>Dragged out of the strip.</summary>
    public Signal<bool> Leaving { get; } = new(false);

    /// <summary>How far from its place it is drawn, towards the end edge.</summary>
    public float Offset { get; set; }

    public float SlideFrom { get; set; }

    public float SlideTo { get; set; }

    /// <summary>Where it was drawn before its place changed, from the row's start edge; NaN for a new tab.</summary>
    public float Place { get; set; } = float.NaN;
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Puts content at the start of the strip, before the tabs: WinUI's <c>TabStripHeader</c>. The tabs share what it
    /// leaves of the strip's width.
    /// </summary>
    /// <param name="tabs">The tab view.</param>
    /// <param name="content">
    /// The content, at most the strip's 40 px high and centred in it; <c>.AlignSelf(Align.Stretch)</c> takes the whole height.
    /// </param>
    public static T StripHeader<T>(this T tabs, Node content)
        where T : TabViewBase
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(content);
        tabs.SetStripHeader(content);
        return tabs;
    }

    /// <summary>
    /// Puts content at the end of the strip, after the tabs and the add button: WinUI's <c>TabStripFooter</c>. With
    /// <c>.Grow()</c> it takes all the room the tabs leave, and at least its minimum width: a place to drag the window by.
    /// </summary>
    /// <param name="tabs">The tab view.</param>
    /// <param name="content">The content, placed as <see cref="StripHeader{T}"/> places its own.</param>
    public static T StripFooter<T>(this T tabs, Node content)
        where T : TabViewBase
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(content);
        tabs.SetStripFooter(content);
        return tabs;
    }

    /// <summary>Shows an add button after the last tab, which calls <paramref name="add"/>: WinUI's <c>AddTabButtonClick</c>.</summary>
    /// <param name="tabs">The tab view.</param>
    /// <param name="add">Adds a tab to what the application builds the tabs from.</param>
    public static T OnAddTab<T>(this T tabs, Action add)
        where T : TabViewBase
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(add);
        tabs.SetAdd(add);
        return tabs;
    }

    /// <summary>Shows or hides the add button: WinUI's <c>IsAddTabButtonVisible</c>.</summary>
    /// <param name="tabs">The tab view.</param>
    /// <param name="visible">Whether it shows; tracked.</param>
    /// <exception cref="InvalidOperationException">The tab view has no add button.</exception>
    public static T AddButtonVisible<T>(this T tabs, Func<bool> visible)
        where T : TabViewBase
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(visible);
        (tabs.AddButton ?? throw new InvalidOperationException("The tab view has no add button: give it one with OnAddTab first.")).Visible(visible);
        return tabs;
    }

    /// <summary>Sets how wide the tabs are: WinUI's <c>TabWidthMode</c>.</summary>
    public static T TabWidthMode<T>(this T tabs, TabViewWidthMode mode)
        where T : TabViewBase
    {
        ArgumentNullException.ThrowIfNull(tabs);
        tabs.SetWidthMode(mode);
        return tabs;
    }

    /// <summary>Sets when closable tabs show their close button: WinUI's <c>CloseButtonOverlayMode</c>.</summary>
    public static T CloseButtonMode<T>(this T tabs, TabViewCloseButtonMode mode)
        where T : TabViewBase
    {
        ArgumentNullException.ThrowIfNull(tabs);
        tabs.SetCloseButtonMode(mode);
        return tabs;
    }
}
