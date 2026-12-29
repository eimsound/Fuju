using System.Runtime.CompilerServices;
using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Input;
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
/// An entry in a <see cref="CommandBarNode"/> or a command bar flyout: a command button, a toggle button, a separator or
/// content of the application's own. Made by <see cref="FluentUI.AppBarButton(ContentSlot, Action, IconSlot?, Func{bool}?)"/>,
/// <see cref="FluentUI.AppBarToggleButton"/>, <see cref="FluentUI.AppBarSeparator"/> and <see cref="FluentUI.AppBarElement"/>.
/// </summary>
public abstract class CommandBarEntry : IItemEntry
{
    private protected CommandBarEntry()
    {
    }

    /// <summary>Whether the entry is shown, on the bar and in its menu; tracked. <see langword="null"/> for always. Set with <c>.Visible(...)</c>.</summary>
    public Func<bool>? IsVisible { get; internal set; }

    /// <summary>
    /// When the entry leaves a bar too narrow for all of them (WinUI's <c>DynamicOverflowOrder</c>): entries with an order
    /// above zero leave first, from the lowest, those of the same order together; the others (zero) follow from the bar's end.
    /// Set with <c>.OverflowOrder(...)</c>.
    /// </summary>
    public int OverflowOrder { get; internal set; }

    /// <inheritdoc/>
    /// <remarks>
    /// The container is the entry's button on the bar or in the flyout, or the node around content of the application's own.
    /// In a menu, a bar's "More" menu or a flyout's secondary commands, it is the entry's row, made anew each time the menu
    /// opens; the entries that stand for overflowed content of the application's own have containers of their own.
    /// </remarks>
    public Action<Node>? ConfigureContainer { get; set; }

    /// <summary>
    /// The key chord that runs the command, if any. Set with <c>.WithShortcut(...)</c>.
    /// </summary>
    public KeyChord? Shortcut { get; internal set; }

    /// <summary>
    /// The keyboard shortcut's text: the one set with <c>.WithAccelerator(...)</c>, else <see cref="Shortcut"/> as the
    /// system writes it (<c>Ctrl+S</c>, <c>⌘S</c> on Apple systems); <see langword="null"/> for none. A menu shows it at the
    /// end of the command's row, a button in its tooltip after the label.
    /// </summary>
    public string? Accelerator => AcceleratorText ?? (Shortcut is { } chord ? UI.MenuFlyoutItem(string.Empty, static () => { }).WithShortcut(chord).Accelerator : null);

    internal string? AcceleratorText { get; set; }

    internal bool IsShown => IsVisible?.Invoke() ?? true;
}

/// <summary>A primary or secondary command button in a <see cref="CommandBarNode"/>: WinUI's <c>AppBarButton</c>.</summary>
public sealed class AppBarButtonEntry : CommandBarEntry
{
    /// <summary>Creates a command bar button entry.</summary>
    /// <param name="label">The button's label.</param>
    /// <param name="onClick">Called when the button is clicked or invoked from the overflow menu.</param>
    /// <param name="icon">Optional 16 px icon.</param>
    /// <param name="isEnabled">Whether the button is enabled; tracked. <see langword="null"/> for always enabled.</param>
    public AppBarButtonEntry(ContentSlot label, Action onClick, IconSlot? icon = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(onClick);
        LabelContent = label;
        OnClick = onClick;
        IconContent = icon;
        IsEnabled = isEnabled;
    }

    /// <summary>Creates a command bar button entry that opens a menu.</summary>
    /// <param name="label">The button's label.</param>
    /// <param name="menu">Makes the menu's entries each time it opens.</param>
    /// <param name="icon">Optional 16 px icon.</param>
    /// <param name="isEnabled">Whether the button is enabled; tracked. <see langword="null"/> for always enabled.</param>
    [OverloadResolutionPriority(1)] // new AppBarButtonEntry("x", null!) is this form's; a lambda that returns entries is anyway.
    public AppBarButtonEntry(ContentSlot label, Func<MenuEntry[]> menu, IconSlot? icon = null, Func<bool>? isEnabled = null)
        : this(label, static () => { }, icon, isEnabled)
    {
        ArgumentNullException.ThrowIfNull(menu);
        Menu = menu;
    }

    /// <summary>The label's text, or the name given with other content; empty for content without a name. Tracked where the text is.</summary>
    public string Label => LabelContent.Name ?? "";

    /// <summary>What the button shows as its label, on the bar and in a menu. Give content a name, which typing finds in a menu.</summary>
    public ContentSlot LabelContent { get; }

    /// <summary>Makes the entries of the menu the button opens; <see langword="null"/> for a button that runs <see cref="OnClick"/>.</summary>
    public Func<MenuEntry[]>? Menu { get; }

    /// <summary>Called when the button is clicked or invoked.</summary>
    public Action OnClick { get; }

    /// <summary>The icon's path; <see langword="null"/> for none and for an icon that is not a path.</summary>
    public VectorPath? Icon => IconContent?.Path;

    /// <summary>The 16 px icon, if any, on the bar and in a menu.</summary>
    public IconSlot? IconContent { get; }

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
    public AppBarToggleButtonEntry(ContentSlot label, Func<bool> isChecked, Action<bool> setChecked, IconSlot? icon = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(isChecked);
        ArgumentNullException.ThrowIfNull(setChecked);
        LabelContent = label;
        IsChecked = isChecked;
        SetChecked = setChecked;
        IconContent = icon;
        IsEnabled = isEnabled;
    }

    /// <summary>The label's text, or the name given with other content; empty for content without a name. Tracked where the text is.</summary>
    public string Label => LabelContent.Name ?? "";

    /// <summary>What the button shows as its label, on the bar and in a menu. Give content a name, which typing finds in a menu.</summary>
    public ContentSlot LabelContent { get; }

    /// <summary>Reads whether the button is checked; tracked.</summary>
    public Func<bool> IsChecked { get; }

    /// <summary>Writes the new checked state when toggled.</summary>
    public Action<bool> SetChecked { get; }

    /// <summary>The icon's path; <see langword="null"/> for none and for an icon that is not a path.</summary>
    public VectorPath? Icon => IconContent?.Path;

    /// <summary>The 16 px icon, if any, on the bar and in a menu.</summary>
    public IconSlot? IconContent { get; }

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

/// <summary>Content of the application's own among the commands of a <see cref="CommandBarNode"/>: WinUI's <c>AppBarElementContainer</c>.</summary>
public sealed class AppBarElementEntry : CommandBarEntry
{
    internal AppBarElementEntry(Func<Node> content, Func<MenuEntry[]>? overflow)
    {
        Content = content;
        Overflow = overflow;
        if (overflow is null)
            OverflowOrder = int.MaxValue;
    }

    /// <summary>Creates the content, once for each place the entry is shown in.</summary>
    public Func<Node> Content { get; }

    /// <summary>Makes the menu entries that stand for the content while it is overflowed, if any.</summary>
    public Func<MenuEntry[]>? Overflow { get; }
}

/// <summary>
/// An entry at its place in a source: what a <c>For</c> over entries is keyed by. The same entry may be in the source more
/// than once (one separator between every group), so its occurrence counts.
/// </summary>
internal readonly struct CommandSlot(CommandBarEntry entry, int occurrence, bool checks, bool icons) : IEquatable<CommandSlot>
{
    public CommandBarEntry Entry { get; } = entry;

    /// <summary>Whether a menu of the source's entries has a column for check marks.</summary>
    public bool Checks { get; } = checks;

    /// <summary>Whether a menu of the source's entries has a column for icons.</summary>
    public bool Icons { get; } = icons;

    private int Occurrence { get; } = occurrence;

    public static CommandSlot[] Of(CommandBarEntry[] entries)
    {
        bool checks = false, icons = false;
        for (int i = 0; i < entries.Length; i++)
        {
            checks |= entries[i] is AppBarToggleButtonEntry;
            icons |= entries[i] is AppBarButtonEntry { IconContent: not null } or AppBarToggleButtonEntry { IconContent: not null };
        }

        var slots = new CommandSlot[entries.Length];
        for (int i = 0; i < entries.Length; i++)
        {
            int before = 0;
            for (int j = 0; j < i; j++)
            {
                if (ReferenceEquals(entries[j], entries[i]))
                    before++;
            }

            slots[i] = new CommandSlot(entries[i], before, checks, icons);
        }

        return slots;
    }

    /// <summary>Copies a source's entries, each of which must be there.</summary>
    public static CommandBarEntry[] Snapshot(IEnumerable<CommandBarEntry>? source)
    {
        var entries = new List<CommandBarEntry>();
        if (source is not null)
        {
            foreach (CommandBarEntry entry in source)
                entries.Add(entry ?? throw new ArgumentNullException(nameof(source), "A command bar entry cannot be null."));
        }

        return [.. entries];
    }

    /// <summary>
    /// Whether any entry is shown; tracked by what the entries' visibility reads. A separator counts, as in WinUI, whose
    /// overflow button follows the number of secondary commands (CommandBar_Partial.cpp, UpdateTemplateSettings).
    /// </summary>
    public static bool AnyShown(CommandBarEntry[] entries)
    {
        bool any = false;
        for (int i = 0; i < entries.Length; i++)
            any |= entries[i].IsShown;
        return any;
    }

    public bool Equals(CommandSlot other) =>
        ReferenceEquals(Entry, other.Entry) && Occurrence == other.Occurrence && Checks == other.Checks && Icons == other.Icons;

    public override bool Equals(object? obj) => obj is CommandSlot other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(Entry), Occurrence);

    public static bool operator ==(CommandSlot left, CommandSlot right) => left.Equals(right);

    public static bool operator !=(CommandSlot left, CommandSlot right) => !left.Equals(right);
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

    /// <summary>The size of the chevron of a button that opens a menu, in logical pixels (<c>AppBarButtonSubItemChevronFontSize</c>).</summary>
    public const float ChevronSize = 8;

    /// <summary>The gap between a button's content and the chevron of its menu, in logical pixels.</summary>
    public const float ChevronSpacing = 6;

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
/// <para>
/// Commands leave the bar from its end, or by their <see cref="CommandBarEntry.OverflowOrder"/>. A command keeps its button,
/// and so its focus and state, while it is in the source; one that leaves the bar for the menu keeps it too.
/// </para>
/// <para>
/// Keyboard: the arrows towards the start and the end move among the buttons shown, the "More" button included, and stop at
/// the ends; <c>Tab</c> visits each button and content of the application's own. A command's
/// <see cref="CommandBarEntry.Shortcut"/> runs it from anywhere in the bar's window, also from the menu's commands, while
/// the command is shown and enabled.
/// </para>
/// <para>
/// Accessibility: role toolbar with horizontal orientation; visible command buttons are buttons (toggle buttons expose
/// the Toggle pattern, buttons with a menu are menu buttons); the overflow button is named <see cref="ControlStrings.More"/>
/// with menu popup semantics.
/// </para>
/// </remarks>
public sealed partial class CommandBarNode : Layout
{
    // WinUI's CommandBar moves with the left and right keys, without wrapping, and leaves every button a Tab stop
    // (CommandBar_Partial.cpp, ShiftFocusHorizontally): each button is a section of its own.
    private readonly FocusGroup _focus = new() { Orientation = Orientation.Horizontal, HomeAndEnd = false };
    private readonly OverflowRowNode<CommandSlot> _row;
    private int _sections;
    private CommandBarEntry[] _primaryCommands = [];
    private CommandBarEntry[] _secondaryCommands = [];

    internal CommandBarNode(
        Func<IEnumerable<CommandBarEntry>> primaryCommands,
        Func<IEnumerable<CommandBarEntry>>? secondaryCommands,
        Node? content,
        CommandBarLabelPosition labelPosition)
    {
        LabelPosition = labelPosition;

        float buttonMinHeight = labelPosition == CommandBarLabelPosition.Bottom
            ? CommandBarStyles.BottomButtonMinHeight
            : CommandBarStyles.ButtonMinHeight;

        StackLayout overflowButton = UI.Stack(UI.Icon(Glyphs.More).Width(CommandBarStyles.IconSize).Height(CommandBarStyles.IconSize))
            .AlignItems(Align.Center)
            .Width(CommandBarStyles.OverflowButtonWidth)
            .MinHeight(buttonMinHeight)
            .Style(CommandBarStyles.OverflowButton);
        overflowButton.MenuFlyout(BuildOverflowMenu);
        overflowButton.Semantics(static s => s.Name(ControlStrings.Current.More));
        _focus.Add(overflowButton, section: _sections++);

        _row = UI.OverflowRow(
                () => CommandSlot.Of(_primaryCommands = CommandSlot.Snapshot(primaryCommands())),
                static slot => slot,
                slot => CreatePrimaryNode(slot.Entry, labelPosition, buttonMinHeight),
                _ => overflowButton,
                leading: content,
                overflowOrder: static slot => slot.Entry.OverflowOrder,
                isSeparator: static slot => slot.Entry is AppBarSeparatorEntry)
            .Gap(CommandBarStyles.ItemSpacing);
        if (secondaryCommands is not null)
        {
            Effect.Start(() =>
            {
                _secondaryCommands = CommandSlot.Snapshot(secondaryCommands());
                _row.AlwaysShowsButton = CommandSlot.AnyShown(_secondaryCommands);
            });
        }

        AddChild(_row);
        AddChild(UI.For(
            () => Shortcuts(primaryCommands(), secondaryCommands?.Invoke()),
            static slot => slot,
            static slot => CreateShortcut(slot.Entry)));

        this.Style(CommandBarStyles.Bar)
            .MinHeight(labelPosition == CommandBarLabelPosition.Bottom ? CommandBarStyles.BottomLabelMinHeight : CommandBarStyles.MinHeight)
            .Role(SemanticRole.Toolbar)
            .Semantics(static s => s.Orientation(Orientation.Horizontal));
    }

    /// <summary>The overflow "More" button, shown when primary commands overflow or secondary commands are present.</summary>
    public Node OverflowButton => _row.OverflowButton;

    /// <summary>How many primary commands (excluding separators) are currently overflowed into the "More" menu; tracked.</summary>
    public int OverflowCount => _row.OverflowedCount;

    /// <summary>
    /// Whether primary commands that do not fit move into the "More" menu (WinUI's <c>IsDynamicOverflowEnabled</c>);
    /// otherwise they run past the bar's end. True by default.
    /// </summary>
    public bool IsDynamicOverflowEnabled
    {
        get => _row.CanOverflow;
        set => _row.CanOverflow = value;
    }

    /// <summary>Where labels are displayed on primary command buttons.</summary>
    public CommandBarLabelPosition LabelPosition { get; }

    /// <summary>The optional leading content node at the start of the bar.</summary>
    public Node? Content => _row.Leading;

    /// <summary>The primary command entries, as the source last gave them.</summary>
    public ReadOnlySpan<CommandBarEntry> PrimaryCommands => _primaryCommands;

    /// <summary>The secondary command entries, as the source last gave them.</summary>
    public ReadOnlySpan<CommandBarEntry> SecondaryCommands => _secondaryCommands;

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (children.Count == 0)
            return constraints.Constrain(default);
        LayoutChild row = children[0];
        Size size = row.Measure(constraints);
        row.Place(0, 0);
        for (int i = 1; i < children.Count; i++) // The shortcuts, which show nothing.
        {
            LayoutChild shortcut = children[i];
            shortcut.Measure(new Constraints(0, 0, 0, 0));
            shortcut.Place(0, 0);
        }

        return constraints.Constrain(size);
    }

    /// <summary>The commands whose chord the bar registers itself: in the menu or overflowed, they have no button in sight to do it.</summary>
    private static CommandSlot[] Shortcuts(IEnumerable<CommandBarEntry> primary, IEnumerable<CommandBarEntry>? secondary)
    {
        CommandBarEntry[] entries = [.. CommandSlot.Snapshot(primary), .. CommandSlot.Snapshot(secondary)];
        return CommandSlot.Of(Array.FindAll(entries, static e => e is { Shortcut: not null } and (AppBarButtonEntry { Menu: null } or AppBarToggleButtonEntry)));
    }

    /// <summary>A node of no size that runs a command by its chord while the command is shown and enabled.</summary>
    private static StackLayout CreateShortcut(CommandBarEntry entry)
    {
        Action run;
        Func<bool>? isEnabled;
        if (entry is AppBarToggleButtonEntry toggle)
        {
            run = () => toggle.SetChecked(!Reactive.Untracked(toggle.IsChecked));
            isEnabled = toggle.IsEnabled;
        }
        else
        {
            var button = (AppBarButtonEntry)entry;
            run = button.OnClick;
            isEnabled = button.IsEnabled;
        }

        StackLayout node = UI.Stack().Shortcut(entry.Shortcut!.Value, run);
        if (entry.IsVisible is { } isVisible)
            node.Visible(isVisible);
        if (isEnabled is not null)
            node.Enabled(isEnabled);
        return node;
    }

    private Node CreatePrimaryNode(CommandBarEntry entry, CommandBarLabelPosition labelPosition, float buttonMinHeight)
    {
        Node node = entry switch
        {
            AppBarButtonEntry button => CreateButtonNode(button, labelPosition, buttonMinHeight),
            AppBarToggleButtonEntry toggle => CreateToggleButtonNode(toggle, labelPosition, buttonMinHeight),
            AppBarSeparatorEntry => CreateSeparatorNode(),
            AppBarElementEntry element => UI.Stack(element.Content()).AlignItems(Align.Center),
            _ => throw new ArgumentException("Unknown command bar entry type.", nameof(entry)),
        };
        if (entry.IsVisible is { } isVisible)
            node.Visible(isVisible);
        if (entry is AppBarButtonEntry or AppBarToggleButtonEntry)
            _focus.Add(node, section: _sections++);
        entry.ApplyItemContainer(node);
        return node;
    }

    private static StackLayout CreateButtonNode(AppBarButtonEntry entry, CommandBarLabelPosition labelPosition, float buttonMinHeight)
    {
        StackLayout button = CreateCommandSurface(entry, entry.LabelContent, entry.IconContent, labelPosition, buttonMinHeight, entry.Menu is not null)
            .Style(CommandBarStyles.Button);
        if (entry.Menu is { } menu)
        {
            button.MenuFlyout(menu);
            if (entry.Shortcut is { } chord)
                button.Shortcut(chord, MenuBehaviour.FlyoutOf(button)!.Open);
        }
        else
            button.Clickable(entry.OnClick);
        if (entry.IsEnabled is { } isEnabled)
            button.Enabled(isEnabled);
        return button;
    }

    private static StackLayout CreateToggleButtonNode(AppBarToggleButtonEntry entry, CommandBarLabelPosition labelPosition, float buttonMinHeight)
    {
        StackLayout button = CreateCommandSurface(entry, entry.LabelContent, entry.IconContent, labelPosition, buttonMinHeight)
            .Style(() => entry.IsChecked() ? CommandBarStyles.CheckedButton : CommandBarStyles.Button)
            .Checkable(entry.IsChecked, entry.SetChecked, keypad: false);
        button.ClicksOnEnter();
        button.Role(SemanticRole.Button);
        if (entry.IsEnabled is { } isEnabled)
            button.Enabled(isEnabled);
        return button;
    }

    private static StackLayout CreateCommandSurface(CommandBarEntry entry, ContentSlot label, IconSlot? icon, CommandBarLabelPosition labelPosition, float buttonMinHeight, bool opensMenu = false)
    {
        Node body;
        Insets padding;
        bool collapsedIconOnly = false;

        if (labelPosition == CommandBarLabelPosition.Collapsed && icon is not null)
        {
            body = UI.Icon(icon).Width(CommandBarStyles.IconSize).Height(CommandBarStyles.IconSize);
            padding = CommandBarStyles.CollapsedPadding;
            collapsedIconOnly = true;
        }
        else if (labelPosition == CommandBarLabelPosition.Bottom)
        {
            Node labelNode = label.ToNode(static text => text.MaxLines(1));
            body = icon is not null
                ? UI.Column(UI.Icon(icon).Width(CommandBarStyles.IconSize).Height(CommandBarStyles.IconSize), labelNode)
                    .Gap(CommandBarStyles.BottomIconLabelSpacing)
                    .AlignItems(Align.Center)
                : labelNode;
            padding = CommandBarStyles.BottomLabelPadding;
        }
        else
        {
            Node labelNode = label.ToNode(static text => text.MaxLines(1));
            body = icon is not null
                ? UI.Row(UI.Icon(icon).Width(CommandBarStyles.IconSize).Height(CommandBarStyles.IconSize), labelNode)
                    .Gap(CommandBarStyles.RightIconLabelSpacing)
                    .AlignItems(Align.Baseline) // The icon centred on the label's letters; the button centres the row.
                : labelNode;
            padding = CommandBarStyles.RightLabelPadding;
        }

        if (opensMenu)
        {
            body = UI.Row(body, MenuChevron())
                .Gap(CommandBarStyles.ChevronSpacing)
                .AlignItems(labelPosition == CommandBarLabelPosition.Bottom ? Align.Center : Align.Baseline);
        }

        StackLayout button = UI.Stack(body)
            .AlignItems(Align.Center)
            .Padding(padding)
            .MinHeight(buttonMinHeight);

        // On the button, so that content of the application's own inherits it too.
        if (labelPosition == CommandBarLabelPosition.Bottom)
            button.TextStyle(FluentTextStyles.Caption).MinWidth(CommandBarStyles.BottomLabelMinWidth);
        else
            button.FontSize(14);

        NameCommand(button, entry, label, collapsedIconOnly);

        return button;
    }

    /// <summary>
    /// Names a button by its label where the text inside does not, says its keyboard shortcut, and gives it a tooltip: the
    /// label with the shortcut in parentheses, or the label alone when the button leaves it out.
    /// </summary>
    internal static void NameCommand(Node button, CommandBarEntry entry, ContentSlot label, bool iconOnly)
    {
        if (iconOnly || !label.IsText)
            button.AccessibleName(label);
        if (entry.Accelerator is not null)
        {
            button.Semantics(s => s.KeyboardShortcut(entry.Accelerator));

            // Source: AppBarButtonHelpers.h, UpdateToolTip: a button outside the overflow menu shows "Save (Ctrl+S)", whether
            // its label is in sight or not, unless the application gave it a tooltip.
            button.ToolTip(() => label.IsText
                ? UI.Text(() => $"{label.Name} ({entry.Accelerator})").Wrap()
                : UI.Row(label.ToNode(), UI.Text($"({entry.Accelerator})")).Gap(4).AlignItems(Align.Baseline)); // Ours: about a space.
        }
        else if (iconOnly)
        {
            button.ToolTip(() => label.ToNode(static text => text.Wrap()));
        }
    }

    private static StackLayout CreateSeparatorNode() =>
        UI.Stack(FluentUI.Separator(Orientation.Vertical).Height(CommandBarStyles.SeparatorHeight))
            .AlignItems(Align.Center)
            .Padding(CommandBarStyles.SeparatorPadding);

    /// <summary>The chevron of a button that opens a menu.</summary>
    internal static Node MenuChevron() =>
        UI.Icon(Glyphs.ChevronDown).Width(CommandBarStyles.ChevronSize).Height(CommandBarStyles.ChevronSize);

    private MenuEntry[] BuildOverflowMenu()
    {
        CommandSlot[] overflowed = _row.GetOverflowedItems();
        CommandSlot[] primary = CommandSlot.Of(_primaryCommands);
        var entries = new List<MenuEntry>();
        bool separate = false;
        int next = 0;
        for (int i = 0; i < primary.Length && next < overflowed.Length; i++)
        {
            CommandBarEntry entry = primary[i].Entry;
            if (entry is AppBarSeparatorEntry)
            {
                separate |= entries.Count > 0 && entry.IsShown;
            }
            else if (primary[i] == overflowed[next])
            {
                next++;
                AppendEntry(entries, entry, ref separate);
            }
        }

        separate = entries.Count > 0;
        for (int i = 0; i < _secondaryCommands.Length; i++)
        {
            CommandBarEntry entry = _secondaryCommands[i];
            if (!entry.IsShown)
                continue;
            if (entry is AppBarSeparatorEntry)
                separate |= entries.Count > 0;
            else
                AppendEntry(entries, entry, ref separate);
        }

        return [.. entries];
    }

    /// <summary>Adds what stands for an entry in a menu, after a separator if one is due.</summary>
    private static void AppendEntry(List<MenuEntry> target, CommandBarEntry entry, ref bool separate)
    {
        MenuEntry[]? several = null;
        MenuEntry? one = null;
        if (entry is AppBarElementEntry element)
            several = element.Overflow?.Invoke();
        else
            one = MenuEntryOf(entry);
        if (one is null && several is not { Length: > 0 })
            return;
        if (separate)
            target.Add(UI.MenuFlyoutSeparator());
        separate = false;
        if (one is not null)
            target.Add(one);
        else
            target.AddRange(several!);
    }

    /// <summary>The menu entry of a button or toggle button, showing what it shows.</summary>
    /// <param name="entry">The command.</param>
    /// <param name="isShown">Whether the entry is shown in a menu that keeps hidden ones; one that is not shown is disabled, so that the keys pass it. Tracked.</param>
    internal static MenuEntry MenuEntryOf(CommandBarEntry entry, Func<bool>? isShown = null)
    {
        Func<bool>? isEnabled = (entry as AppBarButtonEntry)?.IsEnabled ?? (entry as AppBarToggleButtonEntry)?.IsEnabled;
        if (isShown is not null)
            isEnabled = isEnabled is { } enabled ? () => isShown() && enabled() : isShown;
        MenuEntry made = entry switch
        {
            AppBarButtonEntry { Menu: { } menu } button => UI.MenuFlyoutSubItem(button.LabelContent, menu, button.IconContent, isEnabled),
            AppBarButtonEntry button => UI.MenuFlyoutItem(button.LabelContent, button.OnClick, button.IconContent, button.AcceleratorText, isEnabled),
            AppBarToggleButtonEntry toggle => UI.ToggleMenuFlyoutItem(toggle.LabelContent, toggle.IsChecked, toggle.SetChecked, toggle.IconContent, toggle.AcceleratorText, isEnabled),
            _ => throw new ArgumentException("Unknown command bar entry type.", nameof(entry)),
        };
        if (entry.Shortcut is { } chord)
            made.WithShortcut(chord);
        made.ConfigureContainer = entry.ConfigureContainer;
        return made;
    }
}

/// <summary>What every entry of a command bar or command bar flyout can be given.</summary>
public static partial class CommandBarEntryModifiers
{
    /// <summary>Shows the entry only while <paramref name="isVisible"/> says so, on the bar and in its menu: WinUI's <c>Visibility</c> of a command.</summary>
    /// <param name="entry">The entry.</param>
    /// <param name="isVisible">Whether the entry is shown; tracked.</param>
    /// <returns>The entry.</returns>
    public static T Visible<T>(this T entry, Func<bool> isVisible)
        where T : CommandBarEntry
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(isVisible);
        entry.IsVisible = isVisible;
        return entry;
    }

    /// <summary>
    /// Sets when the entry leaves a bar too narrow for all of them: entries with an order leave first, from the lowest,
    /// those of the same order together, then the others from the bar's end. WinUI's <c>DynamicOverflowOrder</c>.
    /// </summary>
    /// <param name="entry">The entry, before it is given to a bar.</param>
    /// <param name="order">The order, or zero for none.</param>
    /// <returns>The entry.</returns>
    public static T OverflowOrder<T>(this T entry, int order)
        where T : CommandBarEntry
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        entry.OverflowOrder = order;
        return entry;
    }

    /// <summary>
    /// Gives a command the key chord that runs it: WinUI's <c>KeyboardAccelerators</c> of a command. Its menu row and its
    /// button's tooltip show it as the system writes shortcuts (<c>Ctrl+S</c>, <c>⌘S</c> on Apple systems).
    /// </summary>
    /// <remarks>
    /// On a command bar the chord runs the command from anywhere in the bar's window while the command is shown and enabled,
    /// wherever it stands: on the bar, overflowed or among the secondary commands; a button with a menu opens it while it is
    /// on the bar. A command bar flyout only shows the chord, as a context menu does: register it with
    /// <see cref="InputModifiers.Shortcut{T}(T, KeyChord, Action)"/> on the node the command belongs to.
    /// </remarks>
    /// <param name="entry">The command, before it is given to a bar.</param>
    /// <param name="chord">The chord; write the system's own modifier as <see cref="KeyModifiers.Primary"/>. The name of a physical key is not shown.</param>
    /// <returns>The entry.</returns>
    public static T WithShortcut<T>(this T entry, KeyChord chord)
        where T : CommandBarEntry
    {
        ArgumentNullException.ThrowIfNull(entry);
        entry.Shortcut = chord;
        return entry;
    }

    /// <summary>
    /// Sets the text shown as a command's keyboard shortcut instead of its chord's, or for keys the application handles
    /// itself: WinUI's <c>KeyboardAcceleratorTextOverride</c>. It registers no shortcut.
    /// </summary>
    /// <param name="entry">The command, before it is given to a bar.</param>
    /// <param name="text">The text, such as <c>"Ctrl+C"</c>.</param>
    /// <returns>The entry.</returns>
    public static T WithAccelerator<T>(this T entry, string text)
        where T : CommandBarEntry
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        entry.AcceleratorText = text;
        return entry;
    }
}

public static partial class FluentModifiers
{
    /// <summary>Sets whether a command bar's primary commands that do not fit move into its "More" menu.</summary>
    [Modifier]
    public static CommandBarNode DynamicOverflow(this CommandBarNode bar, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(bar);
        bar.IsDynamicOverflowEnabled = enabled;
        return bar;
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
    public static AppBarButtonEntry AppBarButton(ContentSlot label, Action onClick, IconSlot? icon = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(onClick);
        return new AppBarButtonEntry(label, onClick, icon, isEnabled);
    }

    /// <summary>
    /// Creates a command button entry that opens a menu below it, or a submenu while the button is overflowed: WinUI's
    /// <c>AppBarButton</c> with a <c>Flyout</c>.
    /// </summary>
    /// <param name="label">The button's label.</param>
    /// <param name="menu">Makes the menu's entries each time it opens.</param>
    /// <param name="icon">Optional 16 px icon.</param>
    /// <param name="isEnabled">Whether the button is enabled; tracked. <see langword="null"/> for always enabled.</param>
    /// <returns>The created <see cref="AppBarButtonEntry"/>.</returns>
    [OverloadResolutionPriority(1)] // AppBarButton("x", null!) is this form's; a lambda that returns entries is anyway.
    public static AppBarButtonEntry AppBarButton(ContentSlot label, Func<MenuEntry[]> menu, IconSlot? icon = null, Func<bool>? isEnabled = null) =>
        new(label, menu, icon, isEnabled);

    /// <summary>
    /// Creates an entry with content of the application's own (a drop-down, a search box, a slider) among the commands:
    /// WinUI's <c>AppBarElementContainer</c>.
    /// </summary>
    /// <param name="content">Creates the content.</param>
    /// <param name="overflow">
    /// Makes the menu entries that stand for the content while it is overflowed. Without them the content leaves the bar
    /// after every other command, and nothing stands for it in the menu.
    /// </param>
    /// <returns>The created <see cref="AppBarElementEntry"/>.</returns>
    public static AppBarElementEntry AppBarElement(Func<Node> content, Func<MenuEntry[]>? overflow = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        return new AppBarElementEntry(content, overflow);
    }

    /// <summary>Creates a toggle command button entry for <see cref="CommandBar(CommandBarEntry[])"/>: WinUI's <c>AppBarToggleButton</c>.</summary>
    /// <param name="label">The button's label.</param>
    /// <param name="isChecked">Reads whether the button is checked; tracked.</param>
    /// <param name="setChecked">Writes the new checked state when toggled.</param>
    /// <param name="icon">Optional 16 px icon.</param>
    /// <param name="isEnabled">Whether the button is enabled; tracked. <see langword="null"/> for always enabled.</param>
    /// <returns>The created <see cref="AppBarToggleButtonEntry"/>.</returns>
    public static AppBarToggleButtonEntry AppBarToggleButton(
        ContentSlot label,
        Func<bool> isChecked,
        Action<bool> setChecked,
        IconSlot? icon = null,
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

        return new CommandBarNode(() => primaryCommands, secondaryCommands is null ? null : () => secondaryCommands, content, labelPosition);
    }

    /// <summary>
    /// A Fluent 2 command toolbar whose commands follow state: WinUI's <c>CommandBar</c> with its observable
    /// <c>PrimaryCommands</c> and <c>SecondaryCommands</c>.
    /// </summary>
    /// <param name="primaryCommands">
    /// The tracked sequence of primary commands. An entry that stays in it keeps its button, so make the entries once and
    /// choose among them here; an entry made anew each time gets a new button.
    /// </param>
    /// <param name="secondaryCommands">The tracked sequence of commands always in the "More" menu, if any.</param>
    /// <param name="content">Optional leading status or title node placed at the start of the bar.</param>
    /// <param name="labelPosition">Where primary command labels appear relative to their icons.</param>
    /// <returns>The created <see cref="CommandBarNode"/>.</returns>
    /// <remarks><inheritdoc cref="CommandBarNode" path="/remarks"/></remarks>
    public static CommandBarNode CommandBar(
        Func<IEnumerable<CommandBarEntry>> primaryCommands,
        Func<IEnumerable<CommandBarEntry>>? secondaryCommands = null,
        Node? content = null,
        CommandBarLabelPosition labelPosition = CommandBarLabelPosition.Right)
    {
        ArgumentNullException.ThrowIfNull(primaryCommands);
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
