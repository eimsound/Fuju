namespace Fuju;

/// <summary>How many items of a table or a tree can be selected.</summary>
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
}

/// <summary>
/// The selection of a table or a tree, by key: the bound pair the application passes (<c>() =&gt; Selected,
/// s =&gt; Selected = s</c>) or a set the control keeps, and the anchor that <c>Shift</c> ranges start from.
/// </summary>
/// <remarks>
/// Every change writes a new set, so the application can keep the value in an ordinary state property and compare
/// it by reference. Reading <see cref="Contains"/> is tracked through the application's getter.
/// </remarks>
internal sealed class ItemSelection<TKey>
    where TKey : notnull
{
    private static readonly IReadOnlySet<TKey> s_empty = new HashSet<TKey>();

    private Func<IReadOnlySet<TKey>> _get;
    private Action<IReadOnlySet<TKey>> _set;
    private TKey _anchor = default!;
    private bool _hasAnchor;

    public ItemSelection()
    {
        var own = new Signal<IReadOnlySet<TKey>>(s_empty);
        _get = () => own.Value;
        _set = v => own.Value = v;
    }

    private readonly Signal<byte> _mode = new((byte)SelectionMode.Single); // The underlying type: a Signal of an enum boxes it.

    /// <summary>The selection mode; tracked, so that what a control tells assistive technologies follows a change of it.</summary>
    public SelectionMode Mode
    {
        get => (SelectionMode)_mode.Value;
        set => _mode.Value = (byte)value;
    }

    /// <summary>Binds the selection to the application's state.</summary>
    public void Bind(Func<IReadOnlySet<TKey>> get, Action<IReadOnlySet<TKey>> set)
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(set);
        _get = get;
        _set = set;
    }

    /// <summary>The selected keys; tracked.</summary>
    public IReadOnlySet<TKey> Keys => _get() ?? s_empty;

    /// <summary>Whether a key is selected; tracked.</summary>
    public bool Contains(TKey key) => Keys.Contains(key);

    private IReadOnlySet<TKey> Current => Reactive.Untracked(_get) ?? s_empty;

    /// <summary>Selects only <paramref name="key"/> and makes it the anchor.</summary>
    public void SelectOnly(TKey key)
    {
        if (Mode == SelectionMode.None)
            return;
        SetAnchor(key);
        IReadOnlySet<TKey> current = Current;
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
        if (current.Contains(key))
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
    public void SelectRange(int index, int count, Func<int, TKey> keyAt, Func<TKey, int> indexOf, bool add)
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
        for (int i = from; i <= to; i++)
            next.Add(keyAt(i));
        _set(next);
    }

    /// <summary>Selects every item, in multiple mode.</summary>
    public void SelectAll(int count, Func<int, TKey> keyAt)
    {
        if (Mode != SelectionMode.Multiple)
            return;
        var next = new HashSet<TKey>(count);
        for (int i = 0; i < count; i++)
            next.Add(keyAt(i));
        _set(next);
    }

    /// <summary>Deselects everything.</summary>
    public void Clear()
    {
        if (Current.Count > 0)
            _set(s_empty);
    }

    public void SetAnchor(TKey key)
    {
        _anchor = key;
        _hasAnchor = true;
    }
}
