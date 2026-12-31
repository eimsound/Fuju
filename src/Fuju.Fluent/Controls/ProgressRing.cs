using System.Numerics;
using Fuju.Animation;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

public static partial class FluentUI
{
    /// <summary>
    /// An indeterminate progress ring: WinUI's <c>ProgressRing</c>, 32 px, an arc that grows to half the circle while
    /// it turns and shrinks from its tail, in a 2 s loop.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The motion is WinUI's Lottie animation (<c>ProgressRingIndeterminate</c>): over one cycle the ring turns 900°
    /// (two segments of 450°), the arc's head extends to 180° in the first second and its tail catches up in the
    /// second, every segment along <c>cubic-bezier(0.167, 0.167, 0.833, 0.833)</c>; stroke 3/32 of the size, round
    /// caps. WinUI's sources do not say where the arc starts; it starts at twelve o'clock and runs clockwise. Set its
    /// size with <c>.Width</c> and <c>.Height</c> (at least 16).
    /// </para>
    /// <para>Accessibility: role progress bar, without a value; the name is prefixed with "indeterminate".</para>
    /// </remarks>
    public static ProgressRingNode ProgressRing() => new(null, 0, 100);

    /// <summary>
    /// A determinate progress ring: an arc from twelve o'clock, clockwise, as long as the value's share of the range.
    /// An increase sweeps over 2 s per full ring, linearly; a decrease jumps, as WinUI's does.
    /// </summary>
    /// <param name="value">The value; tracked.</param>
    /// <param name="minimum">The value of an empty ring.</param>
    /// <param name="maximum">The value of a full ring.</param>
    /// <remarks>Accessibility: role progress bar; RangeValue pattern (read-only).</remarks>
    public static ProgressRingNode ProgressRing(Func<double> value, double minimum = 0, double maximum = 100)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new ProgressRingNode(value, minimum, maximum);
    }
}

/// <summary>A progress ring; see <see cref="FluentUI.ProgressRing()"/>.</summary>
/// <remarks>
/// The track is a ring, a <see cref="VectorPath"/> made again only when the ring's size changes; the arc, with round caps, is
/// built into a <see cref="PathBuilder"/> at every paint and filled from it
/// (<see cref="PaintContext.FillPath(PathBuilder, Point, float, Color)"/>), so an indeterminate ring, which paints every
/// frame, allocates nothing. Both are filled outlines of the strokes (<c>PathOutlines</c>), so the ring needs no stroker.
/// </remarks>
public sealed partial class ProgressRingNode : Node, IAnimator
{
    private const float DefaultSize = 32;
    private static readonly long Cycle = TimeSpan.FromSeconds(2).Ticks; // Source: ProgressRing{Determinate,Indeterminate}.cpp, the Lottie timelines run 2 s.
    private static readonly Easing Lottie = Easing.CubicBezier(0.167f, 0.167f, 0.833f, 0.833f); // Source: ProgressRingIndeterminate.cpp, the Lottie cubic bezier.

    private readonly Func<double>? _value;
    private double _minimum;
    private double _maximum;
    private double _shownValue;
    private bool _indeterminate;
    private ColorToken? _indicator, _trackColour;
    private readonly PathBuilder _arc = new();
    private VectorPath? _track;
    private float _trackRadius = float.NaN;
    private float _trackStroke = float.NaN;
    private Track _progress; // x: the determinate arc's length, in turns.
    private long _start = -1;
    private long _now;
    private AnimationClock? _clock;

    internal ProgressRingNode(Func<double>? value, double minimum, double maximum)
    {
        if (!(maximum >= minimum))
            throw new ArgumentException("The maximum must not be below the minimum.", nameof(maximum));
        _value = value;
        _minimum = minimum;
        _maximum = maximum;
        if (value is not null)
            Binding<double>.Start(this, value, static (n, v) => ((ProgressRingNode)n).OnValue(v));
    }

    /// <summary>Whether the ring shows no value.</summary>
    public bool IsIndeterminate => _value is null || _indeterminate;

    /// <summary>
    /// Makes a ring with a value spin while <paramref name="when"/> holds (WinUI's <c>IsIndeterminate</c>); tracked. A
    /// ring without a value always does.
    /// </summary>
    public ProgressRingNode Indeterminate(Func<bool> when)
    {
        ArgumentNullException.ThrowIfNull(when);
        Binding<bool>.Start(this, when, static (n, v) => ((ProgressRingNode)n).OnIndeterminate(v));
        return this;
    }

    /// <summary>The values of an empty and a full ring (WinUI's <c>Minimum</c> and <c>Maximum</c>); tracked.</summary>
    public ProgressRingNode Range(Func<double> minimum, Func<double> maximum)
    {
        ArgumentNullException.ThrowIfNull(minimum);
        ArgumentNullException.ThrowIfNull(maximum);
        Binding<double>.Start(this, minimum, static (n, v) => ((ProgressRingNode)n).OnRange(v, ((ProgressRingNode)n)._maximum));
        Binding<double>.Start(this, maximum, static (n, v) => ((ProgressRingNode)n).OnRange(((ProgressRingNode)n)._minimum, v));
        return this;
    }

    /// <summary>
    /// The colours of this ring (WinUI's <c>Foreground</c> and <c>Background</c>): the arc and the track,
    /// <see cref="ProgressTokens.Foreground"/> and <see cref="ProgressTokens.RingTrack"/> where <see langword="null"/>.
    /// </summary>
    public ProgressRingNode Colors(ColorToken? indicator, ColorToken? track = null)
    {
        (_indicator, _trackColour) = (indicator, track);
        InvalidatePaint();
        return this;
    }

    /// <summary>The arc now, as (start, sweep) in turns clockwise from twelve o'clock, for tests.</summary>
    internal (float Start, float Sweep) Arc
    {
        get
        {
            if (!IsIndeterminate)
                return (0, _progress.Value.X);
            long elapsed = _start < 0 ? 0 : (_now - _start) % Cycle;
            return Indeterminate(elapsed / (float)Cycle);
        }
    }


    /// <summary>WinUI's indeterminate arc at a point of its cycle: the group's rotation plus the arcs' trim.</summary>
    internal static (float Start, float Sweep) Indeterminate(float p)
    {
        float rotation = p < 0.5f ? 1.25f * Lottie.Evaluate(p / 0.5f) : 1.25f + (1.25f * Lottie.Evaluate((p - 0.5f) / 0.5f));
        float trimStart = p < 0.5f ? 0 : 0.5f * Lottie.Evaluate((p - 0.5f) / 0.5f);
        float trimEnd = p < 0.5f ? 0.5f * Lottie.Evaluate(p / 0.5f) : 0.5f;
        return (rotation + trimStart, MathF.Max(0, trimEnd - trimStart));
    }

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
        if (IsIndeterminate && WindowHost is { } host)
        {
            _clock = host.Clock;
            host.Clock.Add(this);
        }

        InvalidateSemantics();
        InvalidatePaint();
    }

    private void OnValue(double value)
    {
        _shownValue = value;
        float target = FractionOf(value);
        float current = _progress.Value.X;
        if (target > current && WindowHost is { IsShowing: true } host && !host.Clock.ReducesMotion)
        {
            // Linear, 2 s for a whole ring (AnimatedVisualPlayer's PlayAsync from the old progress to the new).
            _progress.StartTween(_progress.Value, new Vector4(target, 0, 0, 0), new Motion(TimeSpan.FromTicks((long)(Cycle * (target - current)))));
            _clock = host.Clock;
            host.Clock.Add(this);
        }
        else
        {
            _progress.Stop();
            _progress.Value = new Vector4(target, 0, 0, 0);
        }

        InvalidatePaint();
    }

    /// <inheritdoc/>
    protected override void OnMount()
    {
        if (_value is not null)
        {
            _shownValue = Reactive.Untracked(_value);
            _progress.Value = new Vector4(FractionOf(_shownValue), 0, 0, 0);
        }

        if (IsIndeterminate && WindowHost is { } host)
        {
            _clock = host.Clock;
            host.Clock.Add(this); // The loop runs while the ring is in a window.
        }
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _clock?.Remove(this);
        _progress.Stop();
        _start = -1;
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        if (!IsEffectivelyVisible)
            return false; // Hidden: no frames; painting it again, once shown, starts the clock again.
        _now = now.Ticks;
        if (_start < 0)
            _start = _now;
        bool running = _progress.Advance(now, reduceMotion);
        InvalidatePaint();
        return running || IsIndeterminate;
    }

    /// <inheritdoc/>
    protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
        constraints.Constrain(new Size(DefaultSize, DefaultSize));

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        if (IsIndeterminate && WindowHost is { IsShowing: true } showing && !showing.Clock.IsAnimating(this))
        {
            _clock = showing.Clock;
            showing.Clock.Add(this); // Shown again after it was hidden.
        }

        Theme theme = context.Theme;
        float size = MathF.Max(16, MathF.Min(Bounds.Size.Width, Bounds.Size.Height));
        float offsetX = (Bounds.Size.Width - size) / 2;
        float offsetY = (Bounds.Size.Height - size) / 2;

        // WinUI's two Lottie designs: radius 0.4375 and stroke 0.09375 of the size indeterminate (80 px design), radius
        // 0.4425 and stroke 0.083 determinate (32 px design). The masks are as wide as the ring's outer edge.
        float radius = IsIndeterminate ? 0.4375f * size : 0.4425f * size;
        float stroke = IsIndeterminate ? 0.09375f * size : 0.083f * size;
        var centre = new Point(offsetX + size / 2, offsetY + size / 2);
        Color track = theme.Get(_trackColour ?? ProgressTokens.RingTrack);
        if (track.A > 0)
        {
            if (_track is null || radius != _trackRadius || stroke != _trackStroke)
            {
                var ring = new PathBuilder();
                PathOutlines.AddArcStroke(ring, default, radius, stroke / 2, 0, 360);
                _track = ring.ToPath();
                (_trackRadius, _trackStroke) = (radius, stroke);
            }

            context.FillPath(_track, centre, 1, track);
        }

        (float start, float sweep) = Arc;
        if (sweep > 0.0005f)
        {
            // Turns clockwise from twelve o'clock, in the builder's degrees clockwise from three o'clock.
            _arc.Clear();
            PathOutlines.AddArcStroke(_arc, default, radius, stroke / 2, (start - MathF.Floor(start)) * 360 - 90, MathF.Min(sweep, 1) * 360);

            // Its mask covers the whole ring wherever the arc is: one sprite, of one size in one slot, that each frame redraws
            // in place, so that a turning ring is a frame that writes that sprite alone (ScenePaintTarget.Patch.cs).
            float outer = radius + stroke / 2 + 1;
            context.FillPath(_arc, centre, 1, theme.Get(_indicator ?? ProgressTokens.Foreground), new Rect(-outer, -outer, 2 * outer, 2 * outer));
        }
    }
}
