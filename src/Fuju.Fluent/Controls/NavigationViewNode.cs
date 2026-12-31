using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// A responsive navigation shell: WinUI's <c>NavigationView</c>. Made by
/// <see cref="FluentUI.NavigationView(Func{string}, Action{string}, NavigationEntry[], Func{Node}, NavigationEntry[], bool, Action, bool, string, NavigationPaneMode, Node, Node, float, float, Func{bool})"/>.
/// </summary>
public sealed partial class NavigationViewNode : Layout
{
    private const byte TierExpanded = 0;
    private const byte TierCompact = 1;
    private const byte TierMinimal = 2;

    private readonly NavSource _source;
    private readonly NavigationEntry? _settings;
    private readonly Func<object?> _selectedKey;
    private readonly Action<object> _select;
    private readonly float _compactThreshold;
    private readonly float _expandedThreshold;
    private readonly bool _showBackButton;
    private bool _isPaneToggleButtonVisible = true;
    private float _openPaneLength = NavigationViewStyles.ExpandedPaneWidth; // Top mode's, which shows no pane.
    private bool _dimContentInOverlay; // Top mode's too.
    private string? _paneAccessibleName;

    private readonly Signal<bool> _isPaneOpen;
    private readonly Signal<byte> _tierSignal;
    private byte _autoTier = 255;
    private Func<bool>? _readPaneOpen;
    private Action<bool>? _writePaneOpen;

    // The menu items (section 0) and the footer items with settings (1) are each one Tab stop, on their selected item;
    // the arrow keys move through both.
    private readonly FocusGroup _focus;

    private readonly StackLayout _contentFrame;
    private SplitViewNode? _split;
    private readonly Node? _topBar;
    private readonly RowLayout? _minimalHeader;
    private StackLayout? _paneToggleButton;
    private StackLayout? _minimalToggleButton;

    internal NavigationViewNode(
        NavSource source,
        NavigationEntry? settings,
        Func<object?> selectedKey,
        Action<object> select,
        Func<Node> content,
        bool showBackButton,
        Action? onBack,
        Func<bool>? isBackEnabled,
        NavigationPaneMode paneMode,
        Node? paneHeader,
        Node? autoSuggestBox,
        float compactThreshold,
        float expandedThreshold)
    {
        _source = source;
        _settings = settings;
        _selectedKey = selectedKey;
        _select = select;
        _showBackButton = showBackButton;
        PaneMode = paneMode;
        _compactThreshold = compactThreshold;
        _expandedThreshold = expandedThreshold;

        _isPaneOpen = new Signal<bool>(paneMode is NavigationPaneMode.Left or NavigationPaneMode.Auto);
        _tierSignal = new Signal<byte>(paneMode == NavigationPaneMode.LeftCompact ? TierCompact : TierExpanded);

        ReadEntries();

        _focus = new FocusGroup
        {
            Orientation = paneMode == NavigationPaneMode.Top ? Orientation.Horizontal : Orientation.Vertical,
            Wraps = true,
        };

        _contentFrame = UI.Stack(UI.Dynamic(content))
            .AlignItems(Align.Stretch)
            .Style(() => IsFlatFrame ? NavigationViewStyles.FlatContentFrame : NavigationViewStyles.ContentFrame)
            .Clip();

        if (paneMode == NavigationPaneMode.Top)
        {
            _topBar = BuildTopBar(showBackButton, onBack, isBackEnabled, paneHeader, autoSuggestBox);
            AddChild(_topBar);
            AddChild(_contentFrame);
            return;
        }

        _minimalHeader = BuildMinimalHeader(showBackButton, onBack, isBackEnabled, out _minimalToggleButton);
        _minimalHeader.Visible(() => _tierSignal.Value == TierMinimal && (_showBackButton || IsPaneToggleButtonVisible));

        SplitViewNode split = FluentUI.SplitView(
                () => _isPaneOpen.Value,
                OnPaneDismissed,
                s =>
                {
                    _split = s;
                    return UI.SelectionIndicator(BuildLeftPane(showBackButton, onBack, isBackEnabled, paneHeader, autoSuggestBox), VisualItem);
                },
                UI.Column(_minimalHeader, _contentFrame.Grow()).AlignItems(Align.Stretch),
                SplitModeOf(_tierSignal.Peek()),
                openPaneLength: NavigationViewStyles.ExpandedPaneWidth,
                compactPaneLength: NavigationViewStyles.CompactPaneWidth)
            .InlinePaneStyle((Style?)null)
            .OverlayPaneStyle(NavigationViewStyles.OverlayPane)
            .PaneAccessibleName(() => PaneAccessibleName);
        AddChild(split);
        Effect.Start(ShowFirstSelected);
        Binding<bool>.Start(this, () => !IsPaneCompact, static (n, shows) => ((NavigationViewNode)n)._showsNested.Value = shows);
    }

    /// <summary>
    /// What assistive technologies call the pane, a navigation landmark ("Sections"), at the side or at the top; tracked.
    /// A window with several navigation landmarks (a pager or a breadcrumb bar in the page) names each, so that a screen
    /// reader's list of landmarks tells them apart.
    /// </summary>
    public string? PaneAccessibleName
    {
        get => Get(ref _paneAccessibleName);
        set => Set(ref _paneAccessibleName, value);
    }

    /// <summary>Whether the navigation pane is open; tracked.</summary>
    public bool IsPaneOpen
    {
        get => _isPaneOpen.Value;
        set
        {
            if (value == _isPaneOpen.Peek())
                return;
            if (_writePaneOpen is { } write && !IsOverlayTier(_tierSignal.Peek()))
            {
                write(value);
                value = Reactive.Untracked(_readPaneOpen!);
            }

            _isPaneOpen.Value = value;
        }
    }

    /// <summary>
    /// Whether the pane shows its own toggle button; tracked. Hidden, the pane opens and closes through
    /// <see cref="TogglePane"/> or <see cref="IsPaneOpen"/> alone, from a button elsewhere (a title bar's, say). A
    /// minimal pane's header strip, left with nothing in it, takes no room. Top mode has no toggle button.
    /// </summary>
    public bool IsPaneToggleButtonVisible
    {
        get => Get(ref _isPaneToggleButtonVisible);
        set => Set(ref _isPaneToggleButtonVisible, value);
    }

    /// <summary>
    /// The pane's width when open, in logical pixels; tracked. It is more than
    /// <see cref="NavigationViewStyles.CompactPaneWidth"/> and starts at
    /// <see cref="NavigationViewStyles.ExpandedPaneWidth"/>. An open pane takes a new width at once, and dragging the
    /// grip of a resizable pane writes it. Top mode has no pane to size.
    /// </summary>
    public float OpenPaneLength
    {
        get => _split?.OpenPaneLength ?? Get(ref _openPaneLength);
        set
        {
            if (!float.IsFinite(value) || value <= NavigationViewStyles.CompactPaneWidth)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_split is { } split)
                split.OpenPaneLength = value;
            else
                Set(ref _openPaneLength, value);
        }
    }

    /// <summary>
    /// Whether the page is dimmed while the pane lies open over it, in compact and minimal mode; tracked. The dimming
    /// fades with the pane. Off at first, as WinUI's <c>LightDismissOverlayMode</c>, which is <c>Auto</c>, dims only on Xbox; a click beside the
    /// pane closes it either way.
    /// </summary>
    public bool DimContentInOverlay
    {
        get => _split?.DimContentInOverlay ?? Get(ref _dimContentInOverlay);
        set
        {
            if (_split is { } split)
                split.DimContentInOverlay = value;
            else
                Set(ref _dimContentInOverlay, value);
        }
    }

    /// <summary>The pane, or the bar in top mode, for styling and tests.</summary>
    public Node PaneHost => _split?.PaneHost ?? _topBar!;

    /// <summary>The frame around the page, for styling and tests.</summary>
    public Node ContentHost => _contentFrame;

    /// <summary>The grip at the open pane's end edge that resizes it, once the pane is resizable; for tests and styling.</summary>
    public Node? PaneResizeGrip => _split?.PaneResizeGrip;

    /// <summary>Opens the pane when it is closed and closes it when it is open, as its toggle button does.</summary>
    public void TogglePane() => IsPaneOpen = !_isPaneOpen.Peek();

    /// <summary>
    /// Lets the user resize the open pane between two widths: a grip at its end edge shows the column resize cursor and is
    /// dragged, and takes focus, where the arrow keys move the edge by 8 px (left and right mirrored in right-to-left
    /// layout) and <c>Home</c> and <c>End</c> take it to the limits. The width is <see cref="OpenPaneLength"/>. Call it
    /// again for other limits. Does nothing in top mode.
    /// </summary>
    /// <remarks>Accessibility: the grip's role is splitter, with a range value: the open pane's width.</remarks>
    /// <param name="minimumLength">The narrowest the user makes the open pane, more than <see cref="NavigationViewStyles.CompactPaneWidth"/>.</param>
    /// <param name="maximumLength">The widest the user makes the open pane.</param>
    public void MakePaneResizable(float minimumLength, float maximumLength)
    {
        if (!float.IsFinite(minimumLength) || minimumLength <= NavigationViewStyles.CompactPaneWidth)
            throw new ArgumentOutOfRangeException(nameof(minimumLength));
        if (!float.IsFinite(maximumLength) || maximumLength < minimumLength)
            throw new ArgumentOutOfRangeException(nameof(maximumLength));
        _split?.MakePaneResizable(minimumLength, maximumLength);
    }

    /// <summary>
    /// Keeps whether the pane is open where the application says, a setting for one, while it stands beside the page
    /// (<see cref="NavigationPaneMode.Left"/>, and <see cref="NavigationPaneMode.Auto"/> in a wide window). A pane that
    /// opens over the page is closed at first and is not written, so that opening it in a narrow window changes no setting.
    /// </summary>
    /// <param name="isOpen">Reads whether the pane is open; tracked.</param>
    /// <param name="setOpen">Writes it when the user opens or closes the pane.</param>
    public void BindPaneOpen(Func<bool> isOpen, Action<bool> setOpen)
    {
        ArgumentNullException.ThrowIfNull(isOpen);
        ArgumentNullException.ThrowIfNull(setOpen);
        _readPaneOpen = isOpen;
        _writePaneOpen = setOpen;
        if (PaneMode is NavigationPaneMode.Left or NavigationPaneMode.Auto)
        {
            Binding<bool>.Start(this, isOpen, static (n, open) =>
            {
                var view = (NavigationViewNode)n;
                if (!IsOverlayTier(view._tierSignal.Peek()))
                    view._isPaneOpen.Value = open;
            });
        }
    }

    /// <summary>The pane display mode configured for this navigation view.</summary>
    public NavigationPaneMode PaneMode { get; }

    /// <summary>
    /// How the pane is shown now: <see cref="PaneMode"/>'s, or what <see cref="NavigationPaneMode.Auto"/> made of the
    /// width; tracked. Top mode is <see cref="NavigationViewDisplayMode.Expanded"/>.
    /// </summary>
    public NavigationViewDisplayMode DisplayMode => _tierSignal.Value switch
    {
        TierExpanded => NavigationViewDisplayMode.Expanded,
        TierCompact => NavigationViewDisplayMode.Compact,
        _ => NavigationViewDisplayMode.Minimal,
    };

    /// <summary>The minimum width for compact mode when <see cref="PaneMode"/> is <see cref="NavigationPaneMode.Auto"/>.</summary>
    public float CompactThreshold => _compactThreshold;

    /// <summary>The minimum width for expanded mode when <see cref="PaneMode"/> is <see cref="NavigationPaneMode.Auto"/>.</summary>
    public float ExpandedThreshold => _expandedThreshold;

    private static bool IsOverlayTier(byte tier) => tier != TierExpanded;

    private static SplitViewDisplayMode SplitModeOf(byte tier) => tier switch
    {
        TierExpanded => SplitViewDisplayMode.CompactInline,
        TierCompact => SplitViewDisplayMode.CompactOverlay,
        _ => SplitViewDisplayMode.Overlay,
    };

    private bool IsOverlayOpen => IsOverlayTier(_tierSignal.Value) && _isPaneOpen.Value;

    private bool IsFlatFrame => PaneMode == NavigationPaneMode.Top || _tierSignal.Value == TierMinimal;

    // A minimal pane slides in and out as it is when open; the others widen from the compact strip, and what the strip has
    // no room for fades in as they do.
    private bool IsPaneCompact => _tierSignal.Value != TierMinimal && _split!.PaneLength <= NavigationViewStyles.CompactPaneWidth + 0.5f;

    private float PaneOpenFraction => _tierSignal.Value == TierMinimal ? 1 : _split!.PaneOpenProgress;

    private float PaneLabelOpacity => _tierSignal.Value == TierMinimal
        ? 1
        : Math.Clamp((_split!.PaneLength - (NavigationViewStyles.CompactPaneWidth + 8f)) / 72f, 0f, 1f);

    private float PaneHeaderOpacity => Math.Clamp((PaneOpenFraction - 0.35f) / 0.45f, 0f, 1f);

    private float PaneSeparatorOpacity => Math.Clamp(1f - (PaneOpenFraction / 0.35f), 0f, 1f);

    /// <summary>Escape, or a click beside the open pane, closes it; focus goes back to the button that opens it.</summary>
    private void OnPaneDismissed(bool open)
    {
        IsPaneOpen = open;
        if (!open && _isPaneToggleButtonVisible)
            (_tierSignal.Peek() == TierMinimal ? _minimalToggleButton : _paneToggleButton)?.Focus();
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        float width = constraints.HasBoundedWidth ? constraints.MaxWidth : _expandedThreshold;
        float height = constraints.HasBoundedHeight ? constraints.MaxHeight : 600;

        if (PaneMode == NavigationPaneMode.Top)
        {
            LayoutChild top = children[0];
            Size topSize = top.Measure(new Constraints(width, width, 0, height));
            top.Place(0, 0);
            LayoutChild content = children[1];
            content.Measure(Constraints.Tight(new Size(width, MathF.Max(0, height - topSize.Height))));
            content.Place(0, topSize.Height);
            return constraints.Constrain(new Size(width, height));
        }

        if (PaneMode == NavigationPaneMode.Auto)
        {
            byte tier = width >= _expandedThreshold ? TierExpanded
                : width >= _compactThreshold ? TierCompact
                : TierMinimal;
            if (tier != _autoTier)
            {
                _autoTier = tier;
                _tierSignal.Value = tier;
                _isPaneOpen.Value = tier == TierExpanded && (_readPaneOpen is not { } read || Reactive.Untracked(read));
                _split!.DisplayMode = SplitModeOf(tier);
            }
        }

        children[0].Measure(Constraints.Tight(new Size(width, height)));
        children[0].Place(0, 0);
        return constraints.Constrain(new Size(width, height));
    }

    private RowLayout BuildMinimalHeader(bool showBackButton, Action? onBack, Func<bool>? isBackEnabled, out StackLayout toggle)
    {
        var row = new RowLayout();
        row.Gap(4).Padding(4, 2).AlignItems(Align.Center).MinHeight(NavigationViewStyles.MinimalHeaderHeight);
        if (showBackButton)
            row.Add(CreateBackButton(onBack, isBackEnabled));
        toggle = CreateHamburgerButton();
        row.Add(toggle);
        return row;
    }

    private static readonly Action NoOp = static () => { };

    private static StackLayout CreateBackButton(Action? onBack, Func<bool>? isBackEnabled)
    {
        StackLayout back = UI.Stack(UI.Icon(Glyphs.Back).Width(16).Height(16))
            .AlignItems(Align.Center)
            .Width(40)
            .Height(36)
            .Style(NavigationViewStyles.PaneButton)
            .Clickable(onBack ?? NoOp)
            .Semantics(static s => s.Name(ControlStrings.Current.Back))
            .ToolTip(static () => UI.Text(static () => ControlStrings.Current.Back));

        if (isBackEnabled is not null)
            back.Enabled(isBackEnabled);
        else if (onBack is null)
            back.Enabled(false);
        return back;
    }

    private StackLayout CreateHamburgerButton() =>
        UI.Stack(UI.Icon(Glyphs.Navigation).Width(16).Height(16))
            .AlignItems(Align.Center)
            .Width(40)
            .Height(36)
            .Style(NavigationViewStyles.PaneButton)
            .Clickable(TogglePane)
            .Semantics(s => s.Name(ControlStrings.Current.NavigationToggle).Expanded(IsPaneOpen))
            .ToolTip(static () => UI.Text(static () => ControlStrings.Current.NavigationToggle))
            .Visible(() => IsPaneToggleButtonVisible);
}
