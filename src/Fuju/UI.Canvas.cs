using Fuju.Graphics;

namespace Fuju;

public static partial class UI
{
    /// <summary>
    /// A node the application paints itself: the callback draws through a <see cref="CanvasContext"/> in the node's
    /// content box and runs again when state it read changes, so a chart that reads its data from state follows it. Size
    /// it with <c>.Width</c>, <c>.Height</c> or <c>.Grow</c>; see <see cref="CanvasNode"/> for when it paints.
    /// </summary>
    /// <example><code>Canvas(c =&gt; c.StrokePolyline(Points(c.Size), c.Resolve(FluentColors.AccentFillColorDefault), 2)).Height(120)</code></example>
    /// <param name="paint">Draws the canvas; it must only read state, never write it.</param>
    public static CanvasNode Canvas(Action<CanvasContext> paint) => new(paint);
}
