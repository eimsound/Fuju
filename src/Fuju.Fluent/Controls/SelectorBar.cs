using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>One item in a <see cref="SelectorBarNode"/>: its label, optional icon, and enabled condition.</summary>
public sealed class SelectorBarItem
{
    internal SelectorBarItem(string text, VectorPath? icon, Func<bool>? isEnabled)
    {
        Text = text;
        Icon = icon;
        IsEnabled = isEnabled;
    }

    /// <summary>The item's display text.</summary>
    public string Text { get; }

    /// <summary>The optional 16 px icon shown before the text.</summary>
    public VectorPath? Icon { get; }

    /// <summary>Whether the item can be selected; tracked. <see langword="null"/> for always enabled.</summary>
    public Func<bool>? IsEnabled { get; }
}

/// <summary>
/// The Fluent 2 looks and geometry of <see cref="SelectorBarNode"/>, from WinUI's
/// <c>SelectorBar_themeresources.xaml</c> and <c>SelectorBarItem_themeresources.xaml</c>.
/// </summary>
public static class SelectorBarStyles
{
    private static Style? s_item, s_selectedItem;

    /// <summary>The horizontal gap between adjacent selector bar items, in logical pixels.</summary>
    public const float ItemSpacing = 4;

    /// <summary>The minimum height of a selector bar item, in logical pixels.</summary>
    public const float ItemMinHeight = 36;

    /// <summary>The side length of an item's icon, in logical pixels.</summary>
    public const float IconSize = 16;

    /// <summary>The gap between an item's icon and its text, in logical pixels.</summary>
    public const float IconSpacing = 8;

    /// <summary>The height of the bottom selection indicator pill, in logical pixels.</summary>
    public const float IndicatorHeight = 3;

    /// <summary>The horizontal inset from each edge of the selected item to the selection indicator pill, in logical pixels.</summary>
    public const float IndicatorInset = 12;

    /// <summary>The minimum width of the bottom selection indicator pill, in logical pixels.</summary>
    public const float IndicatorMinWidth = 16;

    /// <summary>The padding inside each selector bar item: 12 horizontal, 6 vertical.</summary>
    public static Insets ItemPadding => new(12, 6);

    /// <summary>Item backgrounds across rest, hover, pressed and disabled states.</summary>
    public static readonly StateTokens ItemBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>Unselected item text and icon foregrounds across states.</summary>
    public static readonly StateTokens ItemForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Selected item text and icon foregrounds across states.</summary>
    public static readonly StateTokens SelectedForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Bottom selection indicator pill fill: <c>AccentFillColorDefault</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken SelectionIndicator =
        ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight);

    /// <summary>Bottom selection indicator pill fill when disabled.</summary>
    public static readonly ColorToken SelectionIndicatorDisabled =
        ColorToken.DefineAlias(FluentColors.AccentFillColorDisabled, HighContrastRole.GrayText);

    /// <summary>The unselected item style.</summary>
    public static Style Item => s_item ??= BuildItem(selected: false);

    /// <summary>The selected item style, with semibold text.</summary>
    public static Style SelectedItem => s_selectedItem ??= BuildItem(selected: true);

    private static Style BuildItem(bool selected)
    {
        StateTokens fg = selected ? SelectedForeground : ItemForeground;
        Style style = new Style()
            .Background(ItemBackground.Rest)
            .Foreground(fg.Rest)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Padding(ItemPadding)
            .Cursor(CursorShape.Arrow)
            .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
            .Hover(s => s.Background(ItemBackground.Hover).Foreground(fg.Hover))
            .Pressed(s => s.Background(ItemBackground.Pressed).Foreground(fg.Pressed))
            .Disabled(s => s.Background(ItemBackground.Disabled).Foreground(fg.Disabled))
            .FocusVisible(static s => s.FocusVisual());
        if (selected)
            style.FontWeight(600);
        style.Freeze();
        return style;
    }
}

/// <summary>
/// A Fluent 2 selector bar made by <see cref="FluentUI.SelectorBar(Func{int}, Action{int}, SelectorBarItem[])"/>:
/// a horizontal row of selectable items with an animated bottom selection indicator and single-tab-stop roving
/// keyboard focus (WinUI's <c>SelectorBar</c>).
/// </summary>
/// <remarks>
/// Accessibility: role <see cref="SemanticRole.TabList"/>; each item has role <see cref="SemanticRole.Tab"/> with
/// the SelectionItem pattern.
/// </remarks>
public sealed partial class SelectorBarNode : Layout
{
    private readonly Func<int> _selected;
    private readonly Action<int> _select;
    private readonly SelectorBarItem[] _items;
    private readonly Node[] _buttons;
    private readonly Signal<bool> _focusInside = new(false);
    private readonly Animated<float> _pillStart = Animated.Create(0f);
    private readonly Animated<float> _pillEnd = Animated.Create(0f);

    private bool _pillPlaced;
    private bool _lastRtl;
    private bool _animateNextSync;
    private int _lastSelected = -1;
    private float _targetStart;
    private float _targetEnd;

    internal SelectorBarNode(Func<int> selectedIndex, Action<int> select, SelectorBarItem[] items)
    {
        _selected = selectedIndex;
        _select = select;
        _items = new SelectorBarItem[items.Length];
        _buttons = new Node[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            SelectorBarItem item = items[i] ?? throw new ArgumentNullException(nameof(items), "A selector bar item cannot be null.");
            _items[i] = item;
            RowLayout button = CreateButton(i, item);
            _buttons[i] = button;
            AddChild(button);
        }

        for (int i = 0; i < _buttons.Length; i++)
        {
            int index = i;
            _buttons[index].TabStop(() => !_focusInside.Value && IsEntry(index));
        }

        this.Role(SemanticRole.TabList);
        this.OnControlKeyDown(OnKey);

        Binding<int>.Start(this, () => SelectedIndex, static (n, v) => ((SelectorBarNode)n).OnSelectionChanged(v));
        Binding<float>.Start(this, () => _pillStart.Value, static (n, _) => ((SelectorBarNode)n).InvalidatePaint());
        Binding<float>.Start(this, () => _pillEnd.Value, static (n, _) => ((SelectorBarNode)n).InvalidatePaint());
    }

    /// <summary>The selected item index, clamped to the items (or -1 when empty); tracked.</summary>
    public int SelectedIndex
    {
        get
        {
            int i = _selected();
            return _items.Length == 0 ? -1 : Math.Clamp(i, 0, _items.Length - 1);
        }
    }

    private int SelectedIndexUntracked() =>
        _items.Length == 0 ? -1 : Math.Clamp(Reactive.Untracked(_selected), 0, _items.Length - 1);

    /// <summary>The item buttons in order, for styling and tests.</summary>
    public ReadOnlySpan<Node> ItemButtons => _buttons;

    private RowLayout CreateButton(int index, SelectorBarItem item)
    {
        var button = new RowLayout();
        button.AlignItems(Align.Baseline).Justify(Justify.Center).Gap(SelectorBarStyles.IconSpacing); // The icon centred on the text's letters.
        if (item.Icon is not null)
            button.Add(UI.Icon(item.Icon).Width(SelectorBarStyles.IconSize).Height(SelectorBarStyles.IconSize));
        button.Add(UI.Text(item.Text).MaxLines(1));
        if (item.IsEnabled is not null)
            button.Enabled(item.IsEnabled);
        button.Style(() => SelectedIndex == index ? SelectorBarStyles.SelectedItem : SelectorBarStyles.Item)
            .Selectable(() => SelectedIndex == index, () => _select(index), enterSelects: true)
            .Role(SemanticRole.Tab)
            .OnFocusChanged(focused => _focusInside.Value = focused || IsFocusInside());
        return button;
    }

    private void OnSelectionChanged(int selected)
    {
        if (_pillPlaced && selected != _lastSelected)
            _animateNextSync = true;
        InvalidateLayout();
        InvalidatePaint();
    }

    private bool IsEntry(int index)
    {
        int selected = SelectedIndex;
        if ((uint)selected < (uint)_buttons.Length && IsItemEnabled(selected))
            return index == selected;
        for (int i = 0; i < _buttons.Length; i++)
        {
            if (IsItemEnabled(i))
                return index == i;
        }

        return false;
    }

    private bool IsItemEnabled(int index) =>
        (_items[index].IsEnabled?.Invoke() ?? true) && (_buttons[index]?.IsEffectivelyEnabled ?? true);

    private bool IsFocusInside() =>
        WindowHost?.FocusedNode is { } focused && Array.IndexOf(_buttons, focused) >= 0;

    private void OnKey(KeyEventArgs e)
    {
        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        if ((mods & ~KeyModifiers.Control) != 0)
            return;
        int focused = e.Target is Node target ? Array.IndexOf(_buttons, target) : -1;
        if (focused < 0 || _buttons.Length == 0)
            return;

        bool select = (mods & KeyModifiers.Control) == 0;
        bool rtl = ResolvedDirection == LayoutDirection.RightToLeft;
        switch (e.Key.Named)
        {
            case NamedKey.ArrowRight:
                MoveFocus(focused + (rtl ? -1 : 1), rtl ? -1 : 1, select);
                e.Handled = true;
                break;
            case NamedKey.ArrowLeft:
                MoveFocus(focused + (rtl ? 1 : -1), rtl ? 1 : -1, select);
                e.Handled = true;
                break;
            case NamedKey.Home:
                MoveFocus(0, 1, select);
                e.Handled = true;
                break;
            case NamedKey.End:
                MoveFocus(_buttons.Length - 1, -1, select);
                e.Handled = true;
                break;
        }
    }

    private void MoveFocus(int start, int step, bool select)
    {
        for (int i = start; i >= 0 && i < _buttons.Length; i += step)
        {
            Node next = _buttons[i];
            if (next.IsMounted && next.IsEffectivelyEnabled && next.Focus())
            {
                if (select)
                    _select(i);
                return;
            }
        }
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        int count = children.Count;
        if (count == 0)
        {
            _pillPlaced = false;
            return constraints.Constrain(new Size(0, SelectorBarStyles.ItemMinHeight));
        }

        float gap = SelectorBarStyles.ItemSpacing;
        float itemHeight = MathF.Min(MathF.Max(SelectorBarStyles.ItemMinHeight, constraints.MinHeight), constraints.MaxHeight);
        float x = 0;
        float height = itemHeight;
        int selected = SelectedIndexUntracked();
        float selectedX = 0;
        float selectedWidth = 0;
        bool hasSelected = false;

        for (int i = 0; i < count; i++)
        {
            LayoutChild child = children[i];
            Size size = child.Measure(new Constraints(0, constraints.MaxWidth, itemHeight, itemHeight));
            child.Place(x, 0);
            if (i == selected)
            {
                selectedX = x;
                selectedWidth = size.Width;
                hasSelected = true;
            }

            x += size.Width + (i + 1 < count ? gap : 0);
            height = MathF.Max(height, size.Height);
        }

        Size own = constraints.Constrain(new Size(x, height));
        bool rtl = children.Direction == LayoutDirection.RightToLeft;
        if (hasSelected)
        {
            float physicalX = ResolvedPadding.Left + (rtl ? own.Width - selectedX - selectedWidth : selectedX);
            float inset = SelectorBarStyles.IndicatorInset;
            float pillWidth = MathF.Max(SelectorBarStyles.IndicatorMinWidth, selectedWidth - (inset * 2f));
            pillWidth = MathF.Min(pillWidth, MathF.Max(0f, selectedWidth));
            float start = physicalX + ((selectedWidth - pillWidth) * 0.5f);
            float end = start + pillWidth;
            SyncPill(selected, start, end, rtl);
        }
        else
        {
            _pillPlaced = false;
            _lastSelected = -1;
        }

        return own;
    }

    private void SyncPill(int selected, float start, float end, bool rtl)
    {
        bool directionChanged = _pillPlaced && _lastRtl != rtl;
        bool animate = _pillPlaced && !directionChanged && (_animateNextSync || selected != _lastSelected) &&
                       WindowHost is { IsShowing: true } host && !host.Clock.ReducesMotion;

        if (!_pillPlaced || directionChanged)
        {
            _pillStart.SnapTo(start);
            _pillEnd.SnapTo(end);
        }
        else if (animate)
        {
            Motion motion = WindowHost!.Theme.Get(FluentMotion.ControlNormal);
            _ = _pillStart.AnimateTo(start, motion);
            _ = _pillEnd.AnimateTo(end, motion);
        }
        else if (!_pillStart.IsRunning && !_pillEnd.IsRunning &&
                 (MathF.Abs(start - _targetStart) > 0.01f || MathF.Abs(end - _targetEnd) > 0.01f))
        {
            _pillStart.SnapTo(start);
            _pillEnd.SnapTo(end);
        }

        _pillPlaced = true;
        _lastRtl = rtl;
        _lastSelected = selected;
        _animateNextSync = false;
        _targetStart = start;
        _targetEnd = end;
    }

    /// <inheritdoc/>
    protected override void PaintChildren(PaintContext context)
    {
        base.PaintChildren(context);
        int selected = SelectedIndexUntracked();
        if ((uint)selected >= (uint)_buttons.Length)
            return;
        Node button = _buttons[selected];
        if (!button.IsVisible || !_pillPlaced)
            return;

        float x = _pillStart.Value;
        float width = MathF.Max(0f, _pillEnd.Value - x);
        if (width <= 0f)
            return;

        Theme theme = context.Theme;
        Color pillColor = theme.Get(button.IsEffectivelyEnabled ? SelectorBarStyles.SelectionIndicator : SelectorBarStyles.SelectionIndicatorDisabled);
        float pillHeight = MathF.Min(SelectorBarStyles.IndicatorHeight, button.Bounds.Size.Height);
        float y = button.Bounds.Origin.Y + button.Bounds.Size.Height - pillHeight;
        context.FillQuad(new Rect(x, y, width, pillHeight), pillColor, default, default, new CornerRadii(pillHeight / 2f));
    }
}

public static partial class FluentUI
{
    /// <summary>Creates an item for <see cref="SelectorBar(Func{int}, Action{int}, global::Fuju.Fluent.SelectorBarItem[])"/>.</summary>
    /// <param name="text">The item's label.</param>
    /// <param name="icon">An optional 16 px icon before the label.</param>
    /// <param name="isEnabled">Whether the item can be chosen; tracked. <see langword="null"/> for always enabled.</param>
    public static global::Fuju.Fluent.SelectorBarItem SelectorBarItem(string text, VectorPath? icon = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new(text, icon, isEnabled);
    }

    /// <summary>
    /// A selector bar bound to <paramref name="selectedIndex"/> and <paramref name="select"/>: a horizontal strip of
    /// items with a sliding bottom selection indicator and single-<c>Tab</c>-stop roving arrow navigation.
    /// </summary>
    /// <param name="selectedIndex">Reads the selected item index; tracked.</param>
    /// <param name="select">Selects an item index.</param>
    /// <param name="items">The items in order.</param>
    /// <remarks>Accessibility: role <see cref="SemanticRole.TabList"/>; each item is a <see cref="SemanticRole.Tab"/> with the SelectionItem pattern.</remarks>
    public static SelectorBarNode SelectorBar(Func<int> selectedIndex, Action<int> select, params global::Fuju.Fluent.SelectorBarItem[] items)
    {
        ArgumentNullException.ThrowIfNull(selectedIndex);
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(items);
        return new SelectorBarNode(selectedIndex, select, items);
    }

    /// <summary>An uncontrolled selector bar that keeps its own selection, starting at the first item.</summary>
    /// <param name="items">The items in order.</param>
    /// <remarks><inheritdoc cref="SelectorBar(Func{int}, Action{int}, global::Fuju.Fluent.SelectorBarItem[])" path="/remarks"/></remarks>
    public static SelectorBarNode SelectorBar(params global::Fuju.Fluent.SelectorBarItem[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var selected = new Signal<int>(0);
        return new SelectorBarNode(() => selected.Value, i => selected.Value = i, items);
    }
}
