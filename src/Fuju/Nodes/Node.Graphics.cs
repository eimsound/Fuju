using Fuju.Graphics;

namespace Fuju;

// Retained paint and layer effects of a node.
//
// A node's paint is recorded as a range of the scene's record (see PaintContext). In the next painted
// frame, a node whose own paint and whose descendants' paint are unchanged replays that range instead of
// running PaintContent and visiting its children. A cached range stops applying, and the node paints
// again, when:
//
// - its own paint changes: a paint property is set (colours, border, radii, clipping, opacity, backdrop
//   blur, a text colour), or an interaction state that its state styles depend on changes (hover and
//   press and focus mark the node, and every node that follows its state with .InteractionStateFrom(...));
// - a descendant's paint changes: marking a node also marks every ancestor, whose ranges contain it;
// - its layout runs: a node that is measured again (its size, content or constraints changed) paints
//   again, and so do its ancestors; a node whose children are added, removed, moved, hidden or shown is
//   laid out again;
// - its enabled state or an ancestor's changes (Disabled styles resolve against ancestors), which marks
//   the whole subtree;
// - a style property, state layer, transition frame or theme override of its own changes (NodeStyle
//   marks the node); and a styled ancestor now passes something else to its subtree (theme, foreground,
//   disabled, paint-time scale), which marks the whole subtree as the ancestor paints;
// - the paint-time scale it is under differs from the one its range was recorded at (a range replays only
//   at its own scale), or its range pushed a shown transform (a Scale or Translation transition in flight,
//   PaintContext.PushTransform): the node paints, and its children replay on their own. A paint-time
//   translation at rest is part of the recorded position, so a node moved by it replays like a node moved
//   by layout;
// - the scale changes, the previous frame's scene is not the one it was recorded in, or the window asks
//   for a full repaint;
// - it moved, with its parent or on its own (scrolling moves content), by anything other than a whole
//   number of device pixels: a move by whole pixels replays the range moved by that many pixels;
// - part of its subtree was skipped because a clip left nothing visible, and it moved or the clip
//   around it changed. Otherwise a changed clip around it is applied again while replaying: clips inside
//   the range are intersected again and primitives are dropped (and kept for later frames) again;
// - a clip pushed inside its range would, where the node is now and under the clip around it, leave nothing
//   visible: painting skips such a subtree (PushClip), so the node paints instead of replaying, and its
//   children replay or skip on their own (PaintContext.ClipsVanish, scanned only for ranges that push clips);
// - it moved or the clip around it changed, and a node's range inside it would now be left out because nothing of it
//   can be seen (see below): the node paints, and its children replay, skip or paint on their own.
//
// A range nothing of which can be seen (its bounds, those of everything it places, miss the clip around it) is left out
// of the scene, painted or replayed alike, unless it opened a layer or a clip in it left part of it unpainted. Its node
// then neither paints nor replays while those bounds keep missing the clip; the ranges around it are incomplete (they
// replay only unmoved and under the same clip). Off-screen content in a scroller thus costs next to nothing per frame.
//
// Glyph atlas eviction never invalidates a range: an entry is only evicted if neither the scene being
// painted nor the previous one (which holds every range that can be replayed) draws it.
public abstract partial class Node
{
    private PaintRecord _paint;
    private LayerEffect? _layerEffect;

    /// <summary>
    /// The opacity of the node and everything inside it, as one group: the subtree is drawn into an
    /// offscreen layer and composited at this opacity, so overlapping children do not show through each
    /// other. From 0 to 1; one, the default, draws directly.
    /// </summary>
    /// <remarks>
    /// The node's own opacity as a fixed value: it is the style property that the <c>Opacity</c> modifier,
    /// state styles, transitions and enter and exit animations set (see <see cref="Styling.Style.Opacity"/>),
    /// and what the node paints may differ from it while one of those applies.
    /// </remarks>
    public float GroupOpacity
    {
        get => _extras?.Style is { } style && (style.Local.Set & Styling.StyleProperties.Opacity) != 0 ? style.Local.OpacityValue : 1;
        set
        {
            value = Math.Clamp(value, 0, 1);
            if (value == GroupOpacity)
                return;
            Styling.NodeStyle style = StyleData;
            style.Local.Opacity(value);
            style.Touch();
        }
    }

    /// <summary>
    /// The standard deviation, in logical pixels, of a Gaussian blur of what is drawn behind the node,
    /// shown inside the node's bounds and corner radii, under its own background and content (an acrylic
    /// surface). Zero, the default, blurs nothing.
    /// </summary>
    /// <remarks>
    /// Only what is drawn before the node in the same layer is blurred: inside a node with a
    /// <see cref="GroupOpacity"/> below one, that is the content of that node painted so far.
    /// </remarks>
    public float BackdropBlurRadius
    {
        get => _layerEffect?.BackdropBlur ?? 0;
        set
        {
            value = MathF.Max(0, value);
            if (value == BackdropBlurRadius)
                return;
            (_layerEffect ??= new LayerEffect()).BackdropBlur = value;
            InvalidatePaint();
        }
    }

    /// <summary>Marks the node as needing paint and asks its window for a frame.</summary>
    internal void InvalidateOwnPaint()
    {
        MarkPaintDirty();
        _host?.RequestPaint();
    }

    /// <summary>Marks the node and every node inside it as needing paint.</summary>
    internal void InvalidateSubtreePaint()
    {
        MarkSubtree(this);
        MarkPaintDirty();
        _host?.RequestPaint();

        static void MarkSubtree(Node node)
        {
            node._flags |= NodeFlags.PaintDirty;
            for (int i = 0; i < node._childCount; i++)
                MarkSubtree(node._children![i]);
        }
    }

    /// <summary>
    /// Marks the node's own paint as changed and its ancestors' ranges as containing a change. The walk up
    /// stops at the first ancestor already marked, whose own ancestors are marked too.
    /// </summary>
    internal void MarkPaintDirty()
    {
        _flags |= NodeFlags.PaintDirty;
        for (Node? node = _parent; node is not null; node = node._parent)
        {
            if ((node._flags & NodeFlags.SubtreePaintDirty) != 0)
                return;
            node._flags |= NodeFlags.SubtreePaintDirty;
        }
    }

    /// <summary>Whether the node or something inside it is marked as needing paint.</summary>
    internal bool NeedsPaint => (_flags & (NodeFlags.PaintDirty | NodeFlags.SubtreePaintDirty)) != 0;

    /// <summary>
    /// Opens the layer of an opacity below one or of <see cref="BackdropBlurRadius"/>, if either needs one:
    /// a single layer for both, confined to the node's rounded bounds when it blurs.
    /// </summary>
    private bool PushLayer(PaintContext context, float opacity, CornerRadii radii)
    {
        float blur = _layerEffect?.BackdropBlur ?? 0;
        if (opacity >= 1 && blur <= 0)
            return false;

        if (blur > 0)
            context.PushLayer(new Rect(0, 0, _size.Width, _size.Height), radii, opacity, blur);
        else
            context.PushLayer(opacity);
        return true;
    }

    private sealed class LayerEffect
    {
        public float BackdropBlur;
    }
}
