using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

/// <summary>Whether a <see cref="ScrollViewNode"/> lets the user zoom its content in and out.</summary>
public enum ScrollZoomMode : byte
{
    /// <summary>Zooming is disabled; content stays at scale 1 (or the explicit <see cref="ScrollViewNode.ZoomFactor"/>).</summary>
    Disabled,

    /// <summary>The user can zoom by pinching with two fingers or on a trackpad, with <c>Ctrl</c>/<c>Cmd</c> + scroll wheel and <c>Ctrl</c>/<c>Cmd</c> + <c>+</c>/<c>-</c>/<c>0</c>.</summary>
    Enabled,
}

/// <summary>
/// A scrolling container: shows its content through a viewport, clipped to its bounds, and scrolls it
/// vertically, horizontally or both. Created with <c>UI.ScrollView(content)</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Layout.</b> The content is measured unbounded along the scrolling axes and with the container's
/// constraints across them; the container takes the content's size clamped to its own constraints,
/// so it scrolls only where its size is limited (give it <c>.Grow()</c> in a column, a fixed height,
/// or put it where the space is bounded). The padding surrounds the viewport and scrolls with the
/// content, as the content's own margin would. A horizontal offset of zero shows the content's start
/// edge, which is its right edge in right-to-left layout. Where the window's setting puts the scroll bars beside
/// the content (<see cref="ScrollBarMode.AlwaysBeside"/>), a bar the content needs takes its space from
/// the viewport.
/// </para>
/// <para>
/// <b>Zooming.</b> When <see cref="ZoomMode"/> is <see cref="ScrollZoomMode.Enabled"/>, two fingers pinching zoom about the point between them and pan as it moves, and holding the primary modifier
/// (<c>Ctrl</c> on Windows and Linux, <c>Cmd</c> or <c>Ctrl</c> on macOS) with the scroll wheel or pressing <c>+</c>,
/// <c>-</c> or <c>0</c> scales the content smoothly within <see cref="MinZoomFactor"/>..<see cref="MaxZoomFactor"/>
/// while keeping the focal point steady and keeping scroll bars unscaled.
/// </para>
/// <para>
/// <b>Invalidation.</b> Scrolling changes no size: it moves the content and the thumbs and repaints,
/// without laying anything out. A change inside the content lays out the content and this node as
/// any change does; the offset is then clamped to the new extents. Wheel, trackpad, keyboard and
/// scroll bar handling are described on <see cref="Scroller"/>.
/// </para>
/// </remarks>
public sealed class ScrollViewNode : Scroller, IPinchTarget
{
    private readonly Node _content;
    private Edges _padding;
    private Node? _pendingReveal;
    private ScrollAlignment _pendingAlignment;
    private Point _firstOffset; // Where to scroll to at the first layout; not clamped, as the content's size is not known.
    private bool _laidOut;
    private ScrollZoomMode _zoomMode = ScrollZoomMode.Disabled;
    private float _minZoom = 0.1f;
    private float _maxZoom = 10f;
    private float _zoomFactor = 1f;

    internal ScrollViewNode(Node content, ScrollAxes axes)
        : base(axes)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (axes == ScrollAxes.None)
            throw new ArgumentException("A scrolling container needs at least one axis.", nameof(axes));
        if (content.IsFragment)
        {
            var wrapper = new StackLayout();
            wrapper.Add(content);
            content = wrapper;
        }

        _content = content;
        AddChild(content);
        AddBars();
    }

    /// <summary>The content being scrolled.</summary>
    public Node Content => _content;

    /// <summary>Whether interactive zooming (two fingers, the wheel, the keyboard, a trackpad's pinch) is enabled.</summary>
    public ScrollZoomMode ZoomMode
    {
        get => _zoomMode;
        set
        {
            _zoomMode = value;
            if (value == ScrollZoomMode.Enabled)
                PinchRecognizer.Install();
        }
    }

    /// <summary>The smallest allowed <see cref="ZoomFactor"/>; must be positive.</summary>
    public float MinZoomFactor
    {
        get => _minZoom;
        set
        {
            if (!(value > 0 && float.IsFinite(value)))
                throw new ArgumentOutOfRangeException(nameof(value), "MinZoomFactor must be positive and finite.");
            _minZoom = value;
            if (_maxZoom < value)
                _maxZoom = value;
            if (_zoomFactor < value)
                ZoomFactor = value;
        }
    }

    /// <summary>The largest allowed <see cref="ZoomFactor"/>; at least <see cref="MinZoomFactor"/>.</summary>
    public float MaxZoomFactor
    {
        get => _maxZoom;
        set
        {
            if (!(value >= _minZoom && float.IsFinite(value)))
                throw new ArgumentOutOfRangeException(nameof(value), "MaxZoomFactor must be at least MinZoomFactor and finite.");
            _maxZoom = value;
            if (_zoomFactor > value)
                ZoomFactor = value;
        }
    }

    /// <summary>The scale factor applied to <see cref="Content"/>, clamped to <see cref="MinZoomFactor"/>..<see cref="MaxZoomFactor"/>; tracked.</summary>
    public float ZoomFactor
    {
        get => Get(ref _zoomFactor);
        set
        {
            if (!float.IsFinite(value))
                return;
            float clamped = Math.Clamp(value, _minZoom, _maxZoom);
            float old = _zoomFactor;
            if (MathF.Abs(clamped - old) < 1e-5f)
                return;
            Set(ref _zoomFactor, clamped);
            ApplyZoomLayout(old, clamped, focalPoint: null);
        }
    }

    /// <summary>Called when <see cref="ZoomFactor"/> changes.</summary>
    public Action<float>? OnZoomChanged { get; set; }

    /// <summary>
    /// Sets <see cref="ZoomFactor"/> clamped to <see cref="MinZoomFactor"/>..<see cref="MaxZoomFactor"/>, keeping the
    /// content under <paramref name="focalPoint"/> (in viewport coordinates, or the viewport centre when
    /// <see langword="null"/>) stationary.
    /// </summary>
    public void ChangeZoom(float factor, Point? focalPoint = null)
    {
        if (!float.IsFinite(factor))
            return;
        float clamped = Math.Clamp(factor, _minZoom, _maxZoom);
        float old = _zoomFactor;
        if (MathF.Abs(clamped - old) < 1e-5f)
            return;
        Set(ref _zoomFactor, clamped);
        ApplyZoomLayout(old, clamped, focalPoint);
    }

    private void ApplyZoomLayout(float oldZoom, float newZoom, Point? focalPoint)
    {
        Size viewport = ViewportSizeUntracked;
        Size scaled = ScaledSize(_content.Size, newZoom);
        Point oldOffset = CurrentOffsetUntracked;
        Point focal = focalPoint ?? new Point(viewport.Width / 2, viewport.Height / 2);
        bool rtl = IsRightToLeft;
        float ratio = newZoom / oldZoom;
        float startX = rtl ? viewport.Width - focal.X : focal.X;
        float newX = ((oldOffset.X + startX) * ratio) - startX;
        float newY = ((oldOffset.Y + focal.Y) * ratio) - focal.Y;

        StopAnimation();
        Point clampedOffset = Clamp(new Point(
            (Axes & ScrollAxes.Horizontal) != 0 ? newX : oldOffset.X,
            (Axes & ScrollAxes.Vertical) != 0 ? newY : oldOffset.Y), viewport, scaled);
        SetMetrics(clampedOffset, viewport, scaled);
        PlaceContent(rtl);
        InvalidateLayout();
        InvalidatePaint();
        OnZoomChanged?.Invoke(newZoom);
    }

    /// <summary>Resets <see cref="ZoomFactor"/> to <c>1</c>.</summary>
    public void ResetZoom() => ChangeZoom(1f);

    private Size ScaledSize(Size contentSize) => ScaledSize(contentSize, _zoomFactor);

    // A zoomed extent is rounded up to the device pixel grid, as a content size is, so that the furthest offset leaves the
    // content's end on a device pixel.
    private Size ScaledSize(Size contentSize, float zoom) => zoom == 1f
        ? contentSize
        : LayoutGrid.RoundUp(new Size(contentSize.Width * zoom, contentSize.Height * zoom));

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        bool horizontal = (Axes & ScrollAxes.Horizontal) != 0;
        bool vertical = (Axes & ScrollAxes.Vertical) != 0;

        // Bars beside the content (ScrollBarMode.AlwaysBeside) take their space from the viewport, but only while
        // the content overflows: measure without them, and again with each bar the result needs. A bar once given
        // space in a pass keeps it, so a bar that makes the content fit (or not) cannot flip back and forth.
        float spaceV = BesideSpace(VerticalBar);
        float spaceH = BesideSpace(HorizontalBar);
        bool besideV = false, besideH = false;
        Size content, scaled, viewport;
        while (true)
        {
            float rv = besideV ? spaceV : 0, rh = besideH ? spaceH : 0;
            var contentConstraints = new Constraints(
                horizontal ? 0 : MathF.Max(0, constraints.MinWidth - rv),
                horizontal ? float.PositiveInfinity : MathF.Max(0, constraints.MaxWidth - rv),
                vertical ? 0 : MathF.Max(0, constraints.MinHeight - rh),
                vertical ? float.PositiveInfinity : MathF.Max(0, constraints.MaxHeight - rh));
            content = _content.IsVisible ? _content.Measure(pass, contentConstraints) : default;
            scaled = ScaledSize(content);
            Size outer = constraints.Constrain(new Size(scaled.Width + rv, scaled.Height + rh));
            viewport = new Size(MathF.Max(0, outer.Width - rv), MathF.Max(0, outer.Height - rh));
            bool needV = spaceV > 0 && !besideV && scaled.Height > viewport.Height + 0.5f;
            bool needH = spaceH > 0 && !besideH && scaled.Width > viewport.Width + 0.5f;
            if (!needV && !needH)
                break;
            besideV |= needV;
            besideH |= needH;
            pass.AllowRemeasure();
        }

        // The kept space is padding at the end edge (the left in right-to-left layout) and the bottom.
        float keptV = besideV ? spaceV : 0, keptH = besideH ? spaceH : 0;
        _padding = pass.RightToLeft
            ? padding with { Left = padding.Left + keptV, Bottom = padding.Bottom + keptH }
            : padding with { Right = padding.Right + keptV, Bottom = padding.Bottom + keptH };

        Point offset = Clamp(_laidOut ? CurrentOffsetUntracked : _firstOffset, viewport, scaled);
        _laidOut = true;
        SetMetrics(offset, viewport, scaled);
        PlaceContent(pass.RightToLeft);
        LayoutBars(pass, new Size(viewport.Width + _padding.Horizontal, viewport.Height + _padding.Vertical), besideV, besideH);

        if (_pendingReveal is { } pending)
        {
            _pendingReveal = null;
            if (pending.IsMounted && IsAncestorOrSelf(pending))
                Reveal(pending, _pendingAlignment, pass.RightToLeft);
        }

        return new Size(viewport.Width + keptV, viewport.Height + keptH);
    }

    /// <inheritdoc/>
    protected internal override Action HoldPlace()
    {
        (Point offset, bool laidOut, Node? reveal) = (CurrentOffsetUntracked, _laidOut, _pendingReveal);
        return () =>
        {
            if (offset == CurrentOffsetUntracked && laidOut == _laidOut && reveal == _pendingReveal)
                return;
            _laidOut = laidOut;
            _pendingReveal = reveal;
            SetMetrics(offset, ViewportSizeUntracked, ContentSizeUntracked);
            InvalidateLayout();
        };
    }

    /// <summary>Whether the node has been laid out, and its offset is one that has been shown.</summary>
    internal override bool IsLaidOut => _laidOut;

    private protected override bool AwaitsFirstLayout => !_laidOut;

    /// <inheritdoc/>
    protected sealed override void ScrollByCore(float dx, float dy)
    {
        Point offset = _laidOut ? CurrentOffsetUntracked : _firstOffset;
        ScrollToCore(new Point(offset.X + dx, offset.Y + dy));
    }

    /// <inheritdoc/>
    protected sealed override void ScrollToCore(Point offset)
    {
        if (!_laidOut)
        {
            _firstOffset = offset;
            _pendingReveal = null; // The last call wins.
            return;
        }

        Size viewport = ViewportSizeUntracked;
        Size content = ContentSizeUntracked;
        offset = Clamp(offset, viewport, content);
        if (offset == CurrentOffsetUntracked)
            return;
        SetMetrics(offset, viewport, content);
        PlaceContent(IsRightToLeft);
        InvalidatePaint();
    }

    /// <inheritdoc/>
    protected sealed override void RevealCore(Node descendant, ScrollAlignment alignment)
    {
        if (NeedsLayout || IsLayoutPending(descendant))
        {
            _pendingReveal = descendant;
            _pendingAlignment = alignment;
            InvalidateLayout();
            return;
        }

        Reveal(descendant, alignment, IsRightToLeft);
    }

    private void Reveal(Node descendant, ScrollAlignment alignment, bool rtl)
    {
        // The descendant's rectangle in the content's coordinates, scaled and made start-relative horizontally.
        Rect bounds = descendant == _content ? new Rect(0, 0, _content.Size.Width, _content.Size.Height) : descendant.SettledBoundsIn(_content);
        float zoom = _zoomFactor;
        float sx = bounds.X * zoom;
        float sy = bounds.Y * zoom;
        float sw = bounds.Width * zoom;
        float sh = bounds.Height * zoom;
        Size content = ContentSizeUntracked;
        Size viewport = ViewportSizeUntracked;
        float start = rtl ? content.Width - sx - sw : sx;
        Point offset = CurrentOffsetUntracked;
        ScrollTo(
            RevealOffset(start, sw, offset.X, viewport.Width, alignment),
            RevealOffset(sy, sh, offset.Y, viewport.Height, alignment));
    }

    internal override float ScaleOfChild(Node child) => ReferenceEquals(child, _content) ? _zoomFactor : 1f;

    private bool IsLayoutPending(Node descendant)
    {
        for (Node? node = descendant; node is not null && node != this; node = node.Parent)
        {
            if (node.NeedsLayout)
                return true;
        }

        return false;
    }

    private void PlaceContent(bool rtl)
    {
        Point offset = CurrentOffsetUntracked;
        Size viewport = ViewportSizeUntracked;
        Size scaled = ScaledSize(_content.Size);
        float x = rtl ? viewport.Width - scaled.Width + offset.X : -offset.X;
        _content.SetPosition(new Point(_padding.Left + x, _padding.Top - offset.Y));
    }

    private static Point Clamp(Point offset, Size viewport, Size content) => new(
        Math.Clamp(offset.X, 0, MathF.Max(0, content.Width - viewport.Width)),
        Math.Clamp(offset.Y, 0, MathF.Max(0, content.Height - viewport.Height)));

    /// <inheritdoc/>
    protected internal override void PaintChildren(PaintContext context)
    {
        float zoom = _zoomFactor;
        if (zoom == 1f && !IsOverscrolled)
        {
            base.PaintChildren(context);
            return;
        }

        Point pos = _content.Position;
        PaintContext.TransformState saved;
        if (OverscrollMap is { IsTranslation: true } shifted)
        {
            saved = context.PushTransform(shifted.OffsetX, shifted.OffsetY, zoom, pos.X, pos.Y, subpixel: zoom != 1f);
        }
        else
        {
            // Stretched: painted at the zoom, shown stretched, so that what is inside replays as the stretch changes.
            AffineTransform zoomed = AffineTransform.CreateScale(zoom, pos);
            saved = context.PushTransform(zoomed, zoomed * OverscrollMap);
        }

        _content.PaintTree(context);
        context.PopTransform(saved);
        VerticalBar?.PaintTree(context);
        HorizontalBar?.PaintTree(context);
    }

    /// <inheritdoc/>
    protected override Point ViewportOrigin => new(_padding.Left, _padding.Top);

    /// <inheritdoc/>
    protected internal override Node? HitTestChildren(float lx, float ly)
    {
        if (HorizontalBar is { } h && h.HitTest(lx, ly) is { } hHit)
            return hHit;
        if (VerticalBar is { } v && v.HitTest(lx, ly) is { } vHit)
            return vHit;

        Point pulled = FromOverscroll(lx, ly);
        lx = pulled.X;
        ly = pulled.Y;
        float zoom = _zoomFactor;
        if (zoom == 1f)
            return _content.HitTest(lx, ly);

        Point pos = _content.Position;
        float mx = pos.X + ((lx - pos.X) / zoom);
        float my = pos.Y + ((ly - pos.Y) / zoom);
        return _content.HitTest(mx, my);
    }

    private protected override bool HandleZoomScroll(ScrollEventArgs e)
    {
        if (_zoomMode != ScrollZoomMode.Enabled || e.DeltaY == 0)
            return false;
        if (!IsZoomChord(e.Modifiers))
            return false;

        // The web platform turns Safari's pinch steps into wheel deltas by this factor (fuju_web.lib.js).
        ChangeZoom(_zoomFactor * MathF.Exp(-e.DeltaY * 0.0025f), ViewportPoint(e.Position));
        e.Handled = true;
        return true;
    }

    /// <summary>A point in window coordinates, in the viewport's.</summary>
    private Point ViewportPoint(Point window) => PointFromWindow(window).Offset(-_padding.Left, -_padding.Top);

    // Two fingers zoom about the point between them and pan as that point moves, as WinUI's ScrollViewer does with
    // ZoomMode enabled. A pinch ends where it is: no inertia.
    private float _pinchStartZoom;
    private Point _pinchCentre;

    bool IPinchTarget.CanPinch => _zoomMode == ScrollZoomMode.Enabled;

    void IPinchTarget.PinchStarted(Point centre)
    {
        StopAnimation();
        _pinchStartZoom = _zoomFactor;
        _pinchCentre = ViewportPoint(centre);
    }

    void IPinchTarget.PinchChanged(float scale, Point centre)
    {
        // About where the centre was, then panned by its move: what was under the fingers stays under them.
        Point next = ViewportPoint(centre);
        ChangeZoom(_pinchStartZoom * scale, _pinchCentre);
        float dx = _pinchCentre.X - next.X, dy = _pinchCentre.Y - next.Y;
        _pinchCentre = next;
        if ((dx != 0 || dy != 0) && IsUserScrollEnabled)
            ApplyTouchDrag(dx, dy);
    }

    void IPinchTarget.PinchEnded(bool cancelled)
    {
    }

    private protected override bool HandleZoomKey(KeyEventArgs e)
    {
        if (_zoomMode != ScrollZoomMode.Enabled || e.Kind != KeyEventKind.Down || e.Key.Named != NamedKey.Character)
            return false;
        if (!IsZoomChord(e.Modifiers))
            return false;

        switch (e.Key.CodePoint)
        {
            case '+':
            case '=':
                ChangeZoom(_zoomFactor * 1.25f);
                e.Handled = true;
                return true;
            case '-':
                ChangeZoom(_zoomFactor / 1.25f);
                e.Handled = true;
                return true;
            case '0':
                ResetZoom();
                e.Handled = true;
                return true;
            default:
                return false;
        }
    }
}

public static partial class Modifiers
{
    /// <summary>Sets whether the scroll node allows user zooming with the primary modifier and wheel or <c>+</c>/<c>-</c>/<c>0</c>.</summary>
    public static ScrollViewNode ZoomMode(this ScrollViewNode node, ScrollZoomMode mode)
    {
        node.ZoomMode = mode;
        return node;
    }

    /// <summary>Sets the minimum and maximum allowed zoom factors on the scroll node.</summary>
    public static ScrollViewNode ZoomRange(this ScrollViewNode node, float min, float max)
    {
        node.MinZoomFactor = min;
        node.MaxZoomFactor = max;
        return node;
    }

    /// <summary>Sets a fixed zoom factor on the scroll node, clamped to its allowed zoom range.</summary>
    public static ScrollViewNode ZoomFactor(this ScrollViewNode node, float factor)
    {
        node.ZoomFactor = factor;
        return node;
    }

    /// <summary>
    /// Binds how far the scroll node is scrolled two ways to reactive state: a changed value scrolls it there at once, and
    /// a scroll of any kind writes the new offset back. The first value is where it opens, so a page that comes back can
    /// show the place it was left at.
    /// </summary>
    /// <param name="node">The scroll node.</param>
    /// <param name="offset">The offset: x from the start edge, y from the top; clamped to the content.</param>
    /// <param name="onChanged">
    /// Called with each new offset, once a frame at most while it scrolls, and with the clamped one for a value outside the content.
    /// Without it the value only scrolls the node.
    /// </param>
    /// <example><c>ScrollView(article).ScrollOffset(() =&gt; Place, at =&gt; Place = at)</c></example>
    public static ScrollViewNode ScrollOffset(this ScrollViewNode node, Func<Point> offset, Action<Point>? onChanged = null)
    {
        ScrollOffsetBinding.Start(node, offset, onChanged);
        return node;
    }

    /// <summary>
    /// Binds how far a scrolling container is scrolled two ways to reactive state, as
    /// <see cref="ScrollOffset(ScrollViewNode, Func{Point}, Action{Point}?)"/> does for a scroll view: a lazy list, a
    /// hierarchy list, a scroller of your own.
    /// </summary>
    /// <remarks>
    /// The offset of a lazy list whose items size themselves is an estimate (see <see cref="Scroller.ContentSize"/>). The
    /// list opens at the first value by the extents of the items it measures there, so items of like sizes are found
    /// where they were left; <c>.ItemExtent(...)</c> makes it exact. The key of the item at the top, with
    /// <c>ScrollToItem</c>, finds an item whatever changed around it.
    /// </remarks>
    /// <param name="node">The scrolling container.</param>
    /// <param name="offset">The offset: x from the start edge, y from the top; clamped to the content.</param>
    /// <param name="onChanged">
    /// Called with each new offset, once a frame at most while it scrolls, and with the clamped one for a value outside the content.
    /// Without it the value only scrolls the container.
    /// </param>
    /// <example><c>List(() =&gt; Mails, m =&gt; m.Id, MailRow).ScrollOffset(() =&gt; Place, at =&gt; Place = at)</c></example>
    public static T ScrollOffset<T>(this T node, Func<Point> offset, Action<Point>? onChanged = null)
        where T : Scroller
    {
        ScrollOffsetBinding.Start(node, offset, onChanged);
        return node;
    }

    /// <summary>
    /// Binds how far a text area's text, or a one-line field's, is scrolled inside its box two ways to reactive state, as
    /// <see cref="ScrollOffset(ScrollViewNode, Func{Point}, Action{Point}?)"/> does for a scroll view. Where the system's
    /// own text field edits the text, it scrolls it, and the binding does nothing.
    /// </summary>
    /// <param name="node">The field.</param>
    /// <param name="offset">The offset: x from the start edge, y from the top; clamped to the text.</param>
    /// <param name="onChanged">Called with each new offset, the caret's scrolling included; without it the value only scrolls the text.</param>
    public static TextEditorNode ScrollOffset(this TextEditorNode node, Func<Point> offset, Action<Point>? onChanged = null)
    {
        ArgumentNullException.ThrowIfNull(node);
        ScrollOffsetBinding.Start(node.View, offset, onChanged);
        return node;
    }

    /// <summary>Binds the scroll node's zoom factor two ways to reactive state.</summary>
    public static ScrollViewNode ZoomFactor(this ScrollViewNode node, Func<float> factor, Action<float>? onChanged = null)
    {
        ArgumentNullException.ThrowIfNull(factor);
        node.OnZoomChanged = onChanged;
        Binding<float>.Start(node, factor, static (n, v) => ((ScrollViewNode)n).ZoomFactor = v);
        return node;
    }
}

/// <summary>
/// Reports a scroll node's offset, and keeps what was last given or reported: the state's answer to a report is not a
/// request to scroll, which would stop the glide or the fling that is still moving the content.
/// </summary>
internal sealed class ScrollOffsetBinding(Scroller node, Action<Point>? onChanged) : Computation
{
    private Point _known;

    internal static void Start(Scroller node, Func<Point> offset, Action<Point>? onChanged)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(offset);
        var binding = new ScrollOffsetBinding(node, onChanged);
        Binding<Point>.Start(binding, offset, static (b, v) => ((ScrollOffsetBinding)b).Apply(v));
        if (onChanged is not null)
            binding.Run();
    }

    internal void Apply(Point offset)
    {
        if (onChanged is not null && offset == _known)
            return;
        _known = offset;
        node.ScrollTo(offset);
    }

    private protected override void Execute()
    {
        Point offset = node.ScrollOffset;
        if (offset == _known || !node.IsLaidOut)
            return;
        _known = offset;
        // What the application's handler reads is not what this follows.
        Computation? current = Current;
        Current = null;
        try
        {
            onChanged!(offset);
        }
        finally
        {
            Current = current;
        }
    }
}
