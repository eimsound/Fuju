using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Controls;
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

    /// <summary>The selected item's 3 x 16 pill at its start, radius 1.5; it shortens to 0.625 of its height while the item is pressed.</summary>
    public static Style SelectionPill => s_pill ??= FlyoutStyles.Freeze(new Style().Background(Pill).CornerRadius(1.5f)
        .Transition(StyleProperties.Scale, FluentMotion.ControlFast) // Source: ComboBox_themeresources.xaml, ComboBoxItemScaleAnimationDuration 167 ms, KeySpline 0,0,0,1.
        .Pressed(static s => s.Scale(1, 0.625f))); // Source: ComboBoxItemPillMinScale.

    /// <summary>Source: <c>SplitCloseThemeAnimation_Partial.h</c>, <c>s_OpacityChangeDuration</c>: a closing list fades out over 83 ms, linear.</summary>
    internal static readonly Motion CloseFade = Motion.Milliseconds(83);

    /// <summary>Source: <c>SplitCloseThemeAnimation_Partial.h</c>, <c>s_OpacityChangeBeginTime</c>: the fade ends the animation's 167 ms.</summary>
    internal static readonly TimeSpan CloseFadeDelay = TimeSpan.FromMilliseconds(84);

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
    private readonly Func<IEnumerable<T>> _source;
    private readonly Func<T, TKey> _key;
    private readonly DropDownItems<T, TKey> _items;
    private readonly Signal<bool> _open = new(false);
    private readonly Scope? _owner = Scope.Current;
    private Signal<Validation>? _validation; // Made with the message, the first time there is one.
    private RowLayout? _message;
    private float _messageBand; // The height the message takes below the box, with the space between them.
    private bool _pressedMessage;
    private Func<T, Node>? _selectionTemplate;
    private readonly Signal<int> _templates = new(0); // Grows as a template is set.
    private readonly Signal<T?> _shown = new(default); // The selected item: a template's content stays while it does, whatever else the application's function reads.
    private DropDownListNode<T, TKey>? _list; // The last one opened.
    private float? _overlap; // How far down the open list the item over the box is.
    private float _maxDropDownHeight = ComboBoxStyles.MaxDropDownHeight;
    private readonly TypeAhead _typeAhead = new() { Comparison = StringComparison.CurrentCultureIgnoreCase };

    internal ComboBoxNode(Func<T?> selected, Action<T> select, Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, string> text, ContentSlot? placeholder)
    {
        _selected = selected;
        _select = select;
        _source = items;
        _key = key;
        _items = new DropDownItems<T, TKey>(key, text);
        PlaceholderContent = placeholder;
        Effect.Start(() => _shown.Value = _selected());
        StackLayout content = UI.Stack(UI.Dynamic(BoxContent)).Style(() => HasSelection ? ComboBoxStyles.LabelStyle : ComboBoxStyles.PlaceholderStyle);
        content.InteractionStateFrom(this);
        Node chevron = UI.Icon(Glyphs.ChevronDown).Width(12).Height(12).Style(ComboBoxStyles.ChevronStyle);
        chevron.InteractionStateFrom(this);
        RowLayout row = UI.Row(content.Grow().Padding(start: 12, top: 5, bottom: 7), UI.Stack(chevron).Padding(start: 12, end: 14))
            .AlignItems(Align.Center).MinHeight(32);
        AddChild(row);
        this.Style(ButtonStyles.Standard).MinWidth(64).Clickable(Click);
        ContentPadding = default;
        this.OnControlKeyDown(OnKey);

        PopupPresenter look = AppTheme.Design.Popups;
        var options = new PopupOptions
        {
            Direction = PopupDirection.Below,
            Align = PopupAlign.Start,
            Margin = look.ShadowMargin,
            Anchor = this,
            MatchesAnchorWidth = true,
            Adjustments = PopupAdjustments.Slide | PopupAdjustments.Shrink,
            Offset = () => OverOffset(),
            Dismissed = () => _open.Value = false,
            Opened = OnOpened,
            Backdrop = look.FlyoutBackdrop,
        };
        Popup = UI.ShowPopup(() => _open.Value, () => DropDown(), options); // SplitOpenThemeAnimation: opaque at once; its clip is not reproduced.
        AttachFragment(Popup);
        SemanticBehaviour = this;
    }

    /// <summary>
    /// The box's validation, shown below it as a text box shows its own; <see cref="Validation.None"/> for none. An error
    /// also turns the box's border red while it is enabled, and marks it invalid.
    /// </summary>
    public Validation ValidationStatus
    {
        get => _validation?.Peek() ?? Validation.None;
        set
        {
            if (value == ValidationStatus)
                return;
            _validation ??= AddValidationMessage();
            _validation.Value = value;
            SetErrorBorder(value.State == ValidationState.Error ? AppTheme.Design.TextFields.ErrorBorder : null);
            InvalidateLayout();
            InvalidateSemantics();
        }
    }

    /// <summary>The placeholder's text, or the name given with other content; tracked.</summary>
    public string? PlaceholderText => PlaceholderContent?.Name;

    /// <summary>What the box shows while nothing is selected, if anything.</summary>
    public ContentSlot? PlaceholderContent { get; }

    /// <summary>The drop-down's popup.</summary>
    public PopupNode Popup { get; }

    /// <summary>Whether the drop-down is open; tracked.</summary>
    public bool IsDropDownOpen => _open.Value;

    /// <summary>The selected item, if any; tracked.</summary>
    public T? Selected => _selected();

    /// <summary>The selected item's text, or <see langword="null"/>: the value accessibility reports; tracked.</summary>
    public string? SelectedText => Selected is { } item ? _items.TextOf(item) : null;

    /// <summary>The drop-down's item rows while it is open, for tests: those in or near view, the only ones there are.</summary>
    public ReadOnlySpan<Node> ItemRows => OpenList is { } list ? list.BuiltRows() : default;

    /// <summary>
    /// The tallest the drop-down grows, in logical pixels, before it scrolls (WinUI's <c>MaxDropDownHeight</c>);
    /// <see cref="ComboBoxStyles.MaxDropDownHeight"/> by default. A change shows the next time it opens.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a positive, finite number.</exception>
    public float MaxDropDownHeight
    {
        get => _maxDropDownHeight;
        set => _maxDropDownHeight = DropDownListStyles.CheckedMaxHeight(value);
    }

    private DropDownListNode<T, TKey>? OpenList => _list is { IsMounted: true } list ? list : null;

    private bool HasSelection => Selected is not null;

    /// <summary>Opens the drop-down.</summary>
    public void Open()
    {
        if (IsEffectivelyEnabled)
            _open.Value = true;
    }

    /// <summary>Closes the drop-down.</summary>
    public void Close() => _open.Value = false;

    /// <summary>The box itself, without the validation message below it.</summary>
    protected override Rect FrameBounds => new(0, 0, Bounds.Size.Width, Math.Max(0, Bounds.Size.Height - _messageBand));

    /// <summary>The message row, for tests.</summary>
    internal RowLayout? ValidationRow => _message;

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        LayoutChild row = children[0];
        if (children.Count == 1 || !_message!.IsVisible)
        {
            _messageBand = 0;
            Size size = row.Measure(constraints);
            row.Place(0, 0);
            return constraints.Constrain(size);
        }

        // As a text box: the message wraps in the width the box may take, and the box keeps its least height above it.
        float gap = AppTheme.Design.TextFields.ValidationGap;
        LayoutChild message = children[1];
        Size said = message.Measure(new Constraints(0, constraints.MaxWidth, 0, float.PositiveInfinity));
        _messageBand = said.Height + gap;
        float maxHeight = Math.Max(0, constraints.MaxHeight - _messageBand);
        float minHeight = Math.Min(Math.Max(0, constraints.MinHeight - _messageBand), maxHeight);
        float width = constraints.Constrain(new Size(said.Width, 0)).Width;
        Size box = row.Measure(new Constraints(width, constraints.MaxWidth, minHeight, maxHeight));
        row.Place(0, 0);
        message.Place(IsRightToLeft ? box.Width - said.Width : 0, box.Height + gap);
        return constraints.Constrain(new Size(box.Width, box.Height + _messageBand));
    }

    /// <summary>A click or a key press on the box opens the list; a click on the message below it is the message's.</summary>
    private void Click()
    {
        if (!_pressedMessage)
            Open();
        _pressedMessage = false;
    }

    private Signal<Validation> AddValidationMessage()
    {
        var state = new Signal<Validation>(Validation.None);
        if (_owner is { IsDisposed: false })
            _owner.Run(Make);
        else
            Make();
        return state;

        void Make()
        {
            RowLayout message = UI.ValidationMessage(() => state.Value);
            _message = message;
            AddChild(message);
            this.OnPointerPressed(e => _pressedMessage = e.Target is { } target && message.IsAncestorOrSelf(target));
        }
    }

    internal void SetItemTemplate(Func<T, Node> template)
    {
        _items.ItemTemplate = template;
        _templates.Value = _templates.Peek() + 1;
    }

    internal void SetSelectionTemplate(Func<T, Node> template)
    {
        _selectionTemplate = template;
        _templates.Value = _templates.Peek() + 1;
    }

    internal void AddItemContainer(Action<T, Node> configure) => _items.ItemContainer += configure;

    /// <summary>What the box shows: the selected item, by a template if there is one, or the placeholder.</summary>
    private Node? BoxContent()
    {
        _ = _templates.Value;
        Func<T, Node>? template = _selectionTemplate ?? _items.ItemTemplate; // WinUI's SelectionBoxItemTemplate is the ItemTemplate.
        if (template is null && PlaceholderContent is null or { IsText: true })
            return UI.Text(() => SelectedText ?? PlaceholderText ?? string.Empty).MaxLines(1);
        T? item = _shown.Value;
        return Reactive.Untracked(() =>
            item is null ? PlaceholderContent?.ToNode(static t => t.MaxLines(1))
            : template is not null ? template(item)
            : UI.Text(_items.TextOf(item)).MaxLines(1));
    }

    private int IndexOfSelected()
    {
        T? selected = Reactive.Untracked(_selected);
        return selected is null ? -1 : _items.IndexOf(new DropDownKey<TKey>(_key(selected), 0));
    }

    private bool IsSelected(DropDownKey<TKey> key) =>
        key.Occurrence == 0 && _selected() is { } selected && EqualityComparer<TKey>.Default.Equals(_key(selected), key.Value);

    /// <summary>
    /// Where the drop-down goes: over the box, with the selected item (or the first) on it, its middle on the box's
    /// middle, as WinUI places a non-editable ComboBox's list (<c>top = boxY + boxH / 2 - itemH / 2 - 4</c>); below the
    /// box when the list is longer than its maximum height and scrolls. It is decided as the list opens: what is chosen
    /// or loaded later does not move it.
    /// </summary>
    private Point OverOffset()
    {
        if (_overlap is null)
        {
            if (OpenList is not { } list)
                return default;
            _overlap = list.FitsWhole && list.MiddleOf(Math.Max(0, IndexOfSelected())) is { } middle ? middle : -1;
        }

        // The popup is placed against the whole node: up past the message first.
        return _overlap is >= 0 and var over
            ? new Point(0, -_messageBand - (FrameBounds.Height / 2) - over)
            : new Point(0, -_messageBand);
    }

    private DropDownListNode<T, TKey> DropDown()
    {
        _overlap = null;
        _list = new DropDownListNode<T, TKey>(_items, () => _items.Load(_source()), IsSelected, Choose, OnDropDownKey, _maxDropDownHeight);
        _list.Reveal(IndexOfSelected());
        return _list.Exit(static s => s.Opacity(0)).ExitTiming(StyleProperties.Opacity, ComboBoxStyles.CloseFade, ComboBoxStyles.CloseFadeDelay);
    }

    private void OnOpened(WindowHost popup)
    {
        if (OpenList is not { } list)
            return;
        list.KeepFocus();
        list.TakeFocus(_items.SeekNear(Math.Max(0, IndexOfSelected()), 1));
    }

    private void Choose(int index)
    {
        if ((uint)index < (uint)_items.Count)
            _select(_items[index]);
        _open.Value = false;
    }

    private void Load() => _items.Load(Reactive.Untracked(_source));

    /// <summary>The closed box's keys (WinUI's <c>ComboBox::OnKeyDown</c> while closed).</summary>
    private void OnKey(KeyEventArgs e)
    {
        _pressedMessage = false;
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
            Load();
            int count = _items.Count;
            if (count == 0)
                return;
            int current = IndexOfSelected();
            int next = key switch
            {
                NamedKey.ArrowDown => _items.Seek(current + 1, 1),
                NamedKey.ArrowUp => current < 0 ? _items.Seek(0, 1) : _items.Seek(current - 1, -1),
                NamedKey.Home => _items.Seek(0, 1),
                _ => _items.Seek(count - 1, -1),
            };
            if (next >= 0 && next != current)
                _select(_items[next]);
            e.Handled = true;
            return;
        }

        if (key == NamedKey.Character && e.Key.CodePoint > ' ')
        {
            Load();
            if (Search(e.Key.CodePoint, IndexOfSelected()) is int match and >= 0)
                _select(_items[match]);
            e.Handled = true;
        }
    }

    /// <summary>The open list's keys (WinUI's <c>ComboBox::OnKeyDown</c> while open).</summary>
    private void OnDropDownKey(KeyEventArgs e)
    {
        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        NamedKey key = e.Key.Named;
        if ((key == NamedKey.F4 && mods == KeyModifiers.None) || (key is NamedKey.ArrowDown or NamedKey.ArrowUp && mods == KeyModifiers.Alt))
        {
            _open.Value = false;
            e.Handled = true;
            return;
        }

        int count = _items.Count;
        if (mods != KeyModifiers.None || count == 0 || OpenList is not { } list)
            return;
        int focused = list.CurrentIndex;
        int page = Math.Max(1, (int)(_maxDropDownHeight / ComboBoxStyles.ItemStride));
        int? next = key switch
        {
            NamedKey.ArrowDown => _items.Seek(focused + 1, 1),
            NamedKey.ArrowUp => _items.Seek(focused - 1, -1),
            NamedKey.Home => _items.Seek(0, 1),
            NamedKey.End => _items.Seek(count - 1, -1),
            NamedKey.PageDown => _items.SeekNear(Math.Min(count - 1, focused + page), 1),
            NamedKey.PageUp => _items.SeekNear(Math.Max(0, focused - page), -1),
            NamedKey.ArrowLeft or NamedKey.ArrowRight => focused, // Swallowed, as in WinUI.
            _ => null,
        };
        if (next is { } index)
        {
            list.TakeFocus(index);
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
            if (Search(e.Key.CodePoint, focused) is int match and >= 0)
            {
                _select(_items[match]);
                list.TakeFocus(match);
            }

            e.Handled = true;
        }
    }

    /// <summary>The item a typed character leads to from the current one, or -1; disabled items are passed over.</summary>
    private int Search(int codePoint, int current) => _typeAhead.Find(codePoint, WindowHost?.Clock.Now ?? TimeSpan.Zero,
        _items.Count, current, i => _items.TextOf(_items[i]), _items.IsEnabled);
}

public static partial class FluentUI
{
    /// <summary>
    /// A drop-down selection: WinUI's <c>ComboBox</c> (not editable). The box shows the selected item's text, or the
    /// placeholder; a click, <c>Enter</c>, <c>Space</c>, <c>F4</c> or <c>Alt</c>+<c>Down</c> opens the list.
    /// </summary>
    /// <param name="selected">The selected item, or <see langword="null"/> for none; tracked.</param>
    /// <param name="select">Writes the item the user chose.</param>
    /// <param name="items">The items, as <c>For</c> takes them; tracked while the list is open.</param>
    /// <param name="key">Identifies an item (the selection is matched by key).</param>
    /// <param name="text">An item's text, shown in the list and in the box, and searched by type-ahead; its accessible name when a template shows it.</param>
    /// <param name="placeholder">Shown in the box while nothing is selected: a text, one that follows state, or any content.</param>
    /// <remarks>
    /// <para>
    /// The box looks like a standard button with WinUI's padding (12, 5, 0, 7) and a 12 px chevron 14 px from its end,
    /// at least 64 x 32. The list is the flyout's presenter at least as wide as the box, with 32 px items (2 px apart,
    /// padding 11, 5, 11, 7, radius 3) and a 3 x 16 accent pill on the selected one. It opens over the box with the
    /// selected item on it, as WinUI does, kept on screen; a list of more than about 14 items, taller than 504 px
    /// (<see cref="ComboBoxNode{T, TKey}.MaxDropDownHeight"/>), opens below and scrolls, and only the items in or near view
    /// have nodes. It appears at once and opaque, as WinUI's <c>SplitOpenThemeAnimation</c> makes it (250 ms, its timing in
    /// <c>SplitOpenThemeAnimation_Partial.h</c>), whose growing clip is not reproduced;
    /// it closes with that of <c>SplitCloseThemeAnimation</c>, a fade over the last 83 of 167 ms.
    /// </para>
    /// <para>
    /// Closed, the up and down arrows, <c>Home</c> and <c>End</c> change the selection without opening; open, they move
    /// focus, <c>Enter</c> or <c>Space</c> selects and closes, <c>Escape</c> closes, <c>Tab</c> closes and moves on.
    /// Typing selects the next item that starts with what was typed within a second, open or closed. While the list is
    /// open it follows its items, matched by key: one that loads late fills in. The editable form is not built.
    /// </para>
    /// <para>
    /// <c>.ItemTemplate(...)</c> shows any content for an item, <c>.SelectionTemplate(...)</c> something else in the box, and
    /// <c>.ItemContainer(...)</c> changes an item's row: disables it, gives it a tooltip or a test identifier.
    /// </para>
    /// </remarks>
    public static ComboBoxNode<T, TKey> ComboBox<T, TKey>(Func<T?> selected, Action<T> select, Func<IEnumerable<T>> items, Func<T, TKey> key,
        Func<T, string> text, ContentSlot? placeholder = null)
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
    public static ComboBoxNode<string, string> ComboBox(Func<string?> selected, Action<string> select, string[] items, ContentSlot? placeholder = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        return ComboBox(selected, select, () => items, static s => s, static s => s, placeholder);
    }
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Shows a validation message below the box, after an icon of its state, and with an error turns the box's border red,
    /// as <c>.Validation(...)</c> does for a text box; <see cref="Validation.None"/> removes it. Usually given as a tracked
    /// function of the selection.
    /// </summary>
    /// <param name="box">The drop-down selection.</param>
    /// <param name="validation">The state and its message.</param>
    /// <remarks>The message describes the box to assistive technologies, and a box with an error is invalid.</remarks>
    /// <example><c>ComboBox(...).Validation(() =&gt; Plan is null ? Validation.Error("Choose a plan") : Validation.None)</c></example>
    [Modifier]
    public static ComboBoxNode<T, TKey> Validation<T, TKey>(this ComboBoxNode<T, TKey> box, Validation validation)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(box);
        box.ValidationStatus = validation;
        return box;
    }

    /// <summary>
    /// Shows content of your own for each item, in the list and, unless <see cref="SelectionTemplate{T, TKey}"/> says
    /// otherwise, in the box, as WinUI's <c>ItemTemplate</c> does. The item's text stays its accessible name and what
    /// type-ahead searches. Rows are as high as their content, and at least 32 px.
    /// </summary>
    /// <param name="box">The drop-down selection.</param>
    /// <param name="template">Creates an item's content, for each row that comes into view and for the box; not tracked.</param>
    /// <example><c>ComboBox(...).ItemTemplate(c =&gt; Row(Icon(c.Flag), Text(c.Name)).Gap(8))</c></example>
    public static ComboBoxNode<T, TKey> ItemTemplate<T, TKey>(this ComboBoxNode<T, TKey> box, Func<T, Node> template)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(box);
        ArgumentNullException.ThrowIfNull(template);
        box.SetItemTemplate(template);
        return box;
    }

    /// <summary>
    /// Shows content of your own for the selected item in the box, where the list shows its text or
    /// <see cref="ItemTemplate{T, TKey}(ComboBoxNode{T, TKey}, Func{T, Node})"/>: a shorter form, say.
    /// </summary>
    /// <param name="box">The drop-down selection.</param>
    /// <param name="template">Creates the content each time another item is selected; not tracked.</param>
    public static ComboBoxNode<T, TKey> SelectionTemplate<T, TKey>(this ComboBoxNode<T, TKey> box, Func<T, Node> template)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(box);
        ArgumentNullException.ThrowIfNull(template);
        box.SetSelectionTemplate(template);
        return box;
    }

    /// <summary>
    /// Changes the row the list makes for an item with any modifier: <c>.Enabled(...)</c>, a tooltip, a test identifier.
    /// The keyboard and type-ahead pass over a disabled row. Called again, it adds to what was said before.
    /// </summary>
    /// <param name="box">The drop-down selection.</param>
    /// <param name="configure">
    /// Called with the item and its row after the control's own modifiers, for each row that comes into view, and not
    /// tracked. It is also called with a row that is never shown, to learn whether an item without one (while the list is
    /// closed, or out of view) is enabled, so leave everything but the row alone.
    /// </param>
    /// <example><c>ComboBox(...).ItemContainer((plan, row) =&gt; row.Enabled(() =&gt; plan.IsAvailable))</c></example>
    public static ComboBoxNode<T, TKey> ItemContainer<T, TKey>(this ComboBoxNode<T, TKey> box, Action<T, Node> configure)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(box);
        ArgumentNullException.ThrowIfNull(configure);
        box.AddItemContainer(configure);
        return box;
    }
}
