namespace Fuju.Graphics;

public sealed partial class PaintContext
{
    /// <summary>The first record version of a context that paints a subtree on its own, far above any window's.</summary>
    internal const ulong DetachedVersions = 1UL << 62;

    /// <summary>
    /// Paints one mounted node and its subtree into a scene of its own, with its top-left corner at the origin: for a
    /// drag image. Nothing is replayed.
    /// </summary>
    /// <remarks>
    /// Painting records into the nodes' paint records, which the window's own context reads to replay them. The
    /// versions this context writes are kept in a range the window's context never reaches, so a node painted here
    /// never matches what the window recorded around it: the window paints it afresh the next time it has to, and
    /// replays nothing it should not. <paramref name="windowScene"/> is the window's last scene; the glyph atlas keeps
    /// every glyph it uses, as it does for the window's own frames.
    /// </remarks>
    internal void PaintDetached(Node node, Scene scene, Scene? windowScene, float scale)
    {
        if (!SceneRendering.IsSupported || _sink is not null)
            return;
        if (_versions < DetachedVersions)
            _versions = DetachedVersions;
        Point position = node.Position;
        int flags = node.PaintFlags;
        node.SetPosition(default);
        try
        {
            Paint(node, scene, windowScene, scale, reuse: false);
        }
        finally
        {
            node.SetPosition(position);
            if (flags != 0)
                node.InvalidateSubtreePaint();
        }
    }
}
