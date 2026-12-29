using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>
/// A top-level item of a <see cref="MenuBarNode"/>: its title, the menu entries it opens, and whether it is enabled.
/// Made by <see cref="UI.MenuBarItem(ContentSlot, MenuEntry[])"/> or directly.
/// </summary>
public sealed class MenuBarItem : IItemEntry
{
    /// <summary>Creates a top-level menu bar item.</summary>
    /// <param name="title">The item's title.</param>
    /// <param name="items">The menu entries shown when the item opens.</param>
    /// <param name="isEnabled">Whether the item is enabled; tracked. <see langword="null"/> for always enabled.</param>
    public MenuBarItem(ContentSlot title, MenuEntry[] items, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(items);
        TitleContent = title;
        _items = items;
        IsEnabled = isEnabled;
    }

    /// <summary>Creates a top-level menu bar item whose menu's entries are made each time it opens.</summary>
    /// <param name="title">The item's title.</param>
    /// <param name="items">Makes the menu's entries when it opens.</param>
    /// <param name="isEnabled">Whether the item is enabled; tracked. <see langword="null"/> for always enabled.</param>
    public MenuBarItem(ContentSlot title, Func<MenuEntry[]> items, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(items);
        TitleContent = title;
        ItemsSource = items;
        IsEnabled = isEnabled;
    }

    /// <summary>The item's title, tracked if it follows state, or the name given with other content; empty for content without one.</summary>
    public string Title => TitleContent.Name ?? string.Empty;

    /// <summary>What the item shows as its title. The system's menu bar shows its <see cref="ContentSlot.Name"/>.</summary>
    public ContentSlot TitleContent { get; }

    /// <inheritdoc/>
    /// <remarks>
    /// The container is the item's button. A bar whose items follow a function keeps the button of a key that stays, and
    /// does not configure it again.
    /// </remarks>
    public Action<Node>? ConfigureContainer { get; set; }

    /// <summary>
    /// The menu entries opened by this item. When the item was made with a function, each read calls it and makes new
    /// entries, so read them once each time the menu is shown.
    /// </summary>
    public MenuEntry[] Items => ItemsSource?.Invoke() ?? _items ?? [];

    /// <summary>The function that makes the entries each time the menu opens, or <see langword="null"/> when they are fixed.</summary>
    public Func<MenuEntry[]>? ItemsSource { get; }

    /// <summary>Whether the item is enabled; tracked. <see langword="null"/> for always enabled.</summary>
    public Func<bool>? IsEnabled { get; }

    private readonly MenuEntry[]? _items;
}

public static partial class UI
{
    /// <summary>A top-level item of <see cref="MenuBar(Fuju.MenuBarItem[])"/>.</summary>
    /// <param name="title">The item's title.</param>
    /// <param name="items">The menu entries opened when the item is clicked or invoked.</param>
    public static MenuBarItem MenuBarItem(ContentSlot title, params MenuEntry[] items)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(items);
        return new MenuBarItem(title, items);
    }

    /// <summary>A top-level item of <see cref="MenuBar(Fuju.MenuBarItem[])"/> whose availability is tracked.</summary>
    /// <param name="title">The item's title.</param>
    /// <param name="isEnabled">Whether the item is enabled; tracked.</param>
    /// <param name="items">The menu entries opened when the item is clicked or invoked.</param>
    public static MenuBarItem MenuBarItem(ContentSlot title, Func<bool>? isEnabled, params MenuEntry[] items)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(items);
        return new MenuBarItem(title, items, isEnabled);
    }

    /// <summary>
    /// A top-level item of <see cref="MenuBar(Fuju.MenuBarItem[])"/> whose menu's entries are made each time it opens: a
    /// Window menu that lists the open windows, a File menu with the recent files.
    /// </summary>
    /// <param name="title">The item's title.</param>
    /// <param name="items">Makes the menu's entries when it opens.</param>
    /// <param name="isEnabled">Whether the item is enabled; tracked. <see langword="null"/> for always enabled.</param>
    public static MenuBarItem MenuBarItem(ContentSlot title, Func<MenuEntry[]> items, Func<bool>? isEnabled = null) => new(title, items, isEnabled);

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
    /// focus between enabled items; <c>Down</c>, <c>Enter</c> or <c>Space</c> opens the focused item's menu. An entry
    /// with a <see cref="Modifiers.WithShortcut{T}(T, KeyChord)"/> runs from anywhere in the window.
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

    /// <summary>
    /// A menu bar whose top-level items follow a tracked function, as WinUI's <c>MenuBar.Items</c> can change: a menu for
    /// the kind of document that is open. Otherwise as <see cref="MenuBar(Fuju.MenuBarItem[])"/>.
    /// </summary>
    /// <param name="items">The top-level items, in order; tracked.</param>
    /// <param name="key">
    /// Identifies an item across changes; keys must be unique. The button of a key that stays is kept, with its focus and
    /// its open menu, and shows the new item's title, entries and availability. Without it an item is itself: give it
    /// when the function makes new items at each call.
    /// </param>
    public static MenuBarNode MenuBar(Func<IEnumerable<MenuBarItem>> items, Func<MenuBarItem, object>? key = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new MenuBarNode(items, key);
    }
}

/// <summary>
/// A horizontal bar of top-level menu items: WinUI's <c>MenuBar</c>. Made by <see cref="UI.MenuBar(MenuBarItem[])"/>.
/// </summary>
public sealed partial class MenuBarNode : Layout
{
    private readonly RowLayout _row = new();
    private readonly MenuPresenter _look = AppTheme.Design.Menus;
    private readonly Scope? _owner = Scope.Current;
    private readonly Signal<bool> _focusInside = new(false);
    private readonly Signal<Entry?> _tabEntry = new(null);
    private readonly Signal<Entry[]> _entries = new([]); // In order; the tab stops read it.
    private readonly Func<int> _openMenuIndex;
    private MenuBarItem[] _items = [];
    private StackLayout[] _buttons = [];

    private MenuBarNode()
    {
        _openMenuIndex = OpenMenuIndex;
        _row.Gap(_look.BarGap).Padding(_look.BarPadding).AlignItems(Align.Center).MinHeight(_look.BarMinHeight);
        AddChild(_row);
        this.Role(SemanticRole.MenuBar).Semantics(static s => s.Orientation(Orientation.Horizontal));
        NodeInput.AddBehaviorKeyDown(this, OnKey);
        NodeInput.Of(this).AddShortcut(new MenuShortcuts(this));
    }

    internal MenuBarNode(MenuBarItem[] items)
        : this()
    {
        var entries = new Entry[items.Length];
        for (int i = 0; i < items.Length; i++)
            entries[i] = new Entry(items[i] ?? throw new ArgumentNullException(nameof(items), "A menu bar item cannot be null."), items[i], null);
        Install(items, entries);

        // Every button exists before any binding runs: the tab stop's binding reads all of them.
        foreach (Entry entry in entries)
            Create(entry);
        foreach (Entry entry in entries)
            Bind(entry);
        ShowButtons();
    }

    internal MenuBarNode(Func<IEnumerable<MenuBarItem>> items, Func<MenuBarItem, object>? key)
        : this() => Effect.Start(() =>
    {
        MenuBarItem[] next = [.. items()]; // Tracked, a lazy sequence too.
        Computation? tracking = Computation.Current;
        Computation.Current = null;
        try
        {
            Update(next, key);
        }
        finally
        {
            Computation.Current = tracking;
        }
    });

    private void Update(MenuBarItem[] items, Func<MenuBarItem, object>? key)
    {
        Entry[] old = _entries.Peek();
        var byKey = new Dictionary<object, Entry>(old.Length);
        foreach (Entry entry in old)
            byKey.Add(entry.Key, entry);
        var entries = new Entry[items.Length];
        var keys = new HashSet<object>(items.Length);
        for (int i = 0; i < items.Length; i++)
        {
            MenuBarItem item = items[i] ?? throw new InvalidOperationException("A menu bar item cannot be null.");
            object id = key?.Invoke(item) ?? item;
            if (!keys.Add(id))
                throw new InvalidOperationException("MenuBar received the same key twice: " + id);
            if (byKey.Remove(id, out Entry? kept))
                entries[i] = kept;
            else
                entries[i] = new Entry(id, item, new Scope(_owner ?? Host?.RootScope, this));
        }

        var added = new List<Entry>();
        for (int i = 0; i < items.Length; i++)
        {
            Entry entry = entries[i];
            entry.Item.Value = items[i];
            if (entry.Button is not null)
                continue;
            entry.Scope!.Run(() => Create(entry));
            added.Add(entry);
        }

        Install(items, entries);

        foreach (Entry entry in added)
            entry.Scope!.Run(() => Bind(entry));

        foreach (Entry gone in byKey.Values)
        {
            gone.Scope!.Dispose();
            _row.Detach(gone.Button);
        }

        ShowButtons();
        _focusInside.Value = IsFocusInBar();
    }

    /// <summary>Runs an entry whose chord was pressed, as choosing it in its menu does.</summary>
    internal void InvokeShortcut(MenuEntry entry) => MenuBehaviour.InvokeIn(_owner, Host, entry);

    private void Install(MenuBarItem[] items, Entry[] entries)
    {
        _items = items;
        _entries.Value = entries;
    }

    private void ShowButtons()
    {
        _buttons = [.. _entries.Peek().Select(static entry => entry.Button)];
        _row.ReplaceChildren(_buttons);
    }

    private void Create(Entry entry)
    {
        // A kept entry can be given another item: what it shows is read from the one it has.
        Signal<MenuBarItem> item = entry.Item;
        Node title = entry.Scope is null
            ? _look.BarItemContent(item.Peek().TitleContent)
            : UI.Dynamic(() =>
            {
                ContentSlot shown = item.Value.TitleContent;
                return Reactive.Untracked(() => _look.BarItemContent(shown));
            });
        StackLayout button = UI.Stack(title)
            .AlignItems(Align.Center)
            .Semantics(s =>
            {
                if (item.Value.TitleContent is { IsText: false, Name: { } name })
                    s.Name(name);
            });
        MenuBehaviour menu = MenuBehaviour.AttachDynamicMenu(button, () => item.Peek().Items);
        menu.OwnerScope = _owner; // An action outlives the item, which it may remove.
        menu.OnHorizontalSwitch = step => SwitchOpenMenu(entry, step);
        entry.Button = button;
        entry.Menu = menu;
    }

    private void Bind(Entry entry)
    {
        Signal<MenuBarItem> item = entry.Item;
        StackLayout button = entry.Button;
        MenuBehaviour menu = entry.Menu;
        if (entry.Scope is not null || item.Peek().IsEnabled is not null)
            button.Enabled(() => item.Value.IsEnabled?.Invoke() ?? true);

        button.Style(() => _look.BarItem(menu.IsOpen))
            .Role(SemanticRole.MenuItem)
            .TabStop(() => !_focusInside.Value && TabEntry() == entry)
            .OnFocusChanged(focused =>
            {
                if (focused)
                    _tabEntry.Value = entry;
                _focusInside.Value = focused || IsFocusInBar();
            });

        var probe = new HoverProbe(this, entry);
        button.AttachFragment(probe);
        probe.InteractionStateFrom(button);
        item.Peek().ApplyItemContainer(button);
    }

    /// <summary>One top-level item: its button and menu, and the item they show now.</summary>
    private sealed class Entry(object key, MenuBarItem item, Scope? scope)
    {
        public object Key { get; } = key;

        /// <summary>The entry's own scope in a bar whose items follow a function; null in a fixed one.</summary>
        public Scope? Scope { get; } = scope;

        public Signal<MenuBarItem> Item { get; } = new(item);

        public StackLayout Button { get; set; } = null!;

        public MenuBehaviour Menu { get; set; } = null!;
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

    /// <summary>The entry that <c>Tab</c> goes to: the last focused one, or the first when it is disabled or gone.</summary>
    private Entry? TabEntry()
    {
        Entry[] entries = _entries.Value;
        if (_tabEntry.Value is { } preferred && Array.IndexOf(entries, preferred) >= 0 && IsItemEnabled(preferred))
            return preferred;
        foreach (Entry entry in entries)
        {
            if (IsItemEnabled(entry))
                return entry;
        }

        return null;
    }

    private static bool IsItemEnabled(Entry entry) =>
        (entry.Item.Value.IsEnabled is not { } enabled || enabled()) && entry.Button.IsEnabled;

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
        Entry[] entries = _entries.Peek();
        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i].Menu.IsOpen)
                return i;
        }

        return -1;
    }

    private void OnItemHovered(Entry entry)
    {
        if (!entry.Button.IsEffectivelyEnabled)
            return;
        int open = Reactive.Untracked(_openMenuIndex);
        if (open >= 0 && _entries.Peek()[open] != entry)
            SwitchMenu(_entries.Peek()[open], entry);
    }

    private void SwitchOpenMenu(Entry from, int step)
    {
        int index = Array.IndexOf(_entries.Peek(), from);
        int next = NextEnabled(index, step);
        if (next >= 0 && next != index)
            SwitchMenu(from, _entries.Peek()[next]);
    }

    private void SwitchMenu(Entry from, Entry to)
    {
        from.Menu.Close();
        _tabEntry.Value = to;
        to.Button.Focus();
        to.Menu.Open();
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
                _tabEntry.Value = _entries.Peek()[next];
                _buttons[next].Focus();
            }

            e.Handled = true;
            return;
        }

        if (key == NamedKey.ArrowDown && _buttons[focused].IsEffectivelyEnabled)
        {
            _entries.Peek()[focused].Menu.Open();
            e.Handled = true;
        }
    }

    /// <summary>Follows a top-level item's hover state so hovering another item while a menu is open switches menus.</summary>
    private sealed class HoverProbe : Node
    {
        private readonly MenuBarNode _bar;
        private readonly Entry _entry;
        private bool _hovered;

        public HoverProbe(MenuBarNode bar, Entry entry)
        {
            _bar = bar;
            _entry = entry;
            MarkAsFragment();
        }

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;

        /// <inheritdoc/>
        protected internal override void OnStateSourceChanged()
        {
            bool hovered = _entry.Button.InteractionState is { IsHovered: true };
            if (hovered == _hovered)
                return;
            _hovered = hovered;
            if (hovered)
                _bar.OnItemHovered(_entry);
        }
    }
}
