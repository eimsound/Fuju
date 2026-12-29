using System.Numerics;
using Fuju.Accessibility;
using Fuju.Animation;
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
/// A WinUI-style <c>CommandBarFlyout</c> attached with <see cref="FluentModifiers.CommandBarFlyout{T}(T, CommandBarEntry[], CommandBarEntry[], FlyoutPlacement, CommandBarFlyoutShowMode)"/> or
/// <see cref="FluentModifiers.CommandBarContextFlyout{T}(T, CommandBarEntry[], CommandBarEntry[], CommandBarFlyoutShowMode)"/>: a compact row of primary icon/toggle commands above an
/// expandable menu of secondary commands.
/// </summary>
/// <remarks>
/// The surface, its material and its entrance are the design's (<see cref="Design.Popups"/>), and the secondary commands
/// look as the items of its menus (<see cref="Design.Menus"/>). A command that opens a menu, or content of the
/// application's own, leaves the flyout open.
/// </remarks>
public sealed partial class CommandBarFlyoutBehaviour : ISemanticBehaviour
{
    private readonly Signal<bool> _open = new(false);
    private readonly Signal<bool> _expanded = new(false);
    private readonly Signal<Rect> _at = new(default);
    private readonly Func<IEnumerable<CommandBarEntry>>? _primarySource;
    private readonly Func<IEnumerable<CommandBarEntry>>? _secondarySource;
    private readonly Scope? _ownerScope;
    private CommandBarEntry[] _primary;
    private CommandBarEntry[] _secondary;
    private byte _showMode;
    private readonly bool _contextFlyout;

    internal CommandBarFlyoutBehaviour(
        Node target,
        CommandBarEntry[] primaryCommands,
        CommandBarEntry[]? secondaryCommands,
        FlyoutPlacement placement,
        CommandBarFlyoutShowMode showMode,
        bool atPoint)
        : this(target, CommandSlot.Snapshot(primaryCommands), CommandSlot.Snapshot(secondaryCommands), null, null, placement, showMode, atPoint)
    {
    }

    internal CommandBarFlyoutBehaviour(
        Node target,
        Func<IEnumerable<CommandBarEntry>> primaryCommands,
        Func<IEnumerable<CommandBarEntry>>? secondaryCommands,
        FlyoutPlacement placement,
        CommandBarFlyoutShowMode showMode,
        bool atPoint)
        : this(target, [], [], primaryCommands, secondaryCommands, placement, showMode, atPoint)
    {
    }

    private CommandBarFlyoutBehaviour(
        Node target,
        CommandBarEntry[] primary,
        CommandBarEntry[] secondary,
        Func<IEnumerable<CommandBarEntry>>? primarySource,
        Func<IEnumerable<CommandBarEntry>>? secondarySource,
        FlyoutPlacement placement,
        CommandBarFlyoutShowMode showMode,
        bool atPoint)
    {
        ValidateShowMode(showMode);
        Target = target;
        _contextFlyout = atPoint;
        _ownerScope = Scope.Current;
        _primary = primary;
        _secondary = secondary;
        _primarySource = primarySource;
        _secondarySource = secondarySource;
        _showMode = (byte)showMode;

        PopupNode popup = null!;
        PopupPresenter look = AppTheme.Design.Popups;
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
            Gap = atPoint ? 0 : look.TargetGap,
            Margin = look.ShadowMargin,
            Anchor = atPoint ? null : target,
            AnchorRect = atPoint ? () => _at.Value : null,
            Dismissed = OnDismissed,
            Opened = static host => host.MoveFocus(),
            Backdrop = look.FlyoutBackdrop,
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

    /// <summary>The primary commands shown in the top bar, as their source last gave them (when the flyout opened, for a tracked one).</summary>
    public ReadOnlySpan<CommandBarEntry> PrimaryCommands => _primary;

    /// <summary>The secondary commands shown in the expandable menu, as their source last gave them.</summary>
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
        _expanded.Value = ShowMode == CommandBarFlyoutShowMode.Standard && Reactive.Untracked(HasSecondary);
        _open.Value = true;
    }

    /// <summary>Opens the flyout with its anchor corner at <paramref name="point"/> in window coordinates.</summary>
    public void OpenAt(Point point)
    {
        _at.Value = new Rect(point.X, point.Y, 0, 0);
        _expanded.Value = ShowMode == CommandBarFlyoutShowMode.Standard && Reactive.Untracked(HasSecondary);
        _open.Value = true;
    }

    /// <summary>Closes the flyout.</summary>
    public void Close() => _open.Value = false;

    /// <summary>Expands the secondary commands menu when secondary commands exist.</summary>
    public void Expand()
    {
        if (Reactive.Untracked(HasSecondary))
            _expanded.Value = true;
    }

    /// <summary>Collapses the secondary commands menu back to the primary bar.</summary>
    public void Collapse() => _expanded.Value = false;

    /// <summary>Whether any secondary command is shown; tracked.</summary>
    private bool HasSecondary() =>
        CommandSlot.AnyShown(_secondarySource is { } source ? CommandSlot.Snapshot(source()) : _secondary);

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

    private void OnDismissed() => _open.Value = false;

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
        // The command buttons the keyboard moves among, in the order they were made; their order on screen is the tree's.
        var primaryButtons = new List<Node>(_primary.Length + 1);
        var primaryRow = new RowLayout();
        primaryRow.Gap(CommandBarFlyoutStyles.PrimaryGap)
            .Padding(CommandBarFlyoutStyles.PrimaryPadding)
            .AlignItems(Align.Center)
            .Role(SemanticRole.Toolbar);
        AddEntries(primaryRow.Add, _primary, _primarySource, entries => _primary = entries, slot => CreatePrimary(slot.Entry, primaryButtons));

        var rootColumn = new ColumnLayout();
        rootColumn.AlignItems(Align.Stretch);
        rootColumn.Add(primaryRow);

        var secondaryButtons = new List<Node>(_secondary.Length);
        CommandBarFlyoutSection? section = null;
        if (_secondary.Length > 0 || _secondarySource is not null)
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
                .Semantics(new MoreButtonSemantics(this))
                .Visible(HasSecondary);
            primaryButtons.Add(moreButton);
            primaryRow.Add(moreButton);

            var items = new ColumnLayout();
            items.AlignItems(Align.Stretch).Padding(CommandBarFlyoutStyles.SecondaryPadding);
            MenuPresenter menus = AppTheme.Design.Menus;
            AddEntries(items.Add, _secondary, _secondarySource, entries => _secondary = entries, slot => CreateSecondary(slot, menus, secondaryButtons));
            section = new CommandBarFlyoutSection(UI.Stack().Height(1).Style(MenuStyles.Separator), items, () => IsExpanded && HasSecondary());
            section.MinWidth(CommandBarFlyoutStyles.SecondaryMinWidth).Role(SemanticRole.Menu);
            rootColumn.Add(section);
        }

        PopupPresenter look = AppTheme.Design.Popups;
        StackLayout surface = UI.Stack(rootColumn).Style(look.Surface).Clip();
        surface.OnControlKeyDown(e => OnPopupKey(
            e, surface, InTreeOrder(primaryRow, primaryButtons), section is null ? [] : InTreeOrder(section, secondaryButtons), section));
        return look.AnimateFlyout(surface, popup);
    }

    /// <summary>Adds the nodes of a fixed list of entries, or a <c>For</c> over a tracked one.</summary>
    private static void AddEntries(Action<Node> add, CommandBarEntry[] entries, Func<IEnumerable<CommandBarEntry>>? source,
        Action<CommandBarEntry[]> changed, Func<CommandSlot, Node> create)
    {
        if (source is not null)
        {
            add(UI.For(
                () =>
                {
                    CommandBarEntry[] now = CommandSlot.Snapshot(source());
                    changed(now);
                    return CommandSlot.Of(now);
                },
                static slot => slot,
                create));
            return;
        }

        CommandSlot[] slots = CommandSlot.Of(entries);
        for (int i = 0; i < slots.Length; i++)
            add(create(slots[i]));
    }

    private Node CreatePrimary(CommandBarEntry entry, List<Node> buttons)
    {
        Node node;
        switch (entry)
        {
            case AppBarButtonEntry button:
                buttons.Add(node = CreatePrimaryButton(button));
                break;
            case AppBarToggleButtonEntry toggle:
                buttons.Add(node = CreatePrimaryToggleButton(toggle));
                break;
            case AppBarSeparatorEntry:
                node = CreatePrimarySeparator();
                break;
            case AppBarElementEntry element:
                node = UI.Stack(element.Content()).AlignItems(Align.Center);
                break;
            default:
                throw new ArgumentException("Unknown command bar entry type.", nameof(entry));
        }

        if (entry.IsVisible is { } isVisible)
            node.Visible(isVisible);
        entry.ApplyItemContainer(node);
        return node;
    }

    private Node CreateSecondary(CommandSlot slot, MenuPresenter menus, List<Node> buttons)
    {
        CommandBarEntry entry = slot.Entry;
        Node node, container;
        switch (entry)
        {
            case AppBarSeparatorEntry:
                node = container = menus.Separator();
                break;
            case AppBarElementEntry element:
                node = container = UI.Stack(element.Content()).Padding(CommandBarFlyoutStyles.SecondaryItemMargin).AlignItems(Align.Stretch);
                break;
            default:
            {
                MenuFlyoutItemNodes nodes = menus.Item(CommandBarNode.MenuEntryOf(entry), slot.Checks, slot.Icons);
                Node row = nodes.Row;
                node = nodes.Outer;
                Func<bool>? isEnabled;
                if (entry is AppBarToggleButtonEntry toggle)
                {
                    row.Clickable(() => InvokeAndClose(() => toggle.SetChecked(!Reactive.Untracked(toggle.IsChecked))))
                        .Role(SemanticRole.MenuItemCheckBox)
                        .Semantics(s => s.Toggled(toggle.IsChecked()));
                    isEnabled = toggle.IsEnabled;
                }
                else
                {
                    var button = (AppBarButtonEntry)entry;
                    if (button.Menu is { } menu)
                        row.MenuFlyout(menu);
                    else
                        row.Clickable(() => InvokeAndClose(button.OnClick));
                    row.Role(SemanticRole.MenuItem);
                    isEnabled = button.IsEnabled;
                }

                row.ClicksOnEnter();
                if (isEnabled is not null)
                    row.Enabled(isEnabled);
                buttons.Add(container = row);
                break;
            }
        }

        if (entry.IsVisible is { } isVisible)
            node.Visible(isVisible);
        entry.ApplyItemContainer(container);
        return node;
    }

    /// <summary>Those of <paramref name="nodes"/> that are under <paramref name="root"/>, in its order.</summary>
    private static List<Node> InTreeOrder(Node root, List<Node> nodes)
    {
        var ordered = new List<Node>(nodes.Count);
        Visit(root);
        return ordered;

        void Visit(Node node)
        {
            if (nodes.Contains(node))
            {
                ordered.Add(node);
                return;
            }

            ReadOnlySpan<Node> children = node.Children;
            for (int i = 0; i < children.Length; i++)
                Visit(children[i]);
        }
    }

    private StackLayout CreatePrimaryButton(AppBarButtonEntry entry)
    {
        bool iconOnly = entry.IconContent is not null;
        Node body = entry.IconContent is { } icon
            ? UI.Icon(icon).Width(CommandBarFlyoutStyles.PrimaryIconSize).Height(CommandBarFlyoutStyles.PrimaryIconSize)
            : entry.LabelContent.ToNode(static text => text.MaxLines(1));
        if (entry.Menu is not null)
            body = UI.Row(body, CommandBarNode.MenuChevron()).Gap(CommandBarStyles.ChevronSpacing).AlignItems(Align.Baseline);

        StackLayout button = UI.Stack(body)
            .AlignItems(Align.Center)
            .MinWidth(CommandBarFlyoutStyles.PrimaryButtonWidth)
            .Height(CommandBarFlyoutStyles.PrimaryButtonHeight)
            .FontSize(14)
            .Padding(iconOnly ? new Insets(6) : new Insets(10, 6))
            .Style(CommandBarStyles.Button);
        if (entry.Menu is { } menu)
            button.MenuFlyout(menu);
        else
            button.Clickable(() => InvokeAndClose(entry.OnClick));
        button.ClicksOnEnter().Role(SemanticRole.Button);

        CommandBarNode.NameCommand(button, entry.LabelContent, iconOnly);
        if (entry.IsEnabled is not null)
            button.Enabled(entry.IsEnabled);
        return button;
    }

    private StackLayout CreatePrimaryToggleButton(AppBarToggleButtonEntry entry)
    {
        bool iconOnly = entry.IconContent is not null;
        Node body = entry.IconContent is { } icon
            ? UI.Icon(icon).Width(CommandBarFlyoutStyles.PrimaryIconSize).Height(CommandBarFlyoutStyles.PrimaryIconSize)
            : entry.LabelContent.ToNode(static text => text.MaxLines(1));

        StackLayout button = UI.Stack(body)
            .AlignItems(Align.Center)
            .MinWidth(CommandBarFlyoutStyles.PrimaryButtonWidth)
            .Height(CommandBarFlyoutStyles.PrimaryButtonHeight)
            .FontSize(14)
            .Padding(iconOnly ? new Insets(6) : new Insets(10, 6))
            .Style(() => entry.IsChecked() ? CommandBarStyles.CheckedButton : CommandBarStyles.Button)
            .Checkable(entry.IsChecked, v => InvokeInOwnerScope(() => entry.SetChecked(v)), keypad: false);
        button.ClicksOnEnter();
        button.Role(SemanticRole.Button);

        CommandBarNode.NameCommand(button, entry.LabelContent, iconOnly);
        if (entry.IsEnabled is not null)
            button.Enabled(entry.IsEnabled);
        return button;
    }

    private static StackLayout CreatePrimarySeparator() =>
        UI.Stack(FluentUI.Separator(Orientation.Vertical).Height(CommandBarFlyoutStyles.SeparatorHeight))
            .AlignItems(Align.Center)
            .Padding(4, 0);

    private void OnPopupKey(
        KeyEventArgs e,
        Node surface,
        List<Node> primaryButtons,
        List<Node> secondaryButtons,
        CommandBarFlyoutSection? section)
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
                    if (section is not null && Reactive.Untracked(HasSecondary))
                    {
                        Expand();
                        section.IsVisible = true; // Now, so that the first item can take focus.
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

/// <summary>
/// The secondary commands under the primary row: a divider and the items, which slide out from under the row as the
/// section expands and back as it collapses. The section has its full height from the start, so the popup is sized once.
/// </summary>
internal sealed class CommandBarFlyoutSection : Layout, IAnimator
{
    private static readonly Motion Expand = Motion.Milliseconds(250, Easing.FastOutSlowIn); // Source: CommandBarFlyout_themeresources.xaml, CollapsedToExpandedDown (ControlNormalAnimationDuration, ControlFastOutSlowInKeySpline).
    private static readonly Motion Collapse = Motion.Milliseconds(167, Easing.FastOutSlowIn); // Source: CommandBarFlyout_themeresources.xaml, ExpandedDownToCollapsed (ControlFastAnimationDuration, ControlFastOutSlowInKeySpline).

    private Track _slide; // x: 0 expanded, -1 behind the primary row (as a fraction of the items' height).
    private bool _expanded;
    private AnimationClock? _clock;

    public CommandBarFlyoutSection(Node divider, Node items, Func<bool> isExpanded)
    {
        ClipsContent = true;
        IsVisible = false;
        _slide.Value = new Vector4(-1, 0, 0, 0);
        AddChild(divider);
        AddChild(items);
        Binding<bool>.Start(this, isExpanded, static (n, v) => ((CommandBarFlyoutSection)n).OnExpanded(v));
    }

    private void OnExpanded(bool expanded)
    {
        if (expanded == _expanded)
            return;
        _expanded = expanded;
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
        LayoutChild divider = children[0], items = children[1];
        var across = new Constraints(constraints.MinWidth, constraints.MaxWidth, 0, float.PositiveInfinity);
        float line = divider.Measure(across).Height;
        Size size = items.Measure(across);
        divider.Place(0, 0);
        items.Place(0, line + (Math.Clamp(_slide.Value.X, -1f, 0f) * size.Height));
        return constraints.Constrain(new Size(size.Width, line + size.Height));
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _clock?.Remove(this);
        _slide.Stop();
        base.OnUnmount();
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

    /// <summary>
    /// Attaches a command bar flyout whose commands follow state, also while it is open; otherwise as
    /// <see cref="CommandBarFlyout{T}(T, CommandBarEntry[], CommandBarEntry[], FlyoutPlacement, CommandBarFlyoutShowMode)"/>.
    /// </summary>
    /// <param name="node">The anchor node.</param>
    /// <param name="primaryCommands">The tracked sequence of primary commands; an entry that stays in it keeps its button.</param>
    /// <param name="secondaryCommands">The tracked sequence of secondary commands, if any.</param>
    /// <param name="placement">Which side of <paramref name="node"/> the flyout opens on.</param>
    /// <param name="showMode">Whether secondary commands open expanded or collapsed.</param>
    public static T CommandBarFlyout<T>(
        this T node,
        Func<IEnumerable<CommandBarEntry>> primaryCommands,
        Func<IEnumerable<CommandBarEntry>>? secondaryCommands = null,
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
    /// Attaches a command bar context flyout whose commands follow state, also while it is open; otherwise as
    /// <see cref="CommandBarContextFlyout{T}(T, CommandBarEntry[], CommandBarEntry[], CommandBarFlyoutShowMode)"/>.
    /// </summary>
    /// <param name="node">The target node.</param>
    /// <param name="primaryCommands">The tracked sequence of primary commands; an entry that stays in it keeps its button.</param>
    /// <param name="secondaryCommands">The tracked sequence of secondary commands, if any.</param>
    /// <param name="showMode">Whether secondary commands open expanded or collapsed.</param>
    public static T CommandBarContextFlyout<T>(
        this T node,
        Func<IEnumerable<CommandBarEntry>> primaryCommands,
        Func<IEnumerable<CommandBarEntry>>? secondaryCommands = null,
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
