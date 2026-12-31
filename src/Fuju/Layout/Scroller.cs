using System.Numerics;
using Fuju.Animation;
using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

/// <summary>The axes a scrolling container scrolls along.</summary>
[Flags]
public enum ScrollAxes : byte
{
    /// <summary>Neither axis.</summary>
    None = 0,

    /// <summary>The horizontal axis.</summary>
    Horizontal = 1,

    /// <summary>The vertical axis.</summary>
    Vertical = 2,

    /// <summary>Both axes.</summary>
    Both = Horizontal | Vertical,
}

/// <summary>Where scrolling puts something it brings into view.</summary>
public enum ScrollAlignment : byte
{
    /// <summary>
    /// As little scrolling as possible: nothing if it is already fully visible, else its nearer edge at
    /// the viewport's nearer edge (its start, if it is larger than the viewport).
    /// </summary>
    Nearest,

    /// <summary>Its start (top, or start edge) at the viewport's start.</summary>
    Start,

    /// <summary>Its centre at the viewport's centre.</summary>
    Center,

    /// <summary>Its end at the viewport's end.</summary>
    End,
}

/// <summary>
/// The base of scrolling containers: <see cref="ScrollViewNode"/>, the lazy list (<see cref="ListNode"/>), and a node
/// of your own that shows content it places or draws itself, such as a text editor's lines. It owns the scroll offset
/// and extents, reacts to the wheel, the trackpad, fingers and the keyboard, glides, and shows scroll bars. Where the
/// system bounces or stretches content a finger pulls past an edge, the scroll view and the lazy list show it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Coordinates.</b> <see cref="ScrollOffset"/> is how far the content is scrolled from its start: the
/// top, and horizontally the start edge, so in right-to-left layout a horizontal offset of zero shows
/// the content's right edge and scrolling forward moves towards its left. Offsets stay between zero
/// and <see cref="MaxScrollOffset"/>; there is no overscroll.
/// </para>
/// <para>
/// <b>Wheel and trackpad.</b> A scroll event over the container or its content scrolls it by the
/// event's delta (horizontally mirrored in right-to-left layout). Deltas along an axis the container
/// does not scroll are ignored, except that a vertical wheel delta with <c>Shift</c> scrolls horizontally.
/// Inside a container that scrolls along the other axis and overflows there, an event whose angle is nearer that
/// axis (vertical at exactly 45 degrees) is left to it whole, so that a page scrolls under a carousel.
/// The container handles an event only if it
/// can move in the event's direction, so at an edge the event goes on to the scrolling container
/// around it. A trackpad gesture is <i>latched</i>: the container that moved on the gesture's first
/// event receives all of it and its momentum, even at an edge, until the momentum ends or a new
/// gesture starts, so an outer container never takes over in the middle of a flick. Precise deltas
/// (trackpads) apply immediately, the system providing momentum; wheel notches glide to their target
/// (<see cref="SmoothScrollDuration"/>), successive notches adding to the distance still to go, and at an
/// edge the glide stops and the next notch goes on to the container around. Keys scroll immediately.
/// </para>
/// <para>
/// <b>Keyboard.</b> The container is focusable (<c>.Focusable(false)</c> turns that off) and handles
/// keys that reach it, its own or bubbling unhandled from a focused descendant: the arrows scroll by
/// <see cref="LineStep"/>, <c>Page Up</c> and <c>Page Down</c> by seven eighths of the viewport,
/// <c>Space</c> and <c>Shift</c>+<c>Space</c> likewise, and <c>Home</c> and <c>End</c> to the start and
/// the end. Along the vertical axis if it scrolls, else the horizontal one. A key that cannot move
/// the container is left for its ancestors; keys with <c>Control</c>, <c>Alt</c> or <c>Meta</c> are
/// ignored.
/// </para>
/// <para>
/// <b>Scroll bars</b> (<see cref="VerticalBar"/>, <see cref="HorizontalBar"/>) sit at the end edge and the
/// bottom while the content overflows: indicators over the content that hide when nothing moves, or, where the
/// window's setting says so (<see cref="ScrollBarMode"/>), bars that never hide, over the content or beside
/// it. Dragging the thumb scrolls proportionally; pressing the track pages towards the press. Their colours are the
/// theme tokens of <see cref="ScrollBarColors"/>; <see cref="ScrollBar"/> describes their behaviour.
/// </para>
/// <para>
/// <b>A scroller of your own</b> keeps the position of its content as it likes, in double precision for content taller
/// than a float places to the pixel, and tells the base what it shows. It adds its children and then the bars
/// (<see cref="AddBars"/>); in its layout it records the offset, the viewport and the content's size
/// (<see cref="SetMetrics"/>) and lays the bars out (<see cref="LayoutBars"/>). Every movement reaches it as a delta
/// (<see cref="ScrollByCore"/>: the wheel, a glide, a finger, a key), which it adds to its own position, or as an
/// absolute offset (<see cref="ScrollToCore"/>: a thumb dragged, <c>Home</c>, <see cref="ScrollTo(float, float)"/>);
/// <see cref="CanScroll"/> says whether it can move further, and <see cref="RevealCore"/> brings a descendant into view.
/// The offset it records is what the bars, the accessibility tree and <see cref="ScrollOffset"/> show, and may be an
/// estimate where the content's size is (<see cref="KnowsExtents"/>), as a lazy list's is.
/// </para>
/// <para>
/// <b>Moved only by the program.</b> With <see cref="IsUserScrollEnabled"/> off the user's input passes the container
/// by, to the one around it, and only code and focus move it.
/// </para>
/// </remarks>
public abstract partial class Scroller : Node, ISlottedAnimator, IFrameRateHint
{
    /// <summary>How far an arrow key scrolls, in logical pixels.</summary>
    public const float LineStep = 40;

    /// <summary>The share of the viewport a page key scrolls.</summary>
    public const float PageFraction = 0.875f;

    private ScrollAxes _axes;
    private Point _offset;
    private Size _viewport;
    private Size _content;
    private ScrollAxes _barAxes = ScrollAxes.Both;
    private float _paintOutset;
    private bool _userScroll = true;
    private bool _laidOut;

    // Smooth scrolling: a track for programmatic ScrollTo/ScrollBy(animate: true) and a monotonic cubic Hermite
    // glide for discrete wheel notches, both applied as deltas (a list's offsets are estimates).
    private Track _track;
    private Vector4 _applied;
    private WheelGlide _wheel;
    private TouchFling _fling;
    private byte _edges; // The edges the glide ends at, which it lands on exactly: bit 0 start x, 1 end x, 2 top, 3 bottom.
    private byte _askedEdges; // Of those, the ones an animated ScrollTo asked for: it goes there wherever they turn out to be.
    private int _clockSlot = -1;
    private AnimationClock? _clock;

    /// <summary>Creates a scroller along some axes; the subclass adds its content, then the bars (<see cref="AddBars"/>).</summary>
    /// <param name="axes">The axes it scrolls along.</param>
    protected Scroller(ScrollAxes axes)
    {
        _axes = axes;
        ClipsContent = true;
        NodeInput input = NodeInput.Of(this);
        input.Focusability = Focusability.Focusable;
        input.Scroll += OnScrollEvent;
        NodeInput.AddBehaviorKeyDown(this, OnKeyEvent);
        if ((axes & ScrollAxes.Vertical) != 0)
            VerticalBar = new ScrollBar(this, vertical: true);
        if ((axes & ScrollAxes.Horizontal) != 0)
            HorizontalBar = new ScrollBar(this, vertical: false);
        TouchScroll.Install();
    }

    /// <summary>The axes the container scrolls along.</summary>
    public ScrollAxes Axes => _axes;

    /// <summary>
    /// How far beyond its bounds the content may paint, in logical pixels, for the shadows of what fills the container
    /// (a menu's groups that are surfaces of their own). The room is left on each side the content does not continue
    /// past: above it while it is scrolled to the top, below it while it is scrolled to the end, and on both sides of an
    /// axis it does not overflow along, so that what is scrolled out of view never shows beside the view. Zero by
    /// default; only painting uses it.
    /// </summary>
    internal float PaintOutset
    {
        get => _paintOutset;
        set
        {
            value = float.IsFinite(value) ? Math.Max(0, value) : 0;
            if (value == _paintOutset)
                return;
            _paintOutset = value;
            InvalidatePaint();
        }
    }

    private protected override Rect ContentClip
    {
        get
        {
            Rect bounds = base.ContentClip;
            float room = _paintOutset;
            if (room <= 0)
                return bounds;
            const float Edge = 0.01f; // Ours: a glide lands on an edge exactly; this only absorbs rounding.
            float maxX = MathF.Max(0, _content.Width - _viewport.Width);
            float maxY = MathF.Max(0, _content.Height - _viewport.Height);
            float top = _offset.Y <= Edge ? room : 0;
            float bottom = _offset.Y >= maxY - Edge ? room : 0;
            float start = _offset.X <= Edge ? room : 0;
            float end = _offset.X >= maxX - Edge ? room : 0;
            float left = IsRightToLeft ? end : start;
            float right = IsRightToLeft ? start : end;
            return new Rect(bounds.X - left, bounds.Y - top, bounds.Width + left + right, bounds.Height + top + bottom);
        }
    }

    /// <summary>
    /// How far the content is scrolled from its start, in logical pixels: x from the start edge, y from
    /// the top. Tracked: reading it in a computation follows it.
    /// </summary>
    public Point ScrollOffset => Get(ref _offset);

    /// <summary>The size of the area the content is seen through, as of the last layout. Tracked.</summary>
    public Size ViewportSize => Get(ref _viewport);

    /// <summary>
    /// The size of the content, as of the last layout. Tracked. For a lazy list it is an estimate that
    /// improves as items are measured.
    /// </summary>
    public Size ContentSize => Get(ref _content);

    /// <summary>The largest offset on each axis: how far the content overflows the viewport. Tracked.</summary>
    public Point MaxScrollOffset
    {
        get
        {
            Size viewport = ViewportSize;
            Size content = ContentSize;
            return new Point(MathF.Max(0, content.Width - viewport.Width), MathF.Max(0, content.Height - viewport.Height));
        }
    }

    /// <summary>The vertical scroll bar, or <see langword="null"/> if the container does not scroll vertically.</summary>
    public ScrollBar? VerticalBar { get; }

    /// <summary>The horizontal scroll bar, or <see langword="null"/> if the container does not scroll horizontally.</summary>
    public ScrollBar? HorizontalBar { get; private set; }

    /// <summary>Whether scroll bars are shown while the content overflows. On by default.</summary>
    public bool ShowsScrollBars
    {
        get => _barAxes != ScrollAxes.None;
        set => ScrollBarAxes = value ? ScrollAxes.Both : ScrollAxes.None;
    }

    /// <summary>
    /// The axes whose scroll bar is shown while the content overflows along them: both by default. A container that
    /// scrolls along an axis without showing a bar for it (a text box's lines that do not wrap) leaves that axis out.
    /// </summary>
    public ScrollAxes ScrollBarAxes
    {
        get => _barAxes;
        set
        {
            if (value == _barAxes)
                return;
            _barAxes = value;
            InvalidateLayout();
        }
    }

    /// <summary>
    /// Whether a finger's or pen's pan that this container has taken goes on, past the container's edge, in the next
    /// one around it that scrolls along one of its axes, and a fling with it. Off by default: the container keeps the
    /// pan and its fling to their end, and at its edge bounces, stretches or stops, as the system has it. Set with
    /// <c>.ChainPan()</c>.
    /// </summary>
    /// <remarks>
    /// The container around passes the pan on in turn only if it chains too. Where a
    /// <see cref="Input.NestedScrollConnection"/> is attached to the container or above it, the pan is shared with it and
    /// with every container around on the same axis, whatever this says.
    /// </remarks>
    public bool ChainsPan { get; set; }

    /// <summary>
    /// Whether the user scrolls the container. On by default. Off, the container is scrolled only by the program: the
    /// wheel and the trackpad, a finger's or a pen's pan, the scrolling keys and an assistive technology's scroll actions
    /// do not move it, and its scroll bars are not shown. <see cref="ScrollTo(float, float)"/>,
    /// <see cref="ScrollBy(float, float)"/>, <see cref="ScrollIntoView"/>, a lazy list's <c>ScrollToIndex</c> and focus
    /// moving onto a node inside it, with <see cref="BringIntoView"/>, still scroll it. Set with
    /// <c>.UserScrollEnabled(false)</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The input the container no longer takes is not consumed: a wheel turn, a pan or a key goes on to the next
    /// container around it that scrolls along that axis, as if this one were not there, and a container inside it that
    /// reaches its edge passes the rest on past it too. A container inside it still scrolls as it did. Turning it off
    /// ends the user's scrolling in progress (a wheel's glide, a pan and its fling); an animated scroll from code goes on.
    /// </para>
    /// <para>
    /// Assistive technologies are still told the offsets, which code and focus still change, and no scroll action.
    /// Zooming a scroll view (<see cref="ScrollViewNode.ZoomMode"/>) is not scrolling, and stays as it is set; a pinch then
    /// zooms without panning.
    /// </para>
    /// </remarks>
    public bool IsUserScrollEnabled
    {
        get => _userScroll;
        set
        {
            if (value == _userScroll)
                return;
            _userScroll = value;
            if (!value)
                StopUserScrolling();
            InvalidateLayout(); // The scroll bars.
            InvalidateSemantics();
        }
    }

    /// <summary>Ends what the user's input set going: a wheel's glide, a trackpad gesture latched here, a pan and its fling.</summary>
    private void StopUserScrolling()
    {
        if (_wheel.Active)
        {
            _wheel.Stop();
            _edges = 0;
        }

        StopFling();
        CancelPan();
        if (Host is { } host && host.LatchedScroller == this)
            host.LatchedScroller = null;
    }

    /// <summary>The number of scroll bar children, which come after the content children.</summary>
    private protected int BarCount => (VerticalBar is null ? 0 : 1) + (HorizontalBar is null ? 0 : 1);

    /// <summary>
    /// Scrolls to an offset, clamped to the content: x from the start edge, y from the top. Only
    /// repaints and moves the content; it does not lay it out again. A <c>ScrollView</c> that has not been laid out yet
    /// keeps the offset for its first layout and shows its content there from the start.
    /// </summary>
    public void ScrollTo(float x, float y)
    {
        StopAnimation();
        ScrollToCore(new Point(Restrict(x, ScrollAxes.Horizontal), Restrict(y, ScrollAxes.Vertical)));
    }

    /// <inheritdoc cref="ScrollTo(float, float)"/>
    public void ScrollTo(Point offset) => ScrollTo(offset.X, offset.Y);

    /// <summary>Scrolls by an amount, clamped to the content: positive x towards the end edge, positive y down.</summary>
    public void ScrollBy(float dx, float dy)
    {
        StopAnimation();
        dx = (_axes & ScrollAxes.Horizontal) != 0 ? dx : 0;
        dy = (_axes & ScrollAxes.Vertical) != 0 ? dy : 0;
        if (dx != 0 || dy != 0)
            ScrollByCore(dx, dy);
    }

    /// <summary>
    /// Scrolls to an offset as <see cref="ScrollTo(float, float)"/> does, animated when <paramref name="animate"/> is
    /// set: the content glides there (see <see cref="SmoothScrollDuration"/>), and a later animated scroll retargets the
    /// glide from where it is. Under reduced motion, or in a window that is not showing, it jumps.
    /// </summary>
    /// <param name="x">The horizontal offset from the start edge.</param>
    /// <param name="y">The vertical offset from the top.</param>
    /// <param name="animate">Whether to glide there.</param>
    public void ScrollTo(float x, float y, bool animate)
    {
        if (!animate || AwaitsFirstLayout)
        {
            ScrollTo(x, y);
            return;
        }

        CancelPendingOffset();
        Point offset = ReachedOffset;
        Point max = MaxScrollOffsetUntracked;
        float tx = (_axes & ScrollAxes.Horizontal) != 0 ? Math.Clamp(x, 0, max.X) : offset.X;
        float ty = (_axes & ScrollAxes.Vertical) != 0 ? Math.Clamp(y, 0, max.Y) : offset.Y;
        byte asked = KnowsExtents ? (byte)0 : (byte)((tx == offset.X ? 0 : tx <= 0 ? 1 : tx >= max.X - EdgeTolerance ? 2 : 0) |
            (ty == offset.Y ? 0 : ty <= 0 ? 4 : ty >= max.Y - EdgeTolerance ? 8 : 0));
        GlideTo(new Vector2(tx - offset.X, ty - offset.Y), asked);
    }

    /// <summary>
    /// Scrolls by an amount as <see cref="ScrollBy(float, float)"/> does, animated as
    /// <see cref="ScrollTo(float, float, bool)"/> is when <paramref name="animate"/> is set; amounts add up while a
    /// glide is in progress, as successive wheel notches do.
    /// </summary>
    public void ScrollBy(float dx, float dy, bool animate)
    {
        if (!animate || AwaitsFirstLayout)
        {
            ScrollBy(dx, dy);
            return;
        }

        dx = (_axes & ScrollAxes.Horizontal) != 0 ? dx : 0;
        dy = (_axes & ScrollAxes.Vertical) != 0 ? dy : 0;
        if (dx == 0 && dy == 0)
            return;
        // An edge a glide was asked to go to stays its end unless the amount leads away from it.
        int kept = _track.Active ? _askedEdges : 0;
        kept &= ~((dx > 0 ? 1 : dx < 0 ? 2 : 0) | (dy > 0 ? 4 : dy < 0 ? 8 : 0));
        Vector4 remaining = Remaining;
        GlideTo(new Vector2(remaining.X + dx, remaining.Y + dy), (byte)kept);
    }

    /// <summary>
    /// How long a glide over a distance takes: WinUI's <c>ScrollPresenter</c> default for an animated scroll, 5 ms per
    /// pixel, at least 50 ms and at most one second. A retarget starts a glide again from the current position, timed
    /// by the distance left.
    /// </summary>
    public static TimeSpan SmoothScrollDuration(float distance) =>
        TimeSpan.FromMilliseconds(Math.Clamp(5 * MathF.Abs(distance), 50, 1000));

    /// <summary>
    /// The curve of a programmatic animated scroll (cubic ease-out; discrete wheel notches use
    /// <see cref="IPlatform.WheelScrollProfile"/>).
    /// </summary>
    // Source: standard CSS easeOutCubic (0.33, 1, 0.68, 1), replacing infinite initial slope so glides launch smoothly.
    public static Easing SmoothScrollEasing => Easing.CubicBezier(0.33f, 1f, 0.68f, 1f);

    /// <summary>Whether an animated scroll is in progress.</summary>
    public bool IsScrollAnimating => _track.Active || _wheel.Active || _fling.Active || _coastingChild is not null;

    /// <summary>
    /// Scrolls so that a descendant is visible, aligned as asked. If layout is pending, it happens after
    /// the next layout.
    /// </summary>
    /// <param name="descendant">A node inside the container's content.</param>
    /// <param name="alignment">Where to put it.</param>
    /// <exception cref="ArgumentException">The node is not inside this container.</exception>
    public void ScrollIntoView(Node descendant, ScrollAlignment alignment = ScrollAlignment.Nearest)
    {
        ArgumentNullException.ThrowIfNull(descendant);
        if (descendant == this || !IsAncestorOrSelf(descendant))
            throw new ArgumentException("The node is not inside this scrolling container.", nameof(descendant));
        RevealCore(descendant, alignment);
    }

    /// <summary>
    /// Scrolls every scrolling container around a node, innermost first, so that the node is visible.
    /// This is what keyboard focus moving onto a node should call (see the remarks on focus in the
    /// lazy list).
    /// </summary>
    /// <param name="node">The node to reveal.</param>
    /// <param name="alignment">Where to put it in each container.</param>
    public static void BringIntoView(Node node, ScrollAlignment alignment = ScrollAlignment.Nearest)
    {
        ArgumentNullException.ThrowIfNull(node);
        for (Node? ancestor = node.Parent; ancestor is not null; ancestor = ancestor.Parent)
        {
            if (ancestor is Scroller scroller && !(node is ScrollBar or ScrollBarThumb))
                scroller.RevealCore(node, alignment);
        }
    }

    // ---- For subclasses ----

    /// <summary>
    /// Moves the content to an offset already restricted to the axes the container scrolls (a thumb dragged,
    /// <c>Home</c> and <c>End</c>, <see cref="ScrollTo(float, float)"/>), clamping it to the content, and records the
    /// result with <see cref="SetMetrics"/>.
    /// </summary>
    /// <param name="offset">The offset: x from the start edge, y from the top.</param>
    protected abstract void ScrollToCore(Point offset);

    /// <summary>
    /// Moves the content by an amount (the wheel, a glide's step, a finger, an arrow key): what keeps an exact position
    /// of its own adds the amount to it, so that a long document moves by the pixel wherever it is. The default moves to
    /// the recorded offset plus the amount (<see cref="ScrollToCore"/>).
    /// </summary>
    /// <param name="dx">The horizontal amount, positive towards the end edge.</param>
    /// <param name="dy">The vertical amount, positive down.</param>
    protected virtual void ScrollByCore(float dx, float dy)
    {
        Point offset = _offset;
        ScrollToCore(new Point(offset.X + dx, offset.Y + dy));
    }

    /// <summary>
    /// Whether the container can move along an axis in a direction: where it cannot, a wheel turn or a key goes on to
    /// the container around it. The default compares the recorded offset with the recorded extents.
    /// </summary>
    /// <param name="vertical">The axis: vertical, or horizontal.</param>
    /// <param name="forward">The direction: down or towards the end edge, or back.</param>
    protected virtual bool CanScroll(bool vertical, bool forward)
    {
        float offset = vertical ? _offset.Y : _offset.X;
        float max = vertical ? MathF.Max(0, _content.Height - _viewport.Height) : MathF.Max(0, _content.Width - _viewport.Width);
        return forward ? offset < max - 0.01f : offset > 0.01f;
    }

    /// <summary>
    /// Scrolls so that a descendant node is visible, aligned as asked (<see cref="ScrollIntoView"/>,
    /// <see cref="BringIntoView"/>, focus moving onto it); <see cref="RevealOffset"/> computes the offset along an axis.
    /// A scroller whose content is drawn, not nodes, reveals what it draws its own way and does nothing here.
    /// </summary>
    /// <param name="descendant">The node, inside the container.</param>
    /// <param name="alignment">Where to put it.</param>
    protected abstract void RevealCore(Node descendant, ScrollAlignment alignment);

    /// <summary>None: what is in view moves as it scrolls, so a scrolling container has no line for others to align by.</summary>
    protected sealed override TextLine GetFirstLine() => TextLine.None;

    /// <summary>None, as for the first line.</summary>
    protected sealed override TextLine GetLastLine() => TextLine.None;

    // ---- Smooth scrolling ----

    /// <summary>What the running glide has still to move.</summary>
    private Vector4 Remaining => _track.Active
        ? _track.To - _applied
        : _wheel.Active
            ? new Vector4(_wheel.Remaining, 0, 0)
            : Vector4.Zero;

    int ISlottedAnimator.ClockSlot
    {
        get => _clockSlot;
        set => _clockSlot = value;
    }

    /// <summary>Glides by a distance from where the content is now, in place of whatever moves it.</summary>
    private void GlideTo(Vector2 distance, byte asked)
    {
        AnimationClock? clock = Host is { IsShowing: true } host ? host.Clock : null;
        if (distance == Vector2.Zero || clock is null || clock.ReducesMotion)
        {
            StopAnimation();
            if (distance != Vector2.Zero)
                ScrollByCore(distance.X, distance.Y);
            if (asked != 0)
            {
                _edges = _askedEdges = asked;
                LandOnEdges();
            }

            return;
        }

        _wheel.Stop();
        StopFling();
        var target = new Vector4(distance, 0, 0);
        _applied = Vector4.Zero;
        UpdateEdges(target.X, target.Y, asked);
        float length = MathF.Max(MathF.Abs(target.X), MathF.Abs(target.Y));
        _track.StartTween(Vector4.Zero, target, new Motion(SmoothScrollDuration(length), SmoothScrollEasing));
        _clock = clock;
        clock.Add(this);
    }

    private void AnimateWheel(float dx, float dy)
    {
        if (dx == 0 && dy == 0)
            return;
        AnimationClock? clock = Host is { IsShowing: true } host ? host.Clock : null;
        if (clock is null || clock.ReducesMotion)
        {
            ApplyWheel(dx, dy);
            return;
        }

        StopFling();
        if (_track.Active)
        {
            _track.Stop();
            _applied = Vector4.Zero;
        }

        ScrollProfile profile = Host!.Platform.WheelScrollProfile;
        _wheel.Retarget(dx, dy, in profile);
        if (!_wheel.Active)
        {
            _edges = 0;
            return;
        }

        Vector2 remaining = _wheel.Remaining;
        UpdateEdges(remaining.X, remaining.Y, asked: 0);
        _clock = clock;
        clock.Add(this);
    }

    /// <summary>
    /// Whether the container has not been laid out and keeps where it is scrolled to for when it is: an animated scroll
    /// then has nothing shown to glide from, and goes straight there.
    /// </summary>
    private protected virtual bool AwaitsFirstLayout => false;

    /// <summary>
    /// Whether an offset along an axis the container does not scroll is still its to keep: a list that has not been laid
    /// out may yet be told to scroll across.
    /// </summary>
    private protected virtual bool KeepsUnscrolledAxis => false;

    /// <summary>Whether the container has been laid out, and its offset is one that has been shown.</summary>
    internal virtual bool IsLaidOut => _laidOut;

    /// <summary>
    /// Whether the next layout is to put the content somewhere along an axis that the recorded offset does not tell, so
    /// that a glide starting now, a wheel's or an animated scroll's, ends where its distance takes it, not on an edge
    /// near the recorded offset.
    /// </summary>
    private protected virtual bool OffsetIsPending(bool vertical) => false;

    /// <summary>
    /// Gives up an offset that the next layout is to find (<see cref="OffsetIsPending"/>), for an animated scroll to
    /// another one, which glides there from the recorded offset: what was last shown.
    /// </summary>
    private protected virtual void CancelPendingOffset()
    {
    }

    /// <summary>
    /// Where the content is, with what has moved it since the last layout: the recorded offset, for a container that
    /// records every move at once.
    /// </summary>
    private protected virtual Point ReachedOffset => _offset;

    private void UpdateEdges(float remainingX, float remainingY, byte asked)
    {
        _askedEdges = asked;
        if (!KnowsExtents)
        {
            // Where the edge is only layout finds: the glide may end at the one it moves towards (LandOnEdges).
            _edges = (byte)(asked | (remainingX < 0 ? 1 : remainingX > 0 ? 2 : 0) | (remainingY < 0 ? 4 : remainingY > 0 ? 8 : 0));
            return;
        }

        if (OffsetIsPending(vertical: false))
            remainingX = 0;
        if (OffsetIsPending(vertical: true))
            remainingY = 0;

        // A glide that reaches an edge ends on it, not a rounding error off it (deltas add up inexactly, and a move
        // within 0.01 of an edge is not made).
        Point offset = _offset;
        Point max = MaxScrollOffsetUntracked;
        _edges = (byte)((remainingX != 0 && offset.X + remainingX <= 0 ? 1 : 0) |
            (remainingX != 0 && offset.X + remainingX >= max.X ? 2 : 0) |
            (remainingY != 0 && offset.Y + remainingY <= 0 ? 4 : 0) |
            (remainingY != 0 && offset.Y + remainingY >= max.Y ? 8 : 0));
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        bool bouncing = _bouncing && AdvanceBounce(now, reduceMotion);
        if (!_track.Active && !_wheel.Active && !_fling.Active)
            return bouncing;

        bool running;
        Vector2 step;
        bool wheelEnded = false;
        if (_wheel.Active)
        {
            running = _wheel.Advance(now, reduceMotion, out step);
            wheelEnded = !running;
        }
        else if (_fling.Active)
        {
            if (_nested is { Coasting: true } pan)
                return AdvancePan(pan, now, reduceMotion) || _bouncing;
            running = _fling.Advance(now, reduceMotion, out step);
        }
        else
        {
            running = _track.Advance(now, reduceMotion);
            Vector4 delta = _track.Value - _applied;
            _applied = _track.Value;
            step = new Vector2(delta.X, delta.Y);
        }

        if (step.X != 0 || step.Y != 0)
        {
            bool canMove = (step.X != 0 && CanScroll(vertical: false, step.X > 0)) ||
                           (step.Y != 0 && CanScroll(vertical: true, step.Y > 0));
            if (!canMove)
            {
                // A fling carries on past the edge it reaches, where the platform bounces or stretches.
                Vector2 velocity = _fling.Active && OverscrollsOnTouch ? _fling.Velocity : Vector2.Zero;
                // A wheel's glide offers the distance it has still to go, once.
                Vector2 rest = _wheel.Active || wheelEnded ? step + _wheel.Remaining : Vector2.Zero;
                _track.Stop();
                _wheel.Stop();
                _fling.Stop();
                LandOnEdges();
                if (velocity.X != 0 && (!Overflows(vertical: false) || CanScroll(vertical: false, velocity.X > 0)))
                    velocity.X = 0;
                if (velocity.Y != 0 && (!Overflows(vertical: true) || CanScroll(vertical: true, velocity.Y > 0)))
                    velocity.Y = 0;
                ReleasePull(velocity);
                if (rest != Vector2.Zero)
                    OfferWheel(new Point(rest.X, rest.Y), new Point(rest.X, rest.Y));
                return _bouncing; // At the edge: nothing more to glide.
            }

            if (_wheel.Active || wheelEnded)
                ScrollByWheel(step.X, step.Y);
            else
                ScrollByCore(step.X, step.Y);
        }

        if (!running)
            LandOnEdges();
        return running || bouncing;
    }

    /// <summary>
    /// A glide has ended: on the edges it was going to, exactly. Where the content's size is an estimate, the edge the
    /// glide moved towards is its end only if layout has it there, or if it was asked for.
    /// </summary>
    private void LandOnEdges()
    {
        int edges = _edges;
        int asked = _askedEdges;
        _edges = _askedEdges = 0;
        if (edges != 0 && !KnowsExtents)
        {
            for (int bit = 1; bit <= 8; bit <<= 1)
            {
                if ((edges & bit) != 0 && (asked & bit) == 0 && !IsNearEdge(vertical: bit >= 4, forward: (bit & 0b1010) != 0))
                    edges &= ~bit;
            }
        }

        if (edges == 0)
            return;
        Point offset = ReachedOffset;
        Point max = MaxScrollOffsetUntracked;
        float x = (edges & 1) != 0 ? 0 : (edges & 2) != 0 ? max.X : offset.X;
        float y = (edges & 4) != 0 ? 0 : (edges & 8) != 0 ? max.Y : offset.Y;
        if (x != offset.X || y != offset.Y)
            ScrollToCore(new Point(x, y));
    }

    /// <summary>How near an edge a glide that ends counts as having reached it, in logical pixels: what rounding leaves.</summary>
    private protected const float EdgeTolerance = 0.5f;

    /// <summary>Whether the content is within a rounding error of an edge, for content whose size is an estimate.</summary>
    private protected virtual bool IsNearEdge(bool vertical, bool forward)
    {
        Point offset = ReachedOffset;
        Point max = MaxScrollOffsetUntracked;
        float at = vertical ? offset.Y : offset.X;
        return MathF.Abs(forward ? (vertical ? max.Y : max.X) - at : at) <= EdgeTolerance;
    }

    /// <summary>
    /// Stops a glide, a wheel's glide or a fling where it is: a direct scroll, a drag or a gesture takes over, or the
    /// content was replaced.
    /// </summary>
    protected void StopScrollAnimation() => StopAnimation();

    /// <summary>Stops a glide where it is: a direct scroll, a drag or a gesture takes over.</summary>
    private protected void StopAnimation()
    {
        _edges = _askedEdges = 0;
        if (!IsScrollAnimating)
            return;
        _track.Stop();
        _wheel.Stop();
        StopFling();
        if (!_bouncing)
            _clock?.Remove(this);
    }

    /// <summary>
    /// Monotonic cubic Hermite wheel glide with C1 velocity continuity across consecutive same-direction notches,
    /// inverse-delta duration scaling from <see cref="ScrollProfile"/>, and immediate reset on direction reversal.
    /// Zero allocations.
    /// </summary>
    private struct WheelGlide
    {
        private const long Pending = long.MinValue;

        public Vector2 Remaining;
        public bool Active;
        private Vector2 _total;
        private Vector2 _applied;
        private Vector2 _slope;
        private float _duration;
        private long _startTicks;
        private long _lastTickTicks;

        public void Retarget(float dx, float dy, in ScrollProfile profile)
        {
            Vector2 velocity = Vector2.Zero;
            bool continuing = Active && _lastTickTicks != Pending;
            if (continuing && _duration > 0)
            {
                float u = Math.Clamp((_lastTickTicks - _startTicks) / ((float)TimeSpan.TicksPerSecond * _duration), 0f, 1f);
                velocity = new Vector2(
                    (_total.X / _duration) * EvaluateDerivative(_slope.X, u),
                    (_total.Y / _duration) * EvaluateDerivative(_slope.Y, u));
            }

            float targetX = CombineRemaining(Remaining.X, dx, ref velocity.X);
            float targetY = CombineRemaining(Remaining.Y, dy, ref velocity.Y);
            _total = new Vector2(targetX, targetY);
            Remaining = _total;
            _applied = Vector2.Zero;

            float distance = MathF.Max(MathF.Abs(targetX), MathF.Abs(targetY));
            if (distance == 0)
            {
                Stop();
                return;
            }

            _duration = profile.DurationSeconds(distance);
            float launchSlope = Math.Clamp(profile.LaunchSlope, 0f, 3f);
            float minContSlope = Math.Clamp(profile.MinContinuationSlope, 0f, 3f);
            _slope = new Vector2(
                ComputeSlope(targetX, velocity.X, _duration, launchSlope, minContSlope),
                ComputeSlope(targetY, velocity.Y, _duration, launchSlope, minContSlope));

            // Keep time flowing across mid-glide notches instead of pausing for a zero-delta anchor frame.
            _startTicks = continuing ? _lastTickTicks : Pending;
            Active = true;
        }

        public bool Advance(TimeSpan now, bool reduceMotion, out Vector2 delta)
        {
            if (!Active)
            {
                delta = Vector2.Zero;
                return false;
            }

            long ticks = now.Ticks;
            if (_startTicks == Pending)
                _startTicks = ticks;
            _lastTickTicks = ticks;
            double elapsed = (ticks - _startTicks) / (double)TimeSpan.TicksPerSecond;
            bool done = reduceMotion || elapsed >= _duration;
            if (done)
            {
                delta = _total - _applied;
                Stop();
                return false;
            }

            if (elapsed <= 0)
            {
                delta = Vector2.Zero;
                return true;
            }

            float u = (float)(elapsed / _duration);
            var next = new Vector2(
                _total.X * EvaluateValue(_slope.X, u),
                _total.Y * EvaluateValue(_slope.Y, u));
            delta = next - _applied;
            _applied = next;
            Remaining = _total - _applied;
            return true;
        }

        public void Stop()
        {
            Active = false;
            Remaining = Vector2.Zero;
            _total = Vector2.Zero;
            _applied = Vector2.Zero;
            _slope = Vector2.Zero;
            _duration = 0;
            _startTicks = Pending;
            _lastTickTicks = Pending;
        }

        private static float CombineRemaining(float currentRemaining, float inputDelta, ref float currentVelocity)
        {
            if (inputDelta != 0 && currentRemaining != 0 && MathF.Sign(inputDelta) != MathF.Sign(currentRemaining))
            {
                // Direction reversal cancels residual opposite-direction glide immediately.
                currentVelocity = 0;
                return inputDelta;
            }

            return currentRemaining + inputDelta;
        }

        private static float ComputeSlope(float target, float velocity, float duration, float launchSlope, float minContSlope)
        {
            if (target == 0 || velocity == 0 || MathF.Sign(target) != MathF.Sign(velocity))
                return launchSlope;
            return Math.Clamp((velocity * duration) / target, minContSlope, 3f);
        }

        // Monotonic cubic Hermite h(u) = (m - 2)u^3 + (3 - 2m)u^2 + m*u on [0, 1], with 0 <= m <= 3 and h'(1) = 0.
        private static float EvaluateValue(float slope, float u) =>
            (((slope - 2f) * u + (3f - 2f * slope)) * u + slope) * u;

        private static float EvaluateDerivative(float slope, float u) =>
            (3f * (slope - 2f) * u * u) + (2f * (3f - 2f * slope) * u) + slope;
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        IsPanning = false;
        StopAnimation();
        _nested?.Cancel(); // A release callback can detach the viewport before its fling starts.
        if (_bouncing || _pull != Vector2.Zero)
        {
            _clock?.Remove(this);
            EndPull();
        }

        base.OnUnmount();
    }

    /// <summary>The offset as last set, without tracking.</summary>
    internal Point CurrentOffsetUntracked => _offset;

    /// <summary>The viewport as last set, without tracking.</summary>
    internal Size ViewportSizeUntracked => _viewport;

    /// <summary>The content size as last set, without tracking.</summary>
    internal Size ContentSizeUntracked => _content;

    /// <summary>
    /// Adds the horizontal axis to a container created with the vertical one only (a lazy list that scrolls across its
    /// axis): the container then scrolls along both and gains a horizontal bar, appended after its other children.
    /// </summary>
    private protected void AddHorizontalAxis()
    {
        if ((_axes & ScrollAxes.Horizontal) != 0)
            return;
        _axes |= ScrollAxes.Horizontal;
        HorizontalBar = new ScrollBar(this, vertical: false);
        AddChild(HorizontalBar);
    }

    /// <summary>Appends the scroll bars; subclasses call it once, after adding their first content, so that the bars are above it.</summary>
    protected void AddBars()
    {
        if (VerticalBar is not null)
            AddChild(VerticalBar);
        if (HorizontalBar is not null)
            AddChild(HorizontalBar);
    }

    /// <summary>Notes the places of the scrollers in a subtree, for a trial measurement (<see cref="LayoutChild.MeasureTrial"/>).</summary>
    /// <param name="node">The root of the subtree.</param>
    /// <param name="places">What puts each back where it is now, outermost first.</param>
    internal static void HoldPlaces(Node node, ref List<Action>? places)
    {
        if (node is Scroller scroller)
            (places ??= []).Add(scroller.HoldPlace());
        foreach (Node child in node.Children)
            HoldPlaces(child, ref places);
    }

    /// <summary>
    /// Notes the place the content is scrolled to, or is asked to scroll to at the next layout, and returns what puts it
    /// back after a trial measurement has changed it (<see cref="LayoutChild.MeasureTrial"/>). A scroller whose layout
    /// limits its place to the content's length overrides it, and has itself laid out again when the place is put back.
    /// The default notes nothing.
    /// </summary>
    /// <returns>What puts the place back; it is called once, inside the layout that made the trial.</returns>
    protected internal virtual Action HoldPlace() => static () => { };

    /// <summary>
    /// Records the metrics of a layout or a scroll, notifying what reads them (<see cref="ScrollOffset"/>,
    /// <see cref="ViewportSize"/>, <see cref="ContentSize"/>), and moves the thumbs. Bars are laid out again when the
    /// extents change.
    /// </summary>
    /// <param name="offset">How far the content is scrolled: x from the start edge, y from the top.</param>
    /// <param name="viewport">The size of the area the content is seen through.</param>
    /// <param name="content">The size of the content, or an estimate of it.</param>
    protected void SetMetrics(Point offset, Size viewport, Size content)
    {
        _laidOut = true;
        bool extents = viewport != _viewport || content != _content;
        bool moved = offset != _offset && IsMounted;
        Set(ref _offset, offset);
        Set(ref _viewport, viewport);
        Set(ref _content, content);
        if (extents)
        {
            VerticalBar?.InvalidateGeometry();
            HorizontalBar?.InvalidateGeometry();
        }
        else
        {
            VerticalBar?.PlaceThumb();
            HorizontalBar?.PlaceThumb();
        }

        if (moved)
        {
            ShowScrollIndicators();
            Host?.ContentMoved();
        }
    }

    /// <summary>
    /// Shows the scroll bars' indicators for the next two seconds: the content moved, or the pointer moved over the
    /// container (the window calls it then).
    /// </summary>
    internal void ShowScrollIndicators()
    {
        VerticalBar?.ShowIndicator();
        HorizontalBar?.ShowIndicator();
    }

    /// <summary>
    /// The space a bar beside the content takes across its axis (the bar and its margin on both sides), when the
    /// window's setting is <see cref="ScrollBarMode.AlwaysBeside"/> and the container shows that bar; else zero. A
    /// container gives this space to the bar, at the end edge or the bottom, while its content overflows.
    /// </summary>
    /// <param name="bar">The bar, <see cref="VerticalBar"/> or <see cref="HorizontalBar"/>.</param>
    protected float BesideSpace(ScrollBar? bar) =>
        bar is not null && Shows(bar) && Host is { ScrollBars: ScrollBarMode.AlwaysBeside } ? LayoutGrid.Round(bar.Thickness + (2 * bar.Look.EdgeMargin)) : 0;

    // A bar the user cannot drag is not shown: it would be a control that does nothing.
    private bool Shows(ScrollBar bar) => _userScroll && (_barAxes & (bar == VerticalBar ? ScrollAxes.Vertical : ScrollAxes.Horizontal)) != 0;

    /// <summary>
    /// Measures and places the scroll bars over a box of the container's full size, and applies the window's
    /// scroll-bar setting to them. A bar whose space the container keeps (<paramref name="besideVertical"/>,
    /// <paramref name="besideHorizontal"/>) is shown even if the content has come to fit. Call it in every layout, after
    /// <see cref="SetMetrics"/>.
    /// </summary>
    /// <param name="pass">The layout pass.</param>
    /// <param name="box">The container's size, its padding included.</param>
    /// <param name="besideVertical">Whether the container keeps the vertical bar's space beside the content.</param>
    /// <param name="besideHorizontal">Whether it keeps the horizontal bar's space.</param>
    protected void LayoutBars(LayoutPass pass, Size box, bool besideVertical = false, bool besideHorizontal = false)
    {
        bool rtl = pass.RightToLeft;
        bool vertical = VerticalBar is { } shownV && Shows(shownV) && (besideVertical || _content.Height > _viewport.Height + 0.5f);
        bool horizontal = HorizontalBar is { } shownH && Shows(shownH) && (besideHorizontal || _content.Width > _viewport.Width + 0.5f);
        ScrollBarMode mode = Host?.ScrollBars ?? ScrollBarMode.AutoHide;
        float m = (VerticalBar ?? HorizontalBar)?.Look.EdgeMargin ?? 0;
        if (VerticalBar is { } v)
        {
            v.IsVisible = vertical;
            if (vertical)
            {
                float length = MathF.Max(0, box.Height - (2 * m) - (horizontal ? HorizontalBar!.Thickness + m : 0));
                v.Measure(pass, Constraints.Tight(new Size(v.Thickness, length)));
                v.SetPosition(new Point(rtl ? m : box.Width - v.Thickness - m, m));
                v.ApplyMode(mode);
            }
        }

        if (HorizontalBar is { } h)
        {
            h.IsVisible = horizontal;
            if (horizontal)
            {
                float corner = vertical ? VerticalBar!.Thickness + m : 0;
                float length = MathF.Max(0, box.Width - (2 * m) - corner);
                h.Measure(pass, Constraints.Tight(new Size(length, h.Thickness)));
                h.SetPosition(new Point(rtl ? m + corner : m, box.Height - h.Thickness - m));
                h.ApplyMode(mode);
            }
        }
    }

    /// <summary>The scroll position that reveals a span of content along one axis.</summary>
    /// <param name="start">Where the span starts in the content.</param>
    /// <param name="length">Its length.</param>
    /// <param name="offset">The current offset.</param>
    /// <param name="viewport">The viewport's length.</param>
    /// <param name="alignment">Where to put the span.</param>
    protected static float RevealOffset(float start, float length, float offset, float viewport, ScrollAlignment alignment) => alignment switch
    {
        ScrollAlignment.Start => start,
        ScrollAlignment.End => start + length - viewport,
        ScrollAlignment.Center => start + (length / 2) - (viewport / 2),
        _ when start < offset || length > viewport => start,
        _ when start + length > offset + viewport => start + length - viewport,
        _ => offset,
    };

    private float Restrict(float value, ScrollAxes axis) => (_axes & axis) != 0 || KeepsUnscrolledAxis ? value : (axis == ScrollAxes.Horizontal ? ReachedOffset.X : ReachedOffset.Y);

    // ---- Events ----

    /// <summary>Whether a wheel turned with these modifiers asks for a zoom: Control or Meta, without Alt.</summary>
    internal static bool IsZoomChord(KeyModifiers modifiers) =>
        (modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0 && (modifiers & KeyModifiers.Alt) == 0;

    /// <summary>Allows a zooming subclass to handle wheel zoom input before scrolling.</summary>
    private protected virtual bool HandleZoomScroll(ScrollEventArgs e) => false;

    /// <summary>Allows a zooming subclass to handle keyboard zoom shortcuts before scroll navigation keys.</summary>
    private protected virtual bool HandleZoomKey(KeyEventArgs e) => false;

    private void OnScrollEvent(ScrollEventArgs e)
    {
        if (HandleZoomScroll(e) || IsZoomChord(e.Modifiers))
            return; // A wheel turned with Control or Meta asks for a zoom, never for a scroll: it bubbles to whoever zooms.
        if (!_userScroll)
            return; // Left to the containers around, as if this one were not there.
        float dx = e.DeltaX;
        float dy = e.DeltaY;
        bool shifted = (e.Modifiers & KeyModifiers.Shift) != 0;
        if (dx == 0 && dy != 0 && shifted && (_axes & ScrollAxes.Horizontal) != 0 && !e.IsPrecise)
        {
            dx = dy;
            dy = 0;
        }

        // An event nearer the axis the container does not scroll is left whole to one around it that scrolls there; with
        // none, the container takes its own part. Source: Compose Foundation 1.12.0, Scrollable.kt,
        // toSingleAxisDeltaFromAngle, for the angle: vertical from VerticalAxisThresholdAngle (45 degrees) on.
        bool vertical = MathF.Abs(dy) >= MathF.Abs(dx);
        bool across = (_axes & (vertical ? ScrollAxes.Vertical : ScrollAxes.Horizontal)) == 0 && IsInsideOverflow(vertical);
        if (across || (_axes & ScrollAxes.Horizontal) == 0)
            dx = 0;
        if (across || (_axes & ScrollAxes.Vertical) == 0)
            dy = 0;

        if (IsRightToLeft)
            dx = -dx;

        bool gesture = e.Phase != ScrollPhase.None || e.IsMomentum;
        WindowHost? host = Host; // Each window has its own gesture: two platforms' users may scroll at once.
        if (gesture && host is not null)
        {
            if (!e.IsMomentum && e.Phase is ScrollPhase.MayBegin or ScrollPhase.Began)
                host.LatchedScroller = null; // A new gesture: whoever moves first takes it.

            Scroller? latched = host.LatchedScroller;
            if (latched is not null && latched.IsMounted && latched.IsAncestorOrSelf(e.Target))
            {
                if (latched != this)
                    return; // Let it bubble to the latched container.
                ApplyWheel(dx, dy);
                e.Handled = true;
                if (e.Phase == ScrollPhase.Cancelled || (e.IsMomentum && e.Phase == ScrollPhase.Ended))
                {
                    host.LatchedScroller = null;
                }
                else if (e.Phase == ScrollPhase.Ended && host.Platform.FlingsScrollGestures)
                {
                    // The system sends no momentum after the fingers lift: the container that scrolled carries on from
                    // the speed they left at, as it does after a finger's drag on a touch screen.
                    host.LatchedScroller = null;
                    Point velocity = e.Velocity;
                    if (Flings(velocity))
                        StartTouchFling(velocity.X, velocity.Y);
                }

                return;
            }
        }

        if (gesture)
            StopAnimation(); // Fingers on the trackpad take over from a glide.
        bool smooth = !e.IsPrecise && !gesture;
        if (smooth)
        {
            // Wheel notches glide; they add up with the distance still to go, so the edge test includes it. An animated
            // scroll from code ends where the first notch finds it.
            Vector4 remaining = Remaining;
            if (!CanMoveFrom(remaining, dx, dy) && !(_track.Active && CanMove(dx, dy)))
            {
                // At the edge, with no glide still heading there, the connections around may use the notch.
                if (remaining.X == 0 && remaining.Y == 0 && OfferWheelAtEdge(dx, dy))
                    e.Handled = true;
                return;
            }

            AnimateWheel(dx, dy);
            e.Handled = true;
            return;
        }

        bool moves = CanMove(dx, dy);
        // At the edge the connections around may use the delta; if they do, the event is theirs, and a gesture stays here.
        if (!moves && !OfferWheelAtEdge(dx, dy))
            return;
        if (gesture && e.Phase != ScrollPhase.MayBegin && host is not null)
            host.LatchedScroller = this;
        if (moves)
            ApplyWheel(dx, dy);
        e.Handled = true;
    }

    /// <summary>Whether a container around this one scrolls along an axis and its content overflows it there.</summary>
    private bool IsInsideOverflow(bool vertical)
    {
        for (Node? node = Parent; node is not null; node = node.Parent)
        {
            if (node is Scroller { _userScroll: true } outer && (outer._axes & (vertical ? ScrollAxes.Vertical : ScrollAxes.Horizontal)) != 0 &&
                outer.Overflows(vertical))
                return true;
        }

        return false;
    }

    /// <summary>Whether a wheel delta can move the container, counting what a glide in progress has still to move.</summary>
    private bool CanMoveFrom(Vector4 remaining, float dx, float dy)
    {
        if (remaining.X == 0 && remaining.Y == 0)
            return CanMove(dx, dy);

        // Moving with the glide: possible if the glide's end is short of the edge, which only a container that knows
        // its extents can tell; a lazy list keeps gliding and stops at the edge.
        bool sameX = dx == 0 || MathF.Sign(dx) == MathF.Sign(remaining.X) || remaining.X == 0;
        bool sameY = dy == 0 || MathF.Sign(dy) == MathF.Sign(remaining.Y) || remaining.Y == 0;
        if (!sameX || !sameY)
            return true; // Reversing a glide always moves.
        Point max = MaxScrollOffsetUntracked;
        float endX = _offset.X + remaining.X;
        float endY = _offset.Y + remaining.Y;
        return (dx != 0 && (dx > 0 ? endX < max.X - 0.01f : endX > 0.01f)) || (dy != 0 && (dy > 0 ? endY < max.Y - 0.01f : endY > 0.01f)) ||
               !KnowsExtents;
    }

    /// <summary>
    /// Whether the recorded content size is exact, so that a glide's end can be tested against the edges; false for
    /// content whose size is an estimate (a lazy list), whose glides run until <see cref="CanScroll"/> stops them.
    /// </summary>
    protected virtual bool KnowsExtents => true;

    private Point MaxScrollOffsetUntracked => new(MathF.Max(0, _content.Width - _viewport.Width), MathF.Max(0, _content.Height - _viewport.Height));

    private void OnKeyEvent(KeyEventArgs e)
    {
        if (HandleZoomKey(e) || !_userScroll)
            return;
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;

        bool vertical = (_axes & ScrollAxes.Vertical) != 0;
        bool rtl = IsRightToLeft;
        float page = (vertical ? _viewport.Height : _viewport.Width) * PageFraction;
        float dx = 0;
        float dy = 0;
        Key key = e.Key;
        switch (key.Named)
        {
            case NamedKey.ArrowDown:
                dy = LineStep;
                break;
            case NamedKey.ArrowUp:
                dy = -LineStep;
                break;
            case NamedKey.ArrowRight:
                dx = rtl ? -LineStep : LineStep;
                break;
            case NamedKey.ArrowLeft:
                dx = rtl ? LineStep : -LineStep;
                break;
            case NamedKey.PageDown:
                Along(vertical, page, ref dx, ref dy);
                break;
            case NamedKey.PageUp:
                Along(vertical, -page, ref dx, ref dy);
                break;
            case NamedKey.Home:
            case NamedKey.End:
            {
                bool end = key.Named == NamedKey.End;
                if (!CanScroll(vertical, end))
                    return;
                if (vertical)
                    ScrollTo(ReachedOffset.X, end ? float.PositiveInfinity : 0);
                else
                    ScrollTo(end ? float.PositiveInfinity : 0, ReachedOffset.Y);
                e.Handled = true;
                return;
            }

            default:
                if (key == Key.Space)
                {
                    Along(vertical, (e.Modifiers & KeyModifiers.Shift) != 0 ? -page : page, ref dx, ref dy);
                    break;
                }

                return;
        }

        if ((_axes & ScrollAxes.Horizontal) == 0)
            dx = 0;
        if ((_axes & ScrollAxes.Vertical) == 0)
            dy = 0;
        if (!CanMove(dx, dy))
            return;
        Apply(dx, dy);
        e.Handled = true;
    }

    private static void Along(bool vertical, float amount, ref float dx, ref float dy)
    {
        if (vertical)
            dy = amount;
        else
            dx = amount;
    }

    private bool CanMove(float dx, float dy) =>
        (dx != 0 && CanScroll(vertical: false, dx > 0)) || (dy != 0 && CanScroll(vertical: true, dy > 0));

    private void Apply(float dx, float dy)
    {
        StopAnimation();
        if (dx != 0 || dy != 0)
            ScrollByCore(dx, dy);
    }

    private void AdjustTouchDelta(ref float dx, ref float dy)
    {
        if ((_axes & ScrollAxes.Horizontal) == 0)
            dx = 0;
        if ((_axes & ScrollAxes.Vertical) == 0)
            dy = 0;
        if (IsRightToLeft)
            dx = -dx;
    }

    // Its animations (a fling, a smooth wheel scroll, an animated reveal) move the content fast: the display's full rate.
    FrameRateCategory IFrameRateHint.FrameRateCategory => FrameRateCategory.High;

    float IFrameRateHint.FramesPerSecond => 0;

    internal bool CanScrollTouch(float scrollDx, float scrollDy, bool requirePrimaryAxis)
    {
        float rawDx = scrollDx;
        float rawDy = scrollDy;
        AdjustTouchDelta(ref scrollDx, ref scrollDy);
        if (requirePrimaryAxis && (_axes & ScrollAxes.Both) != ScrollAxes.Both)
        {
            bool horizontalOnly = (_axes & ScrollAxes.Horizontal) != 0;
            if (horizontalOnly ? MathF.Abs(rawDx) < MathF.Abs(rawDy) : MathF.Abs(rawDy) < MathF.Abs(rawDx))
                return false;
        }

        return CanMove(scrollDx, scrollDy);
    }

    internal void ApplyTouchDrag(float scrollDx, float scrollDy)
    {
        AdjustTouchDelta(ref scrollDx, ref scrollDy);
        Apply(scrollDx, scrollDy);
    }

    internal void StartTouchFling(float velocityX, float velocityY)
    {
        AdjustTouchDelta(ref velocityX, ref velocityY);
        if (_pull != Vector2.Zero)
        {
            if (OverscrollMode != TouchOverscroll.Stretch)
            {
                // Pulled past an edge: the content bounces back from how fast it was shown moving as the finger lifted.
                ReleasePull(new Vector2(
                    _pull.X != 0 ? ResistedSpeed(_pull.X, velocityX, _viewport.Width) : 0,
                    _pull.Y != 0 ? ResistedSpeed(_pull.Y, velocityY, _viewport.Height) : 0));
                return;
            }

            // Source: AOSP ScrollView.java, flingWithNestedDispatch: a fling into the edge the content is stretched past
            // stretches it further (EdgeEffect.onAbsorb); one away from it lets the stretch go and moves the content.
            Vector2 into = new(
                _pull.X != 0 && MathF.Sign(velocityX) == MathF.Sign(_pull.X) ? velocityX : 0,
                _pull.Y != 0 && MathF.Sign(velocityY) == MathF.Sign(_pull.Y) ? velocityY : 0);
            ReleasePull(into);
            if (into != Vector2.Zero)
                return;
        }

        if (velocityX != 0 && !CanScroll(vertical: false, velocityX > 0))
            velocityX = 0;
        if (velocityY != 0 && !CanScroll(vertical: true, velocityY > 0))
            velocityY = 0;
        if (velocityX == 0 && velocityY == 0)
            return;
        AnimationClock? clock = Host is { IsShowing: true } host ? host.Clock : null;
        if (clock is null || clock.ReducesMotion)
            return;
        StopAnimation();
        _fling.Start(velocityX, velocityY, clock.Now.Ticks);
        if (!_fling.Active)
            return;
        _clock = clock;
        clock.Add(this);
    }

    internal void StopTouchAnimation() => StopAnimation();

    /// <summary>Exponential deceleration inertial fling after a touch drag lifts. Zero allocations.</summary>
    internal struct TouchFling
    {
        private const float Deceleration = 4.2f;
        private const float StopSpeed = 10f;

        public bool Active;
        private Vector2 _velocity;
        private Vector2 _total;
        private Vector2 _applied;
        private long _startTicks;
        private float _decay;

        /// <summary>How fast it goes now, as of the last step.</summary>
        public readonly Vector2 Velocity => _velocity * _decay;

        public void Start(float vx, float vy, long nowTicks)
        {
            float speedSq = (vx * vx) + (vy * vy);
            if (speedSq < StopSpeed * StopSpeed)
            {
                Stop();
                return;
            }

            Active = true;
            _decay = 1;
            _velocity = new Vector2(vx, vy);
            _total = _velocity / Deceleration;
            _applied = Vector2.Zero;
            _startTicks = nowTicks;
        }

        public bool Advance(TimeSpan now, bool reduceMotion, out Vector2 delta)
        {
            if (!Active || reduceMotion)
            {
                Stop();
                delta = Vector2.Zero;
                return false;
            }

            double elapsed = (now.Ticks - _startTicks) / (double)TimeSpan.TicksPerSecond;
            if (elapsed <= 0)
            {
                delta = Vector2.Zero;
                return true;
            }

            float decay = MathF.Exp(-Deceleration * (float)elapsed);
            _decay = decay;
            bool done = (_velocity.LengthSquared() * decay * decay) <= StopSpeed * StopSpeed;
            Vector2 next = _total * (1f - decay);
            delta = next - _applied;
            _applied = next;
            if (done)
                Stop();
            return !done;
        }

        // A two-axis fling can reach one edge before the other. The remaining distance and
        // speed have the same exponential decay, so each unused pixel represents Deceleration
        // pixels per second at the instant the edge was reached.
        public float StopAxis(bool vertical, float unused)
        {
            float speed = (vertical ? Velocity.Y : Velocity.X) + (unused * Deceleration);
            if (vertical)
                _velocity.Y = _total.Y = _applied.Y = 0;
            else
                _velocity.X = _total.X = _applied.X = 0;
            if (_velocity == Vector2.Zero)
                Stop();
            return speed;
        }

        public void Stop()
        {
            Active = false;
            _velocity = Vector2.Zero;
            _total = Vector2.Zero;
            _applied = Vector2.Zero;
            _startTicks = 0;
        }
    }
}
