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
    /// A custom window title bar: WinUI's <c>TitleBar</c>, with drag strip, optional navigation buttons, icon, title,
    /// subtitle, center content, right header, dynamic system button insets, and caption buttons where the system does
    /// not draw them.
    /// </summary>
    /// <param name="title">The title text, if any.</param>
    /// <param name="subtitle">Optional secondary subtitle text; increases bar height to 48 px.</param>
    /// <param name="icon">Optional icon placed in a 16 x 16 slot before the title.</param>
    /// <param name="content">Optional center header content (such as a search box); increases bar height to 48 px.</param>
    /// <param name="rightHeader">Optional trailing content placed before the window caption buttons.</param>
    /// <param name="onBack">Called when the back button is clicked; when omitted, no back button is shown.</param>
    /// <param name="isBackEnabled">Whether the back button is enabled; tracked.</param>
    /// <param name="onPaneToggle">Called when the navigation pane toggle button is clicked; when omitted, no toggle button is shown.</param>
    public static TitleBarNode TitleBar(
        string? title = null,
        string? subtitle = null,
        Node? icon = null,
        Node? content = null,
        Node? rightHeader = null,
        Action? onBack = null,
        Func<bool>? isBackEnabled = null,
        Action? onPaneToggle = null) =>
        new(title, titleProvider: null, subtitle, icon, content, rightHeader, onBack, isBackEnabled, onPaneToggle);

    /// <summary>
    /// A custom window title bar whose title follows a tracked function: WinUI's <c>TitleBar</c>.
    /// </summary>
    /// <param name="title">The tracked title text.</param>
    /// <param name="subtitle">Optional secondary subtitle text; increases bar height to 48 px.</param>
    /// <param name="icon">Optional icon placed in a 16 x 16 slot before the title.</param>
    /// <param name="content">Optional center header content (such as a search box); increases bar height to 48 px.</param>
    /// <param name="rightHeader">Optional trailing content placed before the window caption buttons.</param>
    /// <param name="onBack">Called when the back button is clicked; when omitted, no back button is shown.</param>
    /// <param name="isBackEnabled">Whether the back button is enabled; tracked.</param>
    /// <param name="onPaneToggle">Called when the navigation pane toggle button is clicked; when omitted, no toggle button is shown.</param>
    public static TitleBarNode TitleBar(
        Func<string> title,
        string? subtitle = null,
        Node? icon = null,
        Node? content = null,
        Node? rightHeader = null,
        Action? onBack = null,
        Func<bool>? isBackEnabled = null,
        Action? onPaneToggle = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        return new(title: null, title, subtitle, icon, content, rightHeader, onBack, isBackEnabled, onPaneToggle);
    }
}

/// <summary>
/// A custom window title bar: WinUI's <c>TitleBar</c>. Made by <see cref="FluentUI.TitleBar(string?, string?, Node?, Node?, Node?, Action?, Func{bool}?, Action?)"/>.
/// </summary>
public sealed partial class TitleBarNode : Layout
{
    private readonly Signal<AppWindow?> _windowSignal = new(WindowHost.Current?.AppWindow);
    private readonly RowLayout _root;

    internal TitleBarNode(
        string? title,
        Func<string>? titleProvider,
        string? subtitle,
        Node? icon,
        Node? content,
        Node? rightHeader,
        Action? onBack,
        Func<bool>? isBackEnabled,
        Action? onPaneToggle)
    {
        bool tall = content is not null || !string.IsNullOrEmpty(subtitle);
        float barHeight = tall ? TitleBarStyles.ExtendedHeight : TitleBarStyles.CompactHeight;
        float buttonHeight = tall ? 36 : 28;
        DefaultHeight = barHeight;
        Icon = icon;
        Content = content;
        RightHeader = rightHeader;

        var dragStrip = new RowLayout();
        bool hasNavButtons = onBack is not null || onPaneToggle is not null;

        if (onBack is not null)
        {
            StackLayout back = HeaderButton(Glyphs.Back, onBack, buttonHeight)
                .Semantics(static s => s.Name(ControlStrings.Current.Back))
                .ToolTip(static () => UI.Text(static () => ControlStrings.Current.Back));
            if (isBackEnabled is not null)
                back.Enabled(isBackEnabled);
            BackButton = back;
            dragStrip.Add(back);
        }

        if (onPaneToggle is not null)
        {
            StackLayout toggle = HeaderButton(Glyphs.Navigation, onPaneToggle, buttonHeight)
                .Semantics(static s => s.Name(ControlStrings.Current.NavigationToggle))
                .ToolTip(static () => UI.Text(static () => ControlStrings.Current.NavigationToggle));
            PaneToggleButton = toggle;
            dragStrip.Add(toggle);
        }

        if (icon is not null)
        {
            StackLayout iconSlot = UI.Stack(icon).AlignItems(Align.Center).Width(16).Height(16);
            dragStrip.Add(UI.Stack(iconSlot).Padding(start: hasNavButtons ? 8 : 0, end: 8).AlignSelf(Align.Baseline)); // On the title's letters.
        }

        TextNode? titleNode = titleProvider is not null
            ? UI.Text(titleProvider)
            : !string.IsNullOrEmpty(title) ? UI.Text(title) : null;

        if (titleNode is not null || !string.IsNullOrEmpty(subtitle))
        {
            var titleGroup = new RowLayout();
            titleGroup.Gap(8).AlignItems(Align.Baseline).AlignSelf(Align.Baseline);
            if (titleNode is not null)
            {
                titleNode.TextStyle(FluentTextStyles.Caption).Foreground(TitleBarStyles.Foreground).MaxLines(1);
                if (!string.IsNullOrEmpty(subtitle))
                    titleNode.FontWeight(600);
                titleGroup.Add(titleNode);
            }

            if (!string.IsNullOrEmpty(subtitle))
            {
                TextNode subtitleNode = UI.Text(subtitle)
                    .TextStyle(FluentTextStyles.Caption)
                    .Foreground(TitleBarStyles.SubtitleForeground)
                    .MaxLines(1);
                titleGroup.Add(subtitleNode);
            }

            dragStrip.Add(titleGroup);
        }

        if (content is not null)
        {
            dragStrip.Add(UI.Spacer().MinWidth(16));
            dragStrip.Add(content);
            dragStrip.Add(UI.Spacer().MinWidth(16));
        }
        else if (rightHeader is not null)
        {
            dragStrip.Add(UI.Spacer().MinWidth(16));
        }

        if (rightHeader is not null)
            dragStrip.Add(rightHeader);

        float startInset = hasNavButtons ? 4 : 12;
        dragStrip.AlignItems(Align.Center)
            .MinHeight(barHeight)
            .Padding(() =>
            {
                Insets sys = _windowSignal.Value?.TitleBarInsets ?? default;
                return new Insets(startInset + sys.Start, 0, 4 + sys.End, 0);
            })
            .WindowDrag()
            .Grow();

        ShowNode captionButtons = UI.Show(
            () => _windowSignal.Value is { SystemDrawsWindowButtons: false },
            () => UI.Row(
                CaptionButton(() => Glyphs.WindowMinimize, FrameHit.MinimizeButton, close: false, barHeight),
                CaptionButton(() => _windowSignal.Value is { State: WindowState.Maximized } ? Glyphs.WindowRestore : Glyphs.WindowMaximize, FrameHit.MaximizeButton, close: false, barHeight),
                CaptionButton(() => Glyphs.Close, FrameHit.CloseButton, close: true, barHeight)));

        _root = UI.Row(dragStrip, captionButtons).AlignItems(Align.Stretch);
        this.Background(TitleBarStyles.Background);
        AddChild(_root);
    }

    /// <summary>The back button, if shown.</summary>
    public Node? BackButton { get; }

    /// <summary>The pane toggle button, if shown.</summary>
    public Node? PaneToggleButton { get; }

    /// <summary>The icon placed in the 16 x 16 slot, if any.</summary>
    public Node? Icon { get; }

    /// <summary>The center header content, if any.</summary>
    public Node? Content { get; }

    /// <summary>The trailing header content before caption buttons, if any.</summary>
    public Node? RightHeader { get; }

    /// <summary>The title bar's default height (32, or 48 when <see cref="Content"/> or a subtitle is present).</summary>
    public float DefaultHeight { get; }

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

    private static StackLayout HeaderButton(VectorPath icon, Action onClick, float height) =>
        UI.Stack(UI.Icon(icon).Width(16).Height(16))
            .AlignItems(Align.Center)
            .Width(40)
            .Height(height)
            .Style(TitleBarStyles.HeaderButton)
            .Clickable(onClick);

    /// <summary>
    /// A window caption button: marked with <c>.WindowButton(role)</c> so the platform handles click, double-click,
    /// drag-avoidance and Windows 11 snap layouts natively without double-firing on release, while exposing button
    /// semantics and accessible invocation through <see cref="CaptionButtonSemantics"/>.
    /// </summary>
    private StackLayout CaptionButton(Func<VectorPath> icon, FrameHit role, bool close, float height) =>
        UI.Stack(UI.Icon(icon).Width(16).Height(16))
            .AlignItems(Align.Center)
            .Width(TitleBarStyles.CaptionButtonWidth)
            .Height(height)
            .Style(close ? TitleBarStyles.CloseCaptionButton : TitleBarStyles.CaptionButton)
            .WindowButton(role)
            .Semantics(new CaptionButtonSemantics(this, role));

    private sealed class CaptionButtonSemantics(TitleBarNode owner, FrameHit role) : ISemanticBehaviour
    {
        private readonly byte _kind = role == FrameHit.MinimizeButton ? (byte)0 : role == FrameHit.MaximizeButton ? (byte)1 : (byte)2;

        public void Describe(SemanticsBuilder semantics)
        {
            ControlStrings strings = ControlStrings.Current;
            string name = _kind switch
            {
                0 => strings.Minimize,
                1 => owner._windowSignal.Value is { State: WindowState.Maximized } ? strings.Restore : strings.Maximize,
                _ => strings.Close,
            };
            semantics.Role(SemanticRole.Button).Name(name).Actions(SemanticActions.Click);
        }

        public bool Perform(Node node, in SemanticActionRequest request)
        {
            if (request.Action != SemanticAction.Click || owner._windowSignal.Peek() is not { } window)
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
