namespace Fuju;

/// <summary>How many items of a list, a table or a tree can be selected, and what a click does to the selection.</summary>
public enum SelectionMode : byte
{
    /// <summary>None: clicks and keys move the current item only.</summary>
    None,

    /// <summary>
    /// One item at most: a click, <c>Space</c> or moving with the arrows selects the item; <c>Control</c> (<c>Command</c>
    /// on macOS) with a click or <c>Space</c> deselects it.
    /// </summary>
    Single,

    /// <summary>
    /// Any number, as WinUI's <c>ListViewSelectionMode.Extended</c>: a click or an arrow selects one item;
    /// <c>Control</c> (<c>Command</c> on macOS) with a click or <c>Space</c> adds or removes one, and with the arrows
    /// moves without selecting; <c>Shift</c> selects the range from the anchor (the last item selected without
    /// <c>Shift</c>), with <c>Control</c> as well adding it to the selection; <c>Control</c>+<c>A</c> selects
    /// everything.
    /// </summary>
    Multiple,

    /// <summary>
    /// Any number, as WinUI's <c>ListViewSelectionMode.Multiple</c>, for choosing several items without a keyboard, by touch
    /// above all: a click or <c>Space</c> adds or removes one item, the arrows move without selecting, <c>Shift</c> adds the
    /// range from the anchor, and <c>Control</c>+<c>A</c> selects everything. A list view and a tree show a check box in each
    /// row; a table and a grid show what is selected as in the other modes.
    /// </summary>
    Toggle,
}

/// <summary>
/// The selection of a list, a table or a tree, by key: a set the object keeps, or the application's own state
/// (<c>() =&gt; Selected, s =&gt; Selected = s</c>), and the anchor that <c>Shift</c> ranges start from. An
/// <see cref="ItemNavigator{TKey}"/> drives one from the pointer and the keyboard.
/// </summary>
/// <typeparam name="TKey">The type of the items' keys.</typeparam>
/// <remarks>
/// Every change writes a new set, so the application can keep the value in an ordinary state property and compare
/// it by reference. Reading <see cref="Contains"/> is tracked through the application's getter.
/// </remarks>
public sealed class ItemSelection<TKey>
    where TKey : notnull
{
    private static readonly IReadOnlySet<TKey> s_empty = new HashSet<TKey>();

    private Func<IReadOnlySet<TKey>> _get;
    private Action<IReadOnlySet<TKey>> _set;
    private TKey _anchor = default!;
    private bool _hasAnchor;

    /// <summary>Creates a selection that keeps its keys itself.</summary>
    public ItemSelection()
    {
        var own = new Signal<IReadOnlySet<TKey>>(s_empty);
        _get = () => own.Value;
        _set = v => own.Value = v;
    }

    /// <summary>Creates a selection in a mode, that keeps its keys itself.</summary>
    /// <param name="mode">How many items can be selected.</param>
    public ItemSelection(SelectionMode mode)
        : this() => Mode = mode;

    /// <summary>Creates a selection bound to the application's state.</summary>
    /// <param name="mode">How many items can be selected.</param>
    /// <param name="selected">Reads the selected keys; tracked.</param>
    /// <param name="select">Stores a new set of selected keys.</param>
    public ItemSelection(SelectionMode mode, Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select)
        : this()
    {
        Mode = mode;
        Bind(selected, select);
    }

    private readonly Signal<byte> _mode = new((byte)SelectionMode.Single); // The underlying type: a Signal of an enum boxes it.

    /// <summary>The selection mode; tracked, so that what a control tells assistive technologies follows a change of it.</summary>
    public SelectionMode Mode
    {
        get => (SelectionMode)_mode.Value;
        set => _mode.Value = (byte)value;
    }

    /// <summary>Whether several items can be selected; tracked.</summary>
    public bool AllowsMultiple => Mode is SelectionMode.Multiple or SelectionMode.Toggle;

    /// <summary>Binds the selection to the application's state.</summary>
    /// <param name="get">Reads the selected keys; tracked.</param>
    /// <param name="set">Stores a new set of selected keys.</param>
    public void Bind(Func<IReadOnlySet<TKey>> get, Action<IReadOnlySet<TKey>> set)
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(set);
        _get = get;
        _set = set;
    }

    /// <summary>The selected keys; tracked.</summary>
    public IReadOnlySet<TKey> Keys => _get() ?? s_empty;

    /// <summary>
    /// Whether an item is selected; tracked. In a tree whose check boxes go with those under them, also when the key that
    /// says so is that of an item above it, or those of every item under it.
    /// </summary>
    public bool Contains(TKey key) => Cascades ? Cascade!.StateOf(key, Keys) == true : Keys.Contains(key);

    /// <summary>Whether only some of the items under one are selected; tracked. Never, but in a tree whose check boxes go with those under them.</summary>
    internal bool ContainsSome(TKey key) => Cascades && Cascade!.StateOf(key, Keys) is null;

    /// <summary>How selecting an item of a hierarchy reaches the ones above and below it, in <see cref="SelectionMode.Toggle"/>.</summary>
    internal SelectionCascade<TKey>? Cascade { get; set; }

    /// <summary>Whether <see cref="Cascade"/> is in effect; tracked.</summary>
    internal bool Cascades => Cascade is not null && Mode == SelectionMode.Toggle && Cascade.IsOn;

    private IReadOnlySet<TKey> Current => Reactive.Untracked(_get) ?? s_empty;

    /// <summary>Selects only <paramref name="key"/> and makes it the anchor.</summary>
    public void SelectOnly(TKey key)
    {
        if (Mode == SelectionMode.None)
            return;
        SetAnchor(key);
        IReadOnlySet<TKey> current = Current;
        if (Cascades)
        {
            var with = new HashSet<TKey>();
            Cascade!.Select(with, [key]);
            if (!current.SetEquals(with))
                _set(with);
            return;
        }

        if (current.Count == 1 && current.Contains(key))
            return;
        _set(new HashSet<TKey> { key });
    }

    /// <summary>Adds or removes <paramref name="key"/> and makes it the anchor.</summary>
    public void Toggle(TKey key)
    {
        if (Mode == SelectionMode.None)
            return;
        SetAnchor(key);
        IReadOnlySet<TKey> current = Current;
        if (Cascades)
        {
            var next = new HashSet<TKey>(current);
            if (Cascade!.StateOf(key, current) == true)
                Cascade.Deselect(next, key);
            else
                Cascade.Select(next, [key]); // One that is partly selected too, as WinUI does.
            _set(next);
        }
        else if (current.Contains(key))
        {
            var next = new HashSet<TKey>(current);
            next.Remove(key);
            _set(next);
        }
        else if (Mode == SelectionMode.Single)
        {
            _set(new HashSet<TKey> { key });
        }
        else
        {
            var next = new HashSet<TKey>(current) { key };
            _set(next);
        }
    }

    /// <summary>
    /// Selects the items from the anchor to <paramref name="index"/> in the order the control shows them, replacing the
    /// selection or, with <paramref name="add"/>, adding to it. In single mode it selects the item alone.
    /// </summary>
    /// <param name="index">The index the range ends at.</param>
    /// <param name="count">The number of items.</param>
    /// <param name="keyAt">The key at an index.</param>
    /// <param name="indexOf">The index of a key, or -1 if no item has it.</param>
    /// <param name="add">Whether the range is added to what is selected.</param>
    /// <param name="canSelect">Whether the item at an index can be selected; every one can if <see langword="null"/>.</param>
    public void SelectRange(int index, int count, Func<int, TKey> keyAt, Func<TKey, int> indexOf, bool add, Func<int, bool>? canSelect = null)
    {
        if (Mode == SelectionMode.None)
            return;
        TKey key = keyAt(index);
        if (Mode == SelectionMode.Single)
        {
            SelectOnly(key);
            return;
        }

        int anchor = _hasAnchor ? indexOf(_anchor) : -1;
        if (anchor < 0)
        {
            anchor = index;
            SetAnchor(key);
        }

        int from = Math.Min(anchor, index);
        int to = Math.Min(Math.Max(anchor, index), count - 1);
        var next = add ? new HashSet<TKey>(Current) : new HashSet<TKey>(to - from + 1);
        Add(next, from, to, keyAt, canSelect);
        _set(next);
    }

    /// <summary>Selects every item, in the modes that allow several.</summary>
    /// <param name="count">The number of items.</param>
    /// <param name="keyAt">The key at an index.</param>
    /// <param name="canSelect">Whether the item at an index can be selected; every one can if <see langword="null"/>.</param>
    public void SelectAll(int count, Func<int, TKey> keyAt, Func<int, bool>? canSelect = null)
    {
        if (!AllowsMultiple)
            return;
        var next = new HashSet<TKey>(count);
        Add(next, 0, count - 1, keyAt, canSelect);
        _set(next);
    }

    private void Add(HashSet<TKey> next, int from, int to, Func<int, TKey> keyAt, Func<int, bool>? canSelect)
    {
        List<TKey>? added = Cascades ? [] : null;
        for (int i = from; i <= to; i++)
        {
            if (canSelect is not null && !canSelect(i))
                continue;
            if (added is not null)
                added.Add(keyAt(i));
            else
                next.Add(keyAt(i));
        }

        if (added is not null)
            Cascade!.Select(next, added);
    }

    /// <summary>Deselects everything.</summary>
    public void Clear()
    {
        if (Current.Count > 0)
            _set(s_empty);
    }

    /// <summary>Has the next range start from an item.</summary>
    /// <param name="key">The item's key.</param>
    public void SetAnchor(TKey key)
    {
        _anchor = key;
        _hasAnchor = true;
    }
}
