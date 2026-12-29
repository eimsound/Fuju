using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju.Fluent;

/// <summary>Where a slider draws its tick marks.</summary>
public enum TickPlacement : byte
{
    /// <summary>Over the track, in the track's own thickness (WinUI's default).</summary>
    Inline,

    /// <summary>Above a horizontal slider, at the start side of a vertical one.</summary>
    Before,

    /// <summary>Below a horizontal slider, at the end side of a vertical one.</summary>
    After,

    /// <summary>On both sides.</summary>
    Outside,
}

public static partial class FluentUI
{
    /// <summary>
    /// A slider: WinUI's <c>Slider</c>, bound to a value: <c>Slider(() =&gt; Volume, v =&gt; Volume = v)</c>.
    /// </summary>
    /// <param name="value">Reads the value; tracked.</param>
    /// <param name="setValue">Writes the new value, snapped to <paramref name="step"/>; <see cref="Modifiers.OnStep{T}"/> takes the arrow keys' steps from it.</param>
    /// <param name="minimum">The smallest value.</param>
    /// <param name="maximum">The largest value.</param>
    /// <param name="step">What dragging and pressing snap to (WinUI's <c>StepFrequency</c>), counted from zero.</param>
    /// <param name="orientation">Horizontal (the value grows towards the end edge) or vertical (upwards; give it a height).</param>
    /// <param name="tickFrequency">The distance between tick marks, in value units; zero for none.</param>
    /// <param name="ticks">Where the tick marks go.</param>
    /// <param name="smallChange">
    /// An arrow key's step, landing on multiples of it; <see langword="null"/>, the default, for <paramref name="step"/>
    /// (or 1 when <paramref name="step"/> is zero, for a continuous slider), so that the keyboard stays on the steps the
    /// pointer snaps to. Give a multiple of <paramref name="step"/> for arrows that move further.
    /// </param>
    /// <param name="largeChange">The large step reported to accessibility.</param>
    /// <param name="reversed">Whether the value grows towards the start edge, or downwards.</param>
    /// <remarks>
    /// <para>
    /// A 4 px track (2 px in high contrast) with the value's part in the accent colour, and a 22 px thumb whose inner dot
    /// is 10.3 px at rest, 14 under the pointer and 8.5 while dragged (167 and 250 ms, <c>cubic-bezier(0, 0, 0, 1)</c>);
    /// 32 px across, as WinUI's. Mirrored in right-to-left layout.
    /// </para>
    /// <para>
    /// Pressing the track moves the thumb to the pointer and follows it; dragging the thumb moves it with the pointer.
    /// Either way the thumb follows the pointer continuously and lands on the step at the release
    /// (<see cref="SliderNode.OnDrag"/> reports it). Keyboard:
    /// <see cref="Modifiers.Adjustable{T}(T, Func{double}, Action{double}, double, double, double, double, Fuju.Orientation, bool)"/>.
    /// </para>
    /// <para>Accessibility: role slider; RangeValue pattern; orientation.</para>
    /// </remarks>
    public static SliderNode Slider(Func<double> value, Action<double> setValue, double minimum = 0, double maximum = 100, double step = 1,
        Orientation orientation = Orientation.Horizontal, double tickFrequency = 0, TickPlacement ticks = TickPlacement.Inline,
        double? smallChange = null, double largeChange = 10, bool reversed = false)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(setValue);
        double small = smallChange ?? (step > 0 ? step : 1);
        var slider = new SliderNode(value, setValue, minimum, maximum, step, orientation, tickFrequency, ticks, small, largeChange, reversed);
        slider.FollowsStep(smallChange is null);
        return slider;
    }
}

/// <summary>
/// The slider node made by <see cref="FluentUI.Slider"/>: lays out its track, value fill, tick marks and thumb from the value,
/// and handles the pointer. The parts are ordinary nodes styled with <see cref="SliderStyles"/>.
/// </summary>
public sealed class SliderNode : Layout
{
    private const float Across = 32;
    private const float ThumbLayout = 18;
    private const float ThumbVisual = 22;
    private const float Dot = 12;

    private readonly Func<double> _value;
    private readonly Signal<Func<double>> _step;
    private readonly Signal<Func<double>> _tickFrequency;
    private readonly TickPlacement _ticks;
    private bool _vertical;
    private bool _stepSetsSmallChange;
    private readonly Signal<Func<double, string>?> _valueText = new(null);
    private readonly Signal<double> _dragged = new(double.NaN);
    private readonly Signal<bool> _tipOpen = new(false);
    private readonly StackLayout _track;
    private readonly StackLayout _fill;
    private SliderTicks? _tickBar;
    private readonly StackLayout _thumb;
    private double _intermediate = double.NaN; // The unsnapped value while the pointer moves the thumb.
    private bool _dragThumb;
    private double _dragStart;
    private float _travel;
    private Action<DragEventArgs>? _dragHandler;

    internal SliderNode(Func<double> value, Action<double> setValue, double minimum, double maximum, double step, Orientation orientation,
        double tickFrequency, TickPlacement ticks, double smallChange, double largeChange, bool reversed)
    {
        _value = value;
        _step = new(() => step);
        _tickFrequency = new(() => tickFrequency);
        _ticks = ticks;
        _vertical = orientation == Orientation.Vertical;
        this.Adjustable(value, setValue, minimum, maximum, smallChange, largeChange, orientation, reversed);
        Range = (RangeBehaviour)SemanticBehaviour!;

        _track = new StackLayout().Style(SliderStyles.Track);
        _track.InteractionStateFrom(this);
        _fill = new StackLayout().Style(SliderStyles.ValueFill);
        _fill.InteractionStateFrom(this);
        StackLayout dot = new StackLayout().Width(Dot).Height(Dot).Style(SliderStyles.Dot);
        dot.InteractionStateFrom(this);
        StackLayout scaler = new StackLayout { }.Width(Dot).Height(Dot).Style(SliderStyles.DotScale);
        scaler.Add(dot);
        _thumb = new StackLayout().AlignItems(Align.Center).Style(SliderStyles.Thumb);
        _thumb.Add(scaler);
        scaler.InteractionStateFrom(_thumb);
        AddChild(_track);
        AddChild(_fill);
        AddChild(_thumb);
        if (tickFrequency > 0)
            CreateTicks();
        this.Style(SliderStyles.Root).Draggable(FollowDrag, axis: orientation);
        this.Semantics(s =>
        {
            if (_valueText.Value is { } text)
                s.Value(text(_value()));
        });
        Binding<double>.Start(this, value, static (n, _) => ((SliderNode)n).OnValueChanged());

        PopupPresenter look = AppTheme.Design.Popups;
        PopupNode tip = UI.ShowPopup(() => _tipOpen.Value, BuildTip, new PopupOptions
        {
            Direction = _vertical ? PopupDirection.Start : PopupDirection.Above,
            Align = PopupAlign.Center,
            Gap = look.TargetGap,
            Margin = look.ToolTipShadowMargin,
            Anchor = _thumb,
            LightDismiss = false,
            TakesKeyboard = false,
            Backdrop = look.ToolTipBackdrop,
        });
        AttachFragment(tip);
    }

    // The tick bar lies over the track and fill and under the thumb.
    private void CreateTicks()
    {
        if (_tickBar is not null)
            return;
        _tickBar = new SliderTicks(this);
        _tickBar.InteractionStateFrom(this);
        InsertChild(2, _tickBar);
    }

    private Node BuildTip()
    {
        TextNode text = UI.Text(() => FormatValue(_dragged.Value)).FontFeatures(FontFeatures.TabularFigures).MaxLines(1);
        return AppTheme.Design.Popups.ToolTip(text).Role(SemanticRole.Tooltip);
    }

    private string FormatValue(double value)
    {
        if (_valueText.Value is { } format)
            return format(value);

        // As many decimals as the steps have, so that a tooltip over steps of 0.1 reads 0.3 and not 0.30000000000000004.
        double step = _step.Value();
        int decimals = 0;
        for (double scaled = step > 0 ? step : 0.01; decimals < 6 && Math.Abs(scaled - Math.Round(scaled)) > 1e-9; scaled *= 10)
            decimals++;
        UiLocale locale = IsMounted ? UiLocale.At(this) : UiLocale.Current;
        return locale.Dates.LocalizeDigits(Math.Round(value, decimals).ToString(locale.Numbers));
    }

    /// <summary>
    /// Whether the value is shown over the thumb while the pointer moves it, as WinUI's <c>IsThumbToolTipEnabled</c>;
    /// <see langword="true"/> by default.
    /// </summary>
    public bool IsThumbToolTipEnabled { get; set; } = true;

    /// <summary>Which way the slider runs; may be set while it is shown.</summary>
    public Orientation Orientation
    {
        get => _vertical ? Orientation.Vertical : Orientation.Horizontal;
        set
        {
            if (value == Orientation)
                return;
            _vertical = value == Orientation.Vertical;
            Range.Orientation = value;
            this.Draggable(FollowDrag, axis: value);
            InvalidateLayout();
        }
    }

    /// <summary>
    /// Writes the value as text: what the thumb's tooltip shows and what assistive technologies read, as WinUI's
    /// <c>ThumbToolTipValueConverter</c> does. Without it the tooltip writes the number with the region's separators.
    /// </summary>
    /// <param name="text">Writes a value; what it reads is tracked.</param>
    public SliderNode ValueText(Func<double, string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _valueText.Value = text;
        return this;
    }

    /// <summary>Bounds the slider by two functions, read again when what they read changes (<see cref="RangeBehaviour.SetLimits"/>).</summary>
    /// <param name="minimum">Reads the smallest value; tracked.</param>
    /// <param name="maximum">Reads the largest value; tracked.</param>
    public SliderNode Limits(Func<double> minimum, Func<double> maximum)
    {
        Range.SetLimits(minimum, maximum);
        Binding<double>.Start(this, minimum, static (n, _) => ((SliderNode)n).OnValueChanged());
        Binding<double>.Start(this, maximum, static (n, _) => ((SliderNode)n).OnValueChanged());
        return this;
    }

    /// <summary>
    /// Takes what dragging and pressing snap to from a function. The arrow keys step by it too, unless the slider was made
    /// with a small change of its own.
    /// </summary>
    /// <param name="step">Reads the step, zero for a continuous slider; tracked.</param>
    public SliderNode Steps(Func<double> step)
    {
        ArgumentNullException.ThrowIfNull(step);
        _step.Value = step;
        if (_stepSetsSmallChange)
        {
            double large = Range.LargeChange;
            Range.SetChanges(() => step() is > 0 and double s ? s : 1, () => large);
        }

        return this;
    }

    /// <summary>Takes the distance between tick marks from a function.</summary>
    /// <param name="frequency">Reads the distance in value units, zero for no ticks; tracked.</param>
    public SliderNode Ticks(Func<double> frequency)
    {
        ArgumentNullException.ThrowIfNull(frequency);
        _tickFrequency.Value = frequency;
        CreateTicks();
        Binding<double>.Start(this, frequency, static (n, _) => ((SliderNode)n)._tickBar!.InvalidatePaint());
        return this;
    }

    internal void FollowsStep(bool follows) => _stepSetsSmallChange = follows;

    /// <summary>The value, range and keyboard behaviour.</summary>
    public RangeBehaviour Range { get; }

    /// <summary>
    /// Calls a handler through each drag of the value by the pointer, a press on the track included, so that an
    /// application can take the values of one drag as one change (one step to undo, one edit). The values themselves go to
    /// the setter: <see cref="DragPhase.Started"/> comes before the first of them, and every other phase after the value
    /// it set. Each drag that started ends once, with <see cref="DragPhase.Ended"/> or <see cref="DragPhase.Cancelled"/>.
    /// </summary>
    /// <remarks>
    /// A press that changes nothing starts and ends a drag too, with no value between. A cancelled drag keeps the last
    /// value it set; an application that wants the one before puts it back here. The keys and assistive technology drag
    /// nothing. <c>.Draggable(...)</c> would replace the slider's own drag. Several handlers run in the order they were
    /// added.
    /// </remarks>
    /// <param name="handler">Receives every step of the drag; the argument is reused between calls.</param>
    public SliderNode OnDrag(Action<DragEventArgs> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _dragHandler += handler;
        return this;
    }

    /// <summary>The thumb, for tests and styling.</summary>
    public Node Thumb => _thumb;

    /// <summary>The value fill, for tests and styling.</summary>
    public Node ValueFill => _fill;

    /// <summary>The track, for tests and styling.</summary>
    public Node Track => _track;

    private void OnValueChanged()
    {
        if (IsMounted)
            InvalidateOwnLayout(); // The value moves parts; the slider's size does not depend on it.
    }

    /// <summary>The fraction of the range the thumb shows, from 0 (the start, or the bottom) to 1.</summary>
    private float Fraction
    {
        get
        {
            double value = double.IsNaN(_intermediate) ? Reactive.Untracked(_value) : _intermediate;
            double range = Range.Maximum - Range.Minimum;
            float f = range > 0 ? (float)Math.Clamp((value - Range.Minimum) / range, 0, 1) : 0;
            return Range.IsDirectionReversed ? 1 - f : f;
        }
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        Size own = _vertical
            ? constraints.Constrain(new Size(Across, constraints.HasBoundedHeight ? constraints.MaxHeight : 100))
            : constraints.Constrain(new Size(constraints.HasBoundedWidth ? constraints.MaxWidth : 100, Across));
        float length = _vertical ? own.Height : own.Width;
        float cross = _vertical ? own.Width : own.Height;
        float thickness = WindowHost?.Theme.Variant == ThemeVariant.HighContrast ? 2 : 4;
        _travel = MathF.Max(0, length - ThumbLayout);
        float along = MathF.Round(Fraction * _travel);
        float trackAt = (cross - thickness) / 2;

        // Laid out left to right (horizontally) or from the top; the layout mirrors it in right-to-left layout.
        bool reversed = Range.IsDirectionReversed;
        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            Node node = child.Node;
            if (node == _track)
            {
                Place(child, 0, trackAt, length, thickness);
            }
            else if (node == _fill)
            {
                if (_vertical)
                {
                    // The value grows upwards from the bottom, or downwards from the top when reversed.
                    float thumbTop = _travel - along;
                    if (reversed)
                        Place(child, 0, trackAt, thumbTop, thickness);
                    else
                        Place(child, thumbTop + ThumbLayout, trackAt, length - thumbTop - ThumbLayout, thickness);
                }
                else if (reversed)
                {
                    Place(child, along + ThumbLayout, trackAt, length - along - ThumbLayout, thickness);
                }
                else
                {
                    Place(child, 0, trackAt, along, thickness);
                }
            }
            else if (node == _thumb)
            {
                float start = (_vertical ? _travel - along : along) - ((ThumbVisual - ThumbLayout) / 2);
                Place(child, start, (cross - ThumbVisual) / 2, ThumbVisual, ThumbVisual);
            }
            else
            {
                Place(child, 0, 0, length, cross); // The tick bar draws over the whole slider.
            }
        }

        return own;

        void Place(LayoutChild child, float alongStart, float crossStart, float alongLength, float crossLength)
        {
            alongLength = MathF.Max(0, alongLength);
            if (_vertical)
            {
                child.Measure(Constraints.Tight(new Size(crossLength, alongLength)));
                child.Place(crossStart, alongStart);
            }
            else
            {
                child.Measure(Constraints.Tight(new Size(alongLength, crossLength)));
                child.Place(alongStart, crossStart);
            }
        }
    }

    // ---- Pointer ----

    private void FollowDrag(DragEventArgs e)
    {
        DragPhase phase = e.Phase;
        if (phase == DragPhase.Started)
        {
            _dragHandler?.Invoke(e);
            if (e.Phase != phase)
                return; // The handler took the slider away, which cancelled the drag.
            _dragged.Value = Reactive.Untracked(_value);
            _tipOpen.Value = IsThumbToolTipEnabled;
        }

        switch (phase)
        {
            case DragPhase.Started:
            {
                Point local = e.StartPosition;
                Rect thumb = _thumb.Bounds;
                _dragThumb = local.X >= thumb.X && local.Y >= thumb.Y && local.X < thumb.Right && local.Y < thumb.Bottom;
                _dragStart = Fraction;
                if (!_dragThumb)
                    MoveTo(PointFraction(local));
                break;
            }

            case DragPhase.Moved:
                if (_dragThumb)
                {
                    float moved = _vertical ? -e.Total.Y : (IsRightToLeft ? -e.Total.X : e.Total.X);
                    MoveTo(_dragStart + (_travel > 0 ? moved / _travel : 0), clampUnsnapped: true);
                }
                else
                {
                    MoveTo(PointFraction(e.Position));
                }

                break;

            default:
                _tipOpen.Value = false;
                _intermediate = double.NaN; // The thumb lands on the stepped value.
                InvalidateOwnLayout();
                break;
        }

        // A setter that took the slider away cancelled the drag, and the handler has heard that already.
        if (phase != DragPhase.Started && e.Phase == phase)
            _dragHandler?.Invoke(e);
    }

    /// <summary>The fraction under a point relative to the slider: the thumb's centre goes there.</summary>
    private double PointFraction(Point local)
    {
        float length = _vertical ? Bounds.Size.Height : Bounds.Size.Width;
        float delta = _vertical ? length - local.Y : (IsRightToLeft ? length - local.X : local.X);
        float clickable = MathF.Max(length - ThumbLayout, 1);
        return Math.Clamp((delta - (ThumbLayout / 2)) / clickable, 0, 1);
    }

    private void MoveTo(double fraction, bool clampUnsnapped = false)
    {
        fraction = Math.Clamp(fraction, 0, 1);
        if (Range.IsDirectionReversed)
            fraction = 1 - fraction;
        double value = Range.Minimum + (fraction * (Range.Maximum - Range.Minimum));
        _intermediate = value;
        double snapped = Range.ClosestStep(_step.Peek()(), value);
        _dragged.Value = snapped;
        Range.Write(snapped);
        InvalidateOwnLayout();
    }

    // ---- Ticks ----

    /// <summary>The tick marks: 1 device pixel wide, every <c>TickFrequency</c>, at least 20 px apart, aligned with the thumb's centre.</summary>
    internal void PaintTicks(PaintContext context, Theme theme, bool disabled)
    {
        double range = Range.Maximum - Range.Minimum;
        double frequency = _tickFrequency.Value();
        if (frequency <= 0 || range <= 0)
            return;
        float length = _vertical ? Bounds.Size.Height : Bounds.Size.Width;
        float cross = _vertical ? Bounds.Size.Width : Bounds.Size.Height;
        float px = 1 / context.Scale;
        double intervals = Math.Max(1, range / frequency);
        int count = (int)Math.Floor(intervals);
        double interval = Math.Max(1, _travel / intervals);
        if (interval < 20)
        {
            int k = (int)Math.Ceiling(20 / interval);
            interval *= k;
            count /= k;
        }

        count++;
        float offset = MathF.Max(0, (ThumbLayout - px) / 2);
        bool fromFar = _vertical != Range.IsDirectionReversed;
        float thickness = theme.Variant == ThemeVariant.HighContrast ? 2 : 4;
        Color inline = theme.Get(SliderTokens.InlineTick);
        Color outside = theme.Get(disabled ? SliderTokens.TickDisabled : SliderTokens.Tick);
        bool rtl = IsRightToLeft && !_vertical;
        for (int j = 0; j < count; j++)
        {
            float at = fromFar ? length - (offset + px) - (float)(j * interval) : offset + (float)(j * interval);
            if (rtl)
                at = length - at - px;
            if (_ticks == TickPlacement.Inline)
                Tick(at, (cross - thickness) / 2, thickness, inline);
            if (_ticks is TickPlacement.Before or TickPlacement.Outside)
                Tick(at, 6, 4, outside);
            if (_ticks is TickPlacement.After or TickPlacement.Outside)
                Tick(at, 22, 4, outside);
        }

        void Tick(float along, float crossStart, float crossLength, Color color)
        {
            Rect r = _vertical ? new Rect(crossStart, along, crossLength, px) : new Rect(along, crossStart, px, crossLength);
            context.FillRect(r, color);
        }
    }
}

/// <summary>The slider's tick marks, a layer over its track and fill.</summary>
internal sealed class SliderTicks(SliderNode slider) : Node
{
    /// <inheritdoc/>
    protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => constraints.Min;

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        slider.PaintTicks(context, context.Theme, context.IsDisabled);
    }
}
