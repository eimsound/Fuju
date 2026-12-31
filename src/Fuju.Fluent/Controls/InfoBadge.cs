using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju.Fluent;

/// <summary>The urgency or status of an <see cref="InfoBadgeNode"/>, which picks its background and foreground colours.</summary>
public enum InfoBadgeSeverity : byte
{
    /// <summary>Attention: the theme's accent colour.</summary>
    Attention,

    /// <summary>Informational: solid neutral fill.</summary>
    Informational,

    /// <summary>Success: green.</summary>
    Success,

    /// <summary>Caution: amber.</summary>
    Caution,

    /// <summary>Critical: red.</summary>
    Critical,
}

/// <summary>The looks of <see cref="FluentUI.InfoBadge(InfoBadgeSeverity)"/>, from WinUI's <c>InfoBadge_themeresources.xaml</c>.</summary>
public static class InfoBadgeStyles
{
    private static Style? s_dot, s_value, s_icon;

    /// <summary>The dot badge's diameter, in logical pixels.</summary>
    public const float DotSize = 10;

    /// <summary>The value and icon badges' minimum side length, in logical pixels.</summary>
    public const float PillSize = 16;

    /// <summary>The glyph side length inside an icon badge, in logical pixels.</summary>
    public const float IconGlyphSize = 10;

    /// <summary>Attention badge background: <c>AccentFillColorDefault</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken AttentionBackground = ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight);

    /// <summary>Informational badge background: <c>SystemFillColorSolidNeutral</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken InformationalBackground = ColorToken.DefineAlias(FluentColors.SystemFillColorSolidNeutral, HighContrastRole.WindowText);

    /// <summary>Success badge background: <c>SystemFillColorSuccess</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken SuccessBackground = ColorToken.DefineAlias(FluentColors.SystemFillColorSuccess, HighContrastRole.Highlight);

    /// <summary>Caution badge background: <c>SystemFillColorCaution</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken CautionBackground = ColorToken.DefineAlias(FluentColors.SystemFillColorCaution, HighContrastRole.Highlight);

    /// <summary>Critical badge background: <c>SystemFillColorCritical</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken CriticalBackground = ColorToken.DefineAlias(FluentColors.SystemFillColorCritical, HighContrastRole.Highlight);

    /// <summary>Attention badge foreground: <c>TextOnAccentFillColorPrimary</c>, HighlightText in high contrast.</summary>
    public static readonly ColorToken AttentionForeground = ColorToken.DefineAlias(FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.HighlightText);

    /// <summary>Severity badge foreground for non-attention severities: <c>TextFillColorInverse</c>, HighlightText in high contrast.</summary>
    public static readonly ColorToken SeverityForeground = ColorToken.DefineAlias(FluentColors.TextFillColorInverse, HighContrastRole.HighlightText);

    /// <summary>The background colour token for a severity.</summary>
    public static ColorToken Background(InfoBadgeSeverity severity) => severity switch
    {
        InfoBadgeSeverity.Informational => InformationalBackground,
        InfoBadgeSeverity.Success => SuccessBackground,
        InfoBadgeSeverity.Caution => CautionBackground,
        InfoBadgeSeverity.Critical => CriticalBackground,
        _ => AttentionBackground,
    };

    /// <summary>The foreground colour token for a severity.</summary>
    public static ColorToken Foreground(InfoBadgeSeverity severity) =>
        severity == InfoBadgeSeverity.Attention ? AttentionForeground : SeverityForeground;

    /// <summary>A dot badge: a 10 x 10 pill (radius 5).</summary>
    public static Style Dot => s_dot ??= Freeze(new Style().CornerRadius(5));

    /// <summary>A numeric value badge: pill radius 8, horizontal padding 4, 11 px semibold text.</summary>
    public static Style Value => s_value ??= Freeze(new Style()
        .CornerRadius(8)
        .Padding(new Insets(4, 0))
        .FontSize(11)
        .FontWeight(600)
        .FontFeatures(FontFeatures.TabularFigures));

    /// <summary>An icon badge: a 16 x 16 pill (radius 8).</summary>
    public static Style Icon => s_icon ??= Freeze(new Style().CornerRadius(8));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>
/// A compact status badge: WinUI's <c>InfoBadge</c>, shown as a dot, a numeric value (formatted as <c>"99+"</c> above
/// <see cref="MaximumValue"/>, 99 by default, and hidden below zero), or an icon. Made by <see cref="FluentUI.InfoBadge(InfoBadgeSeverity)"/> and its overloads.
/// </summary>
/// <remarks>Accessibility: role status; numeric badges expose their formatted text as name and value.</remarks>
public sealed partial class InfoBadgeNode : Layout
{
    private readonly Func<int>? _value;
    private int? _staticValue;
    private int _shown;
    private int _maximum = 99;
    private InfoBadgeSeverity _severity;
    private readonly TextNode? _text;

    internal InfoBadgeNode(InfoBadgeSeverity severity)
    {
        _severity = severity;
        this.Width(InfoBadgeStyles.DotSize)
            .Height(InfoBadgeStyles.DotSize)
            .Style(InfoBadgeStyles.Dot)
            .Background(InfoBadgeStyles.Background(severity))
            .Foreground(InfoBadgeStyles.Foreground(severity));
    }

    internal InfoBadgeNode(int value, InfoBadgeSeverity severity)
    {
        _severity = severity;
        _staticValue = value;
        _shown = value;
        _text = UI.Text(FormatValue(value)).MaxLines(1).AccessibilityHidden();
        AddChild(_text);
        this.MinWidth(InfoBadgeStyles.PillSize)
            .MinHeight(InfoBadgeStyles.PillSize)
            .Style(InfoBadgeStyles.Value)
            .Background(InfoBadgeStyles.Background(severity))
            .Foreground(InfoBadgeStyles.Foreground(severity));
        IsVisible = value >= 0;
        FollowLocale();
    }

    internal InfoBadgeNode(Func<int> value, InfoBadgeSeverity severity)
    {
        _severity = severity;
        _value = value;
        _text = UI.Text(string.Empty).MaxLines(1).AccessibilityHidden();
        AddChild(_text);
        this.MinWidth(InfoBadgeStyles.PillSize)
            .MinHeight(InfoBadgeStyles.PillSize)
            .Style(InfoBadgeStyles.Value)
            .Background(InfoBadgeStyles.Background(severity))
            .Foreground(InfoBadgeStyles.Foreground(severity));
        Binding<int>.Start(this, value, static (n, v) => ((InfoBadgeNode)n).OnValueChanged(v));
        FollowLocale();
    }

    private void FollowLocale() =>
        Binding<UiLocale>.Start(this, static () => UiLocale.Current, static (n, _) => ((InfoBadgeNode)n).OnValueChanged(((InfoBadgeNode)n)._shown));

    internal InfoBadgeNode(IconSlot icon, InfoBadgeSeverity severity)
    {
        _severity = severity;
        IconContent = icon;
        AddChild(UI.Icon(icon).Width(InfoBadgeStyles.IconGlyphSize).Height(InfoBadgeStyles.IconGlyphSize));
        this.Width(InfoBadgeStyles.PillSize)
            .Height(InfoBadgeStyles.PillSize)
            .Style(InfoBadgeStyles.Icon)
            .Background(InfoBadgeStyles.Background(severity))
            .Foreground(InfoBadgeStyles.Foreground(severity));
    }

    /// <summary>The severity that picks the badge's colours.</summary>
    public InfoBadgeSeverity Severity
    {
        get => _severity;
        set
        {
            if (value == _severity)
                return;
            _severity = value;
            this.Background(InfoBadgeStyles.Background(value)).Foreground(InfoBadgeStyles.Foreground(value));
        }
    }

    /// <summary>
    /// The numeric value if in value mode, else <see langword="null"/>; tracked when bound to a function. Set it on a
    /// badge made with a number.
    /// </summary>
    /// <exception cref="InvalidOperationException">Set on a dot or icon badge, or one bound to a function.</exception>
    public int? Value
    {
        get => _value is not null ? _value() : _staticValue;
        set
        {
            if (_staticValue is null || value is not { } number)
                throw new InvalidOperationException("Only a badge made with a number takes a new one.");
            _staticValue = number;
            OnValueChanged(number);
        }
    }

    /// <summary>The largest number shown as it is; above it the badge reads this number and a plus. 99 by default.</summary>
    public int MaximumValue
    {
        get => _maximum;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _maximum = value;
            if (_text is not null)
                OnValueChanged(_shown);
        }
    }

    /// <summary>The icon's path if in icon mode with a path, else <see langword="null"/>.</summary>
    public VectorPath? Glyph => IconContent?.Path;

    /// <summary>The icon if in icon mode, else <see langword="null"/>.</summary>
    public IconSlot? IconContent { get; }

    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => SemanticRole.Status;

    /// <inheritdoc/>
    protected override void DescribeSemantics(SemanticsBuilder semantics)
    {
        if (Value is { } value && value >= 0)
        {
            string formatted = FormatValue(value);
            semantics.Name(formatted).Value(formatted);
        }
    }

    private void OnValueChanged(int value)
    {
        _shown = value;
        IsVisible = value >= 0;
        if (_text is not null)
            _text.Content = FormatValue(value);
        InvalidateSemantics();
    }

    private string FormatValue(int value)
    {
        if (value < 0)
            return string.Empty;
        UiLocale locale = IsMounted ? UiLocale.At(this) : UiLocale.Current;
        return value > _maximum ? locale.FormatNumber(_maximum) + "+" : locale.FormatNumber(value);
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (children.Count == 0)
            return constraints.Constrain(default);
        LayoutChild child = children[0];
        Size childSize = child.Measure(new Constraints(0, constraints.MaxWidth, 0, constraints.MaxHeight));
        Size content = constraints.Constrain(childSize);
        child.Place((content.Width - childSize.Width) / 2, (content.Height - childSize.Height) / 2);
        return content;
    }
}

public static partial class FluentUI
{
    /// <summary>A dot info badge: WinUI's <c>InfoBadge</c> in its 10 x 10 dot form.</summary>
    /// <param name="severity">The severity that picks the badge's colour.</param>
    /// <remarks>Accessibility: role status.</remarks>
    public static InfoBadgeNode InfoBadge(InfoBadgeSeverity severity = InfoBadgeSeverity.Attention) =>
        new(severity);

    /// <summary>A numeric info badge showing <paramref name="value"/> (formatted as <c>"99+"</c> above 99, hidden below zero).</summary>
    /// <param name="value">The numeric value to show.</param>
    /// <param name="severity">The severity that picks the badge's colours.</param>
    /// <remarks>Accessibility: role status, with the formatted number as name and value.</remarks>
    public static InfoBadgeNode InfoBadge(int value, InfoBadgeSeverity severity = InfoBadgeSeverity.Attention) =>
        new(value, severity);

    /// <summary>
    /// A numeric info badge bound to a tracked value: automatically hidden while negative and formatted as
    /// <c>"99+"</c> above 99.
    /// </summary>
    /// <param name="value">Reads the numeric value; tracked.</param>
    /// <param name="severity">The severity that picks the badge's colours.</param>
    /// <remarks>Accessibility: role status, with the formatted number as name and value.</remarks>
    public static InfoBadgeNode InfoBadge(Func<int> value, InfoBadgeSeverity severity = InfoBadgeSeverity.Attention)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new InfoBadgeNode(value, severity);
    }

    /// <summary>An icon info badge: a 16 x 16 pill holding a 10 x 10 icon.</summary>
    /// <param name="icon">The icon: a path, an image or content.</param>
    /// <param name="severity">The severity that picks the badge's colours.</param>
    /// <remarks>Accessibility: role status.</remarks>
    public static InfoBadgeNode InfoBadge(IconSlot icon, InfoBadgeSeverity severity = InfoBadgeSeverity.Attention)
    {
        ArgumentNullException.ThrowIfNull(icon);
        return new InfoBadgeNode(icon, severity);
    }
}
