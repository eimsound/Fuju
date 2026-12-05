using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>Provides data for view transition events on a <see cref="SemanticZoomNode"/>.</summary>
public sealed class SemanticZoomViewChangedEventArgs
{
    internal SemanticZoomViewChangedEventArgs(bool isSourceZoomedInView, object? group)
    {
        IsSourceZoomedInView = isSourceZoomedInView;
        Group = group;
    }

    /// <summary>
    /// <see langword="true"/> when transitioning out from the zoomed-in items view to the zoomed-out index view;
    /// <see langword="false"/> when zooming back in to the items view.
    /// </summary>
    public bool IsSourceZoomedInView { get; }

    /// <summary>The optional group value passed to <see cref="SemanticZoomNode.ZoomOut"/>, <see cref="SemanticZoomNode.ZoomIn"/>, or <see cref="SemanticZoomNode.ToggleView"/>.</summary>
    public object? Group { get; }
}

/// <summary>The Fluent 2 looks, glyphs, tokens, and geometry of <see cref="SemanticZoomNode"/>.</summary>
public static class SemanticZoomStyles
{
    private static Style? s_toggleButton, s_groupHeader, s_groupTile;
    private static VectorPath? s_zoomOutGlyph, s_zoomInGlyph;

    /// <summary>Proportional two-finger touch distance change required to trigger a pinch zoom switch.</summary>
    public const float PinchRatioThreshold = 0.20f; // Ours: 20% pinch-in or pinch-out distance change switches views.

    /// <summary>Initial entrance scale factor for the zoomed-out index view.</summary>
    public const float ZoomedOutScale = 0.92f; // Ours: subtle zoom-out entrance scale animated over ControlNormal.

    /// <summary>Initial entrance scale factor for the zoomed-in detail view.</summary>
    public const float ZoomedInScale = 1.08f; // Ours: subtle zoom-in entrance scale animated over ControlNormal.

    /// <summary>Square side length of the floating zoom-out toggle button, in logical pixels.</summary>
    public const float ToggleButtonSize = 32; // Source: microsoft-ui-xaml SemanticZoom, ZoomOutButton 32 x 32 footprint.

    /// <summary>Inset from the bottom-end corner to the floating toggle button, in logical pixels.</summary>
    public const float ToggleButtonInset = 12; // Ours: inset from bottom-end corner of the zoomed-in viewport.

    /// <summary>16 px magnifying glass glyph with a minus sign for zooming out.</summary>
    public static VectorPath ZoomOutGlyph => s_zoomOutGlyph ??= VectorPath
        .Parse("M 6.5 1.5 A 5 5 0 1 1 6.5 11.5 A 5 5 0 1 1 6.5 1.5 Z M 6.5 3 A 3.5 3.5 0 1 0 6.5 10 A 3.5 3.5 0 1 0 6.5 3 Z M 4.5 6 L 8.5 6 L 8.5 7 L 4.5 7 Z M 10.2 9.4 L 14.3 13.5 L 13.5 14.3 L 9.4 10.2 Z")
        .WithViewBox(new Rect(0, 0, 16, 16));

    /// <summary>16 px magnifying glass glyph with a plus sign for zooming in.</summary>
    public static VectorPath ZoomInGlyph => s_zoomInGlyph ??= VectorPath
        .Parse("M 6.5 1.5 A 5 5 0 1 1 6.5 11.5 A 5 5 0 1 1 6.5 1.5 Z M 6.5 3 A 3.5 3.5 0 1 0 6.5 10 A 3.5 3.5 0 1 0 6.5 3 Z M 4.5 6 L 8.5 6 L 8.5 7 L 4.5 7 Z M 6 4.5 L 7 4.5 L 7 8.5 L 6 8.5 Z M 10.2 9.4 L 14.3 13.5 L 13.5 14.3 L 9.4 10.2 Z")
        .WithViewBox(new Rect(0, 0, 16, 16));

    /// <summary>Floating zoom toggle button backgrounds across states.</summary>
    public static readonly StateTokens ToggleButtonBackground = new(
        ColorToken.DefineAlias(FluentColors.ControlFillColorDefault, HighContrastRole.ButtonFace),
        ColorToken.DefineAlias(FluentColors.ControlFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlFillColorDisabled, HighContrastRole.ButtonFace));

    /// <summary>Floating zoom toggle button border stroke: <c>ControlStrokeColorDefault</c>, ButtonText in high contrast.</summary>
    public static readonly ColorToken ToggleButtonBorder =
        ColorToken.DefineAlias(FluentColors.ControlStrokeColorDefault, HighContrastRole.ButtonText);

    /// <summary>Floating zoom toggle button icon foregrounds across states.</summary>
    public static readonly StateTokens ToggleButtonForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Subtle clickable group header backgrounds across states.</summary>
    public static readonly StateTokens GroupHeaderBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>Zoomed-out index tile backgrounds across states.</summary>
    public static readonly StateTokens GroupTileBackground = new(
        ColorToken.DefineAlias(FluentColors.CardBackgroundFillColorDefault, HighContrastRole.ButtonFace),
        ColorToken.DefineAlias(FluentColors.ControlFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlFillColorDisabled, HighContrastRole.ButtonFace));

    /// <summary>Zoomed-out index tile border stroke: <c>CardStrokeColorDefault</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken GroupTileBorder =
        ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.WindowText);

    /// <summary>Style for the floating zoom toggle button.</summary>
    public static Style ToggleButton => s_toggleButton ??= Freeze(new Style()
        .Background(ToggleButtonBackground.Rest)
        .Border(1, ToggleButtonBorder)
        .Foreground(ToggleButtonForeground.Rest)
        .BackgroundInsideBorder()
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Elevation(FluentElevation.Control)
        .Cursor(CursorShape.PointingHand)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(s => s.Background(ToggleButtonBackground.Hover).Foreground(ToggleButtonForeground.Hover))
        .Pressed(s => s.Background(ToggleButtonBackground.Pressed).Foreground(ToggleButtonForeground.Pressed))
        .Disabled(s => s.Background(ToggleButtonBackground.Disabled).Foreground(ToggleButtonForeground.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>Style helper for interactive group headers inside a zoomed-in list or grid.</summary>
    public static Style GroupHeader => s_groupHeader ??= Freeze(new Style()
        .Background(GroupHeaderBackground.Rest)
        .Foreground(FluentColors.AccentTextFillColorPrimary)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Padding(new Insets(10, 6))
        .FontWeight(600)
        .Cursor(CursorShape.PointingHand)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(s => s.Background(GroupHeaderBackground.Hover))
        .Pressed(s => s.Background(GroupHeaderBackground.Pressed))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>Style helper for group index tiles in the zoomed-out overview.</summary>
    public static Style GroupTile => s_groupTile ??= Freeze(new Style()
        .Background(GroupTileBackground.Rest)
        .Border(1, GroupTileBorder)
        .Foreground(ToggleButtonForeground.Rest)
        .BackgroundInsideBorder()
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Padding(new Insets(12, 10))
        .FontWeight(600)
        .Cursor(CursorShape.PointingHand)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(s => s.Background(GroupTileBackground.Hover).Foreground(ToggleButtonForeground.Hover))
        .Pressed(s => s.Background(GroupTileBackground.Pressed).Foreground(ToggleButtonForeground.Pressed))
        .FocusVisible(static s => s.FocusVisual()));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// Creates a Fluent 2 semantic zoom container (WinUI's <c>SemanticZoom</c>) switching between a detailed
    /// <paramref name="zoomedInView"/> and a group index <paramref name="zoomedOutView"/>. Both builders receive the
    /// <see cref="SemanticZoomNode"/> so group headers and overview tiles can call <see cref="SemanticZoomNode.ZoomOut"/>
    /// and <see cref="SemanticZoomNode.ZoomIn"/> directly.
    /// </summary>
    public static SemanticZoomNode SemanticZoom(
        Func<SemanticZoomNode, Node> zoomedInView,
        Func<SemanticZoomNode, Node> zoomedOutView,
        bool isZoomedInView = true)
    {
        ArgumentNullException.ThrowIfNull(zoomedInView);
        ArgumentNullException.ThrowIfNull(zoomedOutView);
        return new SemanticZoomNode(zoomedInView, zoomedOutView, null, null, isZoomedInView);
    }

    /// <summary>
    /// Creates a controlled <see cref="SemanticZoomNode"/> whose active view state is synchronized with caller state.
    /// </summary>
    public static SemanticZoomNode SemanticZoom(
        Func<bool> isZoomedInView,
        Action<bool> setIsZoomedInView,
        Func<SemanticZoomNode, Node> zoomedInView,
        Func<SemanticZoomNode, Node> zoomedOutView)
    {
        ArgumentNullException.ThrowIfNull(isZoomedInView);
        ArgumentNullException.ThrowIfNull(setIsZoomedInView);
        ArgumentNullException.ThrowIfNull(zoomedInView);
        ArgumentNullException.ThrowIfNull(zoomedOutView);
        return new SemanticZoomNode(zoomedInView, zoomedOutView, isZoomedInView, setIsZoomedInView, isZoomedInViewDefault: true);
    }

    /// <summary>Creates an uncontrolled <see cref="SemanticZoomNode"/> from parameterless view builders.</summary>
    public static SemanticZoomNode SemanticZoom(
        Func<Node> zoomedInView,
        Func<Node> zoomedOutView,
        bool isZoomedInView = true)
    {
        ArgumentNullException.ThrowIfNull(zoomedInView);
        ArgumentNullException.ThrowIfNull(zoomedOutView);
        return new SemanticZoomNode(_ => zoomedInView(), _ => zoomedOutView(), null, null, isZoomedInView);
    }

    /// <summary>Creates a controlled <see cref="SemanticZoomNode"/> from parameterless view builders.</summary>
    public static SemanticZoomNode SemanticZoom(
        Func<bool> isZoomedInView,
        Action<bool> setIsZoomedInView,
        Func<Node> zoomedInView,
        Func<Node> zoomedOutView)
    {
        ArgumentNullException.ThrowIfNull(isZoomedInView);
        ArgumentNullException.ThrowIfNull(setIsZoomedInView);
        ArgumentNullException.ThrowIfNull(zoomedInView);
        ArgumentNullException.ThrowIfNull(zoomedOutView);
        return new SemanticZoomNode(_ => zoomedInView(), _ => zoomedOutView(), isZoomedInView, setIsZoomedInView, isZoomedInViewDefault: true);
    }
}

public static partial class FluentModifiers
{
    /// <summary>Sets whether the user can switch views interactively or programmatically on a <see cref="SemanticZoomNode"/>.</summary>
    public static SemanticZoomNode CanChangeViews(this SemanticZoomNode node, bool canChangeViews)
    {
        node.CanChangeViews = canChangeViews;
        return node;
    }

    /// <summary>Binds whether a <see cref="SemanticZoomNode"/> can switch views to a tracked condition.</summary>
    public static SemanticZoomNode CanChangeViews(this SemanticZoomNode node, Func<bool> canChangeViews)
    {
        ArgumentNullException.ThrowIfNull(canChangeViews);
        node.SetCanChangeViewsBinding(canChangeViews);
        return node;
    }

    /// <summary>Sets whether the floating bottom-end zoom toggle button is shown while zoomed in.</summary>
    public static SemanticZoomNode ShowsZoomToggle(this SemanticZoomNode node, bool show = true)
    {
        node.ShowsZoomToggle = show;
        return node;
    }

    /// <summary>Registers a handler invoked just before the active view of a <see cref="SemanticZoomNode"/> changes.</summary>
    public static SemanticZoomNode OnViewChangeStarted(this SemanticZoomNode node, Action<SemanticZoomViewChangedEventArgs> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        node.ViewChangeStarted += handler;
        return node;
    }

    /// <summary>Registers a handler invoked once the active view of a <see cref="SemanticZoomNode"/> has changed.</summary>
    public static SemanticZoomNode OnViewChanged(this SemanticZoomNode node, Action<SemanticZoomViewChangedEventArgs> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        node.ViewChanged += handler;
        return node;
    }
}

/// <summary>
/// A Fluent 2 semantic zoom control made by <see cref="FluentUI.SemanticZoom(Func{SemanticZoomNode, Node}, Func{SemanticZoomNode, Node}, bool)"/>:
/// switches between a zoomed-in collection view and a zoomed-out group index view via two-finger touch pinch,
/// <c>Control</c>/<c>Command</c> + scroll wheel, keyboard shortcuts, group header or tile invocation, and an optional
/// toggle button.
/// </summary>
/// <remarks>
/// Accessibility: role <see cref="SemanticRole.Region"/> with role description <c>"semantic zoom"</c>; child elements inside
/// the currently active view remain directly navigable.
/// </remarks>
public sealed class SemanticZoomNode : Layout, ISemanticBehaviour
{
    private readonly Func<bool> _isZoomedInView;
    private readonly Action<bool> _setIsZoomedInView;
    private readonly Signal<bool> _uncontrolledZoomedIn;
    private readonly Signal<object?> _activeGroup = new(null);
    private readonly Animated<float> _transition = Animated.Create(1f);

    private readonly StackLayout _zoomedInHost;
    private readonly StackLayout _zoomedOutHost;
    private readonly StackLayout _toggleButton;

    private Func<bool>? _canChangeViewsBinding;
    private bool _canChangeViews = true;
    private bool _showsZoomToggle = true;
    private bool _appliedZoomedIn;
    private bool _switching;

    // Two-finger touch pinch tracking.
    private bool _hasTouch0;
    private bool _hasTouch1;
    private uint _touchId0;
    private uint _touchId1;
    private Point _touchPos0;
    private Point _touchPos1;
    private float _pinchInitialDistance;
    private bool _pinchTriggered;

    internal SemanticZoomNode(
        Func<SemanticZoomNode, Node> buildZoomedIn,
        Func<SemanticZoomNode, Node> buildZoomedOut,
        Func<bool>? isZoomedInView,
        Action<bool>? setIsZoomedInView,
        bool isZoomedInViewDefault)
    {
        bool initial = isZoomedInView is not null ? isZoomedInView() : isZoomedInViewDefault;
        _uncontrolledZoomedIn = new Signal<bool>(initial);
        _isZoomedInView = isZoomedInView ?? (() => _uncontrolledZoomedIn.Value);
        _setIsZoomedInView = setIsZoomedInView ?? (v => _uncontrolledZoomedIn.Value = v);
        _appliedZoomedIn = initial;

        ClipsContent = true;

        ZoomedInView = buildZoomedIn(this) ?? throw new InvalidOperationException("Zoomed-in view builder returned null.");
        ZoomedOutView = buildZoomedOut(this) ?? throw new InvalidOperationException("Zoomed-out view builder returned null.");

        _zoomedInHost = UI.Stack(ZoomedInView).AlignItems(Align.Stretch).Clip();
        _zoomedOutHost = UI.Stack(ZoomedOutView).AlignItems(Align.Stretch).Clip();

        _toggleButton = UI.Stack(
                UI.Icon(() => IsZoomedInView ? SemanticZoomStyles.ZoomOutGlyph : SemanticZoomStyles.ZoomInGlyph)
                    .Width(16)
                    .Height(16))
            .AlignItems(Align.Center)
            .Width(SemanticZoomStyles.ToggleButtonSize)
            .Height(SemanticZoomStyles.ToggleButtonSize)
            .Style(SemanticZoomStyles.ToggleButton)
            .Clickable(() => ToggleView())
            .Visible(() => ShouldShowToggleButton())
            .Semantics(s => s.Name(IsZoomedInView ? ControlStrings.Current.ZoomOut : ControlStrings.Current.ZoomIn));

        _zoomedInHost.IsVisible = initial;
        _zoomedOutHost.IsVisible = !initial;

        AddChild(_zoomedInHost);
        AddChild(_zoomedOutHost);
        AddChild(_toggleButton);

        this.Focusable(true)
            .TabStop(false)
            .OnPreviewScroll(OnPreviewScroll)
            .OnPointerPressed(OnTouchDown)
            .OnPointerMoved(OnTouchMove)
            .OnPointerReleased(OnTouchUp)
            .OnControlKeyDown(OnKey);
        SemanticBehaviour = this;

        Binding<bool>.Start(this, _isZoomedInView, static (n, v) => ((SemanticZoomNode)n).OnExternalViewChanged(v));
        Binding<float>.Start(this, () => _transition.Value, static (n, v) => ((SemanticZoomNode)n).ApplyTransition(v));
    }

    /// <summary>Raised before the active view changes.</summary>
    public event Action<SemanticZoomViewChangedEventArgs>? ViewChangeStarted;

    /// <summary>Raised after the active view has changed.</summary>
    public event Action<SemanticZoomViewChangedEventArgs>? ViewChanged;

    /// <summary>The detailed zoomed-in view node.</summary>
    public Node ZoomedInView { get; }

    /// <summary>The overview zoomed-out group index node.</summary>
    public Node ZoomedOutView { get; }

    /// <summary>The floating zoom toggle button node.</summary>
    public Node ToggleButton => _toggleButton;

    /// <summary>The most recent group value supplied to a zoom transition, if any.</summary>
    public object? ActiveGroup => _activeGroup.Value;

    /// <summary>Whether the zoomed-in detail view is currently active; tracked. Setting writes back if <see cref="CanChangeViews"/> is <see langword="true"/>.</summary>
    public bool IsZoomedInView
    {
        get => _isZoomedInView();
        set => SetZoomedInView(value, group: null);
    }

    /// <summary>Whether view switching via gestures, keyboard, or code is enabled; tracked.</summary>
    public bool CanChangeViews
    {
        get => _canChangeViewsBinding?.Invoke() ?? Get(ref _canChangeViews);
        set
        {
            _canChangeViewsBinding = null;
            if (Set(ref _canChangeViews, value))
                InvalidateLayout();
        }
    }

    /// <summary>Whether the bottom-end toggle button is shown while zoomed in; tracked.</summary>
    public bool ShowsZoomToggle
    {
        get => Get(ref _showsZoomToggle);
        set
        {
            if (Set(ref _showsZoomToggle, value))
                InvalidateLayout();
        }
    }

    internal void SetCanChangeViewsBinding(Func<bool> binding)
    {
        _canChangeViewsBinding = binding;
        InvalidateLayout();
    }

    private bool IsZoomedInViewUntracked => Reactive.Untracked(_isZoomedInView);

    private bool CanChangeViewsUntracked => _canChangeViewsBinding is { } b ? Reactive.Untracked(b) : _canChangeViews;

    private bool ShouldShowToggleButton() => _showsZoomToggle && CanChangeViews && IsZoomedInView;

    /// <summary>Switches to the zoomed-out group index view, optionally recording the source <paramref name="group"/>.</summary>
    public void ZoomOut(object? group = null) => SetZoomedInView(zoomedIn: false, group);

    /// <summary>Switches to the zoomed-in detail view, optionally passing a selected <paramref name="group"/> for callers to scroll into view.</summary>
    public void ZoomIn(object? group = null) => SetZoomedInView(zoomedIn: true, group);

    /// <summary>Toggles between the zoomed-in and zoomed-out views.</summary>
    public void ToggleView(object? group = null) => SetZoomedInView(!IsZoomedInViewUntracked, group);

    private void SetZoomedInView(bool zoomedIn, object? group)
    {
        if (!CanChangeViewsUntracked)
            return;

        bool current = IsZoomedInViewUntracked;
        if (zoomedIn == current && zoomedIn == _appliedZoomedIn)
            return;

        _switching = true;
        try
        {
            var args = new SemanticZoomViewChangedEventArgs(isSourceZoomedInView: current, group);
            _activeGroup.Value = group;
            ViewChangeStarted?.Invoke(args);
            _appliedZoomedIn = zoomedIn;
            _setIsZoomedInView(zoomedIn);
            ApplyViewState(zoomedIn, animate: true);
            ViewChanged?.Invoke(args);
        }
        finally
        {
            _switching = false;
        }
    }

    private void OnExternalViewChanged(bool zoomedIn)
    {
        if (_switching || zoomedIn == _appliedZoomedIn)
            return;

        bool current = _appliedZoomedIn;
        var args = new SemanticZoomViewChangedEventArgs(isSourceZoomedInView: current, _activeGroup.Peek());
        ViewChangeStarted?.Invoke(args);
        _appliedZoomedIn = zoomedIn;
        ApplyViewState(zoomedIn, animate: IsMounted);
        ViewChanged?.Invoke(args);
    }

    private void ApplyViewState(bool zoomedIn, bool animate)
    {
        bool hadFocusInside = IsAncestorOrSelf(WindowHost?.FocusedNode);

        _zoomedInHost.IsVisible = zoomedIn;
        _zoomedOutHost.IsVisible = !zoomedIn;

        if (animate && IsMounted && WindowHost is { IsShowing: true } host && !host.Clock.ReducesMotion)
        {
            _transition.SnapTo(0f);
            _ = _transition.AnimateTo(1f, host.Theme.Get(FluentMotion.ControlNormal));
        }
        else
        {
            _transition.SnapTo(1f);
            ApplyTransition(1f);
        }

        if (hadFocusInside)
        {
            Node targetHost = zoomedIn ? _zoomedInHost : _zoomedOutHost;
            if (!TryFocusFirstDescendant(targetHost))
                this.Focus();
        }

        InvalidateLayout();
        InvalidatePaint();
        InvalidateSemantics();
    }

    private void ApplyTransition(float progress)
    {
        float clamped = Math.Clamp(progress, 0f, 1f);
        if (_appliedZoomedIn)
        {
            float scale = SemanticZoomStyles.ZoomedInScale + ((1f - SemanticZoomStyles.ZoomedInScale) * clamped);
            _zoomedInHost.Opacity(clamped);
            _zoomedInHost.Scale(scale);
            _zoomedOutHost.Opacity(1f);
            _zoomedOutHost.Scale(1f);
        }
        else
        {
            float scale = SemanticZoomStyles.ZoomedOutScale + ((1f - SemanticZoomStyles.ZoomedOutScale) * clamped);
            _zoomedOutHost.Opacity(clamped);
            _zoomedOutHost.Scale(scale);
            _zoomedInHost.Opacity(1f);
            _zoomedInHost.Scale(1f);
        }
    }

    private static bool TryFocusFirstDescendant(Node root)
    {
        if (!root.IsVisible || !root.IsEffectivelyEnabled)
            return false;
        if (root.Focus())
            return true;
        foreach (Node child in root.Children)
        {
            if (TryFocusFirstDescendant(child))
                return true;
        }

        return false;
    }

    private void OnPreviewScroll(ScrollEventArgs e)
    {
        if (!IsEffectivelyEnabled || !CanChangeViewsUntracked || e.DeltaY == 0f)
            return;

        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta);
        if ((mods & (KeyModifiers.Control | KeyModifiers.Meta)) == 0 || (mods & KeyModifiers.Alt) != 0)
            return;

        bool wantZoomedIn = e.DeltaY < 0f;
        if (wantZoomedIn != IsZoomedInViewUntracked)
            SetZoomedInView(wantZoomedIn, group: null);

        e.Handled = true;
    }

    private void OnTouchDown(PointerEventArgs e)
    {
        if (e.PointerType != PointerType.Touch || !IsEffectivelyEnabled)
            return;

        uint id = e.Event.PointerId;
        Point pos = e.WindowPosition;
        if (!_hasTouch0 || _touchId0 == id)
        {
            _hasTouch0 = true;
            _touchId0 = id;
            _touchPos0 = pos;
        }
        else if (!_hasTouch1 || _touchId1 == id)
        {
            _hasTouch1 = true;
            _touchId1 = id;
            _touchPos1 = pos;
        }
        else
        {
            _touchId0 = _touchId1;
            _touchPos0 = _touchPos1;
            _touchId1 = id;
            _touchPos1 = pos;
        }

        if (_hasTouch0 && _hasTouch1)
        {
            _pinchInitialDistance = Distance(_touchPos0, _touchPos1);
            _pinchTriggered = false;
        }
    }

    private void OnTouchMove(PointerEventArgs e)
    {
        if (e.PointerType != PointerType.Touch || !IsEffectivelyEnabled)
            return;

        uint id = e.Event.PointerId;
        if (_hasTouch0 && _touchId0 == id)
            _touchPos0 = e.WindowPosition;
        else if (_hasTouch1 && _touchId1 == id)
            _touchPos1 = e.WindowPosition;
        else
            return;

        if (!_hasTouch0 || !_hasTouch1 || _pinchTriggered || _pinchInitialDistance < 1f || !CanChangeViewsUntracked)
            return;

        float distance = Distance(_touchPos0, _touchPos1);
        float ratio = distance / _pinchInitialDistance;
        if (IsZoomedInViewUntracked && ratio <= 1f - SemanticZoomStyles.PinchRatioThreshold)
        {
            _pinchTriggered = true;
            SetZoomedInView(zoomedIn: false, group: null);
            e.Handled = true;
            WindowHost?.CancelPress();
        }
        else if (!IsZoomedInViewUntracked && ratio >= 1f + SemanticZoomStyles.PinchRatioThreshold)
        {
            _pinchTriggered = true;
            SetZoomedInView(zoomedIn: true, group: null);
            e.Handled = true;
            WindowHost?.CancelPress();
        }
    }

    private void OnTouchUp(PointerEventArgs e)
    {
        if (e.PointerType != PointerType.Touch)
            return;

        uint id = e.Event.PointerId;
        if (_hasTouch0 && _touchId0 == id)
        {
            _hasTouch0 = false;
            _pinchInitialDistance = 0f;
            _pinchTriggered = false;
        }
        else if (_hasTouch1 && _touchId1 == id)
        {
            _hasTouch1 = false;
            _pinchInitialDistance = 0f;
            _pinchTriggered = false;
        }
    }

    private static float Distance(Point a, Point b)
    {
        float dx = b.X - a.X;
        float dy = b.Y - a.Y;
        return MathF.Sqrt((dx * dx) + (dy * dy));
    }

    private void OnKey(KeyEventArgs e)
    {
        if (!IsEffectivelyEnabled || !CanChangeViewsUntracked)
            return;

        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta);
        if (e.Key.Named == NamedKey.Escape && mods == KeyModifiers.None && !IsZoomedInViewUntracked)
        {
            SetZoomedInView(zoomedIn: true, group: null);
            e.Handled = true;
            return;
        }

        if ((mods & (KeyModifiers.Control | KeyModifiers.Meta)) != 0 && (mods & KeyModifiers.Alt) == 0 && e.Key.Named == NamedKey.Character)
        {
            switch (e.Key.CodePoint)
            {
                case '-':
                    SetZoomedInView(zoomedIn: false, group: null);
                    e.Handled = true;
                    return;
                case '+':
                case '=':
                    SetZoomedInView(zoomedIn: true, group: null);
                    e.Handled = true;
                    return;
            }
        }
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _hasTouch0 = false;
        _hasTouch1 = false;
        _pinchInitialDistance = 0f;
        _pinchTriggered = false;
        base.OnUnmount();
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        bool boundedBoth = constraints.HasBoundedWidth && constraints.HasBoundedHeight;
        Size own;
        if (boundedBoth)
        {
            own = constraints.Constrain(constraints.Max);
        }
        else
        {
            Size viewMeasured = new(400f, 300f);
            for (int i = 0; i < children.Count; i++)
            {
                Node n = children[i].Node;
                if (n == _zoomedInHost || n == _zoomedOutHost)
                {
                    viewMeasured = children[i].Measure(constraints);
                    children[i].Place(0f, 0f);
                    break;
                }
            }

            own = constraints.Constrain(viewMeasured);
            for (int i = 0; i < children.Count; i++)
            {
                LayoutChild child = children[i];
                if (child.Node == _toggleButton)
                {
                    Size btn = child.Measure(new Constraints(0f, SemanticZoomStyles.ToggleButtonSize, 0f, SemanticZoomStyles.ToggleButtonSize));
                    child.Place(
                        MathF.Max(0f, own.Width - btn.Width - SemanticZoomStyles.ToggleButtonInset),
                        MathF.Max(0f, own.Height - btn.Height - SemanticZoomStyles.ToggleButtonInset));
                }
            }

            return own;
        }

        Constraints viewConstraints = Constraints.Tight(own);
        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            if (child.Node == _zoomedInHost || child.Node == _zoomedOutHost)
            {
                child.Measure(viewConstraints);
                child.Place(0f, 0f);
            }
            else if (child.Node == _toggleButton)
            {
                Size btn = child.Measure(new Constraints(0f, SemanticZoomStyles.ToggleButtonSize, 0f, SemanticZoomStyles.ToggleButtonSize));
                child.Place(
                    MathF.Max(0f, own.Width - btn.Width - SemanticZoomStyles.ToggleButtonInset),
                    MathF.Max(0f, own.Height - btn.Height - SemanticZoomStyles.ToggleButtonInset));
            }
        }

        return own;
    }

    void ISemanticBehaviour.Describe(SemanticsBuilder semantics) =>
        semantics.Role(SemanticRole.Region).RoleDescription(ControlStrings.Current.SemanticZoomRole);

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
}
