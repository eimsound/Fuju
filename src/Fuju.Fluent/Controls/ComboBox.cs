using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>The looks of the drop-down selection, from WinUI's <c>ComboBox_themeresources.xaml</c>.</summary>
public static class ComboBoxStyles
{
    private static Style? s_item, s_selected, s_unselected, s_pill, s_label, s_placeholder, s_chevron;

    /// <summary>The distance from one item's top to the next: 32 px items with a 2 px margin above and below.</summary>
    public const float ItemStride = 36;

    /// <summary>The items' top and bottom margin inside the list (<c>ComboBoxItemsMargin</c> 0, 4).</summary>
    public const float ListMargin = 4;

    /// <summary>The tallest the drop-down grows (<c>MaxDropDownHeight</c>), before it scrolls.</summary>
    public const float MaxDropDownHeight = 504;

    /// <summary>The placeholder: <c>TextFillColorSecondary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken Placeholder = ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.WindowText);

    /// <summary>The chevron: <c>TextFillColorSecondary</c>, ButtonText in high contrast.</summary>
    public static readonly ColorToken Chevron = ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.ButtonText);

    /// <summary>The selected item's pill: <c>AccentFillColorDefault</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken Pill = ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight);

    /// <summary>Item backgrounds: transparent, the subtle fills under the pointer and pressed; Highlight in high contrast.</summary>
    public static readonly StateTokens ItemBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>A selected item's backgrounds: secondary at rest, tertiary under the pointer, secondary pressed.</summary>
    public static readonly StateTokens SelectedBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Transparent));

    /// <summary>Item text: primary, secondary pressed, disabled; ButtonText, HighlightText, HighlightText, GrayText in high contrast.</summary>
    public static readonly StateTokens ItemForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>A drop-down item: radius 3, padding 11, 5, 11, 7, its text colours per state, the focus visual.</summary>
    public static Style Item => s_item ??= FlyoutStyles.Freeze(new Style()
        .Foreground(ItemForeground.Rest)
        .CornerRadius(3)
        .Hover(static s => s.Foreground(ItemForeground.Hover))
        .Pressed(static s => s.Foreground(ItemForeground.Pressed))
        .Disabled(static s => s.Foreground(ItemForeground.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>An unselected item's fills.</summary>
    public static Style UnselectedItem => s_unselected ??= FlyoutStyles.Freeze(new Style()
        .Background(ItemBackground.Rest)
        .Hover(static s => s.Background(ItemBackground.Hover))
        .Pressed(static s => s.Background(ItemBackground.Pressed))
        .Disabled(static s => s.Background(ItemBackground.Disabled)));

    /// <summary>The selected item's fills.</summary>
    public static Style SelectedItem => s_selected ??= FlyoutStyles.Freeze(new Style()
        .Background(SelectedBackground.Rest)
        .Hover(static s => s.Background(SelectedBackground.Hover))
        .Pressed(static s => s.Background(SelectedBackground.Pressed))
        .Disabled(static s => s.Background(SelectedBackground.Disabled)));

    /// <summary>The selected item's 3 x 16 pill at its start, radius 1.5.</summary>
    public static Style SelectionPill => s_pill ??= FlyoutStyles.Freeze(new Style().Background(Pill).CornerRadius(1.5f));

    internal static Style LabelStyle => s_label ??= FlyoutStyles.Freeze(new Style()
        .Foreground(FluentColors.TextFillColorPrimary)
        .Pressed(static s => s.Foreground(FluentColors.TextFillColorSecondary))
        .Disabled(static s => s.Foreground(FluentColors.TextFillColorDisabled)));

    internal static Style PlaceholderStyle => s_placeholder ??= FlyoutStyles.Freeze(new Style()
        .Foreground(Placeholder)
        .Pressed(static s => s.Foreground(FluentColors.TextFillColorTertiary))
        .Disabled(static s => s.Foreground(FluentColors.TextFillColorDisabled)));

    internal static Style ChevronStyle => s_chevron ??= FlyoutStyles.Freeze(new Style()
        .Foreground(Chevron)
        .Pressed(static s => s.Foreground(FluentColors.TextFillColorTertiary))
        .Disabled(static s => s.Foreground(FluentColors.TextFillColorDisabled)));
}

/// <summary>
/// The drop-down selection made by <see cref="FluentUI.ComboBox{T, TKey}"/>: the box, its drop-down, keyboard and type-ahead.
/// </summary>
/// <remarks>
/// Accessibility: role combo box; ExpandCollapse (expanded while the drop-down is open) and Selection (one item at
/// most); value: the selected item's text; name from the box's header or label. The drop-down is a list (role list)
/// whose items are list items with SelectionItem (selected; Select); its "controlled by" relation is the box.
/// </remarks>
public sealed partial class ComboBoxNode<T, TKey> : Layout
    where TKey : notnull
{
    private readonly Func<T?> _selected;
    private readonly Action<T> _select;
    private readonly Func<IEnumerable<T>> _items;
    private readonly Func<T, TKey> _key;
    private readonly Func<T, string> _text;
    private readonly Signal<bool> _open = new(false);
    private readonly List<T> _snapshot = []; // The items while the drop-down is open.
    private readonly List<Node> _rows = [];
    private readonly TextNode _label;
    private string _typed = string.Empty;
    private long _typedAt;

    internal ComboBoxNode(Func<T?> selected, Action<T> select, Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, string> text, string? placeholder)
    {
        _selected = selected;
        _select = select;
        _items = items;
        _key = key;
        _text = text;
        PlaceholderText = placeholder;
        _label = UI.Text(() => Selected is { } item ? _text(item) : PlaceholderText ?? string.Empty).MaxLines(1);
        _label.Style(() => HasSelection ? ComboBoxStyles.LabelStyle : ComboBoxStyles.PlaceholderStyle);
        _label.InteractionStateFrom(this);
        Node chevron = UI.Icon(Glyphs.ChevronDown).Width(12).Height(12).Style(ComboBoxStyles.ChevronStyle);
        chevron.InteractionStateFrom(this);
        RowLayout row = UI.Row(UI.Stack(_label).Grow().Padding(start: 12, top: 5, bottom: 7), UI.Stack(chevron).Padding(start: 12, end: 14))
            .AlignItems(Align.Center).MinHeight(32);
        AddChild(row);
        this.Style(ButtonStyles.Standard).MinWidth(64).Clickable(Open);
        ContentPadding = default;
        this.OnControlKeyDown(OnKey);

        PopupNode popup = null!;
        var options = new PopupOptions
        {
            Direction = PopupDirection.Below,
            Align = PopupAlign.Start,
            Margin = FlyoutStyles.SurfaceMargin,
            Anchor = this,
            MatchesAnchorWidth = true,
            MaxSize = new Size(float.PositiveInfinity, ComboBoxStyles.MaxDropDownHeight),
            Adjustments = PopupAdjustments.Slide | PopupAdjustments.Shrink,
            Offset = () => OverOffset(),
            Dismissed = () => _open.Value = false,
            Opened = OnOpened,
            Backdrop = FlyoutStyles.FlyoutBackdrop,
        };
        popup = UI.ShowPopup(() => _open.Value, () => DropDown(), options); // SplitOpenThemeAnimation: opaque at once; its clip is not reproduced.
        Popup = popup;
        AttachFragment(popup);
        SemanticBehaviour = this;
    }

    /// <summary>The placeholder shown while nothing is selected.</summary>
    public string? PlaceholderText { get; }

    /// <summary>The drop-down's popup.</summary>
    public PopupNode Popup { get; }

    /// <summary>Whether the drop-down is open; tracked.</summary>
    public bool IsDropDownOpen => _open.Value;

    /// <summary>The selected item, if any; tracked.</summary>
    public T? Selected => _selected();

    /// <summary>The selected item's text, or <see langword="null"/>: the value accessibility reports; tracked.</summary>
    public string? SelectedText => Selected is { } item ? _text(item) : null;

    /// <summary>The drop-down's item rows while it is open, for tests.</summary>
    public ReadOnlySpan<Node> ItemRows => System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_rows);

    private bool HasSelection => Selected is not null;

    /// <summary>Opens the drop-down.</summary>
    public void Open()
    {
        if (IsEffectivelyEnabled)
            _open.Value = true;
    }

    /// <summary>Closes the drop-down.</summary>
    public void Close() => _open.Value = false;

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        LayoutChild row = children[0];
        Size size = row.Measure(constraints);
        row.Place(0, 0);
        return constraints.Constrain(size);
    }

    private int IndexOfSelected(List<T> items)
    {
        T? selected = Reactive.Untracked(_selected);
        if (selected is null)
            return -1;
        TKey key = _key(selected);
        for (int i = 0; i < items.Count; i++)
        {
            if (EqualityComparer<TKey>.Default.Equals(_key(items[i]), key))
                return i;
        }

        return -1;
    }

    private void Snapshot()
    {
        _snapshot.Clear();
        foreach (T item in Reactive.Untracked(_items))
            _snapshot.Add(item);
    }

    /// <summary>
    /// Where the drop-down goes: over the box, with the selected item (or the first) on it, its middle on the box's
    /// middle, as WinUI places a non-editable ComboBox's list (<c>top = boxY + boxH / 2 - itemH / 2 - 4</c>); below the
    /// box when the list is longer than its maximum height and scrolls.
    /// </summary>
    private Point OverOffset()
    {
        int count = _snapshot.Count;
        if (count == 0 || (count * ComboBoxStyles.ItemStride) + (2 * ComboBoxStyles.ListMargin) > ComboBoxStyles.MaxDropDownHeight)
            return default;
        int index = Math.Max(0, IndexOfSelected(_snapshot));
        float itemMiddle = ComboBoxStyles.ListMargin + (index * ComboBoxStyles.ItemStride) + (ComboBoxStyles.ItemStride / 2);
        return new Point(0, -(Bounds.Size.Height / 2) - itemMiddle);
    }

    private Node DropDown()
    {
        Snapshot();
        _rows.Clear();
        int selected = IndexOfSelected(_snapshot);
        var column = new ColumnLayout();
        for (int i = 0; i < _snapshot.Count; i++)
        {
            int index = i;
            T item = _snapshot[i];
            bool isSelected = i == selected;
            StackLayout pill = UI.Stack().Width(3).Height(16).Style(ComboBoxStyles.SelectionPill).Opacity(isSelected ? 1 : 0).AlignSelf(Align.Center);
            RowLayout row = UI.Row(pill, UI.Text(_text(item)).Grow().Padding(start: 8))
                .AlignItems(Align.Center).Height(32).Padding(end: 11)
                .Style(ComboBoxStyles.Item)
                .Style(isSelected ? ComboBoxStyles.SelectedItem : ComboBoxStyles.UnselectedItem)
                .Selectable(() => isSelected, () => Choose(index), enterSelects: true)
                .Role(SemanticRole.ListBoxOption);
            row.Clickable(() => Choose(index)); // A click on the selected item closes the list too.
            _rows.Add(row);
            column.Add(UI.Stack(row).Padding(5, 2, 5, 2).AlignItems(Align.Stretch));
        }

        column.AlignItems(Align.Stretch).Padding(0, ComboBoxStyles.ListMargin, 0, ComboBoxStyles.ListMargin);
        ScrollViewNode scroll = UI.ScrollView(column);
        scroll.Focusable(false).AlignSelf(Align.Stretch, Align.Start);
        StackLayout root = UI.Stack(scroll).Style(FlyoutStyles.Presenter).AlignItems(Align.Stretch);
        column.OnControlKeyDown(OnDropDownKey); // Inside the scroller, which would take Home, End and the arrows for scrolling.
        return root;
    }

    private void OnOpened(WindowHost popup)
    {
        int selected = IndexOfSelected(_snapshot);
        if (_rows.Count > 0)
            _rows[Math.Max(0, selected)].Focus();
    }

    private void Choose(int index)
    {
        if ((uint)index < (uint)_snapshot.Count)
            _select(_snapshot[index]);
        _open.Value = false;
    }

    /// <summary>The closed box's keys (WinUI's <c>ComboBox::OnKeyDown</c> while closed).</summary>
    private void OnKey(KeyEventArgs e)
    {
        if (e.Target != this || _open.Peek())
            return;
        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        NamedKey key = e.Key.Named;
        if ((key == NamedKey.F4 && mods == KeyModifiers.None) || (key is NamedKey.ArrowDown or NamedKey.ArrowUp && mods == KeyModifiers.Alt))
        {
            Open();
            e.Handled = true;
            return;
        }

        if (mods != KeyModifiers.None)
            return;
        if (key is NamedKey.ArrowDown or NamedKey.ArrowUp or NamedKey.Home or NamedKey.End)
        {
            // Changes the selection while closed, without wrapping.
            Snapshot();
            int count = _snapshot.Count;
            if (count == 0)
                return;
            int current = IndexOfSelected(_snapshot);
            int next = key switch
            {
                NamedKey.ArrowDown => Math.Min(count - 1, current + 1),
                NamedKey.ArrowUp => Math.Max(0, current < 0 ? 0 : current - 1),
                NamedKey.Home => 0,
                _ => count - 1,
            };
            if (next != current)
                _select(_snapshot[next]);
            e.Handled = true;
            return;
        }

        if (key == NamedKey.Character && e.Key.CodePoint > ' ')
        {
            Snapshot();
            if (TypeAhead(e.Key.CodePoint, IndexOfSelected(_snapshot)) is int match and >= 0)
                _select(_snapshot[match]);
            e.Handled = true;
        }
    }

    /// <summary>The open list's keys (WinUI's <c>ComboBox::OnKeyDown</c> while open).</summary>
    private void OnDropDownKey(KeyEventArgs e)
    {
        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        NamedKey key = e.Key.Named;
        int focused = e.Target is { } target ? _rows.IndexOf(target) : -1;
        int count = _rows.Count;
        if ((key == NamedKey.F4 && mods == KeyModifiers.None) || (key is NamedKey.ArrowDown or NamedKey.ArrowUp && mods == KeyModifiers.Alt))
        {
            _open.Value = false;
            e.Handled = true;
            return;
        }

        if (mods != KeyModifiers.None || count == 0)
            return;
        int next = key switch
        {
            NamedKey.ArrowDown => Math.Min(count - 1, focused + 1),
            NamedKey.ArrowUp => Math.Max(0, focused - 1),
            NamedKey.Home => 0,
            NamedKey.End => count - 1,
            NamedKey.PageDown => Math.Min(count - 1, focused + 14),
            NamedKey.PageUp => Math.Max(0, focused - 14),
            NamedKey.ArrowLeft or NamedKey.ArrowRight => focused, // Swallowed, as in WinUI.
            _ => -2,
        };
        if (next >= 0)
        {
            _rows[next].Focus();
            e.Handled = true;
            return;
        }

        if (key == NamedKey.Tab)
        {
            _open.Value = false; // Closes, and Tab goes on from the box.
            return;
        }

        if (key == NamedKey.Character && e.Key.CodePoint > ' ')
        {
            if (TypeAhead(e.Key.CodePoint, focused) is int match and >= 0)
            {
                _select(_snapshot[match]);
                _rows[match].Focus();
            }

            e.Handled = true;
        }
    }

    /// <summary>
    /// WinUI's text search: a character within a second of the last continues the string and searches from the current
    /// item, otherwise a new string searches from the next one, wrapping; a prefix match that ignores case.
    /// </summary>
    private int? TypeAhead(int codePoint, int current)
    {
        long now = WindowHost?.Clock.Now.Ticks ?? 0;
        string ch = char.ConvertFromUtf32(codePoint);
        bool continues = _typed.Length > 0 && now - _typedAt < TimeSpan.TicksPerSecond; // Source: ComboBox::HasSearchStringTimedOut, 1 s.
        _typed = continues ? _typed + ch : ch;
        _typedAt = now;
        int count = _snapshot.Count;
        int start = continues ? Math.Max(current, 0) : current + 1;
        for (int k = 0; k < count; k++)
        {
            int i = (start + k) % count;
            if (_text(_snapshot[i]).TrimStart().StartsWith(_typed, StringComparison.CurrentCultureIgnoreCase))
                return i;
        }

        return -1;
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A drop-down selection: WinUI's <c>ComboBox</c> (not editable). The box shows the selected item's text, or the
    /// placeholder; a click, <c>Enter</c>, <c>Space</c>, <c>F4</c> or <c>Alt</c>+<c>Down</c> opens the list.
    /// </summary>
    /// <param name="selected">The selected item, or <see langword="null"/> for none; tracked.</param>
    /// <param name="select">Writes the item the user chose.</param>
    /// <param name="items">The items, as <c>For</c> takes them; read each time the list opens.</param>
    /// <param name="key">Identifies an item (the selection is matched by key).</param>
    /// <param name="text">An item's text, shown in the list and in the box, and searched by type-ahead.</param>
    /// <param name="placeholder">Shown in the box while nothing is selected.</param>
    /// <remarks>
    /// <para>
    /// The box looks like a standard button with WinUI's padding (12, 5, 0, 7) and a 12 px chevron 14 px from its end,
    /// at least 64 x 32. The list is the flyout's presenter at least as wide as the box, with 32 px items (2 px apart,
    /// padding 11, 5, 11, 7, radius 3) and a 3 x 16 accent pill on the selected one. It opens over the box with the
    /// selected item on it, as WinUI does, kept on screen; a list of more than about 14 items, taller than 504 px, opens
    /// below and scrolls. It appears at once and opaque, as WinUI's <c>SplitOpenThemeAnimation</c> makes it (250 ms, its timing in
    /// <c>SplitOpenThemeAnimation_Partial.h</c>), whose growing clip is not reproduced.
    /// </para>
    /// <para>
    /// Closed, the up and down arrows, <c>Home</c> and <c>End</c> change the selection without opening; open, they move
    /// focus, <c>Enter</c> or <c>Space</c> selects and closes, <c>Escape</c> closes, <c>Tab</c> closes and moves on.
    /// Typing selects the next item that starts with what was typed within a second, open or closed. While the list is
    /// open the items are those read when it opened. The editable form is not built.
    /// </para>
    /// </remarks>
    public static ComboBoxNode<T, TKey> ComboBox<T, TKey>(Func<T?> selected, Action<T> select, Func<IEnumerable<T>> items, Func<T, TKey> key,
        Func<T, string> text, string? placeholder = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(text);
        return new ComboBoxNode<T, TKey>(selected, select, items, key, text, placeholder);
    }

    /// <summary>A drop-down selection of strings, bound to the selected string (<see langword="null"/> for none).</summary>
    public static ComboBoxNode<string, string> ComboBox(Func<string?> selected, Action<string> select, string[] items, string? placeholder = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        return ComboBox(selected, select, () => items, static s => s, static s => s, placeholder);
    }
}
