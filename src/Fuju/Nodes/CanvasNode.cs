using Fuju.Graphics;

namespace Fuju;

/// <summary>
/// A node the application paints itself, with a callback that draws through a <see cref="CanvasContext"/>: a chart, a
/// gauge, a custom shape. Created with <c>UI.Canvas</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Size.</b> A canvas has no size of its own: it takes the smallest size its constraints allow, so give it one with
/// <c>.Width</c>, <c>.Height</c>, <c>.Size</c> or <c>.Grow</c>, or let a stretching container size it. The callback
/// draws in its content box (inside its padding), whose size is <see cref="CanvasContext.Size"/>. Decoration
/// (<c>.Background</c>, <c>.Border</c>, <c>.CornerRadius</c>, state styles, <c>.Opacity</c>) is drawn by the node as
/// for any other, under what the callback draws; <c>.Clip()</c> keeps the drawing inside the node.
/// </para>
/// <para>
/// <b>When it paints (retained paint).</b> The callback runs when the node is painted, never while state changes, and
/// what it drew is recorded and replayed in later frames without running it again. It runs again, in the next frame,
/// when:
/// </para>
/// <list type="bullet">
/// <item>tracked state that the callback read changes: its reads are tracked like a binding's, so a chart that reads its
/// data from state follows it with no further code;</item>
/// <item><see cref="Invalidate"/> is called, for data that is not tracked;</item>
/// <item>the node is laid out again (its size changed) or its layout direction changed;</item>
/// <item>what it inherits changes: the theme (switching between light, dark and high contrast, or a <c>.Theme(...)</c>
/// above it), the foreground colour, or being disabled.</item>
/// </list>
/// <para>
/// So theme tokens are resolved where they are used, inside the callback
/// (<see cref="CanvasContext.Resolve(Theming.ColorToken)"/>), and a theme switch repaints the canvas without
/// rebuilding anything. The callback must only read state, never write it, and must draw the same thing for the same
/// state: a replayed frame is the frame it drew.
/// </para>
/// <para>
/// <b>Direction.</b> Coordinates are physical: x grows to the right in either layout direction, as in
/// <c>.Draggable</c>. A drawing that should mirror in right-to-left layout places its x coordinates with
/// <see cref="CanvasContext.FromStart(float)"/> or reads <see cref="CanvasContext.IsRightToLeft"/>; text drawn with
/// <see cref="CanvasContext.DrawText"/> is shaped in the node's direction either way.
/// </para>
/// <para>
/// <b>Cost.</b> One node with the callback and, once mounted, one tracking computation; a frame that replays it costs
/// what replaying any node costs and allocates nothing. Text drawn on a canvas is shaped once per distinct string, size
/// and weight and kept while the callback keeps drawing it.
/// </para>
/// </remarks>
public sealed class CanvasNode : Node
{
    private readonly Action<CanvasContext> _paint;
    private PaintTracker? _tracker;
    private CanvasContext? _context;

    /// <summary>Creates a canvas that paints with a callback.</summary>
    public CanvasNode(Action<CanvasContext> paint)
    {
        ArgumentNullException.ThrowIfNull(paint);
        _paint = paint;
    }

    /// <summary>Has the callback run again in the next frame, for a drawing that depends on data that is not tracked.</summary>
    public void Invalidate() => InvalidatePaint();

    /// <summary>How many times the callback has run; for tests.</summary>
    internal int PaintCount { get; private set; }

    /// <summary>How many state properties the callback's last run read and is subscribed to; for tests.</summary>
    internal int TrackedReads => _tracker is { IsDisposed: false } tracker ? tracker.DependencyCount : 0;

    /// <inheritdoc/>
    protected override void OnMount()
    {
        // The window's scope, so that a change of what the callback read asks this window for a frame; the node itself
        // ends the tracking when it leaves the window.
        _tracker = Host!.RootScope.Run(() => new PaintTracker(this));
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _tracker?.Dispose();
        _tracker = null;
        _context?.Release();
    }

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        Edges padding = ResolvedPadding;
        var size = new Size(MathF.Max(0, Size.Width - padding.Horizontal), MathF.Max(0, Size.Height - padding.Vertical));
        CanvasContext canvas = _context ??= new CanvasContext(this);
        canvas.Begin(context, Host!, size, padding.Left, padding.Top);
        try
        {
            PaintCount++;
            if (_tracker is { IsDisposed: false } tracker)
                tracker.Paint();
            else
                _paint(canvas);
        }
        finally
        {
            canvas.End();
        }
    }

    private void RunPaint() => _paint(_context!);

    /// <summary>
    /// Tracks what the callback reads while it paints. When any of it changes, the flush runs this computation outside
    /// painting: it marks the node's paint instead of painting, and the paint of the same frame runs the callback and
    /// records its reads anew.
    /// </summary>
    private sealed class PaintTracker(CanvasNode node) : Computation
    {
        private bool _painting;

        public void Paint()
        {
            _painting = true;
            try
            {
                Run();
            }
            finally
            {
                _painting = false;
            }
        }

        private protected override void Execute()
        {
            if (_painting)
                node.RunPaint();
            else
                node.InvalidatePaint();
        }
    }
}
