using Fuju.Animation;

namespace Fuju.Editing;

/// <summary>
/// Scrolling while a drag that selects is held beyond the edge of a scrolling container, as text views and browsers
/// scroll a selection: the container moves on each frame, the faster the further beyond its edge the pointer is, while
/// the pointer stays still, and the owner extends its selection to the content that comes under the edge.
/// </summary>
/// <remarks>
/// <para>
/// The node that selects owns one. While a drag that selects goes on, it passes each pointer position to
/// <see cref="Track"/> and selects to the point it returns; after each frame that scrolls, the scroller calls the
/// owner's follow callback with the point just inside the edge, for the same. It calls <see cref="Stop"/> when the drag
/// ends or is cancelled. A selection area, the text views of a page and an editor outside the core all scroll this way.
/// </para>
/// <para>
/// The container is the innermost <see cref="Scroller"/> around the node (the node itself, if it is one) that the
/// pointer is beyond and that can move that way, so an editor that is its own scroller
/// (<see cref="Scroller"/>'s protected hooks) scrolls itself, and one inside a page scrolls the page. It runs on the
/// node's window's clock and its frames allocate nothing.
/// </para>
/// </remarks>
public sealed class EdgeScroller : ISlottedAnimator
{
    private readonly Node _node;
    private readonly Action<Point> _follow;
    private Node? _from;
    private Point _pointer;
    private Scroller? _target;
    private float _velocityX, _velocityY;
    private AnimationClock? _clock;
    private long _last = -1;

    /// <summary>Creates the edge scrolling of a node that selects by dragging.</summary>
    /// <param name="node">The node that selects: the scrolling containers looked for are it and those around it.</param>
    /// <param name="follow">
    /// Called after each frame that scrolls, with the point (in window coordinates) just inside the edge the pointer is
    /// beyond: the owner extends its selection to what is there now.
    /// </param>
    public EdgeScroller(Node node, Action<Point> follow)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(follow);
        _node = node;
        _follow = follow;
    }

    int ISlottedAnimator.ClockSlot { get; set; } = -1;

    /// <summary>Whether a container is being scrolled because the pointer is held beyond its edge.</summary>
    public bool IsScrolling => ((ISlottedAnimator)this).ClockSlot >= 0;

    /// <summary>
    /// Follows the pointer of a drag that selects: starts scrolling when it is beyond the edge of a container that can
    /// move that way, and stops when it is back inside.
    /// </summary>
    /// <param name="window">The pointer's position, in window coordinates.</param>
    /// <param name="from">
    /// Where to look for the containers from, if not the node: the part of the node's content the drag started in, when
    /// that has scrolling containers of its own.
    /// </param>
    /// <returns>
    /// Where to select to: the position itself, or, while a container scrolls, the point just inside its edge.
    /// </returns>
    public Point Track(Point window, Node? from = null)
    {
        _pointer = window;
        _from = from;
        Point point = Find(window);
        if (_target is not null && !IsScrolling && _node.Host is { } host)
        {
            _clock = host.Clock;
            _last = -1;
            _clock.Add(this);
        }

        return point;
    }

    /// <summary>Stops scrolling: the drag ended or was cancelled.</summary>
    public void Stop()
    {
        _target = null;
        _from = null;
        _clock?.Remove(this);
        _last = -1;
    }

    /// <summary>
    /// Finds the innermost scrolling container that the pointer is held beyond and that can move that way, and how fast
    /// it scrolls; returns the point inside its edge that the selection follows meanwhile.
    /// </summary>
    private Point Find(Point window)
    {
        _target = null;
        _velocityX = _velocityY = 0;
        for (Node? n = _from ?? _node; n is not null; n = n.Parent)
        {
            if (n is not Scroller scroller || !scroller.IsEffectivelyVisible)
                continue;
            Rect box = scroller.BoundsInWindow;
            if (box.Width <= 0 || box.Height <= 0)
                continue;
            float dy = window.Y < box.Y ? window.Y - box.Y : window.Y > box.Bottom ? window.Y - box.Bottom : 0;
            float dx = window.X < box.X ? window.X - box.X : window.X > box.Right ? window.X - box.Right : 0;
            Point offset = scroller.CurrentOffsetUntracked;
            Size viewport = scroller.ViewportSizeUntracked, content = scroller.ContentSizeUntracked;
            bool vertical = dy != 0 && (scroller.Axes & ScrollAxes.Vertical) != 0 &&
                (dy > 0 ? offset.Y < content.Height - viewport.Height - 0.01f : offset.Y > 0.01f);
            bool towardsEnd = (dx > 0) != scroller.IsRightToLeft; // The end edge is on the left in mirrored layout.
            bool horizontal = dx != 0 && (scroller.Axes & ScrollAxes.Horizontal) != 0 &&
                (towardsEnd ? offset.X < content.Width - viewport.Width - 0.01f : offset.X > 0.01f);
            if (!vertical && !horizontal)
                continue;
            _target = scroller;
            if (vertical)
            {
                _velocityY = MathF.Sign(dy) * Speed(dy);
                window = new Point(window.X, dy > 0 ? box.Bottom - 1 : box.Y + 1);
            }

            if (horizontal)
            {
                _velocityX = (towardsEnd ? 1 : -1) * Speed(dx);
                window = new Point(dx > 0 ? box.Right - 1 : box.X + 1, window.Y);
            }

            break;
        }

        return window;
    }

    // Ours: the further beyond the edge, the faster, as browsers scroll a selection: 15 logical pixels per second for
    // each pixel beyond, at most 1500 (100 pixels beyond).
    private static float Speed(float beyond) => MathF.Min(MathF.Abs(beyond), 100) * 15;

    /// <summary>One frame of scrolling at the edge: scrolls and lets the owner follow the content that came under the pointer.</summary>
    private bool Step(float seconds)
    {
        if (_node.Host is null)
            return false;
        Point point = Find(_pointer);
        if (_target is not { } scroller)
            return false;
        scroller.ScrollBy(_velocityX * seconds, _velocityY * seconds);
        _follow(point);
        return true;
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        if (_last < 0)
        {
            _last = now.Ticks; // Scrolling starts from the first frame's time.
            return _target is not null;
        }

        float seconds = (now.Ticks - _last) / (float)TimeSpan.TicksPerSecond;
        _last = now.Ticks;
        if (Step(seconds))
            return true;
        _last = -1;
        return false;
    }
}
