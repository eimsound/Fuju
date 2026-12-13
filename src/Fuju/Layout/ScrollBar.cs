using System.Numerics;
using Fuju.Animation;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Theming;

namespace Fuju;

/// <summary>What a <see cref="ScrollBar"/> scrolls: a <see cref="Scroller"/>, or a text area, which scrolls its text itself.</summary>
internal interface IScrollBarSource
{
    Size ViewportSizeUntracked { get; }

    Size ContentSizeUntracked { get; }

    Point CurrentOffsetUntracked { get; }

    void ScrollBy(float dx, float dy);

    void ScrollTo(float x, float y);

    /// <summary>Shows the bars' indicators, as the pointer moving over the container does.</summary>
    void ShowScrollIndicators();
}

/// <summary>
/// One scroll bar of a <see cref="Scroller"/>, in the Windows 11 look: an overlay along the container's end edge
/// (vertical) or bottom (horizontal) that shows a thin indicator while the content moves or the pointer moves over
/// the container, fades away when they stop, and expands into a full bar, with a track and arrows, while the pointer
/// rests on it. Where the window's setting asks for bars that never hide (<see cref="ScrollBarMode.AlwaysShown"/>,
/// <see cref="ScrollBarMode.AlwaysBeside"/>), the bar stays expanded instead, and beside the content in the second case.
/// </summary>
/// <remarks>
/// <para>
/// <b>Behaviour</b>, as WinUI's <c>ScrollBar</c> in a <c>ScrollViewer</c> with auto-hiding scroll bars
/// (<c>ScrollBar_themeresources.xaml</c>, <c>ScrollViewer_Partial.cpp</c>; see <c>Theming/FluentTokens.md</c>):
/// </para>
/// <list type="bullet">
/// <item>Scrolling, a change of the offset or the pointer moving over the container shows the indicator at once: a
/// 2 px thumb, 3 px from the bar's outer edge.</item>
/// <item>Two seconds after the last of those, it fades out over 83 ms (the wait asks the window for one delayed frame:
/// see <see cref="Platform.IPlatformWindow.RequestFrameAfter(TimeSpan)"/>), unless the pointer is on the bar or the thumb is
/// being dragged.</item>
/// <item>400 ms after the pointer comes to rest on the bar it expands: the track and the arrows fade in over 83 ms and
/// the thumb widens to 6 px over 167 ms (<c>cubic-bezier(0, 0, 0, 1)</c>); 500 ms after the pointer leaves the bar it
/// contracts the same way.</item>
/// <item>Dragging the thumb scrolls in proportion; pressing the track pages towards the press; pressing an arrow
/// scrolls 16 px, and again every 50 ms after a 500 ms delay while it is held (the template's <c>Interval</c> and
/// <c>RepeatButton</c>'s default <c>Delay</c>).</item>
/// </list>
/// <para>
/// <b>Look.</b> The bar is 12 px thick and 1 px in from the container's edges. Its colours are the theme tokens of
/// <see cref="ScrollBarColors"/>, so a theme restyles every scroll bar by setting them. The parts are drawn by the bar
/// itself; <see cref="Thumb"/> is the node that is dragged (its bounds are the expanded thumb) and can be styled like
/// any node.
/// </para>
/// </remarks>
public sealed partial class ScrollBar : Node, IPointerTracker, ISlottedAnimator
{
    /// <summary>The thickness of a bar, in logical pixels: WinUI's <c>ScrollBarSize</c>.</summary>
    public const float DefaultThickness = 12;

    /// <summary>The space between the bar and the container's edges: <c>ScrollViewerScrollBarMargin</c>.</summary>
    public const float EdgeMargin = 1;

    /// <summary>The length of each arrow button along the bar.</summary>
    private const float ArrowLength = 12;

    /// <summary>The arrow glyph's size (<c>ScrollBarButtonArrowIconFontSize</c>) and its padding at the bar's ends.</summary>
    private const float ArrowGlyph = 8;
    private const float ArrowPadding = 4;

    /// <summary>The transparent stroke around the thumb's fill (<c>ScrollBarThumbStrokeThickness</c> 6, half inside).</summary>
    private const float ThumbStroke = 3;

    /// <summary>How far an arrow scrolls: <c>ScrollViewerLineDelta</c>.</summary>
    private const float LineStep = 16;

    /// <summary>The scale applied to a pressed arrow glyph: WinUI's <c>ScrollBarButtonArrowScalePressed</c>.</summary>
    private const float ArrowPressedScale = 0.875f; // Source: ScrollBar_themeresources.xaml, ScrollBarButtonArrowScalePressed.

    private static readonly TimeSpan HideDelaySpan = TimeSpan.FromSeconds(2); // Source: ScrollBar_themeresources.xaml, the collapse BeginTime of 2 s.
    private static readonly TimeSpan ExpandDelaySpan = TimeSpan.FromMilliseconds(400); // Source: ScrollBar_themeresources.xaml, the expand BeginTime.
    private static readonly TimeSpan ContractDelaySpan = TimeSpan.FromMilliseconds(500); // Source: ScrollBar_themeresources.xaml, the contract BeginTime.
    private static readonly TimeSpan RepeatDelaySpan = TimeSpan.FromMilliseconds(500); // Source: RepeatButton's default Delay (DependencyProperty.cpp); the template sets only Interval.
    private static readonly TimeSpan RepeatIntervalSpan = TimeSpan.FromMilliseconds(50); // Source: ScrollBar_themeresources.xaml, the arrows' Interval.
    private static readonly Motion Fade = Motion.Milliseconds(83); // Source: ScrollBar_themeresources.xaml, ControlFasterAnimationDuration.
    private static readonly Motion Grow = Motion.Milliseconds(167, Easing.FastOutSlowIn); // Source: ScrollBar_themeresources.xaml, ControlFastAnimationDuration with ControlFastOutSlowInKeySpline.

    private readonly IScrollBarSource _owner;
    private float _thickness = DefaultThickness;
    private float _inset;
    private float _minThumb = 30;
    private float _trackStart;
    private float _trackLength;
    private float _thumbLength;
    private float _length;

    // The indicator: shown (visibility), expanded (extras: track and arrows; width: the thumb's).
    private Track _visibility;
    private Track _extras;
    private Track _width;
    private bool _shown;
    private bool _expanded;
    private bool _pointerOver;
    private long _hideAt = long.MaxValue;
    private long _expandAt = long.MaxValue;
    private long _contractAt = long.MaxValue;
    private int _repeat; // -1 or +1 while an arrow is held.
    private long _repeatAt = long.MaxValue;
    private sbyte _hoverArrow; // -1 decrease/start, 0 none, +1 increase/end.
    private sbyte _pressedArrow; // -1 decrease/start, 0 none, +1 increase/end.
    private int _slot = -1;
    private AnimationClock? _clock;

    internal ScrollBar(IScrollBarSource owner, bool vertical)
    {
        _owner = owner;
        IsVertical = vertical;
        Thumb = new ScrollBarThumb(this);
        AddChild(Thumb);
        IsVisible = false;
        NodeInput.Of(this).Focusability = Focusability.NotFocusable;
        _visibility.Value = _extras.Value = _width.Value = Vector4.Zero;
        WindowHost.ScrollBarsChanged ??= OnScrollBarsChanged; // ScrollBar.Mode.cs
    }

    /// <summary>The node the bar scrolls: a <see cref="Scroller"/>, or a text area (<see cref="TextEditorNode"/>).</summary>
    public Node Owner => (Node)_owner;

    internal IScrollBarSource ScrollSource => _owner;

    /// <summary>Whether the bar scrolls the vertical axis.</summary>
    public bool IsVertical { get; }

    /// <summary>The thumb, whose length and position show the visible part of the content.</summary>
    public ScrollBarThumb Thumb { get; }

    /// <summary>The bar's thickness across its axis, in logical pixels.</summary>
    public float Thickness
    {
        get => _thickness;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            if (value == _thickness)
                return;
            _thickness = value;
            InvalidateGeometry();
        }
    }

    /// <summary>Extra space between the arrows and the thumb's travel, in logical pixels; none by default.</summary>
    public float ThumbInset
    {
        get => _inset;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            if (value == _inset)
                return;
            _inset = value;
            InvalidateGeometry();
        }
    }

    /// <summary>The shortest the thumb gets, however long the content, in logical pixels (30, as WinUI's).</summary>
    public float MinimumThumbLength
    {
        get => _minThumb;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            if (value == _minThumb)
                return;
            _minThumb = value;
            InvalidateGeometry();
        }
    }

    /// <summary>Whether the thumb is being dragged. Tracked.</summary>
    public bool IsDragging => Thumb.IsDragging;

    /// <summary>Whether the indicator is showing (or fading in or out).</summary>
    public bool IsIndicatorShown => _shown;

    /// <summary>Whether the bar is expanded (or expanding): the pointer rests on it.</summary>
    public bool IsExpanded => _expanded;

    /// <summary>How visible the bar is now, from 0 to 1, for tests.</summary>
    internal float Visibility => _visibility.Value.X;

    /// <summary>How far the bar has expanded now, from 0 to 1: the track's opacity and the thumb's growth.</summary>
    internal (float Extras, float Width) Expansion => (_extras.Value.X, _width.Value.X);

    /// <summary>Which arrow the pointer currently rests over: -1 for decrease/start, 1 for increase/end, or 0.</summary>
    internal sbyte HoveredArrow => _hoverArrow;

    /// <summary>Which arrow is currently pressed: -1 for decrease/start, 1 for increase/end, or 0.</summary>
    internal sbyte PressedArrow => _pressedArrow;

    /// <summary>The bar needs layout because the extents or its geometry changed.</summary>
    internal void InvalidateGeometry() => InvalidateLayout();

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        Size own = constraints.Constrain(constraints.Max);
        float length = IsVertical ? own.Height : own.Width;
        float across = IsVertical ? own.Width : own.Height;
        _length = length;
        PixelGrid grid = pass.Grid;
        float arrows = grid.Round(ArrowLength + _inset);
        _trackStart = arrows;
        _trackLength = MathF.Max(0, length - (2 * arrows));
        Size viewport = _owner.ViewportSizeUntracked;
        Size content = _owner.ContentSizeUntracked;
        float seen = IsVertical ? viewport.Height : viewport.Width;
        float total = IsVertical ? content.Height : content.Width;
        float ratio = total > 0 ? MathF.Min(1, seen / total) : 1;
        _thumbLength = MathF.Min(_trackLength, grid.Round(MathF.Max(_minThumb, _trackLength * ratio))); // The thumb's size, on the grid.
        Thumb.Measure(pass, Constraints.Tight(IsVertical ? new Size(across, _thumbLength) : new Size(_thumbLength, across)));
        PlaceThumb();
        return own;
    }

    /// <summary>Moves the thumb to the owner's offset without layout.</summary>
    internal void PlaceThumb()
    {
        float travel = _trackLength - _thumbLength;
        float max = Max;
        float offset = IsVertical ? _owner.CurrentOffsetUntracked.Y : _owner.CurrentOffsetUntracked.X;
        float along = _trackStart + (max > 0 && travel > 0 ? travel * Math.Clamp(offset / max, 0, 1) : 0);
        if (IsVertical)
        {
            Thumb.SetPosition(new Point(0, along));
        }
        else
        {
            // The offset counts from the start edge, which is the right edge in mirrored layout.
            float x = IsRightToLeft ? _length - along - _thumbLength : along;
            Thumb.SetPosition(new Point(x, 0));
        }

        InvalidatePaint();
    }

    /// <summary>The thumb's travel and the owner's largest offset, for dragging.</summary>
    internal float Travel => _trackLength - _thumbLength;

    internal float Max
    {
        get
        {
            Size viewport = _owner.ViewportSizeUntracked;
            Size content = _owner.ContentSizeUntracked;
            return IsVertical ? MathF.Max(0, content.Height - viewport.Height) : MathF.Max(0, content.Width - viewport.Width);
        }
    }

    // ---- Painting ----

    /// <summary>
    /// The side of the box the official caret is drawn in, centred on the <see cref="ArrowGlyph"/> box: WinUI's
    /// CaretUpSolid8 and the others fill about 7 px of their 8 px em, the open set's 12 px carets 6 of their 12 units,
    /// so a 14 px box gives the official caret WinUI's footprint (the scroll bar's row of <c>Theming/FluentTokens.md</c>).
    /// </summary>
    private const float CaretBox = 14;

    /// <summary>
    /// Draws an arrow's solid caret centred on the <see cref="ArrowGlyph"/> box whose top-left corner is at a point, as an
    /// icon <see cref="CaretBox"/> wide would, scaled by <paramref name="scaleFactor"/> about that centre (the start and
    /// end carets mirrored in right-to-left layout, as WinUI's <c>MirroredWhenRightToLeft</c>).
    /// </summary>
    private static void PaintArrow(PaintContext context, VectorPath caret, Point at, Color color, bool rightToLeft, float scaleFactor = 1f)
    {
        Rect box = caret.ViewBox;
        float boxSize = CaretBox * scaleFactor;
        float scale = boxSize / box.Width;
        float inset = (ArrowGlyph - boxSize) / 2;
        var origin = new Point(at.X + inset - box.X * scale, at.Y + inset - box.Y * scale);
        float axis = rightToLeft && caret.MirroredWhenRightToLeft ? box.X + box.Width / 2 : float.NaN;
        context.DrawPath(caret, origin, scale, color, default, axis, snap: true);
    }

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        float visibility = _visibility.Value.X;
        if (visibility <= 0)
            return;
        Theme theme = Host!.PaintEnvironment.Theme;
        bool enabled = Host.PaintEnvironment.DisabledDepth == 0;
        float fade = enabled ? visibility : visibility * 0.5f; // The disabled bar's root opacity, 0.5.
        float extras = _extras.Value.X * fade;
        Size size = Size;
        bool rtl = IsRightToLeft;

        // The track, under everything: in high contrast it has a 1 px outline.
        if (extras > 0)
        {
            Color track = theme.Get(enabled ? ScrollBarColors.Track : ScrollBarColors.TrackDisabled);
            Color stroke = theme.Variant == ThemeVariant.HighContrast ? theme.Get(enabled ? ScrollBarColors.TrackStroke : ScrollBarColors.TrackDisabled) : default;
            context.FillQuad(new Rect(0, 0, size.Width, size.Height), track.Faded(extras), stroke.Faded(extras),
                stroke.A > 0 ? new Edges(1) : default, new CornerRadii(6));

            bool decPressed = enabled && _pressedArrow < 0;
            bool incPressed = enabled && _pressedArrow > 0;
            bool decHovered = enabled && _hoverArrow < 0;
            bool incHovered = enabled && _hoverArrow > 0;
            Color decColor = theme.Get(!enabled ? ScrollBarColors.ArrowDisabled : decPressed ? ScrollBarColors.ArrowPressed : decHovered ? ScrollBarColors.ArrowPointerOver : ScrollBarColors.Arrow).Faded(extras);
            Color incColor = theme.Get(!enabled ? ScrollBarColors.ArrowDisabled : incPressed ? ScrollBarColors.ArrowPressed : incHovered ? ScrollBarColors.ArrowPointerOver : ScrollBarColors.Arrow).Faded(extras);
            float decScale = decPressed ? ArrowPressedScale : 1f;
            float incScale = incPressed ? ArrowPressedScale : 1f;
            float across = ((IsVertical ? size.Width : size.Height) - ArrowGlyph) / 2;
            float length = IsVertical ? size.Height : size.Width;
            if (IsVertical)
            {
                PaintArrow(context, Glyphs.CaretUp, new Point(across, ArrowPadding), decColor, rtl, decScale);
                PaintArrow(context, Glyphs.CaretDown, new Point(across, length - ArrowPadding - ArrowGlyph), incColor, rtl, incScale);
            }
            else
            {
                // The decrease arrow is at the start edge and points to it (mirrored in right-to-left layout).
                float start = rtl ? length - ArrowPadding - ArrowGlyph : ArrowPadding;
                float end = rtl ? ArrowPadding : length - ArrowPadding - ArrowGlyph;
                PaintArrow(context, Glyphs.CaretStart, new Point(start, across), decColor, rtl, decScale);
                PaintArrow(context, Glyphs.CaretEnd, new Point(end, across), incColor, rtl, incScale);
            }
        }

        // The thumb's fill: 2 px collapsed, 6 px expanded, its outer edge 3 px in from the bar's outer edge.
        Point thumb = Thumb.Position;
        Size thumbSize = Thumb.Size;
        float width = 2 + (4 * _width.Value.X);
        float outer = (IsVertical ? size.Width : size.Height) - ThumbStroke;
        float alongStart = (IsVertical ? thumb.Y : thumb.X) + ThumbStroke;
        float alongLength = MathF.Max(0, (IsVertical ? thumbSize.Height : thumbSize.Width) - (2 * ThumbStroke));
        Color fill = theme.Get(enabled ? ScrollBarColors.Thumb : ScrollBarColors.ThumbDisabled).Faded(fade);
        Rect rect;
        if (IsVertical)
        {
            // The outer edge is the container's end edge: the left one in mirrored layout.
            float x = rtl ? size.Width - outer : outer - width;
            rect = new Rect(x, alongStart, width, alongLength);
        }
        else
        {
            rect = new Rect(alongStart, outer - width, alongLength, width);
        }

        bool animatingWidth = _width.Active;
        bool previousSubpixel = animatingWidth && context.PushSubpixel(true);
        context.FillQuad(rect, fill, default, default, new CornerRadii(width / 2));
        if (animatingWidth)
            context.PopSubpixel(previousSubpixel);
    }

    // ---- The indicator's timeline ----

    // The waits (hide, expand, contract, repeat) are moments of the window's delays (the platform's clock): while the
    // bar only waits it sleeps there and asks for a delayed frame (IPlatformWindow.RequestFrameAfter(TimeSpan); a platform
    // that does not implement it delivers frames until then). The fades run on the window's animation clock.

    int ISlottedAnimator.ClockSlot
    {
        get => _slot;
        set => _slot = value;
    }

    private WindowHost? ShowingHost => Host is { IsShowing: true } host ? host : null;

    /// <summary>Something happened that shows the indicator (scrolling, the pointer moving over the container).</summary>
    internal void ShowIndicator()
    {
        if (!IsVisible || ShowingHost is not { } host)
            return;
        _hideAt = Later(HideDelaySpan);
        if (!_shown)
        {
            _shown = true;
            _visibility.Stop();
            _visibility.Value = Vector4.One; // The mouse indicator appears at once (KeyTime 0).
            InvalidatePaint();
        }

        Schedule(host);
    }

    /// <summary>Updates which arrow is under the pointer while it rests on the bar.</summary>
    internal void UpdatePointerPosition(Point windowPosition)
    {
        sbyte next = _pointerOver ? HitArrow(windowPosition) : (sbyte)0;
        if (next == _hoverArrow)
            return;
        _hoverArrow = next;
        InvalidatePaint();
    }

    /// <summary>The pointer came onto the bar or left it.</summary>
    internal void SetPointerOver(bool over)
    {
        if (over == _pointerOver)
            return;
        _pointerOver = over;
        if (!over && (_hoverArrow != 0 || _pressedArrow != 0))
        {
            _hoverArrow = 0;
            _pressedArrow = 0;
            InvalidatePaint();
        }

        if (ShowingHost is not { } host)
            return;
        if (over)
        {
            ShowIndicator();
            _contractAt = long.MaxValue;
            if (!_expanded)
                _expandAt = Later(ExpandDelaySpan);
        }
        else
        {
            _expandAt = long.MaxValue;
            _repeatAt = long.MaxValue;
            if (_expanded)
                _contractAt = Later(ContractDelaySpan);
            _hideAt = Later(HideDelaySpan);
        }

        Schedule(host);
    }

    /// <summary>Runs the bar on the clock if it animates, else sleeps until its next wait ends.</summary>
    private void Schedule(WindowHost host)
    {
        _clock = host.Clock;
        if (_visibility.Active || _extras.Active || _width.Active)
        {
            host.Delays.Cancel(this);
            host.Clock.Add(this);
            return;
        }

        long next = NextWait;
        if (next == long.MaxValue)
            host.Delays.Cancel(this);
        else if (next <= host.Delays.Now)
            host.Clock.Add(this);
        else
            host.Delays.WakeAt(this, next);
    }

    private bool Pinned => _pointerOver || IsDragging || _alwaysShown;

    /// <summary>
    /// A wait that starts at the next frame: events arrive between frames, when the clock still shows the last frame's
    /// time, which may be long past. Stored negated until the bar's next tick turns it into a moment.
    /// </summary>
    private static long Later(TimeSpan delay) => -Math.Max(1, delay.Ticks);

    private static void Resolve(ref long at, long now)
    {
        if (at < 0)
            at = now - at;
    }

    private long NextWait
    {
        get
        {
            long next = Math.Min(Math.Min(_expandAt, _contractAt), _repeatAt);
            if (_shown && !Pinned)
                next = Math.Min(next, _hideAt);
            return next;
        }
    }

    bool IAnimator.Tick(TimeSpan time, bool reduceMotion)
    {
        if (ShowingHost is not { } host)
            return false;
        long now = host.Delays.Now;
        Resolve(ref _hideAt, now);
        Resolve(ref _expandAt, now);
        Resolve(ref _contractAt, now);
        Resolve(ref _repeatAt, now);
        if (_alwaysShown)
            _contractAt = long.MaxValue; // A bar that never hides never contracts either (ScrollBar.Mode.cs).
        bool changed = _visibility.Active || _extras.Active || _width.Active; // Moving, or landing on its end.
        _visibility.Advance(time, reduceMotion);
        _extras.Advance(time, reduceMotion);
        _width.Advance(time, reduceMotion);

        if (_expandAt <= now)
        {
            _expandAt = long.MaxValue;
            SetExpanded(true, time);
            changed = true;
        }

        if (_contractAt <= now && !IsDragging)
        {
            _contractAt = long.MaxValue;
            SetExpanded(false, time);
            changed = true;
        }

        if (_shown && _hideAt <= now && !Pinned)
        {
            _shown = false;
            _hideAt = long.MaxValue;
            _visibility.StartTween(_visibility.Value, Vector4.Zero, Fade);
            _visibility.StartAt(time);
            if (_expanded)
                SetExpanded(false, time);
            changed = true;
        }

        if (_repeat != 0 && _repeatAt <= now)
        {
            if (_pressedArrow == _repeat && IsEffectivelyEnabled)
            {
                _repeatAt = host.Delays.After(RepeatIntervalSpan);
                Step(_repeat);
            }
            else
            {
                _repeatAt = long.MaxValue;
            }
        }

        if (changed)
            InvalidatePaint();
        if (_visibility.Active || _extras.Active || _width.Active)
            return true;

        // Only waits are left: sleep until the next one instead of asking for frames.
        long next = NextWait;
        if (next != long.MaxValue)
            host.Delays.WakeAt(this, next);
        return false;
    }

    private void SetExpanded(bool expanded, TimeSpan now)
    {
        _expanded = expanded;
        Vector4 target = expanded ? Vector4.One : Vector4.Zero;
        _extras.StartTween(_extras.Value, target, Fade);
        _extras.StartAt(now);
        _width.StartTween(_width.Value, target, Grow);
        _width.StartAt(now);
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _clock?.Remove(this);
        Host?.Delays.Cancel(this);
        _visibility.Stop();
        _extras.Stop();
        _width.Stop();
        _visibility.Value = _extras.Value = _width.Value = Vector4.Zero;
        _shown = _expanded = _pointerOver = false;
        _hideAt = _expandAt = _contractAt = _repeatAt = long.MaxValue;
        _repeat = 0;
        _hoverArrow = 0;
        _pressedArrow = 0;
        base.OnUnmount();
    }

    // ---- Pressing the track and the arrows ----

    private void Step(int direction)
    {
        float delta = direction * LineStep;
        _owner.ScrollBy(IsVertical ? 0 : delta, IsVertical ? delta : 0);
    }

    private sbyte HitArrow(Point windowPosition)
    {
        Point local = PointerTracking.ToLocal(this, windowPosition);
        Size size = Size;
        if (local.X < 0 || local.Y < 0 || local.X >= size.Width || local.Y >= size.Height)
            return 0;
        float length = IsVertical ? size.Height : size.Width;
        float along = IsVertical ? local.Y : (IsRightToLeft ? size.Width - local.X : local.X);
        float half = length * 0.5f;
        if (along < ArrowLength && along < half)
            return -1;
        if (along >= length - ArrowLength && along >= half)
            return 1;
        return 0;
    }

    bool IPointerTracker.TracksPointer => IsEffectivelyEnabled && TakesPress;

    bool IPointerTracker.PreventsTouchScroll => true;

    /// <summary>
    /// Whether the press in progress is the bar's: a mouse's or a pen's always, a finger's only while the bar is expanded
    /// or always shown. The thin indicator a finger sees while it pans is not interactive, as WinUI's touch indicator is
    /// not: a finger that lands on it pans the content.
    /// </summary>
    internal bool TakesPress => Host is not { IsTouchDown: true } || _expanded || _alwaysShown;

    void IPointerTracker.PointerPressed(Point position)
    {
        sbyte arrow = HitArrow(position);
        if (arrow != 0)
        {
            // An arrow: a line now, then repeatedly after a delay while it is held.
            _repeat = arrow;
            _pressedArrow = arrow;
            _hoverArrow = arrow;
            InvalidatePaint();
            Step(_repeat);
            if (ShowingHost is { } host)
            {
                _repeatAt = Later(RepeatDelaySpan);
                Schedule(host);
            }

            return;
        }

        Point local = PointerTracking.ToLocal(this, position);
        Point thumb = Thumb.Position;
        float page = (IsVertical ? _owner.ViewportSizeUntracked.Height : _owner.ViewportSizeUntracked.Width) * Scroller.PageFraction;
        bool before = IsVertical
            ? local.Y < thumb.Y
            : (IsRightToLeft ? local.X > thumb.X + Thumb.Size.Width : local.X < thumb.X);
        bool after = IsVertical
            ? local.Y >= thumb.Y + Thumb.Size.Height
            : (IsRightToLeft ? local.X < thumb.X : local.X >= thumb.X + Thumb.Size.Width);
        float delta = before ? -page : after ? page : 0;
        if (delta != 0)
            _owner.ScrollBy(IsVertical ? 0 : delta, IsVertical ? delta : 0);
    }

    void IPointerTracker.PointerMoved(Point position)
    {
        sbyte over = HitArrow(position);
        sbyte pressed = _repeat != 0 && over == _repeat ? (sbyte)_repeat : (sbyte)0;
        if (over == _hoverArrow && pressed == _pressedArrow)
            return;

        bool repeatToggled = (pressed != 0) != (_pressedArrow != 0);
        _hoverArrow = over;
        _pressedArrow = pressed;
        InvalidatePaint();
        if (repeatToggled && ShowingHost is { } host)
        {
            _repeatAt = pressed != 0 ? Later(RepeatDelaySpan) : long.MaxValue;
            Schedule(host);
        }
    }

    bool IPointerTracker.PointerReleased(Point position)
    {
        _repeat = 0;
        _repeatAt = long.MaxValue;
        sbyte nextHover = _pointerOver ? HitArrow(position) : (sbyte)0;
        if (_pressedArrow != 0 || nextHover != _hoverArrow)
        {
            _pressedArrow = 0;
            _hoverArrow = nextHover;
            InvalidatePaint();
        }

        if (ShowingHost is { } host)
            Schedule(host);
        return false;
    }

    void IPointerTracker.PointerCancelled()
    {
        _repeat = 0;
        _repeatAt = long.MaxValue;
        if (_pressedArrow != 0 || _hoverArrow != 0)
        {
            _pressedArrow = 0;
            _hoverArrow = 0;
            InvalidatePaint();
        }

        if (ShowingHost is { } host)
            Schedule(host);
    }
}

/// <summary>The draggable part of a <see cref="ScrollBar"/>.</summary>
public sealed class ScrollBarThumb : Node, IPointerTracker
{
    private readonly ScrollBar _bar;
    private bool _dragging;
    private float _startPointer;
    private float _startOffset;

    internal ScrollBarThumb(ScrollBar bar)
    {
        _bar = bar;
    }

    /// <summary>The bar the thumb belongs to.</summary>
    public ScrollBar Bar => _bar;

    /// <summary>Whether the thumb is being dragged. Tracked.</summary>
    public bool IsDragging => Get(ref _dragging);

    bool IPointerTracker.TracksPointer => _bar.TakesPress;

    bool IPointerTracker.PreventsTouchScroll => true;

    void IPointerTracker.PointerPressed(Point position)
    {
        _startPointer = _bar.IsVertical ? position.Y : position.X;
        Point offset = _bar.ScrollSource.CurrentOffsetUntracked;
        _startOffset = _bar.IsVertical ? offset.Y : offset.X;
        Set(ref _dragging, true);
    }

    void IPointerTracker.PointerMoved(Point position)
    {
        if (!_dragging)
            return;
        float travel = _bar.Travel;
        if (travel <= 0)
            return;
        float moved = (_bar.IsVertical ? position.Y : position.X) - _startPointer;
        if (!_bar.IsVertical && _bar.IsRightToLeft)
            moved = -moved;
        float target = _startOffset + (moved * _bar.Max / travel);
        IScrollBarSource owner = _bar.ScrollSource;
        Point current = owner.CurrentOffsetUntracked;
        if (_bar.IsVertical)
            owner.ScrollTo(current.X, target);
        else
            owner.ScrollTo(target, current.Y);
    }

    bool IPointerTracker.PointerReleased(Point position)
    {
        Set(ref _dragging, false);
        _bar.ShowIndicator(); // The two seconds before it hides start from the end of the drag.
        return false;
    }

    void IPointerTracker.PointerCancelled() => Set(ref _dragging, false);
}

/// <summary>
/// The colour tokens of the scroll bars, after WinUI's <c>ScrollBar_themeresources.xaml</c>: in light and dark the
/// core's tokens for the Fluent tokens WinUI's keys name (the track, which WinUI fills with a brush of its own, has its
/// own values), in high contrast the user's system colours. Set them in a theme to
/// restyle every scroll bar.
/// </summary>
public static class ScrollBarColors
{
    /// <summary><c>ScrollBarThumbBackground</c> and <c>ScrollBarPanningThumbBackground</c>: <c>ControlStrongFillColorDefault</c>; ButtonText in high contrast.</summary>
    public static readonly ColorToken Thumb = CustomTokens.DefineAlias(ThemeColors.StrongFill, HighContrastRole.ButtonText);

    /// <summary><c>ScrollBarThumbFillDisabled</c>: <c>ControlStrongFillColorDisabled</c>; GrayText in high contrast.</summary>
    public static readonly ColorToken ThumbDisabled = CustomTokens.DefineAlias(ThemeColors.StrongFillDisabled, HighContrastRole.GrayText);

    /// <summary>
    /// <c>ScrollBarTrackFill</c>: WinUI's in-app acrylic, drawn as its fallback colour (<c>#F9F9F9</c> light,
    /// <c>#2C2C2C</c> dark, without blur); Window in high contrast.
    /// </summary>
    public static readonly ColorToken Track = CustomTokens.DefineAlias(Color.Rgb(0xF9, 0xF9, 0xF9), Color.Rgb(0x2C, 0x2C, 0x2C), HighContrastRole.Window); // Source: AcrylicBrush_themeresources.xaml, the in-app acrylic fallback.

    /// <summary><c>ScrollBarTrackFillDisabled</c>: as the track; GrayText in high contrast.</summary>
    public static readonly ColorToken TrackDisabled = CustomTokens.DefineAlias(Color.Rgb(0xF9, 0xF9, 0xF9), Color.Rgb(0x2C, 0x2C, 0x2C), HighContrastRole.GrayText); // Source: AcrylicBrush_themeresources.xaml, the in-app acrylic fallback.

    /// <summary><c>ScrollBarTrackStroke</c>, drawn only in high contrast, where it is ButtonText.</summary>
    public static readonly ColorToken TrackStroke = CustomTokens.DefineAlias(Color.Argb(0x00FFFFFF), Color.Argb(0x00FFFFFF), HighContrastRole.ButtonText); // Source: Common_themeresources_any.xaml, ControlFillColorTransparent.

    /// <summary><c>ScrollBarButtonArrowForeground</c>: <c>ControlStrongFillColorDefault</c>; ButtonText in high contrast.</summary>
    public static readonly ColorToken Arrow = CustomTokens.DefineAlias(ThemeColors.StrongFill, HighContrastRole.ButtonText);

    /// <summary><c>ScrollBarButtonArrowForegroundPointerOver</c>: <c>TextFillColorPrimary</c>; Highlight in high contrast.</summary>
    public static readonly ColorToken ArrowPointerOver = CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.Highlight);

    /// <summary><c>ScrollBarButtonArrowForegroundPressed</c>: <c>ControlStrongFillColorDefault</c>; Highlight in high contrast.</summary>
    public static readonly ColorToken ArrowPressed = CustomTokens.DefineAlias(ThemeColors.StrongFill, HighContrastRole.Highlight);

    /// <summary><c>ScrollBarButtonArrowForegroundDisabled</c>: <c>ControlStrongFillColorDisabled</c>; GrayText in high contrast.</summary>
    public static readonly ColorToken ArrowDisabled = CustomTokens.DefineAlias(ThemeColors.StrongFillDisabled, HighContrastRole.GrayText);
}
