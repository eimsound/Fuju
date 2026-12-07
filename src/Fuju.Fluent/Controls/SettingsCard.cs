using System.Numerics;
using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Controls;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// The Fluent 2 looks of <see cref="FluentUI.SettingsCard"/> and <see cref="FluentUI.SettingsExpander(string, Func{Node[]}, string?, VectorPath?, Node?, Func{bool}?, Action{bool}?)"/>,
/// matching WinUI Community Toolkit's <c>SettingsCard</c> and <c>SettingsExpander</c>.
/// </summary>
public static class SettingsCardStyles
{
    private static Style? s_card;
    private static Style? s_clickableCard;
    private static Style? s_expanderHeader;
    private static Style? s_expandedItems;
    private static Style? s_header;
    private static Style? s_description;

    /// <summary>The minimum height of a settings card without a description, in logical pixels.</summary>
    public const float MinHeight = 56;

    /// <summary>The minimum height of a settings card with a description, in logical pixels.</summary>
    public const float MinHeightWithDescription = 68;

    /// <summary>The leading icon's side length, in logical pixels.</summary>
    public const float IconSize = 20;

    /// <summary>The default trailing action chevron glyph's side length, in logical pixels.</summary>
    public const float ActionChevronSize = 12;

    /// <summary>A custom trailing action icon's side length, in logical pixels.</summary>
    public const float ActionIconSize = 16;

    /// <summary>The horizontal gap between a card's leading icon, text block, content and trailing icon, in logical pixels.</summary>
    public const float ContentSpacing = 16;

    /// <summary>The vertical gap between the header and the description, in logical pixels.</summary>
    public const float DescriptionSpacing = 2;

    /// <summary>The expander chevron button's side length, in logical pixels.</summary>
    public const float ChevronBoxSize = 32;

    /// <summary>The expander chevron glyph's side length, in logical pixels.</summary>
    public const float ChevronGlyphSize = 12;

    /// <summary>The padding inside a settings card or expander header: 16 horizontal, 12 vertical.</summary>
    public static Insets CardPadding => new(16, 12);

    /// <summary>The border widths of an expanded items container: 1 px on the start, end and bottom edges, none on top.</summary>
    public static Insets ExpandedBorderWidths => new(1, 0, 1, 1);

    /// <summary>Card background: <c>CardBackgroundFillColorDefault</c> at rest, <c>ControlFillColorSecondary</c> on hover, <c>ControlFillColorTertiary</c> pressed, <c>ControlFillColorDisabled</c> disabled.</summary>
    public static readonly StateTokens CardBackground = new(
        ColorToken.DefineAlias(FluentColors.CardBackgroundFillColorDefault, HighContrastRole.ButtonFace),
        ColorToken.DefineAlias(FluentColors.ControlFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlFillColorDisabled, HighContrastRole.ButtonFace));

    /// <summary>Card border: <c>CardStrokeColorDefault</c> in light and dark; ButtonText, Highlight and GrayText in high contrast.</summary>
    public static readonly StateTokens CardBorder = new(
        ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.GrayText));

    /// <summary>Card header foreground: <c>TextFillColorPrimary</c> across interactive states, <c>TextFillColorDisabled</c> when disabled.</summary>
    public static readonly StateTokens CardForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Card description foreground: <c>TextFillColorSecondary</c> at rest, HighlightText on high-contrast hover/press, disabled when disabled.</summary>
    public static readonly StateTokens DescriptionForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.WindowText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Expanded items container background: <c>CardBackgroundFillColorSecondary</c>, Window in high contrast.</summary>
    public static readonly ColorToken ExpandedBackground = ExpanderStyles.ContentBackground;

    /// <summary>Expanded items container border: <c>CardStrokeColorDefault</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken ExpandedBorder = ExpanderStyles.ContentBorder;

    /// <summary>A non-interactive settings card: default card fill, 1 px card border inside bounds, control corner radius and primary foreground.</summary>
    public static Style Card => s_card ??= Freeze(new Style()
        .Background(CardBackground.Rest)
        .Border(1, CardBorder.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .BackgroundInsideBorder(true)
        .Foreground(CardForeground.Rest)
        .Disabled(static s => s.Background(CardBackground.Disabled).BorderColor(CardBorder.Disabled).Foreground(CardForeground.Disabled)));

    /// <summary>An interactive settings card: hover and pressed fills, 83 ms background transition, control corner radius and keyboard focus visual.</summary>
    public static Style ClickableCard => s_clickableCard ??= BuildInteractiveCard(includeCornerRadius: true);

    /// <summary>The settings expander's header card without corner radii, which follow expanded/collapsed state.</summary>
    public static Style ExpanderHeader => s_expanderHeader ??= BuildInteractiveCard(includeCornerRadius: false);

    /// <summary>The expander header while expanded: rounded at the top only, meeting the expanded items below.</summary>
    public static Style ExpanderHeaderExpanded => ExpanderStyles.HeaderExpanded;

    /// <summary>The expander header while collapsed: rounded at all four corners.</summary>
    public static Style ExpanderHeaderCollapsed => ExpanderStyles.HeaderCollapsed;

    /// <summary>The 32 px chevron button inside a settings expander header.</summary>
    public static Style ExpanderChevron => ExpanderStyles.Chevron;

    /// <summary>The expanded items container: secondary card fill, 1 px border on sides and bottom, bottom corners rounded 4 px.</summary>
    public static Style ExpandedItems => s_expandedItems ??= Freeze(new Style()
        .Background(ExpandedBackground)
        .BorderColor(ExpandedBorder)
        .BorderWidth(ExpandedBorderWidths)
        .BackgroundInsideBorder(true)
        .CornerRadius(new CornerRadii(0, 0, 4, 4)));

    /// <summary>The card header text: 14 px <see cref="FluentTextStyles.Body"/> inheriting the card's primary foreground.</summary>
    public static Style Header => s_header ??= Freeze(new Style()
        .TextStyle(FluentTextStyles.Body));

    /// <summary>The card description text: 12 px <see cref="FluentTextStyles.Caption"/> in secondary text colour.</summary>
    public static Style Description => s_description ??= Freeze(new Style()
        .TextStyle(FluentTextStyles.Caption)
        .Foreground(DescriptionForeground.Rest)
        .Hover(static s => s.Foreground(DescriptionForeground.Hover))
        .Pressed(static s => s.Foreground(DescriptionForeground.Pressed))
        .Disabled(static s => s.Foreground(DescriptionForeground.Disabled)));

    private static Style BuildInteractiveCard(bool includeCornerRadius)
    {
        Style style = new Style()
            .Background(CardBackground.Rest)
            .Border(1, CardBorder.Rest)
            .BackgroundInsideBorder(true)
            .Foreground(CardForeground.Rest)
            .Cursor(CursorShape.Arrow)
            .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
            .Hover(static s => s.Background(CardBackground.Hover).BorderColor(CardBorder.Hover).Foreground(CardForeground.Hover))
            .Pressed(static s => s.Background(CardBackground.Pressed).BorderColor(CardBorder.Pressed).Foreground(CardForeground.Pressed))
            .Disabled(static s => s.Background(CardBackground.Disabled).BorderColor(CardBorder.Disabled).Foreground(CardForeground.Disabled))
            .FocusVisible(static s => s.FocusVisual());
        if (includeCornerRadius)
            style.CornerRadius(FluentMetrics.ControlCornerRadius);
        return Freeze(style);
    }

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>
/// Shared header layout helper for <see cref="SettingsCardNode"/> and <see cref="SettingsExpanderNode"/>.
/// </summary>
internal static class SettingsCardHeaderHelper
{
    public static void PopulateRow(
        RowLayout row,
        string header,
        string? description,
        VectorPath? icon,
        Node? content,
        Node? trailing,
        Node? interactionSource)
    {
        bool hasDescription = !string.IsNullOrEmpty(description);
        row.Gap(SettingsCardStyles.ContentSpacing)
            .AlignItems(Align.Center)
            .Padding(SettingsCardStyles.CardPadding)
            .MinHeight(hasDescription ? SettingsCardStyles.MinHeightWithDescription : SettingsCardStyles.MinHeight);

        if (icon is not null)
            row.Add(UI.Icon(icon).Width(SettingsCardStyles.IconSize).Height(SettingsCardStyles.IconSize));

        TextNode headerNode = UI.Text(header).Style(SettingsCardStyles.Header).Wrap();
        ColumnLayout textColumn = UI.Column(headerNode)
            .Gap(SettingsCardStyles.DescriptionSpacing)
            .AlignItems(Align.Stretch)
            .Grow();
        if (hasDescription)
        {
            TextNode descriptionNode = UI.Text(description!).Style(SettingsCardStyles.Description).Wrap();
            if (interactionSource is not null)
                descriptionNode.InteractionStateFrom(interactionSource);
            textColumn.Add(descriptionNode);
        }

        row.Add(textColumn);
        if (content is not null)
            row.Add(content);
        if (trailing is not null)
            row.Add(trailing);
    }
}

/// <summary>
/// A Fluent 2 settings row card with an optional leading icon, header, wrapping description, trailing control slot
/// and optional click action with an action icon: WinUI Community Toolkit's <c>SettingsCard</c>.
/// Made by <see cref="FluentUI.SettingsCard"/>.
/// </summary>
/// <remarks>
/// Accessibility: when clickable, role button named by <see cref="Header"/> with <see cref="Description"/> as its
/// description; when non-interactive, role group named by <see cref="Header"/> so nested controls in
/// <see cref="Content"/> remain individually reachable.
/// </remarks>
public sealed partial class SettingsCardNode : Layout
{
    internal SettingsCardNode(string header, string? description, VectorPath? icon, Node? content, Action? onClick, VectorPath? actionIcon)
    {
        Header = header;
        Description = description;
        Content = content;
        IsClickable = onClick is not null;

        IconNode? trailing = null;
        if (onClick is not null)
        {
            float actionSize = actionIcon is null ? SettingsCardStyles.ActionChevronSize : SettingsCardStyles.ActionIconSize;
            trailing = UI.Icon(actionIcon ?? Glyphs.ChevronEnd).Width(actionSize).Height(actionSize);
            trailing.InteractionStateFrom(this);
        }

        var row = new RowLayout();
        SettingsCardHeaderHelper.PopulateRow(row, header, description, icon, content, trailing, onClick is not null ? this : null);
        AddChild(row);

        bool hasDescription = !string.IsNullOrEmpty(description);
        if (onClick is not null)
        {
            this.Style(SettingsCardStyles.ClickableCard)
                .Clickable(onClick)
                .Semantics(s =>
                {
                    s.Name(header);
                    if (hasDescription)
                        s.Description(description);
                });
        }
        else
        {
            this.Style(SettingsCardStyles.Card)
                .Role(SemanticRole.Group)
                .Semantics(s =>
                {
                    s.Name(header);
                    if (hasDescription)
                        s.Description(description);
                });
        }
    }

    /// <summary>The primary header text.</summary>
    public string Header { get; }

    /// <summary>The secondary description text, if any.</summary>
    public string? Description { get; }

    /// <summary>The trailing control or content node, if any.</summary>
    public Node? Content { get; }

    /// <summary>Whether clicking the card invokes an action.</summary>
    public bool IsClickable { get; }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (children.Count == 0)
            return constraints.Constrain(default);
        LayoutChild row = children[0];
        Size size = row.Measure(constraints);
        row.Place(0, 0);
        return constraints.Constrain(size);
    }
}

/// <summary>
/// A Fluent 2 expandable settings card with a <see cref="SettingsCardNode"/>-style header and a collapsible stack of
/// item rows separated by 1 px dividers: WinUI Community Toolkit's <c>SettingsExpander</c>.
/// Made by <see cref="FluentUI.SettingsExpander(string, Func{Node[]}, string?, VectorPath?, Node?, Func{bool}?, Action{bool}?)"/>.
/// </summary>
/// <remarks>
/// Accessibility: the header has role button with the ExpandCollapse pattern (expanded or collapsed; Expand, Collapse),
/// named by <see cref="Header"/> with <see cref="Description"/> as its description; inline controls in
/// <see cref="HeaderContent"/> and expanded item rows remain exposed to assistive technologies. The header stands for
/// the expander (<see cref="Node.SemanticStandIn"/>): it reports the expander's <c>.TestId</c>.
/// </remarks>
public sealed partial class SettingsExpanderNode : Layout
{
    private readonly Func<bool> _read;
    private readonly RowLayout _headerRow;

    internal SettingsExpanderNode(
        string header,
        Func<Node[]> items,
        string? description,
        VectorPath? icon,
        Node? headerContent,
        Func<bool>? isExpanded,
        Action<bool>? setExpanded)
    {
        Header = header;
        Description = description;
        HeaderContent = headerContent;

        Signal<bool>? own = isExpanded is null ? new Signal<bool>(false) : null;
        Func<bool> read = isExpanded ?? (() => own!.Value);
        Action<bool> write = setExpanded is not null
            ? (own is null ? setExpanded : v => { own.Value = v; setExpanded(v); })
            : (own is not null ? v => own.Value = v : static _ => { });
        _read = read;

        _headerRow = new RowLayout();
        StackLayout chevron = UI.Stack()
            .AlignItems(Align.Center)
            .Width(SettingsCardStyles.ChevronBoxSize)
            .Height(SettingsCardStyles.ChevronBoxSize)
            .Style(SettingsCardStyles.ExpanderChevron)
            .AccessibilityHidden();
        chevron.InteractionStateFrom(_headerRow);
        chevron.Add(new ExpanderChevronNode(SettingsCardStyles.ChevronGlyphSize, SettingsCardStyles.ChevronGlyphSize, read, _headerRow));

        SettingsCardHeaderHelper.PopulateRow(_headerRow, header, description, icon, headerContent, chevron, _headerRow);

        bool hasDescription = !string.IsNullOrEmpty(description);
        _headerRow.Style(SettingsCardStyles.ExpanderHeader)
            .Style(() => read() ? SettingsCardStyles.ExpanderHeaderExpanded : SettingsCardStyles.ExpanderHeaderCollapsed)
            .Checkable(read, write, keypad: false);
        _headerRow.ClicksOnEnter();
        SemanticStandIn = _headerRow; // The header reports the expander's test identifier.
        _headerRow.Role(SemanticRole.Button).Semantics(s =>
        {
            s.Name(header);
            if (hasDescription)
                s.Description(description);
            s.NotToggled().Expanded(read()).Actions(read() ? SemanticActions.Collapse : SemanticActions.Expand);
        });

        var body = new SettingsExpanderBody(items, read);
        ColumnLayout column = UI.Column(_headerRow, body).MinWidth(96).AlignItems(Align.Stretch);
        AddChild(column);
    }

    internal SettingsExpanderNode(
        string header,
        Node[] items,
        string? description,
        VectorPath? icon,
        Node? headerContent,
        Func<bool>? isExpanded,
        Action<bool>? setExpanded)
        : this(header, () => items, description, icon, headerContent, isExpanded, setExpanded)
    {
    }

    /// <summary>The primary header text.</summary>
    public string Header { get; }

    /// <summary>The secondary description text, if any.</summary>
    public string? Description { get; }

    /// <summary>The inline trailing header content node, if any.</summary>
    public Node? HeaderContent { get; }

    /// <summary>Whether the expander is currently expanded; tracked.</summary>
    public bool IsExpanded => _read();

    /// <summary>The interactive header row, for internal tests.</summary>
    internal RowLayout HeaderRow => _headerRow;

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (children.Count == 0)
            return constraints.Constrain(default);
        LayoutChild column = children[0];
        Size size = column.Measure(constraints);
        column.Place(0, 0);
        return constraints.Constrain(size);
    }
}

/// <summary>The settings expander's collapsible items container: clips and slides child rows in and out beneath the header.</summary>
internal sealed class SettingsExpanderBody : Layout, IAnimator
{
    private static readonly Motion Expand = Motion.Milliseconds(333, Easing.FastOutSlowIn); // Source: Expander_themeresources.xaml, the expand storyboard (333 ms, 0,0,0,1).
    private static readonly Motion Collapse = Motion.Milliseconds(167, Easing.CubicBezier(1, 1, 0, 1)); // Source: Expander_themeresources.xaml, the collapse storyboard (167 ms, 1,1,0,1).

    private readonly Func<Node[]> _createItems;
    private ColumnLayout? _content;
    private Track _slide; // x: 0 shown, -1 hidden behind the header (as a fraction of the content's height).
    private bool _expanded;
    private AnimationClock? _clock;

    public SettingsExpanderBody(Func<Node[]> createItems, Func<bool> isExpanded)
    {
        _createItems = createItems;
        ClipsContent = true;
        IsVisible = false;
        _slide.Value = new Vector4(-1, 0, 0, 0);
        Binding<bool>.Start(this, isExpanded, static (n, v) => ((SettingsExpanderBody)n).OnExpanded(v));
    }

    /// <summary>How far the items container is shown now, from -1 (hidden behind the header) to 0, for tests.</summary>
    internal float Slide => _slide.Value.X;


    private void OnExpanded(bool expanded)
    {
        if (expanded == _expanded)
            return;
        _expanded = expanded;
        if (expanded && _content is null)
        {
            Node[] items = Reactive.Untracked(_createItems) ?? throw new InvalidOperationException("The settings expander's items were null.");
            var container = new ColumnLayout();
            container.AlignItems(Align.Stretch);
            for (int i = 0; i < items.Length; i++)
            {
                Node item = items[i] ?? throw new InvalidOperationException("A settings expander item was null.");
                if (i > 0)
                    container.Add(FluentUI.Separator());
                container.Add(item);
            }

            container.Style(SettingsCardStyles.ExpandedItems);
            _content = container;
            AddChild(container);
        }

        if (expanded)
            IsVisible = true;
        AnimationClock? clock = WindowHost is { IsShowing: true } host && !host.Clock.ReducesMotion ? host.Clock : null;
        Vector4 target = new(expanded ? 0 : -1, 0, 0, 0);
        if (clock is null)
        {
            _slide.Stop();
            _slide.Value = target;
            IsVisible = expanded;
            InvalidateLayout();
            return;
        }

        _slide.StartTween(_slide.Value, target, expanded ? Expand : Collapse);
        _clock = clock;
        clock.Add(this);
        InvalidateLayout();
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        bool running = _slide.Advance(now, reduceMotion);
        if (!running && !_expanded)
            IsVisible = false;
        InvalidateLayout();
        return running;
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (children.Count == 0)
            return constraints.Constrain(default);
        LayoutChild child = children[0];
        Size size = child.Measure(new Constraints(constraints.MinWidth, constraints.MaxWidth, 0, float.PositiveInfinity));
        float open = Math.Clamp(1f + _slide.Value.X, 0f, 1f);
        child.Place(0, (open - 1f) * size.Height);
        return constraints.Constrain(new Size(size.Width, size.Height * open));
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _clock?.Remove(this);
        _slide.Stop();
        _slide.Value = new Vector4(_expanded ? 0 : -1, 0, 0, 0);
        IsVisible = _expanded;
        base.OnUnmount();
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A Fluent 2 settings card: WinUI Community Toolkit's <c>SettingsCard</c>, presenting a header, optional
    /// description, optional 20 px leading icon, optional trailing content control and optional click action.
    /// </summary>
    /// <param name="header">The primary header text.</param>
    /// <param name="description">Optional secondary description text shown below <paramref name="header"/>.</param>
    /// <param name="icon">Optional 20 px leading icon.</param>
    /// <param name="content">Optional trailing control or content node.</param>
    /// <param name="onClick">Optional click handler; when provided, the card becomes interactive and displays an action icon.</param>
    /// <param name="actionIcon">Optional trailing action icon shown when <paramref name="onClick"/> is non-null; defaults to <see cref="Glyphs.ChevronEnd"/>.</param>
    /// <returns>The created <see cref="SettingsCardNode"/>.</returns>
    public static SettingsCardNode SettingsCard(
        string header,
        string? description = null,
        VectorPath? icon = null,
        Node? content = null,
        Action? onClick = null,
        VectorPath? actionIcon = null)
    {
        ArgumentNullException.ThrowIfNull(header);
        return new SettingsCardNode(header, description, icon, content, onClick, actionIcon);
    }

    /// <summary>
    /// A Fluent 2 expandable settings card: WinUI Community Toolkit's <c>SettingsExpander</c>, whose header expands and
    /// collapses a vertical stack of child item rows separated by 1 px dividers.
    /// </summary>
    /// <param name="header">The primary header text.</param>
    /// <param name="items">Creates the expanded item rows the first time the expander opens; kept while collapsed.</param>
    /// <param name="description">Optional secondary description text shown below <paramref name="header"/>.</param>
    /// <param name="icon">Optional 20 px leading icon.</param>
    /// <param name="headerContent">Optional inline trailing node inside the header before the chevron.</param>
    /// <param name="isExpanded">Whether the expander is expanded, if managed by the application; tracked. Otherwise managed internally, collapsed initially.</param>
    /// <param name="setExpanded">Writes the new expanded state when toggled by the user.</param>
    /// <returns>The created <see cref="SettingsExpanderNode"/>.</returns>
    public static SettingsExpanderNode SettingsExpander(
        string header,
        Func<Node[]> items,
        string? description = null,
        VectorPath? icon = null,
        Node? headerContent = null,
        Func<bool>? isExpanded = null,
        Action<bool>? setExpanded = null)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(items);
        return new SettingsExpanderNode(header, items, description, icon, headerContent, isExpanded, setExpanded);
    }

    /// <summary>
    /// A Fluent 2 expandable settings card with a fixed array of child item rows: WinUI Community Toolkit's
    /// <c>SettingsExpander</c>.
    /// </summary>
    /// <param name="header">The primary header text.</param>
    /// <param name="items">The child item rows shown when expanded, separated by 1 px dividers.</param>
    /// <param name="description">Optional secondary description text shown below <paramref name="header"/>.</param>
    /// <param name="icon">Optional 20 px leading icon.</param>
    /// <param name="headerContent">Optional inline trailing node inside the header before the chevron.</param>
    /// <param name="isExpanded">Whether the expander is expanded, if managed by the application; tracked. Otherwise managed internally, collapsed initially.</param>
    /// <param name="setExpanded">Writes the new expanded state when toggled by the user.</param>
    /// <returns>The created <see cref="SettingsExpanderNode"/>.</returns>
    public static SettingsExpanderNode SettingsExpander(
        string header,
        Node[] items,
        string? description = null,
        VectorPath? icon = null,
        Node? headerContent = null,
        Func<bool>? isExpanded = null,
        Action<bool>? setExpanded = null)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(items);
        for (int i = 0; i < items.Length; i++)
            ArgumentNullException.ThrowIfNull(items[i]);
        return new SettingsExpanderNode(header, items, description, icon, headerContent, isExpanded, setExpanded);
    }
}
