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
    private static Style? s_inlinePane, s_overlayPane, s_dimScrim, s_transparentScrim;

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
/// Accessibility: the pane has role <see cref="SemanticRole.Navigation"/> with its expanded state kept in sync with
/// <see cref="IsPaneOpen"/>, named by <see cref="PaneAccessibleName"/>.
/// </remarks>
public sealed partial class SplitViewNode : Layout
{
    private readonly Func<bool> _isPaneOpen;
    private readonly Action<bool> _setPaneOpen;
    private readonly Animated<float> _paneWidth = Animated.Create(0f);

    private readonly StackLayout _contentHost;
    private readonly StackLayout _scrim;
    private readonly StackLayout _paneHost;

    private byte _displayMode;
    private byte _panePlacement;
    private float _openPaneLength;
    private float _compactPaneLength;
    private bool _dimContentInOverlay;
    private string? _paneAccessibleName;
    private bool _hasSynced;
    private float _targetWidth;

    internal SplitViewNode(
        Func<bool> isPaneOpen,
        Action<bool> setPaneOpen,
        Node pane,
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

        _contentHost = UI.Stack(content).AlignItems(Align.Stretch);
        _scrim = UI.Stack().Clickable(() => IsPaneOpen = false).Focusable(false);
        _scrim.IsVisible = false;

        _paneHost = UI.Stack(pane).AlignItems(Align.Stretch).Clip();
        _paneHost.Role(SemanticRole.Navigation);
        _paneHost.Semantics(s => s.Expanded(IsPaneOpen).Name(PaneAccessibleName));

        AddChild(_contentHost);
        AddChild(_scrim);
        AddChild(_paneHost);

        this.OnControlKeyDown(OnKey);

        Effect.Start(SyncState);
        Binding<float>.Start(this, () => _paneWidth.Value, static (n, _) => ((SplitViewNode)n).OnPaneWidthChanged());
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
            if (Set(ref _displayMode, (byte)value))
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
            if (Set(ref _panePlacement, (byte)value))
                InvalidateLayout();
        }
    }

    /// <summary>The pane's width when fully open, in logical pixels; tracked.</summary>
    public float OpenPaneLength
    {
        get => Get(ref _openPaneLength);
        set
        {
            ValidateLength(value, nameof(value));
            if (Set(ref _openPaneLength, value))
                InvalidateLayout();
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

    /// <summary>Whether an open overlay pane dims the content area with a smoke scrim; tracked. Light-dismiss still closes when <see langword="false"/>.</summary>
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

    private void SyncState()
    {
        bool open = IsPaneOpen;
        SplitViewDisplayMode mode = DisplayMode;
        SplitViewPanePlacement placement = PanePlacement;
        float openLen = MathF.Max(0f, OpenPaneLength);
        float compactLen = Math.Clamp(CompactPaneLength, 0f, openLen);
        bool dim = DimContentInOverlay;

        bool isCompact = mode is SplitViewDisplayMode.CompactOverlay or SplitViewDisplayMode.CompactInline;
        bool isOverlay = mode is SplitViewDisplayMode.Overlay or SplitViewDisplayMode.CompactOverlay;
        float target = open ? openLen : (isCompact ? compactLen : 0f);

        _scrim.IsVisible = isOverlay && open;
        _scrim.Style(dim ? SplitViewStyles.DimScrim : SplitViewStyles.TransparentScrimStyle);

        _paneHost.BorderWidths = placement == SplitViewPanePlacement.Start
            ? new Insets(0, 0, 1, 0)
            : new Insets(1, 0, 0, 0);

        bool animate = _hasSynced && IsMounted && WindowHost is { IsShowing: true } host && !host.Clock.ReducesMotion;
        if (animate && MathF.Abs(target - _targetWidth) > 0.01f)
        {
            _ = _paneWidth.AnimateTo(target, WindowHost!.Theme.Get(FluentMotion.ControlNormal));
        }
        else if (!animate || !_paneWidth.IsRunning || MathF.Abs(target - _targetWidth) > 0.01f)
        {
            _paneWidth.SnapTo(target);
        }

        _hasSynced = true;
        _targetWidth = target;

        UpdatePanePresentation(open, mode, compactLen);
        _paneHost.InvalidateSemantics();
        InvalidateLayout();
        InvalidatePaint();
    }

    private void OnPaneWidthChanged()
    {
        var mode = (SplitViewDisplayMode)_displayMode;
        bool open = Reactive.Untracked(_isPaneOpen);
        float openLen = MathF.Max(0f, _openPaneLength);
        float compactLen = Math.Clamp(_compactPaneLength, 0f, openLen);
        UpdatePanePresentation(open, mode, compactLen);
        InvalidateLayout();
        InvalidatePaint();
    }

    private void UpdatePanePresentation(bool open, SplitViewDisplayMode mode, float compactLen)
    {
        bool isCompact = mode is SplitViewDisplayMode.CompactOverlay or SplitViewDisplayMode.CompactInline;
        bool isOverlay = mode is SplitViewDisplayMode.Overlay or SplitViewDisplayMode.CompactOverlay;
        bool paneVisible = isCompact || open || _paneWidth.Value > 0.01f || _paneWidth.IsRunning;
        _paneHost.IsVisible = paneVisible;

        bool floating = isOverlay && (open || _paneWidth.Value > compactLen + 0.5f);
        _paneHost.Style(floating ? SplitViewStyles.OverlayPane : SplitViewStyles.InlinePane);
    }

    private void OnKey(KeyEventArgs e)
    {
        if (e.Key.Named != NamedKey.Escape)
            return;
        var mode = (SplitViewDisplayMode)_displayMode;
        if (mode is SplitViewDisplayMode.Overlay or SplitViewDisplayMode.CompactOverlay &&
            Reactive.Untracked(_isPaneOpen))
        {
            IsPaneOpen = false;
            e.Handled = true;
        }
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        var mode = (SplitViewDisplayMode)_displayMode;
        var placement = (SplitViewPanePlacement)_panePlacement;
        float openLen = MathF.Max(0f, _openPaneLength);
        float compactLen = Math.Clamp(_compactPaneLength, 0f, openLen);
        bool isCompact = mode is SplitViewDisplayMode.CompactOverlay or SplitViewDisplayMode.CompactInline;

        float paneVisW = Math.Clamp(_paneWidth.Value, isCompact ? compactLen : 0f, openLen);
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
        for (int i = 0; i < children.Count; i++)
        {
            Node childNode = children[i].Node;
            if (childNode == _contentHost)
                contentIndex = i;
            else if (childNode == _scrim)
                scrimIndex = i;
            else if (childNode == _paneHost)
                paneIndex = i;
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
            () => open.Value, v => open.Value = v, pane, content,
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
