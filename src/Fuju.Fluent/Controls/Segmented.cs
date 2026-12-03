using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>One segment of <see cref="FluentUI.Segmented(Func{int}, Action{int}, SegmentedItem[])"/>: its label, optional icon and enabled condition.</summary>
public sealed class SegmentedItem
{
    internal SegmentedItem(string label, VectorPath? icon, Func<bool>? isEnabled)
    {
        Label = label;
        Icon = icon;
        IsEnabled = isEnabled;
    }

    /// <summary>The segment's label.</summary>
    public string Label { get; }

    /// <summary>The 16 px icon before the label, if any.</summary>
    public VectorPath? Icon { get; }

    /// <summary>Whether the segment can be chosen; tracked. <see langword="null"/> for always enabled.</summary>
    public Func<bool>? IsEnabled { get; }
}

/// <summary>The Fluent 2 looks of <see cref="FluentUI.Segmented(Func{int}, Action{int}, SegmentedItem[])"/>.</summary>
public static class SegmentedStyles
{
    private static Style? s_track, s_unselected, s_selected;

    /// <summary>The padding inside the track around the segments, in logical pixels.</summary>
    public const float TrackPadding = 2;

    /// <summary>The horizontal gap between adjacent segments, in logical pixels.</summary>
    public const float SegmentSpacing = 2;

    /// <summary>Each segment's height, in logical pixels.</summary>
    public const float SegmentHeight = 28;

    /// <summary>Each segment's corner radius, in logical pixels.</summary>
    public const float SegmentCornerRadius = 3;

    /// <summary>A segment icon's side length, in logical pixels.</summary>
    public const float IconSize = 16;

    /// <summary>The selected segment's bottom accent pill width, in logical pixels.</summary>
    public const float IndicatorWidth = 16;

    /// <summary>The selected segment's bottom accent pill height, in logical pixels.</summary>
    public const float IndicatorHeight = 3;

    /// <summary>The padding inside each segment: 12 horizontal.</summary>
    public static Insets SegmentPadding => new(12, 0);

    /// <summary>The track background: <c>ControlFillColorSecondary</c>, ButtonFace in high contrast.</summary>
    public static readonly ColorToken TrackBackground = ColorToken.DefineAlias(FluentColors.ControlFillColorSecondary, HighContrastRole.ButtonFace);

    /// <summary>The track border: <c>ControlStrokeColorDefault</c>, ButtonText in high contrast.</summary>
    public static readonly ColorToken TrackBorder = ColorToken.DefineAlias(FluentColors.ControlStrokeColorDefault, HighContrastRole.ButtonText);

    /// <summary>Unselected segment backgrounds: transparent at rest, subtle fills on hover and pressed.</summary>
    public static readonly StateTokens SegmentBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorDisabled, HighContrastRole.Transparent));

    /// <summary>Unselected segment foregrounds.</summary>
    public static readonly StateTokens SegmentForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Unselected segment transparent border.</summary>
    public static readonly ColorToken SegmentBorder = ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent);

    /// <summary>Selected segment backgrounds: elevated <c>ControlFillColorDefault</c>, secondary on hover, tertiary pressed.</summary>
    public static readonly StateTokens SelectedBackground = new(
        ColorToken.DefineAlias(FluentColors.ControlFillColorDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlFillColorDisabled, HighContrastRole.ButtonFace));

    /// <summary>Selected segment foregrounds.</summary>
    public static readonly StateTokens SelectedForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Selected segment border while disabled.</summary>
    public static readonly ColorToken SelectedBorderDisabled = ColorToken.DefineAlias(FluentColors.ControlStrokeColorDefault, HighContrastRole.GrayText);

    /// <summary>The selected segment's bottom accent pill: <c>AccentFillColorDefault</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken SelectionIndicator = ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight);

    /// <summary>The selected segment's bottom accent pill while disabled.</summary>
    public static readonly ColorToken SelectionIndicatorDisabled = ColorToken.DefineAlias(FluentColors.AccentFillColorDisabled, HighContrastRole.GrayText);

    /// <summary>The outer track style.</summary>
    public static Style Track => s_track ??= Freeze(new Style()
        .Background(TrackBackground)
        .Border(1, TrackBorder)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Padding(new Insets(TrackPadding))
        .BackgroundInsideBorder(true));

    /// <summary>The unselected segment button style.</summary>
    public static Style UnselectedSegment => s_unselected ??= Freeze(new Style()
        .Background(SegmentBackground.Rest)
        .Foreground(SegmentForeground.Rest)
        .Border(1, SegmentBorder)
        .CornerRadius(SegmentCornerRadius)
        .BackgroundInsideBorder(true)
        .Padding(SegmentPadding)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(SegmentBackground.Hover).Foreground(SegmentForeground.Hover))
        .Pressed(static s => s.Background(SegmentBackground.Pressed).Foreground(SegmentForeground.Pressed))
        .Disabled(static s => s.Background(SegmentBackground.Disabled).Foreground(SegmentForeground.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>The selected segment button style.</summary>
    public static Style SelectedSegment => s_selected ??= Freeze(new Style()
        .Background(SelectedBackground.Rest)
        .Foreground(SelectedForeground.Rest)
        .Border(1, FluentStrokes.ControlElevationBorder)
        .CornerRadius(SegmentCornerRadius)
        .BackgroundInsideBorder(true)
        .Padding(SegmentPadding)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(SelectedBackground.Hover).Foreground(SelectedForeground.Hover))
        .Pressed(static s => s.Background(SelectedBackground.Pressed).Foreground(SelectedForeground.Pressed))
        .Disabled(static s => s.Background(SelectedBackground.Disabled).Foreground(SelectedForeground.Disabled).BorderColor(SelectedBorderDisabled))
        .FocusVisible(static s => s.FocusVisual()));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>
/// A Fluent 2 segmented control made by <see cref="FluentUI.Segmented(Func{int}, Action{int}, SegmentedItem[])"/>: a pill
/// track of mutually exclusive segments with single-tab-stop roving focus and arrow-key navigation.
/// </summary>
/// <remarks>
/// Accessibility: role radio group; each segment has role radio button with the SelectionItem pattern.
/// </remarks>
public sealed partial class SegmentedNode : Layout
{
    private readonly Func<int> _selected;
    private readonly Action<int> _select;
    private readonly SegmentedItem[] _items;
    private readonly Node[] _buttons;
    private readonly Signal<bool> _focusInside = new(false);

    internal SegmentedNode(Func<int> selectedIndex, Action<int> select, SegmentedItem[] items)
    {
        _selected = selectedIndex;
        _select = select;
        _items = new SegmentedItem[items.Length];
        _buttons = new Node[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            SegmentedItem item = items[i] ?? throw new ArgumentNullException(nameof(items), "A segmented item cannot be null.");
            _items[i] = item;
            RowLayout button = CreateButton(i, item);
            _buttons[i] = button;
            AddChild(button);
        }

        // Which segment is the tab stop depends on every segment, so it is bound once all of them exist.
        for (int i = 0; i < _buttons.Length; i++)
        {
            int index = i;
            _buttons[i].TabStop(() => !_focusInside.Value && IsEntry(index));
        }

        this.Style(SegmentedStyles.Track).Role(SemanticRole.RadioGroup);
        this.OnControlKeyDown(OnKey);
        Binding<int>.Start(this, () => Selected, static (n, _) => ((SegmentedNode)n).InvalidatePaint());
    }

    /// <summary>The selected segment index, clamped to the items (or -1 when empty); tracked.</summary>
    public int Selected
    {
        get
        {
            int i = _selected();
            return _items.Length == 0 ? -1 : Math.Clamp(i, 0, _items.Length - 1);
        }
    }

    /// <summary>The segment buttons in item order, for styling and tests.</summary>
    public ReadOnlySpan<Node> SegmentButtons => _buttons;

    private RowLayout CreateButton(int index, SegmentedItem item)
    {
        var button = new RowLayout();
        button.AlignItems(Align.Baseline).Justify(Justify.Center).Gap(6); // The icon centred on the label's letters.
        if (item.Icon is not null)
            button.Add(UI.Icon(item.Icon).Width(SegmentedStyles.IconSize).Height(SegmentedStyles.IconSize));
        button.Add(UI.Text(item.Label).MaxLines(1));
        if (item.IsEnabled is not null)
            button.Enabled(item.IsEnabled);
        button.Style(() => Selected == index ? SegmentedStyles.SelectedSegment : SegmentedStyles.UnselectedSegment)
            .Selectable(() => Selected == index, () => _select(index), enterSelects: true)
            .Role(SemanticRole.RadioButton)
            .OnFocusChanged(focused => _focusInside.Value = focused || IsFocusInside());
        return button;
    }

    private bool IsEntry(int index)
    {
        int selected = Selected;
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
        (_items[index].IsEnabled?.Invoke() ?? true) && _buttons[index].IsEffectivelyEnabled;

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
            return constraints.Constrain(new Size(0, SegmentedStyles.SegmentHeight));

        float gap = SegmentedStyles.SegmentSpacing;
        float totalGap = gap * (count - 1);
        float segmentHeight = MathF.Min(MathF.Max(SegmentedStyles.SegmentHeight, constraints.MinHeight), constraints.MaxHeight);
        bool tightWidth = constraints.HasBoundedWidth && constraints.MinWidth == constraints.MaxWidth;
        float x = 0;
        if (tightWidth)
        {
            // Equal shares on the device pixel grid that still fill the width: each ends where the running total, rounded, ends.
            PixelGrid grid = children.Grid;
            float space = MathF.Max(0, grid.Round(constraints.MaxWidth - totalGap));
            float edge = 0;
            for (int i = 0; i < count; i++)
            {
                LayoutChild child = children[i];
                float next = grid.Round(space * (i + 1) / count);
                Size size = child.Measure(Constraints.Tight(new Size(next - edge, segmentHeight)));
                edge = next;
                child.Place(x, 0);
                x += size.Width + (i + 1 < count ? gap : 0);
            }

            return constraints.Constrain(new Size(x, segmentHeight));
        }

        float minEach = constraints.MinWidth > 0 ? MathF.Max(0, (constraints.MinWidth - totalGap) / count) : 0;
        float remaining = constraints.HasBoundedWidth ? MathF.Max(0, constraints.MaxWidth - totalGap) : float.PositiveInfinity;
        float height = segmentHeight;
        for (int i = 0; i < count; i++)
        {
            LayoutChild child = children[i];
            float maxChild = float.IsFinite(remaining) ? MathF.Max(minEach, remaining - (minEach * (count - 1 - i))) : float.PositiveInfinity;
            Size size = child.Measure(new Constraints(minEach, maxChild, segmentHeight, segmentHeight));
            child.Place(x, 0);
            x += size.Width + (i + 1 < count ? gap : 0);
            if (float.IsFinite(remaining))
                remaining = MathF.Max(0, remaining - size.Width);
            height = MathF.Max(height, size.Height);
        }

        return constraints.Constrain(new Size(x, height));
    }

    /// <inheritdoc/>
    protected override void PaintChildren(PaintContext context)
    {
        base.PaintChildren(context);
        int selected = Reactive.Untracked(() => Selected);
        if ((uint)selected >= (uint)_buttons.Length)
            return;
        Node button = _buttons[selected];
        if (!button.IsVisible)
            return;
        Theme theme = context.Theme;
        Color pillColor = theme.Get(button.IsEffectivelyEnabled ? SegmentedStyles.SelectionIndicator : SegmentedStyles.SelectionIndicatorDisabled);
        float pillWidth = MathF.Min(SegmentedStyles.IndicatorWidth, MathF.Max(0, button.Bounds.Size.Width - 4));
        float pillHeight = MathF.Min(SegmentedStyles.IndicatorHeight, button.Bounds.Size.Height);
        float x = button.Bounds.Origin.X + ((button.Bounds.Size.Width - pillWidth) / 2);
        float y = button.Bounds.Origin.Y + button.Bounds.Size.Height - pillHeight;
        context.FillQuad(new Rect(x, y, pillWidth, pillHeight), pillColor, default, default, new CornerRadii(pillHeight / 2));
    }
}

public static partial class FluentUI
{
    /// <summary>Creates an item for <see cref="Segmented(Func{int}, Action{int}, SegmentedItem[])"/>.</summary>
    /// <param name="label">The segment's label.</param>
    /// <param name="icon">An optional 16 px icon before the label.</param>
    /// <param name="isEnabled">Whether the segment can be chosen; tracked. <see langword="null"/> for always enabled.</param>
    public static global::Fuju.Fluent.SegmentedItem SegmentedItem(string label, VectorPath? icon = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        return new(label, icon, isEnabled);
    }

    /// <summary>
    /// A segmented control bound to <paramref name="selectedIndex"/> and <paramref name="select"/>: a single
    /// <c>Tab</c> stop with Left/Right and Home/End navigation (mirrored in right-to-left layout, <c>Control</c>+arrow
    /// moving focus without changing selection, disabled items skipped).
    /// </summary>
    /// <param name="selectedIndex">Reads the selected segment index; tracked.</param>
    /// <param name="select">Selects a segment index.</param>
    /// <param name="items">The segments in order.</param>
    /// <remarks>Accessibility: role radio group; each segment is a radio button with the SelectionItem pattern.</remarks>
    public static SegmentedNode Segmented(Func<int> selectedIndex, Action<int> select, params global::Fuju.Fluent.SegmentedItem[] items)
    {
        ArgumentNullException.ThrowIfNull(selectedIndex);
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(items);
        return new SegmentedNode(selectedIndex, select, items);
    }

    /// <summary>An uncontrolled segmented control that keeps its own selection, starting at the first item.</summary>
    /// <param name="items">The segments in order.</param>
    /// <remarks><inheritdoc cref="Segmented(Func{int}, Action{int}, SegmentedItem[])" path="/remarks"/></remarks>
    public static SegmentedNode Segmented(params global::Fuju.Fluent.SegmentedItem[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var selected = new Signal<int>(0);
        return new SegmentedNode(() => selected.Value, i => selected.Value = i, items);
    }
}
