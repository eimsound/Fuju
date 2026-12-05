using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

public static partial class UI
{
    /// <summary>
    /// A list view in Fluent's item look: WinUI's <c>ListView</c> built on the virtualized <see cref="ListNode{T, TKey}"/>,
    /// supporting single or extended multi-selection, keyboard navigation, type-ahead, and optional drag-and-drop reordering.
    /// </summary>
    /// <param name="items">The tracked sequence of items; it may be a LINQ query.</param>
    /// <param name="key">Identifies each item across updates; keys must be unique.</param>
    /// <param name="content">Creates an item's inner content each time its row is materialized.</param>
    /// <param name="orientation">The axis items flow along; <see cref="Orientation.Vertical"/> by default.</param>
    /// <remarks>
    /// Accessibility: role <see cref="SemanticRole.ListBox"/> (Selection pattern, multiselectable with
    /// <see cref="SelectionMode.Multiple"/>) whose rows are <see cref="SemanticRole.ListBoxOption"/>s with their selected
    /// state (SelectionItem) and 1-based position in set; with <see cref="SelectionMode.None"/> a
    /// <see cref="SemanticRole.List"/> of <see cref="SemanticRole.ListItem"/>s with their position and no selected state.
    /// </remarks>
    public static ListViewNode<T, TKey> ListView<T, TKey>(
        Func<IEnumerable<T>> items,
        Func<T, TKey> key,
        Func<T, Node> content,
        Orientation orientation = Orientation.Vertical)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(content);
        if (orientation is not Orientation.Horizontal and not Orientation.Vertical)
            throw new ArgumentOutOfRangeException(nameof(orientation), "Unknown Orientation value.");
        return new ListViewNode<T, TKey>(items, key, content, orientation);
    }
}

/// <summary>The non-generic base class of a <see cref="ListViewNode{T, TKey}"/>.</summary>
public abstract class ListViewNode : Node
{
    /// <summary>The default height of a vertical item row, in logical pixels (WinUI's <c>ListViewItemMinHeight</c>).</summary>
    public const float DefaultItemHeight = 40;

    private protected ListViewNode()
    {
    }

    /// <summary>The flow axis of items in the list.</summary>
    public Orientation Orientation => Body.FlowOrientation;

    internal abstract ListNode Body { get; }

    internal abstract SelectionMode SelectionModeUntyped { get; }

    internal abstract bool IsSelected(object item);

    internal abstract bool ShowsFocus(object item);

    internal abstract void OnItemPressed(object item, KeyModifiers modifiers, int clickCount);

    internal abstract Node CreateContent(object item);

    internal abstract void OnFocusStateChanged();

    internal abstract void SelectOnly(object item);

    internal abstract (int Position, int Size) PositionInSet(object item);
}

/// <summary>
/// A virtualized Fluent 2 list view; see <see cref="UI.ListView{T, TKey}(Func{IEnumerable{T}}, Func{T, TKey}, Func{T, Node}, Orientation)"/>.
/// </summary>
/// <typeparam name="T">The item type.</typeparam>
/// <typeparam name="TKey">The key type.</typeparam>
public sealed partial class ListViewNode<T, TKey> : ListViewNode
    where TKey : notnull
{
    /// <summary>How long typed characters combine for type-ahead (1 second).</summary>
    public static readonly TimeSpan TypeAheadTimeout = TimeSpan.FromSeconds(1); // Ours: keyboard type-ahead prefix reset window, not an animation token.

    private readonly Func<T, TKey> _key;
    private readonly Func<T, Node> _content;
    private readonly ListNode<T, TKey> _list;
    private readonly ItemSelection<TKey> _selection = new();
    private readonly Func<int, TKey> _keyAt;
    private readonly Func<TKey, int> _indexOf;
    private readonly FocusWatcher _watcher;

    private Func<T, string> _textOf = static item => item?.ToString() ?? "";
    private Action<T>? _invoked;
    private Action<ListRowNode, T>? _prepareReorderRow;
    private Node? _dropIndicator;

    private TKey _currentKey = default!;
    private bool _hasCurrent;
    private bool _focusVisible;
    private int _currentVersion;
    private string _typed = "";
    private TimeSpan _typedAt;

    internal ListViewNode(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, Node> content, Orientation orientation)
    {
        _key = key;
        _content = content;
        _list = new ListNode<T, TKey>(items, key, CreateRow, orientation);
        _list.Role(SemanticRole.GenericContainer);
        _list.ItemsTakePresses = true;
        _list.FixedItemExtent = orientation == Orientation.Vertical ? DefaultItemHeight : float.NaN;
        NodeInput.Of(_list).Focusability = Focusability.NotFocusable;

        _keyAt = i => _key(_list[i]);
        _indexOf = k => _list.IndexOf(k);
        _watcher = new FocusWatcher(this);
        AddChild(_list);
        AddChild(_watcher);

        NodeInput input = NodeInput.Of(this);
        input.Focusability = Focusability.Focusable;
        NodeInput.AddBehaviorKeyDown(this, OnKey);
        Interaction.AddFollower(_watcher);
        Interaction.Semantics = new ListViewSemantics(this);
    }

    /// <summary>The underlying virtualized list: its materialized rows, scroll position, and visible range.</summary>
    public ListNode<T, TKey> Items => _list;

    /// <summary>How many items can be selected at once.</summary>
    public SelectionMode SelectionKind
    {
        get => _selection.Mode;
        set => _selection.Mode = value;
    }

    /// <summary>The currently selected item keys; tracked.</summary>
    public IReadOnlySet<TKey> SelectedKeys => _selection.Keys;

    /// <summary>The current focused item key, if any; tracked.</summary>
    public (bool HasItem, TKey Key) CurrentItem
    {
        get
        {
            Get(ref _currentVersion);
            return (_hasCurrent, _currentKey);
        }
    }

    /// <summary>The fixed extent of each item along the flow axis, or <see cref="float.NaN"/> to size items to content.</summary>
    public float ItemExtent
    {
        get => _list.FixedItemExtent;
        set => _list.FixedItemExtent = value;
    }

    internal override ListNode Body => _list;

    internal override SelectionMode SelectionModeUntyped => _selection.Mode;

    internal Func<T, TKey> KeySelector => _key;

    internal object? ReorderController { get; set; }

    internal void BindSelection(Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select) =>
        _selection.Bind(selected, select);

    internal void SetInvoked(Action<T> invoked) => _invoked = invoked;

    internal void SetTextOf(Func<T, string> textOf) => _textOf = textOf;

    internal void SetDropIndicator(Node indicator)
    {
        if (_dropIndicator is not null)
            throw new InvalidOperationException("Drop indicator is already installed.");
        _dropIndicator = indicator;
        AddChild(indicator);
    }

    internal void SetReorderHook(Action<ListRowNode, T> attachRow)
    {
        _prepareReorderRow = attachRow;
        int matCount = _list.MaterializedCount;
        for (int i = 0; i < matCount; i++)
        {
            if (_list.TryGetMaterializedAt(i, out _, out Node node) && node is ListRowNode row)
                attachRow(row, (T)row.Item);
        }
    }

    /// <summary>Makes an item current and scrolls it into view.</summary>
    public void MoveCurrent(TKey key)
    {
        int index = _list.IndexOf(key);
        if (index < 0)
            throw new ArgumentException("No item has the key.", nameof(key));
        SetCurrent(key);
        _list.ScrollToIndex(index, ScrollAlignment.Nearest);
    }

    private Node CreateRow(T item)
    {
        var row = new ListRowNode(this, item!);
        _prepareReorderRow?.Invoke(row, item);
        return row;
    }

    internal override Node CreateContent(object item) =>
        _content((T)item) ?? throw new InvalidOperationException("A list view's content returned null.");

    internal override bool IsSelected(object item) => _selection.Contains(_key((T)item));

    internal override bool ShowsFocus(object item)
    {
        Get(ref _currentVersion);
        return _hasCurrent && _focusVisible && EqualityComparer<TKey>.Default.Equals(_currentKey, _key((T)item));
    }

    internal override (int Position, int Size) PositionInSet(object item)
    {
        int index = _list.IndexOf(_key((T)item));
        return index < 0 ? (0, 0) : (index + 1, _list.Count);
    }

    internal override void SelectOnly(object item)
    {
        TKey key = _key((T)item);
        SetCurrent(key);
        _selection.SelectOnly(key);
    }

    internal override void OnItemPressed(object item, KeyModifiers modifiers, int clickCount)
    {
        T value = (T)item;
        TKey key = _key(value);
        int index = _list.IndexOf(key);
        if (index < 0)
            return;

        SetCurrent(key);
        KeyModifiers primary = Host?.Input.PrimaryModifier ?? KeyModifiers.Control;
        bool toggle = (modifiers & primary) != 0;
        bool range = (modifiers & KeyModifiers.Shift) != 0;
        if (range)
            _selection.SelectRange(index, _list.Count, _keyAt, _indexOf, add: toggle);
        else if (toggle)
            _selection.Toggle(key);
        else
            _selection.SelectOnly(key);

        if (!range && !toggle)
            _invoked?.Invoke(value);
    }

    internal override void OnFocusStateChanged()
    {
        bool visible = InteractionState is { IsFocusVisible: true };
        if (visible == _focusVisible)
            return;
        _focusVisible = visible;
        if (visible && (!_hasCurrent || _list.IndexOf(_currentKey) < 0) && _list.Count > 0)
        {
            int first = Math.Clamp(_list.FirstVisibleIndex, 0, _list.Count - 1);
            _currentKey = _key(_list[first]);
            _hasCurrent = true;
        }

        Set(ref _currentVersion, _currentVersion + 1);
    }

    private void SetCurrent(TKey key)
    {
        _currentKey = key;
        _hasCurrent = true;
        Set(ref _currentVersion, _currentVersion + 1);
    }

    private void OnKey(KeyEventArgs e)
    {
        if (e.Target != this || _list.Count == 0)
            return;
        KeyModifiers modifiers = e.Modifiers;
        if ((modifiers & KeyModifiers.Alt) != 0)
            return;

        KeyModifiers primary = Host?.Input.PrimaryModifier ?? KeyModifiers.Control;
        bool shift = (modifiers & KeyModifiers.Shift) != 0;
        bool control = (modifiers & primary) != 0;

        int count = _list.Count;
        int index = _hasCurrent ? _list.IndexOf(_currentKey) : -1;
        if (index < 0)
            index = Math.Clamp(_list.FirstVisibleIndex, 0, count - 1);

        T item = _list[index];
        bool vertical = Orientation == Orientation.Vertical;
        bool rtl = IsRightToLeft;
        Size viewport = _list.ViewportSizeUntracked;
        float viewExtent = vertical ? viewport.Height : viewport.Width;
        float itemExtent = !float.IsNaN(_list.FixedItemExtent) && _list.FixedItemExtent > 0 ? _list.FixedItemExtent : DefaultItemHeight;
        int page = Math.Max(1, (int)(viewExtent / itemExtent) - 1);
        Key key = e.Key;

        switch (key.Named)
        {
            case NamedKey.ArrowUp when vertical:
                if (index > 0) MoveTo(index - 1, shift, control);
                break;
            case NamedKey.ArrowDown when vertical:
                if (index < count - 1) MoveTo(index + 1, shift, control);
                break;
            case NamedKey.ArrowLeft when !vertical:
                MoveHorizontal(index, rtl ? 1 : -1, count, shift, control);
                break;
            case NamedKey.ArrowRight when !vertical:
                MoveHorizontal(index, rtl ? -1 : 1, count, shift, control);
                break;
            case NamedKey.PageUp:
                MoveTo(Math.Max(0, index - page), shift, control);
                break;
            case NamedKey.PageDown:
                MoveTo(Math.Min(count - 1, index + page), shift, control);
                break;
            case NamedKey.Home:
                MoveTo(0, shift, control);
                break;
            case NamedKey.End:
                MoveTo(count - 1, shift, control);
                break;
            case NamedKey.Enter:
                if (_invoked is null)
                    return;
                _invoked(item);
                break;
            default:
                if (key == Key.Space)
                {
                    TKey k = _key(item);
                    SetCurrent(k);
                    if (shift)
                        _selection.SelectRange(index, count, _keyAt, _indexOf, add: control);
                    else if (control)
                        _selection.Toggle(k);
                    else
                        _selection.SelectOnly(k);
                    break;
                }

                if (control && !shift && key.IsCharacter && (key.CodePoint == 'a' || key.CodePoint == 'A'))
                {
                    _selection.SelectAll(count, _keyAt);
                    break;
                }

                if ((modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0 || !key.IsCharacter)
                    return;
                if (key.CodePoint > ' ' && TypeAhead(index, key.CodePoint))
                    break;
                return;
        }

        e.Handled = true;
    }

    private void MoveHorizontal(int index, int delta, int count, bool shift, bool control)
    {
        int next = index + delta;
        if ((uint)next < (uint)count)
            MoveTo(next, shift, control);
    }

    private void MoveTo(int index, bool shift, bool control)
    {
        if ((uint)index >= (uint)_list.Count)
            return;
        TKey key = _key(_list[index]);
        SetCurrent(key);
        _list.ScrollToIndex(index, ScrollAlignment.Nearest);
        if (shift)
            _selection.SelectRange(index, _list.Count, _keyAt, _indexOf, add: control);
        else if (!control)
            _selection.SelectOnly(key);
    }

    private bool TypeAhead(int index, int codePoint)
    {
        TimeSpan now = Host?.Clock.Now ?? TimeSpan.Zero;
        string typed = char.ConvertFromUtf32(codePoint);
        bool continuing = _typed.Length > 0 && now - _typedAt < TypeAheadTimeout;
        _typed = continuing ? _typed + typed : typed;
        _typedAt = now;

        bool repeated = _typed.Length > typed.Length && _typed.Replace(typed, "", StringComparison.Ordinal).Length == 0; // By code point: a key outside the BMP is two units.
        string prefix = repeated ? typed : _typed;
        int start = continuing && !repeated ? index : index + 1;
        int count = _list.Count;
        for (int n = 0; n < count; n++)
        {
            int i = (start + n) % count;
            if (_textOf(_list[i]).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                MoveTo(i, false, false);
                return true;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        Size size = _list.Measure(pass, constraints);
        _list.SetPosition(new Point(padding.Left, padding.Top));
        _watcher.Measure(pass, Constraints.Tight(default));
        if (_dropIndicator is not null)
        {
            _dropIndicator.Measure(pass, Constraints.Tight(size));
            _dropIndicator.SetPosition(new Point(padding.Left, padding.Top));
        }

        return size;
    }

    private sealed class FocusWatcher(ListViewNode list) : Node
    {
        protected internal override void OnStateSourceChanged() => list.OnFocusStateChanged();

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;
    }
}

internal sealed class ListRowNode : Node
{
    private readonly ListViewNode _list;
    private readonly object _item;
    private readonly ListBackplate _plate;

    public ListRowNode(ListViewNode list, object item)
    {
        _list = list;
        _item = item;
        _plate = new ListBackplate(list, item);
        AddChild(_plate);
        NodeInput.Of(this).Focusability = Focusability.NotFocusable;
        Interaction.Click = OnClicked;
        Interaction.Semantics = new ListViewItemSemantics(list, item);
        _plate.InteractionStateFrom(this);
    }

    public object Item => _item;

    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        if (_list.Orientation == Orientation.Vertical)
        {
            float width = constraints.MaxWidth;
            if (constraints.HasBoundedHeight)
            {
                float height = constraints.MaxHeight;
                _plate.Measure(pass, Constraints.Tight(new Size(MathF.Max(0, width - 8), MathF.Max(0, height - 4))));
                _plate.SetPosition(new Point(padding.Left + 4, padding.Top + 2));
                return new Size(width, height);
            }

            Size plateSize = _plate.Measure(pass, new Constraints(0, MathF.Max(0, width - 8), 0, float.PositiveInfinity));
            _plate.SetPosition(new Point(padding.Left + 4, padding.Top + 2));
            return new Size(width, plateSize.Height + 4);
        }

        float h = constraints.HasBoundedHeight ? constraints.MaxHeight : ListViewNode.DefaultItemHeight;
        if (constraints.HasBoundedWidth)
        {
            float w = constraints.MaxWidth;
            _plate.Measure(pass, Constraints.Tight(new Size(MathF.Max(0, w - 4), MathF.Max(0, h - 8))));
            _plate.SetPosition(new Point(padding.Left + 2, padding.Top + 4));
            return new Size(w, h);
        }

        Size horizontalPlate = _plate.Measure(pass, new Constraints(0, float.PositiveInfinity, MathF.Max(0, h - 8), MathF.Max(0, h - 8)));
        _plate.SetPosition(new Point(padding.Left + 2, padding.Top + 4));
        return new Size(horizontalPlate.Width + 4, h);
    }

    private void OnClicked()
    {
        WindowHost? host = Host;
        _list.OnItemPressed(_item, host?.PressModifiers ?? KeyModifiers.None, host is { PressClickCount: > 0 } ? host.PressClickCount : 1);
    }
}

internal sealed class ListBackplate : Node
{
    private readonly ListViewNode _list;
    private readonly Node _content;
    private bool _selected;
    private bool _focused;

    public ListBackplate(ListViewNode list, object item)
    {
        _list = list;
        Node content = list.CreateContent(item);
        if (content.IsFragment)
        {
            var wrapper = new StackLayout();
            wrapper.Add(content);
            content = wrapper;
        }

        _content = content;
        AddChild(content);
        ClipsContent = true;
        this.Style(() => list.IsSelected(item) ? ListViewStyles.ItemSelected : ListViewStyles.Item);
        Binding<bool>.Start(this, () => list.IsSelected(item), static (n, v) => ((ListBackplate)n).SetSelected(v));
        Binding<bool>.Start(this, () => list.ShowsFocus(item), static (n, v) => ((ListBackplate)n).SetFocused(v));
    }

    private void SetSelected(bool selected)
    {
        if (selected == _selected)
            return;
        _selected = selected;
        InvalidateOwnPaint();
    }

    private void SetFocused(bool focused)
    {
        if (focused == _focused)
            return;
        _focused = focused;
        InvalidateOwnPaint();
    }

    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        bool vertical = _list.Orientation == Orientation.Vertical;
        bool rtl = pass.RightToLeft;
        float availW = constraints.HasBoundedWidth ? MathF.Max(0, constraints.MaxWidth - 24) : float.PositiveInfinity;
        float availH = constraints.HasBoundedHeight ? MathF.Max(0, constraints.MaxHeight - 12) : float.PositiveInfinity;

        Size size = _content.IsVisible
            ? _content.Measure(pass, new Constraints(0, availW, 0, availH))
            : default;

        float width = constraints.HasBoundedWidth ? constraints.MaxWidth : size.Width + 24;
        float height = constraints.HasBoundedHeight ? constraints.MaxHeight : MathF.Max(vertical ? ListViewNode.DefaultItemHeight - 4 : 20, size.Height + 12);
        float y = MathF.Max(0, (height - size.Height) / 2);
        float x = vertical ? (rtl ? width - 12 - size.Width : 12) : MathF.Max(0, (width - size.Width) / 2);
        _content.SetPosition(new Point(x, y));
        return new Size(width, height);
    }

    protected override void PaintContent(PaintContext context)
    {
        Theme theme = Host!.PaintEnvironment.Theme;
        Size size = Size;
        if (_selected)
        {
            Color color = theme.Get(IsEffectivelyEnabled ? ListViewStyles.SelectionIndicator : ListViewStyles.SelectionIndicatorDisabled);
            if (_list.Orientation == Orientation.Vertical)
            {
                float x = IsRightToLeft ? size.Width - 3 : 0;
                context.FillQuad(new Rect(x, MathF.Max(0, (size.Height - 16) / 2), 3, MathF.Min(16, size.Height)), color, default, default, new CornerRadii(1.5f));
            }
            else
            {
                float w = MathF.Min(16, size.Width);
                context.FillQuad(new Rect(MathF.Max(0, (size.Width - w) / 2), MathF.Max(0, size.Height - 3), w, 3), color, default, default, new CornerRadii(1.5f));
            }
        }

        if (_focused)
        {
            Color outer = theme.Get(ThemeColors.FocusOuter);
            Color inner = theme.Get(ThemeColors.FocusInner);
            context.FillQuad(new Rect(0, 0, size.Width, size.Height), default, outer, new Edges(2, 2, 2, 2), new CornerRadii(4));
            context.FillQuad(new Rect(2, 2, MathF.Max(0, size.Width - 4), MathF.Max(0, size.Height - 4)), default, inner, new Edges(1, 1, 1, 1), new CornerRadii(2));
        }
    }
}
