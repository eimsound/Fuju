using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// The looks of <see cref="FluentUI.SplitButton(ContentSlot, Action, MenuEntry[])"/>,
/// <see cref="FluentUI.ToggleSplitButton(ContentSlot, Func{bool}, Action{bool}, MenuEntry[])"/> and
/// <see cref="FluentUI.DropDownButton(ContentSlot, MenuEntry[])"/>, from WinUI's <c>SplitButton_themeresources.xaml</c> and
/// <c>ToggleSplitButton_themeresources.xaml</c>.
/// </summary>
public static class SplitButtonStyles
{
    /// <summary>The secondary drop-down button's width, in logical pixels (<c>SplitButtonSecondaryButtonWidth</c>).</summary>
    public const float SecondaryButtonWidth = 32;

    /// <summary>The drop-down chevron glyph's size, in logical pixels.</summary>
    public const float ChevronSize = 12;

    /// <summary>The width of the 1 px vertical divider between the primary and secondary buttons.</summary>
    public const float DividerWidth = 1;

    /// <summary>The gap between the icon, label and trailing chevron of a <c>DropDownButton</c>, in logical pixels.</summary>
    public const float DropDownSpacing = 8;

    /// <summary>The leading icon's size in a <c>DropDownButton</c>, in logical pixels.</summary>
    public const float DropDownIconSize = 16;

    private static Style? s_primary;
    private static Style? s_primaryChecked;
    private static Style? s_secondary;
    private static Style? s_secondaryChecked;
    private static Style? s_divider;
    private static Style? s_dividerChecked;

    /// <summary>The primary button when unchecked: standard button colours, start corners rounded, no end border.</summary>
    public static Style PrimaryButton => s_primary ??= BuildPrimary(
        FluentColors.ButtonBackground, FluentColors.ButtonBackgroundPointerOver, FluentColors.ButtonBackgroundPressed, FluentColors.ButtonBackgroundDisabled,
        FluentColors.ButtonForeground, FluentColors.ButtonForegroundPointerOver, FluentColors.ButtonForegroundPressed, FluentColors.ButtonForegroundDisabled,
        FluentStrokes.ButtonBorder, FluentStrokes.ButtonBorderPointerOver, FluentStrokes.ButtonBorderPressed, FluentStrokes.ButtonBorderDisabled,
        insideBorder: true);

    /// <summary>The primary button when checked on a toggle split button: accent button colours, start corners rounded, no end border.</summary>
    public static Style PrimaryButtonChecked => s_primaryChecked ??= BuildPrimary(
        FluentColors.AccentButtonBackground, FluentColors.AccentButtonBackgroundPointerOver, FluentColors.AccentButtonBackgroundPressed, FluentColors.AccentButtonBackgroundDisabled,
        FluentColors.AccentButtonForeground, FluentColors.AccentButtonForegroundPointerOver, FluentColors.AccentButtonForegroundPressed, FluentColors.AccentButtonForegroundDisabled,
        FluentStrokes.AccentButtonBorder, FluentStrokes.AccentButtonBorderPointerOver, FluentStrokes.AccentButtonBorderPressed, FluentStrokes.AccentButtonBorderDisabled,
        insideBorder: false);

    /// <summary>The secondary drop-down button when unchecked: standard button colours, end corners rounded, no start border.</summary>
    public static Style SecondaryButton => s_secondary ??= BuildSecondary(
        FluentColors.ButtonBackground, FluentColors.ButtonBackgroundPointerOver, FluentColors.ButtonBackgroundPressed, FluentColors.ButtonBackgroundDisabled,
        FluentColors.ButtonForeground, FluentColors.ButtonForegroundPointerOver, FluentColors.ButtonForegroundPressed, FluentColors.ButtonForegroundDisabled,
        FluentStrokes.ButtonBorder, FluentStrokes.ButtonBorderPointerOver, FluentStrokes.ButtonBorderPressed, FluentStrokes.ButtonBorderDisabled,
        insideBorder: true);

    /// <summary>The secondary drop-down button when checked on a toggle split button: accent button colours, end corners rounded, no start border.</summary>
    public static Style SecondaryButtonChecked => s_secondaryChecked ??= BuildSecondary(
        FluentColors.AccentButtonBackground, FluentColors.AccentButtonBackgroundPointerOver, FluentColors.AccentButtonBackgroundPressed, FluentColors.AccentButtonBackgroundDisabled,
        FluentColors.AccentButtonForeground, FluentColors.AccentButtonForegroundPointerOver, FluentColors.AccentButtonForegroundPressed, FluentColors.AccentButtonForegroundDisabled,
        FluentStrokes.AccentButtonBorder, FluentStrokes.AccentButtonBorderPointerOver, FluentStrokes.AccentButtonBorderPressed, FluentStrokes.AccentButtonBorderDisabled,
        insideBorder: false);

    /// <summary>The 1 px divider between the two halves when unchecked: <c>ControlStrokeColorDefault</c>.</summary>
    public static Style Divider => s_divider ??= Freeze(new Style()
        .Background(FluentColors.ControlStrokeColorDefault)
        .Disabled(static s => s.Background(FluentColors.ControlStrokeColorDefault)));

    /// <summary>The 1 px divider between the two halves when checked: <c>ControlStrokeColorOnAccentDefault</c>.</summary>
    public static Style DividerChecked => s_dividerChecked ??= Freeze(new Style()
        .Background(FluentColors.ControlStrokeColorOnAccentDefault)
        .Disabled(static s => s.Background(FluentColors.ControlStrokeColorOnAccentDisabled)));

    private static Style BuildPrimary(
        ColorToken background, ColorToken backgroundOver, ColorToken backgroundPressed, ColorToken backgroundDisabled,
        ColorToken foreground, ColorToken foregroundOver, ColorToken foregroundPressed, ColorToken foregroundDisabled,
        StrokeToken border, StrokeToken borderOver, StrokeToken borderPressed, StrokeToken borderDisabled,
        bool insideBorder) =>
        BuildPart(
            background, backgroundOver, backgroundPressed, backgroundDisabled,
            foreground, foregroundOver, foregroundPressed, foregroundDisabled,
            border, borderOver, borderPressed, borderDisabled,
            new Insets(1, 1, 0, 1),
            RelativeCornerRadii.Start(4),
            insideBorder,
            ButtonStyles.Padding);

    private static Style BuildSecondary(
        ColorToken background, ColorToken backgroundOver, ColorToken backgroundPressed, ColorToken backgroundDisabled,
        ColorToken foreground, ColorToken foregroundOver, ColorToken foregroundPressed, ColorToken foregroundDisabled,
        StrokeToken border, StrokeToken borderOver, StrokeToken borderPressed, StrokeToken borderDisabled,
        bool insideBorder) =>
        BuildPart(
            background, backgroundOver, backgroundPressed, backgroundDisabled,
            foreground, foregroundOver, foregroundPressed, foregroundDisabled,
            border, borderOver, borderPressed, borderDisabled,
            new Insets(0, 1, 1, 1),
            RelativeCornerRadii.End(4),
            insideBorder,
            padding: null);

    private static Style BuildPart(
        ColorToken background, ColorToken backgroundOver, ColorToken backgroundPressed, ColorToken backgroundDisabled,
        ColorToken foreground, ColorToken foregroundOver, ColorToken foregroundPressed, ColorToken foregroundDisabled,
        StrokeToken border, StrokeToken borderOver, StrokeToken borderPressed, StrokeToken borderDisabled,
        Insets borderWidths, RelativeCornerRadii cornerRadii, bool insideBorder, Insets? padding)
    {
        Style style = new Style()
            .Background(background)
            .Foreground(foreground)
            .BorderColor(border)
            .BorderWidth(borderWidths)
            .CornerRadius(cornerRadii)
            .BackgroundInsideBorder(insideBorder)
            .Cursor(CursorShape.Arrow)
            .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
            .Hover(s => s.Background(backgroundOver).Foreground(foregroundOver).BorderColor(borderOver))
            .Pressed(s => s.Background(backgroundPressed).Foreground(foregroundPressed).BorderColor(borderPressed))
            .Disabled(s => s.Background(backgroundDisabled).Foreground(foregroundDisabled).BorderColor(borderDisabled))
            .FocusVisible(static s => s.FocusVisual());
        if (padding is { } p)
            style.Padding(p);
        return Freeze(style);
    }

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>
/// A button split into a primary action (or toggle) half and a secondary drop-down half, separated by a 1 px divider:
/// WinUI's <c>SplitButton</c> and <c>ToggleSplitButton</c>. Made by <see cref="FluentUI.SplitButton(ContentSlot, Action, MenuEntry[])"/>
/// and <see cref="FluentUI.ToggleSplitButton(ContentSlot, Func{bool}, Action{bool}, MenuEntry[])"/>.
/// </summary>
/// <remarks>
/// <para>
/// Both halves share one outer contour (start corners rounded 4 px on the primary half, end corners rounded 4 px on the
/// 32 px secondary half, no double border at the seam). Each half has independent hover, press and keyboard focus.
/// </para>
/// <para>
/// Pressing <c>Alt</c>+<c>Down</c> or <c>F4</c> while either half has focus opens the secondary button's attached menu
/// or flyout.
/// </para>
/// <para>
/// Accessibility: the primary half has role button (with the Toggle pattern when made as a toggle split button); the
/// secondary half is a button named <see cref="ControlStrings.More"/> with the menu or dialog popup semantics of what
/// is attached to it. The primary half stands for the split button (<see cref="Node.SemanticStandIn"/>): it reports the
/// split button's <c>.TestId</c>.
/// </para>
/// </remarks>
public sealed partial class SplitButtonNode : Layout
{
    private readonly Func<bool>? _isChecked;

    internal SplitButtonNode(Node primaryButton, Node divider, Node secondaryButton, Func<bool>? isChecked)
    {
        PrimaryButton = primaryButton;
        Divider = divider;
        SecondaryButton = secondaryButton;
        _isChecked = isChecked;

        // Paint the divider behind the two halves so either half's focus ring draws cleanly across it.
        AddChild(divider);
        AddChild(primaryButton);
        AddChild(secondaryButton);
        SemanticStandIn = primaryButton; // The primary half reports the split button's test identifier.

        this.OnControlKeyDown(OnKeyDown);
        if (isChecked is not null)
            Binding<bool>.Start(this, isChecked, static (n, _) => ((SplitButtonNode)n).InvalidatePaint());
    }

    /// <summary>The primary action or toggle button half.</summary>
    public Node PrimaryButton { get; }

    /// <summary>The 1 px divider between the two halves.</summary>
    public Node Divider { get; }

    /// <summary>The secondary drop-down button half.</summary>
    public Node SecondaryButton { get; }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        int primaryIndex = -1;
        int dividerIndex = -1;
        int secondaryIndex = -1;
        for (int i = 0; i < children.Count; i++)
        {
            Node node = children[i].Node;
            if (node == PrimaryButton)
                primaryIndex = i;
            else if (node == Divider)
                dividerIndex = i;
            else if (node == SecondaryButton)
                secondaryIndex = i;
        }

        float maxWidth = constraints.MaxWidth;
        float secondaryWidth = secondaryIndex >= 0 ? MathF.Min(SplitButtonStyles.SecondaryButtonWidth, maxWidth) : 0;
        float dividerWidth = dividerIndex >= 0 ? MathF.Min(SplitButtonStyles.DividerWidth, MathF.Max(0, maxWidth - secondaryWidth)) : 0;
        float reserved = secondaryWidth + dividerWidth;

        Size primarySize = default;
        if (primaryIndex >= 0)
        {
            float minPrimary = MathF.Max(0, constraints.MinWidth - reserved);
            float maxPrimary = float.IsFinite(maxWidth) ? MathF.Max(0, maxWidth - reserved) : float.PositiveInfinity;
            primarySize = children[primaryIndex].Measure(new Constraints(minPrimary, maxPrimary, constraints.MinHeight, constraints.MaxHeight));
        }

        float height = MathF.Max(primarySize.Height, constraints.MinHeight);
        if (secondaryIndex >= 0 && primaryIndex < 0)
        {
            Size secNatural = children[secondaryIndex].Measure(new Constraints(secondaryWidth, secondaryWidth, constraints.MinHeight, constraints.MaxHeight));
            height = MathF.Max(height, secNatural.Height);
            secondaryWidth = secNatural.Width;
        }

        height = MathF.Min(height, constraints.MaxHeight);
        if (secondaryIndex >= 0 && primaryIndex >= 0)
            secondaryWidth = children[secondaryIndex].Measure(Constraints.Tight(new Size(secondaryWidth, height))).Width;

        if (dividerIndex >= 0)
            dividerWidth = children[dividerIndex].Measure(Constraints.Tight(new Size(dividerWidth, height))).Width;

        float x = 0;
        if (primaryIndex >= 0)
        {
            children[primaryIndex].Place(x, 0);
            x += primarySize.Width;
        }

        if (dividerIndex >= 0)
        {
            children[dividerIndex].Place(x, 0);
            x += dividerWidth;
        }

        if (secondaryIndex >= 0)
        {
            children[secondaryIndex].Place(x, 0);
            x += secondaryWidth;
        }

        return constraints.Constrain(new Size(x, height));
    }

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        if (_isChecked is null || !Reactive.Untracked(_isChecked) || !Divider.IsVisible)
            return;
        Theme theme = context.Theme;
        ColorToken fill = IsEffectivelyEnabled ? FluentColors.AccentButtonBackground : FluentColors.AccentButtonBackgroundDisabled;
        context.FillRect(Divider.Bounds, theme.Get(fill));
    }

    private void OnKeyDown(KeyEventArgs e)
    {
        if ((e.Target != PrimaryButton && e.Target != SecondaryButton) || !SecondaryButton.IsEffectivelyEnabled)
            return;
        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        NamedKey key = e.Key.Named;
        if ((key == NamedKey.F4 && mods == KeyModifiers.None) || (key == NamedKey.ArrowDown && mods == KeyModifiers.Alt))
        {
            OpenSecondary();
            e.Handled = true;
        }
    }

    private void OpenSecondary()
    {
        if (!SecondaryButton.IsEffectivelyEnabled)
            return;
        if (MenuBehaviour.FlyoutOf(SecondaryButton) is { } menu)
            menu.Open();
        else
            FlyoutBehaviour.Of(SecondaryButton)?.Open();
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A standard push button with a trailing chevron that opens a menu: WinUI's <c>DropDownButton</c>.
    /// </summary>
    /// <param name="label">The button's label: a text, or any content (<c>Slot(() =&gt; ...)</c>).</param>
    /// <param name="items">The menu's entries.</param>
    /// <remarks><inheritdoc cref="DropDownButton(ContentSlot, IconSlot?, MenuEntry[])" path="/remarks"/></remarks>
    public static StackLayout DropDownButton(ContentSlot label, params MenuEntry[] items) => DropDownButton(label, null, items);

    /// <summary>
    /// A standard push button with an optional 16 px leading icon, a label and a trailing 12 px chevron that opens a
    /// menu: WinUI's <c>DropDownButton</c>.
    /// </summary>
    /// <param name="label">The button's label: a text, or any content (<c>Slot(() =&gt; ...)</c>).</param>
    /// <param name="icon">An optional 16 px icon before the label.</param>
    /// <param name="items">The menu's entries.</param>
    /// <remarks>
    /// Uses <see cref="ButtonStyles.Standard"/> around a row of the optional icon, the label and <see cref="Glyphs.ChevronDown"/>
    /// spaced 8 px apart, with the menu attached via <see cref="Modifiers.MenuFlyout{T}(T, MenuEntry[])"/>. Accessibility:
    /// role button, named from the label, with menu popup and expand/collapse semantics.
    /// </remarks>
    public static StackLayout DropDownButton(ContentSlot label, IconSlot? icon, params MenuEntry[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return CreateDropDown(label, icon).MenuFlyout(items);
    }

    /// <summary>
    /// A drop-down button whose menu's entries are made each time it opens, otherwise as
    /// <see cref="DropDownButton(ContentSlot, IconSlot?, MenuEntry[])"/>.
    /// </summary>
    /// <param name="label">The button's label: a text, or any content (<c>Slot(() =&gt; ...)</c>).</param>
    /// <param name="items">Makes the menu's entries when it opens.</param>
    /// <param name="icon">An optional 16 px icon before the label.</param>
    public static StackLayout DropDownButton(ContentSlot label, Func<MenuEntry[]> items, IconSlot? icon = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        return CreateDropDown(label, icon).MenuFlyout(items);
    }

    private static StackLayout CreateDropDown(ContentSlot label, IconSlot? icon)
    {
        ArgumentNullException.ThrowIfNull(label);
        var row = new RowLayout();
        if (icon is not null)
            row.Add(Icon(icon).Width(SplitButtonStyles.DropDownIconSize).Height(SplitButtonStyles.DropDownIconSize));
        row.Add(label.ToNode());
        row.Add(Icon(Glyphs.ChevronDown).Width(SplitButtonStyles.ChevronSize).Height(SplitButtonStyles.ChevronSize));
        row.Gap(SplitButtonStyles.DropDownSpacing).AlignItems(Align.Baseline); // The icon and chevron centred on the label's letters; the button centres the row.

        StackLayout button = Stack(row)
            .AlignItems(Align.Center)
            .Style(ButtonStyles.Standard);
        NameContent(button, label);
        return button;
    }

    /// <summary>
    /// A split button whose primary half runs <paramref name="onClick"/> and whose secondary chevron half opens a menu:
    /// WinUI's <c>SplitButton</c>.
    /// </summary>
    /// <param name="label">The primary button's label: a text, or any content, such as the colour it applies (<c>Slot(() =&gt; ...)</c>).</param>
    /// <param name="onClick">Called when the primary half is clicked.</param>
    /// <param name="items">The menu entries opened by the secondary half.</param>
    /// <remarks><inheritdoc cref="SplitButtonNode" path="/remarks"/></remarks>
    public static SplitButtonNode SplitButton(ContentSlot label, Action onClick, params MenuEntry[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return CreateSplit(label, onClick, CreateSplitSecondary().MenuFlyout(items));
    }

    /// <summary>
    /// A split button whose menu's entries are made each time it opens (recent files, the applications that open one),
    /// otherwise as <see cref="SplitButton(ContentSlot, Action, MenuEntry[])"/>.
    /// </summary>
    /// <param name="label">The primary button's label: a text, or any content, such as the colour it applies (<c>Slot(() =&gt; ...)</c>).</param>
    /// <param name="onClick">Called when the primary half is clicked.</param>
    /// <param name="items">Makes the menu's entries when the secondary half opens it.</param>
    /// <remarks><inheritdoc cref="SplitButtonNode" path="/remarks"/></remarks>
    public static SplitButtonNode SplitButton(ContentSlot label, Action onClick, Func<MenuEntry[]> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return CreateSplit(label, onClick, CreateSplitSecondary().MenuFlyout(items));
    }

    /// <summary>
    /// A split button whose primary half runs <paramref name="onClick"/> and whose secondary chevron half opens a flyout:
    /// WinUI's <c>SplitButton</c>.
    /// </summary>
    /// <param name="label">The primary button's label: a text, or any content, such as the colour it applies (<c>Slot(() =&gt; ...)</c>).</param>
    /// <param name="onClick">Called when the primary half is clicked.</param>
    /// <param name="flyoutContent">Creates the flyout's content each time the secondary half opens it.</param>
    /// <param name="placement">Where the flyout opens relative to the secondary button; <see cref="FlyoutPlacement.BottomStart"/> by default.</param>
    /// <remarks><inheritdoc cref="SplitButtonNode" path="/remarks"/></remarks>
    public static SplitButtonNode SplitButton(ContentSlot label, Action onClick, Func<Node> flyoutContent, FlyoutPlacement placement = FlyoutPlacement.BottomStart)
    {
        ArgumentNullException.ThrowIfNull(flyoutContent);
        return CreateSplit(label, onClick, CreateSplitSecondary().Flyout(flyoutContent, placement));
    }

    /// <summary>
    /// A toggle split button whose primary half toggles a Boolean value and whose secondary chevron half opens a menu:
    /// WinUI's <c>ToggleSplitButton</c>.
    /// </summary>
    /// <param name="label">The primary button's label: a text, or any content, such as the colour it applies (<c>Slot(() =&gt; ...)</c>).</param>
    /// <param name="isChecked">Reads the checked state; tracked.</param>
    /// <param name="setChecked">Writes the new checked state when the primary half is toggled.</param>
    /// <param name="items">The menu entries opened by the secondary half.</param>
    /// <remarks><inheritdoc cref="SplitButtonNode" path="/remarks"/></remarks>
    public static SplitButtonNode ToggleSplitButton(ContentSlot label, Func<bool> isChecked, Action<bool> setChecked, params MenuEntry[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return CreateToggleSplit(label, isChecked, setChecked, CreateSplitSecondary().MenuFlyout(items));
    }

    /// <summary>
    /// A toggle split button whose menu's entries are made each time it opens, otherwise as
    /// <see cref="ToggleSplitButton(ContentSlot, Func{bool}, Action{bool}, MenuEntry[])"/>.
    /// </summary>
    /// <param name="label">The primary button's label: a text, or any content, such as the colour it applies (<c>Slot(() =&gt; ...)</c>).</param>
    /// <param name="isChecked">Reads the checked state; tracked.</param>
    /// <param name="setChecked">Writes the new checked state when the primary half is toggled.</param>
    /// <param name="items">Makes the menu's entries when the secondary half opens it.</param>
    /// <remarks><inheritdoc cref="SplitButtonNode" path="/remarks"/></remarks>
    public static SplitButtonNode ToggleSplitButton(ContentSlot label, Func<bool> isChecked, Action<bool> setChecked, Func<MenuEntry[]> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return CreateToggleSplit(label, isChecked, setChecked, CreateSplitSecondary().MenuFlyout(items));
    }

    /// <summary>
    /// A toggle split button whose primary half toggles a Boolean value and whose secondary chevron half opens a flyout:
    /// WinUI's <c>ToggleSplitButton</c>.
    /// </summary>
    /// <param name="label">The primary button's label: a text, or any content, such as the colour it applies (<c>Slot(() =&gt; ...)</c>).</param>
    /// <param name="isChecked">Reads the checked state; tracked.</param>
    /// <param name="setChecked">Writes the new checked state when the primary half is toggled.</param>
    /// <param name="flyoutContent">Creates the flyout's content each time the secondary half opens it.</param>
    /// <param name="placement">Where the flyout opens relative to the secondary button; <see cref="FlyoutPlacement.BottomStart"/> by default.</param>
    /// <remarks><inheritdoc cref="SplitButtonNode" path="/remarks"/></remarks>
    public static SplitButtonNode ToggleSplitButton(ContentSlot label, Func<bool> isChecked, Action<bool> setChecked, Func<Node> flyoutContent,
        FlyoutPlacement placement = FlyoutPlacement.BottomStart)
    {
        ArgumentNullException.ThrowIfNull(flyoutContent);
        return CreateToggleSplit(label, isChecked, setChecked, CreateSplitSecondary().Flyout(flyoutContent, placement));
    }

    private static SplitButtonNode CreateSplit(ContentSlot label, Action onClick, StackLayout secondary)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(onClick);
        StackLayout primary = Stack(label.ToNode())
            .AlignItems(Align.Center)
            .Style(SplitButtonStyles.PrimaryButton)
            .Clickable(onClick);
        NameContent(primary, label);
        StackLayout divider = Stack()
            .Width(SplitButtonStyles.DividerWidth)
            .Style(SplitButtonStyles.Divider)
            .AccessibilityHidden();
        return new SplitButtonNode(primary, divider, secondary.Style(SplitButtonStyles.SecondaryButton), isChecked: null);
    }

    private static SplitButtonNode CreateToggleSplit(ContentSlot label, Func<bool> isChecked, Action<bool> setChecked, StackLayout secondary)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(isChecked);
        ArgumentNullException.ThrowIfNull(setChecked);
        StackLayout primary = CreateTogglePrimary(label, isChecked, setChecked);
        StackLayout divider = Stack()
            .Width(SplitButtonStyles.DividerWidth)
            .Style(() => isChecked() ? SplitButtonStyles.DividerChecked : SplitButtonStyles.Divider)
            .AccessibilityHidden();
        secondary.Style(() => isChecked() ? SplitButtonStyles.SecondaryButtonChecked : SplitButtonStyles.SecondaryButton);
        return new SplitButtonNode(primary, divider, secondary, isChecked);
    }

    private static StackLayout CreateTogglePrimary(ContentSlot label, Func<bool> isChecked, Action<bool> setChecked)
    {
        StackLayout primary = Stack(label.ToNode())
            .AlignItems(Align.Center)
            .Style(() => isChecked() ? SplitButtonStyles.PrimaryButtonChecked : SplitButtonStyles.PrimaryButton)
            .Checkable(isChecked, setChecked, keypad: false)
            .Role(SemanticRole.Button);
        primary.ClicksOnEnter();
        NameContent(primary, label);
        return primary;
    }

    /// <summary>Names a button by the name given with its content; a text, and content without a name, name it by themselves.</summary>
    private static void NameContent(Node button, ContentSlot label)
    {
        if (!label.IsText)
            button.AccessibleName(label);
    }

    private static StackLayout CreateSplitSecondary() =>
        Stack(Icon(Glyphs.ChevronDown).Width(SplitButtonStyles.ChevronSize).Height(SplitButtonStyles.ChevronSize))
            .AlignItems(Align.Center)
            .Width(SplitButtonStyles.SecondaryButtonWidth)
            .Semantics(static s => s.Name(ControlStrings.Current.More));
}
