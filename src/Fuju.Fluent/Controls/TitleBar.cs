using System.Runtime.CompilerServices;
using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>The looks of custom window title bars, from WinUI's <c>TitleBar_themeresources.xaml</c>.</summary>
public static class TitleBarStyles
{
    private static Style? s_headerButton, s_captionButton, s_closeCaptionButton;

    /// <summary>The compact title bar height without center content or subtitle, in logical pixels.</summary>
    public const float CompactHeight = 32;

    /// <summary>The tall title bar height when center content or a subtitle is shown, in logical pixels.</summary>
    public const float ExtendedHeight = 48;

    /// <summary>The width of each window caption button, in logical pixels.</summary>
    public const float CaptionButtonWidth = 46;

    /// <summary>The height of a compact title bar's window caption button, in logical pixels (tall bars fill <see cref="ExtendedHeight"/>).</summary>
    public const float CaptionButtonHeight = 32;

    /// <summary>The title bar background: transparent so the window's material shows through.</summary>
    public static readonly ColorToken Background = ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent);

    /// <summary>The title text: <c>TextFillColorPrimary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken Foreground = ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.WindowText);

    /// <summary>The subtitle text: <c>TextFillColorSecondary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken SubtitleForeground = ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.WindowText);

    /// <summary>Header and caption button backgrounds: transparent, the subtle fills under the pointer and pressed; Highlight in high contrast.</summary>
    public static readonly StateTokens ButtonBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>Header and caption button foregrounds: primary, secondary pressed, disabled; ButtonText, HighlightText, HighlightText, GrayText in high contrast.</summary>
    public static readonly StateTokens ButtonForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Close caption button hover background (<c>#C42B1C</c>, Highlight in high contrast).</summary>
    // Source: WinUI TitleBar CloseButtonThemeResources.
    public static readonly ColorToken CloseCaptionHoverBackground = ColorToken.Define(
        Color.Rgb(0xC4, 0x2B, 0x1C), Color.Rgb(0xC4, 0x2B, 0x1C), HighContrastRole.Highlight);

    /// <summary>Close caption button pressed background (<c>#B32719</c>, Highlight in high contrast).</summary>
    // Source: WinUI TitleBar CloseButtonThemeResources.
    public static readonly ColorToken CloseCaptionPressedBackground = ColorToken.Define(
        Color.Rgb(0xB3, 0x27, 0x19), Color.Rgb(0xB3, 0x27, 0x19), HighContrastRole.Highlight);

    /// <summary>Close caption button hover and pressed foreground (white, HighlightText in high contrast).</summary>
    // Source: WinUI TitleBar CloseButtonThemeResources.
    public static readonly ColorToken CloseCaptionHoverForeground = ColorToken.Define(
        Color.Rgb(0xFF, 0xFF, 0xFF), Color.Rgb(0xFF, 0xFF, 0xFF), HighContrastRole.HighlightText);

    /// <summary>Back and pane-toggle buttons inside the title bar: subtle fills, radius 4, 83 ms transition, and keyboard focus visual.</summary>
    public static Style HeaderButton => s_headerButton ??= Freeze(new Style()
        .Background(ButtonBackground.Rest)
        .Foreground(ButtonForeground.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(ButtonBackground.Hover).Foreground(ButtonForeground.Hover))
        .Pressed(static s => s.Background(ButtonBackground.Pressed).Foreground(ButtonForeground.Pressed))
        .Disabled(static s => s.Background(ButtonBackground.Disabled).Foreground(ButtonForeground.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>Minimize and maximize/restore caption buttons: subtle fills and 83 ms transition.</summary>
    public static Style CaptionButton => s_captionButton ??= Freeze(new Style()
        .Background(ButtonBackground.Rest)
        .Foreground(ButtonForeground.Rest)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(ButtonBackground.Hover).Foreground(ButtonForeground.Hover))
        .Pressed(static s => s.Background(ButtonBackground.Pressed).Foreground(ButtonForeground.Pressed))
        .Disabled(static s => s.Background(ButtonBackground.Disabled).Foreground(ButtonForeground.Disabled)));

    /// <summary>The close caption button: WinUI red hover (<c>#C42B1C</c>) and pressed (<c>#B32719</c>) fills with white glyph.</summary>
    public static Style CloseCaptionButton => s_closeCaptionButton ??= Freeze(new Style()
        .Background(ButtonBackground.Rest)
        .Foreground(ButtonForeground.Rest)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(CloseCaptionHoverBackground).Foreground(CloseCaptionHoverForeground))
        .Pressed(static s => s.Background(CloseCaptionPressedBackground).Foreground(CloseCaptionHoverForeground))
        .Disabled(static s => s.Background(ButtonBackground.Disabled).Foreground(ButtonForeground.Disabled)));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A custom window title bar: WinUI's <c>TitleBar</c>, with drag strip, optional navigation buttons, left header, icon,
    /// title, subtitle, center content, right header, dynamic system button insets, and caption buttons where the system
    /// does not draw them.
    /// </summary>
    /// <param name="title">The title, if any: a text, a tracked text or any content.</param>
    /// <param name="subtitle">Optional secondary subtitle: a text, a tracked text or any content; increases bar height to 48 px.</param>
    /// <param name="icon">Optional icon placed in a 16 x 16 slot before the title.</param>
    /// <param name="content">Optional center header content (such as a search box); increases bar height to 48 px. <see cref="TitleBarNode.ContentAlignment"/> says where it goes.</param>
    /// <param name="rightHeader">Optional trailing content placed before the window caption buttons.</param>
    /// <param name="onBack">Called when the back button is clicked; when omitted, no back button is shown.</param>
    /// <param name="isBackEnabled">Whether the back button is enabled; tracked.</param>
    /// <param name="onPaneToggle">Called when the navigation pane toggle button is clicked; when omitted, no toggle button is shown.</param>
    /// <param name="leftHeader">Optional leading content between the navigation buttons and the icon (a menu bar, an account's picture); increases bar height to 48 px.</param>
    public static TitleBarNode TitleBar(
        ContentSlot? title = null,
        ContentSlot? subtitle = null,
        Node? icon = null,
        Node? content = null,
        Node? rightHeader = null,
        Action? onBack = null,
        Func<bool>? isBackEnabled = null,
        Action? onPaneToggle = null,
        Node? leftHeader = null) =>
        new(title, subtitle, icon, content, rightHeader, onBack, isBackEnabled, onPaneToggle, leftHeader);

    /// <summary>A custom window title bar whose icon is a path, an image or any content, as other controls' icons are.</summary>
    /// <param name="title">The title, if any: a text, a tracked text or any content.</param>
    /// <param name="subtitle">Optional secondary subtitle: a text, a tracked text or any content; increases bar height to 48 px.</param>
    /// <param name="icon">The icon before the title, 16 x 16.</param>
    /// <param name="content">Optional center header content (such as a search box); increases bar height to 48 px. <see cref="TitleBarNode.ContentAlignment"/> says where it goes.</param>
    /// <param name="rightHeader">Optional trailing content placed before the window caption buttons.</param>
    /// <param name="onBack">Called when the back button is clicked; when omitted, no back button is shown.</param>
    /// <param name="isBackEnabled">Whether the back button is enabled; tracked.</param>
    /// <param name="onPaneToggle">Called when the navigation pane toggle button is clicked; when omitted, no toggle button is shown.</param>
    /// <param name="leftHeader">Optional leading content between the navigation buttons and the icon (a menu bar, an account's picture); increases bar height to 48 px.</param>
    [OverloadResolutionPriority(-1)] // Without an icon, or with a node as one, the call is the first form's.
    public static TitleBarNode TitleBar(
        ContentSlot? title = null,
        ContentSlot? subtitle = null,
        IconSlot? icon = null,
        Node? content = null,
        Node? rightHeader = null,
        Action? onBack = null,
        Func<bool>? isBackEnabled = null,
        Action? onPaneToggle = null,
        Node? leftHeader = null) =>
        new(title, subtitle, icon is null ? null : UI.Icon(icon), content, rightHeader, onBack, isBackEnabled, onPaneToggle, leftHeader);

    /// <summary>
    /// A custom window title bar whose title follows a tracked function: WinUI's <c>TitleBar</c>.
    /// </summary>
    /// <param name="title">The tracked title text.</param>
    /// <param name="subtitle">Optional secondary subtitle: a text, a tracked text or any content; increases bar height to 48 px.</param>
    /// <param name="icon">Optional icon placed in a 16 x 16 slot before the title.</param>
    /// <param name="content">Optional center header content (such as a search box); increases bar height to 48 px. <see cref="TitleBarNode.ContentAlignment"/> says where it goes.</param>
    /// <param name="rightHeader">Optional trailing content placed before the window caption buttons.</param>
    /// <param name="onBack">Called when the back button is clicked; when omitted, no back button is shown.</param>
    /// <param name="isBackEnabled">Whether the back button is enabled; tracked.</param>
    /// <param name="onPaneToggle">Called when the navigation pane toggle button is clicked; when omitted, no toggle button is shown.</param>
    /// <param name="leftHeader">Optional leading content between the navigation buttons and the icon (a menu bar, an account's picture); increases bar height to 48 px.</param>
    public static TitleBarNode TitleBar(
        Func<string> title,
        ContentSlot? subtitle = null,
        Node? icon = null,
        Node? content = null,
        Node? rightHeader = null,
        Action? onBack = null,
        Func<bool>? isBackEnabled = null,
        Action? onPaneToggle = null,
        Node? leftHeader = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        return new(title, subtitle, icon, content, rightHeader, onBack, isBackEnabled, onPaneToggle, leftHeader);
    }

    /// <summary>
    /// The window's minimise, maximise or restore, and close buttons, for a title bar an application lays out itself:
    /// those of <see cref="TitleBar(ContentSlot?, ContentSlot?, Node?, Node?, Node?, Action?, Func{bool}?, Action?, Node?)"/>.
    /// They act on the window they are in, as the system's do (snap layouts on Windows 11's maximise button), and take no
    /// room where the system draws its own (<see cref="AppWindow.SystemDrawsWindowButtons"/>).
    /// </summary>
    /// <remarks>
    /// Each is <see cref="TitleBarStyles.CaptionButtonWidth"/> wide and as tall as the group, at least
    /// <see cref="TitleBarStyles.CaptionButtonHeight"/>: stretch the group to the bar's height. The bar keeps clear of the
    /// system's own buttons with <see cref="AppWindow.TitleBarInsets"/>.
    /// </remarks>
    public static CaptionButtonsNode CaptionButtons() => new();
}

/// <summary>
/// A custom window title bar: WinUI's <c>TitleBar</c>. Made by <see cref="FluentUI.TitleBar(ContentSlot?, ContentSlot?, Node?, Node?, Node?, Action?, Func{bool}?, Action?, Node?)"/>.
/// </summary>
public sealed partial class TitleBarNode : Layout
{
    private readonly Signal<AppWindow?> _windowSignal = new(WindowHost.Current?.AppWindow);
    private readonly RowLayout _root;
    private readonly ContentSlot? _subtitle;
    private bool _isIconVisible = true;
    private bool _isTitleVisible = true;
    private byte _contentAlignment = (byte)Align.Center;

    internal TitleBarNode(
        ContentSlot? title,
        ContentSlot? subtitle,
        Node? icon,
        Node? content,
        Node? rightHeader,
        Action? onBack,
        Func<bool>? isBackEnabled,
        Action? onPaneToggle,
        Node? leftHeader)
    {
        _subtitle = subtitle;
        Icon = icon;
        Content = content;
        RightHeader = rightHeader;
        LeftHeader = leftHeader;

        var dragStrip = new RowLayout();
        bool hasNavButtons = onBack is not null || onPaneToggle is not null;

        if (onBack is not null)
        {
            StackLayout back = HeaderButton(Glyphs.Back, onBack)
                .Semantics(static s => s.Name(ControlStrings.Current.Back))
                .ToolTip(static () => UI.Text(static () => ControlStrings.Current.Back));
            if (isBackEnabled is not null)
                back.Enabled(isBackEnabled);
            BackButton = back;
            dragStrip.Add(back);
        }

        if (onPaneToggle is not null)
        {
            StackLayout toggle = HeaderButton(Glyphs.Navigation, onPaneToggle)
                .Semantics(static s => s.Name(ControlStrings.Current.NavigationToggle))
                .ToolTip(static () => UI.Text(static () => ControlStrings.Current.NavigationToggle));
            PaneToggleButton = toggle;
            dragStrip.Add(toggle);
        }

        if (leftHeader is not null)
            dragStrip.Add(UI.Stack(leftHeader).AlignItems(Align.Center).Padding(start: hasNavButtons ? 4 : 0, end: 14)); // Source: TitleBar_themeresources.xaml, TitleBarLeftHeaderPaddingWidth.

        if (icon is not null)
        {
            StackLayout iconSlot = UI.Stack(icon).AlignItems(Align.Center).Width(16).Height(16);
            dragStrip.Add(UI.Stack(iconSlot)
                .Padding(start: hasNavButtons && leftHeader is null ? 8 : 0, end: 8)
                .AlignSelf(Align.Baseline) // On the title's letters.
                .Visible(() => IsIconVisible));
        }

        if (title is not null || subtitle is not null)
        {
            var titleGroup = new RowLayout();
            titleGroup.Gap(8).AlignItems(Align.Baseline).AlignSelf(Align.Baseline).Visible(() => IsTitleVisible);
            if (title is not null)
                titleGroup.Add(TextPart(title, TitleBarStyles.Foreground).FontWeight(() => HasSubtitle ? 600 : 400));
            if (subtitle is not null)
                titleGroup.Add(TextPart(subtitle, TitleBarStyles.SubtitleForeground));
            dragStrip.Add(titleGroup);
        }

        if (content is not null)
        {
            // The spacers share the free room with the content. Stretched content takes all but a trace of it, up to its
            // greatest width; what it leaves then goes to the spacers, which keeps it in the middle.
            const float trace = 0.0001f; // Ours: too little to see.
            float grow = content.GrowFactor;
            dragStrip.Add(UI.Spacer().MinWidth(16).Grow(() => ContentAlignment switch { Align.Start => 0, Align.Stretch => trace, _ => 1 }));
            dragStrip.Add(content.Grow(() => ContentAlignment == Align.Stretch ? MathF.Max(grow, 1) : grow));
            dragStrip.Add(UI.Spacer().MinWidth(16).Grow(() => ContentAlignment switch { Align.End => 0, Align.Stretch => trace, _ => 1 }));
        }
        else if (rightHeader is not null)
        {
            dragStrip.Add(UI.Spacer().MinWidth(16));
        }

        if (rightHeader is not null)
            dragStrip.Add(rightHeader);

        float startInset = hasNavButtons ? 4 : 12;
        dragStrip.AlignItems(Align.Center)
            .MinHeight(() => DefaultHeight)
            .Padding(() =>
            {
                Insets sys = _windowSignal.Value?.TitleBarInsets ?? default;
                return new Insets(startInset + sys.Start, 0, 4 + sys.End, 0);
            })
            .WindowDrag()
            .Grow();

        CaptionButtons = new CaptionButtonsNode().MinHeight(() => DefaultHeight);
        _root = UI.Row(dragStrip, CaptionButtons).AlignItems(Align.Stretch);
        this.Background(TitleBarStyles.Background);
        AddChild(_root);
    }

    /// <summary>The back button, if shown.</summary>
    public Node? BackButton { get; }

    /// <summary>The pane toggle button, if shown.</summary>
    public Node? PaneToggleButton { get; }

    /// <summary>The window's buttons, which take no room where the system draws its own; for tests and styling.</summary>
    public CaptionButtonsNode CaptionButtons { get; }

    /// <summary>The leading content between the navigation buttons and the icon, if any.</summary>
    public Node? LeftHeader { get; }

    /// <summary>
    /// Whether the icon is shown; tracked. A bar in a narrow window hides it, and the title, to leave the room to
    /// <see cref="Content"/>.
    /// </summary>
    public bool IsIconVisible
    {
        get => Get(ref _isIconVisible);
        set => Set(ref _isIconVisible, value);
    }

    /// <summary>Whether the title and the subtitle are shown; tracked.</summary>
    public bool IsTitleVisible
    {
        get => Get(ref _isTitleVisible);
        set => Set(ref _isTitleVisible, value);
    }

    /// <summary>
    /// Where <see cref="Content"/> goes in the room between the title and the right header; tracked.
    /// <see cref="Align.Center"/> at first; <see cref="Align.Stretch"/> gives it all the room, of which content with a
    /// greatest width takes that much, in the middle.
    /// </summary>
    public Align ContentAlignment
    {
        get => (Align)Get(ref _contentAlignment);
        set
        {
            if (value is not (Align.Start or Align.Center or Align.End or Align.Stretch))
                throw new ArgumentOutOfRangeException(nameof(value));
            Set(ref _contentAlignment, (byte)value);
        }
    }

    /// <summary>The icon placed in the 16 x 16 slot, if any.</summary>
    public Node? Icon { get; }

    /// <summary>The center header content, if any.</summary>
    public Node? Content { get; }

    /// <summary>The trailing header content before caption buttons, if any.</summary>
    public Node? RightHeader { get; }

    /// <summary>
    /// The title bar's default height (32, or 48 when <see cref="Content"/>, <see cref="LeftHeader"/> or a subtitle is
    /// present); tracked. <c>.Height(...)</c> makes the bar taller, its caption buttons with it.
    /// </summary>
    public float DefaultHeight => IsTall ? TitleBarStyles.ExtendedHeight : TitleBarStyles.CompactHeight;

    private bool IsTall => Content is not null || LeftHeader is not null || HasSubtitle;

    private bool HasSubtitle => _subtitle is { } subtitle && !FeedbackSlots.IsBlank(subtitle);

    /// <inheritdoc/>
    protected override void OnMount()
    {
        base.OnMount();
        _windowSignal.Value ??= WindowHost?.AppWindow;
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        LayoutChild root = children[0];
        Size size = root.Measure(constraints);
        root.Place(0, 0);
        return constraints.Constrain(size);
    }

    private StackLayout HeaderButton(VectorPath icon, Action onClick) =>
        UI.Stack(UI.Icon(icon).Width(16).Height(16))
            .AlignItems(Align.Center)
            .Width(40)
            .Height(() => IsTall ? 36 : 28)
            .Style(TitleBarStyles.HeaderButton)
            .Clickable(onClick);

    /// <summary>One of the texts; an empty one takes no room.</summary>
    private static Node TextPart(ContentSlot slot, ColorToken color) =>
        slot.ToNode(static text => text.MaxLines(1)).TextStyle(FluentTextStyles.Caption).Foreground(color)
            .Visible(() => !FeedbackSlots.IsBlank(slot));
}

/// <summary>
/// A window's minimise, maximise or restore, and close buttons. Made by <see cref="FluentUI.CaptionButtons"/>.
/// </summary>
/// <remarks>
/// Accessibility: each is a button with the system's name for it, which follows the window's state (Maximize, Restore), and
/// can be invoked. They are no <c>Tab</c> stops, as the system's are not.
/// </remarks>
public sealed partial class CaptionButtonsNode : Layout
{
    private readonly Signal<AppWindow?> _window = new(WindowHost.Current?.AppWindow);

    internal CaptionButtonsNode()
    {
        MinimizeButton = Button(static _ => Glyphs.WindowMinimize, FrameHit.MinimizeButton);
        MaximizeButton = Button(static window => window is { State: WindowState.Maximized } ? Glyphs.WindowRestore : Glyphs.WindowMaximize, FrameHit.MaximizeButton);
        CloseButton = Button(static _ => Glyphs.Close, FrameHit.CloseButton);
        AddChild(UI.Row(MinimizeButton, MaximizeButton, CloseButton).AlignItems(Align.Stretch));
        this.Visible(() => _window.Value is { SystemDrawsWindowButtons: false });
    }

    /// <summary>The minimise button.</summary>
    public Node MinimizeButton { get; }

    /// <summary>The maximise button, which restores a maximised window. A window that does not maximise hides it.</summary>
    public Node MaximizeButton { get; }

    /// <summary>The close button.</summary>
    public Node CloseButton { get; }

    /// <inheritdoc/>
    protected override void OnMount()
    {
        base.OnMount();
        _window.Value ??= WindowHost?.AppWindow;
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        // The least height it is given is the height of its buttons, whether or not the bar's own is fixed.
        float height = constraints.Constrain(new Size(0, TitleBarStyles.CaptionButtonHeight)).Height;
        LayoutChild row = children[0];
        Size size = row.Measure(new Constraints(0, constraints.MaxWidth, height, height));
        row.Place(0, 0);
        return constraints.Constrain(size);
    }

    /// <summary>
    /// A window caption button: marked with <c>.WindowButton(role)</c> so the platform handles click, double-click,
    /// drag-avoidance and Windows 11 snap layouts natively without double-firing on release, while exposing button
    /// semantics and accessible invocation through <see cref="CaptionButtonSemantics"/>.
    /// </summary>
    private StackLayout Button(Func<AppWindow?, VectorPath> icon, FrameHit role) =>
        UI.Stack(UI.Icon(() => icon(_window.Value)).Width(16).Height(16))
            .AlignItems(Align.Center)
            .Width(TitleBarStyles.CaptionButtonWidth)
            .Style(role == FrameHit.CloseButton ? TitleBarStyles.CloseCaptionButton : TitleBarStyles.CaptionButton)
            .WindowButton(role)
            .Semantics(new CaptionButtonSemantics(this, role));

    private sealed class CaptionButtonSemantics(CaptionButtonsNode owner, FrameHit role) : ISemanticBehaviour
    {
        private readonly byte _kind = role == FrameHit.MinimizeButton ? (byte)0 : role == FrameHit.MaximizeButton ? (byte)1 : (byte)2;

        public void Describe(SemanticsBuilder semantics)
        {
            ControlStrings strings = ControlStrings.Current;
            string name = _kind switch
            {
                0 => strings.Minimize,
                1 => owner._window.Value is { State: WindowState.Maximized } ? strings.Restore : strings.Maximize,
                _ => strings.Close,
            };
            semantics.Role(SemanticRole.Button).Name(name).Actions(SemanticActions.Click);
        }

        public bool Perform(Node node, in SemanticActionRequest request)
        {
            if (request.Action != SemanticAction.Click || owner._window.Peek() is not { } window)
                return false;
            switch (_kind)
            {
                case 0:
                    window.Minimize();
                    break;
                case 1:
                    if (window.State == WindowState.Maximized)
                        window.Restore();
                    else
                        window.Maximize();
                    break;
                default:
                    _ = window.Close();
                    break;
            }

            return true;
        }
    }
}

public static partial class FluentModifiers
{
    /// <summary>Shows or hides the title bar's icon, for a narrow window.</summary>
    [Modifier]
    public static TitleBarNode IconVisible(this TitleBarNode node, bool visible)
    {
        node.IsIconVisible = visible;
        return node;
    }

    /// <summary>Shows or hides the title bar's title and subtitle, for a narrow window.</summary>
    [Modifier]
    public static TitleBarNode TitleVisible(this TitleBarNode node, bool visible)
    {
        node.IsTitleVisible = visible;
        return node;
    }

    /// <summary>Sets where the title bar's content goes between the title and the right header: <see cref="Align.Stretch"/> gives it all the room.</summary>
    [Modifier]
    public static TitleBarNode ContentAlignment(this TitleBarNode node, Align alignment)
    {
        node.ContentAlignment = alignment;
        return node;
    }
}
