using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>How a <see cref="NavigationViewNode"/> arranges and adapts its navigation pane.</summary>
public enum NavigationPaneMode : byte
{
    /// <summary>Adapts automatically between expanded, compact, and minimal left panes based on available width.</summary>
    Auto,

    /// <summary>Always displays the navigation pane on the start side, toggling inline between expanded and compact.</summary>
    Left,

    /// <summary>Displays a compact icon-only pane on the start side that opens as an expanded overlay pane when toggled.</summary>
    LeftCompact,

    /// <summary>Displays top-level navigation items in a horizontal bar above the content.</summary>
    Top,
}

/// <summary>
/// Base class for entries in a <see cref="NavigationViewNode"/>: an item, a section header, or a separator.
/// </summary>
public abstract class NavigationEntry
{
    private protected NavigationEntry()
    {
    }
}

/// <summary>A selectable navigation destination (optionally containing nested child items) in a <see cref="NavigationViewNode"/>.</summary>
public sealed class NavigationViewItem : NavigationEntry
{
    /// <summary>Creates a navigation item.</summary>
    /// <param name="key">The unique key identifying this destination.</param>
    /// <param name="label">The display label.</param>
    /// <param name="icon">Optional 16 px icon path.</param>
    /// <param name="badge">Optional <see cref="InfoBadgeNode"/> displayed at the trailing end of the item.</param>
    /// <param name="isEnabled">Optional tracked predicate controlling whether the item is enabled.</param>
    /// <param name="children">Optional nested child navigation items.</param>
    public NavigationViewItem(
        string key,
        string label,
        VectorPath? icon = null,
        InfoBadgeNode? badge = null,
        Func<bool>? isEnabled = null,
        params NavigationViewItem[] children)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(children);
        Key = key;
        Label = label;
        Icon = icon;
        Badge = badge;
        IsEnabled = isEnabled;
        Children = children.Length == 0 ? null : children;
    }

    /// <summary>The unique key identifying this destination.</summary>
    public string Key { get; }

    /// <summary>The display label.</summary>
    public string Label { get; }

    /// <summary>The optional 16 px icon path.</summary>
    public VectorPath? Icon { get; }

    /// <summary>The optional badge node shown at the trailing edge of the item.</summary>
    public InfoBadgeNode? Badge { get; }

    /// <summary>Nested child items under this item, or <see langword="null"/> if none.</summary>
    public NavigationViewItem[]? Children { get; }

    /// <summary>Whether the item is enabled; tracked. <see langword="null"/> for always enabled.</summary>
    public Func<bool>? IsEnabled { get; }
}

/// <summary>A section heading separating groups of items in a <see cref="NavigationViewNode"/>.</summary>
public sealed class NavigationViewItemHeader : NavigationEntry
{
    /// <summary>Creates a navigation section header.</summary>
    /// <param name="title">The section heading text.</param>
    public NavigationViewItemHeader(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        Title = title;
    }

    /// <summary>The section heading text.</summary>
    public string Title { get; }
}

/// <summary>A divider line separating groups of items in a <see cref="NavigationViewNode"/>.</summary>
public sealed class NavigationViewItemSeparator : NavigationEntry
{
    /// <summary>Creates a navigation separator.</summary>
    public NavigationViewItemSeparator()
    {
    }
}

/// <summary>The looks of <see cref="NavigationViewNode"/>, from WinUI's <c>NavigationView_themeresources.xaml</c>.</summary>
public static class NavigationViewStyles
{
    private static Style? s_item, s_selectedItem, s_paneButton, s_overlayPane, s_contentFrame, s_flatContentFrame;

    /// <summary>The navigation pane's width when expanded, in logical pixels.</summary>
    public const float ExpandedPaneWidth = 280;

    /// <summary>The navigation pane's width when compact (icons only), in logical pixels.</summary>
    public const float CompactPaneWidth = 48;

    /// <summary>The top navigation strip's height in <see cref="NavigationPaneMode.Top"/>, in logical pixels.</summary>
    public const float TopBarHeight = 48;

    /// <summary>The minimal mode header strip height, in logical pixels.</summary>
    public const float MinimalHeaderHeight = 40;

    /// <summary>The height of a navigation item row, in logical pixels.</summary>
    public const float ItemHeight = 36;

    /// <summary>The thickness of the selection indicator pill, in logical pixels.</summary>
    public const float PillThickness = 3;

    /// <summary>The resting length of the selection indicator pill, in logical pixels.</summary>
    public const float PillLength = 16;

    /// <summary>The corner radius of the selection indicator pill, in logical pixels.</summary>
    public const float PillRadius = 1.5f;

    /// <summary>Selection indicator pill fill: <c>AccentFillColorDefault</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken SelectionIndicator = ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight);

    /// <summary>Section header foreground: <c>TextFillColorSecondary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken HeaderForeground = ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.WindowText);

    /// <summary>Content host fill: <c>LayerFillColorDefault</c>, Window in high contrast.</summary>
    public static readonly ColorToken ContentBackground = ColorToken.DefineAlias(FluentColors.LayerFillColorDefault, HighContrastRole.Window);

    /// <summary>Content host border: <c>CardStrokeColorDefault</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken ContentBorder = ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.WindowText);

    /// <summary>Overlay pane background in compact/minimal modes: <c>SolidBackgroundFillColorBase</c>, Window in high contrast.</summary>
    public static readonly ColorToken OverlayPaneBackground = ColorToken.DefineAlias(FluentColors.SolidBackgroundFillColorBase, HighContrastRole.Window);

    /// <summary>Overlay pane border: <c>SurfaceStrokeColorFlyout</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken OverlayPaneBorder = ColorToken.DefineAlias(FluentColors.SurfaceStrokeColorFlyout, HighContrastRole.WindowText);

    /// <summary>Unselected navigation item backgrounds: transparent, subtle secondary on hover, subtle tertiary when pressed.</summary>
    public static readonly StateTokens ItemBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>Selected navigation item backgrounds: subtle secondary at rest, subtle tertiary on hover and press.</summary>
    public static readonly StateTokens SelectedItemBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>Unselected navigation item foregrounds: primary, secondary pressed, disabled.</summary>
    public static readonly StateTokens ItemForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Selected navigation item foregrounds.</summary>
    public static readonly StateTokens SelectedItemForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>An unselected navigation item: radius 4, subtle fills, 83 ms transition, and keyboard focus visual.</summary>
    public static Style Item => s_item ??= BuildItem(selected: false);

    /// <summary>A selected navigation item: secondary subtle fill at rest, tertiary on hover/press.</summary>
    public static Style SelectedItem => s_selectedItem ??= BuildItem(selected: true);

    /// <summary>Pane navigation buttons (back and hamburger toggle): subtle fills, radius 4, 83 ms transition, and keyboard focus visual.</summary>
    public static Style PaneButton => s_paneButton ??= Freeze(new Style()
        .Background(ItemBackground.Rest)
        .Foreground(ItemForeground.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(ItemBackground.Hover).Foreground(ItemForeground.Hover))
        .Pressed(static s => s.Background(ItemBackground.Pressed).Foreground(ItemForeground.Pressed))
        .Disabled(static s => s.Background(ItemBackground.Disabled).Foreground(ItemForeground.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>Overlay pane look when opened over content in compact or minimal mode.</summary>
    public static Style OverlayPane => s_overlayPane ??= Freeze(new Style()
        .Background(OverlayPaneBackground)
        .BackgroundInsideBorder(true)
        .BorderWidth(new Insets(0, 0, 1, 0))
        .BorderColor(OverlayPaneBorder)
        .CornerRadius(RelativeCornerRadii.End(8))
        .Elevation(FluentElevation.Flyout));

    /// <summary>Content host in left modes: <c>LayerFillColorDefault</c>, 1 px top-start card border, and 8 px top-start radius.</summary>
    public static Style ContentFrame => s_contentFrame ??= Freeze(new Style()
        .Background(ContentBackground)
        .BackgroundInsideBorder(true)
        .BorderWidth(new Insets(1, 1, 0, 0))
        .BorderColor(ContentBorder)
        .CornerRadius(new RelativeCornerRadii(8, 0, 0, 0)));

    /// <summary>Content host in minimal and top modes: <c>LayerFillColorDefault</c> with a 1 px top border.</summary>
    public static Style FlatContentFrame => s_flatContentFrame ??= Freeze(new Style()
        .Background(ContentBackground)
        .BackgroundInsideBorder(true)
        .BorderWidth(new Insets(0, 1, 0, 0))
        .BorderColor(ContentBorder)
        .CornerRadius(0));

    private static Style BuildItem(bool selected)
    {
        StateTokens bg = selected ? SelectedItemBackground : ItemBackground;
        StateTokens fg = selected ? SelectedItemForeground : ItemForeground;
        return Freeze(new Style()
            .Background(bg.Rest)
            .Foreground(fg.Rest)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Cursor(CursorShape.Arrow)
            .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
            .Hover(s => s.Background(bg.Hover).Foreground(fg.Hover))
            .Pressed(s => s.Background(bg.Pressed).Foreground(fg.Pressed))
            .Disabled(s => s.Background(bg.Disabled).Foreground(fg.Disabled))
            .FocusVisible(static s => s.FocusVisual()));
    }

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

public static partial class FluentUI
{
    /// <summary>A selectable item for <see cref="NavigationView"/>.</summary>
    /// <param name="key">The unique key identifying this item.</param>
    /// <param name="label">The display label.</param>
    /// <param name="icon">Optional 16 px icon path.</param>
    /// <param name="badge">Optional <see cref="InfoBadgeNode"/> displayed at the trailing end of the item.</param>
    /// <param name="isEnabled">Optional tracked predicate controlling whether the item is enabled.</param>
    /// <param name="children">Optional nested child items.</param>
    public static NavigationViewItem NavigationViewItem(
        string key,
        string label,
        VectorPath? icon = null,
        InfoBadgeNode? badge = null,
        Func<bool>? isEnabled = null,
        params NavigationViewItem[] children)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(children);
        return new NavigationViewItem(key, label, icon, badge, isEnabled, children);
    }

    /// <summary>A section heading for <see cref="NavigationView"/>.</summary>
    /// <param name="title">The heading text.</param>
    public static NavigationViewItemHeader NavigationViewItemHeader(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        return new NavigationViewItemHeader(title);
    }

    /// <summary>A horizontal (or vertical in top mode) divider line for <see cref="NavigationView"/>.</summary>
    public static NavigationViewItemSeparator NavigationViewItemSeparator() => new();

    /// <summary>
    /// A responsive navigation shell with collapsible pane, optional top mode, nested items, animated selection
    /// indicator, footer items, optional back and settings entries, and content frame: WinUI's <c>NavigationView</c>.
    /// </summary>
    /// <remarks>
    /// Accessibility: the pane is a navigation landmark, named by <c>.PaneAccessibleName(...)</c>. Its items, and the footer's, are each a list box of options,
    /// the current page selected, or a tree of items with their level and expanded state when some have children; in top
    /// mode they are tabs, as WinUI's are. Each item has its position among its siblings. The keyboard is that of those
    /// widgets: the items, and the footer's, are each one <c>Tab</c> stop, on the selected item. The arrow keys go through
    /// the items and on into the footer's, <c>Home</c> and <c>End</c> to the first and last of either (right and left also
    /// expand and collapse an item with children).
    /// <para>
    /// The pane's own toggle button gives way to one elsewhere with <c>.PaneToggleButtonVisible(false)</c> and
    /// <see cref="NavigationViewNode.TogglePane"/>, which a <c>TitleBar</c> takes as its
    /// <c>onPaneToggle</c>. The open pane is 280 px wide unless <c>.OpenPaneLength(...)</c> says otherwise, and the
    /// user resizes it once it is <c>.PaneResizable(...)</c>.
    /// </para>
    /// </remarks>
    /// <param name="selectedKey">Returns the currently selected item key; tracked.</param>
    /// <param name="select">Called when an item is selected with its key.</param>
    /// <param name="items">The primary navigation entries.</param>
    /// <param name="content">Creates the page content for the active selection; evaluated inside a <see cref="DynamicNode"/>.</param>
    /// <param name="footerItems">Optional entries pinned at the bottom (or end in top mode).</param>
    /// <param name="showBackButton">Whether to show the back button.</param>
    /// <param name="onBack">Called when the back button is clicked; disabled when <see langword="null"/> unless <paramref name="isBackEnabled"/> says otherwise.</param>
    /// <param name="showSettings">Whether to append a localized Settings item pinned to the footer.</param>
    /// <param name="settingsKey">The key used when the Settings item is selected.</param>
    /// <param name="paneMode">How the navigation pane behaves and adapts to width.</param>
    /// <param name="paneHeader">Optional custom header content placed beside the pane toggle button.</param>
    /// <param name="autoSuggestBox">Optional search/suggest box shown when the pane is expanded or in top mode.</param>
    /// <param name="compactThreshold">Minimum width (in logical pixels) for compact mode in <see cref="NavigationPaneMode.Auto"/>; below this uses minimal mode.</param>
    /// <param name="expandedThreshold">Minimum width (in logical pixels) for expanded mode in <see cref="NavigationPaneMode.Auto"/>.</param>
    /// <param name="isBackEnabled">Optional tracked predicate controlling whether the back button is enabled.</param>
    public static NavigationViewNode NavigationView(
        Func<string?> selectedKey,
        Action<string> select,
        NavigationEntry[] items,
        Func<Node> content,
        NavigationEntry[]? footerItems = null,
        bool showBackButton = false,
        Action? onBack = null,
        bool showSettings = false,
        string settingsKey = "settings",
        NavigationPaneMode paneMode = NavigationPaneMode.Auto,
        Node? paneHeader = null,
        Node? autoSuggestBox = null,
        float compactThreshold = 640,
        float expandedThreshold = 1008,
        Func<bool>? isBackEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(selectedKey);
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(settingsKey);
        ArgumentOutOfRangeException.ThrowIfNegative(compactThreshold);
        ArgumentOutOfRangeException.ThrowIfLessThan(expandedThreshold, compactThreshold);
        return new NavigationViewNode(
            selectedKey, select, items, content, footerItems,
            showBackButton, onBack, isBackEnabled, showSettings, settingsKey,
            paneMode, paneHeader, autoSuggestBox, compactThreshold, expandedThreshold);
    }
}

/// <summary>
/// A responsive navigation shell: WinUI's <c>NavigationView</c>. Made by <see cref="FluentUI.NavigationView"/>.
/// </summary>
public sealed partial class NavigationViewNode : Layout
{
    private const byte TierExpanded = 0;
    private const byte TierCompact = 1;
    private const byte TierMinimal = 2;

    // The resize grip's width and an arrow key's step, as SplitPanel's divider has them. The grip lies over the page
    // but for its first pixels, which leaves the pane's scroll bar to the pointer.
    private const float ResizeGrip = 9;
    private const float ResizeGripInside = 2;
    private const float ResizeKeyboardStep = 8;

    private readonly Func<string?> _selectedKey;
    private readonly Action<string> _select;
    private readonly NavigationEntry[] _items;
    private readonly NavigationEntry[] _footerItems;
    private readonly bool _showSettings;
    private readonly string _settingsKey;
    private readonly float _compactThreshold;
    private readonly float _expandedThreshold;
    private readonly bool _showBackButton;
    private bool _isPaneToggleButtonVisible = true;
    private float _openPaneLength = NavigationViewStyles.ExpandedPaneWidth;
    private float _minOpenPaneLength;
    private float _maxOpenPaneLength;
    private float _dragStartLength;

    private readonly Signal<bool> _isPaneOpen;
    private readonly Signal<byte> _tierSignal;
    private readonly Animated<float> _paneWidth;
    private byte _autoTier = 255;

    private readonly List<NavItemRecord> _navItems = [];
    private readonly Dictionary<string, NavItemRecord> _keyMap = new(StringComparer.Ordinal);

    // The menu items (section 0) and the footer items with settings (1) are each one Tab stop, on their selected item;
    // the arrow keys move through both.
    private readonly FocusGroup _focus;
    private readonly SelectionIndicatorNode _indicator;
    private string? _paneAccessibleName;

    private readonly StackLayout _contentFrame;
    private readonly StackLayout? _pane;
    private readonly StackLayout? _scrim;
    private readonly RowLayout? _minimalHeader;
    private readonly StackLayout? _paneToggleButton;
    private readonly StackLayout? _minimalToggleButton;
    private StackLayout? _paneResizeGrip;

    internal NavigationViewNode(
        Func<string?> selectedKey,
        Action<string> select,
        NavigationEntry[] items,
        Func<Node> content,
        NavigationEntry[]? footerItems,
        bool showBackButton,
        Action? onBack,
        Func<bool>? isBackEnabled,
        bool showSettings,
        string settingsKey,
        NavigationPaneMode paneMode,
        Node? paneHeader,
        Node? autoSuggestBox,
        float compactThreshold,
        float expandedThreshold)
    {
        _selectedKey = selectedKey;
        _select = select;
        _items = items;
        _footerItems = footerItems ?? [];
        _showSettings = showSettings;
        _settingsKey = settingsKey;
        _showBackButton = showBackButton;
        PaneMode = paneMode;
        _compactThreshold = compactThreshold;
        _expandedThreshold = expandedThreshold;

        bool initialOpen = paneMode is NavigationPaneMode.Left or NavigationPaneMode.Auto;
        byte initialTier = paneMode == NavigationPaneMode.LeftCompact ? TierCompact : TierExpanded;
        _isPaneOpen = new Signal<bool>(initialOpen);
        _tierSignal = new Signal<byte>(initialTier);
        _paneWidth = Animated.Create(initialOpen ? NavigationViewStyles.ExpandedPaneWidth : NavigationViewStyles.CompactPaneWidth);

        string? initialSelected = Reactive.Untracked(selectedKey);
        RegisterEntries(_items, parent: null, initialSelected, group: 0);
        RegisterEntries(_footerItems, parent: null, initialSelected, group: 1);
        if (_showSettings)
        {
            var settingsItem = new NavigationViewItem(_settingsKey, ControlStrings.English.Settings, Glyphs.Settings);
            var settingsRecord = new NavItemRecord(settingsItem, parent: null, expanded: null, group: 1);
            _navItems.Add(settingsRecord);
            _keyMap[_settingsKey] = settingsRecord;
        }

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
            Node topContent = BuildTopBar(showBackButton, onBack, isBackEnabled, paneHeader, autoSuggestBox, out _indicator);
            AddChild(topContent);
            AddChild(_contentFrame);
        }
        else
        {
            Node paneBody = BuildLeftPane(showBackButton, onBack, isBackEnabled, paneHeader, autoSuggestBox, out _paneToggleButton);
            _indicator = UI.SelectionIndicator(paneBody, VisualItem);

            _pane = UI.Stack(_indicator)
                .AlignItems(Align.Stretch)
                .Style(() => IsOverlayOpen ? NavigationViewStyles.OverlayPane : null)
                .Clip()
                .Role(SemanticRole.Navigation)
                .Semantics(s => s.Name(PaneAccessibleName))
                .Visible(() => _tierSignal.Value != TierMinimal || _isPaneOpen.Value || _paneWidth.Value > 0.5f);

            _scrim = UI.Stack()
                .Background(FluentColors.SubtleFillColorTransparent)
                .Visible(() => IsOverlayOpen)
                .Clickable(() => IsPaneOpen = false)
                .Focusable(false);

            _minimalHeader = BuildMinimalHeader(showBackButton, onBack, isBackEnabled, out _minimalToggleButton);
            _minimalHeader.Visible(() => _tierSignal.Value == TierMinimal && (_showBackButton || IsPaneToggleButtonVisible));

            AddChild(_contentFrame);
            AddChild(_minimalHeader);
            AddChild(_scrim);
            AddChild(_pane);

            Binding<bool>.Start(this, () => _isPaneOpen.Value, static (n, open) => ((NavigationViewNode)n).OnPaneOpenChanged(open));
            Binding<float>.Start(this, () => _paneWidth.Value, static (n, _) => ((NavigationViewNode)n).InvalidateLayout());
            _pane.OnControlKeyDown(OnPaneKey);
            this.OnControlKeyDown(OnRootKey);
        }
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
        set => _isPaneOpen.Value = value;
    }

    /// <summary>
    /// Whether the pane shows its own toggle button; tracked. Hidden, the pane opens and closes through
    /// <see cref="TogglePane"/> or <see cref="IsPaneOpen"/> alone, from a button elsewhere (a title bar's, say). A
    /// minimal pane's header strip, left with nothing in it, takes no room. Top mode has no toggle button.
    /// </summary>
    public bool IsPaneToggleButtonVisible
    {
        get => Get(ref _isPaneToggleButtonVisible);
        set
        {
            if (Set(ref _isPaneToggleButtonVisible, value))
                InvalidateLayout();
        }
    }

    /// <summary>
    /// The pane's width when open, in logical pixels; tracked. It is more than
    /// <see cref="NavigationViewStyles.CompactPaneWidth"/> and starts at
    /// <see cref="NavigationViewStyles.ExpandedPaneWidth"/>. An open pane takes a new width at once, and dragging the
    /// grip of a resizable pane writes it. Top mode has no pane to size.
    /// </summary>
    public float OpenPaneLength
    {
        get => Get(ref _openPaneLength);
        set
        {
            if (!float.IsFinite(value) || value <= NavigationViewStyles.CompactPaneWidth)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (!Set(ref _openPaneLength, value))
                return;
            if (PaneMode != NavigationPaneMode.Top && _isPaneOpen.Peek())
                _paneWidth.SnapTo(value);
            InvalidateLayout();
            _paneResizeGrip?.InvalidateSemantics(); // Its value is the open pane's width.
        }
    }

    /// <summary>The grip at the open pane's end edge that resizes it, once the pane is resizable; for tests and styling.</summary>
    public Node? PaneResizeGrip => _paneResizeGrip;

    /// <summary>Opens the pane when it is closed and closes it when it is open, as its toggle button does.</summary>
    public void TogglePane() => IsPaneOpen = !IsPaneOpen;

    /// <summary>
    /// Lets the user resize the open pane between two widths: a 9 px grip at its end edge shows the column resize
    /// cursor and is dragged, and takes focus, where the keyboard is <c>.Adjustable</c>'s: the arrow keys move the edge
    /// to the next multiple of 8 px (left and right mirrored in right-to-left layout) and <c>Home</c> and <c>End</c>
    /// take it to the limits. The width is <see cref="OpenPaneLength"/>. Does nothing in top mode.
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
        if (PaneMode == NavigationPaneMode.Top)
            return;
        _minOpenPaneLength = minimumLength;
        _maxOpenPaneLength = maximumLength;
        if (_paneResizeGrip is not null)
            RemoveChildAt(IndexOfChild(_paneResizeGrip)); // The grip's range is fixed when it is made.

        _paneResizeGrip = UI.Stack()
            .Style(SplitPanelStyles.Divider)
            .Cursor(CursorShape.ResizeColumn)
            .Draggable(OnResizeDrag, axis: Orientation.Horizontal)
            .Adjustable(() => OpenPaneLength, length => ResizePane((float)length), minimumLength, maximumLength,
                smallChange: ResizeKeyboardStep, largeChange: ResizeKeyboardStep, orientation: Orientation.Vertical)
            .Role(SemanticRole.Splitter)
            .Visible(() => _isPaneOpen.Value);
        AddChild(_paneResizeGrip);
    }

    private void ResizePane(float length) => OpenPaneLength = Math.Clamp(length, _minOpenPaneLength, _maxOpenPaneLength);

    private void OnResizeDrag(DragEventArgs e)
    {
        if (e.Phase == DragPhase.Started)
            _dragStartLength = _openPaneLength;
        else if (e.Phase is DragPhase.Moved or DragPhase.Ended)
            ResizePane(_dragStartLength + (IsRightToLeft ? -e.Total.X : e.Total.X));
    }

    /// <summary>The pane display mode configured for this navigation view.</summary>
    public NavigationPaneMode PaneMode { get; }

    /// <summary>The minimum width for compact mode when <see cref="PaneMode"/> is <see cref="NavigationPaneMode.Auto"/>.</summary>
    public float CompactThreshold => _compactThreshold;

    /// <summary>The minimum width for expanded mode when <see cref="PaneMode"/> is <see cref="NavigationPaneMode.Auto"/>.</summary>
    public float ExpandedThreshold => _expandedThreshold;

    private bool IsOverlayMode =>
        PaneMode == NavigationPaneMode.LeftCompact ||
        (PaneMode == NavigationPaneMode.Auto && _tierSignal.Value != TierExpanded);

    private bool IsOverlayOpen => IsOverlayMode && _isPaneOpen.Value;

    private bool IsFlatFrame =>
        PaneMode == NavigationPaneMode.Top ||
        (PaneMode == NavigationPaneMode.Auto && _tierSignal.Value == TierMinimal);

    private bool IsPaneVisualExpanded => _paneWidth.Value > NavigationViewStyles.CompactPaneWidth + 0.5f;

    private float PaneOpenFraction => Math.Clamp(
        (_paneWidth.Value - NavigationViewStyles.CompactPaneWidth) /
        (OpenPaneLength - NavigationViewStyles.CompactPaneWidth), 0f, 1f);

    private float PaneLabelOpacity =>
        Math.Clamp((_paneWidth.Value - (NavigationViewStyles.CompactPaneWidth + 8f)) / 72f, 0f, 1f);

    private float PaneHeaderOpacity => Math.Clamp((PaneOpenFraction - 0.35f) / 0.45f, 0f, 1f);

    private float PaneSeparatorOpacity => Math.Clamp(1f - (PaneOpenFraction / 0.35f), 0f, 1f);

    private void OnPaneOpenChanged(bool open)
    {
        if (PaneMode == NavigationPaneMode.Top)
            return;
        float target = TargetPaneWidth(open, _tierSignal.Peek());
        if (MathF.Abs(_paneWidth.Target - target) < 0.01f && !_paneWidth.IsRunning)
            return;
        if (WindowHost is { IsShowing: true } host && !host.Clock.ReducesMotion)
            _ = _paneWidth.AnimateTo(target, host.Theme.Get(open ? FluentMotion.ControlNormal : FluentMotion.ControlFast));
        else
            _paneWidth.SnapTo(target);
        InvalidateLayout();
    }

    private float TargetPaneWidth(bool open, byte tier)
    {
        if (open)
            return _openPaneLength;
        return tier == TierMinimal ? 0f : NavigationViewStyles.CompactPaneWidth;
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

            if (children.Count > 1)
            {
                LayoutChild content = children[1];
                float remainingH = MathF.Max(0, height - topSize.Height);
                content.Measure(Constraints.Tight(new Size(width, remainingH)));
                content.Place(0, topSize.Height);
            }

            return constraints.Constrain(new Size(width, height));
        }

        byte tier = _tierSignal.Peek();
        if (PaneMode == NavigationPaneMode.Auto)
        {
            byte nextTier = width >= _expandedThreshold ? TierExpanded
                : width >= _compactThreshold ? TierCompact
                : TierMinimal;
            if (nextTier != _autoTier)
            {
                _autoTier = nextTier;
                tier = nextTier;
                _tierSignal.Value = nextTier;
                bool autoOpen = nextTier == TierExpanded;
                _isPaneOpen.Value = autoOpen;
                _paneWidth.SnapTo(TargetPaneWidth(autoOpen, nextTier));
            }
        }

        bool open = _isPaneOpen.Peek();
        bool overlay = PaneMode == NavigationPaneMode.LeftCompact || (PaneMode == NavigationPaneMode.Auto && tier != TierExpanded);
        float animatedW = Math.Clamp(_paneWidth.Value, 0f, _openPaneLength);
        float inlineW = tier == TierMinimal ? 0f : (overlay ? NavigationViewStyles.CompactPaneWidth : animatedW);
        float overlayW = MathF.Min(animatedW, width);
        float paneW = overlay ? overlayW : inlineW;
        bool hasHeader = tier == TierMinimal && (_showBackButton || _isPaneToggleButtonVisible);

        float headerH = 0f;
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i].Node == _minimalHeader)
            {
                Size mh = hasHeader
                    ? children[i].Measure(new Constraints(width, width, 0, height))
                    : children[i].Measure(Constraints.Tight(default));
                children[i].Place(0, 0);
                if (hasHeader)
                    headerH = mh.Height;
            }
        }

        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            Node node = child.Node;
            if (node == _minimalHeader)
                continue;

            if (node == _contentFrame)
            {
                float cw = MathF.Max(0, width - inlineW);
                float ch = MathF.Max(0, height - headerH);
                child.Measure(Constraints.Tight(new Size(cw, ch)));
                child.Place(inlineW, headerH);
            }
            else if (node == _scrim)
            {
                child.Measure(Constraints.Tight(overlay && open ? new Size(width, height) : default));
                child.Place(0, 0);
            }
            else if (node == _pane)
            {
                bool show = tier != TierMinimal || open || paneW > 0.5f;
                child.Measure(Constraints.Tight(show ? new Size(paneW, height) : default));
                child.Place(0, 0);
            }
            else if (node == _paneResizeGrip)
            {
                child.Measure(Constraints.Tight(open ? new Size(ResizeGrip, height) : default));
                child.Place(paneW - ResizeGripInside, 0);
            }
        }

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

    private Node BuildLeftPane(
        bool showBackButton,
        Action? onBack,
        Func<bool>? isBackEnabled,
        Node? paneHeader,
        Node? autoSuggestBox,
        out StackLayout toggle)
    {
        var headerWrap = new WrapLayout();
        headerWrap.Spacing = 4;
        headerWrap.LineSpacing = 4;
        headerWrap.ItemAlignment = Align.Center;
        headerWrap.Padding(4, 4);
        bool hasOwnHeader = showBackButton || paneHeader is not null;
        headerWrap.Visible(() => hasOwnHeader || IsPaneToggleButtonVisible);
        headerWrap.MinHeight(44); // A button's height and the padding, whether or not the row has one, so that closing the pane moves no item.

        if (showBackButton)
            headerWrap.Add(CreateBackButton(onBack, isBackEnabled));
        toggle = CreateHamburgerButton();
        headerWrap.Add(toggle);

        if (paneHeader is not null)
        {
            headerWrap.Add(UI.Row(paneHeader)
                .AlignItems(Align.Center)
                .MinHeight(36) // A button's height: centred in the row when no button holds it open.
                .Padding(start: 8)
                .AlignSelf(Align.Center)
                .Opacity(() => PaneLabelOpacity)
                .Visible(() => IsPaneVisualExpanded));
        }

        var pane = new ColumnLayout();
        pane.AlignItems(Align.Stretch);
        pane.Add(headerWrap);

        if (autoSuggestBox is not null)
        {
            pane.Add(UI.Stack(autoSuggestBox)
                .AlignItems(Align.Stretch)
                .Padding(12, 4, 12, 8)
                .Clip()
                .Opacity(() => PaneLabelOpacity)
                .Visible(() => IsPaneVisualExpanded));
        }

        var mainColumn = new ColumnLayout();
        bool mainTree = IsHierarchical(_items);
        mainColumn.AlignItems(Align.Stretch).Padding(4, 0, 4, 8).Role(mainTree ? SemanticRole.Tree : SemanticRole.ListBox);
        AddLeftEntries(mainColumn, _items, depth: 0, mainTree, CountItems(_items));

        ScrollViewNode scroll = UI.ScrollView(mainColumn);
        scroll.ScrollBars(() => _isPaneOpen.Value && _paneWidth.Value >= OpenPaneLength - 1f);
        scroll.Focusable(false);
        pane.Add(scroll.Grow());

        if (_footerItems.Length > 0 || _showSettings)
        {
            pane.Add(FluentUI.Separator());
            var footerColumn = new ColumnLayout();
            bool footerTree = IsHierarchical(_footerItems);
            int footerCount = CountItems(_footerItems) + (_showSettings ? 1 : 0);
            footerColumn.AlignItems(Align.Stretch).Padding(4, 4, 4, 4).Role(footerTree ? SemanticRole.Tree : SemanticRole.ListBox);
            AddLeftEntries(footerColumn, _footerItems, depth: 0, footerTree, footerCount);
            if (_showSettings)
                footerColumn.Add(CreateSettingsLeftItem(footerTree, footerCount));
            pane.Add(footerColumn);
        }

        return pane;
    }

    private void RegisterEntries(NavigationEntry[] entries, NavItemRecord? parent, string? initialSelected, int group)
    {
        for (int i = 0; i < entries.Length; i++)
        {
            NavigationEntry entry = entries[i] ?? throw new ArgumentNullException(nameof(entries), "A navigation entry cannot be null.");
            if (entry is NavigationViewItem item)
            {
                bool hasChildren = item.Children is { Length: > 0 };
                bool initiallyExpanded = hasChildren && ContainsKey(item, initialSelected);
                Signal<bool>? expanded = hasChildren ? new Signal<bool>(initiallyExpanded) : null;

                var record = new NavItemRecord(item, parent, expanded, group);
                _navItems.Add(record);
                _keyMap[item.Key] = record;

                if (hasChildren)
                    RegisterEntries(item.Children!, record, initialSelected, group);
            }
        }
    }

    // The left pane's items are a list box of options, or a tree of items when some of them have children (the ARIA
    // Authoring Practices' navigation tree view): one item of the list is the current page, selected, and choosing an
    // item selects it, as in a list box; an item with children also expands, which an option cannot. The pane around
    // them is the navigation landmark. WinUI exposes its items as UI Automation list items with SelectionItem, and
    // ExpandCollapse on those with children.
    private static bool IsHierarchical(NavigationEntry[] entries)
    {
        foreach (NavigationEntry entry in entries)
        {
            if (entry is NavigationViewItem { Children.Length: > 0 })
                return true;
        }

        return false;
    }

    private static int CountItems(NavigationEntry[] entries)
    {
        int count = 0;
        foreach (NavigationEntry entry in entries)
        {
            if (entry is NavigationViewItem)
                count++;
        }

        return count;
    }

    /// <summary>The semantics of an item of the pane: an option, or a tree item at its level; its place among its siblings.</summary>
    private static void DescribeLeftItem(Node row, bool tree, int depth, int position, int size)
    {
        row.Role(tree ? SemanticRole.TreeItem : SemanticRole.ListBoxOption);
        row.Semantics(s =>
        {
            s.PositionInSet(position, size);
            if (tree)
                s.Level(depth + 1);
        });
    }

    /// <summary>
    /// Makes an item one of its section's roving <c>Tab</c> stop: <c>Tab</c> reaches the section at its selected item (or its
    /// first item when the selected one is elsewhere) and leaves it from any item; the arrow keys move through both.
    /// </summary>
    private void Rove(Node row, NavItemRecord record) => _focus.Add(row, () => IsVisualItem(record), section: record.Group);

    private bool IsVisualItem(NavItemRecord record) => string.Equals(ResolveVisualKey(_selectedKey()), record.Item.Key, StringComparison.Ordinal);

    private void AddLeftEntries(ColumnLayout target, NavigationEntry[] entries, int depth, bool tree, int size)
    {
        int position = 0;
        for (int i = 0; i < entries.Length; i++)
        {
            NavigationEntry entry = entries[i];
            switch (entry)
            {
                case NavigationViewItemHeader header:
                    if (depth == 0 && i == 0)
                    {
                        target.Add(UI.Stack(
                                UI.Text(header.Title)
                                    .TextStyle(FluentTextStyles.BodyStrong)
                                    .Foreground(NavigationViewStyles.HeaderForeground)
                                    .MaxLines(1)
                                    .Padding(12, 12, 12, 4)
                                    .Heading(2)
                                    .Opacity(() => PaneHeaderOpacity))
                            .AlignItems(Align.Stretch)
                            .Height(() => 36f * PaneOpenFraction)
                            .Clip()
                            .Visible(() => PaneOpenFraction > 0.001f));
                    }
                    else
                    {
                        target.Add(UI.Stack(
                                UI.Text(header.Title)
                                    .TextStyle(FluentTextStyles.BodyStrong)
                                    .Foreground(NavigationViewStyles.HeaderForeground)
                                    .MaxLines(1)
                                    .Padding(12, 12, 12, 4)
                                    .Heading(2)
                                    .Opacity(() => PaneHeaderOpacity)
                                    .Visible(() => PaneOpenFraction > 0.35f),
                                FluentUI.Separator()
                                    .Padding(8, 0)
                                    .AlignSelf(Align.Stretch, Align.Center)
                                    .Opacity(() => PaneSeparatorOpacity)
                                    .Visible(() => PaneOpenFraction < 0.35f))
                            .AlignItems(Align.Stretch)
                            .Height(() => 17f + (19f * PaneOpenFraction))
                            .Clip());
                    }
                    break;
                case NavigationViewItemSeparator:
                    target.Add(FluentUI.Separator().Padding(8, 4));
                    break;
                case NavigationViewItem item:
                    target.Add(BuildLeftItem(item, depth, tree, ++position, size));
                    break;
            }
        }
    }

    private Node BuildLeftItem(NavigationViewItem item, int depth, bool tree, int position, int size)
    {
        NavItemRecord record = _keyMap[item.Key];
        Signal<bool>? expanded = record.Expanded;
        bool hasChildren = expanded is not null;

        var row = new RowLayout();
        if (item.Icon is { } icon)
            row.Add(UI.Icon(icon).Width(16).Height(16));
        else if (depth == 0)
            row.Add(UI.Spacer().Width(16).Height(16));

        TextNode label = UI.Text(item.Label)
            .MaxLines(1)
            .Opacity(() => PaneLabelOpacity)
            .Visible(() => IsPaneVisualExpanded);
        if (item.Badge is null && expanded is null)
            label.MaxWidth(() => MathF.Max(40f, OpenPaneLength - 60f - (28f * depth)));
        else
            label.Grow();
        row.Add(label);

        if (item.Badge is { } badge)
        {
            var badgeSlot = new SlotHost();
            badgeSlot.Take(badge);
            row.Add(badgeSlot.AlignSelf(Align.Center).Opacity(() => PaneLabelOpacity).Visible(() => IsPaneVisualExpanded));
        }

        if (expanded is not null)
        {
            row.Add(UI.Icon(() => expanded.Value ? Glyphs.ChevronDown : Glyphs.ChevronEnd)
                .Width(12)
                .Height(12)
                .Opacity(() => PaneLabelOpacity)
                .Visible(() => IsPaneVisualExpanded));
        }

        float startPadding = depth == 0 ? 12 : 12 + (28 * depth);
        row.Gap(12)
            .AlignItems(Align.Baseline) // The icon and chevron centred on the label's letters; the badge centred in the item.
            .Padding(start: startPadding, top: 0, end: 12, bottom: 0)
            .Height(NavigationViewStyles.ItemHeight);

        record.Row = row;

        bool IsHighlighted() => string.Equals(ResolveVisualKey(_selectedKey()), item.Key, StringComparison.Ordinal);

        row.Style(() => IsHighlighted() ? NavigationViewStyles.SelectedItem : NavigationViewStyles.Item)
            .Selectable(IsHighlighted, () => ActivateLeftItem(record), enterSelects: true)
            .AccessibleName(item.Label)
            .ToolTip(item.Label);
        DescribeLeftItem(row, tree, depth, position, size);
        Rove(row, record);

        if (hasChildren)
        {
            row.Clickable(() => ActivateLeftItem(record));
            row.Semantics(s => s.Expanded(expanded!.Value).Actions(expanded.Value ? SemanticActions.Collapse : SemanticActions.Expand));
        }

        if (item.IsEnabled is { } isEnabled)
            row.Enabled(isEnabled);

        StackLayout itemWrapper = UI.Stack(row).Padding(0, 2, 0, 2).AlignItems(Align.Stretch);
        if (!hasChildren)
            return itemWrapper;

        var group = new ColumnLayout();
        group.AlignItems(Align.Stretch);
        group.Add(itemWrapper);
        group.Add(UI.Show(
            () => IsPaneVisualExpanded && expanded!.Value,
            () =>
            {
                var childColumn = new ColumnLayout();
                childColumn.AlignItems(Align.Stretch)
                    .Opacity(() => PaneLabelOpacity)
                    .Enter(static s => s.Opacity(0), FluentMotion.ControlFast)
                    .Exit(static s => s.Opacity(0), FluentMotion.ControlFaster);
                AddLeftEntries(childColumn, item.Children!, depth + 1, tree, CountItems(item.Children!));
                return childColumn;
            }));
        return group;
    }

    private Node CreateSettingsLeftItem(bool tree, int size)
    {
        NavItemRecord record = _keyMap[_settingsKey];
        TextNode label = UI.Text(() => ControlStrings.Current.Settings)
            .MaxLines(1)
            .MaxWidth(() => MathF.Max(40f, OpenPaneLength - 60f))
            .Opacity(() => PaneLabelOpacity)
            .Visible(() => IsPaneVisualExpanded);
        RowLayout row = UI.Row(UI.Icon(Glyphs.Settings).Width(16).Height(16), label)
            .Gap(12)
            .AlignItems(Align.Baseline) // The icon centred on the label's letters.
            .Padding(start: 12, top: 0, end: 12, bottom: 0)
            .Height(NavigationViewStyles.ItemHeight);

        record.Row = row;

        bool IsSelected() => string.Equals(_selectedKey(), _settingsKey, StringComparison.Ordinal);

        row.Style(() => IsSelected() ? NavigationViewStyles.SelectedItem : NavigationViewStyles.Item)
            .Selectable(IsSelected, () => ActivateLeftItem(record), enterSelects: true)
            .Semantics(static s => s.Name(ControlStrings.Current.Settings))
            .ToolTip(static () => UI.Text(static () => ControlStrings.Current.Settings));
        DescribeLeftItem(row, tree, depth: 0, position: size, size);
        Rove(row, record);

        return UI.Stack(row).Padding(0, 2, 0, 2).AlignItems(Align.Stretch);
    }

    private void ActivateLeftItem(NavItemRecord record)
    {
        if (record.Expanded is { } expanded)
        {
            if (!_isPaneOpen.Value && IsOverlayMode)
                IsPaneOpen = true;
            expanded.Value = !expanded.Value;
            _select(record.Item.Key);
            return;
        }

        _select(record.Item.Key);
        if (IsOverlayOpen)
            IsPaneOpen = false;
    }

    private Node BuildTopBar(
        bool showBackButton,
        Action? onBack,
        Func<bool>? isBackEnabled,
        Node? paneHeader,
        Node? autoSuggestBox,
        out SelectionIndicatorNode indicator)
    {
        var bar = new RowLayout();
        bar.Gap(4).Padding(4, 0).AlignItems(Align.Center).MinHeight(NavigationViewStyles.TopBarHeight);

        if (showBackButton)
            bar.Add(CreateBackButton(onBack, isBackEnabled));

        if (paneHeader is not null)
            bar.Add(UI.Stack(paneHeader).Padding(4, 0).AlignSelf(Align.Center));

        var itemsRow = new RowLayout();
        itemsRow.Gap(4).AlignItems(Align.Center).Role(SemanticRole.TabList);
        AddTopEntries(itemsRow, _items, CountItems(_items));

        ScrollViewNode scroll = UI.ScrollView(itemsRow, ScrollAxes.Horizontal);
        scroll.ShowsScrollBars = false;
        scroll.Focusable(false);
        bar.Add(scroll.Grow());

        if (autoSuggestBox is not null)
            bar.Add(UI.Stack(autoSuggestBox).MinWidth(180).MaxWidth(260).Padding(start: 8, end: 4).AlignSelf(Align.Center));

        if (_footerItems.Length > 0 || _showSettings)
        {
            var footerRow = new RowLayout();
            int footerCount = CountItems(_footerItems) + (_showSettings ? 1 : 0);
            footerRow.Gap(4).AlignItems(Align.Center).Role(SemanticRole.TabList);
            AddTopEntries(footerRow, _footerItems, footerCount);
            if (_showSettings)
                footerRow.Add(CreateSettingsTopItem(footerCount));
            bar.Add(footerRow);
        }

        indicator = UI.SelectionIndicator(bar, VisualItem, Orientation.Horizontal);
        return indicator.Role(SemanticRole.Navigation).Semantics(s => s.Name(PaneAccessibleName));
    }

    // At the top the items are tabs, as WinUI's are (UI Automation's TabItem in a top pane): a row of them, one of which
    // is selected and shows its page; one with children opens a menu of them.
    private void AddTopEntries(RowLayout target, NavigationEntry[] entries, int size)
    {
        int position = 0;
        for (int i = 0; i < entries.Length; i++)
        {
            NavigationEntry entry = entries[i];
            switch (entry)
            {
                case NavigationViewItemHeader header:
                    target.Add(UI.Text(header.Title)
                        .TextStyle(FluentTextStyles.Caption)
                        .Foreground(NavigationViewStyles.HeaderForeground)
                        .Padding(8, 0)
                        .AlignSelf(Align.Center));
                    break;
                case NavigationViewItemSeparator:
                    target.Add(UI.Stack(FluentUI.Separator(Orientation.Vertical).Height(20)).Padding(4, 0).AlignSelf(Align.Center));
                    break;
                case NavigationViewItem item:
                    target.Add(BuildTopItem(item, ++position, size));
                    break;
            }
        }
    }

    private Node BuildTopItem(NavigationViewItem item, int position, int size)
    {
        bool hasChildren = item.Children is { Length: > 0 };
        var row = new RowLayout();
        if (item.Icon is { } icon)
            row.Add(UI.Icon(icon).Width(16).Height(16));
        row.Add(UI.Text(item.Label).MaxLines(1));
        if (item.Badge is { } badge)
            row.Add(UI.Stack(badge).AlignSelf(Align.Center));
        if (hasChildren)
            row.Add(UI.Icon(Glyphs.ChevronDown).Width(12).Height(12));

        row.Gap(8)
            .AlignItems(Align.Baseline) // The icon and chevron centred on the label's letters; the badge centred in the item.
            .Padding(12, 0, 12, 0)
            .Height(NavigationViewStyles.ItemHeight);

        NavItemRecord record = _keyMap[item.Key];
        record.Row = row;

        bool IsHighlighted() => string.Equals(ResolveVisualKey(_selectedKey()), item.Key, StringComparison.Ordinal);

        row.Style(() => IsHighlighted() ? NavigationViewStyles.SelectedItem : NavigationViewStyles.Item)
            .Selectable(IsHighlighted, () => _select(item.Key), enterSelects: true)
            .Role(SemanticRole.Tab)
            .AccessibleName(item.Label)
            .Semantics(s => s.PositionInSet(position, size));
        Rove(row, record);

        if (hasChildren)
        {
            row.Clickable(() => _select(item.Key));
            row.MenuFlyout(ToMenuEntries(item.Children!));
        }

        if (item.IsEnabled is { } isEnabled)
            row.Enabled(isEnabled);

        return row;
    }

    private Node CreateSettingsTopItem(int size)
    {
        NavItemRecord record = _keyMap[_settingsKey];
        RowLayout row = UI.Row(UI.Icon(Glyphs.Settings).Width(16).Height(16))
            .AlignItems(Align.Center)
            .Padding(10, 0, 10, 0)
            .Height(NavigationViewStyles.ItemHeight);

        record.Row = row;

        bool IsSelected() => string.Equals(_selectedKey(), _settingsKey, StringComparison.Ordinal);

        row.Style(() => IsSelected() ? NavigationViewStyles.SelectedItem : NavigationViewStyles.Item)
            .Selectable(IsSelected, () => _select(_settingsKey), enterSelects: true)
            .Role(SemanticRole.Tab)
            .Semantics(s => s.Name(ControlStrings.Current.Settings).PositionInSet(size, size))
            .ToolTip(static () => UI.Text(static () => ControlStrings.Current.Settings));
        Rove(row, record);

        return row;
    }

    private MenuEntry[] ToMenuEntries(NavigationViewItem[] items)
    {
        var entries = new MenuEntry[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            NavigationViewItem child = items[i];
            if (child.Children is { Length: > 0 } sub)
                entries[i] = UI.MenuFlyoutSubItem(child.Label, child.Icon, child.IsEnabled, ToMenuEntries(sub));
            else
                entries[i] = UI.MenuFlyoutItem(child.Label, () => _select(child.Key), child.Icon, isEnabled: child.IsEnabled);
        }

        return entries;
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

    private string? ResolveVisualKey(string? selectedKey)
    {
        if (selectedKey is null)
            return null;
        if (!_keyMap.TryGetValue(selectedKey, out NavItemRecord? record))
            return selectedKey;

        if (PaneMode == NavigationPaneMode.Top)
        {
            while (record.Parent is not null)
                record = record.Parent;
            return record.Item.Key;
        }

        if (!_isPaneOpen.Value)
        {
            while (record.Parent is not null)
                record = record.Parent;
            return record.Item.Key;
        }

        NavItemRecord visible = record;
        for (NavItemRecord? p = record.Parent; p is not null; p = p.Parent)
        {
            if (p.Expanded is { } exp && !exp.Value)
                visible = p;
        }

        return visible.Item.Key;
    }

    private static bool ContainsKey(NavigationViewItem item, string? key)
    {
        if (key is null || item.Children is not { Length: > 0 } children)
            return false;
        for (int i = 0; i < children.Length; i++)
        {
            NavigationViewItem child = children[i];
            if (string.Equals(child.Key, key, StringComparison.Ordinal) || ContainsKey(child, key))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The row the selection indicator is on: the selected item's or, while it is not in the pane (its parent is closed,
    /// or it is about to be built as the pane opens), its nearest ancestor's.
    /// </summary>
    private Node? VisualItem()
    {
        if (ResolveVisualKey(_selectedKey()) is not { } key)
            return null;
        NavItemRecord? record = _keyMap.GetValueOrDefault(key);
        while (record is { Row: not { IsMounted: true, IsEffectivelyVisible: true }, Parent: { } parent })
            record = parent;
        return record?.Row;
    }

    private void OnRootKey(KeyEventArgs e)
    {
        if (e.Key.Named == NamedKey.Escape && IsOverlayOpen)
        {
            IsPaneOpen = false;
            if (_isPaneToggleButtonVisible)
                (_tierSignal.Peek() == TierMinimal ? _minimalToggleButton : _paneToggleButton)?.Focus();
            e.Handled = true;
        }
    }

    // Right opens an item with children, or goes on to the first of them; left closes it, or goes back to its parent. The
    // other keys are the focus group's.
    private void OnPaneKey(KeyEventArgs e)
    {
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;
        bool rtl = ResolvedDirection == LayoutDirection.RightToLeft;
        bool toEnd = e.Key.Named == (rtl ? NamedKey.ArrowLeft : NamedKey.ArrowRight);
        bool toStart = e.Key.Named == (rtl ? NamedKey.ArrowRight : NamedKey.ArrowLeft);
        if ((!toEnd && !toStart) || e.Target is not Node target || _navItems.Find(item => item.Row == target) is not { } current)
            return;

        if (toEnd && current.Expanded is { } expanded && IsPaneVisualExpanded)
        {
            if (!expanded.Value)
                expanded.Value = true;
            else
                _focus.MoveFocus();
            e.Handled = true;
        }
        else if (toStart && current.Expanded is { Value: true } open && IsPaneVisualExpanded)
        {
            open.Value = false;
            e.Handled = true;
        }
        else if (toStart && current.Parent is { Row: { IsMounted: true, IsEffectivelyEnabled: true } parentRow })
        {
            parentRow.Focus();
            e.Handled = true;
        }
    }

    private sealed class NavItemRecord(NavigationViewItem item, NavItemRecord? parent, Signal<bool>? expanded, int group)
    {
        /// <summary>The items it is a Tab stop among: 0 for the menu items, 1 for the footer items and settings.</summary>
        public int Group { get; } = group;

        public NavigationViewItem Item { get; } = item;
        public RowLayout? Row { get; set; }
        public NavItemRecord? Parent { get; } = parent;
        public Signal<bool>? Expanded { get; } = expanded;
    }

    private sealed class SlotHost : Layout
    {
        public void Take(Node child)
        {
            if (child.Parent is SlotHost previous && previous != this)
                previous.Release(child);
            if (child.Parent != this)
                AddChild(child);
        }

        public void Release(Node child)
        {
            int index = IndexOfChild(child);
            if (index >= 0)
                RemoveChildAt(index);
        }

        /// <inheritdoc/>
        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            if (children.Count == 0)
                return constraints.Constrain(default);
            Size size = children[0].Measure(constraints);
            children[0].Place(0, 0);
            return constraints.Constrain(size);
        }
    }
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Sets whether the navigation view's pane shows its own toggle button. Without it the application opens and closes
    /// the pane with <see cref="NavigationViewNode.TogglePane"/>, from a title bar's pane button for one.
    /// </summary>
    [Modifier]
    public static NavigationViewNode PaneToggleButtonVisible(this NavigationViewNode node, bool visible)
    {
        node.IsPaneToggleButtonVisible = visible;
        return node;
    }

    /// <summary>Sets what assistive technologies call the navigation view's pane, a navigation landmark.</summary>
    [Modifier]
    public static NavigationViewNode PaneAccessibleName(this NavigationViewNode node, string? name)
    {
        node.PaneAccessibleName = name;
        return node;
    }

    /// <summary>Sets the width of the navigation view's open pane, in logical pixels.</summary>
    [Modifier]
    public static NavigationViewNode OpenPaneLength(this NavigationViewNode node, float length)
    {
        node.OpenPaneLength = length;
        return node;
    }

    /// <summary>
    /// Lets the user resize the navigation view's open pane by dragging its end edge, or with the arrow keys on it,
    /// between two widths in logical pixels; see <see cref="NavigationViewNode.MakePaneResizable"/>.
    /// </summary>
    public static NavigationViewNode PaneResizable(this NavigationViewNode node, float minimumLength = 200, float maximumLength = 480)
    {
        node.MakePaneResizable(minimumLength, maximumLength);
        return node;
    }
}
