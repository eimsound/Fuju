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
/// look as the items of its menus (<see cref="Design.Menus"/>). A primary command that opens a menu, or content of the
/// application's own, leaves the flyout open. A secondary command with a menu is a submenu; choosing from it closes the
/// flyout, as choosing a command does.
/// <para>
/// Keyboard: the primary commands are one <c>Tab</c> stop, among which the arrows towards the start and the end,
/// <c>Home</c> and <c>End</c> move; down goes to the secondary commands, showing them. Those have a menu's keys
/// (<see cref="UI.MenuContent"/>), and up from the first goes back to the primary ones. Content of the application's own
/// among them divides them into menus, which the up and down arrows go through as one.
/// </para>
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
        var options = new PopupOptions
        {
            Direction = atPoint ? PopupDirection.Below : placement.Direction(),
            Align = atPoint ? PopupAlign.Start : placement.Alignment(),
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
        // Source: CommandBarFlyoutCommandBar.cpp, EnsureTabStopUniqueness: one of the primary commands and the "More" button is the Tab stop.
        var primary = new FocusGroup { Orientation = Orientation.Horizontal, Wraps = true };
        SecondaryCommandMenus? secondary = null;
        CommandBarFlyoutSection? section = null;
        Action<KeyEventArgs> toSecondary = e =>
        {
            if (e.Key.Named != NamedKey.ArrowDown || (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift)) != 0 || section is null || !Reactive.Untracked(HasSecondary))
                return;
            Expand();
            section.IsVisible = true; // Now, so that the first item can take focus.
            secondary!.FocusFirst();
            e.Handled = true;
        };
        var primaryRow = new RowLayout();
        primaryRow.Gap(CommandBarFlyoutStyles.PrimaryGap)
            .Padding(CommandBarFlyoutStyles.PrimaryPadding)
            .AlignItems(Align.Center)
            .Role(SemanticRole.Toolbar);
        AddEntries(primaryRow.Add, _primary, _primarySource, entries => _primary = entries, slot => CreatePrimary(slot.Entry, primary, toSecondary));

        var rootColumn = new ColumnLayout();
        rootColumn.AlignItems(Align.Stretch);
        rootColumn.Add(primaryRow);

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
            primary.Add(moreButton).OnControlKeyDown(toSecondary);
            primaryRow.Add(moreButton);

            var items = new ColumnLayout();
            items.AlignItems(Align.Stretch).Padding(CommandBarFlyoutStyles.SecondaryPadding);
            secondary = new SecondaryCommandMenus(this, primary);
            items.Add(secondary.Build());
            section = new CommandBarFlyoutSection(UI.Stack().Height(1).Style(MenuStyles.Separator), items, () => IsExpanded && HasSecondary());
            section.MinWidth(CommandBarFlyoutStyles.SecondaryMinWidth);
            rootColumn.Add(section);
        }

        PopupPresenter look = AppTheme.Design.Popups;
        StackLayout surface = UI.Stack(rootColumn).Style(look.Surface).Clip();
        surface.OnControlKeyDown(e =>
        {
            if (e.Key.Named != NamedKey.Escape)
                return;
            Close();
            e.Handled = true;
        });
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

    private Node CreatePrimary(CommandBarEntry entry, FocusGroup buttons, Action<KeyEventArgs> toSecondary)
    {
        Node node;
        switch (entry)
        {
            case AppBarButtonEntry button:
                node = buttons.Add(CreatePrimaryButton(button)).OnControlKeyDown(toSecondary);
                break;
            case AppBarToggleButtonEntry toggle:
                node = buttons.Add(CreatePrimaryToggleButton(toggle)).OnControlKeyDown(toSecondary);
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

        CommandBarNode.NameCommand(button, entry, entry.LabelContent, iconOnly);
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

        CommandBarNode.NameCommand(button, entry, entry.LabelContent, iconOnly);
        if (entry.IsEnabled is not null)
            button.Enabled(entry.IsEnabled);
        return button;
    }

    private static StackLayout CreatePrimarySeparator() =>
        UI.Stack(FluentUI.Separator(Orientation.Vertical).Height(CommandBarFlyoutStyles.SeparatorHeight))
            .AlignItems(Align.Center)
            .Padding(4, 0);

    /// <summary>
    /// The secondary commands: a menu of them, or, with content of the application's own among them, a menu of each run of
    /// commands between it. A part whose commands stay keeps its nodes when the source changes.
    /// </summary>
    private sealed class SecondaryCommandMenus(CommandBarFlyoutBehaviour owner, FocusGroup primary)
    {
        private readonly MenuPresenter _menus = AppTheme.Design.Menus;
        private Part[] _parts = [];
        private CommandSlot? _focused; // The command whose row has focus and is about to be made again.

        public Node Build() => UI.For(Parts, static part => part, Create);

        public bool FocusFirst() => FocusFrom(0, 1);

        private bool FocusFrom(int index, int step)
        {
            for (; index >= 0 && index < _parts.Length; index += step)
            {
                List<Node> rows = _parts[index].Rows;
                for (int i = 0; i < rows.Count; i++)
                {
                    Node row = rows[step > 0 ? i : rows.Count - 1 - i];
                    if (row.IsEffectivelyEnabled && row.Focus())
                        return true;
                }
            }

            return false;
        }

        /// <summary>An arrow past a menu's first or last item: on to the next menu, from the first to the primary commands, from the last round to the first.</summary>
        private bool Leave(Part part, int step) =>
            FocusFrom(Array.IndexOf(_parts, part) + step, step) || (step < 0 ? primary.FocusFirst() : FocusFirst());

        private Part[] Parts()
        {
            if (owner._secondarySource is { } source)
                owner._secondary = CommandSlot.Snapshot(source());
            CommandSlot[] slots = CommandSlot.Of(owner._secondary);
            var parts = new List<Part>();
            for (int start = 0, i = 0; i <= slots.Length; i++)
            {
                bool content = i < slots.Length && slots[i].Entry is AppBarElementEntry;
                if (i < slots.Length && !content)
                    continue;
                if (i > start)
                    parts.Add(Kept(new Part(slots.AsSpan(start, i - start).ToArray())));
                if (content)
                    parts.Add(Kept(new Part([slots[i]])));
                start = i + 1;
            }

            _focused = null;
            foreach (Part part in _parts)
            {
                int row = part.Rows.FindIndex(static r => r.IsFocused);
                if (row >= 0 && !parts.Contains(part))
                    _focused = part.Commands[row];
            }

            return _parts = [.. parts];
        }

        /// <summary>The part there already that is equal to a new one: its rows are the ones on screen.</summary>
        private Part Kept(Part part) => Array.Find(_parts, part.Equals) ?? part;

        private Node Create(Part part)
        {
            if (part.Slots[0].Entry is AppBarElementEntry element)
            {
                StackLayout content = UI.Stack(element.Content()).Padding(CommandBarFlyoutStyles.SecondaryItemMargin).AlignItems(Align.Stretch);
                if (element.IsVisible is { } isVisible)
                    content.Visible(isVisible);
                element.ApplyItemContainer(content);
                return content;
            }

            var entries = new MenuEntry[part.Slots.Length];
            for (int i = 0; i < entries.Length; i++)
                entries[i] = EntryOf(part.Slots[i].Entry);
            var presenter = new SecondaryMenuPresenter(_menus, part, entries);
            Node menu = UI.MenuContent(entries, owner.Close, owner._ownerScope, step => Leave(part, step), presenter);
            presenter.IsBuilt = true;
            int focused = _focused is { } slot ? part.Commands.IndexOf(slot) : -1;
            if (focused >= 0)
                part.Rows[focused].AttachFragment(new FocusOnMount(part.Rows[focused]));
            return menu;
        }

        private static MenuEntry EntryOf(CommandBarEntry entry)
        {
            if (entry is not AppBarSeparatorEntry)
                return CommandBarNode.MenuEntryOf(entry, entry.IsVisible);
            MenuEntry separator = UI.MenuFlyoutSeparator();
            separator.ConfigureContainer = line =>
            {
                if (entry.IsVisible is { } isVisible)
                    line.Visible(isVisible);
                entry.ApplyItemContainer(line);
            };
            return separator;
        }
    }

    /// <summary>Consecutive secondary commands and separators, or one piece of content of the application's own.</summary>
    private sealed class Part(CommandSlot[] slots) : IEquatable<Part>
    {
        public CommandSlot[] Slots { get; } = slots;

        /// <summary>The commands that have a row, in order.</summary>
        public List<CommandSlot> Commands { get; } = [];

        /// <summary>The rows of <see cref="Commands"/>.</summary>
        public List<Node> Rows { get; } = [];

        public bool Equals(Part? other) => other is not null && Slots.AsSpan().SequenceEqual(other.Slots);

        public override bool Equals(object? obj) => Equals(obj as Part);

        public override int GetHashCode() => HashCode.Combine(Slots.Length, Slots[0]);
    }

    /// <summary>
    /// Draws the secondary commands as the design's menus do, hides those that are not shown, and keeps the columns for check
    /// marks and icons across all the parts. Their submenus are the design's.
    /// </summary>
    private sealed class SecondaryMenuPresenter(MenuPresenter menus, Part part, MenuEntry[] entries) : MenuPresenter
    {
        private static readonly SecondaryMenuLook s_look = new();
        private readonly MenuPresenter _look = menus.GetType() == typeof(FluentMenuPresenter) ? s_look : menus; // A design that draws menus its own way draws these so too.

        /// <summary>Whether the commands' own level is made: what is drawn after that is a submenu.</summary>
        public bool IsBuilt { get; set; }

        public override float SubMenuGap => menus.SubMenuGap;

        public override Point SubMenuOffset => menus.SubMenuOffset;

        public override Node Surface(ScrollViewNode scroll, ColumnLayout column) => menus.Surface(scroll, column);

        public override Node Header(MenuEntry entry) => menus.Header(entry);

        public override Node Group(ColumnLayout column, int index, int count) => (IsBuilt ? menus : _look).Group(column, index, count);

        public override Node Separator() => (IsBuilt ? menus : _look).Separator();

        public override MenuFlyoutItemNodes Item(MenuEntry entry, bool checkColumn, bool iconColumn)
        {
            if (IsBuilt)
                return menus.Item(entry, checkColumn, iconColumn);
            CommandSlot slot = part.Slots[Array.IndexOf(entries, entry)];
            MenuFlyoutItemNodes nodes = _look.Item(entry, slot.Checks, slot.Icons);
            if (slot.Entry.IsVisible is { } isVisible)
                nodes.Outer.Visible(isVisible);
            part.Commands.Add(slot);
            part.Rows.Add(nodes.Row);
            return nodes;
        }
    }

    /// <summary>Fluent's menu items with a command bar flyout's spacing.</summary>
    private sealed class SecondaryMenuLook : FluentMenuPresenter
    {
        protected override float CheckGap => 10; // Ours: closer than a menu's 16; WinUI's flyout has 12 (CommandBarFlyout_themeresources.xaml, OverflowCheckGlyph and OverflowTextLabel).

        // Source: AppBarSeparator_themeresources.xaml, AppBarOverflowSeparatorMargin: 1 px with 4 px above and below.
        public override Node Separator() =>
            UI.Stack(UI.Stack().Height(1).Style(SeparatorStyle)).Padding(0, 4, 0, 4).AlignItems(Align.Stretch);
    }

    /// <summary>Gives a row focus as it comes into the window.</summary>
    private sealed class FocusOnMount : Node
    {
        private readonly Node _row;

        public FocusOnMount(Node row)
        {
            _row = row;
            MarkAsFragment();
        }

        protected override void OnMount() => _row.Focus();
    }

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
