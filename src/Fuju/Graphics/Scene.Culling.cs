namespace Fuju.Graphics;

/// <summary>Dropping a node's range that its clip leaves nothing of: off-screen content costs nothing while it stays so.</summary>
/// <remarks>
/// A painted or replayed range whose bounding box (that of everything placed in it, by raw bounds) shares no area with
/// the clip around it is taken out of the scene again (<see cref="DropSpace"/>), in a full repaint and in a replay alike, so
/// that both give the same scene. Its node then remembers only that box, and while the box stays outside the clip the
/// node neither paints nor replays (<see cref="PaintContext"/>).
/// </remarks>
public sealed partial class Scene
{
    /// <summary>How full every array of the scene was, to go back to.</summary>
    internal readonly struct Mark
    {
        internal readonly int Ops, Quads, CulledQuads, Sprites, CulledSprites, Shadows, CulledShadows, Underlines, CulledUnderlines;
        internal readonly int PolySprites, CulledPolySprites, Paths, CulledPaths, PathVertices, PathPieces, PathPaints, PathStops, Composites, LayerMasks, Clips, ClipRecords, TransformRecords, Layers, Spaces, Summaries, SummaryEntries, Dissolves;
        internal readonly bool LayerHasInner;

        internal Mark(Scene s)
        {
            Ops = s._opCount;
            Quads = s._quadCount;
            CulledQuads = s._culledQuadCount;
            Sprites = s._spriteCount;
            CulledSprites = s._culledSpriteCount;
            Shadows = s._shadowCount;
            CulledShadows = s._culledShadowCount;
            Underlines = s._underlineCount;
            CulledUnderlines = s._culledUnderlineCount;
            PolySprites = s._polySpriteCount;
            CulledPolySprites = s._culledPolySpriteCount;
            Paths = s._pathCount;
            CulledPaths = s._culledPathCount;
            PathVertices = s._pathVertexCount;
            PathPieces = s._pathPieceCount;
            PathPaints = s._pathPaintCount;
            PathStops = s._pathStopCount;
            Composites = s._compositeCount;
            LayerMasks = s._layerMaskCount;
            Clips = s._clipCount;
            ClipRecords = s._clipRecordCount;
            TransformRecords = s._transformRecordCount;
            Layers = s._layerCount;
            Spaces = s._spaceCount;
            Summaries = s._summaryCount;
            SummaryEntries = s._summaryEntryCount;
            Dissolves = s._dissolveCount;
            LayerHasInner = s._layers[(int)s._currentLayer].HasInnerLayer;
        }
    }

    // Where the scene was when each open fresh node space began (by depth), to take its range out again (DropSpace).
    private Mark[] _marks = new Mark[16];

    /// <summary>
    /// Whether the innermost space may not be left out: it opened a layer, or a clip in it left nothing visible so that part
    /// of it was not painted and its bounds do not hold that part.
    /// </summary>
    internal bool SpaceMustStay => _layerPushes != _spaces[_spaceDepth].LayerPushes || _spaces[_spaceDepth].Vanished;

    /// <summary>A clip in the innermost space left nothing visible: what it would have held was not painted.</summary>
    internal void NoteVanished() => _spaces[_spaceDepth].Vanished = true;

    // Layers opened so far in this frame (never decreasing, unlike the count of layers, which dissolving takes back).
    private int _layerPushes;

    /// <summary>
    /// The bounding box of everything placed in the innermost node space so far, outwards to the 1/256 pixel places are
    /// multiples of (<see cref="ToPlaces(in Rect)"/>), so that it moves with the space exactly; empty if nothing with area was.
    /// </summary>
    internal Rect SpaceBounds()
    {
        ref Space space = ref _spaces[_spaceDepth];
        Rect placed;
        if (space.DeferFrom >= 0)
        {
            // Nothing placed yet: the box of what waits is the box placing it will give.
            if (space.DeferCount == 0)
                return space.Dropped;
            placed = ToPlaces(space.DeferMinX, space.DeferMinY, space.DeferMaxX, space.DeferMaxY);
            return space.Dropped.IsEmpty ? placed : Union(placed, space.Dropped);
        }

        if (space.Placed == 0)
            return space.Dropped;
        placed = ToPlaces(space.PlacedMinX, space.PlacedMinY, space.PlacedMaxX, space.PlacedMaxY);
        return space.Dropped.IsEmpty ? placed : Union(placed, space.Dropped);
    }

    /// <summary>
    /// Adds the bounds of a range inside the innermost space (one left out, or one placed, whose own left-out parts its
    /// placed bounds may not hold) to the bounds that decide whether nothing of the space can be seen.
    /// </summary>
    internal void AddDropped(Rect bounds)
    {
        if (bounds.IsEmpty)
            return;
        ref Space space = ref _spaces[_spaceDepth];
        space.Dropped = space.Dropped.IsEmpty ? bounds : Union(space.Dropped, bounds);
    }

    /// <summary>
    /// The bounds (<see cref="SpaceBounds"/> when it was recorded), moved by (<paramref name="dx"/>, <paramref name="dy"/>), of
    /// the summary that a range of <paramref name="source"/> ends with (its last operation); <see langword="null"/> if it ends
    /// otherwise.
    /// </summary>
    internal static Rect? SummaryBounds(Scene source, int start, int count, float dx, float dy)
    {
        if (count <= 0)
            return null;
        uint op = source.OpAt(start + count - 1);
        if (KindOf(op) != OpSpaceEnd || source._summaries[op & IndexMask].HasLayers || source._summaries[op & IndexMask].Vanished)
            return null;
        Rect bounds = source._summaries[op & IndexMask].Bounds;
        return bounds.IsEmpty || (dx == 0 && dy == 0) ? bounds : bounds.Offset(dx, dy);
    }

    /// <summary>
    /// The largest magnitude of a device coordinate that a range can be moved at and give exactly what painting it there
    /// gives: every place, and so every move, is a multiple of 1/<see cref="PlaceSteps"/> pixel (ScenePaintTarget.Quantize),
    /// which a float holds exactly only below 2^16.
    /// </summary>
    internal const float ExactMoveLimit = 65_536;

    /// <summary>
    /// Whether the range of <paramref name="source"/> (ending with its summary, if it placed anything) stays within
    /// <see cref="ExactMoveLimit"/> where it was and moved by (<paramref name="dx"/>, <paramref name="dy"/>), so that a
    /// replay moved there is exactly a repaint there.
    /// </summary>
    internal static bool MovesExactly(Scene source, int start, int count, float dx, float dy)
    {
        if (count <= 0)
            return true;
        uint op = source.OpAt(start + count - 1);
        if (KindOf(op) != OpSpaceEnd)
            return true; // Nothing placed.
        Rect b = source._summaries[op & IndexMask].Bounds;
        if (b.IsEmpty)
            return true;
        float x = MathF.Max(MathF.Max(MathF.Abs(b.X), MathF.Abs(b.Right)), MathF.Max(MathF.Abs(b.X + dx), MathF.Abs(b.Right + dx)));
        float y = MathF.Max(MathF.Max(MathF.Abs(b.Y), MathF.Abs(b.Bottom)), MathF.Max(MathF.Abs(b.Y + dy), MathF.Abs(b.Bottom + dy)));
        return x < ExactMoveLimit && y < ExactMoveLimit && MathF.Abs(dx) < ExactMoveLimit && MathF.Abs(dy) < ExactMoveLimit;
    }

    /// <summary>The steps a device pixel is divided into for what is placed in it.</summary>
    internal const float PlaceSteps = 256;

    /// <summary>The smallest rectangle whose edges are places (multiples of 1/<see cref="PlaceSteps"/> pixel) around another.</summary>
    private static Rect ToPlaces(in Rect r) => ToPlaces(r.X, r.Y, r.Right, r.Bottom);

    private static Rect ToPlaces(float minX, float minY, float maxX, float maxY)
    {
        float left = MathF.Floor(minX * PlaceSteps) / PlaceSteps, top = MathF.Floor(minY * PlaceSteps) / PlaceSteps;
        return new Rect(left, top, MathF.Ceiling(maxX * PlaceSteps) / PlaceSteps - left, MathF.Ceiling(maxY * PlaceSteps) / PlaceSteps - top);
    }

    /// <summary>The whole pixels a rectangle touches.</summary>
    internal static Rect OutwardsOf(in Rect r) => Outwards(r.X, r.Y, r.Right, r.Bottom);

    private static Rect Outwards(float minX, float minY, float maxX, float maxY)
    {
        float left = MathF.Floor(minX), top = MathF.Floor(minY);
        return new Rect(left, top, MathF.Ceiling(maxX) - left, MathF.Ceiling(maxY) - top);
    }

    /// <summary>
    /// Closes the innermost node space, a fresh one, without placing it, and takes everything added since it began out of
    /// the scene again: what the range drew, its clips, layers, spaces and summaries.
    /// </summary>
    internal void DropSpace()
    {
        ref readonly Mark mark = ref _marks[_spaceDepth];
        _spaceDepth--;
        _opCount = mark.Ops;
        _quadCount = mark.Quads;
        _culledQuadCount = mark.CulledQuads;
        _spriteCount = mark.Sprites;
        _culledSpriteCount = mark.CulledSprites;
        _shadowCount = mark.Shadows;
        _culledShadowCount = mark.CulledShadows;
        _underlineCount = mark.Underlines;
        _culledUnderlineCount = mark.CulledUnderlines;
        _polySpriteCount = mark.PolySprites;
        _culledPolySpriteCount = mark.CulledPolySprites;
        _pathCount = mark.Paths;
        _culledPathCount = mark.CulledPaths;
        _pathVertexCount = mark.PathVertices;
        _pathPieceCount = mark.PathPieces;
        _pathPaintCount = mark.PathPaints;
        _pathStopCount = mark.PathStops;
        _compositeCount = mark.Composites;
        _layerMaskCount = mark.LayerMasks;
        _clipCount = mark.Clips;
        _clipRecordCount = mark.ClipRecords;
        _transformRecordCount = mark.TransformRecords;
        _layerCount = mark.Layers;
        _spaceCount = mark.Spaces;
        _summaryCount = mark.Summaries;
        _summaryEntryCount = mark.SummaryEntries;
        _dissolveCount = mark.Dissolves;
        _layers[(int)_currentLayer].HasInnerLayer = mark.LayerHasInner;
        _replayedSummary = -1;
    }
}
