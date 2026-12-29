using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>The visual appearance of a <see cref="FluentUI.Tag(string, VectorPath, Action, TagAppearance)"/> or <see cref="FluentUI.ToggleTag(string, Func{bool}, Action{bool}, VectorPath, TagAppearance)"/>.</summary>
public enum TagAppearance : byte
{
    /// <summary>A softly filled neutral tag with a subtle border.</summary>
    Filled,

    /// <summary>A transparent tag with a subtle outline border.</summary>
    Outline,

    /// <summary>An accent-filled tag with inverse foreground text.</summary>
    Brand,
}

/// <summary>The Fluent 2 looks of <see cref="FluentUI.Tag(string, VectorPath, Action, TagAppearance)"/>, <see cref="FluentUI.ToggleTag(string, Func{bool}, Action{bool}, VectorPath, TagAppearance)"/> and a tag's dismiss button.</summary>
public static class TagStyles
{
    private static Style? s_filled, s_outline, s_brand, s_checked, s_dismiss, s_brandDismiss;

    /// <summary>The tag's minimum height, in logical pixels.</summary>
    public const float MinHeight = 24;

    /// <summary>The leading icon's side length, in logical pixels.</summary>
    public const float IconSize = 12;

    /// <summary>The dismiss button's side length, in logical pixels.</summary>
    public const float DismissButtonSize = 18;

    /// <summary>The dismiss glyph's side length, in logical pixels.</summary>
    public const float DismissGlyphSize = 12;

    /// <summary>The padding inside a tag: 8 horizontal, 3 vertical.</summary>
    public static Insets Padding => new(8, 3);

    /// <summary>Filled tag backgrounds: <c>ControlFillColorSecondary</c> at rest, <c>Default</c> on hover, <c>Tertiary</c> pressed.</summary>
    public static readonly StateTokens FilledBackground = new(
        ColorToken.DefineAlias(FluentColors.ControlFillColorSecondary, HighContrastRole.ButtonFace),
        ColorToken.DefineAlias(FluentColors.ControlFillColorDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlFillColorDisabled, HighContrastRole.ButtonFace));

    /// <summary>Outline tag backgrounds: transparent at rest, subtle fills on hover and pressed.</summary>
    public static readonly StateTokens OutlineBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.ButtonFace),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorDisabled, HighContrastRole.ButtonFace));

    /// <summary>Brand tag backgrounds: the accent fill tokens.</summary>
    public static readonly StateTokens BrandBackground = new(
        ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.AccentFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.AccentFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.AccentFillColorDisabled, HighContrastRole.ButtonFace));

    /// <summary>Neutral tag foregrounds for <see cref="TagAppearance.Filled"/> and <see cref="TagAppearance.Outline"/>.</summary>
    public static readonly StateTokens NeutralForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Brand tag foregrounds for <see cref="TagAppearance.Brand"/>.</summary>
    public static readonly StateTokens BrandForeground = new(
        ColorToken.DefineAlias(FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextOnAccentFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextOnAccentFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Neutral tag borders: <c>ControlStrokeColorDefault</c> in light and dark.</summary>
    public static readonly StateTokens NeutralBorder = new(
        ColorToken.DefineAlias(FluentColors.ControlStrokeColorDefault, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.ControlStrokeColorDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlStrokeColorDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlStrokeColorDefault, HighContrastRole.GrayText));

    /// <summary>Brand tag borders: <c>ControlStrokeColorOnAccentDefault</c> in light and dark.</summary>
    public static readonly StateTokens BrandBorder = new(
        ColorToken.DefineAlias(FluentColors.ControlStrokeColorOnAccentDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlStrokeColorOnAccentDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlStrokeColorOnAccentDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlStrokeColorOnAccentDisabled, HighContrastRole.GrayText));

    /// <summary>Dismiss button backgrounds: subtle fills.</summary>
    public static readonly StateTokens DismissBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorDisabled, HighContrastRole.Transparent));

    /// <summary>Dismiss button glyph colours on neutral tags.</summary>
    public static readonly StateTokens DismissForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>The filled tag style.</summary>
    public static Style Filled => s_filled ??= BuildTag(FilledBackground, NeutralForeground, NeutralBorder, insideBorder: true);

    /// <summary>The outline tag style.</summary>
    public static Style Outline => s_outline ??= BuildTag(OutlineBackground, NeutralForeground, NeutralBorder, insideBorder: true);

    /// <summary>The brand tag style.</summary>
    public static Style Brand => s_brand ??= BuildTag(BrandBackground, BrandForeground, BrandBorder, insideBorder: false);

    /// <summary>The checked <see cref="FluentUI.ToggleTag(string, Func{bool}, Action{bool}, VectorPath, TagAppearance)"/> style, matching <see cref="ButtonStyles.Accent"/>.</summary>
    public static Style Checked => s_checked ??= Freeze(new Style()
        .Background(FluentColors.AccentButtonBackground)
        .Foreground(FluentColors.AccentButtonForeground)
        .Border(1, FluentStrokes.AccentButtonBorder)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .BackgroundInsideBorder(false)
        .Padding(Padding)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s
            .Background(FluentColors.AccentButtonBackgroundPointerOver)
            .Foreground(FluentColors.AccentButtonForegroundPointerOver)
            .BorderColor(FluentStrokes.AccentButtonBorderPointerOver))
        .Pressed(static s => s
            .Background(FluentColors.AccentButtonBackgroundPressed)
            .Foreground(FluentColors.AccentButtonForegroundPressed)
            .BorderColor(FluentStrokes.AccentButtonBorderPressed))
        .Disabled(static s => s
            .Background(FluentColors.AccentButtonBackgroundDisabled)
            .Foreground(FluentColors.AccentButtonForegroundDisabled)
            .BorderColor(FluentStrokes.AccentButtonBorderDisabled))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>The subtle dismiss button style used on filled and outline tags.</summary>
    public static Style DismissButton => s_dismiss ??= BuildDismiss(DismissForeground);

    internal static Style BrandDismissButton => s_brandDismiss ??= BuildDismiss(BrandForeground);

    /// <summary>Returns the tag style for <paramref name="appearance"/>.</summary>
    public static Style For(TagAppearance appearance) => appearance switch
    {
        TagAppearance.Outline => Outline,
        TagAppearance.Brand => Brand,
        _ => Filled,
    };

    private static Style BuildTag(StateTokens background, StateTokens foreground, StateTokens border, bool insideBorder) => Freeze(new Style()
        .Background(background.Rest)
        .Foreground(foreground.Rest)
        .Border(1, border.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .BackgroundInsideBorder(insideBorder)
        .Padding(Padding)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(s => s.Background(background.Hover).Foreground(foreground.Hover).BorderColor(border.Hover))
        .Pressed(s => s.Background(background.Pressed).Foreground(foreground.Pressed).BorderColor(border.Pressed))
        .Disabled(s => s.Background(background.Disabled).Foreground(foreground.Disabled).BorderColor(border.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    private static Style BuildDismiss(StateTokens foreground) => Freeze(new Style()
        .Background(DismissBackground.Rest)
        .Foreground(foreground.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(s => s.Background(DismissBackground.Hover).Foreground(foreground.Hover))
        .Pressed(s => s.Background(DismissBackground.Pressed).Foreground(foreground.Pressed))
        .Disabled(s => s.Background(DismissBackground.Disabled).Foreground(foreground.Disabled))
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
    /// A compact Fluent 2 tag chip with a 12 px label, an optional 12 px leading icon, and an optional dismiss button.
    /// </summary>
    /// <param name="label">The tag's text label.</param>
    /// <param name="icon">An optional leading icon drawn at 12 x 12 logical pixels.</param>
    /// <param name="onDismiss">Called when the dismiss button is clicked; when <see langword="null"/>, no dismiss button is shown.</param>
    /// <param name="appearance">The visual appearance of the tag.</param>
    /// <remarks>
    /// Accessibility: the label text is exposed as a label; when <paramref name="onDismiss"/> is given, the dismiss
    /// button is focusable and exposed as a button named <see cref="ControlStrings.Close"/>.
    /// </remarks>
    public static RowLayout Tag(string label, VectorPath? icon = null, Action? onDismiss = null, TagAppearance appearance = TagAppearance.Filled)
    {
        ArgumentNullException.ThrowIfNull(label);
        return DismissibleTag(TagRow(icon, TagLabel(Text(label))), onDismiss, appearance);
    }

    /// <summary>A tag whose label follows the state it reads, such as the application's language.</summary>
    /// <param name="label">Reads the tag's text label; tracked.</param>
    /// <param name="icon">An optional leading icon drawn at 12 x 12 logical pixels.</param>
    /// <param name="onDismiss">Called when the dismiss button is clicked; when <see langword="null"/>, no dismiss button is shown.</param>
    /// <param name="appearance">The visual appearance of the tag.</param>
    /// <remarks><inheritdoc cref="Tag(string, VectorPath, Action, TagAppearance)" path="/remarks"/></remarks>
    public static RowLayout Tag(Func<string> label, VectorPath? icon = null, Action? onDismiss = null, TagAppearance appearance = TagAppearance.Filled)
    {
        ArgumentNullException.ThrowIfNull(label);
        return DismissibleTag(TagRow(icon, TagLabel(Text(label))), onDismiss, appearance);
    }

    /// <summary>A tag showing any content, such as a picture before its text.</summary>
    /// <param name="content">What the tag shows. Its text is 12 px, as a tag's label.</param>
    /// <param name="onDismiss">Called when the dismiss button is clicked; when <see langword="null"/>, no dismiss button is shown.</param>
    /// <param name="appearance">The visual appearance of the tag.</param>
    /// <remarks>Accessibility: the content is exposed as it is; the dismiss button as for <see cref="Tag(string, VectorPath, Action, TagAppearance)"/>.</remarks>
    public static RowLayout Tag(Node content, Action? onDismiss = null, TagAppearance appearance = TagAppearance.Filled)
    {
        ArgumentNullException.ThrowIfNull(content);
        return DismissibleTag(TagRow(null, content).FontSize(12), onDismiss, appearance);
    }

    private static TextNode TagLabel(TextNode label) => label.FontSize(12).MaxLines(1);

    private static RowLayout TagRow(VectorPath? icon, Node content)
    {
        var row = new RowLayout();
        row.AlignItems(Align.Baseline).Gap(4).MinHeight(TagStyles.MinHeight); // The icon centred on the label's letters.
        if (icon is not null)
            row.Add(Icon(icon).Width(TagStyles.IconSize).Height(TagStyles.IconSize));
        row.Add(content);
        return row;
    }

    private static RowLayout DismissibleTag(RowLayout row, Action? onDismiss, TagAppearance appearance)
    {
        if (onDismiss is not null)
        {
            StackLayout dismiss = Stack(Icon(Glyphs.Clear).Width(TagStyles.DismissGlyphSize).Height(TagStyles.DismissGlyphSize))
                .AlignItems(Align.Center)
                .Width(TagStyles.DismissButtonSize)
                .Height(TagStyles.DismissButtonSize)
                .Style(appearance == TagAppearance.Brand ? TagStyles.BrandDismissButton : TagStyles.DismissButton)
                .Clickable(onDismiss)
                .Semantics(static s => s.Name(ControlStrings.Current.Close));
            dismiss.ContentPadding = default;
            row.Add(dismiss.AlignSelf(Align.Center)); // A button centred in the tag.
        }

        row.Style(TagStyles.For(appearance));
        return row;
    }

    /// <summary>
    /// A toggleable Fluent 2 tag chip bound to a boolean value, transitioning smoothly to the accent look when checked.
    /// </summary>
    /// <param name="label">The tag's text label.</param>
    /// <param name="isChecked">Reads the checked state; tracked.</param>
    /// <param name="setChecked">Writes the new checked state when the user toggles the tag.</param>
    /// <param name="icon">An optional leading icon drawn at 12 x 12 logical pixels.</param>
    /// <param name="appearance">The unchecked visual appearance of the tag.</param>
    /// <remarks>
    /// A click, <c>Space</c> released or <c>Enter</c> toggles it. Accessibility: role button with the Toggle pattern;
    /// name from the label.
    /// </remarks>
    public static RowLayout ToggleTag(string label, Func<bool> isChecked, Action<bool> setChecked, VectorPath? icon = null, TagAppearance appearance = TagAppearance.Filled)
    {
        ArgumentNullException.ThrowIfNull(label);
        return Toggleable(TagRow(icon, TagLabel(Text(label))), isChecked, setChecked, appearance);
    }

    /// <summary>A toggleable tag whose label follows the state it reads.</summary>
    /// <param name="label">Reads the tag's text label; tracked.</param>
    /// <param name="isChecked">Reads the checked state; tracked.</param>
    /// <param name="setChecked">Writes the new checked state when the user toggles the tag.</param>
    /// <param name="icon">An optional leading icon drawn at 12 x 12 logical pixels.</param>
    /// <param name="appearance">The unchecked visual appearance of the tag.</param>
    /// <remarks><inheritdoc cref="ToggleTag(string, Func{bool}, Action{bool}, VectorPath, TagAppearance)" path="/remarks"/></remarks>
    public static RowLayout ToggleTag(Func<string> label, Func<bool> isChecked, Action<bool> setChecked, VectorPath? icon = null, TagAppearance appearance = TagAppearance.Filled)
    {
        ArgumentNullException.ThrowIfNull(label);
        return Toggleable(TagRow(icon, TagLabel(Text(label))), isChecked, setChecked, appearance);
    }

    /// <summary>A toggleable tag showing any content.</summary>
    /// <param name="content">What the tag shows. Its text is 12 px, and names the tag.</param>
    /// <param name="isChecked">Reads the checked state; tracked.</param>
    /// <param name="setChecked">Writes the new checked state when the user toggles the tag.</param>
    /// <param name="appearance">The unchecked visual appearance of the tag.</param>
    /// <remarks><inheritdoc cref="ToggleTag(string, Func{bool}, Action{bool}, VectorPath, TagAppearance)" path="/remarks"/></remarks>
    public static RowLayout ToggleTag(Node content, Func<bool> isChecked, Action<bool> setChecked, TagAppearance appearance = TagAppearance.Filled)
    {
        ArgumentNullException.ThrowIfNull(content);
        return Toggleable(TagRow(null, content).FontSize(12), isChecked, setChecked, appearance);
    }

    private static RowLayout Toggleable(RowLayout row, Func<bool> isChecked, Action<bool> setChecked, TagAppearance appearance)
    {
        ArgumentNullException.ThrowIfNull(isChecked);
        ArgumentNullException.ThrowIfNull(setChecked);
        row.Padding(TagStyles.Padding)
            .WithBorderWidth(1)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Style(() => isChecked() ? TagStyles.Checked : TagStyles.For(appearance))
            .Checkable(isChecked, setChecked, keypad: false);
        row.ClicksOnEnter();
        row.Role(SemanticRole.Button);
        return row;
    }
}
