using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Theming;
using static Fuju.UI;

namespace Gallery;

/// <summary>
/// The navigation pane: the pages by group, or the search results while the search box holds text; the settings at the
/// bottom. Fuju has no navigation view, so this one is composed from a scroller, rows and the selectable behaviour, and
/// is a candidate for the framework (WinUI's <c>NavigationView</c>).
/// </summary>
public sealed class NavigationPane(AppState state, Func<float> paneWidth) : Component
{
    private const float PillWidth = 3f;
    private const float PillHeight = 16f;
    private const float PillRadius = 1.5f;

    // Asymmetric stretch-and-slide matching WinUI NavigationView's selection indicator: leading edge arrives
    // quickly while the trailing edge follows more slowly, stretching the pill across items before settling.
    private static readonly Motion LeadingMotion = Motion.Milliseconds(167, Easing.FastOutSlowIn);
    private static readonly Motion TrailingMotion = Motion.Milliseconds(333, Easing.CubicBezier(0.25f, 0f, 0f, 1f));

    // Animated progress (0..1) of the top and bottom edges; endpoints remain anchored to live scrolled item
    // coordinates so scrolling concurrently never leaves the pill behind or causes a jump at settle.
    private Animated<float> _topProgress = null!;
    private Animated<float> _bottomProgress = null!;
    private PillHost _pillHost = null!;
    private CanvasNode _pillCanvas = null!;
    private Node? _trackedItem;
    private Scroller? _trackedScroll;
    private Scroller? _startScroll;
    private float _startScrollY;
    private float _startTop;
    private float _startBottom;
    private string? _pillPage;
    private bool _pillPlaced;
    private bool _crossingSeparator;
    private float _lastVisualTop;
    private float _lastVisualBottom;
    private Rect? _lastDrawnPill;

    /// <summary>The pill bounds in pane coordinates as last painted, for tests.</summary>
    internal Rect? CurrentPillRect => _lastDrawnPill;

    /// <summary>Whether the selection pill is currently animating between items, for tests.</summary>
    internal bool IsPillAnimating => _topProgress.IsRunning || _bottomProgress.IsRunning;

    private float OpenProgress() =>
        Math.Clamp((paneWidth() - GalleryTokens.CompactPaneWidth) / (GalleryTokens.PaneWidth - GalleryTokens.CompactPaneWidth), 0f, 1f);

    private bool ShowLabels() => paneWidth() > GalleryTokens.CompactPaneWidth + 0.5f;

    private float LabelOpacity() =>
        Math.Clamp((paneWidth() - (GalleryTokens.CompactPaneWidth + 8f)) / 72f, 0f, 1f);

    private float HeaderOpacity() => Math.Clamp((OpenProgress() - 0.35f) / 0.45f, 0f, 1f);

    private float SeparatorOpacity() => Math.Clamp(1f - (OpenProgress() / 0.35f), 0f, 1f);

    private bool ShowScrollBars() => state.Settings.PaneOpen && paneWidth() >= GalleryTokens.PaneWidth - 1f;

    /// <inheritdoc/>
    protected override Node Build()
    {
        _topProgress = Animated.Create(1f);
        _bottomProgress = Animated.Create(1f);

        var groups = new List<PageGroup>();
        foreach (PageInfo page in PageRegistry.All)
        {
            if (page.Group != PageGroup.Settings && !groups.Contains(page.Group))
                groups.Add(page.Group);
        }

        bool hasFirstGroup = groups.Count > 0;
        PageGroup firstGroup = hasFirstGroup ? groups[0] : default;

        Node column = Column(
                Show(() => state.Search.Length == 0,
                    () => ScrollView(Column(For(() => groups, g => g, g => Group(g, hasFirstGroup && g == firstGroup))).Padding(4, 0, 4, 8))
                        .ScrollBars(ShowScrollBars)
                        .Grow(),
                    () => ScrollView(Column(
                            Text(() => Results().Count == 0 ? "No results" : "Results")
                                .TextStyle(FluentTextStyles.BodyStrong)
                                .MaxLines(1)
                                .Padding(12, 8, 12, 4)
                                .Opacity(LabelOpacity)
                                .Visible(ShowLabels),
                            For(Results, p => p.Id, Item))
                        .Padding(4, 0, 4, 8))
                        .ScrollBars(ShowScrollBars)
                        .Grow()
                        .TestId("search-results")),
                Separator(),
                Column(For(() => PageRegistry.All.Where(p => p.Group == PageGroup.Settings), p => p.Id, Item)).Padding(4))
            .AlignItems(Align.Stretch);

        _pillCanvas = Canvas(DrawPill);
        _pillHost = new PillHost(column, _pillCanvas, SyncPillAfterLayout);
        Effect.Start(() =>
        {
            _ = state.CurrentPage;
            _ = state.Search;
            _ = paneWidth();
            _pillHost.RequestSync();
        });

        return _pillHost
            .Clip()
            .Role(Fuju.Accessibility.SemanticRole.Navigation)
            .AccessibleName("Pages")
            .TestId("navigation");
    }

    private List<PageInfo> Results()
    {
        string search = state.Search;
        var results = new List<PageInfo>();
        foreach (PageInfo page in PageRegistry.All)
        {
            if (page.Matches(search))
                results.Add(page);
        }

        return results;
    }

    private Node Group(PageGroup group, bool isFirst)
    {
        Node header = isFirst
            ? Stack(
                    Text(Groups.Title(group))
                        .TextStyle(FluentTextStyles.BodyStrong)
                        .MaxLines(1)
                        .Padding(12, 12, 12, 4)
                        .Heading(2)
                        .Opacity(HeaderOpacity))
                .AlignItems(Align.Stretch)
                .Height(() => 36f * OpenProgress())
                .Clip()
                .Visible(() => OpenProgress() > 0.001f)
            : Stack(
                    Text(Groups.Title(group))
                        .TextStyle(FluentTextStyles.BodyStrong)
                        .MaxLines(1)
                        .Padding(12, 12, 12, 4)
                        .Heading(2)
                        .Opacity(HeaderOpacity)
                        .Visible(() => OpenProgress() > 0.35f),
                    Separator()
                        .Padding(8, 0)
                        .AlignSelf(Align.Stretch, Align.Center)
                        .Opacity(SeparatorOpacity)
                        .Visible(() => OpenProgress() < 0.35f))
                .AlignItems(Align.Stretch)
                .Height(() => 17f + (19f * OpenProgress()))
                .Clip();

        return Column(
                header,
                For(() => PageRegistry.All.Where(p => p.Group == group), p => p.Id, Item))
            .AlignItems(Align.Stretch);
    }

    /// <summary>One page's row: its icon and title; the selection pill is painted by the pane-level overlay.</summary>
    private Node Item(PageInfo page)
    {
        bool Selected() => state.CurrentPage == page.Id;
        Node item = Stack(
                Row(
                    Icon(page.Icon?.Invoke() ?? FluentIcons.Document20Regular).Width(16).Height(16),
                    Text(page.Title)
                        .MaxLines(1)
                        .MaxWidth(GalleryTokens.PaneWidth - 60f)
                        .Opacity(LabelOpacity)
                        .Visible(ShowLabels))
                .Gap(12)
                .AlignItems(Align.Baseline) // The icon centred on the title's letters.
                .Padding(12, 0, 12, 0))
            .Height(36)
            .AlignItems(Align.Stretch)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Background(() => Selected() ? FluentColors.SubtleFillColorSecondary : FluentColors.SubtleFillColorTransparent)
            .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary))
            .Pressed(s => s.Background(FluentColors.SubtleFillColorTertiary).Foreground(FluentColors.TextFillColorSecondary))
            .FocusVisible(s => s.FocusVisual())
            .Selectable(Selected, () => { state.Navigate(page.Id); state.Search = ""; })
            .AccessibleName(page.Title)
            .ToolTip(page.Title)
            .TestId("nav:" + page.Id);

        return Stack(item).Padding(0, 2, 0, 2).AlignItems(Align.Stretch);
    }

    private void SyncPillAfterLayout()
    {
        string targetPage = state.CurrentPage;
        Node? item = FindSelectedItem(_pillHost.Children[0], "nav:" + targetPage, null, out Scroller? newScroll);
        if (item is null || !TryGetRectIn(item, _pillHost, out Rect itemRect))
        {
            _trackedItem = null;
            _trackedScroll = null;
            _startScroll = null;
            _crossingSeparator = false;
            _topProgress.Stop();
            _bottomProgress.Stop();
            _pillCanvas.Invalidate();
            return;
        }

        float targetTop = itemRect.Y + (itemRect.Height - PillHeight) * 0.5f;
        float targetBottom = targetTop + PillHeight;
        bool pageChanged = _pillPlaced && !string.Equals(_pillPage, targetPage, StringComparison.Ordinal);
        bool reduceMotion = _topProgress.Clock?.ReducesMotion == true;

        if (!pageChanged)
        {
            _trackedItem = item;
            _trackedScroll = newScroll;
            _pillPage = targetPage;
            _pillPlaced = true;
            if (!IsPillAnimating || reduceMotion)
            {
                _crossingSeparator = false;
                _startScroll = null;
                _topProgress.SnapTo(1f);
                _bottomProgress.SnapTo(1f);
                _lastVisualTop = targetTop;
                _lastVisualBottom = targetBottom;
            }

            _pillCanvas.Invalidate();
            return;
        }

        float startTop = targetTop;
        float startBottom = targetBottom;
        Scroller? startScroll = _trackedScroll;
        if (IsPillAnimating && TryGetLivePillRange(out float liveTop, out float liveBottom, out _))
        {
            startTop = liveTop;
            startBottom = liveBottom;
            if (startScroll is null)
                startScroll = _startScroll;
        }
        else if (_trackedItem is not null && TryGetRectIn(_trackedItem, _pillHost, out Rect prevRect))
        {
            startTop = prevRect.Y + (prevRect.Height - PillHeight) * 0.5f;
            startBottom = startTop + PillHeight;
        }
        else
        {
            startTop = _lastVisualTop;
            startBottom = _lastVisualBottom;
            startScroll = null;
        }

        bool crossingSeparator = !ReferenceEquals(startScroll, newScroll);
        if (crossingSeparator && startScroll is { IsMounted: true } srcScroll && TryGetRectIn(srcScroll, _pillHost, out Rect srcClip))
        {
            float maxTop = MathF.Max(srcClip.Y, srcClip.Bottom - PillHeight);
            startTop = Math.Clamp(startTop, srcClip.Y, maxTop);
            startBottom = startTop + PillHeight;
        }

        _trackedItem = item;
        _trackedScroll = newScroll;
        _pillPage = targetPage;
        _pillPlaced = true;

        if (reduceMotion || MathF.Abs(targetTop - startTop) < 0.5f)
        {
            _crossingSeparator = false;
            _startScroll = null;
            _topProgress.SnapTo(1f);
            _bottomProgress.SnapTo(1f);
            _lastVisualTop = targetTop;
            _lastVisualBottom = targetBottom;
        }
        else
        {
            _crossingSeparator = crossingSeparator;
            _startScroll = startScroll;
            _startScrollY = startScroll is { IsMounted: true } ss ? ss.ScrollOffset.Y : 0f;
            _startTop = startTop;
            _startBottom = startBottom;
            _topProgress.SnapTo(0f);
            _bottomProgress.SnapTo(0f);

            if (targetTop > startTop)
            {
                _ = _bottomProgress.AnimateTo(1f, LeadingMotion);
                _ = _topProgress.AnimateTo(1f, TrailingMotion);
            }
            else
            {
                _ = _topProgress.AnimateTo(1f, LeadingMotion);
                _ = _bottomProgress.AnimateTo(1f, TrailingMotion);
            }
        }

        _pillCanvas.Invalidate();
    }

    private bool TryGetLivePillRange(out float top, out float bottom, out Rect liveItemRect)
    {
        float pTop = _topProgress.Value;
        float pBottom = _bottomProgress.Value;
        if (_trackedScroll is { IsMounted: true } trackedScroller)
            _ = trackedScroller.ScrollOffset;
        if (_startScroll is { IsMounted: true } startScroller && !ReferenceEquals(startScroller, _trackedScroll))
            _ = startScroller.ScrollOffset;

        if (_trackedItem is null || !_pillPlaced || !TryGetRectIn(_trackedItem, _pillHost, out liveItemRect))
        {
            top = bottom = 0;
            liveItemRect = default;
            return false;
        }

        float liveTargetTop = liveItemRect.Y + (liveItemRect.Height - PillHeight) * 0.5f;
        float liveTargetBottom = liveTargetTop + PillHeight;
        if (!IsPillAnimating)
        {
            top = liveTargetTop;
            bottom = liveTargetBottom;
            return true;
        }

        float startShift = _startScroll is { IsMounted: true } activeStart ? _startScrollY - activeStart.ScrollOffset.Y : 0f;
        float liveStartTop = _startTop + startShift;
        float liveStartBottom = _startBottom + startShift;
        float rawTop = liveStartTop + ((liveTargetTop - liveStartTop) * pTop);
        float rawBottom = liveStartBottom + ((liveTargetBottom - liveStartBottom) * pBottom);
        top = MathF.Min(rawTop, rawBottom);
        bottom = MathF.Max(rawTop, rawBottom);
        return true;
    }

    private void DrawPill(CanvasContext canvas)
    {
        if (!TryGetLivePillRange(out float top, out float bottom, out Rect liveItemRect))
        {
            _lastDrawnPill = null;
            return;
        }

        if (!IsPillAnimating)
        {
            _crossingSeparator = false;
            _startScroll = null;
            _lastVisualTop = top;
            _lastVisualBottom = bottom;
        }

        float x = canvas.IsRightToLeft ? liveItemRect.Right - PillWidth : liveItemRect.X;
        var pill = new Rect(x, top, PillWidth, MathF.Max(PillWidth, bottom - top));

        Rect clipBounds = !_crossingSeparator && _trackedScroll is { IsMounted: true } scroll && TryGetRectIn(scroll, _pillHost, out Rect scrollClip)
            ? scrollClip
            : new Rect(0, 0, _pillHost.Bounds.Width, _pillHost.Bounds.Height);

        canvas.PushClip(clipBounds);
        canvas.FillRoundedRect(pill, new CornerRadii(PillRadius), canvas.Resolve(GalleryTokens.SelectionPill));
        canvas.PopClip();
        _lastDrawnPill = pill;
    }

    private static Node? FindSelectedItem(Node root, string testId, Scroller? currentScroll, out Scroller? itemScroll)
    {
        itemScroll = null;
        if (!root.IsVisible)
            return null;
        if (root is Scroller scroller)
            currentScroll = scroller;
        if (root.TestIdentifier == testId)
        {
            itemScroll = currentScroll;
            return root;
        }

        foreach (Node child in root.Children)
        {
            if (FindSelectedItem(child, testId, currentScroll, out itemScroll) is { } found)
                return found;
        }

        return null;
    }

    private static bool TryGetRectIn(Node node, Node ancestor, out Rect rect)
    {
        float x = 0;
        float y = 0;
        Size size = node.Bounds.Size;
        for (Node? current = node; current is not null && current != ancestor; current = current.Parent)
        {
            if (!current.IsVisible)
            {
                rect = default;
                return false;
            }

            Point origin = current.Bounds.Origin;
            x += origin.X;
            y += origin.Y;
            if (current.Parent == ancestor)
            {
                rect = new Rect(x, y, size.Width, size.Height);
                return true;
            }
        }

        rect = default;
        return false;
    }

    /// <summary>
    /// Lays out the navigation column first and keeps the zero-size canvas overlay untouched by hit-testing while
    /// refreshing pill coordinates after every layout pass.
    /// </summary>
    private sealed class PillHost : Fuju.Layout
    {
        private readonly Action _afterLayout;

        public PillHost(Node content, Node overlay, Action afterLayout)
        {
            _afterLayout = afterLayout;
            AddChild(content);
            AddChild(overlay);
        }

        public void RequestSync() => InvalidateLayout();

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            Size size = children[0].Measure(constraints);
            children[0].Place(0, 0);
            children[1].Measure(Constraints.Tight(default));
            children[1].Place(0, 0);
            _afterLayout();
            return size;
        }
    }
}

/// <summary>The page area: the current page's header and content in a scroller, on the layer that sits over the backdrop.</summary>
public sealed class PageHost(AppState state) : Component
{
    /// <inheritdoc/>
    protected override Node Build() =>
        Stack(
            Dynamic(() => PageRegistry.Find(state.CurrentPage) is { } page ? new PageView(page, state.Anchor) : null))
        .AlignItems(Align.Stretch)
        .Background(GalleryTokens.PageBackground)
        .Border(new Insets(1, 1, 0, 0), GalleryTokens.PageBorder)
        .CornerRadius(new RelativeCornerRadii(8, 0, 0, 0))
        .Clip()
        .TestId("page-host");
}

/// <summary>One page: its title and description, then its content, scrolled together.</summary>
public sealed class PageView(PageInfo page, string? anchor) : Component
{
    /// <summary>The page's own content.</summary>
    public Node Content { get; private set; } = null!;

    /// <inheritdoc/>
    protected override Node Build()
    {
        Content = page.Create();
        return ScrollView(
                Column(
                    Text(page.Title).TextStyle(FluentTextStyles.TitleLarge).Wrap().Heading(1).TestId("page-title"),
                    page.Description is { } description ? Text(description).Wrap().Color(FluentColors.TextFillColorSecondary) : Spacer().Height(0),
                    Content.AlignSelf(Align.Stretch))
                .Gap(12)
                .MaxWidth(GalleryTokens.ContentMaxWidth)
                .AlignItems(Align.Stretch)
                .Padding(36, 28, 36, 36))
            .TestId("page:" + page.Id);
    }

    /// <inheritdoc/>
    protected override void OnMount()
    {
        base.OnMount();
        if (anchor is not null && Find(this, anchor) is { } target)
            Scroller.BringIntoView(target, ScrollAlignment.Start);
    }

    private static Node? Find(Node node, string id)
    {
        if (node.TestIdentifier == id)
            return node;
        foreach (Node child in node.Children)
        {
            if (Find(child, id) is { } found)
                return found;
        }

        return null;
    }
}
