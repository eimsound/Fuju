using System.Numerics;
using Fuju.Animation;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>What a progress bar reports besides its value.</summary>
public enum ProgressStatus : byte
{
    /// <summary>Running: the accent colour.</summary>
    Normal,

    /// <summary>Paused (WinUI's <c>ShowPaused</c>): the caution colour.</summary>
    Paused,

    /// <summary>Failed (WinUI's <c>ShowError</c>): the critical colour.</summary>
    Error,
}

public static partial class FluentUI
{
    /// <summary>A determinate progress bar: WinUI's <c>ProgressBar</c> showing a value between a minimum and a maximum.</summary>
    /// <param name="value">The value; tracked. Changes slide the bar's end.</param>
    /// <param name="minimum">The value of an empty bar.</param>
    /// <param name="maximum">The value of a full bar.</param>
    /// <param name="showPaused">Whether to show the paused state (WinUI's <c>ShowPaused</c>), which recolours the bar over 167 ms; tracked.</param>
    /// <param name="showError">Whether to show the error state (<c>ShowError</c>), which wins over paused; tracked.</param>
    /// <remarks>
    /// <para>
    /// A 3 px bar (radius 1.5) over a 1 px track (radius 0.5) that fills the width it is given. A change of value slides
    /// the bar's end as WinUI's <c>RepositionThemeAnimation</c> does: 367 ms, <c>cubic-bezier(0.1, 0.9, 0.2, 1)</c>
    /// (Windows' <c>TAS_REPOSITION</c>); with reduced motion it jumps.
    /// </para>
    /// <para>Accessibility: role progress bar; RangeValue pattern (read-only); the name is prefixed with the status.</para>
    /// </remarks>
    public static ProgressBarNode ProgressBar(Func<double> value, double minimum = 0, double maximum = 100, Func<bool>? showPaused = null, Func<bool>? showError = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new ProgressBarNode(value, minimum, maximum, showPaused, showError);
    }

    /// <summary>
    /// An indeterminate progress bar: WinUI's two bars, 40 % and 60 % of the width, sweeping across in a 2 s loop
    /// (<c>cubic-bezier(0.4, 0, 0.6, 1)</c>). Paused or in error it shows a full bar in the caution or critical colour
    /// that slides in from the start.
    /// </summary>
    /// <param name="showPaused">Whether to show the paused state; tracked.</param>
    /// <param name="showError">Whether to show the error state, which wins over paused; tracked.</param>
    /// <remarks>
    /// Accessibility: role progress bar, without a value; the name is prefixed with "indeterminate" or the status. The
    /// states are Boolean functions, as WinUI's properties are: a delegate returning an enum would keep the runtime's
    /// enum formatting in the binary (about 100 KB).
    /// </remarks>
    public static ProgressBarNode ProgressBar(Func<bool>? showPaused = null, Func<bool>? showError = null) => new(null, 0, 100, showPaused, showError);
}

/// <summary>A progress bar; see <see cref="FluentUI.ProgressBar(Func{double}, double, double, Func{bool}, Func{bool})"/>. Draws itself from theme tokens.</summary>
public sealed partial class ProgressBarNode : Node, IAnimator
{
    /// <summary>How far beyond the track an indeterminate bar's lane reaches: more than the corner radius and a pixel of edge.</summary>
    private const float LaneReach = 3;
    private static readonly long Cycle = TimeSpan.FromSeconds(2).Ticks; // Source: ProgressBar.xaml 103-109, the indeterminate storyboard ends at 0:0:2.
    private static readonly Easing Sweep = Easing.CubicBezier(0.4f, 0, 0.6f, 1); // Source: ProgressBar.xaml 103, 109, KeySpline 0.4,0,0.6,1.
    private static readonly Motion Slide = Motion.Milliseconds(367, Easing.CubicBezier(0.1f, 0.9f, 0.2f, 1)); // Source: ProgressBar.xaml 20-22, RepositionThemeAnimation: Windows' TAS_REPOSITION, 367 ms 0.1,0.9,0.2,1.
    private static readonly Motion Recolour = Motion.Milliseconds(167); // Source: ProgressBar.xaml, the paused and error colour storyboards (ControlFastAnimationDuration).
    private static readonly Motion SlideIn = Motion.Milliseconds(750, Easing.FastOutSlowIn); // Source: ProgressBar.xaml 124-129, 0:0:0.75 with KeySpline 0,0,0,1.

    private readonly Func<double>? _value;
    private double _minimum;
    private double _maximum;
    private double _shownValue;
    private bool _indeterminate;
    private float _thickness = 3; // Source: ProgressBar_themeresources.xaml, ProgressBarMinHeight.
    private ColorToken? _indicator, _track;
    private ProgressStatus _status;
    private Track _fraction; // x: the determinate bar's length as a fraction of the width.
    private Track _colour; // x: 0 normal, 1 the status colour.
    private Track _slideIn; // x: the paused or failed indeterminate bar's start, as a fraction of the width.
    private long _start = -1; // The indeterminate loop's start, in frame ticks; -1 until the first frame.
    private long _now;
    private AnimationClock? _clock;

    internal ProgressBarNode(Func<double>? value, double minimum, double maximum, Func<bool>? showPaused, Func<bool>? showError)
    {
        if (!(maximum >= minimum))
            throw new ArgumentException("The maximum must not be below the minimum.", nameof(maximum));
        _value = value;
        _minimum = minimum;
        _maximum = maximum;
        if (value is not null)
            Binding<double>.Start(this, value, static (n, v) => ((ProgressBarNode)n).OnValue(v));
        if (showPaused is not null || showError is not null)
        {
            Binding<int>.Start(this, () => showError?.Invoke() == true ? (int)ProgressStatus.Error : showPaused?.Invoke() == true ? (int)ProgressStatus.Paused : 0,
                static (n, s) => ((ProgressBarNode)n).OnStatus((ProgressStatus)s));
        }
    }

    /// <summary>Whether the bar shows no value.</summary>
    public bool IsIndeterminate => _value is null || _indeterminate;

    /// <summary>
    /// Makes a bar with a value indeterminate while <paramref name="when"/> holds (WinUI's <c>IsIndeterminate</c>), as
    /// while the total is not yet known; tracked. A bar without a value is always indeterminate.
    /// </summary>
    public ProgressBarNode Indeterminate(Func<bool> when)
    {
        ArgumentNullException.ThrowIfNull(when);
        Binding<bool>.Start(this, when, static (n, v) => ((ProgressBarNode)n).OnIndeterminate(v));
        return this;
    }

    /// <summary>The values of an empty and a full bar (WinUI's <c>Minimum</c> and <c>Maximum</c>); tracked.</summary>
    public ProgressBarNode Range(Func<double> minimum, Func<double> maximum)
    {
        ArgumentNullException.ThrowIfNull(minimum);
        ArgumentNullException.ThrowIfNull(maximum);
        Binding<double>.Start(this, minimum, static (n, v) => ((ProgressBarNode)n).OnRange(v, ((ProgressBarNode)n)._maximum));
        Binding<double>.Start(this, maximum, static (n, v) => ((ProgressBarNode)n).OnRange(((ProgressBarNode)n)._minimum, v));
        return this;
    }

    /// <summary>
    /// The colours of this bar (WinUI's <c>Foreground</c> and <c>Background</c>): the bar itself while it runs normally,
    /// and the track, <see cref="ProgressTokens.Foreground"/> and <see cref="ProgressTokens.Track"/> where
    /// <see langword="null"/>.
    /// </summary>
    public ProgressBarNode Colors(ColorToken? indicator, ColorToken? track = null)
    {
        (_indicator, _track) = (indicator, track);
        InvalidatePaint();
        return this;
    }

    /// <summary>The bar's height, 3 by default; the track stays 1 px.</summary>
    public ProgressBarNode Thickness(float thickness)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(thickness);
        _thickness = thickness;
        InvalidateLayout();
        InvalidatePaint();
        return this;
    }

    /// <summary>The status now.</summary>
    public ProgressStatus Status => _status;

    /// <summary>The value now, or NaN for an indeterminate bar.</summary>
    public double Value => IsIndeterminate ? double.NaN : Reactive.Untracked(_value!);

    /// <summary>The length of the determinate bar now, as a fraction of the width, for tests.</summary>
    internal float ShownFraction => _fraction.Value.X;


    private float FractionOf(double value)
    {
        double range = _maximum - _minimum;
        return range > double.Epsilon ? (float)Math.Clamp((value - _minimum) / range, 0, 1) : 0;
    }

    private void OnRange(double minimum, double maximum)
    {
        (_minimum, _maximum) = (minimum, maximum);
        if (_value is not null)
            OnValue(_shownValue);
        InvalidateSemantics();
    }

    private void OnIndeterminate(bool indeterminate)
    {
        if (indeterminate == _indeterminate)
            return;
        _indeterminate = indeterminate;
        _start = -1;
        _slideIn.Stop();
        _slideIn.Value = Vector4.Zero;
        if (IsIndeterminate && WindowHost is { } host)
            Run(host);
        InvalidateSemantics();
        InvalidatePaint();
    }

    private void OnValue(double value)
    {
        _shownValue = value;
        float target = FractionOf(value);
        if (target == _fraction.Target.X && (_fraction.IsActive || _fraction.Value.X == target))
            return;
        if (WindowHost is { IsShowing: true } host && !host.Clock.ReducesMotion)
        {
            _fraction.StartTween(_fraction.Value, new Vector4(target, 0, 0, 0), Slide);
            Run(host);
        }
        else
        {
            _fraction.Stop();
            _fraction.SnapTo(new Vector4(target, 0, 0, 0));
        }

        InvalidatePaint();
    }

    private void OnStatus(ProgressStatus status)
    {
        if (status == _status)
            return;
        bool wasNormal = _status == ProgressStatus.Normal;
        _status = status;
        Vector4 to = status == ProgressStatus.Normal ? Vector4.Zero : Vector4.One;
        if (WindowHost is { IsShowing: true } host && !host.Clock.ReducesMotion)
        {
            if (!wasNormal && status != ProgressStatus.Normal)
                _colour.Value = Vector4.Zero; // Paused to error: from the accent again.
            _colour.StartTween(_colour.Value, to, Recolour);
            if (IsIndeterminate && status != ProgressStatus.Normal)
                _slideIn.StartTween(new Vector4(-0.9f, 0, 0, 0), Vector4.Zero, SlideIn);
            Run(host);
        }
        else
        {
            _colour.Stop();
            _colour.Value = to;
            _slideIn.Stop();
            _slideIn.Value = Vector4.Zero;
        }

        InvalidatePaint();
    }

    private void Run(WindowHost host)
    {
        _clock = host.Clock;
        host.Clock.Add(this);
    }

    /// <inheritdoc/>
    protected override void OnMount()
    {
        _fraction.SnapTo(new Vector4(_value is null ? 0 : FractionOf(Reactive.Untracked(_value)), 0, 0, 0));
        if (_value is not null)
            _shownValue = Reactive.Untracked(_value);
        if (IsIndeterminate && WindowHost is { } host)
            Run(host); // The loop runs while the bar is in a window.
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _clock?.Remove(this);
        _fraction.Stop();
        _colour.Stop();
        _slideIn.Stop();
        _start = -1;
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        if (!IsEffectivelyVisible)
            return false; // Hidden: no frames; painting it again, once shown, starts the clock again.
        _now = now.Ticks;
        if (_start < 0)
            _start = _now;
        bool running = _fraction.Advance(now, reduceMotion) | _colour.Advance(now, reduceMotion) | _slideIn.Advance(now, reduceMotion);
        InvalidatePaint();
        return running || (IsIndeterminate && _status == ProgressStatus.Normal);
    }

    /// <inheritdoc/>
    protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
        constraints.Constrain(new Size(constraints.HasBoundedWidth ? constraints.MaxWidth : 100, _thickness));

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        if (IsIndeterminate && _status == ProgressStatus.Normal && WindowHost is { IsShowing: true } showing && !showing.Clock.IsAnimating(this))
        {
            _clock = showing.Clock;
            showing.Clock.Add(this); // Shown again after it was hidden.
        }

        Theme theme = context.Theme;
        float w = Bounds.Size.Width;
        float height = _thickness, radius = height / 2;
        float y = (Bounds.Size.Height - height) / 2;
        bool rtl = IsRightToLeft;
        Color accent = theme.Get(_indicator ?? ProgressTokens.Foreground);
        Color statusColour = theme.Get(_status == ProgressStatus.Error ? ProgressTokens.Error : ProgressTokens.Paused);
        Color bar = Lerp(accent, statusColour, _colour.Value.X);
        if (theme.Variant == ThemeVariant.HighContrast)
            context.FillQuad(new Rect(0, y, w, height), default, theme.Get(ProgressTokens.Border), new Edges(1), new CornerRadii(radius));

        if (!context.PushClip(new Rect(0, 0, w, Bounds.Size.Height), new CornerRadii(radius)))
            return;
        bool subpixel = _fraction.IsActive || _slideIn.IsActive || (IsIndeterminate && _status == ProgressStatus.Normal);
        if (!IsIndeterminate)
        {
            context.FillQuad(new Rect(0, (Bounds.Size.Height - 1) / 2, w, 1), theme.Get(_track ?? ProgressTokens.Track), default, default, new CornerRadii(0.5f));
            Bar(0, _fraction.Value.X * w);
        }
        else if (_status != ProgressStatus.Normal)
        {
            float x = _slideIn.Value.X * w;
            Bar(x, w);
        }
        else
        {
            // WinUI's storyboard: bar 1 (40 %) from -0.4W to 1.2W in 0 to 1.5 s; bar 2 (60 %) from -0.9W to 0.996W
            // in 0.75 to 2 s; the loop is 2 s.
            long elapsed = _start < 0 ? 0 : (_now - _start) % Cycle;
            float t = elapsed / (float)TimeSpan.TicksPerSecond;
            float x1 = t < 1.5f ? -0.4f + (1.6f * Sweep.Evaluate(t / 1.5f)) : 1.2f;
            float x2 = t < 0.75f ? -0.9f : -0.9f + (1.896f * Sweep.Evaluate((t - 0.75f) / 1.25f));

            // The bars slide in and out of the track. What is painted keeps one shape frame after frame, so that each frame
            // writes the two bars over the last ones in place (ScenePaintTarget.Patch.cs): an invisible lane a little wider than
            // the track first, which bounds the whole; each bar cut to the lane, square where cut (the cut, at least the
            // corner radius beyond the clip, is never seen); a bar out of the track, an invisible lane in its place.
            var lane = new Rect(-LaneReach, y, w + 2 * LaneReach, height);
            context.FillRectKeepingPlace(lane, default);
            LaneBar(x1 * w, 0.4f * w);
            LaneBar(x2 * w, 0.6f * w);

            void LaneBar(float start, float length)
            {
                float left = rtl ? w - start - length : start, right = left + length;
                if (length <= 0 || right <= 0 || left >= w)
                {
                    context.FillRectKeepingPlace(lane, default);
                    return;
                }

                float cutLeft = MathF.Max(left, -LaneReach), cutRight = MathF.Min(right, w + LaneReach);
                float l = left >= -LaneReach ? radius : 0, r = right <= w + LaneReach ? radius : 0;
                bool previous = context.PushSubpixel(true);
                context.FillQuad(new Rect(cutLeft, y, cutRight - cutLeft, height), bar, default, default, new CornerRadii(l, r, r, l));
                context.PopSubpixel(previous);
            }
        }

        context.PopClip();

        void Bar(float start, float length)
        {
            if (length <= 0)
                return;
            float x = rtl ? w - start - length : start;
            bool previous = subpixel && context.PushSubpixel(true);
            context.FillQuad(new Rect(x, y, length, height), bar, default, default, new CornerRadii(radius));
            if (subpixel)
                context.PopSubpixel(previous);
        }
    }

    private static Color Lerp(Color a, Color b, float t) =>
        t <= 0 ? a : t >= 1 ? b : new Color(a.R + ((b.R - a.R) * t), a.G + ((b.G - a.G) * t), a.B + ((b.B - a.B) * t), a.A + ((b.A - a.A) * t));
}
