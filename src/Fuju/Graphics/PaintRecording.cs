namespace Fuju.Graphics;

/// <summary>
/// Paint calls kept to be drawn again under any transform without running them again, for content whose shapes stay while
/// its transforms animate (an animation's layers, a map). Created once with the delegate that paints it; drawn with
/// <see cref="PaintContext.DrawRecording"/>.
/// </summary>
/// <remarks>
/// <para>
/// The delegate paints in its own coordinates, a logical pixel to a unit, from the point (0, 0), through the context it is
/// given: shapes, text, images, paths, clips and layers. It must paint calls only, never child nodes (a node's paint
/// record belongs to the frame's scene). It must paint the same thing each time it runs, since it runs once and then
/// not again; it runs again after <see cref="Invalidate"/>, or when what it recorded went stale.
/// </para>
/// <para>
/// A scene renderer's context runs it once, at the device scale of the context then, into a scene of its own, and every
/// later draw copies that scene's primitives under the transform: nothing is tessellated, shaped or rasterised again.
/// It is recorded at the device scale times the draw's scale rounded up to a power of two (at most 16): a draw zoomed
/// past that records it again at the next one, and a draw at a quarter of it or less records it again smaller, so it
/// stays sharp while it zooms, at the cost of one recording an octave. A recording is also recorded again,
/// transparently, after the renderer lost its textures' contents or an image it samples was released. A context
/// that paints into an <see cref="IPaintSink"/> runs the delegate on every draw, under the transform.
/// </para>
/// <para>
/// The glyph and image atlas entries its primitives sample are not evicted while the recording lives.
/// </para>
/// </remarks>
public sealed class PaintRecording
{
    internal readonly Action<PaintContext> Paint;
    internal Scene? Scene;
    internal int Count;
    internal float Scale; // Device pixels per logical pixel it was recorded at.
    internal object? Atlas;
    internal int AtlasEpoch;
    internal object? Images;
    internal int ImageEpoch;

    /// <summary>Creates a recording of what <paramref name="paint"/> paints.</summary>
    /// <param name="paint">Paints the content, with paint calls only.</param>
    public PaintRecording(Action<PaintContext> paint)
    {
        ArgumentNullException.ThrowIfNull(paint);
        Paint = paint;
    }

    /// <summary>How many times the delegate has been recorded into a scene.</summary>
    internal int Recordings { get; set; }

    /// <summary>Forgets what was recorded: the next draw runs the delegate again, at the scale of that draw.</summary>
    public void Invalidate() => Count = -1;
}
