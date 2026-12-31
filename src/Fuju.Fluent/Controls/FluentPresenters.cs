using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>Fluent's popups: WinUI's flyout, menu and tooltip presenters, their materials and their transitions.</summary>
public class FluentPopupPresenter : PopupPresenter
{
    /// <inheritdoc/>
    public override float TargetGap => FlyoutStyles.TargetGap;

    /// <inheritdoc/>
    public override float ShadowMargin => FlyoutStyles.SurfaceMargin;

    /// <inheritdoc/>
    public override float ToolTipShadowMargin => ToolTipStyles.SurfaceMargin;

    /// <inheritdoc/>
    public override Backdrop FlyoutBackdrop => FlyoutStyles.FlyoutBackdrop;

    /// <inheritdoc/>
    public override Backdrop MenuBackdrop => FlyoutStyles.MenuBackdrop;

    /// <inheritdoc/>
    public override Backdrop ToolTipBackdrop => ToolTipStyles.Backdrop;

    /// <inheritdoc/>
    public override Style Surface => FlyoutStyles.Presenter;

    // Source: FlyoutPresenter_themeresources.xaml: padding 16, 15, 16, 17, width 96 to 456, height 40 to 758.
    /// <inheritdoc/>
    public override Node Flyout(Node content)
    {
        ScrollViewNode scroll = UI.ScrollView(UI.Stack(content).Padding(16, 15, 16, 17));
        scroll.Focusable(false);
        return UI.Stack(scroll).Style(FlyoutStyles.Presenter).MinWidth(96).MaxWidth(456).MinHeight(40).MaxHeight(758);
    }

    // Source: ToolTip_themeresources.xaml, DefaultToolTipStyle: padding 9, 6, 9, 8, at most 320 wide.
    /// <inheritdoc/>
    public override Node ToolTip(Node content) => UI.Stack(content).Padding(9, 6, 9, 8).MaxWidth(320).Style(ToolTipStyles.Presenter);

    /// <inheritdoc/>
    public override Node AnimateFlyout(Node surface, PopupNode popup) => surface.EnterFrom(popup);

    /// <inheritdoc/>
    public override Node AnimateMenu(Node surface, PopupNode popup) => surface.EnterMenuFrom(popup);

    /// <summary>
    /// A teaching tip's entrance and exit, as <see cref="AnimateFlyout"/> but from 24 px; a design overrides it to move
    /// tips its own way.
    /// </summary>
    /// <param name="surface">The tip's card with its tail.</param>
    /// <param name="popup">The tip's popup, whose opening direction the entrance follows.</param>
    public virtual Node AnimateTeachingTip(Node surface, PopupNode popup) => surface.EnterFrom(popup, 24); // Ours: a shorter slide than a flyout's 50 px.

    /// <summary>
    /// The fill of a teaching tip's tail, which is painted beside the card: the colour <see cref="PopupPresenter.Surface"/> fills the
    /// card with. A design that changes the one changes the other.
    /// </summary>
    public virtual ColorToken TeachingTipTail => FlyoutStyles.Background;

    /// <summary>The 1 px edge of a teaching tip's tail: the colour of the border <see cref="PopupPresenter.Surface"/> gives the card.</summary>
    public virtual ColorToken TeachingTipTailBorder => FlyoutStyles.Border;

    /// <inheritdoc/>
    public override Node AnimateToolTip(Node surface) =>
        surface.Enter(static s => s.Opacity(0)).EnterTiming(StyleProperties.Opacity, PopupMotion.FadeIn)
            .Exit(static s => s.Opacity(0)).ExitTiming(StyleProperties.Opacity, PopupMotion.FadeOut);
}

/// <summary>Fluent's menus: WinUI's <c>MenuFlyoutPresenter</c>, <c>MenuFlyoutItem</c> and <c>MenuBarItem</c>.</summary>
public class FluentMenuPresenter : MenuPresenter
{
    /// <inheritdoc/>
    public override Node Surface(ScrollViewNode scroll, ColumnLayout entries)
    {
        entries.Padding(0, 2, 0, 2); // Source: MenuFlyoutPresenter's padding, 2 above and below.
        return UI.Stack(scroll).Style(MenuStyles.Presenter).MinWidth(96).MinHeight(32); // Source: MenuFlyoutThemeMinWidth 96, MenuFlyoutPresenter's MinHeight 32.
    }

    // Source: Fluent 2's MenuGroupHeader (WinUI's menus have no header): 12 px semibold (fontSizeBase200,
    // fontWeightSemibold) in colorNeutralForeground3, TextFillColorSecondary here as for the text box's message, 32 high
    // and centred. Its 8 px inset sits by the item's 6 px padding, so it starts where an item's content starts.
    /// <inheritdoc/>
    public override Node Header(MenuEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        StackLayout text = UI.Stack(entry.TextContent.ToNode()).TextStyle(FluentTextStyles.Caption).FontWeight(600).Style(SecondaryStyle);
        return UI.Row(text).Padding(ItemMargin.Start + ItemPadding.Start, 0, ItemMargin.End + ItemPadding.End, 0)
            .MinHeight(32).AlignItems(Align.Center);
    }

    // Source: MenuFlyoutSeparator: 1 px with 1 px above and below, across the whole menu (WinUI cancels the item margin with -4).
    /// <inheritdoc/>
    public override Node Separator() =>
        UI.Stack(UI.Stack().Height(1).Style(MenuStyles.Separator)).Padding(0, 1, 0, 1).AlignItems(Align.Stretch);

    /// <inheritdoc/>
    public override float SubMenuGap => -4; // Source: CascadingMenuHelper.h, m_subMenuOverlapPixels: a submenu overlaps its item by 4 px.

    /// <inheritdoc/>
    public override Point SubMenuOffset => new(0, -5); // Source: the submenu's first item level with the item: its padding, margin and border.

    /// <inheritdoc/>
    protected override Style ItemStyle => MenuStyles.Item;

    /// <inheritdoc/>
    protected override Style SecondaryStyle => MenuStyles.SecondaryPart;

    /// <inheritdoc/>
    protected override Style SeparatorStyle => MenuStyles.Separator;

    /// <inheritdoc/>
    protected override Insets ItemPadding => new(11, 4, 11, 5); // Source: MenuFlyoutItemThemePaddingNarrow.

    /// <inheritdoc/>
    protected override Insets ItemMargin => new(4, 2, 4, 2); // Source: MenuFlyoutItem's margin.

    /// <inheritdoc/>
    protected override float ItemMinHeight => 28; // Source: MenuFlyoutItem's MinHeight for narrow padding.

    /// <inheritdoc/>
    protected override float CheckGap => 16; // Source: MenuFlyoutItem's check glyph column.

    /// <inheritdoc/>
    protected override float IconGap => 12; // Source: MenuFlyoutItem's icon column.

    /// <inheritdoc/>
    protected override float TrailingGap => 24; // Source: MenuFlyoutItem's KeyboardAcceleratorTextBlock margin.

    /// <inheritdoc/>
    public override float BarMinHeight => MenuBarStyles.MinHeight;

    /// <inheritdoc/>
    public override Insets BarPadding => new(4, 0, 4, 0); // Source: MenuBar's item panel padding.

    /// <inheritdoc/>
    public override float BarGap => 4; // Source: MenuBarItem's margin.

    /// <inheritdoc/>
    public override Style BarItem(bool open) => open ? MenuBarStyles.OpenItem : MenuBarStyles.Item;
}

/// <summary>Fluent's text fields: WinUI's <c>TextBox</c>, its header, description, inner buttons and Fluent 2's validation message.</summary>
public class FluentTextFieldPresenter : TextFieldPresenter
{
    private static readonly ColorToken ButtonForeground = ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.ButtonText);
    private static readonly ColorToken ButtonForegroundPointerOver = ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText);
    private static readonly ColorToken ButtonForegroundPressed = ColorToken.DefineAlias(FluentColors.TextFillColorTertiary, HighContrastRole.HighlightText);
    private static readonly ColorToken ButtonBackgroundRest = ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent);
    private static readonly ColorToken ButtonBackgroundPointerOver = ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight);
    private static readonly ColorToken ButtonBackgroundPressed = ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight);

    private Style? _validation;
    private Style? _innerButton;

    /// <inheritdoc/>
    public override Style Field => TextFieldStyles.Default;

    /// <inheritdoc/>
    public override float MinHeight => TextFieldStyles.MinHeight;

    /// <inheritdoc/>
    public override float MinWidth => TextFieldStyles.MinWidth;

    /// <inheritdoc/>
    public override Style Header => TextFieldStyles.Header;

    /// <inheritdoc/>
    public override float HeaderGap => 8; // Source: TextBoxTopHeaderMargin (0,0,0,8).

    /// <inheritdoc/>
    public override Style Description => TextFieldStyles.Description;

    /// <inheritdoc/>
    public override Style ValidationText => _validation ??= Freeze(new Style().TextStyle(FluentTextStyles.Caption));

    /// <inheritdoc/>
    public override float ValidationGap => 2; // Source: Fluent 2's spacingVerticalXXS.

    /// <inheritdoc/>
    public override ColorToken ValidationMessageColor(ValidationState state) =>
        state == ValidationState.Error ? FluentColors.SystemFillColorCritical : FluentColors.TextFillColorSecondary;

    /// <inheritdoc/>
    public override ColorToken ValidationIconColor(ValidationState state) => state switch
    {
        ValidationState.Error => FluentColors.SystemFillColorCritical,
        ValidationState.Warning => FluentColors.SystemFillColorCaution,
        _ => FluentColors.SystemFillColorSuccess,
    };

    /// <inheritdoc/>
    public override ColorToken ErrorBorder => FluentColors.SystemFillColorCritical;

    // Source: TextBox_themeresources.xaml and PasswordBox_themeresources.xaml: TextControlButtonForeground
    // (TextFillColorSecondary; pressed TextFillColorTertiary) on TextControlButtonBackgroundPointerOver
    // (SubtleFillColorSecondary) or TextControlButtonBackgroundPressed (SubtleFillColorTertiary), radius ControlCornerRadius.
    /// <inheritdoc/>
    public override Style InnerButton => _innerButton ??= Freeze(new Style()
        .Background(ButtonBackgroundRest)
        .Foreground(ButtonForeground)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(ButtonBackgroundPointerOver).Foreground(ButtonForegroundPointerOver))
        .Pressed(static s => s.Background(ButtonBackgroundPressed).Foreground(ButtonForegroundPressed)));

    /// <inheritdoc/>
    public override float InnerButtonWidth => 30; // Source: TextBox's DeleteButton, 30 px wide.

    /// <inheritdoc/>
    public override float InnerButtonInset => 4; // Source: TextBoxInnerButtonMargin (0,4,4,4).

    /// <inheritdoc/>
    public override float InnerButtonGap => 2; // Source: AutoSuggestBox's query button margin (2,0,0,0).
}
