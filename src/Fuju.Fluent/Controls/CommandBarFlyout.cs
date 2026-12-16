using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>Whether a <see cref="CommandBarFlyoutBehaviour"/> opens with its secondary command menu already expanded.</summary>
public enum CommandBarFlyoutShowMode : byte
{
    /// <summary>Opens with both the primary command bar and the secondary command menu visible (when secondary commands exist).</summary>
    Standard,

    /// <summary>Opens collapsed to the primary command bar; clicking the More button or pressing Down reveals secondary commands.</summary>
    Transient,
}

/// <summary>
/// The Fluent 2 looks and geometry of <see cref="CommandBarFlyoutBehaviour"/>, matching WinUI's
/// <c>CommandBarFlyout_themeresources.xaml</c>.
/// </summary>
public static class CommandBarFlyoutStyles
{
    /// <summary>The minimum width of compact primary icon buttons, in logical pixels.</summary>
    public const float PrimaryButtonWidth = 36;

    /// <summary>The height of primary command buttons, in logical pixels.</summary>
    public const float PrimaryButtonHeight = 32;

    /// <summary>The icon size inside primary and secondary command items, in logical pixels.</summary>
    public const float PrimaryIconSize = 16;

    /// <summary>The gap between adjacent primary commands, in logical pixels.</summary>
    public const float PrimaryGap = 2;

    /// <summary>The vertical divider height between groups of primary commands, in logical pixels.</summary>
    public const float SeparatorHeight = 20;

    /// <summary>The minimum width of the expandable secondary command menu, in logical pixels.</summary>
    public const float SecondaryMinWidth = 148;

    /// <summary>Padding around the primary command row: 4 px on every side.</summary>
    public static Insets PrimaryPadding => new(4);

    /// <summary>Vertical padding around the secondary command menu items: 4 px top and bottom.</summary>
    public static Insets SecondaryPadding => new(0, 4);

    /// <summary>The secondary item padding (11, 4, 11, 5), matching <see cref="MenuStyles"/>.</summary>
    public static Insets SecondaryItemPadding => new(11, 4, 11, 5);

    /// <summary>Margin outside each secondary item backplate (4, 2, 4, 2).</summary>
    public static Insets SecondaryItemMargin => new(4, 2, 4, 2);

    /// <summary>The primary row surface background: transparent; parent presenter paints acrylic/flyout fallback.</summary>
    public static readonly ColorToken RowBackground =
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent);

    /// <summary>The divider stroke between primary and secondary sections: <c>DividerStrokeColorDefault</c>.</summary>
    public static readonly ColorToken Divider =
        ColorToken.DefineAlias(FluentColors.DividerStrokeColorDefault, HighContrastRole.WindowText);
}

/// <summary>
/// A WinUI-style <c>CommandBarFlyout</c> attached with <see cref="FluentModifiers.CommandBarFlyout{T}"/> or
/// <see cref="FluentModifiers.CommandBarContextFlyout{T}"/>: a compact row of primary icon/toggle commands above an
/// expandable menu of secondary commands.
/// </summary>
public sealed partial class CommandBarFlyoutBehaviour : ISemanticBehaviour
{
    private readonly Signal<bool> _open = new(false);
    private readonly Signal<bool> _expanded = new(false);
    private readonly Signal<Rect> _at = new(default);
    private readonly CommandBarEntry[] _primary;
    private readonly CommandBarEntry[] _secondary;
    private readonly Scope? _ownerScope;
    private byte _showMode;
    private ColumnLayout? _secondarySection;
    private readonly bool _contextFlyout;

    internal CommandBarFlyoutBehaviour(
        Node target,
        CommandBarEntry[] primaryCommands,
        CommandBarEntry[]? secondaryCommands,
        FlyoutPlacement placement,
        CommandBarFlyoutShowMode showMode,
        bool atPoint)
    {
        ValidateShowMode(showMode);
        Target = target;
        _contextFlyout = atPoint;
        _ownerScope = Scope.Current;
        _primary = [.. primaryCommands];
        _secondary = secondaryCommands is { Length: > 0 } ? [.. secondaryCommands] : [];
        _showMode = (byte)showMode;

        PopupNode popup = null!;
        PopupDirection direction = atPoint ? PopupDirection.Below : placement switch
        {
            FlyoutPlacement.Bottom or FlyoutPlacement.BottomStart => PopupDirection.Below,
            FlyoutPlacement.Start => PopupDirection.Start,
            FlyoutPlacement.End => PopupDirection.End,
            _ => PopupDirection.Above,
        };
        var options = new PopupOptions
        {
            Direction = direction,
            Align = atPoint || placement == FlyoutPlacement.BottomStart ? PopupAlign.Start : PopupAlign.Center,
            Gap = atPoint ? 0 : FlyoutStyles.TargetGap,
            Margin = FlyoutStyles.SurfaceMargin,
            Anchor = atPoint ? null : target,
            AnchorRect = atPoint ? () => _at.Value : null,
            Dismissed = OnDismissed,
            Opened = static host => host.MoveFocus(),
            Backdrop = FlyoutStyles.FlyoutBackdrop,
        };
        popup = UI.ShowPopup(() => _open.Value, () => BuildPopupContent(popup), options);
        Popup = popup;
        popup.Behaviour = this;
        target.AttachFragment(popup);
    }

    /// <summary>The node this command bar flyout is attached to.</summary>
    public Node Target { get; }

    /// <summary>The popup node managing this flyout.</summary>
    public PopupNode Popup { get; }

    /// <summary>Whether the flyout is open; tracked.</summary>
    public bool IsOpen => _open.Value;

    /// <summary>Whether the secondary commands menu is expanded; tracked.</summary>
    public bool IsExpanded => _expanded.Value;

    /// <summary>Whether opening reveals secondary commands immediately (<see cref="CommandBarFlyoutShowMode.Standard"/>) or waits for More/Down (<see cref="CommandBarFlyoutShowMode.Transient"/>).</summary>
    public CommandBarFlyoutShowMode ShowMode
    {
        get => (CommandBarFlyoutShowMode)_showMode;
        set
        {
            ValidateShowMode(value);
            _showMode = (byte)value;
        }
    }

    /// <summary>The primary commands shown in the top bar.</summary>
    public ReadOnlySpan<CommandBarEntry> PrimaryCommands => _primary;

    /// <summary>The secondary commands shown in the expandable menu.</summary>
    public ReadOnlySpan<CommandBarEntry> SecondaryCommands => _secondary;

    /// <summary>Returns the <see cref="CommandBarFlyoutBehaviour"/> attached to <paramref name="node"/>, if any.</summary>
    public static CommandBarFlyoutBehaviour? Of(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        for (Node? n = node.AttachedFragment; n is not null; n = n.AttachedFragment)
        {
            if (n is PopupNode { Behaviour: CommandBarFlyoutBehaviour found })
                return found;
        }

        return null;
    }

    /// <summary>Opens the flyout anchored to <see cref="Target"/>.</summary>
    public void Open()
    {
        _expanded.Value = _secondary.Length > 0 && ShowMode == CommandBarFlyoutShowMode.Standard;
        _open.Value = true;
    }

    /// <summary>Opens the flyout with its anchor corner at <paramref name="point"/> in window coordinates.</summary>
    public void OpenAt(Point point)
    {
        _at.Value = new Rect(point.X, point.Y, 0, 0);
        _expanded.Value = _secondary.Length > 0 && ShowMode == CommandBarFlyoutShowMode.Standard;
        _open.Value = true;
    }

    /// <summary>Closes the flyout.</summary>
    public void Close() => _open.Value = false;

    /// <summary>Expands the secondary commands menu when secondary commands exist.</summary>
    public void Expand()
    {
        if (_secondary.Length == 0)
            return;
        _expanded.Value = true;
        if (_secondarySection is not null)
            _secondarySection.IsVisible = true;
    }

    /// <summary>Collapses the secondary commands menu back to the primary bar.</summary>
    public void Collapse()
    {
        _expanded.Value = false;
        if (_secondarySection is not null)
            _secondarySection.IsVisible = false;
    }

    internal void OnContextRequested(ContextRequestedEventArgs e)
    {
        if (e.Position is { } point)
        {
            OpenAt(point);
        }
        else
        {
            OpenAtTarget();
        }

        e.Handled = true;
    }

    private void OpenAtTarget()
    {
        Rect bounds = Target.BoundsInWindow;
        OpenAt(new Point(Target.IsRightToLeft ? bounds.Right : bounds.X, bounds.Bottom));
    }

    private void OnDismissed()
    {
        _secondarySection = null;
        _open.Value = false;
    }

    private static void ValidateShowMode(CommandBarFlyoutShowMode mode)
    {
        if ((uint)mode > (uint)CommandBarFlyoutShowMode.Transient)
            throw new ArgumentOutOfRangeException(nameof(mode), "Unknown CommandBarFlyoutShowMode value.");
    }

    private void InvokeInOwnerScope(Action action)
    {
        if (_ownerScope is { IsDisposed: false } scope)
            scope.Run(action);
        else
            action();
    }

    private void InvokeAndClose(Action action)
    {
        InvokeInOwnerScope(action);
        Close();
    }

    private Node BuildPopupContent(PopupNode popup)
    {
        var primaryButtons = new List<Node>(_primary.Length + 1);
        var primaryRow = new RowLayout();
        primaryRow.Gap(CommandBarFlyoutStyles.PrimaryGap)
            .Padding(CommandBarFlyoutStyles.PrimaryPadding)
            .AlignItems(Align.Center)
            .Role(SemanticRole.Toolbar);

        for (int i = 0; i < _primary.Length; i++)
        {
            CommandBarEntry entry = _primary[i] ?? throw new ArgumentNullException(nameof(entry), "A command bar entry cannot be null.");
            switch (entry)
            {
                case AppBarButtonEntry button:
                {
                    StackLayout node = CreatePrimaryButton(button);
                    primaryButtons.Add(node);
                    primaryRow.Add(node);
                    break;
                }
                case AppBarToggleButtonEntry toggle:
                {
                    StackLayout node = CreatePrimaryToggleButton(toggle);
                    primaryButtons.Add(node);
                    primaryRow.Add(node);
                    break;
                }
                case AppBarSeparatorEntry:
                    primaryRow.Add(CreatePrimarySeparator());
                    break;
                default:
                    throw new ArgumentException("Unknown command bar entry type.", nameof(entry));
            }
        }

        if (_secondary.Length > 0)
        {
            StackLayout moreButton = UI.Stack(
                    UI.Icon(Glyphs.More)
                        .Width(CommandBarFlyoutStyles.PrimaryIconSize)
                        .Height(CommandBarFlyoutStyles.PrimaryIconSize))
                .AlignItems(Align.Center)
                .Width(CommandBarFlyoutStyles.PrimaryButtonWidth)
                .Height(CommandBarFlyoutStyles.PrimaryButtonHeight)
                .Style(CommandBarStyles.Button)
                .Clickable(() => _expanded.Value = !_expanded.Peek())
                .ClicksOnEnter()
                .ToolTip(static () => UI.Text(static () => ControlStrings.Current.More))
                .Role(SemanticRole.Button)
                .Semantics(new MoreButtonSemantics(this));
            primaryButtons.Add(moreButton);
            primaryRow.Add(moreButton);
        }

        var rootColumn = new ColumnLayout();
        rootColumn.AlignItems(Align.Stretch);
        rootColumn.Add(primaryRow);

        var secondaryButtons = new List<Node>(_secondary.Length);
        ColumnLayout? secondarySection = null;
        if (_secondary.Length > 0)
        {
            bool hasChecks = false;
            bool hasIcons = false;
            for (int i = 0; i < _secondary.Length; i++)
            {
                CommandBarEntry entry = _secondary[i] ?? throw new ArgumentNullException(nameof(entry), "A command bar entry cannot be null.");
                hasChecks |= entry is AppBarToggleButtonEntry;
                hasIcons |= entry is AppBarButtonEntry { Icon: not null } or AppBarToggleButtonEntry { Icon: not null };
            }

            secondarySection = new ColumnLayout();
            secondarySection.AlignItems(Align.Stretch)
                .MinWidth(CommandBarFlyoutStyles.SecondaryMinWidth)
                .Role(SemanticRole.Menu);

            secondarySection.Add(UI.Stack().Height(1).Style(MenuStyles.Separator));

            var itemsColumn = new ColumnLayout();
            itemsColumn.AlignItems(Align.Stretch).Padding(CommandBarFlyoutStyles.SecondaryPadding);
            for (int i = 0; i < _secondary.Length; i++)
            {
                CommandBarEntry entry = _secondary[i];
                switch (entry)
                {
                    case AppBarSeparatorEntry:
                        itemsColumn.Add(UI.Stack(UI.Stack().Height(1).Style(MenuStyles.Separator))
                            .Padding(0, 4, 0, 4)
                            .AlignItems(Align.Stretch));
                        break;
                    case AppBarButtonEntry btn:
                    {
                        RowLayout row = CreateSecondaryRow(btn.Label, btn.Icon, toggle: null, hasChecks, hasIcons);
                        row.Clickable(() => InvokeAndClose(btn.OnClick))
                            .ClicksOnEnter()
                            .Role(SemanticRole.MenuItem);
                        if (btn.IsEnabled is not null)
                            row.Enabled(btn.IsEnabled);
                        secondaryButtons.Add(row);
                        itemsColumn.Add(UI.Stack(row).Padding(CommandBarFlyoutStyles.SecondaryItemMargin).AlignItems(Align.Stretch));
                        break;
                    }
                    case AppBarToggleButtonEntry toggle:
                    {
                        RowLayout row = CreateSecondaryRow(toggle.Label, toggle.Icon, toggle, hasChecks, hasIcons);
                        row.Clickable(() => InvokeAndClose(() => toggle.SetChecked(!Reactive.Untracked(toggle.IsChecked))))
                            .ClicksOnEnter()
                            .Role(SemanticRole.MenuItemCheckBox)
                            .Semantics(s => s.Toggled(toggle.IsChecked()));
                        if (toggle.IsEnabled is not null)
                            row.Enabled(toggle.IsEnabled);
                        secondaryButtons.Add(row);
                        itemsColumn.Add(UI.Stack(row).Padding(CommandBarFlyoutStyles.SecondaryItemMargin).AlignItems(Align.Stretch));
                        break;
                    }
                    default:
                        throw new ArgumentException("Unknown command bar entry type.", nameof(entry));
                }
            }

            secondarySection.Add(itemsColumn);
            secondarySection.IsVisible = _expanded.Peek();
            Effect.Start(() => secondarySection.IsVisible = IsExpanded);
            _secondarySection = secondarySection;
            rootColumn.Add(secondarySection);
        }

        StackLayout surface = UI.Stack(rootColumn).Style(FlyoutStyles.Presenter).Clip();
        surface.OnControlKeyDown(e => OnPopupKey(e, surface, primaryButtons, secondaryButtons, secondarySection));
        surface.EnterFrom(popup);
        return surface;
    }

    private StackLayout CreatePrimaryButton(AppBarButtonEntry entry)
    {
        bool iconOnly = entry.Icon is not null;
        Node body = iconOnly
            ? UI.Icon(entry.Icon!).Width(CommandBarFlyoutStyles.PrimaryIconSize).Height(CommandBarFlyoutStyles.PrimaryIconSize)
            : UI.Text(entry.Label).FontSize(14).MaxLines(1);

        StackLayout button = UI.Stack(body)
            .AlignItems(Align.Center)
            .MinWidth(CommandBarFlyoutStyles.PrimaryButtonWidth)
            .Height(CommandBarFlyoutStyles.PrimaryButtonHeight)
            .Padding(iconOnly ? new Insets(6) : new Insets(10, 6))
            .Style(CommandBarStyles.Button)
            .Clickable(() => InvokeAndClose(entry.OnClick))
            .ClicksOnEnter()
            .Role(SemanticRole.Button);

        if (iconOnly)
            button.AccessibleName(entry.Label).ToolTip(entry.Label);
        if (entry.IsEnabled is not null)
            button.Enabled(entry.IsEnabled);
        return button;
    }

    private StackLayout CreatePrimaryToggleButton(AppBarToggleButtonEntry entry)
    {
        bool iconOnly = entry.Icon is not null;
        Node body = iconOnly
            ? UI.Icon(entry.Icon!).Width(CommandBarFlyoutStyles.PrimaryIconSize).Height(CommandBarFlyoutStyles.PrimaryIconSize)
            : UI.Text(entry.Label).FontSize(14).MaxLines(1);

        StackLayout button = UI.Stack(body)
            .AlignItems(Align.Center)
            .MinWidth(CommandBarFlyoutStyles.PrimaryButtonWidth)
            .Height(CommandBarFlyoutStyles.PrimaryButtonHeight)
            .Padding(iconOnly ? new Insets(6) : new Insets(10, 6))
            .Style(() => entry.IsChecked() ? CommandBarStyles.CheckedButton : CommandBarStyles.Button)
            .Checkable(entry.IsChecked, v => InvokeInOwnerScope(() => entry.SetChecked(v)), keypad: false);
        button.ClicksOnEnter();
        button.Role(SemanticRole.Button);

        if (iconOnly)
            button.AccessibleName(entry.Label).ToolTip(entry.Label);
        if (entry.IsEnabled is not null)
            button.Enabled(entry.IsEnabled);
        return button;
    }

    private static StackLayout CreatePrimarySeparator() =>
        UI.Stack(FluentUI.Separator(Orientation.Vertical).Height(CommandBarFlyoutStyles.SeparatorHeight))
            .AlignItems(Align.Center)
            .Padding(4, 0);

    private static RowLayout CreateSecondaryRow(
        string label,
        VectorPath? icon,
        AppBarToggleButtonEntry? toggle,
        bool checkColumn,
        bool iconColumn)
    {
        var row = new RowLayout();
        row.AlignItems(Align.Baseline) // The check mark and icon centred on the label's letters.
            .Padding(CommandBarFlyoutStyles.SecondaryItemPadding)
            .Style(MenuStyles.Item);

        if (checkColumn)
        {
            Node mark = toggle is not null
                ? UI.Icon(Glyphs.Checkmark).Width(12).Height(12).Opacity(() => toggle.IsChecked() ? 1 : 0)
                : UI.Spacer().Width(12).Height(12);
            row.Add(UI.Stack(mark).Padding(end: 10));
        }

        if (iconColumn)
        {
            Node iconNode = icon is not null
                ? UI.Icon(icon).Width(CommandBarFlyoutStyles.PrimaryIconSize).Height(CommandBarFlyoutStyles.PrimaryIconSize)
                : UI.Spacer().Width(CommandBarFlyoutStyles.PrimaryIconSize).Height(CommandBarFlyoutStyles.PrimaryIconSize);
            row.Add(UI.Stack(iconNode).Padding(end: 12));
        }

        row.Add(UI.Text(label).FontSize(14).MaxLines(1).Grow());
        return row;
    }

    private void OnPopupKey(
        KeyEventArgs e,
        Node surface,
        List<Node> primaryButtons,
        List<Node> secondaryButtons,
        ColumnLayout? secondarySection)
    {
        if (e.Key.Named == NamedKey.Escape)
        {
            Close();
            e.Handled = true;
            return;
        }

        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift)) != 0)
            return;

        Node? target = e.Target as Node;
        int primaryIndex = target is not null ? primaryButtons.IndexOf(target) : -1;
        if (primaryIndex >= 0)
        {
            bool rtl = surface.ResolvedDirection == LayoutDirection.RightToLeft;
            switch (e.Key.Named)
            {
                case NamedKey.ArrowRight:
                    FocusRelative(primaryButtons, primaryIndex, rtl ? -1 : 1);
                    e.Handled = true;
                    break;
                case NamedKey.ArrowLeft:
                    FocusRelative(primaryButtons, primaryIndex, rtl ? 1 : -1);
                    e.Handled = true;
                    break;
                case NamedKey.Home:
                    FocusFirst(primaryButtons);
                    e.Handled = true;
                    break;
                case NamedKey.End:
                    FocusLast(primaryButtons);
                    e.Handled = true;
                    break;
                case NamedKey.ArrowDown:
                    if (_secondary.Length > 0 && secondarySection is not null)
                    {
                        Expand();
                        secondarySection.IsVisible = true;
                        FocusFirst(secondaryButtons);
                        e.Handled = true;
                    }
                    break;
            }

            return;
        }

        int secondaryIndex = target is not null ? secondaryButtons.IndexOf(target) : -1;
        if (secondaryIndex >= 0)
        {
            switch (e.Key.Named)
            {
                case NamedKey.ArrowDown:
                    FocusRelative(secondaryButtons, secondaryIndex, 1);
                    e.Handled = true;
                    break;
                case NamedKey.ArrowUp:
                    if (secondaryIndex == 0 || !FocusPrevious(secondaryButtons, secondaryIndex - 1))
                        FocusFirst(primaryButtons);
                    e.Handled = true;
                    break;
                case NamedKey.Home:
                    FocusFirst(secondaryButtons);
                    e.Handled = true;
                    break;
                case NamedKey.End:
                    FocusLast(secondaryButtons);
                    e.Handled = true;
                    break;
            }
        }
    }

    private static void FocusFirst(List<Node> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (TryFocus(list[i]))
                return;
        }
    }

    private static void FocusLast(List<Node> list)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (TryFocus(list[i]))
                return;
        }
    }

    private static bool FocusPrevious(List<Node> list, int fromIndex)
    {
        for (int i = fromIndex; i >= 0; i--)
        {
            if (TryFocus(list[i]))
                return true;
        }

        return false;
    }

    private static void FocusRelative(List<Node> list, int current, int step)
    {
        int count = list.Count;
        for (int k = 1; k <= count; k++)
        {
            int next = ((current + (k * step)) % count + count) % count;
            if (TryFocus(list[next]))
                return;
        }
    }

    private static bool TryFocus(Node node) => node.IsMounted && node.IsEffectivelyEnabled && node.Focus();

    private sealed class MoreButtonSemantics(CommandBarFlyoutBehaviour owner) : ISemanticBehaviour
    {
        void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
        {
            bool expanded = owner.IsExpanded;
            semantics.Name(ControlStrings.Current.More)
                .Expanded(expanded)
                .Actions(expanded ? SemanticActions.Collapse : SemanticActions.Expand);
        }

        bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
        {
            switch (request.Action)
            {
                case SemanticAction.Expand:
                    owner.Expand();
                    return true;
                case SemanticAction.Collapse:
                    owner.Collapse();
                    return true;
                default:
                    return false;
            }
        }
    }

    // As a menu's (MenuBehaviour): the target of a flyout opened by a click is a menu button; the target of a context
    // flyout keeps its own role and states and offers ShowContextMenu.
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        if (_contextFlyout)
        {
            semantics.Actions(SemanticActions.ShowContextMenu);
            return;
        }

        bool open = IsOpen;
        semantics.Expanded(open).HasPopup(PopupKind.Menu).Actions(open ? SemanticActions.Collapse : SemanticActions.Expand);
        if (open && Popup.Popup is { IsClosed: false, Root: { } root })
            semantics.Controls(root);
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        switch (request.Action)
        {
            case SemanticAction.ShowContextMenu when _contextFlyout:
                OpenAtTarget();
                return true;
            case SemanticAction.Expand when !_contextFlyout:
                Open();
                return true;
            case SemanticAction.Collapse when !_contextFlyout:
                Close();
                return true;
            default:
                return false;
        }
    }
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Attaches a <see cref="CommandBarFlyoutBehaviour"/> to <paramref name="node"/>: clicking opens a compact
    /// toolbar of primary commands above an optional expandable menu of secondary commands.
    /// </summary>
    /// <param name="node">The anchor node.</param>
    /// <param name="primaryCommands">The primary buttons, toggle buttons, or separators in the top row.</param>
    /// <param name="secondaryCommands">Optional secondary commands shown in the expandable menu below the bar.</param>
    /// <param name="placement">Which side of <paramref name="node"/> the flyout opens on.</param>
    /// <param name="showMode">Whether secondary commands open expanded (<see cref="CommandBarFlyoutShowMode.Standard"/>) or collapsed (<see cref="CommandBarFlyoutShowMode.Transient"/>).</param>
    public static T CommandBarFlyout<T>(
        this T node,
        CommandBarEntry[] primaryCommands,
        CommandBarEntry[]? secondaryCommands = null,
        FlyoutPlacement placement = FlyoutPlacement.Top,
        CommandBarFlyoutShowMode showMode = CommandBarFlyoutShowMode.Standard)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(primaryCommands);
        var flyout = new CommandBarFlyoutBehaviour(node, primaryCommands, secondaryCommands, placement, showMode, atPoint: false);
        node.Clickable(flyout.Open);
        node.AddSemanticBehaviour(flyout);
        return node;
    }

    /// <summary>
    /// Attaches a <see cref="CommandBarFlyoutBehaviour"/> as a context flyout on <paramref name="node"/>, opened by a
    /// secondary click, long press, or keyboard context request.
    /// </summary>
    /// <param name="node">The target node.</param>
    /// <param name="primaryCommands">The primary buttons, toggle buttons, or separators in the top row.</param>
    /// <param name="secondaryCommands">Optional secondary commands shown in the expandable menu below the bar.</param>
    /// <param name="showMode">Whether secondary commands open expanded (<see cref="CommandBarFlyoutShowMode.Standard"/>) or collapsed (<see cref="CommandBarFlyoutShowMode.Transient"/>).</param>
    public static T CommandBarContextFlyout<T>(
        this T node,
        CommandBarEntry[] primaryCommands,
        CommandBarEntry[]? secondaryCommands = null,
        CommandBarFlyoutShowMode showMode = CommandBarFlyoutShowMode.Standard)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(primaryCommands);
        var flyout = new CommandBarFlyoutBehaviour(node, primaryCommands, secondaryCommands, FlyoutPlacement.BottomStart, showMode, atPoint: true);
        node.OnContextRequested(flyout.OnContextRequested);
        node.AddSemanticBehaviour(flyout);
        return node;
    }
}
