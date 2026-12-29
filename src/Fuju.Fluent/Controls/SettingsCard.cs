using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// The Fluent 2 looks of <see cref="FluentUI.SettingsCard(string, string?, VectorPath?, Node?, Action?, VectorPath?)"/> and <see cref="FluentUI.SettingsExpander(string, Func{Node[]}, string?, VectorPath?, Node?, Func{bool}?, Action{bool}?)"/>,
/// matching WinUI Community Toolkit's <c>SettingsCard</c> and <c>SettingsExpander</c>.
/// </summary>
public static class SettingsCardStyles
{
    private static Style? s_card;
    private static Style? s_clickableCard;
    private static Style? s_itemFocus;
    private static Style? s_expanderHeader;
    private static Style? s_expandedItems;
    private static Style? s_header;
    private static Style? s_description;

    /// <summary>The minimum height of a settings card without a description, in logical pixels.</summary>
    public const float MinHeight = 56;

    /// <summary>The minimum height of a settings card with a description, in logical pixels.</summary>
    public const float MinHeightWithDescription = 68;

    /// <summary>The minimum height of a settings card that is an item of a settings expander, in logical pixels.</summary>
    public const float ItemMinHeight = 52;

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

    /// <summary>
    /// The padding inside a settings card that is an item of a settings expander: 8 vertical; the start lines its text up
    /// with the text of a header that has a 20 px icon, the end its control with the header's inline content.
    /// </summary>
    public static Insets ItemPadding => new(CardPadding.Start + IconSize + ContentSpacing, 8, CardPadding.End + ChevronBoxSize + ContentSpacing, 8);

    /// <summary>The padding inside a clickable settings card that is an item of a settings expander: as <see cref="ItemPadding"/>, with the action icon at the card's own padding.</summary>
    public static Insets ClickableItemPadding => new(ItemPadding.Start, 8, CardPadding.End, 8);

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

    /// <summary>The 1 px line between two expanded items: <c>DividerStrokeColorDefault</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken ItemDivider = ColorToken.DefineAlias(FluentColors.DividerStrokeColorDefault, HighContrastRole.WindowText);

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

    /// <summary>
    /// The focus visual of a clickable settings card that is an item of a settings expander: inside its bounds, where the
    /// items' container does not clip it.
    /// </summary>
    internal static Style ItemFocus => s_itemFocus ??= Freeze(new Style().FocusVisual(0, 0));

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

/// <summary>The icon, texts and trailing content of a <see cref="SettingsCardNode"/> or of the header of a <see cref="SettingsExpanderNode"/>.</summary>
internal sealed class SettingsCardHeader
{
    private readonly Node _element;
    private readonly StackLayout _iconSlot = new();
    private readonly StackLayout _descriptionSlot = new();
    private readonly Signal<bool> _ownDescription = new(false); // The description is the application's node, not text.

    /// <summary>Fills a row.</summary>
    /// <param name="element">The element the texts name and describe.</param>
    /// <param name="interactive">Whether the element is clicked, and the description shows its states.</param>
    /// <param name="row">The row to fill; may be <paramref name="element"/>.</param>
    /// <param name="header">The header text; tracked.</param>
    /// <param name="description">The description text; tracked. Null or empty shows none.</param>
    /// <param name="icon">The leading icon.</param>
    /// <param name="content">The content after the texts.</param>
    /// <param name="trailing">What follows the content.</param>
    /// <param name="isItem">Whether the row is an item of a settings expander; tracked.</param>
    /// <param name="itemPadding">The padding of such an item.</param>
    public SettingsCardHeader(Node element, bool interactive, RowLayout row, Func<string> header, Func<string?>? description, VectorPath? icon, Node? content, Node? trailing,
        Func<bool>? isItem = null, Insets itemPadding = default)
    {
        _element = element;
        Header = header;
        Description = description;

        row.Gap(SettingsCardStyles.ContentSpacing).AlignItems(Align.Center);
        if (isItem is null)
        {
            row.Padding(SettingsCardStyles.CardPadding).MinHeight(MinHeight);
        }
        else
        {
            row.Padding(() => isItem() ? itemPadding : SettingsCardStyles.CardPadding)
                .MinHeight(() => isItem() ? SettingsCardStyles.ItemMinHeight : MinHeight());
        }

        _iconSlot.IsVisible = false;
        if (icon is not null)
            SetIcon(UI.Icon(icon).Width(SettingsCardStyles.IconSize).Height(SettingsCardStyles.IconSize));
        row.Add(_iconSlot);

        // The text takes its style from the slot, as the application's own description does.
        _descriptionSlot.Style(SettingsCardStyles.Description).Visible(() => HasDescription);
        if (interactive)
            _descriptionSlot.InteractionStateFrom(element);
        if (description is not null)
            _descriptionSlot.Add(UI.Text(() => description() ?? "").Wrap());

        row.Add(UI.Column(UI.Text(header).Style(SettingsCardStyles.Header).Wrap(), _descriptionSlot)
            .Gap(SettingsCardStyles.DescriptionSpacing)
            .AlignItems(Align.Stretch)
            .Grow());
        if (content is not null)
            row.Add(content);
        if (trailing is not null)
            row.Add(trailing);
    }

    /// <summary>The header text.</summary>
    public Func<string> Header { get; }

    /// <summary>The description text, if the control was given one.</summary>
    public Func<string?>? Description { get; }

    private bool HasDescription => _ownDescription.Value || !string.IsNullOrEmpty(Description?.Invoke());

    private float MinHeight() => HasDescription ? SettingsCardStyles.MinHeightWithDescription : SettingsCardStyles.MinHeight;

    /// <summary>Puts a node in the place of the leading icon.</summary>
    public void SetIcon(Node icon)
    {
        Fill(_iconSlot, icon);
        _iconSlot.IsVisible = true;
    }

    /// <summary>Puts a node in the place of the description text.</summary>
    public void SetDescription(Node description)
    {
        Fill(_descriptionSlot, description);
        _ownDescription.Value = true;
        _element.DescribedBy(_descriptionSlot);
    }

    /// <summary>Names and describes the element with the texts.</summary>
    public void Describe(SemanticsBuilder semantics)
    {
        semantics.Name(Header());
        if (!_ownDescription.Value && Description?.Invoke() is { Length: > 0 } description)
            semantics.Description(description);
    }

    private static void Fill(StackLayout slot, Node node)
    {
        foreach (Node old in slot.Children)
            slot.Detach(old);
        slot.ReplaceChildren([node]);
    }
}

/// <summary>
/// A Fluent 2 settings row card with an optional leading icon, header, wrapping description, trailing control slot
/// and optional click action with an action icon: WinUI Community Toolkit's <c>SettingsCard</c>.
/// Made by <see cref="FluentUI.SettingsCard(string, string?, VectorPath?, Node?, Action?, VectorPath?)"/>.
/// </summary>
/// <remarks>
/// <para>
/// As an item of a <see cref="SettingsExpanderNode"/> it is a row of the expander's card: without a border and corners of
/// its own, indented to the header's text.
/// </para>
/// <para>
/// Accessibility: when clickable, role button named by <see cref="Header"/> with <see cref="Description"/> as its
/// description; when non-interactive, role group named by <see cref="Header"/> so nested controls in
/// <see cref="Content"/> remain individually reachable.
/// </para>
/// </remarks>
public sealed partial class SettingsCardNode : Layout
{
    private readonly SettingsCardHeader _header;
    private readonly Signal<bool> _isItem = new(false);

    internal SettingsCardNode(Func<string> header, Func<string?>? description, VectorPath? icon, Node? content, Action? onClick, VectorPath? actionIcon)
    {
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
        _header = new SettingsCardHeader(this, IsClickable, row, header, description, icon, content, trailing, () => _isItem.Value,
            IsClickable ? SettingsCardStyles.ClickableItemPadding : SettingsCardStyles.ItemPadding);
        AddChild(row);

        if (onClick is not null)
            this.Style(SettingsCardStyles.ClickableCard).Clickable(onClick);
        else
            this.Style(SettingsCardStyles.Card).Role(SemanticRole.Group);
        this.Semantics(_header.Describe);
    }

    /// <summary>The primary header text; tracked if it was given as a function.</summary>
    public string Header => _header.Header();

    /// <summary>The secondary description text, if any; tracked if it was given as a function.</summary>
    public string? Description => _header.Description?.Invoke();

    /// <summary>The trailing control or content node, if any.</summary>
    public Node? Content { get; }

    /// <summary>Whether clicking the card invokes an action.</summary>
    public bool IsClickable { get; }

    /// <summary>The icon and texts.</summary>
    internal SettingsCardHeader Parts => _header;

    /// <inheritdoc/>
    protected override void OnMount()
    {
        base.OnMount();
        Node? parent = Parent;
        while (parent is Component or { IsFragment: true }) // A row may be a component or come from a For.
            parent = parent.Parent;
        SetItem(parent is SettingsExpanderItems);
    }

    /// <summary>Gives up the border and corners, which the items' container has, or takes them back; those the application set stay.</summary>
    private void SetItem(bool isItem)
    {
        if (isItem == _isItem.Peek())
            return;
        _isItem.Value = isItem;
        if (BorderWidths == new Insets(isItem ? 1 : 0))
            BorderWidths = new Insets(isItem ? 0 : 1);
        if (CornerRadii == default) // The card's own radius is a token, which reads as none.
        {
            if (isItem)
                this.CornerRadius(0);
            else
                this.CornerRadius(FluentMetrics.ControlCornerRadius);
        }

        if (isItem && IsClickable)
            this.FocusVisible(SettingsCardStyles.ItemFocus);
    }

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
    private readonly SettingsCardHeader _header;

    internal SettingsExpanderNode(
        Func<string> header,
        Func<SettingsExpanderItems> items,
        Func<string?>? description,
        VectorPath? icon,
        Node? headerContent,
        Func<bool>? isExpanded,
        Action<bool>? setExpanded)
    {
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

        _header = new SettingsCardHeader(_headerRow, true, _headerRow, header, description, icon, headerContent, chevron);
        _headerRow.Style(SettingsCardStyles.ExpanderHeader)
            .Style(() => read() ? SettingsCardStyles.ExpanderHeaderExpanded : SettingsCardStyles.ExpanderHeaderCollapsed)
            .Checkable(read, write, keypad: false);
        _headerRow.ClicksOnEnter();
        SemanticStandIn = _headerRow; // The header reports the expander's test identifier.
        _headerRow.Role(SemanticRole.Button).Semantics(s =>
        {
            _header.Describe(s);
            s.NotToggled().Expanded(read()).Actions(read() ? SemanticActions.Collapse : SemanticActions.Expand);
        });

        CollapsibleNode body = UI.Collapsible(read, items, ExpanderStyles.ExpandMotion, ExpanderStyles.CollapseMotion);
        ColumnLayout column = UI.Column(_headerRow, body).MinWidth(96).AlignItems(Align.Stretch);
        AddChild(column);
    }

    /// <summary>The primary header text; tracked if it was given as a function.</summary>
    public string Header => _header.Header();

    /// <summary>The secondary description text, if any; tracked if it was given as a function.</summary>
    public string? Description => _header.Description?.Invoke();

    /// <summary>The inline trailing header content node, if any.</summary>
    public Node? HeaderContent { get; }

    /// <summary>Whether the expander is currently expanded; tracked.</summary>
    public bool IsExpanded => _read();

    /// <summary>The interactive header row, for internal tests.</summary>
    internal RowLayout HeaderRow => _headerRow;

    /// <summary>The icon and texts.</summary>
    internal SettingsCardHeader Parts => _header;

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

/// <summary>The settings expander's items under its header: one below another at the full width, with a 1 px line between two that show.</summary>
internal sealed class SettingsExpanderItems : Layout
{
    private float[] _lines = []; // The top of each line, from the last layout.
    private int _lineCount;
    private float _thickness;

    private SettingsExpanderItems()
    {
        this.Style(SettingsCardStyles.ExpandedItems);
        ClipsContent = true; // To the rounded bottom corners, inside the border.
    }

    /// <summary>A fixed set of items.</summary>
    public static SettingsExpanderItems Of(Node[]? items)
    {
        if (items is null)
            throw new InvalidOperationException("The settings expander's items were null.");
        var container = new SettingsExpanderItems();
        foreach (Node item in items)
            container.AddChild(item ?? throw new InvalidOperationException("A settings expander item was null."));
        return container;
    }

    /// <summary>The items of a source.</summary>
    public static SettingsExpanderItems For<T, TKey>(Func<IEnumerable<T>> source, Func<T, TKey> key, Func<T, Node> template)
        where TKey : notnull
    {
        var container = new SettingsExpanderItems();
        container.AddChild(UI.For(source, key, template));
        return container;
    }

    /// <summary>The lines between the items, from the last layout; for tests.</summary>
    internal ReadOnlySpan<float> Lines => _lines.AsSpan(0, _lineCount);

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        int count = children.Count;
        int lines = Math.Max(0, count - 1);
        if (_lines.Length < lines)
            Array.Resize(ref _lines, Math.Max(lines, _lines.Length * 2));
        float thickness = children.Grid.Round(1);
        bool moved = lines != _lineCount || thickness != _thickness;
        _lineCount = lines;
        _thickness = thickness;

        var row = new Constraints(constraints.HasBoundedWidth ? constraints.MaxWidth : 0, constraints.MaxWidth, 0, float.PositiveInfinity);
        float width = 0, y = 0;
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
            {
                moved |= _lines[i - 1] != y;
                _lines[i - 1] = y;
                y += thickness;
            }

            Size size = children[i].Measure(row);
            children[i].Place(0, y);
            y += size.Height;
            width = MathF.Max(width, size.Width);
        }

        if (moved)
            InvalidatePaint();
        return constraints.Constrain(new Size(width, y));
    }

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        Color color = context.Theme.Get(SettingsCardStyles.ItemDivider);
        foreach (float y in Lines)
            context.FillRect(new Rect(0, y, Bounds.Size.Width, _thickness), color);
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
        return new SettingsCardNode(() => header, description is null ? null : () => description, icon, content, onClick, actionIcon);
    }

    /// <summary>A <see cref="SettingsCard(string, string?, VectorPath?, Node?, Action?, VectorPath?)"/> whose texts follow functions, such as translated strings.</summary>
    /// <param name="header">The primary header text; tracked.</param>
    /// <param name="description">Optional secondary description text shown below <paramref name="header"/>; tracked. While it is null or empty the card has none.</param>
    /// <param name="icon">Optional 20 px leading icon; <see cref="FluentModifiers.HeaderIcon(SettingsCardNode, Node)"/> takes any node.</param>
    /// <param name="content">Optional trailing control or content node.</param>
    /// <param name="onClick">Optional click handler; when provided, the card becomes interactive and displays an action icon.</param>
    /// <param name="actionIcon">Optional trailing action icon shown when <paramref name="onClick"/> is non-null; defaults to <see cref="Glyphs.ChevronEnd"/>.</param>
    /// <returns>The created <see cref="SettingsCardNode"/>.</returns>
    public static SettingsCardNode SettingsCard(
        Func<string> header,
        Func<string?>? description = null,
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
        return new SettingsExpanderNode(() => header, () => SettingsExpanderItems.Of(items()), description is null ? null : () => description, icon, headerContent, isExpanded, setExpanded);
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
        return new SettingsExpanderNode(() => header, () => SettingsExpanderItems.Of(items), description is null ? null : () => description, icon, headerContent, isExpanded, setExpanded);
    }

    /// <summary>A settings expander whose texts follow functions, such as translated strings.</summary>
    /// <param name="header">The primary header text; tracked.</param>
    /// <param name="items">Creates the expanded item rows the first time the expander opens; kept while collapsed.</param>
    /// <param name="description">Optional secondary description text shown below <paramref name="header"/>; tracked. While it is null or empty the header has none.</param>
    /// <param name="icon">Optional 20 px leading icon; <see cref="FluentModifiers.HeaderIcon(SettingsExpanderNode, Node)"/> takes any node.</param>
    /// <param name="headerContent">Optional inline trailing node inside the header before the chevron.</param>
    /// <param name="isExpanded">Whether the expander is expanded, if managed by the application; tracked. Otherwise managed internally, collapsed initially.</param>
    /// <param name="setExpanded">Writes the new expanded state when toggled by the user.</param>
    /// <returns>The created <see cref="SettingsExpanderNode"/>.</returns>
    public static SettingsExpanderNode SettingsExpander(
        Func<string> header,
        Func<Node[]> items,
        Func<string?>? description = null,
        VectorPath? icon = null,
        Node? headerContent = null,
        Func<bool>? isExpanded = null,
        Action<bool>? setExpanded = null)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(items);
        return new SettingsExpanderNode(header, () => SettingsExpanderItems.Of(items()), description, icon, headerContent, isExpanded, setExpanded);
    }

    /// <summary>
    /// A settings expander whose rows come from a source that can change, matched by key as <see cref="UI.For"/> matches
    /// them.
    /// </summary>
    /// <typeparam name="T">The type of an item.</typeparam>
    /// <typeparam name="TKey">The type of a key.</typeparam>
    /// <param name="header">The primary header text.</param>
    /// <param name="source">The items; tracked. Read from the first time the expander opens.</param>
    /// <param name="key">An item's key, unique among the items.</param>
    /// <param name="template">Creates an item's row, usually a <c>SettingsCard</c>.</param>
    /// <param name="description">Optional secondary description text shown below <paramref name="header"/>.</param>
    /// <param name="icon">Optional 20 px leading icon; <see cref="FluentModifiers.HeaderIcon(SettingsExpanderNode, Node)"/> takes any node.</param>
    /// <param name="headerContent">Optional inline trailing node inside the header before the chevron.</param>
    /// <param name="isExpanded">Whether the expander is expanded, if managed by the application; tracked. Otherwise managed internally, collapsed initially.</param>
    /// <param name="setExpanded">Writes the new expanded state when toggled by the user.</param>
    /// <returns>The created <see cref="SettingsExpanderNode"/>.</returns>
    /// <remarks>
    /// When the source changes, the rows of the keys that stay are kept, with their state and the focus, and so is
    /// whether the expander is expanded; see <see cref="ForNode"/> for what makes a row anew.
    /// </remarks>
    public static SettingsExpanderNode SettingsExpander<T, TKey>(
        string header,
        Func<IEnumerable<T>> source,
        Func<T, TKey> key,
        Func<T, Node> template,
        string? description = null,
        VectorPath? icon = null,
        Node? headerContent = null,
        Func<bool>? isExpanded = null,
        Action<bool>? setExpanded = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(template);
        return new SettingsExpanderNode(() => header, () => SettingsExpanderItems.For(source, key, template), description is null ? null : () => description, icon, headerContent, isExpanded, setExpanded);
    }

    /// <summary>
    /// A settings expander whose rows come from a source that can change, matched by key as <see cref="UI.For"/> matches
    /// them, and whose texts follow functions.
    /// </summary>
    /// <typeparam name="T">The type of an item.</typeparam>
    /// <typeparam name="TKey">The type of a key.</typeparam>
    /// <param name="header">The primary header text; tracked.</param>
    /// <param name="source">The items; tracked. Read from the first time the expander opens.</param>
    /// <param name="key">An item's key, unique among the items.</param>
    /// <param name="template">Creates an item's row, usually a <c>SettingsCard</c>.</param>
    /// <param name="description">Optional secondary description text shown below <paramref name="header"/>; tracked. While it is null or empty the header has none.</param>
    /// <param name="icon">Optional 20 px leading icon; <see cref="FluentModifiers.HeaderIcon(SettingsExpanderNode, Node)"/> takes any node.</param>
    /// <param name="headerContent">Optional inline trailing node inside the header before the chevron.</param>
    /// <param name="isExpanded">Whether the expander is expanded, if managed by the application; tracked. Otherwise managed internally, collapsed initially.</param>
    /// <param name="setExpanded">Writes the new expanded state when toggled by the user.</param>
    /// <returns>The created <see cref="SettingsExpanderNode"/>.</returns>
    /// <remarks>
    /// When the source changes, the rows of the keys that stay are kept, with their state and the focus, and so is
    /// whether the expander is expanded; see <see cref="ForNode"/> for what makes a row anew.
    /// </remarks>
    public static SettingsExpanderNode SettingsExpander<T, TKey>(
        Func<string> header,
        Func<IEnumerable<T>> source,
        Func<T, TKey> key,
        Func<T, Node> template,
        Func<string?>? description = null,
        VectorPath? icon = null,
        Node? headerContent = null,
        Func<bool>? isExpanded = null,
        Action<bool>? setExpanded = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(template);
        return new SettingsExpanderNode(header, () => SettingsExpanderItems.For(source, key, template), description, icon, headerContent, isExpanded, setExpanded);
    }
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Puts any node before the card's texts, in the place of the icon: a person picture, an application's image, a
    /// coloured glyph. It has its own size (an icon's is <see cref="SettingsCardStyles.IconSize"/>).
    /// </summary>
    /// <param name="node">The card.</param>
    /// <param name="icon">The node.</param>
    public static SettingsCardNode HeaderIcon(this SettingsCardNode node, Node icon)
    {
        ArgumentNullException.ThrowIfNull(icon);
        node.Parts.SetIcon(icon);
        return node;
    }

    /// <summary>
    /// Puts any node below the card's header text, in the place of the description: text with a link, a progress bar.
    /// Its text has the description's style, and describes the card to assistive technologies.
    /// </summary>
    /// <param name="node">The card.</param>
    /// <param name="description">The node.</param>
    public static SettingsCardNode DescriptionContent(this SettingsCardNode node, Node description)
    {
        ArgumentNullException.ThrowIfNull(description);
        node.Parts.SetDescription(description);
        return node;
    }

    /// <summary>
    /// Puts any node before the settings expander's texts, in the place of the icon: a person picture, an application's image, a
    /// coloured glyph. It has its own size (an icon's is <see cref="SettingsCardStyles.IconSize"/>).
    /// </summary>
    /// <param name="node">The settings expander.</param>
    /// <param name="icon">The node.</param>
    public static SettingsExpanderNode HeaderIcon(this SettingsExpanderNode node, Node icon)
    {
        ArgumentNullException.ThrowIfNull(icon);
        node.Parts.SetIcon(icon);
        return node;
    }

    /// <summary>
    /// Puts any node below the settings expander's header text, in the place of the description: text with a link, a progress bar.
    /// Its text has the description's style, and describes its header to assistive technologies.
    /// </summary>
    /// <param name="node">The settings expander.</param>
    /// <param name="description">The node.</param>
    public static SettingsExpanderNode DescriptionContent(this SettingsExpanderNode node, Node description)
    {
        ArgumentNullException.ThrowIfNull(description);
        node.Parts.SetDescription(description);
        return node;
    }
}
