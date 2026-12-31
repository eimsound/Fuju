namespace Fuju;

/// <summary>The end of an <see cref="OverflowRowNode"/> that items leave from, and its overflow button stands at, when they do not all fit.</summary>
public enum OverflowEdge : byte
{
    /// <summary>The last items leave first and the button is at the row's end, as in a toolbar.</summary>
    End,

    /// <summary>The first items leave first and the button is before the items that stay, as in a breadcrumb trail.</summary>
    Start,
}

/// <summary>
/// A row that shows as many of its items as fit and hides the rest behind an overflow button. Created with
/// <c>UI.OverflowRow</c>, whose <see cref="OverflowRowNode{T}"/> says which items are hidden.
/// </summary>
/// <remarks>
/// <para>
/// Every item is measured at the width it asks for. While they do not all fit, items leave the row one by one: from
/// <see cref="Edge"/>, or first those given an overflow order, the lowest order first and the items of one order together.
/// The button is there while an item is hidden (or always, <see cref="AlwaysShowsButton"/>), and its width counts. An item
/// that is hidden keeps its node and state, and comes back when there is room.
/// </para>
/// <para>
/// An item whose content is not visible (<c>.Visible(...)</c>) takes no space and no gap and is not overflowed.
/// A separator never leaves by itself: it is hidden when what it separated from its neighbours is hidden, so that none is
/// left at the row's cut end or doubled.
/// </para>
/// <para>
/// The row is as wide as what it shows, within its constraints; given more, the items stay at the start and a button at
/// <see cref="OverflowEdge.End"/> stands at the row's end. With an unbounded width everything is shown. Across the row
/// items are placed by <see cref="ItemAlignment"/> or their own (<c>.AlignSelf</c>); <see cref="Align.Stretch"/> acts as
/// <see cref="Align.Start"/>, as in a wrap. The row is mirrored in right-to-left layout.
/// </para>
/// </remarks>
public abstract class OverflowRowNode : Node
{
    private readonly List<OverflowSlot> _slots = [];
    private readonly List<OverflowSlot> _overflowed = [];
    private readonly OverflowSlot? _leading;
    private float _gap;
    private Align _alignItems = Align.Center;
    private bool _canOverflow = true;
    private bool _alwaysShowsButton;
    private bool _keepsLastItem;
    private int _overflowedVersion;

    private protected OverflowRowNode(OverflowEdge edge, Node? leading)
    {
        if (edge > OverflowEdge.Start)
            throw new ArgumentOutOfRangeException(nameof(edge));
        Edge = edge;
        _leading = leading is null ? null : new OverflowSlot(leading, isSeparator: false);
    }

    /// <summary>The end items leave from.</summary>
    public OverflowEdge Edge { get; }

    /// <summary>The button that stands for the hidden items; hidden itself while there are none.</summary>
    public Node OverflowButton { get; private set; } = null!;

    /// <summary>The node before the items, if any, which never leaves; it is made narrower when only it and the button are left.</summary>
    public Node? Leading => _leading?.Content;

    /// <summary>How many items are hidden behind the button, as of the last layout; tracked. Separators and items that are not visible do not count.</summary>
    public int OverflowedCount
    {
        get
        {
            Track(ref _overflowedVersion);
            return _overflowed.Count;
        }
    }

    /// <summary>The space between adjacent items, and between them and the button, in logical pixels.</summary>
    public float Spacing
    {
        get => _gap;
        set
        {
            if (value == _gap)
                return;
            _gap = value;
            InvalidateLayout();
        }
    }

    /// <summary>How items are placed across the row unless they set their own alignment; <see cref="Align.Center"/> by default.</summary>
    public Align ItemAlignment
    {
        get => _alignItems;
        set
        {
            if (value == _alignItems)
                return;
            _alignItems = value;
            InvalidateLayout();
        }
    }

    /// <summary>Whether items leave the row when they do not fit; otherwise they run past its end. True by default.</summary>
    public bool CanOverflow
    {
        get => _canOverflow;
        set
        {
            if (value == _canOverflow)
                return;
            _canOverflow = value;
            InvalidateLayout();
        }
    }

    /// <summary>Whether the button is shown even when every item fits, for a menu with entries of its own.</summary>
    public bool AlwaysShowsButton
    {
        get => _alwaysShowsButton;
        set
        {
            if (value == _alwaysShowsButton)
                return;
            _alwaysShowsButton = value;
            InvalidateLayout();
        }
    }

    /// <summary>Whether one item always stays, the one that would leave last, made narrower when it does not fit beside the button.</summary>
    public bool KeepsLastItem
    {
        get => _keepsLastItem;
        set
        {
            if (value == _keepsLastItem)
                return;
            _keepsLastItem = value;
            InvalidateLayout();
        }
    }

    private protected Node Items { get; private set; } = null!;

    private protected ReadOnlySpan<OverflowSlot> Overflowed
    {
        get
        {
            Track(ref _overflowedVersion);
            return System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_overflowed);
        }
    }

    /// <summary>Installs the children, in the order they are read and traversed.</summary>
    private protected void Install(Node items, Node button)
    {
        Items = items;
        OverflowButton = button;
        if (_leading is not null)
            AddChild(_leading);
        if (Edge == OverflowEdge.Start)
            AddChild(button);
        AddChild(items);
        if (Edge == OverflowEdge.End)
            AddChild(button);
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        PixelGrid grid = pass.Grid;
        float gap = grid.Round(_gap);
        float available = constraints.MaxWidth;
        var natural = new Constraints(0, float.PositiveInfinity, 0, constraints.MaxHeight);

        // Everything is measured, hidden or not: a hidden item keeps a valid layout, so that a change inside it that
        // changes its width lays the row out again.
        if (_leading is not null)
        {
            _leading.Prepare();
            _leading.Width = _leading.Measure(pass, new Constraints(0, available, 0, constraints.MaxHeight)).Width;
        }

        _slots.Clear();
        Items.ClearFragmentLayout(Size, pass.RightToLeft);
        ReadOnlySpan<Node> children = Items.Children;
        int left = 0; // The items that can still leave.
        for (int i = 0; i < children.Length; i++)
        {
            var slot = (OverflowSlot)children[i];
            slot.Prepare();
            slot.Width = slot.Measure(pass, natural).Width;
            _slots.Add(slot);
            if (slot.IsPresent && !slot.IsSeparator)
                left++;
        }

        float buttonWidth = OverflowButton.Measure(pass, natural).Width;
        bool button = _alwaysShowsButton;
        float shown = ShownWidth(gap, cut: false);
        if (_canOverflow && grid.Round(WithButton(shown)) > available)
        {
            shown = ShownWidth(gap, cut: true); // A separator at the end is not worth an item.
            int keep = _keepsLastItem ? 1 : 0;
            while (grid.Round(WithButton(shown)) > available && left > keep)
            {
                left -= Leave(left - keep);
                button = true;
                shown = ShownWidth(gap, cut: true);
            }

            float over = grid.Round(WithButton(shown)) - available;
            if (over > 0 && _keepsLastItem && Remaining() is { } last)
                over -= Narrow(pass, last, over, constraints.MaxHeight);
            if (over > 0 && _leading is { IsPresent: true })
                Narrow(pass, _leading, over, constraints.MaxHeight);
            shown = ShownWidth(gap, cut: true);
        }

        for (int i = 0; i < _slots.Count; i++)
            _slots[i].SetVisibleByLayout(!_slots[i].Overflowed && !_slots[i].Dropped);
        OverflowButton.SetVisibleByLayout(button);
        ReportOverflowed();

        // Across the row: the children aligned by baseline form one group, as in a line of a wrap.
        var group = new BaselineGroup(grid);
        float height = button ? OverflowButton.Size.Height : 0;
        if (button && LinearLayout.IsBaseline(AlignmentOf(OverflowButton)))
            group.Add(LinearLayout.LineOf(OverflowButton, AlignmentOf(OverflowButton)), height);
        if (_leading is { IsPresent: true })
            AddAcross(_leading, ref group, ref height);
        for (int i = 0; i < _slots.Count; i++)
        {
            if (_slots[i].IsShown)
                AddAcross(_slots[i], ref group, ref height);
        }

        Size own = constraints.Constrain(new Size(WithButton(shown), MathF.Max(height, group.Height)));
        float groupTop = group.IsEmpty ? 0 : group.OffsetIn(own.Height);
        float x = 0;
        if (_leading is { IsPresent: true })
            Put(_leading, _leading.Content, _leading.Width, padding, pass.RightToLeft);
        if (button && Edge == OverflowEdge.Start)
            Put(OverflowButton, OverflowButton, buttonWidth, padding, pass.RightToLeft);
        for (int i = 0; i < _slots.Count; i++)
        {
            if (_slots[i].IsShown)
                Put(_slots[i], _slots[i].Content, _slots[i].Width, padding, pass.RightToLeft);
        }

        if (button && Edge == OverflowEdge.End)
        {
            x = MathF.Max(0, own.Width - buttonWidth);
            Put(OverflowButton, OverflowButton, buttonWidth, padding, pass.RightToLeft);
        }

        return own;

        float WithButton(float width) => !button ? width : width > 0 ? width + gap + buttonWidth : buttonWidth;

        void Put(Node node, Node aligned, float width, in Edges padding, bool rtl)
        {
            float tall = node.Size.Height;
            Align alignment = AlignmentOf(aligned);
            float y = LinearLayout.IsBaseline(alignment)
                ? groupTop + group.TopOf(LinearLayout.LineOf(node, alignment), tall)
                : LinearLayout.AlignOffset(alignment, own.Height, tall);
            node.SetPosition(new Point(padding.Left + (rtl ? own.Width - x - width : x), padding.Top + y));
            x += width + gap;
        }
    }

    private Align AlignmentOf(Node node) => node.VerticalSelfAlignment ?? _alignItems;

    private void AddAcross(OverflowSlot slot, ref BaselineGroup group, ref float height)
    {
        float tall = slot.Size.Height;
        Align alignment = AlignmentOf(slot.Content);
        if (LinearLayout.IsBaseline(alignment))
            group.Add(LinearLayout.LineOf(slot, alignment), tall);
        else
            height = MathF.Max(height, tall);
    }

    /// <summary>
    /// The width of what is shown without the button, having decided which separators are: one is dropped when something
    /// between it and the separator (or the start) before it is hidden and nothing is left there, and when it is the last
    /// thing shown in a row that was cut.
    /// </summary>
    private float ShownWidth(float gap, bool cut)
    {
        bool leading = _leading is { IsPresent: true };
        float width = leading ? _leading!.Width : 0;
        int shown = leading ? 1 : 0;
        bool afterItem = leading; // Whether an item, not a separator, is the last thing shown.
        bool hidden = false;      // Whether an item was hidden since.
        OverflowSlot? last = null;
        for (int i = 0; i < _slots.Count; i++)
        {
            OverflowSlot slot = _slots[i];
            slot.Dropped = false;
            if (!slot.IsPresent || slot.Overflowed)
            {
                hidden |= !slot.IsSeparator;
                continue;
            }

            if (slot.IsSeparator && hidden && !afterItem)
            {
                slot.Dropped = true;
                continue;
            }

            width += (shown > 0 ? gap : 0) + slot.Width;
            shown++;
            afterItem = !slot.IsSeparator;
            hidden = false;
            last = slot;
        }

        if ((!cut && !hidden) || afterItem || last is null)
            return width;
        for (int i = _slots.Count - 1; i >= 0; i--)
        {
            OverflowSlot slot = _slots[i];
            if (!slot.IsShown)
                continue;
            if (!slot.IsSeparator)
                break;
            slot.Dropped = true;
            shown--;
            width -= slot.Width + (shown > 0 ? gap : 0);
        }

        return width;
    }

    /// <summary>Takes the next item, with those of the same order, out of the row, at most <paramref name="most"/>; returns how many.</summary>
    private int Leave(int most)
    {
        OverflowSlot? next = null;
        for (int i = 0; i < _slots.Count; i++)
        {
            OverflowSlot slot = _slots[Edge == OverflowEdge.End ? _slots.Count - 1 - i : i];
            if (slot.IsShown && !slot.IsSeparator && (next is null || slot.Rank < next.Rank))
                next = slot;
        }

        next!.Overflowed = true;
        int count = 1;
        for (int i = 0; next.HasOrder && i < _slots.Count && count < most; i++)
        {
            OverflowSlot slot = _slots[Edge == OverflowEdge.End ? _slots.Count - 1 - i : i];
            if (!slot.IsShown || slot.IsSeparator || slot.Rank != next.Rank)
                continue;
            slot.Overflowed = true;
            count++;
        }

        return count;
    }

    private OverflowSlot? Remaining()
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            if (_slots[i].IsShown && !_slots[i].IsSeparator)
                return _slots[i];
        }

        return null;
    }

    /// <summary>Measures a slot again, narrower by up to <paramref name="over"/>; returns how much narrower it is.</summary>
    private static float Narrow(LayoutPass pass, OverflowSlot slot, float over, float maxHeight)
    {
        float before = slot.Width;
        pass.AllowRemeasure();
        slot.Width = slot.Measure(pass, new Constraints(0, MathF.Max(0, before - over), 0, maxHeight)).Width;
        return before - slot.Width;
    }

    private void ReportOverflowed()
    {
        int count = 0;
        bool changed = false;
        for (int i = 0; i < _slots.Count; i++)
        {
            if (!_slots[i].Overflowed)
                continue;
            if (count == _overflowed.Count)
            {
                _overflowed.Add(_slots[i]);
                changed = true;
            }
            else if (_overflowed[count] != _slots[i])
            {
                _overflowed[count] = _slots[i];
                changed = true;
            }

            count++;
        }

        if (count < _overflowed.Count)
        {
            _overflowed.RemoveRange(count, _overflowed.Count - count);
            changed = true;
        }

        if (changed)
            Set(ref _overflowedVersion, _overflowedVersion + 1);
    }
}

/// <summary>An <see cref="OverflowRowNode"/> over items of type <typeparamref name="T"/>.</summary>
/// <typeparam name="T">The item type.</typeparam>
/// <remarks><inheritdoc cref="OverflowRowNode" path="/remarks"/></remarks>
public sealed class OverflowRowNode<T> : OverflowRowNode
{
    private OverflowRowNode(OverflowEdge edge, Node? leading)
        : base(edge, leading)
    {
    }

    /// <summary>
    /// The items hidden behind the button, in their order in the source, as of the last layout; tracked. For the menu the
    /// button opens. Separators and items that are not visible are not among them.
    /// </summary>
    /// <returns>A new array.</returns>
    public T[] GetOverflowedItems()
    {
        ReadOnlySpan<OverflowSlot> slots = Overflowed;
        if (slots.IsEmpty)
            return [];
        var items = new T[slots.Length];
        for (int i = 0; i < slots.Length; i++)
            items[i] = ((Slot)slots[i]).Item;
        return items;
    }

    internal static OverflowRowNode<T> Create<TKey>(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, Node> template,
        Func<OverflowRowNode<T>, Node> overflowButton, OverflowEdge edge, Node? leading, Func<T, int>? overflowOrder, Func<T, bool>? isSeparator)
        where TKey : notnull
    {
        var row = new OverflowRowNode<T>(edge, leading);
        ForNode<T, TKey> slots = UI.For(items, key, item =>
        {
            var slot = new Slot(item, template(item), isSeparator?.Invoke(item) ?? false);
            if (overflowOrder is not null)
                Binding<int>.Start(slot, () => overflowOrder(item), static (n, order) => ((Slot)n).Order = order);
            return slot;
        });
        row.Install(slots, overflowButton(row));
        return row;
    }

    private sealed class Slot(T item, Node content, bool isSeparator) : OverflowSlot(content, isSeparator)
    {
        public T Item { get; } = item;
    }
}

/// <summary>
/// Holds one item of an <see cref="OverflowRowNode"/>, so that the row hides the slot and leaves the item's own visibility
/// to the application.
/// </summary>
internal class OverflowSlot : Node
{
    private int _order;

    public OverflowSlot(Node content, bool isSeparator)
    {
        Content = content;
        IsSeparator = isSeparator;
        AddChild(content);
    }

    public Node Content { get; }

    public bool IsSeparator { get; }

    /// <summary>Whether the content is visible as far as the application is concerned, as of <see cref="Prepare"/>.</summary>
    public bool IsPresent { get; private set; }

    public bool Overflowed { get; set; }

    /// <summary>A separator that separates nothing.</summary>
    public bool Dropped { get; set; }

    public float Width { get; set; }

    public bool IsShown => IsPresent && !Overflowed && !Dropped;

    public int Order
    {
        set
        {
            if (_order == value)
                return;
            _order = value;
            InvalidateLayout();
        }
    }

    public bool HasOrder => _order is > 0 and < int.MaxValue;

    /// <summary>The lowest leaves first: the items with an order, then those without, then those that leave last.</summary>
    public int Rank => _order > 0 ? _order : int.MaxValue - 1;

    public void Prepare()
    {
        IsPresent = Shows(Content);
        Overflowed = false;
        Dropped = false;
    }

    private static bool Shows(Node node)
    {
        if (!node.IsVisible || !node.IsFragment)
            return node.IsVisible;
        ReadOnlySpan<Node> children = node.Children;
        for (int i = 0; i < children.Length; i++)
        {
            if (Shows(children[i]))
                return true;
        }

        return false;
    }
}

public static partial class UI
{
    /// <summary>
    /// A row that shows as many items as fit and hides the rest behind a button, whose menu the caller fills from
    /// <see cref="OverflowRowNode{T}.GetOverflowedItems"/>: a toolbar, a trail, a line of filters.
    /// </summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <typeparam name="TKey">The key type.</typeparam>
    /// <param name="items">The tracked sequence of items, in order from the row's start.</param>
    /// <param name="key">Identifies an item across changes, as in <see cref="For{T, TKey}"/>. Keys must be unique.</param>
    /// <param name="template">Creates the node for an item; an item that stays keeps its node.</param>
    /// <param name="overflowButton">
    /// Creates the button, once, given the row: usually one with <c>.MenuFlyout(() =&gt; ...)</c>, whose entries are made
    /// from the row's hidden items each time it opens.
    /// </param>
    /// <param name="edge">The end items leave from.</param>
    /// <param name="leading">A node before the items that never leaves the row.</param>
    /// <param name="overflowOrder">
    /// The order an item leaves the row in: those with an order above zero leave first, from the lowest, items of the same
    /// order together; the others (zero) follow from <paramref name="edge"/>, and those of <see cref="int.MaxValue"/> leave
    /// last. Tracked for each item, so that the one in use can stay in the row.
    /// </param>
    /// <param name="isSeparator">Whether an item only separates the others: shown while it does, never overflowed. Read once per item.</param>
    /// <remarks><inheritdoc cref="OverflowRowNode" path="/remarks"/></remarks>
    public static OverflowRowNode<T> OverflowRow<T, TKey>(
        Func<IEnumerable<T>> items,
        Func<T, TKey> key,
        Func<T, Node> template,
        Func<OverflowRowNode<T>, Node> overflowButton,
        OverflowEdge edge = OverflowEdge.End,
        Node? leading = null,
        Func<T, int>? overflowOrder = null,
        Func<T, bool>? isSeparator = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(overflowButton);
        return OverflowRowNode<T>.Create(items, key, template, overflowButton, edge, leading, overflowOrder, isSeparator);
    }
}

public static partial class Modifiers
{
    /// <summary>Sets the space between an overflow row's items, and between them and its button.</summary>
    [Modifier]
    public static OverflowRowNode<T> Gap<T>(this OverflowRowNode<T> node, float gap)
    {
        ArgumentNullException.ThrowIfNull(node);
        node.Spacing = gap;
        return node;
    }

    /// <summary>Sets how an overflow row's items are placed across it.</summary>
    [Modifier]
    public static OverflowRowNode<T> AlignItems<T>(this OverflowRowNode<T> node, Align alignment)
    {
        ArgumentNullException.ThrowIfNull(node);
        node.ItemAlignment = alignment;
        return node;
    }

    /// <summary>Sets whether an overflow row's button is shown even when every item fits.</summary>
    [Modifier]
    public static OverflowRowNode<T> AlwaysShowButton<T>(this OverflowRowNode<T> node, bool always)
    {
        ArgumentNullException.ThrowIfNull(node);
        node.AlwaysShowsButton = always;
        return node;
    }

    /// <summary>Sets whether one item of an overflow row always stays, made narrower when it does not fit.</summary>
    [Modifier]
    public static OverflowRowNode<T> KeepLastItem<T>(this OverflowRowNode<T> node, bool keep)
    {
        ArgumentNullException.ThrowIfNull(node);
        node.KeepsLastItem = keep;
        return node;
    }
}
