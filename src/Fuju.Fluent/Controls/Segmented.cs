using Fuju.Animation;
using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>One segment of <see cref="FluentUI.Segmented(Func{int}, Action{int}, SegmentedItem[])"/>: its label, optional icon and enabled condition.</summary>
public sealed class SegmentedItem : IItemEntry
{
    internal SegmentedItem(ContentSlot label, IconSlot? icon, Func<bool>? isEnabled)
    {
        LabelContent = label;
        IconContent = icon;
        IsEnabled = isEnabled;
    }

    /// <summary>The segment's label, or the name given with other content; empty for content without a name.</summary>
    public string Label => LabelContent.Name ?? "";

    /// <summary>What the segment shows as its label.</summary>
    public ContentSlot LabelContent { get; }

    /// <summary>The icon's path; <see langword="null"/> for none and for an icon that is not a path.</summary>
    public VectorPath? Icon => IconContent?.Path;

    /// <summary>The 16 px icon before the label, if any.</summary>
    public IconSlot? IconContent { get; }

    /// <summary>Whether the segment can be chosen; tracked. <see langword="null"/> for always enabled.</summary>
    public Func<bool>? IsEnabled { get; }

    /// <inheritdoc/>
    public Action<Node>? ConfigureContainer { get; set; }

    internal ChoiceParts Parts => new(this, LabelContent, IconContent, IsEnabled);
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
    private readonly ChoiceSource _source;
    private readonly FocusGroup _focus = new() { Orientation = Orientation.Horizontal, SelectsOnMove = true, IgnoresShift = true };
    private readonly SegmentRow _row = new();

    internal SegmentedNode(ChoiceSource source)
    {
        _source = source;
        foreach (Node node in source.Nodes(CreateButton))
            _row.Add(node);
        AddChild(UI.SelectionIndicator(_row, Orientation.Horizontal, Indicator.Instance));
        this.Style(SegmentedStyles.Track).Role(SemanticRole.RadioGroup);
    }

    /// <summary>
    /// The selected segment's index, or -1 when none is: when the bound index is negative, the bound key is no segment's,
    /// or there are no segments. An index past the last segment is the last one. Tracked.
    /// </summary>
    public int Selected => _source.SelectedIndex;

    /// <summary>The segment buttons in item order, for styling and tests.</summary>
    public ReadOnlySpan<Node> SegmentButtons => _source.Buttons(_row);

    private Node CreateButton(Func<ChoiceParts> parts, bool changes, Func<bool> isSelected, Action select)
    {
        RowLayout button = ChoiceParts.Button(parts, changes, SegmentedStyles.IconSize, gap: 6);
        button.Style(() => isSelected() ? SegmentedStyles.SelectedSegment : SegmentedStyles.UnselectedSegment)
            .Selectable(isSelected, select, enterSelects: true)
            .Role(SemanticRole.RadioButton);
        _focus.Add(button);
        Reactive.Untracked(parts).Entry.ApplyItemContainer(button);
        return button;
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        LayoutChild content = children[0];
        Size size = content.Measure(constraints);
        content.Place(0, 0);
        return size;
    }

    /// <summary>The segments beside each other, sharing a width that is given equally.</summary>
    private sealed class SegmentRow : Layout
    {
        public void Add(Node node) => AddChild(node);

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
    }

    /// <summary>
    /// The pill under the selected segment. It does not slide from the one before:
    /// CommunityToolkit's <c>Segmented</c> grows it in place.
    /// </summary>
    private sealed class Indicator : SelectionIndicatorPresenter
    {
        public static readonly Indicator Instance = new();

        public override float Thickness => SegmentedStyles.IndicatorHeight;

        public override float Length(float itemLength) => MathF.Min(SegmentedStyles.IndicatorWidth, MathF.Max(0, itemLength - 4));

        public override ColorToken Color(bool isEnabled) =>
            isEnabled ? SegmentedStyles.SelectionIndicator : SegmentedStyles.SelectionIndicatorDisabled;

        public override bool Slides => false;

        // Source: CommunityToolkit SegmentedItem.xaml, the Selected state: 167 ms, KeySpline 0,0,0,1.
        public override Motion LeadingMotion(Theme theme) => theme.Get(FluentMotion.ControlFast);
    }
}

public static partial class FluentUI
{
    /// <summary>Creates an item for <see cref="Segmented(Func{int}, Action{int}, SegmentedItem[])"/>.</summary>
    /// <param name="label">The segment's label. An icon alone is <c>Slot(() =&gt; Icon(path), name)</c>, which names it for assistive technologies.</param>
    /// <param name="icon">An optional 16 px icon before the label.</param>
    /// <param name="isEnabled">Whether the segment can be chosen; tracked. <see langword="null"/> for always enabled.</param>
    public static global::Fuju.Fluent.SegmentedItem SegmentedItem(ContentSlot label, IconSlot? icon = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        return new(label, icon, isEnabled);
    }

    /// <summary>
    /// A segmented control bound to <paramref name="selectedIndex"/> and <paramref name="select"/>: a single
    /// <c>Tab</c> stop with Left/Right and Home/End navigation (mirrored in right-to-left layout, <c>Control</c>+arrow
    /// moving focus without changing selection, disabled items skipped).
    /// </summary>
    /// <param name="selectedIndex">Reads the selected segment index, negative for none; tracked.</param>
    /// <param name="select">Selects a segment index.</param>
    /// <param name="items">The segments in order.</param>
    /// <remarks>Accessibility: role radio group; each segment is a radio button with the SelectionItem pattern.</remarks>
    public static SegmentedNode Segmented(Func<int> selectedIndex, Action<int> select, params global::Fuju.Fluent.SegmentedItem[] items)
    {
        ArgumentNullException.ThrowIfNull(selectedIndex);
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(items);
        return new SegmentedNode(ChoiceSource.Fixed(selectedIndex, select, Array.ConvertAll(items, static i =>
            (i ?? throw new ArgumentNullException(nameof(items), "A segmented item cannot be null.")).Parts)));
    }

    /// <summary>An uncontrolled segmented control that keeps its own selection, starting at the first item.</summary>
    /// <param name="items">The segments in order.</param>
    /// <remarks><inheritdoc cref="Segmented(Func{int}, Action{int}, SegmentedItem[])" path="/remarks"/></remarks>
    public static SegmentedNode Segmented(params global::Fuju.Fluent.SegmentedItem[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var selected = new Signal<int>(0);
        return Segmented(() => selected.Value, i => selected.Value = i, items);
    }

    /// <summary>
    /// A segmented control over the application's own list, selecting by key: segments come, go and change places as the
    /// list does, and one that stays keeps its focus.
    /// </summary>
    /// <param name="items">The segments' values, as <c>For</c> takes them; tracked.</param>
    /// <param name="key">Identifies a value across changes; keys must be unique.</param>
    /// <param name="item">
    /// Describes a segment (<see cref="SegmentedItem(ContentSlot, IconSlot?, Func{bool}?)"/>). Tracked: called again when what it
    /// read changes or another value arrives with the same key, which updates what the segment shows; its
    /// <c>.ItemContainer(...)</c> is applied once, when the segment enters the list.
    /// </param>
    /// <param name="selected">The selected segment's key; tracked. A key no segment has selects none.</param>
    /// <param name="select">Selects a segment by key.</param>
    /// <remarks><inheritdoc cref="Segmented(Func{int}, Action{int}, SegmentedItem[])" path="/remarks"/></remarks>
    public static SegmentedNode Segmented<T, TKey>(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, global::Fuju.Fluent.SegmentedItem> item,
        Func<TKey?> selected, Action<TKey> select)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(select);
        return new SegmentedNode(ChoiceSource.Keyed(items, key, v => item(v).Parts, selected, select));
    }
}
