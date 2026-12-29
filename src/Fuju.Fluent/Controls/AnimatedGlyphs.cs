using Fuju.Controls;
using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

public static partial class FluentUI
{
    /// <summary>
    /// The check box's animated check mark on its own, WinUI's <c>AnimatedAcceptVisualSource</c>: a check mark when
    /// <paramref name="state"/> is <see langword="true"/>, a dash when <see langword="null"/>, nothing when
    /// <see langword="false"/>. From false to true it draws itself (317 ms) and back it trims away (67 ms).
    /// </summary>
    /// <param name="state">Reads the state; tracked.</param>
    /// <param name="size">The side the glyph is drawn at, in logical pixels; 15 as in a check box.</param>
    /// <returns>A square node of side <paramref name="size"/> that takes the inherited foreground.</returns>
    /// <remarks>
    /// It takes no input and is no element to assistive technologies: the control it is part of says what is checked,
    /// as <c>.Checkable</c> does. With reduced motion, and before the window shows, it changes at once.
    /// </remarks>
    public static Node CheckGlyph(Func<bool?> state, float size = 15)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        return new CheckGlyphNode(size, size, state);
    }

    /// <summary>
    /// The expander's animated chevron on its own, WinUI's <c>AnimatedChevronUpDownSmallVisualSource</c>: pointing down
    /// while <paramref name="isExpanded"/> is false and up while true, turning over when it changes.
    /// </summary>
    /// <param name="isExpanded">Reads whether what the chevron opens is open; tracked.</param>
    /// <param name="header">
    /// The control that opens it: while that is pressed the chevron is nudged, as an expander's. <see langword="null"/>
    /// for a chevron that only follows <paramref name="isExpanded"/>.
    /// </param>
    /// <param name="size">The side the glyph is drawn at, in logical pixels.</param>
    /// <returns>A square node of side <paramref name="size"/> that takes the inherited foreground.</returns>
    /// <remarks>
    /// It takes no input and is no element to assistive technologies: the control it is part of says whether it is
    /// expanded. With reduced motion, and before the window shows, it changes at once.
    /// </remarks>
    public static Node ExpanderChevron(Func<bool> isExpanded, Node? header = null, float size = 12)
    {
        ArgumentNullException.ThrowIfNull(isExpanded);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        return new ExpanderChevronNode(size, size, isExpanded, header);
    }
}

/// <summary>
/// The parts the animated glyphs of the controls share: a square box that draws a glyph of <see cref="Glyphs"/>,
/// centred, in the inherited foreground, exactly as <c>UI.Icon</c> of the glyph's size draws it while nothing moves,
/// and an animation on the window's clock while it moves.
/// </summary>
internal abstract class AnimatedGlyphNode : Node, IAnimator
{
    private readonly float _box;
    private readonly float _glyph;
    private AnimationClock? _clock;
    private long _started = -1;

    /// <summary>A builder for the glyph's frames while it moves, painted only by this node.</summary>
    private protected readonly PathBuilder Frame = new();

    /// <param name="box">The side of the node, in logical pixels.</param>
    /// <param name="glyph">The side the glyph is drawn at, in logical pixels (its view box, <see cref="GlyphUnits"/> units, fits it).</param>
    protected AnimatedGlyphNode(float box, float glyph)
    {
        _box = box;
        _glyph = glyph;
    }


    /// <summary>Whether an animation runs; for tests.</summary>
    internal bool IsAnimating => WindowHost?.Clock.IsAnimating(this) == true || _started == -2;

    /// <summary>Milliseconds since the animation's first frame; 0 before it.</summary>
    private protected float Elapsed { get; private set; }

    /// <summary>Starts the animation from its beginning, unless the window is not shown yet or motion is reduced: then it ends at once.</summary>
    private protected void Begin()
    {
        if (WindowHost is not { IsShowing: true } host || host.Clock.ReducesMotion)
        {
            Stop();
            return;
        }

        _started = -2; // Set to the first frame's time by the first tick.
        Elapsed = 0;
        _clock = host.Clock;
        host.Clock.Add(this);
        InvalidatePaint();
    }

    /// <summary>Ends the animation where it is going.</summary>
    private protected void Stop()
    {
        _clock?.Remove(this);
        _started = -1;
        Elapsed = 0;
        Finished();
        InvalidatePaint();
    }

    /// <summary>Whether the animation is over at <see cref="Elapsed"/>.</summary>
    private protected abstract bool IsOver { get; }

    /// <summary>The animation ended: the glyph is at rest.</summary>
    private protected abstract void Finished();

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        if (_started == -2)
            _started = now.Ticks;
        Elapsed = (now.Ticks - _started) / (float)TimeSpan.TicksPerMillisecond;
        if (reduceMotion || IsOver)
        {
            _started = -1;
            Elapsed = 0;
            Finished();
            InvalidatePaint();
            return false;
        }

        InvalidatePaint();
        return true;
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        if (WindowHost?.Clock.IsAnimating(this) == true || _started == -2)
            Stop();
        base.OnUnmount();
    }

    /// <inheritdoc/>
    protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
        constraints.Constrain(new Size(_box, _box));

    /// <summary>Where the glyph's view box goes: centred in the node, as an icon of the glyph's size.</summary>
    private Point Origin => new((Bounds.Size.Width - _glyph) / 2, (Bounds.Size.Height - _glyph) / 2);

    /// <summary>The side of the animated glyphs' view box, in glyph units: the official 12 px icons' (see <see cref="Glyphs"/>).</summary>
    private protected const float GlyphUnits = 12;

    /// <summary>Logical pixels per glyph unit.</summary>
    private float GlyphScale => _glyph / GlyphUnits;

    /// <summary>The foreground the glyph is drawn in, as an icon without a colour of its own takes it.</summary>
    private protected static Color Foreground(PaintContext context) => context.Foreground;

    /// <summary>Draws a glyph at rest: the same pixels as <c>UI.Icon(path)</c> of the default size in the node's centre.</summary>
    private protected void DrawStill(PaintContext context, VectorPath path, Color color) =>
        context.FillPath(path, Origin, GlyphScale, color, snap: true);

    /// <summary>
    /// Fills <see cref="Frame"/>, built of strokes one unit wide with round ends as the glyphs are, from the same
    /// whole-pixel origin as a glyph at rest (a frame that moves the glyph moves its points instead). Filled outlines,
    /// so that the controls need no stroker.
    /// </summary>
    private protected void DrawFrame(PaintContext context, Color color) =>
        context.FillPath(Frame, Origin, GlyphScale, color, snap: true);

    /// <summary>
    /// Adds a polyline (x, y pairs) stroked <see cref="Glyphs.LineHalfWidth"/> twice wide with round ends and joins: the
    /// official outline of the check mark and the chevron is such a stroke of their centre lines.
    /// </summary>
    private protected static void AddStroked(PathBuilder builder, ReadOnlySpan<float> points)
    {
        for (int i = 0; i + 3 < points.Length; i += 2)
            PathOutlines.AddCapsule(builder, points[i], points[i + 1], points[i + 2], points[i + 3], Glyphs.LineHalfWidth);
    }

    /// <summary>
    /// Adds the part of a polyline (x, y pairs) from one fraction of its length to another, stroked as
    /// <see cref="AddStroked"/> strokes it.
    /// </summary>
    private protected static void AddTrimmed(PathBuilder builder, ReadOnlySpan<float> points, float from, float to)
    {
        float total = 0;
        for (int i = 0; i + 3 < points.Length; i += 2)
            total += Length(points, i);
        float start = from * total, end = to * total;
        if (end - start < 1e-3f)
            return;
        float walked = 0;
        for (int i = 0; i + 3 < points.Length; i += 2)
        {
            float length = Length(points, i);
            float a = Math.Max(start, walked), b = Math.Min(end, walked + length);
            if (b > a)
            {
                float t0 = (a - walked) / length, t1 = (b - walked) / length;
                float x0 = points[i], y0 = points[i + 1], x1 = points[i + 2], y1 = points[i + 3];
                PathOutlines.AddCapsule(builder, x0 + (x1 - x0) * t0, y0 + (y1 - y0) * t0, x0 + (x1 - x0) * t1, y0 + (y1 - y0) * t1, Glyphs.LineHalfWidth);
            }

            walked += length;
        }

        static float Length(ReadOnlySpan<float> p, int i) => MathF.Sqrt((p[i + 2] - p[i]) * (p[i + 2] - p[i]) + (p[i + 3] - p[i + 1]) * (p[i + 3] - p[i + 1]));
    }

    /// <summary>One piece of a timeline: from a value to another between two moments, in milliseconds, along an easing.</summary>
    private protected static float Segment(float elapsed, float start, float end, float from, float to, Easing easing)
    {
        if (elapsed <= start)
            return from;
        if (elapsed >= end)
            return to;
        return from + (to - from) * easing.Evaluate((elapsed - start) / (end - start));
    }
}

/// <summary>
/// A checkbox's glyph: <see cref="Glyphs.Checkmark"/> when checked, <see cref="Glyphs.Dash"/> when indeterminate,
/// nothing when unchecked; the check draws itself on and off as WinUI's.
/// </summary>
/// <remarks>
/// WinUI's <c>AnimatedAcceptVisualSource</c> (the checkbox's <c>AnimatedIcon</c>): from off to on (frames 15 to 34 of
/// its 60 fps timeline, <c>NormalOffToNormalOn</c>, and the same in <c>PointerOverOffToPointerOverOn</c> and
/// <c>PressedOffToPointerOverOn</c>) the stroke's end trims in from its start to its end, 317 ms along
/// <c>cubic-bezier(0.55, 0, 0, 1)</c>; from on to off (<c>NormalOnToNormalOff</c> and the other "to off" segments,
/// 4 frames) its start trims away towards its end, 67 ms along <c>cubic-bezier(0.167, 0.167, 0.833, 0.833)</c>.
/// To and from indeterminate there is no animation. Here the stroke is the check mark's own centre line, so the
/// last frame of drawing on is the check mark at rest.
/// </remarks>
internal sealed class CheckGlyphNode : AnimatedGlyphNode
{
    private const float OnMilliseconds = 19 * 1000f / 60; // Source: AnimatedAcceptVisualSource, frames 15-34 at 60 fps.
    private const float OffMilliseconds = 4 * 1000f / 60; // Source: AnimatedAcceptVisualSource, the 4-frame "to off" segments.
    private static readonly Easing DrawOn = Easing.CubicBezier(0.55f, 0, 0, 1); // Source: AnimatedAcceptVisualSource.
    private static readonly Easing DrawOff = Easing.CubicBezier(0.167f, 0.167f, 0.833f, 0.833f); // Source: AnimatedAcceptVisualSource.

    private bool? _state = false;
    private bool _initialised;
    private int _motion; // 0 none, 1 drawing on, -1 drawing off

    public CheckGlyphNode(float box, float glyph, Func<bool?> state) : base(box, glyph) =>
        Binding<bool?>.Start(this, state, static (n, v) => ((CheckGlyphNode)n).OnState(v));

    /// <summary>The state shown, for tests.</summary>
    internal bool? State => _state;

    /// <summary>How much of the check is drawn now, as (from, to) fractions of its length; for tests.</summary>
    internal (float From, float To) Trim => _motion switch
    {
        1 => (0, Segment(Elapsed, 0, OnMilliseconds, 0, 1, DrawOn)),
        -1 => (Segment(Elapsed, 0, OffMilliseconds, 0, 1, DrawOff), 1),
        _ => _state == true ? (0, 1) : (0, 0),
    };

    private void OnState(bool? state)
    {
        bool? previous = _state;
        _state = state;
        if (!_initialised || !IsMounted)
        {
            _initialised = true;
            InvalidatePaint();
            return; // The first value, and changes while out of a window, show at once.
        }

        if (state == previous)
            return;
        _motion = state == true && previous == false ? 1 : state == false && previous == true ? -1 : 0;
        if (_motion != 0)
            Begin();
        else
            Stop();
    }

    private protected override bool IsOver => Elapsed >= (_motion == 1 ? OnMilliseconds : OffMilliseconds);

    private protected override void Finished() => _motion = 0;

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        Color color = Foreground(context);
        if (_motion == 0)
        {
            if (_state == true)
                DrawStill(context, Glyphs.Checkmark, color);
            else if (_state is null)
                DrawStill(context, Glyphs.Dash, color);
            return;
        }

        (float from, float to) = Trim;
        Frame.Clear();
        AddTrimmed(Frame, Glyphs.CheckmarkLine, from, to);
        DrawFrame(context, color);
    }
}

/// <summary>
/// An expander's chevron: <see cref="Glyphs.ChevronDown"/> while collapsed and <see cref="Glyphs.ChevronUp"/> while
/// expanded, flipping between them as WinUI's does, and nudged while its header is pressed.
/// </summary>
/// <remarks>
/// WinUI's <c>AnimatedChevronUpDownSmallVisualSource</c> (the expander's <c>AnimatedIcon</c>; a 48-unit design drawn
/// 12 px wide, so a unit is a quarter pixel), at 60 fps:
/// <list type="bullet">
/// <item>Pressing nudges the chevron 2 units against the way it points, in 150 ms along
/// <c>cubic-bezier(0.167, 0.167, 0, 1)</c> (<c>NormalOffToPressedOff</c>, <c>NormalOnToPressedOn</c>); releasing without
/// a change moves it back.</item>
/// <item>Released into the other state (<c>PressedOffToPointerOverOn</c>, <c>PressedOnToPointerOverOff</c>, 317 ms): it
/// moves 8 units the way it points in 83 ms (<c>cubic-bezier(0.85, 0, 0.45, 1)</c> towards down,
/// <c>cubic-bezier(0.85, 0, 0.75, 1)</c> towards up), turns 180 degrees in the next 167 ms
/// (<c>cubic-bezier(0.167, 0.167, 0, 1)</c>), and settles back to the centre by 317 ms (<c>cubic-bezier(0.35, 0, 0, 1)</c>).</item>
/// <item>Changed without a press (<c>NormalOffToNormalOn</c>, <c>NormalOnToNormalOff</c>, 483 ms): the nudge first, in
/// 167 ms, then the same.</item>
/// </list>
/// The offset here is in the 12-unit glyph space of the official 12 px chevrons, drawn 12 px wide (WinUI's glyph size,
/// <c>ExpanderChevronGlyphSize</c>), so a WinUI unit is a quarter of a glyph unit.
/// </remarks>
internal sealed class ExpanderChevronNode : AnimatedGlyphNode
{
    private const float Nudge = 2f / 4;  // WinUI's 2 units, in glyph units (12 units drawn 12 px wide, WinUI's 48)
    private const float Swing = 6f / 4;  // WinUI's 6 units past the centre
    private const float SwingEnd = 1000f * 5 / 60, TurnEnd = 1000f * 15 / 60, FlipEnd = 1000f * 19 / 60, Lead = 1000f * 10 / 60;
    private static readonly Easing NudgeEasing = Easing.CubicBezier(0.167f, 0.167f, 0, 1); // Source: AnimatedChevronUpDownSmallVisualSource.
    private static readonly Easing SwingDown = Easing.CubicBezier(0.85f, 0, 0.45f, 1); // Source: AnimatedChevronUpDownSmallVisualSource.
    private static readonly Easing SwingUp = Easing.CubicBezier(0.85f, 0, 0.75f, 1); // Source: AnimatedChevronUpDownSmallVisualSource.
    private static readonly Easing Settle = Easing.CubicBezier(0.35f, 0, 0, 1); // Source: AnimatedChevronUpDownSmallVisualSource.

    private readonly Node? _header;
    private bool _expanded;
    private bool _initialised;
    private bool _pressed;
    private float _from;      // the offset the animation starts from, in glyph units downwards
    private float _lead;      // a flip's nudge before it swings: 0 when it starts nudged (pressed)
    private bool _flipping;

    public ExpanderChevronNode(float box, float glyph, Func<bool> expanded, Node? header) : base(box, glyph)
    {
        _header = header;
        if (header is not null)
            this.InteractionStateFrom(header);
        Binding<bool>.Start(this, expanded, static (n, v) => ((ExpanderChevronNode)n).OnExpanded(v));
    }

    /// <summary>Whether the chevron shows the expanded state; for tests.</summary>
    internal bool IsExpanded => _expanded;

    /// <summary>Where the chevron rests: nudged against the way it points while its header is pressed.</summary>
    private float Rest => _pressed ? (_expanded ? Nudge : -Nudge) : 0;

    /// <summary>The chevron's turn now, in degrees from pointing down, and its offset downwards in glyph units; for tests.</summary>
    internal (float Angle, float Offset) Pose
    {
        get
        {
            float end = _expanded ? 180 : 0;
            if (!IsAnimating)
                return (end, Rest);
            if (!_flipping)
                return (end, Segment(Elapsed, 0, 150, _from, Rest, NudgeEasing));

            // Expanding, it pointed down (d = 1); collapsing, up (d = -1). It is nudged against that way, swings along
            // it past the centre while it turns, and settles.
            float d = _expanded ? 1 : -1, t = Elapsed, lead = _lead;
            float nudged = -d * Nudge, swung = d * Swing;
            float offset = t <= lead ? Segment(t, 0, lead, _from, nudged, NudgeEasing)
                : t <= lead + SwingEnd ? Segment(t, lead, lead + SwingEnd, lead > 0 ? nudged : _from, swung, d > 0 ? SwingDown : SwingUp)
                : Segment(t, lead + SwingEnd, lead + FlipEnd, swung, Rest, Settle);
            float angle = Segment(t, lead + SwingEnd, lead + TurnEnd, 180 - end, end, NudgeEasing);
            return (angle, offset);
        }
    }

    private void OnExpanded(bool expanded)
    {
        bool previous = _expanded;
        float from = Pose.Offset;
        _expanded = expanded;
        if (!_initialised || !IsMounted)
        {
            _initialised = true;
            InvalidatePaint();
            return;
        }

        if (expanded == previous)
            return;
        _from = from;
        _flipping = true;
        _lead = from != 0 ? 0 : Lead; // Pressed (or just released): it is nudged already. Otherwise it nudges first.
        Begin();
    }

    private bool IsPressedNow => _header?.GetInteraction() is { IsPressed: true } or { IsKeyPressed: true };

    /// <inheritdoc/>
    protected override void OnStateSourceChanged()
    {
        base.OnStateSourceChanged();
        bool pressed = IsPressedNow;
        if (pressed == _pressed)
            return;
        float from = Pose.Offset;
        _pressed = pressed;
        if (_flipping && IsAnimating)
            return; // The release that toggled it: the flip runs on, and settles where it now rests.
        _from = from;
        _flipping = false;
        Begin();
    }

    private protected override bool IsOver => Elapsed >= (_flipping ? _lead + FlipEnd : 150);

    private protected override void Finished() => _flipping = false;

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        Color color = Foreground(context);
        (float angle, float offset) = Pose;
        if (!IsAnimating && offset == 0)
        {
            DrawStill(context, angle >= 90 ? Glyphs.ChevronUp : Glyphs.ChevronDown, color);
            return;
        }

        // ChevronDown's centre line turned about the point ChevronUp is ChevronDown turned about.
        float radians = angle * (MathF.PI / 180), cos = MathF.Cos(radians), sin = MathF.Sin(radians);
        ReadOnlySpan<float> line = Glyphs.ChevronDownLine;
        Point centre = Glyphs.ChevronTurnCentre;
        Span<float> turned = stackalloc float[6];
        for (int i = 0; i + 1 < line.Length; i += 2)
        {
            float x = line[i] - centre.X, y = line[i + 1] - centre.Y;
            turned[i] = centre.X + x * cos - y * sin;
            turned[i + 1] = centre.Y + x * sin + y * cos + offset;
        }

        Frame.Clear();
        AddStroked(Frame, turned);
        DrawFrame(context, color);
    }
}
