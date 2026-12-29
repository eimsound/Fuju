using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>One entry of a menu: an item, a check or radio item, a separator, a header or a submenu. Made by <see cref="UI.MenuFlyoutItem(string, Action, VectorPath?, string?, Func{bool}?)"/> and its siblings.</summary>
public abstract partial class MenuEntry
{
    private protected MenuEntry(string text, VectorPath? icon, string? accelerator, Func<bool>? isEnabled)
    {
        _text = text;
        Icon = icon;
        _accelerator = accelerator;
        IsEnabled = isEnabled;
    }

    /// <summary>The text; empty for a separator. An entry made with a function reads it here, tracked.</summary>
    public string Text => TextBinding?.Invoke() ?? _text;

    private readonly string _text;

    internal Func<string>? TextBinding { get; init; }

    internal TextNode Label() => TextBinding is { } read ? UI.Text(read) : UI.Text(_text);

    /// <summary>The 16 px icon before the text, if any.</summary>
    public VectorPath? Icon { get; }

    /// <summary>The keyboard accelerator's text shown at the end (<c>"Ctrl+C"</c>), if any. Showing a text registers no shortcut; a <see cref="Shortcut"/> does.</summary>
    public string? Accelerator => _accelerator ?? (Shortcut is { } chord ? MenuShortcuts.TextOf(chord) : null);

    private readonly string? _accelerator;

    /// <summary>
    /// The key chord that runs the entry, set with <see cref="Modifiers.WithShortcut{T}(T, KeyChord)"/>, if any: shown as
    /// the accelerator's text, and registered in its window by a <see cref="MenuBarNode"/> that holds the entry.
    /// </summary>
    public KeyChord? Shortcut { get; internal set; }

    /// <summary>Whether the entry is enabled; tracked. <see langword="null"/> for always.</summary>
    public Func<bool>? IsEnabled { get; }

    internal virtual bool IsCheckable => false;

    internal virtual bool IsSeparator => false;

    /// <summary>
    /// Whether the entry is a header: it names the entries after it rather than doing anything, so it is not clickable,
    /// takes no focus and is skipped by traversal.
    /// </summary>
    internal virtual bool IsHeader => false;

    /// <summary>The standard editing command the entry is (a text's Cut, Copy, Paste or Select All), for a system edit menu.</summary>
    internal TextCommand StandardCommand { get; set; }

    /// <summary>Marks the entry as a standard editing command; returns it.</summary>
    internal MenuEntry As(TextCommand command)
    {
        StandardCommand = command;
        return this;
    }

    /// <summary>Invokes the entry: what a click, <c>Enter</c> or <c>Space</c> does. Returns whether the menu closes.</summary>
    internal virtual bool Invoke() => true;
}

/// <summary>A menu item that runs an action.</summary>
public sealed class MenuFlyoutItemEntry : MenuEntry
{
    private readonly Action _onClick;

    internal MenuFlyoutItemEntry(string text, Action onClick, VectorPath? icon, string? accelerator, Func<bool>? isEnabled)
        : base(text, icon, accelerator, isEnabled) => _onClick = onClick;

    internal override bool Invoke()
    {
        _onClick();
        return true;
    }
}

/// <summary>A menu item with a check mark that a click turns on and off (WinUI's <c>ToggleMenuFlyoutItem</c>).</summary>
public sealed class ToggleMenuFlyoutItemEntry : MenuEntry
{
    internal ToggleMenuFlyoutItemEntry(string text, Func<bool> isChecked, Action<bool> setChecked, VectorPath? icon, string? accelerator, Func<bool>? isEnabled)
        : base(text, icon, accelerator, isEnabled)
    {
        IsChecked = isChecked;
        SetChecked = setChecked;
    }

    /// <summary>Whether it is checked; tracked.</summary>
    public Func<bool> IsChecked { get; }

    internal Action<bool> SetChecked { get; }

    internal override bool IsCheckable => true;

    internal override bool Invoke()
    {
        SetChecked(!CheckableBehaviour.Untracked(IsChecked));
        return true;
    }
}

/// <summary>A menu item of a group of which one is selected (WinUI's <c>RadioMenuFlyoutItem</c>), shown with a dot.</summary>
public sealed class RadioMenuFlyoutItemEntry : MenuEntry
{
    internal RadioMenuFlyoutItemEntry(string text, Func<bool> isSelected, Action select, VectorPath? icon, string? accelerator, Func<bool>? isEnabled)
        : base(text, icon, accelerator, isEnabled)
    {
        IsSelected = isSelected;
        Select = select;
    }

    /// <summary>Whether it is the selected one of its group; tracked.</summary>
    public Func<bool> IsSelected { get; }

    internal Action Select { get; }

    internal override bool IsCheckable => true;

    internal override bool Invoke()
    {
        Select();
        return true;
    }
}

/// <summary>A line between groups of entries.</summary>
public sealed class MenuFlyoutSeparatorEntry : MenuEntry
{
    internal MenuFlyoutSeparatorEntry()
        : base(string.Empty, null, null, null)
    {
    }

    internal override bool IsSeparator => true;
}

/// <summary>
/// A header inside a menu: it names the entries after it, up to the next header or separator, and does nothing itself,
/// so it is not clickable, takes no focus and traversal skips it.
/// </summary>
public sealed class MenuFlyoutHeaderEntry : MenuEntry
{
    internal MenuFlyoutHeaderEntry(string text)
        : base(text, null, null, null)
    {
    }

    internal override bool IsHeader => true;
}

/// <summary>An entry that opens a submenu (WinUI's <c>MenuFlyoutSubItem</c>).</summary>
public sealed class MenuFlyoutSubItemEntry : MenuEntry
{
    private readonly MenuEntry[]? _items;

    internal MenuFlyoutSubItemEntry(string text, MenuEntry[] items, VectorPath? icon, Func<bool>? isEnabled)
        : base(text, icon, null, isEnabled) => _items = items;

    internal MenuFlyoutSubItemEntry(string text, Func<MenuEntry[]> items, VectorPath? icon, Func<bool>? isEnabled)
        : base(text, icon, null, isEnabled) => ItemsSource = items;

    /// <summary>
    /// The submenu's entries. When the entry was made with a function, each read calls it and makes new entries, so read
    /// them once each time the submenu is shown.
    /// </summary>
    public MenuEntry[] Items => ItemsSource?.Invoke() ?? _items ?? [];

    /// <summary>
    /// The function that makes the entries each time the submenu opens, or <see langword="null"/> when they are fixed. A
    /// platform whose system menus can be filled as they open calls it then; one that builds them ahead reads <see cref="Items"/>.
    /// </summary>
    public Func<MenuEntry[]>? ItemsSource { get; }

    /// <summary>
    /// Whether the submenu is open in a drawn menu; tracked. A <see cref="MenuPresenter"/> keeps the item marked by it
    /// while the pointer is in the submenu.
    /// </summary>
    public bool IsOpen => _open.Value;

    private readonly Signal<bool> _open = new(false);

    internal void SetOpen(bool open) => _open.Value = open;

    internal override bool Invoke() => false;
}

public static partial class UI
{
    /// <summary>A menu item that runs an action when it is clicked or invoked from the keyboard; the menu then closes.</summary>
    /// <param name="text">The text.</param>
    /// <param name="onClick">
    /// The action. It runs in the scope of the code that attached the menu (the component that built the menu's target),
    /// not the menu's: what it starts outlives the menu, an <c>await</c> in it resumes in that component, and a
    /// <see cref="FilePicker"/> it opens belongs to the window.
    /// </param>
    /// <param name="icon">A 16 px icon before the text.</param>
    /// <param name="accelerator">The accelerator's text shown at the end, such as <c>"Ctrl+C"</c>.</param>
    /// <param name="isEnabled">Whether it is enabled; tracked.</param>
    public static MenuFlyoutItemEntry MenuFlyoutItem(string text, Action onClick, VectorPath? icon = null, string? accelerator = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(onClick);
        return new MenuFlyoutItemEntry(text, onClick, icon, accelerator, isEnabled);
    }

    /// <summary>A menu item whose label follows the state it reads, including language changes while open.</summary>
    public static MenuFlyoutItemEntry MenuFlyoutItem(Func<string> text, Action onClick, VectorPath? icon = null,
        string? accelerator = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(onClick);
        return new MenuFlyoutItemEntry("", onClick, icon, accelerator, isEnabled) { TextBinding = text };
    }

    /// <summary>A menu item with a check mark, bound as <c>CheckBox</c> is.</summary>
    public static ToggleMenuFlyoutItemEntry ToggleMenuFlyoutItem(string text, Func<bool> isChecked, Action<bool> setChecked, VectorPath? icon = null,
        string? accelerator = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(isChecked);
        ArgumentNullException.ThrowIfNull(setChecked);
        return new ToggleMenuFlyoutItemEntry(text, isChecked, setChecked, icon, accelerator, isEnabled);
    }

    /// <summary>A menu item with a check mark whose label follows the state it reads, including language changes while open.</summary>
    public static ToggleMenuFlyoutItemEntry ToggleMenuFlyoutItem(Func<string> text, Func<bool> isChecked, Action<bool> setChecked, VectorPath? icon = null,
        string? accelerator = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(isChecked);
        ArgumentNullException.ThrowIfNull(setChecked);
        return new ToggleMenuFlyoutItemEntry("", isChecked, setChecked, icon, accelerator, isEnabled) { TextBinding = text };
    }

    /// <summary>A menu item of a group of which one is selected, bound as <c>RadioButton</c> is.</summary>
    public static RadioMenuFlyoutItemEntry RadioMenuFlyoutItem(string text, Func<bool> isSelected, Action select, VectorPath? icon = null,
        string? accelerator = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(isSelected);
        ArgumentNullException.ThrowIfNull(select);
        return new RadioMenuFlyoutItemEntry(text, isSelected, select, icon, accelerator, isEnabled);
    }

    /// <summary>A menu item of a group of which one is selected, whose label follows the state it reads, including language changes while open.</summary>
    public static RadioMenuFlyoutItemEntry RadioMenuFlyoutItem(Func<string> text, Func<bool> isSelected, Action select, VectorPath? icon = null,
        string? accelerator = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(isSelected);
        ArgumentNullException.ThrowIfNull(select);
        return new RadioMenuFlyoutItemEntry("", isSelected, select, icon, accelerator, isEnabled) { TextBinding = text };
    }

    /// <summary>A line between groups of menu entries.</summary>
    public static MenuFlyoutSeparatorEntry MenuFlyoutSeparator() => new();

    /// <summary>
    /// A header that names the entries after it, up to the next header or separator. It is not clickable, takes no focus
    /// and traversal skips it.
    /// </summary>
    /// <param name="text">The header's text.</param>
    public static MenuFlyoutHeaderEntry MenuFlyoutHeader(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        return new MenuFlyoutHeaderEntry(text);
    }

    /// <summary>A header whose text follows the state it reads, including language changes.</summary>
    /// <param name="text">The header's text; tracked.</param>
    public static MenuFlyoutHeaderEntry MenuFlyoutHeader(Func<string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new MenuFlyoutHeaderEntry("") { TextBinding = text };
    }

    /// <summary>An entry that opens a submenu: under the pointer after a short rest, or with <c>Enter</c>, <c>Space</c> or the arrow pointing to the end.</summary>
    public static MenuFlyoutSubItemEntry MenuFlyoutSubItem(string text, params MenuEntry[] items) => MenuFlyoutSubItem(text, null, items);

    /// <summary>An entry with an icon that opens a submenu, enabled while <paramref name="isEnabled"/> says so.</summary>
    /// <param name="text">The text.</param>
    /// <param name="icon">A 16 px icon before the text, or null.</param>
    /// <param name="isEnabled">Whether it is enabled; tracked. Null for always.</param>
    /// <param name="items">The submenu's entries.</param>
    public static MenuFlyoutSubItemEntry MenuFlyoutSubItem(string text, VectorPath? icon, Func<bool>? isEnabled, params MenuEntry[] items)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(items);
        return new MenuFlyoutSubItemEntry(text, items, icon, isEnabled);
    }

    /// <summary>An entry with an icon that opens a submenu.</summary>
    public static MenuFlyoutSubItemEntry MenuFlyoutSubItem(string text, VectorPath? icon, params MenuEntry[] items)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(items);
        return new MenuFlyoutSubItemEntry(text, items, icon, null);
    }

    /// <summary>An entry that opens a submenu, whose label follows the state it reads, including language changes while open.</summary>
    public static MenuFlyoutSubItemEntry MenuFlyoutSubItem(Func<string> text, params MenuEntry[] items) => MenuFlyoutSubItem(text, null, null, items);

    /// <summary>An entry with an icon that opens a submenu, whose label follows the state it reads.</summary>
    /// <param name="text">The text; tracked.</param>
    /// <param name="icon">A 16 px icon before the text, or null.</param>
    /// <param name="isEnabled">Whether it is enabled; tracked. Null for always.</param>
    /// <param name="items">The submenu's entries.</param>
    public static MenuFlyoutSubItemEntry MenuFlyoutSubItem(Func<string> text, VectorPath? icon, Func<bool>? isEnabled, params MenuEntry[] items)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(items);
        return new MenuFlyoutSubItemEntry("", items, icon, isEnabled) { TextBinding = text };
    }

    /// <summary>An entry that opens a submenu whose entries are made each time it opens: recent files, the open windows, where to move something.</summary>
    /// <param name="text">The text.</param>
    /// <param name="items">
    /// Makes the entries when the submenu opens. A system's menu that is built whole before it shows (a native context
    /// menu, a tray icon's menu) calls it as it is built.
    /// </param>
    /// <param name="icon">A 16 px icon before the text, or null.</param>
    /// <param name="isEnabled">Whether it is enabled; tracked. Null for always.</param>
    public static MenuFlyoutSubItemEntry MenuFlyoutSubItem(string text, Func<MenuEntry[]> items, VectorPath? icon = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(items);
        return new MenuFlyoutSubItemEntry(text, items, icon, isEnabled);
    }

    /// <summary>An entry that opens a submenu whose entries are made each time it opens, and whose label follows the state it reads.</summary>
    /// <param name="text">The text; tracked.</param>
    /// <param name="items">Makes the entries when the submenu opens; see <see cref="MenuFlyoutSubItem(string, Func{MenuEntry[]}, VectorPath?, Func{bool}?)"/>.</param>
    /// <param name="icon">A 16 px icon before the text, or null.</param>
    /// <param name="isEnabled">Whether it is enabled; tracked. Null for always.</param>
    public static MenuFlyoutSubItemEntry MenuFlyoutSubItem(Func<string> text, Func<MenuEntry[]> items, VectorPath? icon = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(items);
        return new MenuFlyoutSubItemEntry("", items, icon, isEnabled) { TextBinding = text };
    }
}

/// <summary>
/// How one menu opens and looks, where it differs from the design's menus: WinUI's <c>MenuFlyout.Placement</c> and
/// <c>MenuFlyout.MenuFlyoutPresenterStyle</c>.
/// </summary>
public sealed class MenuFlyoutOptions
{
    /// <summary>Where a menu flyout opens beside its target; below its start corner by default. A context menu opens where it is asked for.</summary>
    public FlyoutPlacement Placement { get; init; } = FlyoutPlacement.BottomStart;

    /// <summary>
    /// What draws this menu and its submenus instead of the design's <see cref="Design.Menus"/>. A presenter derived from
    /// the design's own, overriding only its surface or an item, keeps the rest. A menu the system shows is not drawn by it.
    /// </summary>
    public MenuPresenter? Presenter { get; init; }
}

/// <summary>
/// A menu attached with <c>.MenuFlyout(...)</c> or <c>.ContextMenu(...)</c>, for accessibility and tests: its entries,
/// whether it is open, and how to open and close it.
/// </summary>
/// <remarks>
/// Accessibility: the popup's root is a menu (role menu); each entry is a menu item (role menu item; Invoke), a check
/// item (role menu item, Toggle pattern), a radio item (role radio menu item, SelectionItem), a separator (role
/// separator) or a submenu item (role menu item, ExpandCollapse, "controls" relation to its submenu). A header is not an
/// element: the entries after it, up to the next header or separator, are a group (role group) named by its text, and
/// a header with no entry after it is left out. The target of a menu flyout is a menu button: it has a "has popup:
/// menu" property, is expanded while the menu is open and then controls it. The
/// target of a context menu keeps its own role and states and offers the "show context menu" action, which opens the
/// menu below its start corner. The menu's "flows from" relation is the target.
/// </remarks>
public sealed partial class MenuBehaviour
{
    private readonly Signal<bool> _open = new(false);
    private readonly Signal<Rect> _at = new(default);
    private readonly MenuEntry[]? _items;
    private readonly Func<MenuEntry[]>? _itemsProvider;
    private readonly Func<ContextRequestedEventArgs, MenuEntry[]>? _contextItems;
    private readonly MenuPresenter? _look;
    private MenuEntry[]? _requested; // What a function made for the request that is opening the menu, until the menu is built from it.

    internal MenuBehaviour(Node target, MenuEntry[] items, bool atPoint)
        : this(target, items, itemsProvider: null, contextItems: null, atPoint)
    {
    }

    internal MenuBehaviour(Node target, Func<MenuEntry[]> itemsProvider, bool atPoint, MenuFlyoutOptions? options = null)
        : this(target, items: null, itemsProvider, contextItems: null, atPoint, options)
    {
    }

    internal MenuBehaviour(Node target, Func<ContextRequestedEventArgs, MenuEntry[]> contextItems, MenuFlyoutOptions? options = null)
        : this(target, items: null, itemsProvider: null, contextItems, atPoint: true, options)
    {
    }

    private MenuBehaviour(Node target, MenuEntry[]? items, Func<MenuEntry[]>? itemsProvider, Func<ContextRequestedEventArgs, MenuEntry[]>? contextItems, bool atPoint,
        MenuFlyoutOptions? flyout = null)
    {
        Target = target;
        IsContextMenu = atPoint;
        OwnerScope = Scope.Current;
        _items = items;
        _itemsProvider = itemsProvider;
        _contextItems = contextItems;
        _look = flyout?.Presenter;
        FlyoutPlacement placement = flyout?.Placement ?? FlyoutPlacement.BottomStart;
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
            Dismissed = () => _open.Value = false,
            Opened = FlyoutContent.FocusFirst,
            Backdrop = look.MenuBackdrop,
        };
        popup = UI.ShowPopup(() => _open.Value, () => look.AnimateMenu(new MenuLevel(this, null, TakeEntries()).Build(), popup), options);
        Popup = popup;
        popup.Behaviour = this;
        target.AttachFragment(popup);
    }

    /// <summary>The node the menu belongs to.</summary>
    public Node Target { get; }

    /// <summary>Whether the menu is a context menu (opened at a point) rather than a menu flyout (opened below its target by a click).</summary>
    public bool IsContextMenu { get; }

    /// <summary>
    /// The scope of the code that attached the menu (the component that built its target), in which the entries' actions
    /// run: an action outlives the menu that it closes, so what it awaits resumes, and a file dialog it opens belongs to
    /// the window, not to the menu's popup.
    /// </summary>
    internal Scope? OwnerScope { get; set; }

    /// <summary>
    /// The entries. A menu made with a function calls it at each read, one that takes the request with what the menu key
    /// on the target asks.
    /// </summary>
    public MenuEntry[] Items => _items ?? _itemsProvider?.Invoke() ?? (RequestFor(ContextRequestSource.Keyboard, null) is { } request ? _contextItems!(request) : []);

    /// <summary>What draws the menu and its submenus.</summary>
    internal MenuPresenter Look => _look ?? AppTheme.Design.Menus;

    /// <summary>The menu's popup.</summary>
    public PopupNode Popup { get; }

    /// <summary>The menu or context menu attached to a node, if any (also when the node's own semantics are another behaviour's); of a node with both, the one attached first.</summary>
    public static MenuBehaviour? Of(Node node) => PopupNode.FindAttached<MenuBehaviour>(node);

    /// <summary>The menu flyout attached to a node, which a click opens, if any; <see cref="Of"/> may find the node's context menu instead.</summary>
    public static MenuBehaviour? FlyoutOf(Node node) => Find(node, contextMenu: false);

    /// <summary>The context menu attached to a node, if any; <see cref="Of"/> may find the node's menu flyout instead.</summary>
    public static MenuBehaviour? ContextOf(Node node) => Find(node, contextMenu: true);

    private static MenuBehaviour? Find(Node node, bool contextMenu)
    {
        ArgumentNullException.ThrowIfNull(node);
        for (Node? n = node.AttachedFragment; n is not null; n = n.AttachedFragment)
        {
            if (n is PopupNode { Behaviour: MenuBehaviour menu } && menu.IsContextMenu == contextMenu)
                return menu;
        }

        return null;
    }

    /// <summary>Whether the menu is open; tracked.</summary>
    public bool IsOpen => _open.Value;

    /// <summary>Opens the menu below its target.</summary>
    public void Open() => _open.Value = true;

    /// <summary>
    /// Opens the menu with its top-start corner at a point of the window's content (a context menu). A function that
    /// takes the request sees one of the pointer at that point; a function that makes no entries leaves the menu closed.
    /// </summary>
    public void OpenAt(Point point)
    {
        if (RequestFor(ContextRequestSource.Pointer, point) is not { } request || MakeEntries(request))
            ShowAt(point);
    }

    private void ShowAt(Point point)
    {
        _at.Value = new Rect(point.X, point.Y, 0, 0);
        _open.Value = true;
    }

    /// <summary>Closes the menu with its submenus.</summary>
    public void Close() => _open.Value = false;

    internal Action<int>? OnHorizontalSwitch { get; set; }

    internal static MenuBehaviour AttachDynamicMenu(Node target, Func<MenuEntry[]> itemsProvider, MenuFlyoutOptions? options = null)
    {
        var menu = new MenuBehaviour(target, itemsProvider, atPoint: false, options);
        Interaction interaction = target.Interaction;
        Action? click = interaction.Click;
        interaction.Click = click is null ? menu.Open : () =>
        {
            click();
            menu.Open();
        };
        target.AddSemanticBehaviour(menu);
        return menu;
    }

    internal void OnContextRequested(ContextRequestedEventArgs e)
    {
        if (!MakeEntries(e))
            return; // Nothing to show here: the request goes on to the nodes around this one.
        ShowAt(e.Position ?? TargetCorner());
        e.Handled = true;
    }

    /// <summary>Opens the menu below the target's start corner, where the menu key opens a context menu.</summary>
    internal void OpenAtTarget()
    {
        if (RequestFor(ContextRequestSource.Keyboard, null) is not { } request || MakeEntries(request))
            ShowAt(TargetCorner());
    }

    private Point TargetCorner()
    {
        Rect bounds = Target.BoundsInWindow;
        return new Point(Target.IsRightToLeft ? bounds.Right : bounds.X, bounds.Bottom);
    }

    /// <summary>A request on the target, for a menu that code or assistive technology opens; none while it is in no window.</summary>
    private ContextRequestedEventArgs? RequestFor(ContextRequestSource source, Point? position)
    {
        if (Target.Host is not { } host)
            return null;
        var request = new ContextRequestedEventArgs(host);
        request.Reset(Target, source, position);
        return request;
    }

    /// <summary>
    /// Makes the entries a function gives for a request, in the scope of the code that attached the menu; whether there
    /// is a menu to show. A fixed menu always has one.
    /// </summary>
    private bool MakeEntries(ContextRequestedEventArgs e)
    {
        if (_items is not null)
            return true;
        Scope.Activation activation = OwnerScope is { IsDisposed: false } scope ? scope.Enter() : Scope.EnterNone();
        try
        {
            _requested = _contextItems is not null ? _contextItems(e) : _itemsProvider!();
        }
        finally
        {
            Scope.Exit(activation);
        }

        return _requested.Length > 0;
    }

    private MenuEntry[] TakeEntries()
    {
        MenuEntry[] entries = _requested ?? Items;
        _requested = null;
        return entries;
    }
}

/// <summary>One open menu or submenu: its presenter, keyboard, type-ahead and submenu timing.</summary>
internal sealed partial class MenuLevel : ISlottedAnimator
{
    /// <summary>
    /// How long the pointer rests on a submenu item before it opens, and on another item before an open submenu closes,
    /// when the system reports no menu show delay. Source: WinUI's <c>DefaultMenuShowDelay</c> (<c>MenuFlyout_Partial.h</c>).
    /// WinUI's <c>CascadingMenuHelper</c> reads the user's <c>MenuShowDelay</c> and uses it for both; so does this, through
    /// <see cref="Platform.SystemAppearance.MenuShowDelayMilliseconds"/>.
    /// </summary>
    internal const int SubMenuDelayMilliseconds = 400;

    /// <summary>
    /// The time between keystrokes that continues a type-ahead search. Ours: WinUI's menus have no type-ahead
    /// (<c>MenuFlyoutPresenter_Partial.cpp</c>); this borrows its combo box's 1 s (<c>ComboBox::HasSearchStringTimedOut</c>).
    /// </summary>
    internal const int TypeAheadMilliseconds = 1000;

    private readonly MenuBehaviour _menu;
    private readonly MenuLevel? _parent;
    private readonly MenuEntry[] _entries;
    private readonly List<Node> _items = [];
    private readonly List<MenuEntry> _itemEntries = [];
    private readonly Signal<int> _openSub = new(-1); // The index in _items of the item whose submenu is open.
    private int _pendingSub = -1;   // A submenu to open, or -2 to close the open one, when the wait ends.
    private bool _waiting;
    private int _slot = -1;
    private string _typed = string.Empty;
    private long _typedAt;
    private ColumnLayout? _column;

    public MenuLevel(MenuBehaviour menu, MenuLevel? parent, MenuEntry[] entries)
    {
        _menu = menu;
        _parent = parent;
        _entries = entries;
    }

    int ISlottedAnimator.ClockSlot
    {
        get => _slot;
        set => _slot = value;
    }

    /// <summary>The focusable items, in order, for tests.</summary>
    internal List<Node> Items => _items;

    public Node Build()
    {
        bool checks = false, icons = false;
        for (int i = 0; i < _entries.Length; i++)
        {
            checks |= _entries[i].IsCheckable;
            icons |= _entries[i].Icon is not null;
        }

        // The groups are the runs of entries between separators; a run with no entry is none.
        int groups = 0;
        for (int i = 0; i < _entries.Length; i++)
        {
            if (!_entries[i].IsSeparator && (i == 0 || _entries[i - 1].IsSeparator))
                groups++;
        }

        MenuPresenter look = _menu.Look;
        var column = new ColumnLayout();
        ColumnLayout? group = null; // The column of the group the next entries go in.
        int groupIndex = 0;
        bool wrapped = false; // Whether the presenter made any group a node of its own.
        ColumnLayout section = column; // Where the next entries go: the group's column, or the header's section in it.
        for (int i = 0; i < _entries.Length; i++)
        {
            MenuEntry entry = _entries[i];
            if (!entry.IsSeparator && group is null)
            {
                group = new ColumnLayout();
                group.AlignItems(Align.Stretch);
                section = group;
            }

            if (entry.IsSeparator)
            {
                if (group is not null)
                    wrapped |= AddGroup(column, look.Group(group, groupIndex++, groups), group); // Its entries are all in it.
                group = null;
                section = column;
                Node line = look.Separator();
                line.Interaction.Semantics = entry;
                column.Add(line);
                continue;
            }

            if (entry.IsHeader)
            {
                // A header names its section, the entries up to the next header or separator: they are a group named by
                // it, as ARIA's menu has them (a menu holds items, groups and separators, not text). The group is a
                // column of its own around the header and the section, laid out as the menu's column lays them out; the
                // header's text is left out of the tree, so that it is read once, as the group's name. A header with no
                // entry after it names nothing and starts no group.
                Node header = look.Header(entry).AccessibilityHidden();
                section = group!;
                if (i + 1 < _entries.Length && !_entries[i + 1].IsSeparator && !_entries[i + 1].IsHeader)
                {
                    section = new ColumnLayout();
                    section.AlignItems(Align.Stretch);
                    section.Interaction.Semantics = entry;
                    group!.Add(section);
                }

                section.Add(header);
                continue;
            }

            section.Add(Item(look, entry, checks, icons));
        }

        if (group is not null)
            wrapped |= AddGroup(column, look.Group(group, groupIndex, groups), group);
        _column = column;
        column.AlignItems(Align.Stretch);
        ScrollViewNode scroll = UI.ScrollView(column);
        scroll.Focusable(false);
        if (wrapped)
            scroll.PaintOutset = AppTheme.Design.Popups.ShadowMargin; // The groups' own shadows show in the popup's margin.
        NodeInput.AddBehaviorKeyDown(column, OnKey); // Inside the scroller, which would take Home, End and the arrows for scrolling.
        Node root = look.Surface(scroll, column);
        root.Interaction.Semantics = this;
        return root;
    }

    private static bool AddGroup(ColumnLayout column, Node wrapper, ColumnLayout group)
    {
        column.Add(wrapper);
        return !ReferenceEquals(wrapper, group);
    }

    private Node Item(MenuPresenter look, MenuEntry entry, bool checks, bool icons)
    {
        int index = _items.Count;
        MenuFlyoutItemNodes nodes = look.Item(entry, checks, icons);
        Node row = nodes.Row;
        row.Clickable(() => Invoke(index));
        if (entry.IsEnabled is { } enabled)
            row.Enabled(enabled);
        row.Interaction.Semantics = entry;
        var probe = new HoverProbe(this, index);
        row.AttachFragment(probe);
        probe.InteractionStateFrom(row);

        _items.Add(row);
        _itemEntries.Add(entry);
        if (entry is MenuFlyoutSubItemEntry sub)
            AttachSubMenu(row, index, sub);
        return nodes.Outer;
    }

    private void AttachSubMenu(Node row, int index, MenuFlyoutSubItemEntry sub)
    {
        PopupNode popup = null!;
        PopupPresenter look = AppTheme.Design.Popups;
        MenuPresenter menus = _menu.Look;
        Point offset = menus.SubMenuOffset;
        var options = new PopupOptions
        {
            Direction = PopupDirection.End,
            Align = PopupAlign.Start,
            Gap = menus.SubMenuGap,
            Offset = () => offset,
            Margin = look.ShadowMargin,
            Anchor = row,
            LightDismiss = false, // The menu manages it: a press elsewhere in the parent menu acts there.
            Opened = FlyoutContent.FocusFirst,
            Backdrop = look.MenuBackdrop,
        };
        popup = UI.ShowPopup(() => _openSub.Value == index, () => look.AnimateMenu(new MenuLevel(_menu, this, sub.Items).Build(), popup), options);
        if (SemanticTree.IsSupported)
            popup.Behaviour = new SubMenu(this, index, popup);
        row.AttachFragment(popup);
    }

    /// <summary>A submenu attached to its row, exposing its open state and expand/collapse actions to accessibility.</summary>
    internal sealed class SubMenu(MenuLevel level, int index, PopupNode popup)
    {
        public PopupNode Popup => popup;

        public bool IsOpen => level._openSub.Value == index;

        public void Open() => level.OpenSub(index);

        public void Close()
        {
            if (level._openSub.Peek() == index)
                level.CloseSub();
        }
    }

    private void Invoke(int index)
    {
        MenuEntry entry = _itemEntries[index];
        if (entry is MenuFlyoutSubItemEntry)
        {
            OpenSub(index);
            return;
        }

        bool closes;
        if (_menu.OwnerScope is { IsDisposed: false } scope)
        {
            Scope.Activation activation = scope.Enter();
            try
            {
                closes = entry.Invoke();
            }
            finally
            {
                Scope.Exit(activation);
            }
        }
        else
        {
            closes = entry.Invoke();
        }

        if (closes)
            _menu.Close();
    }

    private void OpenSub(int index)
    {
        CancelWait();
        SetOpenSub(index);
    }

    private void SetOpenSub(int index)
    {
        int open = _openSub.Peek();
        if (open == index)
            return;
        if (open >= 0)
            ((MenuFlyoutSubItemEntry)_itemEntries[open]).SetOpen(false);
        _openSub.Value = index;
        if (index >= 0)
            ((MenuFlyoutSubItemEntry)_itemEntries[index]).SetOpen(true);
    }

    /// <summary>Closes this level's open submenu and gives the keyboard back to its item.</summary>
    internal void CloseSub()
    {
        int open = _openSub.Peek();
        if (open < 0)
            return;
        SetOpenSub(-1);
        _items[open].Focus();
    }

    private void OnHover(int index, bool hovered)
    {
        if (!hovered)
            return;
        int open = _openSub.Peek();
        if (_itemEntries[index] is MenuFlyoutSubItemEntry && open != index)
            Wait(index);
        else if (open >= 0 && open != index)
            Wait(-2);
        else
            CancelWait();
    }

    private void Wait(int pending)
    {
        if (_items[0].Host is not { IsShowing: true } host)
            return;
        _pendingSub = pending;
        _waiting = true;
        int delay = host.SystemAppearance.MenuShowDelayMilliseconds ?? SubMenuDelayMilliseconds;
        host.Delays.WakeAt(this, host.Delays.After(TimeSpan.FromTicks(delay * TimeSpan.TicksPerMillisecond)));
    }

    private void CancelWait()
    {
        if (!_waiting)
            return;
        _waiting = false;
        if (_items.Count > 0 && _items[0].Host is { } host)
        {
            host.Delays.Cancel(this);
            host.Clock.Remove(this);
        }
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        if (!_waiting)
            return false;
        _waiting = false;
        if (_pendingSub == -2)
            SetOpenSub(-1);
        else if (_pendingSub >= 0 && _items[_pendingSub].InteractionState is { IsHovered: true })
            SetOpenSub(_pendingSub);
        return false;
    }

    private void OnKey(KeyEventArgs e)
    {
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;
        int focused = e.Target is { } target ? _items.IndexOf(target) : -1;
        bool rtl = _items.Count > 0 && _items[0].IsRightToLeft;
        NamedKey key = e.Key.Named;
        NamedKey toEnd = rtl ? NamedKey.ArrowLeft : NamedKey.ArrowRight;
        NamedKey toStart = rtl ? NamedKey.ArrowRight : NamedKey.ArrowLeft;
        switch (key)
        {
            case NamedKey.ArrowDown:
                Cycle(focused, 1);
                break;
            case NamedKey.ArrowUp:
                Cycle(focused, -1);
                break;
            case NamedKey.Home:
                Cycle(-1, 1);
                break;
            case NamedKey.End:
                Cycle(_items.Count, -1);
                break;
            case NamedKey.Tab:
                break; // Tab cycles through the items as the window's traversal does.
            default:
                if (key == toEnd && focused >= 0 && _itemEntries[focused] is MenuFlyoutSubItemEntry && _items[focused].IsEffectivelyEnabled)
                {
                    OpenSub(focused);
                    break;
                }

                if ((key == toStart || key == NamedKey.Escape) && _parent is not null)
                {
                    _parent.CloseSub(); // Back to the parent menu, which keeps its own menu open.
                    break;
                }

                if (_parent is null && _menu.OnHorizontalSwitch is { } switchMenu)
                {
                    if (key == toEnd)
                    {
                        switchMenu(1);
                        break;
                    }

                    if (key == toStart)
                    {
                        switchMenu(-1);
                        break;
                    }
                }

                if (key == NamedKey.Character && e.Key.CodePoint > ' ' && TypeAhead(e.Key.CodePoint, focused))
                    break;
                return;
        }

        e.Handled = true;
    }

    /// <summary>Moves focus to the next enabled item in a direction from an index, wrapping as WinUI's <c>CycleFocus</c> does.</summary>
    private void Cycle(int from, int step)
    {
        int count = _items.Count;
        if (count == 0)
            return;
        int start = from < 0 && step < 0 ? count : from;
        for (int k = 1; k <= count + 1; k++)
        {
            int i = ((start + (k * step)) % count + count) % count;
            if (from >= 0 && from < count && k > count)
                break;
            if (_items[i].IsEffectivelyEnabled && _items[i].Focus())
                return;
        }
    }

    /// <summary>Type-ahead: a character extends the search within a second, else starts a new one; the next item whose text starts with it gets focus.</summary>
    private bool TypeAhead(int codePoint, int focused)
    {
        if (_items.Count == 0 || _items[0].Host is not { } host)
            return false;
        long now = host.Delays.Now;
        string ch = char.ConvertFromUtf32(codePoint);
        bool continues = _typed.Length > 0 && now - _typedAt < TypeAheadMilliseconds * TimeSpan.TicksPerMillisecond;
        _typed = continues ? _typed + ch : ch;
        _typedAt = now;
        int count = _items.Count;
        int start = continues ? Math.Max(focused, 0) : focused + 1;
        for (int k = 0; k < count; k++)
        {
            int i = (start + k) % count;
            if (_items[i].IsEffectivelyEnabled && _itemEntries[i].Text.StartsWith(_typed, StringComparison.CurrentCultureIgnoreCase))
            {
                _items[i].Focus();
                return true;
            }
        }

        return false;
    }

    /// <summary>Follows an item's hover, for the submenu timing.</summary>
    private sealed class HoverProbe : Node
    {
        private readonly MenuLevel _level;
        private readonly int _index;
        private bool _hovered;

        public HoverProbe(MenuLevel level, int index)
        {
            _level = level;
            _index = index;
            MarkAsFragment();
        }

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;

        /// <inheritdoc/>
        protected internal override void OnStateSourceChanged()
        {
            bool hovered = _level._items[_index].InteractionState is { IsHovered: true };
            if (hovered == _hovered)
                return;
            _hovered = hovered;
            _level.OnHover(_index, hovered);
        }

        /// <inheritdoc/>
        protected override void OnUnmount()
        {
            _level.CancelWait();
            if (_level._openSub.Peek() == _index)
                _level.SetOpenSub(-1); // The menu closed with its submenu; the entry may be shown again.
        }
    }
}

public static partial class Modifiers
{
    /// <summary>
    /// Gives a menu entry the key chord that runs it, as a <c>KeyboardAccelerator</c> does in WinUI. The menu shows it as
    /// the system writes shortcuts (<c>Ctrl+S</c>, <c>⌘S</c> on Apple systems) unless the entry was given an accelerator's
    /// text. In a <see cref="UI.MenuBar(MenuBarItem[])"/> the chord runs the entry from anywhere in the bar's window
    /// while the entry, its submenus and its top-level item are enabled, and in the system's menu bar it is the item's key
    /// equivalent.
    /// </summary>
    /// <remarks>
    /// A menu flyout or a context menu only shows it: what it runs on depends on where the menu was opened. Register it
    /// there with <see cref="InputModifiers.Shortcut{T}(T, KeyChord, Action)"/> on the node the command belongs to, which also wins
    /// over a menu bar's when the focus is in that node.
    /// </remarks>
    /// <param name="entry">The entry.</param>
    /// <param name="chord">The chord; write the system's own modifier as <see cref="KeyModifiers.Primary"/>. The name of a physical key is not shown.</param>
    public static T WithShortcut<T>(this T entry, KeyChord chord)
        where T : MenuEntry
    {
        ArgumentNullException.ThrowIfNull(entry);
        entry.Shortcut = chord;
        return entry;
    }

    /// <summary>
    /// Attaches a menu to the node, opened by a click (or <c>Enter</c> or <c>Space</c>) below its start corner: WinUI's
    /// <c>MenuFlyout</c> as a button's flyout. The node becomes clickable if it was not and keeps any click it had.
    /// </summary>
    /// <param name="node">The target.</param>
    /// <param name="items">The entries: <see cref="UI.MenuFlyoutItem(string, Action, VectorPath?, string?, Func{bool}?)"/>,
    /// <see cref="UI.ToggleMenuFlyoutItem(string, Func{bool}, Action{bool}, VectorPath?, string?, Func{bool}?)"/>,
    /// <see cref="UI.RadioMenuFlyoutItem(string, Func{bool}, Action, VectorPath?, string?, Func{bool}?)"/>, <see cref="UI.MenuFlyoutSeparator"/>,
    /// <see cref="UI.MenuFlyoutHeader(string)"/>,
    /// <see cref="UI.MenuFlyoutSubItem(string, MenuEntry[])"/>.</param>
    /// <remarks>
    /// <para>
    /// Look (<see cref="MenuPresenter"/>): the flyout's presenter with padding 0, 2, 0, 2, at least 96 x 32; items with a
    /// 4, 2, 4, 2 margin and 11, 4, 11, 5 padding, 14 px text; when any entry checks, a 28 px column for the check mark
    /// (12 px) or the radio dot, and when any has an icon, a 28 px column for 16 px icons; accelerator text 12 px in the
    /// secondary colour 24 px after the text; a 12 px chevron for submenus; 1 px separators; headers in 12 px secondary
    /// text, starting where an item's content starts.
    /// </para>
    /// <para>
    /// Keyboard: the first item has focus when the menu opens (keyboard focus if the keyboard opened it); up and down
    /// move through the enabled items, wrapping, past separators and headers, which take no focus; <c>Home</c> and
    /// <c>End</c>; <c>Enter</c> or <c>Space</c> invokes; the arrow towards the end opens a submenu with focus on its first
    /// item and the arrow towards the start or <c>Escape</c> closes it (mirrored in right-to-left layout); <c>Escape</c>
    /// closes the menu; typed letters move to the next item that starts with what was typed within a second (a header's
    /// text is not searched). Under the pointer, a submenu opens after the
    /// system's menu show delay (<see cref="Platform.SystemAppearance.MenuShowDelayMilliseconds"/>, 400 ms where the system
    /// reports none), and an open one closes after the same delay once the pointer rests on another item.
    /// </para>
    /// <para>
    /// A menu taller than the screen is shrunk to it and scrolls. Invoking an item closes the menu and its submenus.
    /// It slides open over 250 ms and fades out over 83 ms (WinUI's <c>MenuPopupThemeTransition</c>).
    /// </para>
    /// </remarks>
    public static T MenuFlyout<T>(this T node, params MenuEntry[] items)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(items);
        return MenuFlyoutCore(node, items);
    }

    /// <summary>
    /// Attaches a menu whose entries are made each time it opens, as an overflow menu's are: a click on the node (or
    /// <c>Enter</c> or <c>Space</c> while it has focus) opens <paramref name="items"/>' entries below it, otherwise as
    /// <see cref="MenuFlyout{T}(T, MenuEntry[])"/>.
    /// </summary>
    /// <param name="node">The target.</param>
    /// <param name="items">Makes the entries when the menu opens.</param>
    public static T MenuFlyout<T>(this T node, Func<MenuEntry[]> items)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(items);
        MenuBehaviour.AttachDynamicMenu(node, items);
        return node;
    }

    /// <summary>
    /// Attaches a menu with a placement or a look of its own, whose entries are made each time it opens; otherwise as
    /// <see cref="MenuFlyout{T}(T, MenuEntry[])"/>.
    /// </summary>
    /// <param name="node">The target.</param>
    /// <param name="items">Makes the entries when the menu opens.</param>
    /// <param name="options">What differs from the design's menus.</param>
    public static T MenuFlyout<T>(this T node, Func<MenuEntry[]> items, MenuFlyoutOptions options)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(options);
        MenuBehaviour.AttachDynamicMenu(node, items, options);
        return node;
    }

    private static T MenuFlyoutCore<T>(T node, MenuEntry[] items)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(items);
        var menu = new MenuBehaviour(node, items, atPoint: false);
        Interaction interaction = node.Interaction;
        Action? click = interaction.Click;
        interaction.Click = click is null ? menu.Open : () =>
        {
            click();
            menu.Open();
        };
        node.AddSemanticBehaviour(menu);
        return node;
    }

    /// <summary>
    /// Gives the node a context menu (WinUI's <c>ContextFlyout</c>): it opens at the pointer on a secondary click (on
    /// release on Windows), a <c>Control</c>-click on Apple systems or a long press, and below the node's start corner
    /// on the menu key or <c>Shift</c>+<c>F10</c> while the node or something in it has focus. It is the same menu as
    /// <see cref="MenuFlyout{T}(T, MenuEntry[])"/>.
    /// </summary>
    /// <remarks>
    /// Accessibility: the node keeps its own role and states (a context menu does not make it a menu button) and offers
    /// the "show context menu" action, which opens the menu below its start corner.
    /// </remarks>
    public static T ContextMenu<T>(this T node, params MenuEntry[] items)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(items);
        return AttachContextMenu(node, new MenuBehaviour(node, items, atPoint: true));
    }

    /// <summary>
    /// Gives the node a context menu whose entries are made each time it opens, otherwise as
    /// <see cref="ContextMenu{T}(T, MenuEntry[])"/>: commands that depend on what is selected, or a list of folders.
    /// </summary>
    /// <param name="node">The target.</param>
    /// <param name="items">
    /// Makes the entries when the menu is asked for. When it makes none, the menu does not open and the request goes on to
    /// the nodes around this one, which may have menus of their own.
    /// </param>
    /// <param name="options">What differs from the design's menus: the presenter of this one.</param>
    public static T ContextMenu<T>(this T node, Func<MenuEntry[]> items, MenuFlyoutOptions? options = null)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(items);
        return AttachContextMenu(node, new MenuBehaviour(node, items, atPoint: true, options));
    }

    /// <summary>
    /// Gives the node a context menu whose entries are made for each request, otherwise as
    /// <see cref="ContextMenu{T}(T, MenuEntry[])"/>: one menu for a canvas, a chart or a list, whose commands depend on
    /// what is under the pointer.
    /// </summary>
    /// <param name="node">The target.</param>
    /// <param name="items">
    /// Makes the entries for a request, which says how the user asked (<see cref="ContextRequestedEventArgs.Source"/>),
    /// where the pointer was (<see cref="ContextRequestedEventArgs.Position"/>, none for the keyboard and assistive
    /// technology) and which node it concerns (<see cref="ContextRequestedEventArgs.Target"/>). When it makes none, the
    /// menu does not open and the request goes on to the nodes around this one.
    /// </param>
    /// <param name="options">What differs from the design's menus: the presenter of this one.</param>
    public static T ContextMenu<T>(this T node, Func<ContextRequestedEventArgs, MenuEntry[]> items, MenuFlyoutOptions? options = null)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(items);
        return AttachContextMenu(node, new MenuBehaviour(node, items, options));
    }

    private static T AttachContextMenu<T>(T node, MenuBehaviour menu)
        where T : Node
    {
        node.OnContextRequested(menu.OnContextRequested);
        node.AddSemanticBehaviour(menu);
        return node;
    }
}
