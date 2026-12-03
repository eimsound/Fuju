using Fuju.Controls;
using System.Runtime.InteropServices;
using Fuju.Accessibility;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>Where labels appear on primary commands inside a <see cref="CommandBarNode"/>.</summary>
public enum CommandBarLabelPosition : byte
{
    /// <summary>Labels appear below each button's icon.</summary>
    Bottom,

    /// <summary>Labels appear beside each button's icon, towards the end edge.</summary>
    Right,

    /// <summary>Labels are hidden on icon buttons (exposed as tooltips and accessible names); text-only buttons keep their label.</summary>
    Collapsed,
}

/// <summary>
/// An entry in a <see cref="CommandBarNode"/>: a command button, a toggle button or a separator.
/// Made by <see cref="FluentUI.AppBarButton"/>, <see cref="FluentUI.AppBarToggleButton"/> and <see cref="FluentUI.AppBarSeparator"/>.
/// </summary>
public abstract class CommandBarEntry
{
    private protected CommandBarEntry()
    {
    }
}

/// <summary>A primary or secondary command button in a <see cref="CommandBarNode"/>: WinUI's <c>AppBarButton</c>.</summary>
public sealed class AppBarButtonEntry : CommandBarEntry
{
    /// <summary>Creates a command bar button entry.</summary>
    /// <param name="label">The button's label.</param>
    /// <param name="onClick">Called when the button is clicked or invoked from the overflow menu.</param>
    /// <param name="icon">Optional 16 px icon.</param>
    /// <param name="isEnabled">Whether the button is enabled; tracked. <see langword="null"/> for always enabled.</param>
    public AppBarButtonEntry(string label, Action onClick, VectorPath? icon = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(onClick);
        Label = label;
        OnClick = onClick;
        Icon = icon;
        IsEnabled = isEnabled;
    }

    /// <summary>The button's label.</summary>
    public string Label { get; }

    /// <summary>Called when the button is clicked or invoked.</summary>
    public Action OnClick { get; }

    /// <summary>The 16 px icon, if any.</summary>
    public VectorPath? Icon { get; }

    /// <summary>Whether the button is enabled; tracked. <see langword="null"/> for always enabled.</summary>
    public Func<bool>? IsEnabled { get; }
}

/// <summary>A checkable toggle button in a <see cref="CommandBarNode"/>: WinUI's <c>AppBarToggleButton</c>.</summary>
public sealed class AppBarToggleButtonEntry : CommandBarEntry
{
    /// <summary>Creates a command bar toggle button entry.</summary>
    /// <param name="label">The button's label.</param>
    /// <param name="isChecked">Reads whether the button is checked; tracked.</param>
    /// <param name="setChecked">Writes the new checked state when toggled.</param>
    /// <param name="icon">Optional 16 px icon.</param>
    /// <param name="isEnabled">Whether the button is enabled; tracked. <see langword="null"/> for always enabled.</param>
    public AppBarToggleButtonEntry(string label, Func<bool> isChecked, Action<bool> setChecked, VectorPath? icon = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(isChecked);
        ArgumentNullException.ThrowIfNull(setChecked);
        Label = label;
        IsChecked = isChecked;
        SetChecked = setChecked;
        Icon = icon;
        IsEnabled = isEnabled;
    }

    /// <summary>The button's label.</summary>
    public string Label { get; }

    /// <summary>Reads whether the button is checked; tracked.</summary>
    public Func<bool> IsChecked { get; }

    /// <summary>Writes the new checked state when toggled.</summary>
    public Action<bool> SetChecked { get; }

    /// <summary>The 16 px icon, if any.</summary>
    public VectorPath? Icon { get; }

    /// <summary>Whether the button is enabled; tracked. <see langword="null"/> for always enabled.</summary>
    public Func<bool>? IsEnabled { get; }
}

/// <summary>A vertical separator between groups of commands in a <see cref="CommandBarNode"/>: WinUI's <c>AppBarSeparator</c>.</summary>
public sealed class AppBarSeparatorEntry : CommandBarEntry
{
    /// <summary>Creates a command bar separator entry.</summary>
    public AppBarSeparatorEntry()
    {
    }
}

/// <summary>The Fluent 2 looks of <see cref="CommandBarNode"/>, from WinUI's <c>CommandBar_themeresources.xaml</c> and <c>AppBarButton_themeresources.xaml</c>.</summary>
public static class CommandBarStyles
{
    private static Style? s_bar;
    private static Style? s_button;
    private static Style? s_checkedButton;

    /// <summary>The bar's minimum height when labels are beside icons or collapsed, in logical pixels.</summary>
    public const float MinHeight = 40;

    /// <summary>The bar's minimum height when labels are placed below icons, in logical pixels.</summary>
    public const float BottomLabelMinHeight = 56;

    /// <summary>The minimum height of buttons in <see cref="CommandBarLabelPosition.Right"/> and <see cref="CommandBarLabelPosition.Collapsed"/> modes, in logical pixels.</summary>
    public const float ButtonMinHeight = 32;

    /// <summary>The minimum height of buttons in <see cref="CommandBarLabelPosition.Bottom"/> mode, in logical pixels.</summary>
    public const float BottomButtonMinHeight = 48;

    /// <summary>The minimum width of buttons in <see cref="CommandBarLabelPosition.Bottom"/> mode, in logical pixels.</summary>
    public const float BottomLabelMinWidth = 48;

    /// <summary>The overflow button's fixed width, in logical pixels.</summary>
    public const float OverflowButtonWidth = 40;

    /// <summary>The icon size inside command bar buttons and the overflow button, in logical pixels.</summary>
    public const float IconSize = 16;

    /// <summary>The horizontal gap between adjacent elements in the command strip, in logical pixels.</summary>
    public const float ItemSpacing = 4;

    /// <summary>The horizontal gap between an icon and its label in <see cref="CommandBarLabelPosition.Right"/> mode, in logical pixels.</summary>
    public const float RightIconLabelSpacing = 8;

    /// <summary>The vertical gap between an icon and its label in <see cref="CommandBarLabelPosition.Bottom"/> mode, in logical pixels.</summary>
    public const float BottomIconLabelSpacing = 2;

    /// <summary>The separator line's height, in logical pixels.</summary>
    public const float SeparatorHeight = 24;

    /// <summary>The separator line's width, in logical pixels.</summary>
    public const float SeparatorWidth = 1;

    /// <summary>Padding inside the command bar container: 4 on every side.</summary>
    public static Insets BarPadding => new(4);

    /// <summary>Padding inside a button when labels are to the end of icons: 10 horizontal, 6 vertical.</summary>
    public static Insets RightLabelPadding => new(10, 6);

    /// <summary>Padding inside a button when labels are below icons: 12 horizontal, 6 vertical.</summary>
    public static Insets BottomLabelPadding => new(12, 6);

    /// <summary>Padding inside an icon-only button when labels are collapsed: 12 horizontal, 8 vertical.</summary>
    public static Insets CollapsedPadding => new(12, 8);

    /// <summary>Horizontal padding around a vertical separator line: 4 on each side.</summary>
    public static Insets SeparatorPadding => new(4, 0);

    /// <summary>Bar background: <c>SubtleFillColorTransparent</c>, transparent in high contrast.</summary>
    public static readonly ColorToken BarBackground =
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent);

    /// <summary>Command button backgrounds: transparent at rest, subtle secondary on hover, subtle tertiary pressed, subtle disabled.</summary>
    public static readonly StateTokens ButtonBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorDisabled, HighContrastRole.Transparent));

    /// <summary>Command button foregrounds: primary at rest/hover, secondary pressed, disabled when disabled.</summary>
    public static readonly StateTokens ButtonForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Checked toggle button backgrounds: accent fills in light and dark, Highlight in high contrast.</summary>
    public static readonly StateTokens CheckedButtonBackground = new(
        ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.AccentFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.AccentFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.AccentFillColorDisabled, HighContrastRole.ButtonFace));

    /// <summary>Checked toggle button foregrounds: inverse text on accent fills.</summary>
    public static readonly StateTokens CheckedButtonForeground = new(
        ColorToken.DefineAlias(FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextOnAccentFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextOnAccentFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>The separator colour: <c>DividerStrokeColorDefault</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken SeparatorFill =
        ColorToken.DefineAlias(FluentColors.DividerStrokeColorDefault, HighContrastRole.WindowText);

    /// <summary>The command bar surface: subtle transparent background, control corner radius and 4 px padding.</summary>
    public static Style Bar => s_bar ??= Freeze(new Style()
        .Background(BarBackground)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Padding(BarPadding));

    /// <summary>A primary command button or unchecked toggle button: subtle fills, 4 px corner radius, 83 ms transition and focus visual.</summary>
    public static Style Button => s_button ??= BuildButton(ButtonBackground, ButtonForeground);

    /// <summary>A checked primary toggle button: accent fill indicator with 83 ms background transition and focus visual.</summary>
    public static Style CheckedButton => s_checkedButton ??= BuildButton(CheckedButtonBackground, CheckedButtonForeground);

    /// <summary>The overflow "More" button: shares the subtle command button look.</summary>
    public static Style OverflowButton => Button;

    private static Style BuildButton(StateTokens background, StateTokens foreground) => Freeze(new Style()
        .Background(background.Rest)
        .Foreground(foreground.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(s => s.Background(background.Hover).Foreground(foreground.Hover))
        .Pressed(s => s.Background(background.Pressed).Foreground(foreground.Pressed))
        .Disabled(s => s.Background(background.Disabled).Foreground(foreground.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>
/// A responsive command toolbar with an optional start-side content slot, primary commands that overflow into a
/// "More" menu when horizontal space runs short, and optional secondary commands in that menu: WinUI's
/// <c>CommandBar</c>. Made by <see cref="FluentUI.CommandBar(CommandBarEntry[], CommandBarEntry[], Node, CommandBarLabelPosition)"/>.
/// </summary>
/// <remarks>
/// Accessibility: role toolbar with horizontal orientation; visible command buttons are buttons (toggle buttons expose
/// the Toggle pattern); the overflow button is named <see cref="ControlStrings.More"/> with menu popup semantics.
/// </remarks>
public sealed partial class CommandBarNode : Layout
{
    private readonly Node? _content;
    private readonly CommandBarEntry[] _primaryCommands;
    private readonly CommandBarEntry[]? _secondaryCommands;
    private readonly Node[] _primaryNodes;
    private readonly StackLayout _overflowButton;
    private readonly CommandBarStrip _strip;
    private int _overflowCount;
    private int _overflowStart;

    internal CommandBarNode(
        CommandBarEntry[] primaryCommands,
        CommandBarEntry[]? secondaryCommands,
        Node? content,
        CommandBarLabelPosition labelPosition)
    {
        _content = content;
        _primaryCommands = primaryCommands;
        _secondaryCommands = secondaryCommands;
        LabelPosition = labelPosition;
        _primaryNodes = new Node[primaryCommands.Length];

        float buttonMinHeight = labelPosition == CommandBarLabelPosition.Bottom
            ? CommandBarStyles.BottomButtonMinHeight
            : CommandBarStyles.ButtonMinHeight;

        _overflowButton = UI.Stack(UI.Icon(Glyphs.More).Width(CommandBarStyles.IconSize).Height(CommandBarStyles.IconSize))
            .AlignItems(Align.Center)
            .Width(CommandBarStyles.OverflowButtonWidth)
            .MinHeight(buttonMinHeight)
            .Style(CommandBarStyles.OverflowButton);
        _overflowButton.MenuFlyout(BuildOverflowMenu);
        _overflowButton.Semantics(static s => s.Name(ControlStrings.Current.More));
        _overflowButton.IsVisible = secondaryCommands is { Length: > 0 };

        var stripChildren = new List<Node>(primaryCommands.Length + 2);
        if (content is not null)
            stripChildren.Add(content);

        for (int i = 0; i < primaryCommands.Length; i++)
        {
            Node node = CreatePrimaryNode(primaryCommands[i], labelPosition, buttonMinHeight);
            _primaryNodes[i] = node;
            stripChildren.Add(node);
        }

        stripChildren.Add(_overflowButton);
        _overflowStart = primaryCommands.Length;

        _strip = new CommandBarStrip(this);
        _strip.ReplaceChildren(CollectionsMarshal.AsSpan(stripChildren));
        AddChild(_strip);

        this.Style(CommandBarStyles.Bar)
            .MinHeight(labelPosition == CommandBarLabelPosition.Bottom ? CommandBarStyles.BottomLabelMinHeight : CommandBarStyles.MinHeight)
            .Role(SemanticRole.Toolbar)
            .Semantics(static s => s.Orientation(Orientation.Horizontal));
    }

    /// <summary>The overflow "More" button, shown when primary commands overflow or secondary commands are present.</summary>
    public Node OverflowButton => _overflowButton;

    /// <summary>How many primary commands (excluding separators) are currently overflowed into the "More" menu; tracked.</summary>
    public int OverflowCount
    {
        get => Get(ref _overflowCount);
        private set => Set(ref _overflowCount, value);
    }

    /// <summary>Where labels are displayed on primary command buttons.</summary>
    public CommandBarLabelPosition LabelPosition { get; }

    /// <summary>The optional leading content node at the start of the bar.</summary>
    public Node? Content => _content;

    /// <summary>The primary command entries.</summary>
    public ReadOnlySpan<CommandBarEntry> PrimaryCommands => _primaryCommands;

    /// <summary>The secondary command entries, if any.</summary>
    public ReadOnlySpan<CommandBarEntry> SecondaryCommands => _secondaryCommands;

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (children.Count == 0)
            return constraints.Constrain(default);
        LayoutChild strip = children[0];
        Size size = strip.Measure(constraints);
        strip.Place(0, 0);
        return constraints.Constrain(size);
    }

    private static Node CreatePrimaryNode(CommandBarEntry entry, CommandBarLabelPosition labelPosition, float buttonMinHeight) => entry switch
    {
        AppBarButtonEntry button => CreateButtonNode(button, labelPosition, buttonMinHeight),
        AppBarToggleButtonEntry toggle => CreateToggleButtonNode(toggle, labelPosition, buttonMinHeight),
        AppBarSeparatorEntry => CreateSeparatorNode(),
        _ => throw new ArgumentException("Unknown command bar entry type.", nameof(entry)),
    };

    private static StackLayout CreateButtonNode(AppBarButtonEntry entry, CommandBarLabelPosition labelPosition, float buttonMinHeight)
    {
        StackLayout button = CreateCommandSurface(entry.Label, entry.Icon, labelPosition, buttonMinHeight)
            .Style(CommandBarStyles.Button)
            .Clickable(entry.OnClick);
        if (entry.IsEnabled is { } isEnabled)
            button.Enabled(isEnabled);
        return button;
    }

    private static StackLayout CreateToggleButtonNode(AppBarToggleButtonEntry entry, CommandBarLabelPosition labelPosition, float buttonMinHeight)
    {
        StackLayout button = CreateCommandSurface(entry.Label, entry.Icon, labelPosition, buttonMinHeight)
            .Style(() => entry.IsChecked() ? CommandBarStyles.CheckedButton : CommandBarStyles.Button)
            .Checkable(entry.IsChecked, entry.SetChecked, keypad: false);
        button.ClicksOnEnter();
        button.Role(SemanticRole.Button);
        if (entry.IsEnabled is { } isEnabled)
            button.Enabled(isEnabled);
        return button;
    }

    private static StackLayout CreateCommandSurface(string label, VectorPath? icon, CommandBarLabelPosition labelPosition, float buttonMinHeight)
    {
        Node body;
        Insets padding;
        bool collapsedIconOnly = labelPosition == CommandBarLabelPosition.Collapsed && icon is not null;

        if (collapsedIconOnly)
        {
            body = UI.Icon(icon!).Width(CommandBarStyles.IconSize).Height(CommandBarStyles.IconSize);
            padding = CommandBarStyles.CollapsedPadding;
        }
        else if (labelPosition == CommandBarLabelPosition.Bottom)
        {
            TextNode labelNode = UI.Text(label).TextStyle(FluentTextStyles.Caption).MaxLines(1);
            body = icon is not null
                ? UI.Column(UI.Icon(icon).Width(CommandBarStyles.IconSize).Height(CommandBarStyles.IconSize), labelNode)
                    .Gap(CommandBarStyles.BottomIconLabelSpacing)
                    .AlignItems(Align.Center)
                : labelNode;
            padding = CommandBarStyles.BottomLabelPadding;
        }
        else
        {
            TextNode labelNode = UI.Text(label).FontSize(14).MaxLines(1);
            body = icon is not null
                ? UI.Row(UI.Icon(icon).Width(CommandBarStyles.IconSize).Height(CommandBarStyles.IconSize), labelNode)
                    .Gap(CommandBarStyles.RightIconLabelSpacing)
                    .AlignItems(Align.Baseline) // The icon centred on the label's letters; the button centres the row.
                : labelNode;
            padding = CommandBarStyles.RightLabelPadding;
        }

        StackLayout button = UI.Stack(body)
            .AlignItems(Align.Center)
            .Padding(padding)
            .MinHeight(buttonMinHeight);

        if (labelPosition == CommandBarLabelPosition.Bottom)
            button.MinWidth(CommandBarStyles.BottomLabelMinWidth);

        if (collapsedIconOnly)
            button.AccessibleName(label).ToolTip(label);

        return button;
    }

    private static StackLayout CreateSeparatorNode() =>
        UI.Stack(FluentUI.Separator(Orientation.Vertical).Height(CommandBarStyles.SeparatorHeight))
            .AlignItems(Align.Center)
            .Padding(CommandBarStyles.SeparatorPadding);

    private MenuEntry[] BuildOverflowMenu()
    {
        var entries = new List<MenuEntry>();
        AppendEntries(entries, _primaryCommands, _overflowStart);

        int primaryAdded = entries.Count;
        if (_secondaryCommands is { Length: > 0 })
        {
            var secondaryEntries = new List<MenuEntry>(_secondaryCommands.Length);
            AppendEntries(secondaryEntries, _secondaryCommands, 0);
            if (primaryAdded > 0 && secondaryEntries.Count > 0)
                entries.Add(UI.MenuFlyoutSeparator());
            entries.AddRange(secondaryEntries);
        }

        return [.. entries];
    }

    private static void AppendEntries(List<MenuEntry> target, CommandBarEntry[] source, int startIndex)
    {
        bool pendingSeparator = false;
        for (int i = startIndex; i < source.Length; i++)
        {
            switch (source[i])
            {
                case AppBarSeparatorEntry:
                    if (target.Count > 0)
                        pendingSeparator = true;
                    break;
                case AppBarButtonEntry button:
                    if (pendingSeparator)
                    {
                        target.Add(UI.MenuFlyoutSeparator());
                        pendingSeparator = false;
                    }

                    target.Add(UI.MenuFlyoutItem(button.Label, button.OnClick, button.Icon, isEnabled: button.IsEnabled));
                    break;
                case AppBarToggleButtonEntry toggle:
                    if (pendingSeparator)
                    {
                        target.Add(UI.MenuFlyoutSeparator());
                        pendingSeparator = false;
                    }

                    target.Add(UI.ToggleMenuFlyoutItem(toggle.Label, toggle.IsChecked, toggle.SetChecked, toggle.Icon, isEnabled: toggle.IsEnabled));
                    break;
            }
        }
    }

    private int CountCommands(int fromIndex, int toIndexExclusive)
    {
        int count = 0;
        for (int i = fromIndex; i < toIndexExclusive; i++)
        {
            if (_primaryCommands[i] is not AppBarSeparatorEntry)
                count++;
        }

        return count;
    }

    /// <summary>
    /// Measures and packs the optional leading content, primary commands and trailing overflow button directly over
    /// all child nodes so overflowing commands expand back seamlessly when width grows.
    /// </summary>
    private sealed class CommandBarStrip(CommandBarNode owner) : Node
    {
        private float[] _widths = [];
        private float[] _heights = [];

        /// <inheritdoc/>
        protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
        {
            float availableWidth = constraints.HasBoundedWidth ? constraints.MaxWidth : float.PositiveInfinity;
            float maxHeight = constraints.MaxHeight;
            bool rtl = pass.IsRightToLeft;
            bool hasSecondary = owner._secondaryCommands is { Length: > 0 };
            float gap = CommandBarStyles.ItemSpacing;
            int primaryCount = owner._primaryNodes.Length;

            float contentWidth = 0;
            float contentHeight = 0;
            if (owner._content is { } content)
            {
                Size contentSize = content.Measure(pass, new Constraints(0, availableWidth, 0, maxHeight));
                contentWidth = contentSize.Width;
                contentHeight = contentSize.Height;
            }

            if (primaryCount == 0)
            {
                owner._overflowStart = 0;
                owner.OverflowCount = 0;

                Size overflowSize = default;
                if (hasSecondary)
                {
                    owner._overflowButton.IsVisible = true;
                    overflowSize = owner._overflowButton.Measure(pass, new Constraints(0, float.PositiveInfinity, 0, maxHeight));
                    if (owner._content is { } leading && contentWidth > MathF.Max(0, availableWidth - overflowSize.Width - gap))
                    {
                        pass.AllowRemeasure();
                        Size shrunk = leading.Measure(pass, new Constraints(0, MathF.Max(0, availableWidth - overflowSize.Width - gap), 0, maxHeight));
                        contentWidth = shrunk.Width;
                        contentHeight = shrunk.Height;
                    }
                }
                else
                {
                    owner._overflowButton.IsVisible = false;
                }

                float minUsed = contentWidth
                    + (owner._content is not null && hasSecondary ? gap : 0)
                    + (hasSecondary ? overflowSize.Width : 0);
                float rowHeight = MathF.Max(contentHeight, overflowSize.Height);
                Size ownEmpty = constraints.Constrain(new Size(minUsed, rowHeight));
                if (owner._content is not null)
                    Place(owner._content, 0, ownEmpty.Width, ownEmpty.Height, padding, rtl);
                if (hasSecondary)
                    Place(owner._overflowButton, MathF.Max(0, ownEmpty.Width - overflowSize.Width), ownEmpty.Width, ownEmpty.Height, padding, rtl);
                return ownEmpty;
            }

            EnsureScratch(primaryCount);

            Size measuredOverflow = default;
            bool overflowMeasured = false;
            if (hasSecondary)
            {
                owner._overflowButton.IsVisible = true;
                measuredOverflow = owner._overflowButton.Measure(pass, new Constraints(0, float.PositiveInfinity, 0, maxHeight));
                overflowMeasured = true;
                if (owner._content is { } leading && contentWidth > MathF.Max(0, availableWidth - measuredOverflow.Width - gap))
                {
                    pass.AllowRemeasure();
                    Size shrunk = leading.Measure(pass, new Constraints(0, MathF.Max(0, availableWidth - measuredOverflow.Width - gap), 0, maxHeight));
                    contentWidth = shrunk.Width;
                    contentHeight = shrunk.Height;
                }
            }

            float prefixWidth = owner._content is not null ? contentWidth + gap : 0;
            int visibleCount = primaryCount;
            bool showOverflow = hasSecondary;

            if (hasSecondary)
            {
                float budget = availableWidth - prefixWidth - gap - measuredOverflow.Width;
                float usedPrimary = 0;
                visibleCount = 0;
                for (int i = 0; i < primaryCount; i++)
                {
                    Node item = owner._primaryNodes[i];
                    item.IsVisible = true;
                    Size s = item.Measure(pass, new Constraints(0, float.PositiveInfinity, 0, maxHeight));
                    _widths[i] = s.Width;
                    _heights[i] = s.Height;
                    float step = (i > 0 ? gap : 0) + s.Width;
                    if (usedPrimary + step <= budget)
                    {
                        usedPrimary += step;
                        visibleCount = i + 1;
                    }
                    else
                    {
                        item.IsVisible = false;
                        for (int j = i + 1; j < primaryCount; j++)
                            owner._primaryNodes[j].IsVisible = false;
                        break;
                    }
                }
            }
            else
            {
                float budgetWithoutOverflow = availableWidth - prefixWidth;
                float totalPrimary = 0;
                int overflowedAt = -1;
                for (int i = 0; i < primaryCount; i++)
                {
                    Node item = owner._primaryNodes[i];
                    item.IsVisible = true;
                    Size s = item.Measure(pass, new Constraints(0, float.PositiveInfinity, 0, maxHeight));
                    _widths[i] = s.Width;
                    _heights[i] = s.Height;
                    totalPrimary += (i > 0 ? gap : 0) + s.Width;
                    if (totalPrimary > budgetWithoutOverflow)
                    {
                        overflowedAt = i;
                        for (int j = i + 1; j < primaryCount; j++)
                            owner._primaryNodes[j].IsVisible = false;
                        break;
                    }
                }

                if (overflowedAt < 0)
                {
                    owner._overflowButton.IsVisible = false;
                    visibleCount = primaryCount;
                    showOverflow = false;
                }
                else
                {
                    owner._overflowButton.IsVisible = true;
                    measuredOverflow = owner._overflowButton.Measure(pass, new Constraints(0, float.PositiveInfinity, 0, maxHeight));
                    overflowMeasured = true;

                    if (owner._content is { } leading && contentWidth > MathF.Max(0, availableWidth - measuredOverflow.Width - gap))
                    {
                        pass.AllowRemeasure();
                        Size shrunk = leading.Measure(pass, new Constraints(0, MathF.Max(0, availableWidth - measuredOverflow.Width - gap), 0, maxHeight));
                        contentWidth = shrunk.Width;
                        contentHeight = shrunk.Height;
                        prefixWidth = contentWidth + gap;
                    }

                    float budgetWithOverflow = availableWidth - prefixWidth - gap - measuredOverflow.Width;
                    float sum = 0;
                    visibleCount = 0;
                    for (int k = 0; k <= overflowedAt; k++)
                    {
                        float step = (k > 0 ? gap : 0) + _widths[k];
                        if (sum + step <= budgetWithOverflow)
                        {
                            sum += step;
                            visibleCount = k + 1;
                        }
                        else
                        {
                            for (int m = k; m <= overflowedAt; m++)
                                owner._primaryNodes[m].IsVisible = false;
                            break;
                        }
                    }

                    showOverflow = true;
                }
            }

            // Avoid leaving a dangling separator immediately before the overflow cutoff.
            if (visibleCount < primaryCount)
            {
                while (visibleCount > 0 && owner._primaryCommands[visibleCount - 1] is AppBarSeparatorEntry)
                {
                    visibleCount--;
                    owner._primaryNodes[visibleCount].IsVisible = false;
                }
            }

            int overflowCommandCount = owner.CountCommands(visibleCount, primaryCount);
            if (!hasSecondary && overflowCommandCount == 0)
            {
                showOverflow = false;
                owner._overflowButton.IsVisible = false;
            }
            else if (showOverflow && !overflowMeasured)
            {
                owner._overflowButton.IsVisible = true;
                measuredOverflow = owner._overflowButton.Measure(pass, new Constraints(0, float.PositiveInfinity, 0, maxHeight));
            }

            owner._overflowStart = visibleCount;
            owner.OverflowCount = overflowCommandCount;

            float primaryWidth = 0;
            float visibleHeight = contentHeight;
            for (int i = 0; i < visibleCount; i++)
            {
                primaryWidth += (i > 0 ? gap : 0) + _widths[i];
                visibleHeight = MathF.Max(visibleHeight, _heights[i]);
            }

            if (showOverflow)
                visibleHeight = MathF.Max(visibleHeight, measuredOverflow.Height);

            float usedWidth = (owner._content is not null ? contentWidth : 0)
                + (owner._content is not null && (visibleCount > 0 || showOverflow) ? gap : 0)
                + primaryWidth
                + (visibleCount > 0 && showOverflow ? gap : 0)
                + (showOverflow ? measuredOverflow.Width : 0);

            Size ownSize = constraints.Constrain(new Size(usedWidth, visibleHeight));
            float flowX = 0;
            if (owner._content is not null)
            {
                Place(owner._content, flowX, ownSize.Width, ownSize.Height, padding, rtl);
                flowX += contentWidth + gap;
            }

            for (int i = 0; i < visibleCount; i++)
            {
                Place(owner._primaryNodes[i], flowX, ownSize.Width, ownSize.Height, padding, rtl);
                flowX += _widths[i] + gap;
            }

            if (showOverflow)
                Place(owner._overflowButton, MathF.Max(0, ownSize.Width - measuredOverflow.Width), ownSize.Width, ownSize.Height, padding, rtl);

            return ownSize;
        }

        private static void Place(Node node, float flowX, float totalWidth, float rowHeight, in Edges padding, bool rtl)
        {
            float x = rtl ? padding.Left + totalWidth - flowX - node.Bounds.Size.Width : padding.Left + flowX;
            float y = padding.Top + ((rowHeight - node.Bounds.Size.Height) / 2);
            node.SetPosition(new Point(x, y));
        }

        private void EnsureScratch(int count)
        {
            if (_widths.Length >= count)
                return;
            int size = Math.Max(count, Math.Max(4, _widths.Length * 2));
            _widths = new float[size];
            _heights = new float[size];
        }
    }
}

public static partial class FluentUI
{
    /// <summary>Creates a command button entry for <see cref="CommandBar(CommandBarEntry[])"/>: WinUI's <c>AppBarButton</c>.</summary>
    /// <param name="label">The button's label.</param>
    /// <param name="onClick">Called when the button is clicked or invoked from the overflow menu.</param>
    /// <param name="icon">Optional 16 px icon.</param>
    /// <param name="isEnabled">Whether the button is enabled; tracked. <see langword="null"/> for always enabled.</param>
    /// <returns>The created <see cref="AppBarButtonEntry"/>.</returns>
    public static AppBarButtonEntry AppBarButton(string label, Action onClick, VectorPath? icon = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(onClick);
        return new AppBarButtonEntry(label, onClick, icon, isEnabled);
    }

    /// <summary>Creates a toggle command button entry for <see cref="CommandBar(CommandBarEntry[])"/>: WinUI's <c>AppBarToggleButton</c>.</summary>
    /// <param name="label">The button's label.</param>
    /// <param name="isChecked">Reads whether the button is checked; tracked.</param>
    /// <param name="setChecked">Writes the new checked state when toggled.</param>
    /// <param name="icon">Optional 16 px icon.</param>
    /// <param name="isEnabled">Whether the button is enabled; tracked. <see langword="null"/> for always enabled.</param>
    /// <returns>The created <see cref="AppBarToggleButtonEntry"/>.</returns>
    public static AppBarToggleButtonEntry AppBarToggleButton(
        string label,
        Func<bool> isChecked,
        Action<bool> setChecked,
        VectorPath? icon = null,
        Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(isChecked);
        ArgumentNullException.ThrowIfNull(setChecked);
        return new AppBarToggleButtonEntry(label, isChecked, setChecked, icon, isEnabled);
    }

    /// <summary>Creates a vertical separator entry for <see cref="CommandBar(CommandBarEntry[])"/>: WinUI's <c>AppBarSeparator</c>.</summary>
    /// <returns>The created <see cref="AppBarSeparatorEntry"/>.</returns>
    public static AppBarSeparatorEntry AppBarSeparator() => new();

    /// <summary>
    /// A Fluent 2 command toolbar: WinUI's <c>CommandBar</c>, with an optional start-side content slot, primary
    /// commands that overflow into a "More" menu when space is constrained, and optional secondary commands.
    /// </summary>
    /// <param name="primaryCommands">The primary command entries shown along the bar and overflowed into the "More" menu when needed.</param>
    /// <param name="secondaryCommands">Optional secondary command entries always shown inside the "More" menu.</param>
    /// <param name="content">Optional leading status or title node placed at the start of the bar.</param>
    /// <param name="labelPosition">Where primary command labels appear relative to their icons.</param>
    /// <returns>The created <see cref="CommandBarNode"/>.</returns>
    /// <remarks><inheritdoc cref="CommandBarNode" path="/remarks"/></remarks>
    public static CommandBarNode CommandBar(
        CommandBarEntry[] primaryCommands,
        CommandBarEntry[]? secondaryCommands = null,
        Node? content = null,
        CommandBarLabelPosition labelPosition = CommandBarLabelPosition.Right)
    {
        ArgumentNullException.ThrowIfNull(primaryCommands);
        for (int i = 0; i < primaryCommands.Length; i++)
            ArgumentNullException.ThrowIfNull(primaryCommands[i]);

        if (secondaryCommands is not null)
        {
            for (int i = 0; i < secondaryCommands.Length; i++)
                ArgumentNullException.ThrowIfNull(secondaryCommands[i]);
        }

        return new CommandBarNode(primaryCommands, secondaryCommands, content, labelPosition);
    }

    /// <summary>
    /// A Fluent 2 command toolbar from a variable list of primary commands: WinUI's <c>CommandBar</c>.
    /// </summary>
    /// <param name="primaryCommands">The primary command entries.</param>
    /// <returns>The created <see cref="CommandBarNode"/>.</returns>
    /// <remarks><inheritdoc cref="CommandBarNode" path="/remarks"/></remarks>
    public static CommandBarNode CommandBar(params CommandBarEntry[] primaryCommands) =>
        CommandBar(primaryCommands, secondaryCommands: null, content: null, labelPosition: CommandBarLabelPosition.Right);
}
