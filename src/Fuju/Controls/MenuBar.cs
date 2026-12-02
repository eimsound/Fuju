using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>
/// A top-level item of a <see cref="MenuBarNode"/>: its title, the menu entries it opens, and whether it is enabled.
/// Made by <see cref="UI.MenuBarItem(string, MenuEntry[])"/> or directly.
/// </summary>
public sealed class MenuBarItem
{
    /// <summary>Creates a top-level menu bar item.</summary>
    /// <param name="title">The item's title.</param>
    /// <param name="items">The menu entries shown when the item opens.</param>
    /// <param name="isEnabled">Whether the item is enabled; tracked. <see langword="null"/> for always enabled.</param>
    public MenuBarItem(string title, MenuEntry[] items, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(items);
        Title = title;
        Items = items;
        IsEnabled = isEnabled;
    }

    /// <summary>The item's title.</summary>
    public string Title { get; }

    /// <summary>The menu entries opened by this item.</summary>
    public MenuEntry[] Items { get; }

    /// <summary>Whether the item is enabled; tracked. <see langword="null"/> for always enabled.</summary>
    public Func<bool>? IsEnabled { get; }
}

public static partial class UI
{
    /// <summary>A top-level item of <see cref="MenuBar(Fuju.MenuBarItem[])"/>.</summary>
    /// <param name="title">The item's title.</param>
    /// <param name="items">The menu entries opened when the item is clicked or invoked.</param>
    public static MenuBarItem MenuBarItem(string title, params MenuEntry[] items)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(items);
        return new MenuBarItem(title, items);
    }

    /// <summary>A top-level item of <see cref="MenuBar(Fuju.MenuBarItem[])"/> whose availability is tracked.</summary>
    /// <param name="title">The item's title.</param>
    /// <param name="isEnabled">Whether the item is enabled; tracked.</param>
    /// <param name="items">The menu entries opened when the item is clicked or invoked.</param>
    public static MenuBarItem MenuBarItem(string title, Func<bool>? isEnabled, params MenuEntry[] items)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(items);
        return new MenuBarItem(title, items, isEnabled);
    }

    /// <summary>
    /// A horizontal bar of top-level menu items: WinUI's <c>MenuBar</c>.
    /// </summary>
    /// <param name="items">The top-level items.</param>
    /// <remarks>
    /// <para>
    /// Clicking a top-level item opens its menu below it. While any menu in the bar is open, moving the pointer over
    /// another enabled top-level item immediately switches the open menu to that item, and pressing the left or right
    /// arrow key inside an open root menu switches to the adjacent enabled item (mirrored in right-to-left layout).
    /// </para>
    /// <para>
    /// Keyboard: one <c>Tab</c> stop across the bar (roving focus); left/right arrows and <c>Home</c>/<c>End</c> move
    /// focus between enabled items; <c>Down</c>, <c>Enter</c> or <c>Space</c> opens the focused item's menu.
    /// </para>
    /// <para>
    /// Accessibility: role menu bar (horizontal orientation); each top-level item has role menu item with popup menu
    /// and expanded state.
    /// </para>
    /// </remarks>
    public static MenuBarNode MenuBar(params MenuBarItem[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new MenuBarNode(items);
    }
}

/// <summary>
/// A horizontal bar of top-level menu items: WinUI's <c>MenuBar</c>. Made by <see cref="UI.MenuBar(MenuBarItem[])"/>.
/// </summary>
public sealed partial class MenuBarNode : Layout
{
    private readonly MenuBarItem[] _items;
    private readonly StackLayout[] _buttons;
    private readonly MenuBehaviour[] _menus;
    private readonly RowLayout _row;
    private readonly Signal<bool> _focusInside = new(false);
    private readonly Signal<int> _tabIndex = new(0);
    private readonly Func<int> _openMenuIndex;

    internal MenuBarNode(MenuBarItem[] items)
    {
        _items = items;
        _buttons = new StackLayout[items.Length];
        _menus = new MenuBehaviour[items.Length];
        _openMenuIndex = OpenMenuIndex;
        _row = new RowLayout();
        MenuPresenter look = AppTheme.Design.Menus;
        _row.Gap(look.BarGap).Padding(look.BarPadding).AlignItems(Align.Center).MinHeight(look.BarMinHeight);

        // Every button exists before any binding runs: the tab stop's binding reads all of them.
        for (int i = 0; i < items.Length; i++)
        {
            MenuBarItem item = items[i] ?? throw new ArgumentNullException(nameof(items), "A menu bar item cannot be null.");
            StackLayout button = UI.Stack(UI.Text(item.Title).FontSize(14).MaxLines(1))
                .AlignItems(Align.Center)
                .MenuFlyout(item.Items);
            _buttons[i] = button;
            _menus[i] = MenuBehaviour.Of(button)!;
        }

        for (int i = 0; i < items.Length; i++)
        {
            int index = i;
            StackLayout button = _buttons[i];
            MenuBehaviour menu = _menus[i];
            menu.OnHorizontalSwitch = step => SwitchOpenMenu(index, step);

            if (items[i].IsEnabled is { } isEnabled)
                button.Enabled(isEnabled);

            button.Style(() => look.BarItem(menu.IsOpen))
                .Role(SemanticRole.MenuItem)
                .TabStop(() => !_focusInside.Value && IsTabEntry(index))
                .OnFocusChanged(focused =>
                {
                    if (focused)
                        _tabIndex.Value = index;
                    _focusInside.Value = focused || IsFocusInBar();
                });

            var probe = new HoverProbe(this, index);
            button.AttachFragment(probe);
            probe.InteractionStateFrom(button);
            _row.Add(button);
        }

        AddChild(_row);
        this.Role(SemanticRole.MenuBar).Semantics(static s => s.Orientation(Orientation.Horizontal));
        NodeInput.AddBehaviorKeyDown(this, OnKey);
    }

    /// <summary>The top-level menu items.</summary>
    public ReadOnlySpan<MenuBarItem> Items => _items;

    /// <summary>The top-level item buttons, for tests and styling.</summary>
    public ReadOnlySpan<StackLayout> ItemButtons => _buttons;

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        LayoutChild row = children[0];
        Size size = row.Measure(constraints);
        row.Place(0, 0);
        return constraints.Constrain(size);
    }

    private bool IsItemEnabled(int index)
    {
        if ((uint)index >= (uint)_items.Length)
            return false;
        Func<bool>? isEnabled = _items[index].IsEnabled;
        return (isEnabled is null || isEnabled()) && _buttons[index].IsEnabled;
    }

    private bool IsTabEntry(int index)
    {
        int preferred = _tabIndex.Value;
        if ((uint)preferred < (uint)_buttons.Length && IsItemEnabled(preferred))
            return index == preferred;

        for (int i = 0; i < _buttons.Length; i++)
        {
            if (IsItemEnabled(i))
                return index == i;
        }

        return false;
    }

    private bool IsFocusInBar()
    {
        if (Host?.FocusedNode is not { } focused)
            return false;
        for (int i = 0; i < _buttons.Length; i++)
        {
            if (_buttons[i].IsAncestorOrSelf(focused))
                return true;
        }

        return false;
    }

    private int OpenMenuIndex()
    {
        for (int i = 0; i < _menus.Length; i++)
        {
            if (_menus[i].IsOpen)
                return i;
        }

        return -1;
    }

    private void OnItemHovered(int index)
    {
        if (!_buttons[index].IsEffectivelyEnabled)
            return;
        int open = Reactive.Untracked(_openMenuIndex);
        if (open >= 0 && open != index)
        {
            _menus[open].Close();
            _tabIndex.Value = index;
            _buttons[index].Focus();
            _menus[index].Open();
        }
    }

    private void SwitchOpenMenu(int from, int step)
    {
        int next = NextEnabled(from, step);
        if (next < 0 || next == from)
            return;
        _menus[from].Close();
        _tabIndex.Value = next;
        _buttons[next].Focus();
        _menus[next].Open();
    }

    private int NextEnabled(int from, int step)
    {
        int count = _buttons.Length;
        if (count == 0)
            return -1;
        int start = from < 0 && step < 0 ? count : from;
        for (int k = 1; k <= count; k++)
        {
            int i = ((start + (k * step)) % count + count) % count;
            if (_buttons[i].IsEffectivelyEnabled)
                return i;
        }

        return -1;
    }

    private void OnKey(KeyEventArgs e)
    {
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;
        int focused = e.Target is StackLayout button ? Array.IndexOf(_buttons, button) : -1;
        if (focused < 0)
            return;

        bool rtl = ResolvedDirection == LayoutDirection.RightToLeft;
        NamedKey key = e.Key.Named;
        int next = key switch
        {
            NamedKey.ArrowRight => NextEnabled(focused, rtl ? -1 : 1),
            NamedKey.ArrowLeft => NextEnabled(focused, rtl ? 1 : -1),
            NamedKey.Home => NextEnabled(-1, 1),
            NamedKey.End => NextEnabled(_buttons.Length, -1),
            _ => -2,
        };

        if (next != -2)
        {
            if (next >= 0)
            {
                _tabIndex.Value = next;
                _buttons[next].Focus();
            }

            e.Handled = true;
            return;
        }

        if (key == NamedKey.ArrowDown && _buttons[focused].IsEffectivelyEnabled)
        {
            _menus[focused].Open();
            e.Handled = true;
        }
    }

    /// <summary>Follows a top-level item's hover state so hovering another item while a menu is open switches menus.</summary>
    private sealed class HoverProbe : Node
    {
        private readonly MenuBarNode _bar;
        private readonly int _index;
        private bool _hovered;

        public HoverProbe(MenuBarNode bar, int index)
        {
            _bar = bar;
            _index = index;
            MarkAsFragment();
        }

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;

        /// <inheritdoc/>
        protected internal override void OnStateSourceChanged()
        {
            bool hovered = _bar._buttons[_index].InteractionState is { IsHovered: true };
            if (hovered == _hovered)
                return;
            _hovered = hovered;
            if (hovered)
                _bar.OnItemHovered(_index);
        }
    }
}
