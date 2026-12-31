using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

/// <summary>A move of the current item that a key asks for; see <see cref="ItemSource{TKey}.Move"/>.</summary>
public enum ItemMove : byte
{
    /// <summary>The <c>Up</c> arrow.</summary>
    Up,

    /// <summary>The <c>Down</c> arrow.</summary>
    Down,

    /// <summary>The <c>Left</c> arrow, whatever the layout direction.</summary>
    Left,

    /// <summary>The <c>Right</c> arrow, whatever the layout direction.</summary>
    Right,

    /// <summary><c>Page Up</c>: a viewport back.</summary>
    PageUp,

    /// <summary><c>Page Down</c>: a viewport on.</summary>
    PageDown,

    /// <summary><c>Home</c>: the first item.</summary>
    First,

    /// <summary><c>End</c>: the last item.</summary>
    Last,
}

/// <summary>
/// The items an <see cref="ItemNavigator{TKey}"/> moves over, by index: what they are, and which one lies in which direction
/// from another. The lists have one of their own (<c>.ItemNavigation(...)</c>); an arrangement of items the core does not
/// know, such as a board of columns, derives one.
/// </summary>
/// <typeparam name="TKey">The type of the items' keys.</typeparam>
public abstract class ItemSource<TKey>
    where TKey : notnull
{
    /// <summary>The number of items.</summary>
    public abstract int Count { get; }

    /// <summary>The key of the item at an index.</summary>
    public abstract TKey KeyAt(int index);

    /// <summary>The index of the item with a key, or -1 if there is none.</summary>
    public abstract int IndexOf(TKey key);

    /// <summary>The first item in view, where the keyboard starts when no item is current.</summary>
    public virtual int FirstVisibleIndex => 0;

    /// <summary>
    /// Whether the item at an index can be the current one and be selected: not a disabled item, a group's header or a
    /// placeholder. <see cref="Move"/> passes over the others.
    /// </summary>
    public virtual bool IsEnabled(int index) => true;

    /// <summary>
    /// The index a key moves to from an item: the same index if there is nothing further that way, or -1 if the key means
    /// nothing in this arrangement (<c>Left</c> in a column), which leaves it to the nodes around.
    /// </summary>
    public abstract int Move(int index, ItemMove move);

    /// <summary>The text typing matches, or <see langword="null"/> for an item it passes over.</summary>
    public virtual string? TextOf(int index) => null;

    /// <summary>The node that shows an item, or <see langword="null"/> while it has none.</summary>
    public virtual Node? NodeOf(int index) => null;

    /// <summary>Scrolls an item into view.</summary>
    public virtual void Reveal(int index)
    {
        if (NodeOf(index) is { } node)
            Scroller.BringIntoView(node);
    }

    /// <summary>Invokes an item: it was clicked, or <c>Enter</c> was pressed on it. Returns whether invoking does anything.</summary>
    public virtual bool Invoke(int index) => false;

    /// <summary>
    /// The item's 1-based position and the number of items it is one of, as assistive technologies tell them: among the
    /// items that can be reached unless a source says otherwise; (0, 0) for an item without one.
    /// </summary>
    public virtual (int Position, int Size) PositionInSet(int index) => (index + 1, Count);

    /// <summary>
    /// Whether the items' nodes take the focus themselves, as a grid's tiles do. The control then says when a node of its own
    /// has it, passes the keys on (<see cref="ItemNavigator{TKey}.HandleKey"/>) and moves the focus in <see cref="Reveal"/>.
    /// </summary>
    internal virtual bool ItemsTakeFocus => false;

    /// <summary>Whether typing moves to an item; otherwise typed characters are left to the nodes around.</summary>
    internal virtual bool HasText => true;

    /// <summary>Whether the keyboard is on the items, and not on a part of the control that has keys of its own, such as a table's header.</summary>
    internal virtual bool TakesKeys => true;

    /// <summary>
    /// Whether the keyboard can be at an index: at any item that can be selected, and at places that are not items, such as
    /// the header of a collapsed group. A range does not start from those.
    /// </summary>
    internal virtual bool CanBeCurrent(int index) => IsEnabled(index);

    /// <summary>The node that shows the focus for the current item, or <see langword="null"/> if the source shows it itself.</summary>
    internal virtual Node? FocusNodeOf(int index) => NodeOf(index);

    /// <summary>Describes the node that keeps the focus: a list box, or a list when nothing can be selected.</summary>
    internal virtual void DescribeOwner(SemanticsBuilder semantics, SelectionMode mode) =>
        semantics.Role(mode == SelectionMode.None ? SemanticRole.List : SemanticRole.ListBox);

    /// <summary>Describes an item's node; its position and its selected state are the navigator's to tell.</summary>
    internal virtual void DescribeItem(int index, SemanticsBuilder semantics, SelectionMode mode) =>
        semantics.Role(mode == SelectionMode.None ? SemanticRole.ListItem : SemanticRole.ListBoxOption);

    /// <summary>Does what an assistive technology asks of an item, other than to click it.</summary>
    internal virtual bool PerformItem(int index, SemanticAction action) => false;

    /// <summary>Whether the user can put the items in another order, which <c>Alt</c>+<c>Shift</c> and an arrow then does.</summary>
    internal virtual bool CanReorder => false;

    /// <summary>
    /// Asks the application to move an item one place among the others: the arrow's way along the items, up and left being
    /// back.
    /// </summary>
    /// <param name="index">The item's index.</param>
    /// <param name="move">The arrow.</param>
    /// <returns>Whether the application was asked: not at an end, nor for a move it does not allow.</returns>
    internal virtual bool Reorder(int index, ItemMove move) => false;

    /// <summary>Handles a key the arrangement has a use of its own for, before the navigator does, as a tree expands an item.</summary>
    /// <param name="index">The index of the current item.</param>
    /// <param name="e">The key.</param>
    /// <returns>Whether the key was used.</returns>
    public virtual bool OnKey(int index, KeyEventArgs e) => false;

    /// <summary>The nearest item that can be current, from an index on in a direction (1 or -1), the index included; -1 if there is none.</summary>
    protected int NextEnabled(int index, int step)
    {
        for (int i = index; i >= 0 && i < Count; i += step)
        {
            if (IsEnabled(i))
                return i;
        }

        return -1;
    }

    /// <summary>
    /// A move along a sequence: a step for the arrow that goes that way, a page of <paramref name="page"/> items, or an
    /// end, passing over items that cannot be current. The other arrows are -1.
    /// </summary>
    /// <param name="index">The index to move from.</param>
    /// <param name="move">The move.</param>
    /// <param name="back">The arrow that goes back.</param>
    /// <param name="on">The arrow that goes on.</param>
    /// <param name="page">The number of items a page key passes.</param>
    protected int MoveAlong(int index, ItemMove move, ItemMove back, ItemMove on, int page)
    {
        int to;
        if (move == back)
            to = NextEnabled(index - 1, -1);
        else if (move == on)
            to = NextEnabled(index + 1, 1);
        else
        {
            switch (move)
            {
                case ItemMove.PageUp:
                    to = NextEnabled(Math.Max(0, index - page), 1);
                    break;
                case ItemMove.PageDown:
                    to = NextEnabled(Math.Min(Count - 1, index + page), -1);
                    break;
                case ItemMove.First:
                    to = NextEnabled(0, 1);
                    break;
                case ItemMove.Last:
                    to = NextEnabled(Count - 1, -1);
                    break;
                default:
                    return -1;
            }
        }

        return to < 0 ? index : to;
    }
}

/// <summary>
/// Selecting items and moving among them: a selection, a current item, and what the pointer and the keyboard do to them, for
/// items shown any way at all. A list view and a tree are this and a look; <c>.ItemNavigation(navigator)</c> gives it to a
/// <c>List</c>, a <c>HierarchyList</c> or a <c>For</c> whose rows are the application's own.
/// </summary>
/// <remarks>
/// <para>
/// <b>One <c>Tab</c> stop.</b> The node the navigator is attached to (the list) takes the focus and the items do not: the
/// current item is where the arrows go from. While the keyboard has the focus there, the current item's node shows it as if
/// it had it: its <c>.FocusVisible(...)</c> style applies and its tooltip opens, and the menu key opens its context menu.
/// </para>
/// <para>
/// <b>Input</b> is WinUI's <c>ListViewBase</c>: see <see cref="SelectionMode"/> for clicks, <c>Space</c>, the arrows,
/// <c>Control</c> (<c>Command</c> on macOS) and <c>Shift</c>. <c>Home</c>, <c>End</c>, <c>Page Up</c> and <c>Page Down</c>
/// move further, <c>Enter</c> invokes, <c>Control</c>+<c>A</c> selects everything, and typing moves to the next item that
/// starts with what was typed (<see cref="TypeAhead"/>); <c>Space</c> adds to a text being typed, unless it would toggle an
/// item. In a list whose items can be put in order (<c>.OnReorder(...)</c>), <c>Alt</c>+<c>Shift</c> and an arrow moves the
/// current item, and those selected with it, by one place.
/// </para>
/// <para>
/// A template reads <see cref="IsSelected"/> and <see cref="ShowsFocus"/> in a function to follow them:
/// <c>Text(f.Name).Style(() =&gt; navigator.IsSelected(f.Id) ? Chosen : Plain)</c>.
/// </para>
/// </remarks>
/// <typeparam name="TKey">The type of the items' keys.</typeparam>
public sealed class ItemNavigator<TKey>
    where TKey : notnull
{
    private readonly Signal<int> _version = new(0);
    private readonly Func<int, TKey> _keyAt;
    private readonly Func<TKey, int> _indexOf;
    private readonly Func<int, bool> _isEnabled;
    private readonly Func<int, string?> _textAt;
    private readonly TypeAhead _typeAhead = new();
    private ItemSource<TKey>? _source;
    private Node? _owner;
    private Node? _shown; // The item's node that was given the focus-visible state.
    private TKey _current = default!;
    private bool _hasCurrent;
    private bool _focused;
    private bool _focusVisible;

    /// <summary>Creates a navigator over a selection it keeps.</summary>
    /// <param name="mode">How many items can be selected.</param>
    public ItemNavigator(SelectionMode mode = SelectionMode.Single)
        : this(new ItemSelection<TKey>(mode))
    {
    }

    /// <summary>Creates a navigator whose selection is the application's state.</summary>
    /// <param name="mode">How many items can be selected.</param>
    /// <param name="selected">Reads the selected keys; tracked.</param>
    /// <param name="select">Stores a new set of selected keys.</param>
    public ItemNavigator(SelectionMode mode, Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select)
        : this(new ItemSelection<TKey>(mode, selected, select))
    {
    }

    /// <summary>Creates a navigator over a selection.</summary>
    /// <param name="selection">The selection.</param>
    public ItemNavigator(ItemSelection<TKey> selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        Selection = selection;
        _keyAt = i => _source!.KeyAt(i);
        _indexOf = k => _source!.IndexOf(k) is >= 0 and int i && (_source.IsEnabled(i) || !_source.CanBeCurrent(i)) ? i : -1;
        _isEnabled = i => _source!.IsEnabled(i);
        _textAt = i => _source!.IsEnabled(i) ? _source.TextOf(i) : null;
    }

    /// <summary>The selection.</summary>
    public ItemSelection<TKey> Selection { get; }

    /// <summary>The items, once the navigator is attached to a node.</summary>
    public ItemSource<TKey>? Source => _source;

    /// <summary>The current item's key, if there is one; tracked.</summary>
    public (bool HasItem, TKey Key) CurrentItem
    {
        get
        {
            _ = _version.Value;
            return (_hasCurrent, _current);
        }
    }

    /// <summary>Whether an item is selected; tracked.</summary>
    /// <param name="key">The item's key.</param>
    public bool IsSelected(TKey key) => Selection.Contains(key);

    /// <summary>Whether an item is the current one; tracked.</summary>
    /// <param name="key">The item's key.</param>
    public bool IsCurrent(TKey key)
    {
        _ = _version.Value;
        return _hasCurrent && EqualityComparer<TKey>.Default.Equals(_current, key);
    }

    /// <summary>Whether an item is the current one while the keyboard has the focus here: where a focus visual shows; tracked.</summary>
    /// <param name="key">The item's key.</param>
    public bool ShowsFocus(TKey key) => IsCurrent(key) && _focusVisible;

    /// <summary>
    /// Has a node take the focus and the keyboard for the items of a source. A navigator is attached once; the lists do it
    /// with <c>.ItemNavigation(...)</c>, and a control of its own calls it with its source, then <see cref="AttachItem"/> for
    /// each item's node.
    /// </summary>
    /// <param name="owner">The node that takes the focus: the list.</param>
    /// <param name="source">The items.</param>
    /// <exception cref="InvalidOperationException">The navigator is attached already.</exception>
    public void Attach(Node owner, ItemSource<TKey> source)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(source);
        if (_owner is not null)
            throw new InvalidOperationException("The navigator is attached to a node already.");
        _owner = owner;
        _source = source;
        if (source.ItemsTakeFocus)
            return;
        NodeInput input = NodeInput.Of(owner);
        input.Focusability = Focusability.Focusable;
        input.KeyboardContextTarget = ContextTarget;
        owner.OnControlKeyDown(OnKey, first: true);
        var probe = new FocusProbe(this);
        owner.AttachFragment(probe);
        owner.Interaction.AddFollower(probe);
        owner.Interaction.Semantics ??= new OwnerSemantics(this);
    }

    /// <summary>
    /// Makes a node an item's: a click on it is a <see cref="Press"/>, it shows the focus while the item is current, and
    /// assistive technologies read it as an item with its selected state and position. The lists do it for their rows.
    /// </summary>
    /// <param name="node">The item's node.</param>
    /// <param name="key">The item's key.</param>
    public void AttachItem(Node node, TKey key)
    {
        ArgumentNullException.ThrowIfNull(node);
        Interaction interaction = node.Interaction;
        interaction.Click += () =>
        {
            if (_source?.IndexOf(key) is >= 0 and int index)
                Press(index, node.Host?.PressModifiers ?? KeyModifiers.None);
        };
        interaction.Semantics ??= new ItemSemantics(this, key);
        NodeCreated(key, node);
    }

    /// <summary>Makes an item current and scrolls it into view, without selecting it.</summary>
    /// <param name="key">The item's key.</param>
    /// <exception cref="ArgumentException">No item has the key.</exception>
    public void MoveCurrent(TKey key)
    {
        int index = _source?.IndexOf(key) ?? -1;
        if (index < 0)
            throw new ArgumentException("No item has the key.", nameof(key));
        SetCurrent(key);
        _source!.Reveal(index);
    }

    /// <summary>
    /// What a click on an item does: makes it current and selects it as the modifiers held say, and without them invokes it.
    /// </summary>
    /// <param name="index">The item's index.</param>
    /// <param name="modifiers">The modifier keys held.</param>
    public void Press(int index, KeyModifiers modifiers = KeyModifiers.None)
    {
        if (Choose(index, modifiers))
            _source!.Invoke(index);
    }

    /// <summary>
    /// <see cref="Press"/> without invoking, for a control whose items are invoked by a double click. Returns whether the
    /// item can be invoked: it is enabled and no modifier was held.
    /// </summary>
    internal bool Choose(int index, KeyModifiers modifiers)
    {
        if (_source is not { } source || (uint)index >= (uint)source.Count || !source.IsEnabled(index))
            return false;
        bool toggle = (modifiers & Primary) != 0;
        bool range = (modifiers & KeyModifiers.Shift) != 0;
        Select(index, range, toggle);
        return !range && !toggle;
    }

    /// <summary>Makes an item current and selects it as a click without modifiers does, without invoking it.</summary>
    /// <param name="index">The item's index.</param>
    public void Select(int index)
    {
        if (_source is { } source && (uint)index < (uint)source.Count && source.IsEnabled(index))
            Select(index, range: false, toggle: false);
    }

    private void Select(int index, bool range, bool toggle)
    {
        ItemSource<TKey> source = _source!;
        TKey key = source.KeyAt(index);
        SetCurrent(key);
        bool toggles = Selection.Mode == SelectionMode.Toggle;
        if (range)
            Selection.SelectRange(index, source.Count, _keyAt, _indexOf, add: toggle || toggles, _isEnabled);
        else if (toggle || toggles)
            Selection.Toggle(key);
        else
            Selection.SelectOnly(key);
    }

    private KeyModifiers Primary => _owner?.Host?.Input.PrimaryModifier ?? KeyModifiers.Control;

    /// <summary>Makes an item current and does nothing else.</summary>
    internal void SetCurrent(TKey key)
    {
        _current = key;
        _hasCurrent = true;
        Changed();
    }

    /// <summary>Has no item current.</summary>
    internal void ClearCurrent()
    {
        _current = default!;
        _hasCurrent = false;
        Changed();
    }

    /// <summary><see cref="CurrentItem"/>, not tracked.</summary>
    internal (bool HasItem, TKey Key) CurrentUntracked => (_hasCurrent, _current);

    /// <summary>Whether the owner has the keyboard's focus and shows it; tracked.</summary>
    internal bool IsFocusVisible
    {
        get
        {
            _ = _version.Value;
            return _focusVisible;
        }
    }

    private void Changed() => Changed(_focusVisible ? CurrentNode() : null);

    private void Changed(Node? shows)
    {
        ShowFocus(shows);
        _version.Value = _version.Peek() + 1;
    }

    // ---- The current item's node ----

    /// <summary>The node of the current item while the list has the focus: what an assistive technology is told is active; tracked.</summary>
    internal Node? ActiveNode
    {
        get
        {
            _ = _version.Value;
            return _focused ? CurrentNode() : null;
        }
    }

    private Node? CurrentNode() =>
        _hasCurrent && _source is { } source && source.IndexOf(_current) is >= 0 and int index ? source.FocusNodeOf(index) : null;

    /// <summary>An item's node was made: it leaves the focus to the owner, and the current item's shows it.</summary>
    internal void NodeCreated(TKey key, Node node)
    {
        NodeInput.Of(node).Focusability = Focusability.NotFocusable;
        if (!_hasCurrent || !_focused || !EqualityComparer<TKey>.Default.Equals(_current, key))
            return;
        node.AttachFragment(new MountProbe(this, key));
    }

    /// <summary>The current item's node, made again, is in the list: it shows the focus, and what is on it (a tooltip) hears so.</summary>
    private void NodeMounted(TKey key, Node node)
    {
        if (_focused && _hasCurrent && EqualityComparer<TKey>.Default.Equals(_current, key))
            Changed(_focusVisible ? node : null);
    }

    private void ShowFocus(Node? node)
    {
        if (node == _shown)
            return;
        SetFocusVisible(_shown, false);
        _shown = node;
        SetFocusVisible(node, true);
    }

    private static void SetFocusVisible(Node? node, bool visible)
    {
        if (node?.InteractionState is not { } interaction || interaction.IsFocusVisible == visible)
            return;
        interaction.IsFocusVisible = visible;
        interaction.OnStateChanged(node, interaction.FocusVisible);
    }

    /// <summary>
    /// The node the menu key asks for a context menu: what in the current item has one (its content, or the item itself),
    /// since the focus is on the list and not in the item.
    /// </summary>
    private Node? ContextTarget() => CurrentNode() is { } node
        ? FindContext(node) ?? (node.InteractionState?.Input?.ContextRequested is not null ? node : null)
        : null;

    private static Node? FindContext(Node node)
    {
        foreach (Node child in node.Children)
        {
            if (!child.IsVisible)
                continue;
            if (child.InteractionState?.Input?.ContextRequested is not null)
                return child;
            if (FindContext(child) is { } found)
                return found;
        }

        return null;
    }

    private void OnFocusStateChanged()
    {
        Interaction? state = _owner!.InteractionState;
        bool focused = state is { IsFocused: true };
        bool visible = state is { IsFocusVisible: true };
        if (focused == _focused && visible == _focusVisible)
            return;
        _focused = focused;
        _focusVisible = visible;
        if (visible && _source is { } source && (!_hasCurrent || source.IndexOf(_current) < 0) && StartIndex() is >= 0 and int start)
        {
            _current = source.KeyAt(start);
            _hasCurrent = true;
        }

        Changed();
    }

    /// <summary>The item the keyboard starts from when none is current: the first in view that can be.</summary>
    private int StartIndex()
    {
        ItemSource<TKey> source = _source!;
        int count = source.Count;
        if (count == 0)
            return -1;
        int first = Math.Clamp(source.FirstVisibleIndex, 0, count - 1);
        for (int n = 0; n < count; n++)
        {
            int i = (first + n) % count;
            if (source.CanBeCurrent(i))
                return i;
        }

        return -1;
    }

    // ---- Keyboard ----

    private void OnKey(KeyEventArgs e)
    {
        if (e.Target == _owner)
            HandleKey(e);
    }

    /// <summary>Does what a key pressed on the list, or on an item's node that has the focus, asks for.</summary>
    internal void HandleKey(KeyEventArgs e)
    {
        if (e.Handled || _source is not { TakesKeys: true } source || source.Count == 0)
            return;
        KeyModifiers modifiers = e.Modifiers;
        if ((modifiers & KeyModifiers.Alt) != 0)
        {
            Reorder(e);
            return;
        }

        int index = _hasCurrent ? source.IndexOf(_current) : -1;
        if (index < 0)
            index = StartIndex();
        if (index < 0)
            return;
        if (source.OnKey(index, e))
        {
            e.Handled = true;
            return;
        }

        bool shift = (modifiers & KeyModifiers.Shift) != 0;
        bool control = (modifiers & Primary) != 0;
        Key key = e.Key;
        ItemMove move;
        switch (key.Named)
        {
            case NamedKey.ArrowUp:
                move = ItemMove.Up;
                break;
            case NamedKey.ArrowDown:
                move = ItemMove.Down;
                break;
            case NamedKey.ArrowLeft:
                move = ItemMove.Left;
                break;
            case NamedKey.ArrowRight:
                move = ItemMove.Right;
                break;
            case NamedKey.PageUp:
                move = ItemMove.PageUp;
                break;
            case NamedKey.PageDown:
                move = ItemMove.PageDown;
                break;
            case NamedKey.Home:
                move = ItemMove.First;
                break;
            case NamedKey.End:
                move = ItemMove.Last;
                break;
            case NamedKey.Enter:
                e.Handled = source.IsEnabled(index) && source.Invoke(index);
                return;
            default:
                e.Handled = OnCharacter(index, key, modifiers, shift, control);
                return;
        }

        int to = source.Move(index, move);
        if (to < 0)
            return;
        if (to != index || move >= ItemMove.PageUp)
            MoveTo(to, shift, control);
        e.Handled = true;
    }

    /// <summary><c>Alt</c>+<c>Shift</c> and an arrow: moves the current item, and the others selected with it, among the items.</summary>
    private void Reorder(KeyEventArgs e)
    {
        // Source: ListViewBaseItem_Partial.cpp, OnKeyDown: Alt+Shift without Control; the key is used whether anything moved or not.
        if (e.Modifiers != (KeyModifiers.Alt | KeyModifiers.Shift) || _source is not { CanReorder: true } source || !_hasCurrent ||
            source.IndexOf(_current) is not (>= 0 and int index) || !source.IsEnabled(index))
            return;
        ItemMove move;
        switch (e.Key.Named)
        {
            case NamedKey.ArrowUp:
                move = ItemMove.Up;
                break;
            case NamedKey.ArrowDown:
                move = ItemMove.Down;
                break;
            case NamedKey.ArrowLeft:
                move = ItemMove.Left;
                break;
            case NamedKey.ArrowRight:
                move = ItemMove.Right;
                break;
            default:
                return;
        }

        e.Handled = true;
        TKey key = _current;
        if (!source.Reorder(index, move))
            return;
        Reactive.Flush(); // The items as the application has put them, to scroll to the one moved.
        if (source.IndexOf(key) is not (>= 0 and int at))
            return;
        source.Reveal(at);
        if (at == index)
            return;
        (int position, int count) = source.PositionInSet(at);
        ItemDrag.MovedByKeyboard(_owner!, position, count);
    }

    private bool OnCharacter(int index, Key key, KeyModifiers modifiers, bool shift, bool control)
    {
        ItemSource<TKey> source = _source!;
        TimeSpan now = _owner!.Host?.Clock.Now ?? TimeSpan.Zero;
        if (key == Key.Space && !(modifiers == KeyModifiers.None && Selection.Mode != SelectionMode.Toggle && _typeAhead.IsSearching(now)))
        {
            if (source.IsEnabled(index))
                Select(index, shift, control);
            return true;
        }

        if (control && !shift && key.IsCharacter && key.CodePoint is 'a' or 'A')
        {
            Selection.SelectAll(source.Count, _keyAt, _isEnabled);
            return true;
        }

        if (!source.HasText || (modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0 || !key.IsCharacter || key.CodePoint < ' ')
            return false;
        int found = _typeAhead.Find(key.CodePoint, now, source.Count, index, _textAt);
        if (found >= 0)
            MoveTo(found, shift: false, control: false);
        return true; // Typed characters are the list's, even when nothing matches.
    }

    /// <summary>Makes the item at an index current, as the keyboard does: scrolled into view and, unless the mode or the modifiers say otherwise, selected.</summary>
    internal void MoveTo(int index, bool shift, bool control)
    {
        ItemSource<TKey> source = _source!;
        TKey key = source.KeyAt(index);
        source.Reveal(index);
        if (shift)
            Select(index, range: true, toggle: control);
        else if (control || Selection.Mode == SelectionMode.Toggle)
        {
            SetCurrent(key);
            if (Selection.Mode == SelectionMode.Toggle)
                Selection.SetAnchor(key); // WinUI's Multiple: a range starts where the keyboard last was.
        }
        else
            Select(index, range: false, toggle: false);
    }

    private sealed class OwnerSemantics(ItemNavigator<TKey> navigator) : ISemanticBehaviour
    {
        void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
        {
            navigator._source!.DescribeOwner(semantics, navigator.Selection.Mode);
            semantics.Multiselectable(navigator.Selection.AllowsMultiple).ActiveDescendant(navigator.ActiveNode);
        }

        bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
    }

    private sealed class ItemSemantics(ItemNavigator<TKey> navigator, TKey key) : ISemanticBehaviour
    {
        void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
        {
            if (navigator._source is not { } source || source.IndexOf(key) is not (>= 0 and int index))
                return;
            SelectionMode mode = navigator.Selection.Mode;
            source.DescribeItem(index, semantics, mode);
            (int position, int size) = source.PositionInSet(index);
            semantics.PositionInSet(position, size).Actions(SemanticActions.Click);
            if (mode != SelectionMode.None)
                semantics.Selected(navigator.IsSelected(key));
        }

        bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
        {
            if (navigator._source is not { } source || source.IndexOf(key) is not (>= 0 and int index))
                return false;
            if (request.Action != SemanticAction.Click)
                return source.PerformItem(index, request.Action);
            navigator.Press(index);
            return true;
        }
    }

    /// <summary>Tells when the current item's node, made while the list has the focus, is in the list.</summary>
    private sealed class MountProbe : Node
    {
        private readonly ItemNavigator<TKey> _navigator;
        private readonly TKey _key;

        public MountProbe(ItemNavigator<TKey> navigator, TKey key)
        {
            _navigator = navigator;
            _key = key;
            MarkAsFragment();
        }

        protected override void OnMount()
        {
            Node node = Parent!;
            while (node.IsFragment)
                node = node.Parent!;
            _navigator.NodeMounted(_key, node);
        }

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;
    }

    /// <summary>Told when the owner's focus state changes, through the follower link; never laid out.</summary>
    private sealed class FocusProbe : Node
    {
        private readonly ItemNavigator<TKey> _navigator;

        public FocusProbe(ItemNavigator<TKey> navigator)
        {
            _navigator = navigator;
            MarkAsFragment();
        }

        protected internal override void OnStateSourceChanged() => _navigator.OnFocusStateChanged();

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;
    }
}
