using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Controls;
using Fuju.Input;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>How a <see cref="SplitViewNode"/> shows its pane alongside or over its content.</summary>
public enum SplitViewDisplayMode : byte
{
    /// <summary>The pane is hidden when closed and overlays the content when open.</summary>
    Overlay,

    /// <summary>The pane is hidden when closed and pushes the content aside when open.</summary>
    Inline,

    /// <summary>A compact strip of the pane stays beside the content when closed, and the full pane overlays the content when open.</summary>
    CompactOverlay,

    /// <summary>A compact strip of the pane stays beside the content when closed, and pushes the content aside as it opens.</summary>
    CompactInline,
}

/// <summary>Which edge of a <see cref="SplitViewNode"/> the pane sits against, in flow-relative terms.</summary>
public enum SplitViewPanePlacement : byte
{
    /// <summary>The start edge (left in left-to-right layout, right in right-to-left layout).</summary>
    Start,

    /// <summary>The end edge (right in left-to-right layout, left in right-to-left layout).</summary>
    End,
}

/// <summary>
/// The Fluent 2 looks and default geometry of <see cref="SplitViewNode"/>, matching WinUI's
/// <c>SplitView_themeresources.xaml</c> and <see cref="NavigationViewStyles"/>.
/// </summary>
public static class SplitViewStyles
{
    private static readonly Easing s_overlayEasing = Easing.CubicBezier(0.1f, 0.9f, 0.2f, 1); // Source: SplitView_themeresources.xaml, KeySpline 0.1,0.9 0.2,1.0 of the overlay transitions.
    private static readonly Easing s_inlineEasing = Easing.CubicBezier(0, 0.35f, 0.15f, 1); // Source: SplitView_themeresources.xaml, KeySpline 0.0,0.35 0.15,1.0 of the inline transitions.
    private static Style? s_inlinePane, s_overlayPane, s_dimScrim, s_transparentScrim;

    /// <summary>How a pane opens over the content (<see cref="SplitViewDisplayMode.Overlay"/> and <see cref="SplitViewDisplayMode.CompactOverlay"/>): 350 ms.</summary>
    public static readonly MotionToken OverlayOpenMotion = MotionToken.Define(Motion.Milliseconds(350, s_overlayEasing)); // Source: SplitView_themeresources.xaml, Closed to OpenOverlayLeft.

    /// <summary>How a pane over the content closes: 120 ms.</summary>
    public static readonly MotionToken OverlayCloseMotion = MotionToken.Define(Motion.Milliseconds(120, s_overlayEasing)); // Source: SplitView_themeresources.xaml, OpenOverlayLeft to Closed.

    /// <summary>
    /// How a pane beside the content opens (<see cref="SplitViewDisplayMode.Inline"/> and
    /// <see cref="SplitViewDisplayMode.CompactInline"/>), and how a <see cref="SplitViewDisplayMode.CompactInline"/> one
    /// closes to its strip: 200 ms.
    /// </summary>
    public static readonly MotionToken InlineOpenMotion = MotionToken.Define(Motion.Milliseconds(200, s_inlineEasing)); // Source: SplitView_themeresources.xaml, SplitViewPaneAnimationOpenDuration, also OpenInlineLeft to ClosedCompactLeft.

    /// <summary>How an <see cref="SplitViewDisplayMode.Inline"/> pane closes: 100 ms.</summary>
    public static readonly MotionToken InlineCloseMotion = MotionToken.Define(Motion.Milliseconds(100, s_inlineEasing)); // Source: SplitView_themeresources.xaml, SplitViewPaneAnimationCloseDuration.

    /// <summary>The default width of an open pane, in logical pixels (WinUI's <c>SplitViewOpenPaneThemeLength</c>).</summary>
    public const float DefaultOpenPaneLength = 320;

    /// <summary>The default width of a collapsed compact pane, in logical pixels.</summary>
    public const float DefaultCompactPaneLength = 48;

    /// <summary>The inline and compact pane background fill: <c>LayerFillColorDefault</c>, Window in high contrast.</summary>
    public static readonly ColorToken PaneBackground =
        ColorToken.DefineAlias(FluentColors.LayerFillColorDefault, HighContrastRole.Window);

    /// <summary>The floating overlay pane background fill: <c>SolidBackgroundFillColorBase</c>, Window in high contrast.</summary>
    public static readonly ColorToken OverlayPaneBackground =
        ColorToken.DefineAlias(FluentColors.SolidBackgroundFillColorBase, HighContrastRole.Window);

    /// <summary>The inline and compact pane divider stroke: <c>SurfaceStrokeColorDefault</c>.</summary>
    public static readonly ColorToken PaneBorder =
        ColorToken.DefineAlias(FluentColors.SurfaceStrokeColorDefault, HighContrastRole.WindowText);

    /// <summary>The floating overlay pane border stroke: <c>SurfaceStrokeColorFlyout</c>.</summary>
    public static readonly ColorToken OverlayPaneBorder =
        ColorToken.DefineAlias(FluentColors.SurfaceStrokeColorFlyout, HighContrastRole.WindowText);

    /// <summary>The overlay light-dismiss backdrop tint when dimming is enabled: <c>SmokeFillColorDefault</c>.</summary>
    public static readonly ColorToken Scrim =
        ColorToken.DefineAlias(FluentColors.SmokeFillColorDefault, HighContrastRole.Transparent);

    /// <summary>The transparent backdrop fill used for hit-testing light-dismiss when dimming is disabled.</summary>
    public static readonly ColorToken TransparentScrim =
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent);

    /// <summary>The pane style when docked inline or collapsed in a compact mode.</summary>
    public static Style InlinePane => s_inlinePane ??= Freeze(new Style()
        .Background(PaneBackground)
        .BorderColor(PaneBorder));

    /// <summary>The pane style when floating over content in <see cref="SplitViewDisplayMode.Overlay"/> or <see cref="SplitViewDisplayMode.CompactOverlay"/>.</summary>
    public static Style OverlayPane => s_overlayPane ??= Freeze(new Style()
        .Background(OverlayPaneBackground)
        .BorderColor(OverlayPaneBorder)
        .Elevation(FluentElevation.Flyout));

    /// <summary>The dimmed light-dismiss scrim style.</summary>
    public static Style DimScrim => s_dimScrim ??= Freeze(new Style().Background(Scrim));

    /// <summary>The undimmed hit-testable light-dismiss scrim style.</summary>
    public static Style TransparentScrimStyle => s_transparentScrim ??= Freeze(new Style().Background(TransparentScrim));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>
/// A Fluent 2 split view made by <see cref="FluentUI.SplitView(Func{bool}, Action{bool}, Node, Node, SplitViewDisplayMode, SplitViewPanePlacement, float, float, bool)"/>:
/// a collapsible pane beside or over main content with inline, overlay, and compact modes (WinUI's <c>SplitView</c>).
/// </summary>
/// <remarks>
/// <para>
/// Opening and closing the pane animates it as <see cref="SplitViewStyles"/>' motions say for the display mode. A change
/// of <see cref="DisplayMode"/> or of a length applies at once, also when the pane opens or closes with it.
/// <see cref="PaneLength"/> and <see cref="PaneOpenProgress"/> follow the animation, for content that moves with the pane.
/// </para>
/// <para>
/// Accessibility: the pane has role <see cref="SemanticRole.Navigation"/> with its expanded state kept in sync with
/// <see cref="IsPaneOpen"/>, named by <see cref="PaneAccessibleName"/>. The grip of a resizable pane has role
/// <see cref="SemanticRole.Splitter"/>, the pane's name, and the open pane's width as its value.
/// </para>
/// </remarks>
public sealed partial class SplitViewNode : Layout
{
    private const float GripInside = 2; // Ours: how much of the grip lies over the pane, whose scroll bar is at that edge.

    private readonly Func<bool> _isPaneOpen;
    private readonly Action<bool> _setPaneOpen;
    private readonly Animated<float> _progress; // How far the pane is open: 0 closed, 1 open.

    private readonly StackLayout _contentHost;
    private readonly StackLayout _scrim;
    private readonly StackLayout _paneHost;

    private byte _displayMode;
    private byte _panePlacement;
    private float _openPaneLength;
    private float _compactPaneLength;
    private bool _dimContentInOverlay;
    private string? _paneAccessibleName;
    private Style? _inlinePaneStyle = SplitViewStyles.InlinePane;
    private Style? _overlayPaneStyle = SplitViewStyles.OverlayPane;
    private SplitGripNode? _grip;
    private float _minOpenPaneLength;
    private float _maxOpenPaneLength;
    private bool _wasOpen; // The state and mode the progress was last set for.
    private byte _lastMode;

    internal SplitViewNode(
        Func<bool> isPaneOpen,
        Action<bool> setPaneOpen,
        Func<SplitViewNode, Node> pane,
        Node content,
        SplitViewDisplayMode displayMode,
        SplitViewPanePlacement panePlacement,
        float openPaneLength,
        float compactPaneLength,
        bool dimContentInOverlay)
    {
        ValidateDisplayMode(displayMode);
        ValidatePlacement(panePlacement);
        ValidateLength(openPaneLength, nameof(openPaneLength));
        ValidateLength(compactPaneLength, nameof(compactPaneLength));

        _isPaneOpen = isPaneOpen;
        _setPaneOpen = setPaneOpen;
        _displayMode = (byte)displayMode;
        _panePlacement = (byte)panePlacement;
        _openPaneLength = openPaneLength;
        _compactPaneLength = compactPaneLength;
        _dimContentInOverlay = dimContentInOverlay;

        ClipsContent = true;

        _wasOpen = Reactive.Untracked(isPaneOpen);
        _lastMode = _displayMode;
        _progress = Animated.Create(_wasOpen ? 1f : 0f);

        _contentHost = UI.Stack(content).AlignItems(Align.Stretch);
        _scrim = UI.Stack()
            .Style(() => DimContentInOverlay ? SplitViewStyles.DimScrim : SplitViewStyles.TransparentScrimStyle)
            .Opacity(() => DimContentInOverlay ? _progress.Value : 1)
            .Visible(() => IsOverlay(DisplayMode) && (IsPaneOpen || (DimContentInOverlay && _progress.Value > 0)))
            .Clickable(Dismiss)
            .Focusable(false);

        // Everything the pane's content reads of the split view is set by now.
        Node paneContent = pane(this) ?? throw new InvalidOperationException("A split view's pane function returned null.");
        _paneHost = UI.Stack(paneContent).AlignItems(Align.Stretch).Clip()
            .Style(() => IsOverlay(DisplayMode) && (IsPaneOpen || _progress.Value > 0) ? OverlayPaneStyle : InlinePaneStyle)
            .Visible(() => IsCompact(DisplayMode) || IsPaneOpen || _progress.Value > 0);
        _paneHost.Role(SemanticRole.Navigation);
        _paneHost.Semantics(s => s.Expanded(IsPaneOpen).Name(PaneAccessibleName));

        AddChild(_contentHost);
        AddChild(_scrim);
        AddChild(_paneHost);

        this.OnControlKeyDown(OnKey);

        Binding<bool>.Start(this, isPaneOpen, static (n, _) => ((SplitViewNode)n).OnPaneOpenChanged());
        Binding<float>.Start(this, () => _progress.Value, static (n, _) => ((SplitViewNode)n).InvalidateLayout());
        ApplyPlacement();
    }

    /// <summary>Whether the pane is expanded; tracked. Assigning writes back through the callback.</summary>
    public bool IsPaneOpen
    {
        get => _isPaneOpen();
        set => _setPaneOpen(value);
    }

    /// <summary>How the pane interacts with the content area; tracked.</summary>
    public SplitViewDisplayMode DisplayMode
    {
        get => (SplitViewDisplayMode)Get(ref _displayMode);
        set
        {
            ValidateDisplayMode(value);
            if (!Set(ref _displayMode, (byte)value))
                return;
            SyncProgress();
            InvalidateLayout();
        }
    }

    /// <summary>Which edge holds the pane; tracked.</summary>
    public SplitViewPanePlacement PanePlacement
    {
        get => (SplitViewPanePlacement)Get(ref _panePlacement);
        set
        {
            ValidatePlacement(value);
            if (!Set(ref _panePlacement, (byte)value))
                return;
            ApplyPlacement();
            InvalidateLayout();
        }
    }

    /// <summary>
    /// The pane's width when fully open, in logical pixels; tracked. An open pane takes a new width at once. Dragging the
    /// grip of a resizable pane writes it, unless the application keeps the width itself (<c>.OpenPaneLength(length, setLength)</c>).
    /// </summary>
    public float OpenPaneLength
    {
        get => Get(ref _openPaneLength);
        set
        {
            ValidateLength(value, nameof(value));
            if (!Set(ref _openPaneLength, value))
                return;
            InvalidateLayout();
            _grip?.InvalidateSemantics(); // Its value.
        }
    }

    /// <summary>The pane's width when closed in a compact mode, in logical pixels; tracked.</summary>
    public float CompactPaneLength
    {
        get => Get(ref _compactPaneLength);
        set
        {
            ValidateLength(value, nameof(value));
            if (Set(ref _compactPaneLength, value))
                InvalidateLayout();
        }
    }

    /// <summary>
    /// The pane's width as shown now, in logical pixels; tracked. It moves between the closed and the open width while the
    /// pane opens and closes; closed is <see cref="CompactPaneLength"/> in the compact modes and zero in the others.
    /// </summary>
    public float PaneLength
    {
        get
        {
            float open = OpenPaneLength;
            float closed = IsCompact(DisplayMode) ? MathF.Min(CompactPaneLength, open) : 0;
            return closed + ((open - closed) * _progress.Value);
        }
    }

    /// <summary>
    /// How far the pane is open, from 0 (closed) to 1 (open); tracked. It moves with the pane's animation: bind the
    /// opacity of a label in the pane to it, say. <see cref="IsPaneOpen"/> is where it is heading.
    /// </summary>
    public float PaneOpenProgress => _progress.Value;

    /// <summary>
    /// The look of the pane beside the content and of the closed strip; tracked. <see cref="SplitViewStyles.InlinePane"/>
    /// at first; <see langword="null"/> draws nothing around the pane.
    /// </summary>
    public Style? InlinePaneStyle
    {
        get => Get(ref _inlinePaneStyle);
        set => Set(ref _inlinePaneStyle, value);
    }

    /// <summary>
    /// The look of the pane while it lies over the content; tracked. <see cref="SplitViewStyles.OverlayPane"/> at first.
    /// </summary>
    public Style? OverlayPaneStyle
    {
        get => Get(ref _overlayPaneStyle);
        set => Set(ref _overlayPaneStyle, value);
    }

    /// <summary>
    /// Whether an open overlay pane dims the content area with a smoke scrim, which fades with the pane; tracked.
    /// Light-dismiss still closes when <see langword="false"/> (WinUI's <c>LightDismissOverlayMode</c>, off).
    /// </summary>
    public bool DimContentInOverlay
    {
        get => Get(ref _dimContentInOverlay);
        set => Set(ref _dimContentInOverlay, value);
    }

    /// <summary>
    /// What assistive technologies call the pane's navigation landmark ("Folders"); tracked. A window with several
    /// navigation landmarks (a split view's pane beside a navigation view's) names each, so that a screen reader's list
    /// of landmarks tells them apart.
    /// </summary>
    public string? PaneAccessibleName
    {
        get => Get(ref _paneAccessibleName);
        set => Set(ref _paneAccessibleName, value);
    }

    /// <summary>The host container around the pane node, for styling and tests.</summary>
    public Node PaneHost => _paneHost;

    /// <summary>The host container around the content node, for styling and tests.</summary>
    public Node ContentHost => _contentHost;

    /// <summary>The grip at the open pane's inner edge that resizes it, once the pane is resizable; for tests and styling.</summary>
    public Node? PaneResizeGrip => _grip;

    /// <summary>
    /// Lets the user resize the open pane between two widths by dragging its inner edge, or with the keyboard on it: a
    /// <see cref="UI.SplitGrip"/> that writes <see cref="OpenPaneLength"/>. Call it again for other limits.
    /// </summary>
    /// <param name="minimumLength">The narrowest the user makes the open pane, in logical pixels.</param>
    /// <param name="maximumLength">The widest the user makes the open pane.</param>
    public void MakePaneResizable(float minimumLength, float maximumLength)
    {
        if (!float.IsFinite(minimumLength) || minimumLength < 0)
            throw new ArgumentOutOfRangeException(nameof(minimumLength));
        if (!float.IsFinite(maximumLength) || maximumLength < minimumLength)
            throw new ArgumentOutOfRangeException(nameof(maximumLength));
        _minOpenPaneLength = minimumLength;
        _maxOpenPaneLength = maximumLength;
        if (_grip is not null)
        {
            _grip.InvalidateSemantics(); // Its range.
            return;
        }

        _grip = UI.SplitGrip(() => OpenPaneLength, length => (OpenPaneLengthWriter ?? (v => OpenPaneLength = v))(length),
                minimum: () => _minOpenPaneLength, maximum: () => _maxOpenPaneLength)
            .Semantics(s => s.Name(PaneAccessibleName))
            .Visible(() => IsPaneOpen);
        _grip.ShowsLine = false; // The pane's border is the line.
        ApplyPlacement();
        AddChild(_grip);
    }

    /// <summary>Writes the width the user drags to, where the application keeps it.</summary>
    internal Action<float>? OpenPaneLengthWriter { get; set; }

    private static bool IsCompact(SplitViewDisplayMode mode) => mode is SplitViewDisplayMode.CompactOverlay or SplitViewDisplayMode.CompactInline;

    private static bool IsOverlay(SplitViewDisplayMode mode) => mode is SplitViewDisplayMode.Overlay or SplitViewDisplayMode.CompactOverlay;

    private static void ValidateDisplayMode(SplitViewDisplayMode mode)
    {
        if ((uint)mode > (uint)SplitViewDisplayMode.CompactInline)
            throw new ArgumentOutOfRangeException(nameof(mode), "Unknown SplitViewDisplayMode value.");
    }

    private static void ValidatePlacement(SplitViewPanePlacement placement)
    {
        if ((uint)placement > (uint)SplitViewPanePlacement.End)
            throw new ArgumentOutOfRangeException(nameof(placement), "Unknown SplitViewPanePlacement value.");
    }

    private static void ValidateLength(float length, string paramName)
    {
        if (float.IsNaN(length) || length < 0f)
            throw new ArgumentOutOfRangeException(paramName, length, "Pane length must be a non-negative number.");
    }

    private void ApplyPlacement()
    {
        bool atEnd = _panePlacement == (byte)SplitViewPanePlacement.End;
        _paneHost.BorderWidths = atEnd ? new Insets(1, 0, 0, 0) : new Insets(0, 0, 1, 0);
        _grip?.ResizesEnd = atEnd;
    }

    private void OnPaneOpenChanged()
    {
        SyncProgress();
        _paneHost.InvalidateSemantics();
        InvalidateLayout();
    }

    /// <summary>
    /// Sends the progress to where the state now says: animated when the pane opened or closed, at once when the display
    /// mode changed with it, since the widths it moves between are others then.
    /// </summary>
    private void SyncProgress()
    {
        bool open = Reactive.Untracked(_isPaneOpen);
        bool modeChanged = _displayMode != _lastMode;
        if (open == _wasOpen && !modeChanged)
            return;
        _wasOpen = open;
        _lastMode = _displayMode;
        float target = open ? 1 : 0;
        if (!modeChanged && IsMounted && WindowHost is { IsShowing: true } host && !host.Clock.ReducesMotion)
            _ = _progress.AnimateTo(target, host.Theme.Get(PaneMotion(open)));
        else
            _progress.SnapTo(target);
    }

    private MotionToken PaneMotion(bool open) => (SplitViewDisplayMode)_displayMode switch
    {
        SplitViewDisplayMode.Inline => open ? SplitViewStyles.InlineOpenMotion : SplitViewStyles.InlineCloseMotion,
        SplitViewDisplayMode.CompactInline => SplitViewStyles.InlineOpenMotion,
        _ => open ? SplitViewStyles.OverlayOpenMotion : SplitViewStyles.OverlayCloseMotion,
    };

    private void Dismiss()
    {
        if (Reactive.Untracked(_isPaneOpen)) // Not again while the scrim fades.
            IsPaneOpen = false;
    }

    private void OnKey(KeyEventArgs e)
    {
        if (e.Key.Named != NamedKey.Escape)
            return;
        if (IsOverlay((SplitViewDisplayMode)_displayMode) && Reactive.Untracked(_isPaneOpen))
        {
            IsPaneOpen = false;
            e.Handled = true;
        }
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        SyncProgress(); // A parent's layout may have changed the mode or the state since the last flush.
        var mode = (SplitViewDisplayMode)_displayMode;
        var placement = (SplitViewPanePlacement)_panePlacement;
        float openLen = MathF.Max(0f, _openPaneLength);
        float compactLen = Math.Clamp(_compactPaneLength, 0f, openLen);
        bool isCompact = IsCompact(mode);

        float paneVisW = PaneLength;
        float reservedW = mode switch
        {
            SplitViewDisplayMode.Overlay => 0f,
            SplitViewDisplayMode.Inline => paneVisW,
            SplitViewDisplayMode.CompactOverlay => compactLen,
            SplitViewDisplayMode.CompactInline => paneVisW,
            _ => 0f,
        };

        int contentIndex = -1;
        int scrimIndex = -1;
        int paneIndex = -1;
        int gripIndex = -1;
        for (int i = 0; i < children.Count; i++)
        {
            Node childNode = children[i].Node;
            if (childNode == _contentHost)
                contentIndex = i;
            else if (childNode == _scrim)
                scrimIndex = i;
            else if (childNode == _paneHost)
                paneIndex = i;
            else if (childNode == _grip)
                gripIndex = i;
        }

        float availContentMaxW = float.IsPositiveInfinity(constraints.MaxWidth)
            ? float.PositiveInfinity
            : MathF.Max(0f, constraints.MaxWidth - reservedW);
        float availContentMinW = MathF.Max(0f, constraints.MinWidth - reservedW);

        Size contentSize = default;
        if (contentIndex >= 0)
        {
            contentSize = children[contentIndex].Measure(
                new Constraints(availContentMinW, availContentMaxW, constraints.MinHeight, constraints.MaxHeight));
        }

        float desiredW = MathF.Max(reservedW + contentSize.Width, isCompact ? compactLen : 0f);
        Size own = constraints.Constrain(new Size(desiredW, contentSize.Height));
        float totalW = own.Width;
        float totalH = own.Height;

        float clampedReservedW = MathF.Min(reservedW, totalW);
        float clampedPaneW = MathF.Min(paneVisW, totalW);

        if (contentIndex >= 0)
        {
            float contentX = placement == SplitViewPanePlacement.Start ? clampedReservedW : 0f;
            children[contentIndex].Place(contentX, 0f);
        }

        if (scrimIndex >= 0)
        {
            _ = children[scrimIndex].Measure(new Constraints(totalW, totalW, totalH, totalH));
            children[scrimIndex].Place(0f, 0f);
        }

        if (paneIndex >= 0)
        {
            float paneMeasureW = isCompact ? clampedPaneW : MathF.Min(openLen, totalW);
            _ = children[paneIndex].Measure(new Constraints(paneMeasureW, paneMeasureW, totalH, totalH));
            float paneX = placement == SplitViewPanePlacement.Start
                ? (isCompact ? 0f : clampedPaneW - paneMeasureW)
                : totalW - clampedPaneW;
            children[paneIndex].Place(paneX, 0f);
        }

        if (gripIndex >= 0)
        {
            Size grip = children[gripIndex].Measure(new Constraints(0, totalW, totalH, totalH));
            children[gripIndex].Place(placement == SplitViewPanePlacement.Start
                ? clampedPaneW - GripInside
                : totalW - clampedPaneW + GripInside - grip.Width, 0f);
        }

        return own;
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A split view bound to <paramref name="isPaneOpen"/> and <paramref name="setPaneOpen"/>: a pane beside or
    /// over main content in overlay, inline, compact overlay, or compact inline mode (WinUI's <c>SplitView</c>).
    /// </summary>
    /// <param name="isPaneOpen">Reads whether the pane is open; tracked.</param>
    /// <param name="setPaneOpen">Updates whether the pane is open (for light-dismiss or <c>Escape</c>).</param>
    /// <param name="pane">The pane content.</param>
    /// <param name="content">The main content.</param>
    /// <param name="displayMode">How the pane interacts with <paramref name="content"/>.</param>
    /// <param name="panePlacement">Which edge holds the pane (<see cref="SplitViewPanePlacement.Start"/> or <see cref="SplitViewPanePlacement.End"/>).</param>
    /// <param name="openPaneLength">Width of the pane when open, in logical pixels.</param>
    /// <param name="compactPaneLength">Width of the compact strip when closed in compact modes, in logical pixels.</param>
    /// <param name="dimContentInOverlay">Whether an open overlay pane dims <paramref name="content"/>.</param>
    public static SplitViewNode SplitView(
        Func<bool> isPaneOpen,
        Action<bool> setPaneOpen,
        Node pane,
        Node content,
        SplitViewDisplayMode displayMode = SplitViewDisplayMode.Overlay,
        SplitViewPanePlacement panePlacement = SplitViewPanePlacement.Start,
        float openPaneLength = SplitViewStyles.DefaultOpenPaneLength,
        float compactPaneLength = SplitViewStyles.DefaultCompactPaneLength,
        bool dimContentInOverlay = false)
    {
        ArgumentNullException.ThrowIfNull(isPaneOpen);
        ArgumentNullException.ThrowIfNull(setPaneOpen);
        ArgumentNullException.ThrowIfNull(pane);
        ArgumentNullException.ThrowIfNull(content);
        return new SplitViewNode(
            isPaneOpen, setPaneOpen, _ => pane, content,
            displayMode, panePlacement, openPaneLength, compactPaneLength, dimContentInOverlay);
    }

    /// <summary>
    /// A split view whose pane's content follows it: <paramref name="pane"/> builds the content, once, from the split view
    /// it goes in, whose <see cref="SplitViewNode.PaneOpenProgress"/>, <see cref="SplitViewNode.PaneLength"/> and
    /// <see cref="SplitViewNode.DisplayMode"/> it can track. Otherwise as
    /// <see cref="SplitView(Func{bool}, Action{bool}, Node, Node, SplitViewDisplayMode, SplitViewPanePlacement, float, float, bool)"/>.
    /// </summary>
    /// <param name="isPaneOpen">Reads whether the pane is open; tracked.</param>
    /// <param name="setPaneOpen">Updates whether the pane is open (for light-dismiss or <c>Escape</c>).</param>
    /// <param name="pane">Builds the pane content.</param>
    /// <param name="content">The main content.</param>
    /// <param name="displayMode">How the pane interacts with <paramref name="content"/>.</param>
    /// <param name="panePlacement">Which edge holds the pane (<see cref="SplitViewPanePlacement.Start"/> or <see cref="SplitViewPanePlacement.End"/>).</param>
    /// <param name="openPaneLength">Width of the pane when open, in logical pixels.</param>
    /// <param name="compactPaneLength">Width of the compact strip when closed in compact modes, in logical pixels.</param>
    /// <param name="dimContentInOverlay">Whether an open overlay pane dims <paramref name="content"/>.</param>
    public static SplitViewNode SplitView(
        Func<bool> isPaneOpen,
        Action<bool> setPaneOpen,
        Func<SplitViewNode, Node> pane,
        Node content,
        SplitViewDisplayMode displayMode = SplitViewDisplayMode.Overlay,
        SplitViewPanePlacement panePlacement = SplitViewPanePlacement.Start,
        float openPaneLength = SplitViewStyles.DefaultOpenPaneLength,
        float compactPaneLength = SplitViewStyles.DefaultCompactPaneLength,
        bool dimContentInOverlay = false)
    {
        ArgumentNullException.ThrowIfNull(isPaneOpen);
        ArgumentNullException.ThrowIfNull(setPaneOpen);
        ArgumentNullException.ThrowIfNull(pane);
        ArgumentNullException.ThrowIfNull(content);
        return new SplitViewNode(
            isPaneOpen, setPaneOpen, pane, content,
            displayMode, panePlacement, openPaneLength, compactPaneLength, dimContentInOverlay);
    }

    /// <summary>An uncontrolled split view that keeps its own open state.</summary>
    /// <param name="pane">The pane content.</param>
    /// <param name="content">The main content.</param>
    /// <param name="initiallyOpen">Whether the pane starts open.</param>
    /// <param name="displayMode">How the pane interacts with <paramref name="content"/>.</param>
    /// <param name="panePlacement">Which edge holds the pane (<see cref="SplitViewPanePlacement.Start"/> or <see cref="SplitViewPanePlacement.End"/>).</param>
    /// <param name="openPaneLength">Width of the pane when open, in logical pixels.</param>
    /// <param name="compactPaneLength">Width of the compact strip when closed in compact modes, in logical pixels.</param>
    /// <param name="dimContentInOverlay">Whether an open overlay pane dims <paramref name="content"/>.</param>
    public static SplitViewNode SplitView(
        Node pane,
        Node content,
        bool initiallyOpen = false,
        SplitViewDisplayMode displayMode = SplitViewDisplayMode.Overlay,
        SplitViewPanePlacement panePlacement = SplitViewPanePlacement.Start,
        float openPaneLength = SplitViewStyles.DefaultOpenPaneLength,
        float compactPaneLength = SplitViewStyles.DefaultCompactPaneLength,
        bool dimContentInOverlay = false)
    {
        ArgumentNullException.ThrowIfNull(pane);
        ArgumentNullException.ThrowIfNull(content);
        var open = new Signal<bool>(initiallyOpen);
        return new SplitViewNode(
            () => open.Value, v => open.Value = v, _ => pane, content,
            displayMode, panePlacement, openPaneLength, compactPaneLength, dimContentInOverlay);
    }
}

public static partial class FluentModifiers
{
    /// <summary>Sets how the split view's pane interacts with its content.</summary>
    [Modifier]
    public static SplitViewNode DisplayMode(this SplitViewNode node, SplitViewDisplayMode mode)
    {
        node.DisplayMode = mode;
        return node;
    }

    /// <summary>Sets which edge holds the split view's pane.</summary>
    [Modifier]
    public static SplitViewNode PanePlacement(this SplitViewNode node, SplitViewPanePlacement placement)
    {
        node.PanePlacement = placement;
        return node;
    }

    /// <summary>Sets the width of the split view's open pane, in logical pixels.</summary>
    [Modifier]
    public static SplitViewNode OpenPaneLength(this SplitViewNode node, float length)
    {
        node.OpenPaneLength = length;
        return node;
    }

    /// <summary>
    /// Keeps the width of the split view's open pane in the application: <paramref name="length"/> reads it, tracked, and
    /// <paramref name="setLength"/> takes the width the user resizes the pane to (<c>.PaneResizable(...)</c>).
    /// </summary>
    public static SplitViewNode OpenPaneLength(this SplitViewNode node, Func<float> length, Action<float> setLength)
    {
        ArgumentNullException.ThrowIfNull(length);
        ArgumentNullException.ThrowIfNull(setLength);
        node.OpenPaneLengthWriter = setLength;
        return node.OpenPaneLength(length);
    }

    /// <summary>
    /// Lets the user resize the split view's open pane by dragging its inner edge, or with the arrow keys on it, between
    /// two widths in logical pixels; see <see cref="SplitViewNode.MakePaneResizable"/>.
    /// </summary>
    public static SplitViewNode PaneResizable(this SplitViewNode node, float minimumLength = 200, float maximumLength = 480)
    {
        node.MakePaneResizable(minimumLength, maximumLength);
        return node;
    }

    /// <summary>Sets the look of the split view's pane beside the content and of its closed strip; <see langword="null"/> draws nothing.</summary>
    [Modifier]
    public static SplitViewNode InlinePaneStyle(this SplitViewNode node, Style? style)
    {
        node.InlinePaneStyle = style;
        return node;
    }

    /// <summary>Sets the look of the split view's pane while it lies over the content.</summary>
    [Modifier]
    public static SplitViewNode OverlayPaneStyle(this SplitViewNode node, Style? style)
    {
        node.OverlayPaneStyle = style;
        return node;
    }

    /// <summary>Sets the width of the split view's compact strip when closed in a compact mode, in logical pixels.</summary>
    [Modifier]
    public static SplitViewNode CompactPaneLength(this SplitViewNode node, float length)
    {
        node.CompactPaneLength = length;
        return node;
    }

    /// <summary>Sets what assistive technologies call the split view's pane, a navigation landmark.</summary>
    [Modifier]
    public static SplitViewNode PaneAccessibleName(this SplitViewNode node, string? name)
    {
        node.PaneAccessibleName = name;
        return node;
    }

    /// <summary>Sets whether an open overlay pane dims the content area.</summary>
    [Modifier]
    public static SplitViewNode DimContentInOverlay(this SplitViewNode node, bool dim = true)
    {
        node.DimContentInOverlay = dim;
        return node;
    }
}
