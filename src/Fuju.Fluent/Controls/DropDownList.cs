using System.Runtime.InteropServices;
using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>An item's identity in a drop-down list: its key, and which of the items with that key it is, since a drop-down allows equal ones.</summary>
internal readonly struct DropDownKey<TKey>(TKey value, int occurrence) : IEquatable<DropDownKey<TKey>>
    where TKey : notnull
{
    public TKey Value { get; } = value;

    public int Occurrence { get; } = occurrence;

    public bool Equals(DropDownKey<TKey> other) => Occurrence == other.Occurrence && EqualityComparer<TKey>.Default.Equals(Value, other.Value);

    public override bool Equals(object? obj) => obj is DropDownKey<TKey> other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Value, Occurrence);
}

/// <summary>An item of a drop-down list with its identity; equal while the value is, so that an unchanged row is kept.</summary>
internal readonly struct DropDownItem<T, TKey>(T value, DropDownKey<TKey> key) : IEquatable<DropDownItem<T, TKey>>
    where TKey : notnull
{
    public T Value { get; } = value;

    public DropDownKey<TKey> Key { get; } = key;

    public bool Equals(DropDownItem<T, TKey> other) => Key.Equals(other.Key) && EqualityComparer<T>.Default.Equals(Value, other.Value);

    public override bool Equals(object? obj) => obj is DropDownItem<T, TKey> other && Equals(other);

    public override int GetHashCode() => Key.GetHashCode();
}

/// <summary>
/// The items a drop-down shows, as last read from the application's sequence, and what a drop-down asks of them: an
/// item's text, whether it can be chosen, the next one that can.
/// </summary>
internal sealed class DropDownItems<T, TKey>(Func<T, TKey> key, Func<T, string> text)
    where TKey : notnull
{
    private readonly Dictionary<TKey, int> _seen = [];
    private List<DropDownItem<T, TKey>> _items = [];
    private List<DropDownItem<T, TKey>> _next = [];

    /// <summary>What the application does to the row of an item, once the row is made.</summary>
    public Action<T, Node>? ItemContainer { get; set; }

    /// <summary>The row of the item at an index in the open list, if it is built and shows that item.</summary>
    public Func<int, Node?>? BuiltRow { get; set; }

    /// <summary>Grows each time the items change.</summary>
    public int Version { get; private set; }

    /// <summary>Builds an item's content; its text without it.</summary>
    public Func<T, Node>? ItemTemplate { get; set; }

    public List<DropDownItem<T, TKey>> List => _items;

    public int Count => _items.Count;

    public T this[int index] => _items[index].Value;

    public DropDownKey<TKey> KeyAt(int index) => _items[index].Key;

    public string TextOf(T item) => text(item) ?? string.Empty;

    /// <summary>
    /// Whether the item at an index can be chosen, which is whether its row is enabled. Only the application's own
    /// function disables one, so an item without a row (the list is closed, or it is out of view) is asked with a row
    /// that is never shown.
    /// </summary>
    public bool IsEnabled(int index)
    {
        if (ItemContainer is not { } configure)
            return true;
        if (BuiltRow?.Invoke(index) is { } built)
            return built.IsEnabled;
        using var scope = new Scope();
        return scope.Run(() =>
        {
            RowLayout row = UI.Row();
            configure(_items[index].Value, row);
            return row.IsEnabled;
        });
    }

    /// <summary>Reads the sequence; whether the items differ from those read before.</summary>
    public bool Load(IEnumerable<T>? source)
    {
        _next.Clear();
        _seen.Clear();
        if (source is not null)
        {
            foreach (T item in source)
            {
                TKey itemKey = key(item);
                ref int count = ref CollectionsMarshal.GetValueRefOrAddDefault(_seen, itemKey, out _);
                _next.Add(new DropDownItem<T, TKey>(item, new DropDownKey<TKey>(itemKey, count++)));
            }
        }

        bool changed = !CollectionsMarshal.AsSpan(_next).SequenceEqual(CollectionsMarshal.AsSpan(_items));
        (_items, _next) = (_next, _items);
        _next.Clear();
        if (changed)
            Version++;
        return changed;
    }

    public int IndexOf(in DropDownKey<TKey> itemKey)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            if (_items[i].Key.Equals(itemKey))
                return i;
        }

        return -1;
    }

    /// <summary>The first item that can be chosen from an index on, in steps of 1 or -1, or -1.</summary>
    public int Seek(int from, int step)
    {
        for (int i = from; (uint)i < (uint)_items.Count; i += step)
        {
            if (IsEnabled(i))
                return i;
        }

        return -1;
    }

    /// <summary>The item to move to for a target that may not be choosable: the nearest one past it, else the nearest before it, else -1.</summary>
    public int SeekNear(int target, int step)
    {
        int found = Seek(target, step);
        return found >= 0 ? found : Seek(target, -step);
    }
}

/// <summary>
/// The list in a drop-down's popup, the root of its content: Fluent's flyout surface around rows with WinUI's combo box
/// item look, of which only those in or near view exist (<see cref="UI.List"/>).
/// </summary>
/// <remarks>
/// <para>
/// It is as wide as the widest row it has built, and as high as its rows up to a greatest height. A popup asks for
/// that size without a width to fit, then lays the list out in what the platform granted.
/// </para>
/// <para>
/// Either the rows take focus (<see cref="TakeFocus"/>, a combo box) or none can (a list that a text box drives, which
/// marks a row and shows it with <see cref="Reveal"/>).
/// </para>
/// </remarks>
internal sealed class DropDownListNode<T, TKey> : Layout
    where TKey : notnull
{
    private readonly DropDownItems<T, TKey> _items;
    private readonly Func<DropDownKey<TKey>, bool> _isMarked;
    private readonly Action<int> _choose;
    private readonly Action<KeyEventArgs>? _onKey;
    private readonly ListNode<DropDownItem<T, TKey>, DropDownKey<TKey>> _list;
    private readonly float _maxHeight;
    private readonly List<Node> _rows = [];
    private readonly Signal<int> _version = new(0);
    private DropDownKey<TKey> _current;
    private int _currentIndex = -1;
    private int _shown = -1; // What to keep in view if the platform grants less height than was asked for.
    private bool _takesFocus;
    private float _asked;
    private float _widest; // Of the rows built so far: scrolling never narrows the popup.
    private float _granted = float.PositiveInfinity;
    private Animated<float>? _split; // Of the way from the part that shows first (0) to the whole list (1).
    private Func<float>? _splitMiddle;
    private float _splitRatio = ComboBoxStyles.OpenFrom;
    private int _laidOut = -1; // The version of the items the rows were last laid out for.

    /// <param name="items">The items.</param>
    /// <param name="read">Brings the items up to date; tracked, so the list follows what it reads.</param>
    /// <param name="isMarked">Whether an item is the selected or highlighted one; tracked.</param>
    /// <param name="choose">Chooses the item at an index.</param>
    /// <param name="onKey">The keys of a list whose rows take focus; none can without it.</param>
    /// <param name="maxHeight">The tallest the list grows.</param>
    public DropDownListNode(DropDownItems<T, TKey> items, Action read, Func<DropDownKey<TKey>, bool> isMarked, Action<int> choose,
        Action<KeyEventArgs>? onKey, float maxHeight)
    {
        _items = items;
        _isMarked = isMarked;
        _choose = choose;
        _onKey = onKey;
        _maxHeight = maxHeight;
        items.BuiltRow = index => IsMounted && _laidOut == items.Version ? RowAt(index) : null;
        bool built = false;
        _list = UI.List(
            () =>
            {
                read();
                if (built)
                {
                    _version.Value = _version.Peek() + 1;
                    InvalidateLayout(); // The popup's size follows the items.
                }

                return _items.List;
            },
            static item => item.Key, CreateItem);
        built = true;
        _list.EstimatedItemExtent = ComboBoxStyles.ItemStride;
        if (items.ItemTemplate is null)
            _list.FixedItemExtent = ComboBoxStyles.ItemStride;
        _list.Padding(0, ComboBoxStyles.ListMargin, 0, ComboBoxStyles.ListMargin).Focusable(false).Role(SemanticRole.ListBox);
        AddChild(_list);
        this.Style(AppTheme.Design.Popups.Surface);
        if (onKey is not null)
            this.OnControlKeyDown(onKey); // For a list without a row to have focus; a row's own handling comes first.
        // A row that scrolls into view may be wider than those before it.
        Effect.Start(() =>
        {
            _ = _list.FirstVisibleIndex;
            _ = _list.LastVisibleIndex;
            InvalidateLayout();
        });
    }

    /// <summary>The item whose row has, or is about to have, focus; -1 before <see cref="TakeFocus"/>.</summary>
    public int CurrentIndex => _currentIndex;

    /// <summary>Whether every item fits without scrolling, as of the last layout.</summary>
    public bool FitsWhole => Reactive.Untracked(() => _list.ContentSize.Height) + (2 * ComboBoxStyles.ListMargin) <= _maxHeight + 0.5f;

    /// <summary>
    /// Opens the list by growing its frame from a line out to both ends, and shrinks it back to there once
    /// <paramref name="open"/> is false, as WinUI's <c>SplitOpenThemeAnimation</c> and <c>SplitCloseThemeAnimation</c> do.
    /// Only what is painted grows: the rows are in place, and can be pressed, at once.
    /// </summary>
    /// <param name="middle">The line, from the list's top; outside the list for one that opens beside its box.</param>
    /// <param name="open">Whether the list is open.</param>
    public void SplitFrom(Func<float> middle, Signal<bool> open)
    {
        _splitMiddle = middle;
        Animated<float> split = _split = Animated.Create(0);
        Binding<float>.Start(this, () => split.Value, static (node, _) => ((DropDownListNode<T, TKey>)node).InvalidatePaint());
        _ = split.AnimateTo(1, ComboBoxStyles.Open);
        Effect.Start(() =>
        {
            if (open.Value)
                return;
            _splitRatio = ComboBoxStyles.CloseTo;
            _ = split.AnimateTo(0, ComboBoxStyles.Close);
        });
    }

    /// <inheritdoc/>
    protected override Rect FrameBounds
    {
        get
        {
            float width = Bounds.Width, height = Bounds.Height;
            if (_split is not { } split || Reactive.Untracked(() => split.Value) is not (< 1 and var progress))
                return new Rect(0, 0, width, height);
            float middle = Reactive.Untracked(_splitMiddle!);
            float aside = MathF.Abs(middle - (height / 2));
            float shown = _splitRatio * height;
            // Source: ThemeAnimations.cpp, SplitOpenThemeAnimation: a line away from the list's middle starts with more, so that as much of the list shows.
            float from = aside > (height - shown) / 2 ? aside - (height / 2) + shown : shown / 2;
            float half = float.Lerp(from, (height / 2) + aside, progress);
            float top = Math.Clamp(middle - half, 0, height), bottom = Math.Clamp(middle + half, 0, height);
            return new Rect(0, top, width, bottom - top);
        }
    }

    /// <inheritdoc/>
    protected override void PaintChildren(PaintContext context)
    {
        Rect frame = FrameBounds;
        bool whole = frame.Height >= Bounds.Height;
        if (!whole && !context.PushClip(frame, default))
            return;
        base.PaintChildren(context);
        if (!whole)
            context.PopClip();
    }

    /// <summary>The row of an item, if it is built.</summary>
    public Node? RowAt(int index) => index >= 0 && _list.MaterializedNode(index) is { } slot ? slot.Children[0] : null;

    /// <summary>The middle of an item from the list's top, as of the last layout, if its row is built.</summary>
    public float? MiddleOf(int index) =>
        index >= 0 && _list.MaterializedNode(index) is { } slot ? _list.Bounds.Y + slot.Bounds.Y + (slot.Bounds.Height / 2) : null;

    /// <summary>The rows built now, in order.</summary>
    public ReadOnlySpan<Node> BuiltRows()
    {
        _rows.Clear();
        for (int i = 0; i < _items.Count; i++)
        {
            if (RowAt(i) is { } row)
                _rows.Add(row);
        }

        return CollectionsMarshal.AsSpan(_rows);
    }

    /// <summary>Scrolls an item into view, if it is not.</summary>
    public void Reveal(int index)
    {
        if ((uint)index >= (uint)_list.Count)
            return;
        _shown = index;
        _list.ScrollToIndex(index, ScrollAlignment.Nearest);
    }

    /// <summary>Scrolls to the first item, for other items than those shown so far.</summary>
    public void ScrollToStart()
    {
        _shown = -1;
        if (_list.Count > 0)
            _list.ScrollToIndex(0);
    }

    /// <summary>Gives focus to an item's row, now or, for one out of view, as soon as it is built.</summary>
    public void TakeFocus(int index)
    {
        if (_onKey is null || (uint)index >= (uint)_items.Count)
            return;
        SetCurrent(index);
        _takesFocus = true;
        if (RowAt(index) is { } row && row.Focus())
        {
            _shown = index;
            return;
        }

        Reveal(index);
        InvalidateLayout();
    }

    /// <summary>Holds focus in the rows from now on, for a list that has none yet.</summary>
    public void KeepFocus() => _takesFocus = true;

    private void SetCurrent(int index)
    {
        _currentIndex = index;
        _current = _items.KeyAt(index);
    }

    /// <summary>Keeps focus on the current item's row: one just built, or its neighbour's if the item has gone.</summary>
    private void UpdateFocus()
    {
        if (!_takesFocus || _items.Count == 0)
            return;
        int index = _currentIndex < 0 ? -1 : _items.IndexOf(_current);
        if (index < 0)
            index = _items.SeekNear(Math.Clamp(_currentIndex, 0, _items.Count - 1), 1);
        if (index < 0)
            return;
        SetCurrent(index);
        if (RowAt(index) is { } row && !(WindowHost?.FocusedNode is { } focused && row.IsAncestorOrSelf(focused)))
            row.Focus(FocusOrigin.Program, preventScroll: true);
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        bool placing = constraints.HasBoundedHeight && constraints.MinHeight == constraints.MaxHeight;
        float height = placing ? constraints.MaxHeight : Math.Min(Math.Min(_maxHeight, _granted), constraints.MaxHeight);
        if (placing && height < _asked - 0.5f)
        {
            // The platform had no room for all that was asked for. Asking for no more from now on keeps the scroll
            // position, which would otherwise be found again for the larger height each time.
            _granted = height;
            _asked = height;
            if ((uint)_shown < (uint)_list.Count)
                _list.ScrollToIndex(_shown, ScrollAlignment.End);
        }

        Size size = children[0].Measure(new Constraints(constraints.MinWidth, constraints.MaxWidth, placing ? height : 0, height));
        children[0].Place(0, 0);
        _laidOut = _items.Version;
        UpdateFocus();
        if (placing)
            return size;
        float content = _list.ContentSize.Height + (2 * ComboBoxStyles.ListMargin);
        _asked = Math.Min(content, height);
        _widest = Math.Max(_widest, size.Width);
        return new Size(_widest, _asked);
    }

    private Node CreateItem(DropDownItem<T, TKey> item)
    {
        DropDownKey<TKey> key = item.Key;
        T value = item.Value;
        string text = _items.TextOf(value);
        StackLayout pill = UI.Stack().Width(3).Height(16).Style(ComboBoxStyles.SelectionPill)
            .Opacity(() => _isMarked(key) ? 1f : 0f).AlignSelf(Align.Center);
        Node content = _items.ItemTemplate is { } template
            ? UI.Stack(template(value)).Padding(8, 5, 0, 7) // Source: ComboBox_themeresources.xaml, ComboBoxItemThemePadding, 11,5,11,7 with the pill's 3 px.
            : UI.Text(text).MaxLines(1).Padding(start: 8);
        RowLayout row = UI.Row(pill, content.Grow()).AlignItems(Align.Center).MinHeight(32).Padding(end: 11)
            .Style(ComboBoxStyles.Item)
            .Style(() => _isMarked(key) ? ComboBoxStyles.SelectedItem : ComboBoxStyles.UnselectedItem);
        pill.InteractionStateFrom(row);
        if (_onKey is { } onKey)
        {
            row.Selectable(() => _isMarked(key), () => Choose(key), enterSelects: true)
                .OnControlKeyDown(onKey) // Before the list, which would take Home, End and the arrows for scrolling.
                .OnFocusChanged(focused =>
                {
                    if (focused && _items.IndexOf(key) is >= 0 and var index)
                        SetCurrent(index);
                });
        }

        row.Clickable(() => Choose(key)); // A click on the marked item chooses it too.
        if (_onKey is null)
            row.Focusable(false);
        row.Role(SemanticRole.ListBoxOption).Semantics(s =>
        {
            _ = _version.Value; // Its place changes with the items around it.
            s.Selected(_isMarked(key)).PositionInSet(_items.IndexOf(key) + 1, _items.Count);
        });
        if (_items.ItemTemplate is not null)
            row.AccessibleName(text);
        _items.ItemContainer?.Invoke(value, row); // Last, so that the application has the final word.
        return UI.Stack(row).Padding(5, 2, 5, 2).AlignItems(Align.Stretch);
    }

    private void Choose(in DropDownKey<TKey> key)
    {
        int index = _items.IndexOf(key);
        if (index >= 0)
            _choose(index);
    }
}

/// <summary>What the drop-down lists share that does not depend on their items.</summary>
internal static class DropDownListStyles
{
    /// <summary>A list's greatest height, which it needs to be bounded by to build only the rows in view.</summary>
    public static float CheckedMaxHeight(float value) =>
        value > 0 && float.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), "A drop-down's greatest height is a positive, finite number.");
}
