using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>One section label displayed along an <see cref="AnnotatedScrollBarNode"/>.</summary>
public sealed class AnnotatedScrollBarLabel
{
    /// <summary>Creates a section label mapped to a vertical scroll offset.</summary>
    /// <param name="content">The short label text shown along the rail (for example a letter, date, or heading).</param>
    /// <param name="scrollOffset">The vertical scroll offset in logical pixels to jump to when selected.</param>
    /// <exception cref="ArgumentNullException"><paramref name="content"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scrollOffset"/> is negative or <see cref="float.NaN"/>.</exception>
    public AnnotatedScrollBarLabel(string content, float scrollOffset)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (float.IsNaN(scrollOffset) || scrollOffset < 0f)
            throw new ArgumentOutOfRangeException(nameof(scrollOffset), "Scroll offset must be non-negative.");
        Content = content;
        ScrollOffset = scrollOffset;
    }

    /// <summary>
    /// Creates a section label shown as any content (an icon, a dot, two lines) mapped to a vertical scroll offset.
    /// </summary>
    /// <param name="content">The label's accessible name, and the detail callout's text while scrubbing its section.</param>
    /// <param name="scrollOffset">The vertical scroll offset in logical pixels to jump to when selected.</param>
    /// <param name="view">Makes what is shown along the rail; it is at least <see cref="AnnotatedScrollBarStyles.LabelHeight"/> tall.</param>
    /// <exception cref="ArgumentNullException"><paramref name="content"/> or <paramref name="view"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scrollOffset"/> is negative or <see cref="float.NaN"/>.</exception>
    public AnnotatedScrollBarLabel(string content, float scrollOffset, Func<Node> view)
        : this(content, scrollOffset)
    {
        ArgumentNullException.ThrowIfNull(view);
        View = view;
    }

    /// <summary>The label text shown along the bar, or the accessible name of a label with its own <see cref="View"/>.</summary>
    public string Content { get; }

    /// <summary>Makes what is shown along the rail in place of <see cref="Content"/>, if the label has its own content.</summary>
    public Func<Node>? View { get; }

    /// <summary>The vertical scroll offset associated with this label, in logical pixels.</summary>
    public float ScrollOffset { get; }
}

/// <summary>Provides the scroll offset and customizable text for the floating detail callout shown while scrubbing an <see cref="AnnotatedScrollBarNode"/>.</summary>
public sealed class AnnotatedScrollBarDetailEventArgs
{
    internal AnnotatedScrollBarDetailEventArgs()
    {
    }

    /// <summary>The vertical scroll offset currently scrubbed to, in logical pixels.</summary>
    public float ScrollOffset { get; internal set; }

    /// <summary>
    /// The text shown inside the floating detail callout beside the thumb, initialized to the active section label.
    /// Set to <see langword="null"/> or empty to suppress the callout for this offset.
    /// </summary>
    public string? Text { get; set; }
}

/// <summary>
/// What the floating detail callout of an <see cref="AnnotatedScrollBarNode"/> shows now, for a
/// <see cref="FluentModifiers.DetailTemplate"/>; every property is tracked, so content bound to it follows the pointer.
/// </summary>
public sealed class AnnotatedScrollBarDetail
{
    private readonly Signal<float> _scrollOffset = new(0f);
    private readonly Signal<AnnotatedScrollBarLabel?> _label = new(null);
    private readonly Signal<string?> _text = new(null);

    internal AnnotatedScrollBarDetail()
    {
    }

    /// <summary>The vertical scroll offset the callout is about, in logical pixels.</summary>
    public float ScrollOffset
    {
        get => _scrollOffset.Value;
        internal set => _scrollOffset.Value = value;
    }

    /// <summary>The label of the section at <see cref="ScrollOffset"/>, or <see langword="null"/> without labels.</summary>
    public AnnotatedScrollBarLabel? Label
    {
        get => _label.Value;
        internal set => _label.Value = value;
    }

    /// <summary>
    /// The callout's text: the label's <see cref="AnnotatedScrollBarLabel.Content"/>, or what a
    /// <see cref="FluentModifiers.DetailLabel"/> handler set.
    /// </summary>
    public string? Text
    {
        get => _text.Value;
        internal set => _text.Value = value;
    }
}

/// <summary>The Fluent 2 looks, tokens, and geometry of <see cref="AnnotatedScrollBarNode"/>.</summary>
public static class AnnotatedScrollBarStyles
{
    private static Style? s_root, s_track, s_thumb, s_thumbActive, s_thumbGhost, s_label, s_activeLabel, s_detailCallout;

    /// <summary>The width of the vertical scroll track rail, in logical pixels (matching <c>ScrollBarSize</c>).</summary>
    public const float TrackWidth = 12;

    /// <summary>The default width reserved for section labels beside the track rail, in logical pixels.</summary>
    public const float LabelAreaWidth = 48; // Ours: compact Fluent label column alongside the vertical track.

    /// <summary>The height allocated to each placed section label, in logical pixels.</summary>
    public const float LabelHeight = 20; // Ours: row height for single-line 12 px caption labels with 2 px padding.

    /// <summary>The minimum length of the scroll thumb, in logical pixels (matching WinUI's <c>ScrollBar</c>).</summary>
    public const float MinThumbLength = 30;

    /// <summary>The resting thumb width inside the track rail, in logical pixels.</summary>
    public const float ThumbRestWidth = 4; // Ours: pill width inside the 12 px track while idle.

    /// <summary>The active thumb width while dragging, in logical pixels.</summary>
    public const float ThumbActiveWidth = 6; // Source: ScrollBar_themeresources.xaml, panning thumb thickness 6.

    /// <summary>Vertical padding at the top and bottom ends of the track rail, in logical pixels.</summary>
    public const float TrackPadding = 4; // Ours: vertical inset from track ends to thumb travel bounds.

    /// <summary>Horizontal gap between the bar and the floating detail callout popup, in logical pixels.</summary>
    public const float DetailTooltipGap = 8; // Ours: spacing between the thumb rail and floating tooltip callout.

    /// <summary>Track rail background fill: <c>SubtleFillColorSecondary</c>, Window in high contrast.</summary>
    public static readonly ColorToken TrackFill =
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Window);

    /// <summary>Resting thumb fill: <c>ControlStrongFillColorDefault</c>, ButtonText in high contrast.</summary>
    public static readonly ColorToken ThumbFill =
        ColorToken.DefineAlias(FluentColors.ControlStrongFillColorDefault, HighContrastRole.ButtonText);

    /// <summary>Active thumb fill while scrubbing: <c>AccentFillColorDefault</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken ThumbActiveFill =
        ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight);

    /// <summary>Section label foregrounds across rest, hover, pressed, and disabled states.</summary>
    public static readonly StateTokens LabelForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Active section label foreground: <c>AccentTextFillColorPrimary</c>, HighlightText in high contrast.</summary>
    public static readonly ColorToken ActiveLabelForeground =
        ColorToken.DefineAlias(FluentColors.AccentTextFillColorPrimary, HighContrastRole.HighlightText);

    /// <summary>Section label backgrounds across rest, hover, pressed, and disabled states.</summary>
    public static readonly StateTokens LabelBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>Active section label background: <c>SubtleFillColorSecondary</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken ActiveLabelBackground =
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight);

    /// <summary>Floating detail callout surface fill: <c>ControlSolidFillColorDefault</c>, Window in high contrast.</summary>
    public static readonly ColorToken DetailSurface =
        ColorToken.DefineAlias(FluentColors.ControlSolidFillColorDefault, HighContrastRole.Window);

    /// <summary>Floating detail callout border stroke: <c>SurfaceStrokeColorFlyout</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken DetailBorder =
        ColorToken.DefineAlias(FluentColors.SurfaceStrokeColorFlyout, HighContrastRole.WindowText);

    /// <summary>Floating detail callout text foreground: <c>TextFillColorPrimary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken DetailForeground =
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.WindowText);

    /// <summary>Root container style with focus visual.</summary>
    public static Style Root => s_root ??= Freeze(new Style()
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>Vertical track rail style.</summary>
    public static Style Track => s_track ??= Freeze(new Style()
        .Background(TrackFill)
        .CornerRadius(6));

    /// <summary>Resting thumb pill style.</summary>
    public static Style Thumb => s_thumb ??= Freeze(new Style()
        .Background(ThumbFill)
        .CornerRadius(2)
        .Cursor(CursorShape.Arrow));

    /// <summary>Active thumb pill style while dragging.</summary>
    public static Style ThumbActive => s_thumbActive ??= Freeze(new Style()
        .Background(ThumbActiveFill)
        .CornerRadius(3)
        .Cursor(CursorShape.Arrow));

    /// <summary>The pill showing where a press at the pointer would put the thumb.</summary>
    public static Style ThumbGhost => s_thumbGhost ??= Freeze(new Style()
        // Source: AnnotatedScrollBar.xaml, PART_VerticalThumbGhost is filled with AccentFillColorDisabledBrush.
        .Background(FluentColors.AccentFillColorDisabled)
        .CornerRadius(2)
        .Cursor(CursorShape.Arrow));

    /// <summary>Inactive section label button style.</summary>
    public static Style Label => s_label ??= Freeze(new Style()
        .Background(LabelBackground.Rest)
        .Foreground(LabelForeground.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Padding(new Insets(4, 2, 6, 2))
        .FontSize(12)
        .Cursor(CursorShape.PointingHand)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(s => s.Background(LabelBackground.Hover).Foreground(LabelForeground.Hover))
        .Pressed(s => s.Background(LabelBackground.Pressed).Foreground(LabelForeground.Pressed))
        .Disabled(s => s.Background(LabelBackground.Disabled).Foreground(LabelForeground.Disabled)));

    /// <summary>Active section label style.</summary>
    public static Style ActiveLabel => s_activeLabel ??= Freeze(new Style()
        .Background(ActiveLabelBackground)
        .Foreground(ActiveLabelForeground)
        .FontWeight(600)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Padding(new Insets(4, 2, 6, 2))
        .FontSize(12)
        .Cursor(CursorShape.PointingHand)
        .Disabled(s => s.Background(LabelBackground.Disabled).Foreground(LabelForeground.Disabled)));

    /// <summary>Floating detail callout tooltip style.</summary>
    public static Style DetailCallout => s_detailCallout ??= Freeze(new Style()
        .Background(DetailSurface)
        .Border(1, DetailBorder)
        .Foreground(DetailForeground)
        .BackgroundInsideBorder()
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Padding(new Insets(10, 6))
        .FontSize(14)
        .FontWeight(600)
        .Elevation(FluentElevation.Tooltip));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// Creates an annotated vertical scroll bar that displays clickable section labels beside the thumb track and shows
    /// a floating detail callout while scrubbing (WinUI's <c>AnnotatedScrollBar</c>).
    /// </summary>
    /// <param name="labels">Provides the section labels and their target vertical offsets; tracked.</param>
    /// <param name="scrollOffset">Reads the current vertical scroll offset; tracked.</param>
    /// <param name="maximumOffset">Reads the maximum vertical scroll offset; tracked.</param>
    /// <param name="viewportHeight">Reads the viewport height in logical pixels; tracked.</param>
    /// <param name="scrollTo">Scrolls the controlled view to a clamped vertical offset.</param>
    /// <param name="smallChange">Keyboard arrow step in logical pixels.</param>
    /// <param name="labelAreaWidth">Width allocated to the label rail, in logical pixels.</param>
    public static AnnotatedScrollBarNode AnnotatedScrollBar(
        Func<IReadOnlyList<AnnotatedScrollBarLabel>> labels,
        Func<float> scrollOffset,
        Func<float> maximumOffset,
        Func<float> viewportHeight,
        Action<float> scrollTo,
        float smallChange = 40f,
        float labelAreaWidth = AnnotatedScrollBarStyles.LabelAreaWidth)
    {
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentNullException.ThrowIfNull(scrollOffset);
        ArgumentNullException.ThrowIfNull(maximumOffset);
        ArgumentNullException.ThrowIfNull(viewportHeight);
        ArgumentNullException.ThrowIfNull(scrollTo);
        if (float.IsNaN(smallChange) || smallChange <= 0f)
            throw new ArgumentOutOfRangeException(nameof(smallChange), "Small change must be positive.");
        if (float.IsNaN(labelAreaWidth) || labelAreaWidth < 0f)
            throw new ArgumentOutOfRangeException(nameof(labelAreaWidth), "Label area width must be non-negative.");

        return new AnnotatedScrollBarNode(labels, scrollOffset, maximumOffset, viewportHeight, scrollTo, smallChange, labelAreaWidth);
    }

    /// <summary>Creates an <see cref="AnnotatedScrollBarNode"/> synchronized to a scrolling container or lazy list.</summary>
    /// <param name="scroller">The <see cref="ScrollViewNode"/> or <see cref="ListNode"/> to control.</param>
    /// <param name="labels">Provides the section labels and their target vertical offsets; tracked.</param>
    /// <param name="smallChange">Keyboard arrow step in logical pixels.</param>
    /// <param name="labelAreaWidth">Width allocated to the label rail, in logical pixels.</param>
    public static AnnotatedScrollBarNode AnnotatedScrollBar(
        Scroller scroller,
        Func<IReadOnlyList<AnnotatedScrollBarLabel>> labels,
        float smallChange = 40f,
        float labelAreaWidth = AnnotatedScrollBarStyles.LabelAreaWidth)
    {
        ArgumentNullException.ThrowIfNull(scroller);
        ArgumentNullException.ThrowIfNull(labels);
        AnnotatedScrollBarNode bar = AnnotatedScrollBar(
            labels,
            () => scroller.ScrollOffset.Y,
            () => scroller.MaxScrollOffset.Y,
            () => scroller.ViewportSize.Height,
            y => scroller.ScrollTo(Reactive.Untracked(() => scroller.ScrollOffset.X), y),
            smallChange,
            labelAreaWidth);
        bar.Controlled = scroller;
        return bar;
    }

    /// <summary>Creates an <see cref="AnnotatedScrollBarNode"/> synchronized to a <see cref="ListViewNode{T, TKey}"/>.</summary>
    /// <typeparam name="T">The list item type.</typeparam>
    /// <typeparam name="TKey">The item key type.</typeparam>
    /// <param name="listView">The list view whose virtualized <see cref="ListViewNode{T, TKey}.Items"/> list is controlled.</param>
    /// <param name="labels">Provides the section labels and their target vertical offsets; tracked.</param>
    /// <param name="smallChange">Keyboard arrow step in logical pixels.</param>
    /// <param name="labelAreaWidth">Width allocated to the label rail, in logical pixels.</param>
    public static AnnotatedScrollBarNode AnnotatedScrollBar<T, TKey>(
        ListViewNode<T, TKey> listView,
        Func<IReadOnlyList<AnnotatedScrollBarLabel>> labels,
        float smallChange = 40f,
        float labelAreaWidth = AnnotatedScrollBarStyles.LabelAreaWidth)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(listView);
        return AnnotatedScrollBar(listView.Items, labels, smallChange, labelAreaWidth);
    }
}

public static partial class FluentModifiers
{
    /// <summary>Registers a handler to customize or suppress the floating detail callout shown while scrubbing an <see cref="AnnotatedScrollBarNode"/>.</summary>
    public static AnnotatedScrollBarNode DetailLabel(
        this AnnotatedScrollBarNode bar,
        Action<AnnotatedScrollBarDetailEventArgs> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        bar.DetailLabelRequested += handler;
        return bar;
    }

    /// <summary>
    /// Shows content of the application's own in the floating detail callout, such as a thumbnail above a date. The
    /// content is made each time the callout opens and follows the pointer by reading <see cref="AnnotatedScrollBarDetail"/>.
    /// A <see cref="DetailLabel"/> handler that leaves <see cref="AnnotatedScrollBarDetailEventArgs.Text"/> empty still
    /// suppresses the callout.
    /// </summary>
    public static AnnotatedScrollBarNode DetailTemplate(
        this AnnotatedScrollBarNode bar,
        Func<AnnotatedScrollBarDetail, Node> template)
    {
        ArgumentNullException.ThrowIfNull(template);
        bar.DetailContent = template;
        return bar;
    }
}

/// <summary>
/// A Fluent 2 vertical annotated scroll bar made by <see cref="FluentUI.AnnotatedScrollBar(Func{IReadOnlyList{AnnotatedScrollBarLabel}}, Func{float}, Func{float}, Func{float}, Action{float}, float, float)"/>:
/// interactive section labels beside a scrubbable vertical track with a floating detail callout.
/// </summary>
/// <remarks>
/// Accessibility: role <see cref="SemanticRole.ScrollBar"/> with vertical orientation, numeric range, and
/// <see cref="SemanticActions.Increment"/>, <see cref="SemanticActions.Decrement"/> and
/// <see cref="SemanticActions.SetValue"/> actions. Made for a <see cref="Fuju.Scroller"/> or a list view, it controls
/// that scroll view (<see cref="AccessibleElement.Controls"/>); made from functions, it controls what
/// <c>.Controls(node)</c> names.
/// </remarks>
public sealed class AnnotatedScrollBarNode : Layout, ISemanticBehaviour
{
    private const float PageFraction = 0.875f;

    private readonly Func<IReadOnlyList<AnnotatedScrollBarLabel>> _labels;
    private readonly Action<float> _scrollTo;
    private readonly float _smallChange;
    private readonly LabelRailNode _labelRail;
    private readonly StackLayout _track;
    private readonly StackLayout _thumb;
    private readonly StackLayout _ghost;
    private readonly PopupNode _detailPopup;

    private readonly List<LabelEntry> _entries = [];
    private readonly List<AnnotatedScrollBarLabel> _visibleLabels = [];
    private readonly Signal<bool> _isDragging = new(false);
    private readonly Signal<bool> _detailOpen = new(false);
    private readonly AnnotatedScrollBarDetail _detail = new();
    private readonly Signal<bool> _hasDetail = new(false);
    private readonly Signal<float> _detailAnchorY = new(0f);
    private readonly Signal<int> _activeIndex = new(-1);
    private readonly AnnotatedScrollBarDetailEventArgs _detailArgs = new();

    private float _labelAreaWidth;

    // The pointer over the track, not dragging: where the preview is, in the bar's coordinates.
    private float? _hoverY;

    internal Func<AnnotatedScrollBarDetail, Node>? DetailContent;

    // The scroll view this bar scrolls, when it was made for one: what it controls.
    internal Scroller? Controlled;
    private float _cachedOffset;
    private float _cachedMaxOffset;
    private float _cachedViewport;

    // Thumb drag snapshot captured on DragPhase.Started.
    private float _dragTrackTop;
    private float _dragThumbLength;
    private float _dragTravel;
    private float _dragGrabOffset;

    internal AnnotatedScrollBarNode(
        Func<IReadOnlyList<AnnotatedScrollBarLabel>> labels,
        Func<float> scrollOffset,
        Func<float> maximumOffset,
        Func<float> viewportHeight,
        Action<float> scrollTo,
        float smallChange,
        float labelAreaWidth)
    {
        _labels = labels;
        _scrollTo = scrollTo;
        _smallChange = smallChange;
        _labelAreaWidth = labelAreaWidth;

        _labelRail = new LabelRailNode(this) { ClipsContent = true };
        _track = UI.Stack().Style(AnnotatedScrollBarStyles.Track).Focusable(false);
        _thumb = UI.Stack().Style(() => _isDragging.Value ? AnnotatedScrollBarStyles.ThumbActive : AnnotatedScrollBarStyles.Thumb).Focusable(false);
        _track.Draggable(OnTrackDrag, threshold: 0);
        _thumb.Draggable(OnTrackDrag, threshold: 0);

        _ghost = UI.Stack().Style(AnnotatedScrollBarStyles.ThumbGhost).Focusable(false).AccessibilityHidden();
        // The ghost lies over the track, so a press on it is a press on the track.
        _ghost.Draggable(OnTrackDrag, threshold: 0);
        _ghost.IsVisible = false;

        _detailPopup = UI.ShowPopup(
            () => _detailOpen.Value && _hasDetail.Value,
            BuildDetailCallout,
            new PopupOptions
            {
                Direction = PopupDirection.Start,
                Align = PopupAlign.Start,
                Gap = AnnotatedScrollBarStyles.DetailTooltipGap,
                Margin = ToolTipStyles.SurfaceMargin,
                LightDismiss = false,
                TakesKeyboard = false,
                Anchor = this,
                Offset = () => new Point(0, _detailAnchorY.Value),
                Backdrop = ToolTipStyles.Backdrop,
            });

        AddChild(_labelRail);
        AddChild(_track);
        AddChild(_ghost);
        AddChild(_thumb);
        AddChild(_detailPopup);

        this.Style(AnnotatedScrollBarStyles.Root)
            .Focusable(true)
            .OnScroll(OnWheel)
            .OnPointerMoved(OnPointerHover)
            .OnControlKeyDown(OnKey);
        SemanticBehaviour = this;
        var probe = new HoverProbe(this);
        probe.InteractionStateFrom(this);
        AddChild(probe);

        Effect.Start(SyncLabels);
        Binding<float>.Start(this, scrollOffset, static (n, v) => ((AnnotatedScrollBarNode)n).OnOffsetChanged(v));
        Binding<float>.Start(this, maximumOffset, static (n, v) => ((AnnotatedScrollBarNode)n).OnMaxOffsetChanged(v));
        Binding<float>.Start(this, viewportHeight, static (n, v) => ((AnnotatedScrollBarNode)n).OnViewportChanged(v));
    }

    /// <summary>Raised when computing the floating detail callout text for a scrubbed scroll offset.</summary>
    public event Action<AnnotatedScrollBarDetailEventArgs>? DetailLabelRequested;

    /// <summary>The vertical track rail node.</summary>
    public Node Track => _track;

    /// <summary>The draggable thumb node.</summary>
    public Node Thumb => _thumb;

    /// <summary>The width reserved for the section label rail, in logical pixels.</summary>
    public float LabelAreaWidth
    {
        get => _labelAreaWidth;
        set
        {
            if (float.IsNaN(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value), "Label area width must be non-negative.");
            if (value == _labelAreaWidth)
                return;
            _labelAreaWidth = value;
            InvalidateLayout();
        }
    }

    /// <summary>The subset of labels currently visible after collision culling, ordered by scroll offset.</summary>
    public IReadOnlyList<AnnotatedScrollBarLabel> VisibleLabels => _visibleLabels;

    /// <summary>The active label corresponding to the current scroll offset, or <see langword="null"/> when no labels exist.</summary>
    public AnnotatedScrollBarLabel? ActiveLabel
    {
        get
        {
            int idx = _activeIndex.Peek();
            return idx >= 0 && idx < _entries.Count ? _entries[idx].Label : null;
        }
    }

    /// <summary>Whether the floating detail callout is currently open.</summary>
    public bool IsDetailVisible => _detailPopup.IsOpen;

    /// <summary>The current detail callout text, if any.</summary>
    public string? DetailText => _detail.Text;

    private Node BuildDetailCallout() =>
        UI.Stack(DetailContent is { } template
                ? Reactive.Untracked(() => template(_detail))
                : UI.Text(() => _detail.Text ?? string.Empty).MaxLines(1))
            .Style(AnnotatedScrollBarStyles.DetailCallout);

    private void SyncLabels()
    {
        IReadOnlyList<AnnotatedScrollBarLabel> source = _labels();
        var sorted = new List<SortEntry>(source.Count);
        for (int i = 0; i < source.Count; i++)
        {
            AnnotatedScrollBarLabel? item = source[i] ?? throw new ArgumentNullException(nameof(source), "A scroll bar label cannot be null.");
            sorted.Add(new SortEntry(item, i));
        }

        sorted.Sort();

        _ = Reactive.Untracked<int>(() =>
        {
            for (int i = 0; i < _entries.Count; i++)
                _labelRail.RemoveLabel(_entries[i].Node);
            _entries.Clear();

            for (int i = 0; i < sorted.Count; i++)
            {
                int index = i;
                AnnotatedScrollBarLabel label = sorted[i].Label;
                // The button's name says what the label is; its own content adds nothing to read.
                Node content = label.View is { } view
                    ? UI.Stack(view()).AccessibilityHidden()
                    : UI.Text(label.Content).MaxLines(1);
                RowLayout item = UI.Row(content)
                    .AlignItems(Align.Center)
                    .Justify(Justify.End)
                    .Style(() => _activeIndex.Value == index ? AnnotatedScrollBarStyles.ActiveLabel : AnnotatedScrollBarStyles.Label)
                    .Focusable(false)
                    .Clickable(() => ScrollToClamped(label.ScrollOffset))
                    .Semantics(s => s.Role(SemanticRole.Button).Name(label.Content));
                _entries.Add(new LabelEntry(label, item));
                _labelRail.AddLabel(item);
            }

            UpdateActiveIndex();
            _labelRail.InvalidateLabels();
            InvalidateLayout();
            return 0;
        });
    }

    private void OnOffsetChanged(float offset)
    {
        _cachedOffset = float.IsNaN(offset) ? 0f : offset;
        UpdateActiveIndex();
        if (_isDragging.Peek())
            UpdateDetail(_cachedOffset, ThumbTop(_cachedOffset));
        InvalidateLayout();
        InvalidateSemantics();
    }

    private void OnMaxOffsetChanged(float maxOffset)
    {
        _cachedMaxOffset = float.IsNaN(maxOffset) ? 0f : MathF.Max(0f, maxOffset);
        UpdateActiveIndex();
        _labelRail.InvalidateLabels();
        InvalidateLayout();
        InvalidateSemantics();
    }

    private void OnViewportChanged(float viewportHeight)
    {
        _cachedViewport = float.IsNaN(viewportHeight) ? 0f : MathF.Max(0f, viewportHeight);
        InvalidateLayout();
        InvalidateSemantics();
    }

    private void UpdateActiveIndex()
    {
        _activeIndex.Value = ResolveActiveIndex(_cachedOffset);
    }

    private int ResolveActiveIndex(float offset)
    {
        if (_entries.Count == 0)
            return -1;
        int chosen = 0;
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].Label.ScrollOffset <= offset + 0.5f)
                chosen = i;
            else
                break;
        }

        return chosen;
    }

    // Sets what the callout says about an offset and where it stands, at a height in the bar.
    private void UpdateDetail(float offset, float anchorY)
    {
        int idx = ResolveActiveIndex(offset);
        AnnotatedScrollBarLabel? label = idx >= 0 && idx < _entries.Count ? _entries[idx].Label : null;
        string? text = label?.Content;
        bool shown = !string.IsNullOrEmpty(text) || DetailContent is not null;
        if (DetailLabelRequested is { } handler)
        {
            _detailArgs.ScrollOffset = offset;
            _detailArgs.Text = text;
            handler(_detailArgs);
            text = _detailArgs.Text;
            shown = !string.IsNullOrEmpty(text);
        }

        _detail.ScrollOffset = offset;
        _detail.Label = label;
        _detail.Text = string.IsNullOrEmpty(text) ? null : text;
        _hasDetail.Value = shown;
        _detailAnchorY.Value = Math.Clamp(anchorY, 0f, MathF.Max(0f, Bounds.Size.Height - 28f));
    }

    private float ThumbTop(float offset)
    {
        ComputeThumbGeometry(Bounds.Size.Height, offset, out float thumbY, out _);
        return thumbY;
    }

    // A pointer resting over the track sees where a press would go before pressing. Source: WinUI,
    // AnnotatedScrollBar::OnVerticalGridPointerMoved shows the detail label and a ghost thumb on hover.
    private void OnPointerHover(PointerEventArgs e)
    {
        if (_isDragging.Peek() || e.PointerType == PointerType.Touch || !IsEffectivelyEnabled)
            return;

        Point local = _track.PointFromWindow(e.WindowPosition);
        float max = MathF.Max(0f, _cachedMaxOffset);
        if (local.X < 0f || local.X > _track.Bounds.Size.Width || max <= 0f)
        {
            EndHover();
            return;
        }

        ComputeThumbGeometry(_track.Bounds.Size.Height, _cachedOffset, out float thumbY, out float length);
        bool onThumb = local.Y >= thumbY && local.Y <= thumbY + length;
        float travel = MathF.Max(0f, _track.Bounds.Size.Height - (2f * AnnotatedScrollBarStyles.TrackPadding) - length);
        float fraction = travel > 0f
            ? Math.Clamp((local.Y - (length * 0.5f) - AnnotatedScrollBarStyles.TrackPadding) / travel, 0f, 1f)
            : 0f;

        // A press on the thumb takes hold of it where it is.
        float target = onThumb ? _cachedOffset : fraction * max;
        _hoverY = onThumb ? thumbY : AnnotatedScrollBarStyles.TrackPadding + (travel * fraction);
        _ghost.IsVisible = !onThumb;
        UpdateDetail(target, _hoverY.Value);
        _detailOpen.Value = true;
        InvalidateLayout();
    }

    private void EndHover()
    {
        if (_hoverY is null)
            return;
        _hoverY = null;
        _ghost.IsVisible = false;
        if (!_isDragging.Peek())
            _detailOpen.Value = false;
        InvalidateLayout();
    }

    private void OnHoverStateChanged()
    {
        if (GetInteraction() is not { IsHovered: true })
            EndHover();
    }

    private void ComputeThumbGeometry(float height, float offset, out float thumbY, out float thumbLength)
    {
        float max = MathF.Max(0f, _cachedMaxOffset);
        float current = Math.Clamp(offset, 0f, max);
        float viewport = MathF.Max(0f, _cachedViewport);
        float trackTop = AnnotatedScrollBarStyles.TrackPadding;
        float trackSpan = MathF.Max(0f, height - (2f * trackTop));
        float total = max + viewport;
        float ratio = total > 0f ? MathF.Min(1f, viewport / total) : 1f;
        thumbLength = MathF.Min(trackSpan, MathF.Max(AnnotatedScrollBarStyles.MinThumbLength, trackSpan * ratio));
        float travel = MathF.Max(0f, trackSpan - thumbLength);
        float progress = max > 0f ? current / max : 0f;
        thumbY = trackTop + (travel * progress);
    }

    private void ScrollToClamped(float offset)
    {
        if (!IsEffectivelyEnabled)
            return;
        float clamped = Math.Clamp(offset, 0f, MathF.Max(0f, _cachedMaxOffset));
        _scrollTo(clamped);
    }

    private void OnTrackDrag(DragEventArgs e)
    {
        if (!IsEffectivelyEnabled)
            return;
        if (e.Phase == DragPhase.Started)
            EndHover();
        float localY = _track.PointFromWindow(e.WindowPosition).Y;
        float max = MathF.Max(0f, _cachedMaxOffset);

        switch (e.Phase)
        {
            case DragPhase.Started:
            {
                float trackHeight = _track.Bounds.Size.Height;
                ComputeThumbGeometry(trackHeight, _cachedOffset, out float thumbY, out float thumbLen);
                float trackTop = AnnotatedScrollBarStyles.TrackPadding;
                float trackSpan = MathF.Max(0f, trackHeight - (2f * trackTop));
                _dragTrackTop = trackTop;
                _dragThumbLength = thumbLen;
                _dragTravel = MathF.Max(0f, trackSpan - thumbLen);

                if (localY >= thumbY && localY <= thumbY + thumbLen)
                {
                    _dragGrabOffset = localY - thumbY;
                    _isDragging.Value = true;
                    _detailOpen.Value = true;
                    UpdateDetail(_cachedOffset, ThumbTop(_cachedOffset));
                }
                else
                {
                    _dragGrabOffset = thumbLen * 0.5f;
                    _isDragging.Value = true;
                    _detailOpen.Value = true;
                    float target = OffsetFromTrackPointer(localY, max);
                    ScrollToClamped(target);
                    UpdateDetail(target, ThumbTop(target));
                }

                InvalidateLayout();
                break;
            }
            case DragPhase.Moved:
                if (_isDragging.Peek())
                {
                    float target = OffsetFromTrackPointer(localY, max);
                    ScrollToClamped(target);
                    UpdateDetail(target, ThumbTop(target));
                }

                break;
            case DragPhase.Ended:
            case DragPhase.Cancelled:
                _isDragging.Value = false;
                _detailOpen.Value = false;
                InvalidateLayout();
                break;
        }
    }

    private float OffsetFromTrackPointer(float localY, float max)
    {
        if (_dragTravel <= 0f || max <= 0f)
            return 0f;
        float desiredTop = localY - _dragGrabOffset;
        float fraction = Math.Clamp((desiredTop - _dragTrackTop) / _dragTravel, 0f, 1f);
        return fraction * max;
    }

    private void OnWheel(ScrollEventArgs e)
    {
        if (!IsEffectivelyEnabled || e.DeltaY == 0f || _cachedMaxOffset <= 0f)
            return;
        ScrollToClamped(_cachedOffset + e.DeltaY);
        e.Handled = true;
    }

    private void OnKey(KeyEventArgs e)
    {
        if (!IsEffectivelyEnabled)
            return;
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;

        float max = MathF.Max(0f, _cachedMaxOffset);
        float page = _cachedViewport > 0f ? _cachedViewport * PageFraction : _smallChange * 4f;
        float? target = e.Key.Named switch
        {
            NamedKey.ArrowUp => _cachedOffset - _smallChange,
            NamedKey.ArrowDown => _cachedOffset + _smallChange,
            NamedKey.PageUp => _cachedOffset - page,
            NamedKey.PageDown => _cachedOffset + page,
            NamedKey.Home => 0f,
            NamedKey.End => max,
            _ => null,
        };
        if (target is null)
            return;

        ScrollToClamped(target.Value);
        e.Handled = true;
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _isDragging.Value = false;
        _detailOpen.Value = false;
        _hoverY = null;
        _ghost.IsVisible = false;
        base.OnUnmount();
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        float height = constraints.HasBoundedHeight ? constraints.MaxHeight : 300f;
        Size own = constraints.Constrain(new Size(_labelAreaWidth + AnnotatedScrollBarStyles.TrackWidth, height));
        float trackWidth = MathF.Min(AnnotatedScrollBarStyles.TrackWidth, own.Width);
        float labelWidth = MathF.Max(0f, own.Width - trackWidth);

        ComputeThumbGeometry(own.Height, _cachedOffset, out float thumbY, out float thumbLength);
        float thumbWidth = MathF.Min(
            _isDragging.Peek() ? AnnotatedScrollBarStyles.ThumbActiveWidth : AnnotatedScrollBarStyles.ThumbRestWidth,
            trackWidth);
        float thumbX = labelWidth + ((trackWidth - thumbWidth) * 0.5f);

        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            if (child.Node == _labelRail)
            {
                child.Measure(Constraints.Tight(new Size(labelWidth, own.Height)));
                child.Place(0f, 0f);
            }
            else if (child.Node == _track)
            {
                child.Measure(Constraints.Tight(new Size(trackWidth, own.Height)));
                child.Place(labelWidth, 0f);
            }
            else if (child.Node == _ghost)
            {
                child.Measure(Constraints.Tight(new Size(MathF.Min(AnnotatedScrollBarStyles.ThumbRestWidth, trackWidth), thumbLength)));
                child.Place(labelWidth + ((trackWidth - MathF.Min(AnnotatedScrollBarStyles.ThumbRestWidth, trackWidth)) * 0.5f), _hoverY ?? 0f);
            }
            else if (child.Node == _thumb)
            {
                child.Measure(Constraints.Tight(new Size(thumbWidth, thumbLength)));
                child.Place(thumbX, thumbY);
            }
        }

        return own;
    }

    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        float max = MathF.Max(0f, _cachedMaxOffset);
        float current = Math.Clamp(_cachedOffset, 0f, max);
        float large = _cachedViewport > 0f ? _cachedViewport * PageFraction : _smallChange * 4f;
        semantics.Role(SemanticRole.ScrollBar)
            .Orientation(Orientation.Vertical)
            .Range(current, 0, max, _smallChange, large)
            .Actions(SemanticActions.SetValue | SemanticActions.Increment | SemanticActions.Decrement);
        if (Controlled is { } scroller)
            semantics.Controls(scroller);
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        if (!IsEffectivelyEnabled)
            return false;
        switch (request.Action)
        {
            case SemanticAction.Increment:
                ScrollToClamped(_cachedOffset + _smallChange);
                return true;
            case SemanticAction.Decrement:
                ScrollToClamped(_cachedOffset - _smallChange);
                return true;
            case SemanticAction.SetValue when request.Text is null && double.IsFinite(request.Number):
                ScrollToClamped((float)request.Number);
                return true;
            default:
                return false;
        }
    }

    // Told when the bar's hover state changes: the preview goes with the pointer.
    private sealed class HoverProbe : Node
    {
        private readonly AnnotatedScrollBarNode _owner;

        public HoverProbe(AnnotatedScrollBarNode owner)
        {
            _owner = owner;
            MarkAsFragment();
        }

        protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;

        protected override void OnStateSourceChanged() => _owner.OnHoverStateChanged();
    }

    private readonly struct SortEntry(AnnotatedScrollBarLabel label, int index) : IComparable<SortEntry>
    {
        public AnnotatedScrollBarLabel Label { get; } = label;

        private int Index { get; } = index;

        public int CompareTo(SortEntry other)
        {
            int cmp = Label.ScrollOffset.CompareTo(other.Label.ScrollOffset);
            return cmp != 0 ? cmp : Index.CompareTo(other.Index);
        }
    }

    private sealed class LabelEntry(AnnotatedScrollBarLabel label, RowLayout node)
    {
        public AnnotatedScrollBarLabel Label { get; } = label;

        public RowLayout Node { get; } = node;
    }

    /// <summary>Positions visible section labels along the rail height and hides labels that collide.</summary>
    private sealed class LabelRailNode(AnnotatedScrollBarNode owner) : Node
    {
        public void AddLabel(Node child) => AddChild(child);

        public void RemoveLabel(Node child) => Detach(child);

        public void InvalidateLabels() => InvalidateLayout();

        protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
        {
            Size own = constraints.Constrain(new Size(
                constraints.HasBoundedWidth ? constraints.MaxWidth : owner._labelAreaWidth,
                constraints.HasBoundedHeight ? constraints.MaxHeight : 300f));

            owner._visibleLabels.Clear();
            int count = owner._entries.Count;
            if (count == 0)
                return own;

            float trackTop = AnnotatedScrollBarStyles.TrackPadding;
            float trackSpan = MathF.Max(0f, own.Height - (2f * trackTop));
            float labelHeight = AnnotatedScrollBarStyles.LabelHeight;
            float max = MathF.Max(0f, owner._cachedMaxOffset);
            float lastBottom = float.NegativeInfinity;

            for (int i = 0; i < count; i++)
            {
                LabelEntry entry = owner._entries[i];
                // A text label has a fixed row; a label with its own content is as tall as that content.
                float height = labelHeight;
                if (entry.Label.View is not null && own.Width > 0f && own.Height >= labelHeight)
                {
                    entry.Node.IsVisible = true;
                    height = entry.Node.Measure(pass, new Constraints(own.Width, own.Width, labelHeight, own.Height)).Height;
                }

                float travel = MathF.Max(0f, trackSpan - height);
                float ratio = max > 0f
                    ? Math.Clamp(entry.Label.ScrollOffset / max, 0f, 1f)
                    : (count > 1 ? (float)i / (count - 1) : 0f);
                float y = trackTop + (ratio * travel);

                if (y >= lastBottom - 0.1f && own.Width > 0f && own.Height >= labelHeight)
                {
                    entry.Node.IsVisible = true;
                    if (entry.Label.View is null)
                        entry.Node.Measure(pass, Constraints.Tight(new Size(own.Width, height)));
                    entry.Node.SetPosition(new Point(0f, y));
                    lastBottom = y + height;
                    owner._visibleLabels.Add(entry.Label);
                }
                else
                {
                    entry.Node.IsVisible = false;
                }
            }

            return own;
        }
    }
}
