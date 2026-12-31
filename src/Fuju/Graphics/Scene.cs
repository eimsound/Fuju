using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fuju.Typography;

namespace Fuju.Graphics;

/// <summary>
/// One frame's worth of primitives, in the form a renderer consumes.
/// </summary>
/// <remarks>
/// <para>
/// Painting appends primitives in back-to-front order. The scene gives each one a draw order such
/// that primitives which do not overlap may share an order and therefore a batch, while anything that
/// overlaps earlier content is guaranteed to be drawn after it. <see cref="Finish"/> then sorts each
/// kind by order and merges the kinds into the smallest sequence of batches that preserves that order.
/// </para>
/// <para>
/// <b>Layers.</b> <see cref="PushLayer"/> and <see cref="PopLayer"/> bracket content that is drawn into
/// an offscreen target of its own and composited back as one <see cref="LayerComposite"/>. Layers nest.
/// Each layer has its own draw-order space: content inside a layer is ordered only against other content
/// of that layer, and the composite is ordered in the parent like any other primitive whose bounds are
/// the layer's (grown by the blur's reach when it blurs its backdrop). After <see cref="Finish"/> the
/// batches of each layer are contiguous and listed in <see cref="Layers"/>; a scene without layers has
/// exactly one entry there, holding every batch.
/// </para>
/// <para>
/// <b>Recording.</b> Besides the arrays a renderer reads, the scene keeps everything in insertion order
/// (including primitives dropped by their clip, and the clip and layer operations of a
/// <see cref="PaintContext"/>), so that the next frame can replay a range of it. Sorting writes into
/// separate arrays and never disturbs that record.
/// </para>
/// <para>
/// A scene is reused across frames; after warm-up, building a frame allocates nothing.
/// </para>
/// </remarks>
public sealed partial class Scene
{
    // Operations of the record: the kind in the top four bits, a flag for primitives dropped by their clip,
    // and an index into the array the kind is kept in.
    // The kinds of primitive are 0 to 6 (PrimitiveKind; 5, a composite, is never recorded).
    internal const int OpClipPush = 7;
    internal const int OpClipPop = 8;
    internal const int OpLayerPush = 9;
    internal const int OpLayerPop = 10;
    internal const int OpSpaceEnd = 11;
    internal const int OpDissolve = 12;
    internal const int OpTransformPush = 13;
    internal const int OpTransformPop = 14;
    internal const uint CulledBit = 1u << 27;
    internal const uint IndexMask = CulledBit - 1;

    // The draw rank of each kind within one order, indexed by the kind's value; and the kind of each rank.
    private static ReadOnlySpan<byte> RankOfKind => [1, 3, 0, 2, 4, 5, 6];

    private static ReadOnlySpan<byte> KindOfRank => [
        (byte)PrimitiveKind.Shadow, (byte)PrimitiveKind.Quad, (byte)PrimitiveKind.Underline,
        (byte)PrimitiveKind.MonoSprite, (byte)PrimitiveKind.PolySprite, (byte)PrimitiveKind.Layer, (byte)PrimitiveKind.Path];

    private const int RankCount = 7;
    private const int PathRank = 6;

    /// <summary>Whether an operation's kind is a primitive's (one of the arrays of the record).</summary>
    internal static bool IsPrimitive(int kind) => kind <= (int)PrimitiveKind.Path && kind != (int)PrimitiveKind.Layer;

    private const int LayerRank = 5;

    private static readonly ClipRect Unclipped = new()
    {
        Bounds = new Rect(-1e9f, -1e9f, 2e9f, 2e9f),
        Transform = DrawTransform.Identity,
        Shape = new Rect(-1e9f, -1e9f, 2e9f, 2e9f),
        Frame = DrawTransform.Identity,
    };

    private struct LayerRecord
    {
        public LayerOptions Options;
        public int Parent;
        public float MinX;
        public float MinY;
        public float MaxX;
        public float MaxY;
        public bool HasContent;
        public bool HasBackdrop;
        public int Composite;

        // The composite's draw order (in the space it is placed in, resolved to the layer's own order by Finish) and
        // the raw bounds of the layer's content, which it is ordered by: kept for replay even if nothing is drawn.
        public uint CompositeOrder;
        public int CompositeSpace;
        public Rect OrderContent;

        // The layer's push operation, and whether a layer was opened inside it (which keeps it a layer).
        public int PushOp;
        public bool HasInnerLayer;
    }

    /// <summary>
    /// A layer drawn without an offscreen pass (see <see cref="PopLayer"/>): the operations it held, whose primitives are
    /// drawn into the layer around it with their alpha multiplied by the opacity.
    /// </summary>
    private struct DissolvedLayer
    {
        public int First;
        public int End;
        public float Opacity;
    }

    /// <summary>
    /// A draw-order space: the scene itself, a layer, or a node's range while it is painted or replayed (see
    /// <see cref="BeginSpace"/>). Its tree holds the rectangles placed in it, and it sums up what it holds for the
    /// space around it.
    /// </summary>
    private struct Space
    {
        public BoundsTree? Tree;

        // The space's number in the space table; zero for the scene and for a layer, whose orders are their own.
        public int Id;

        // Orders by visible bounds and leaves culled primitives out: the scene and its layers when the scene is
        // filled directly, as it always was. A node's space orders by raw bounds, so that what a node records does
        // not depend on the clip around it.
        public bool Flat;

        // Holds a replayed range: its orders are the previous frame's, shifted when the space ends.
        public bool Replayed;

        // How the space's coordinates map to those of the space around it (PushTransform): what it places is ordered,
        // culled and summed up in its own coordinates, and its summary is mapped when it ends.
        public DrawTransform Rel;

        // How what is painted now maps to the space's coordinates: the transforms pushed in the space and still open. What
        // is placed is placed where they draw it, and a space begun in it takes them as its Rel.
        public DrawTransform Placing;


        // A node space's summary for the space around it: its entries (at most SummarySize, kept in
        // _entryScratch at Depth * SummarySize).
        public int EntryCount;

        // Whether anything in the space may overlap anything else in it (or itself, as a quad's border its fill), and
        // the lowest and highest rank placed: what decides whether a layer can do without an offscreen pass.
        public bool SelfOverlap;
        public int LowRank;
        public int HighRank;

        // What has been placed in the space: the largest key and the bounding box, and how many rectangles wait in the
        // depth's pending list to go into the tree (see PlaceAt).
        public ulong Placed;
        public float PlacedMinX;
        public float PlacedMinY;
        public float PlacedMaxX;
        public float PlacedMaxY;
        public int PendingCount;

        // The bounding box (outwards to 1/256 pixel) of ranges inside it that were left out because nothing of them could be seen:
        // with what was placed, what decides whether nothing of the space can be seen (Scene.Culling.cs).
        public Rect Dropped;

        // The scene's count of layers opened when the space began.
        public int LayerPushes;

        // Whether a clip inside it left nothing visible, so that part of it was not painted and its bounds are not known.
        public bool Vanished;

        // A fresh node space places nothing until it must (see Materialize): the first operation not yet placed, or -1
        // once it places as it goes, and the end (exclusive) of the last one it deferred; and the bounding box of what
        // waits, with how many rectangles with area that is.
        public int DeferFrom;
        public int DeferEnd;
        public int DeferCount;
        public float DeferMinX;
        public float DeferMinY;
        public float DeferMaxX;
        public float DeferMaxY;
    }

    /// <summary>A rectangle placed in a space and not yet in its tree.</summary>
    private struct PendingRect
    {
        public Rect Box;
        public ulong Key;
    }

    /// <summary>
    /// A part of a node space's summary: the bounding box of what was placed with one lowest order and rank, and the
    /// largest key among it. Orders are the space's own.
    /// </summary>
    private struct SummaryEntry
    {
        public Rect Box;
        public uint MinOrder;
        public int MinRank;
        public ulong MaxKey;
    }

    /// <summary>A node space's summary in the record: its entries, and the space's base (an order, resolved like one).</summary>
    private struct SummaryRecord
    {
        public int Start;
        public int Count;
        public uint Base;
        public bool SelfOverlap;

        // The space's bounds for culling (SpaceBounds): what it placed and what it left out.
        public Rect Bounds;

        // Whether the range opened a layer, or skipped a part a clip left nothing of, either of which keeps it from being
        // left out (Scene.Culling.cs).
        public bool HasLayers;
        public bool Vanished;
    }

    // Groups of what a space holds that its summary keeps apart; more are merged into the last.
    private const int SummarySize = 8;

    // Primitives in insertion order, the sorted copies Finish makes when insertion order is not draw order,
    // and the primitives their clip dropped (kept for replay).
    // Each primitive's content id (PrimitiveIds) sits beside it, in insertion and sorted order: what the damage of a
    // frame is worked out from without hashing again what a range replays.
    private Quad[] _quads = new Quad[64];
    private Quad[] _quadsSorted = [];
    private Quad[] _culledQuads = [];
    private ulong[] _quadIds = new ulong[64];
    private ulong[] _quadIdsSorted = [];
    private ulong[] _culledQuadIds = [];
    private int _quadCount;
    private int _culledQuadCount;
    private bool _quadsPermuted;

    private MonoSprite[] _sprites = new MonoSprite[64];
    private MonoSprite[] _spritesSorted = [];
    private MonoSprite[] _culledSprites = [];
    private ulong[] _spriteIds = new ulong[64];
    private ulong[] _spriteIdsSorted = [];
    private ulong[] _culledSpriteIds = [];
    private int _spriteCount;
    private int _culledSpriteCount;
    private bool _spritesPermuted;

    private ShadowPrimitive[] _shadows = [];
    private ShadowPrimitive[] _shadowsSorted = [];
    private ShadowPrimitive[] _culledShadows = [];
    private ulong[] _shadowIds = [];
    private ulong[] _shadowIdsSorted = [];
    private ulong[] _culledShadowIds = [];
    private int _shadowCount;
    private int _culledShadowCount;
    private bool _shadowsPermuted;

    private Underline[] _underlines = [];
    private Underline[] _underlinesSorted = [];
    private Underline[] _culledUnderlines = [];
    private ulong[] _underlineIds = [];
    private ulong[] _underlineIdsSorted = [];
    private ulong[] _culledUnderlineIds = [];
    private int _underlineCount;
    private int _culledUnderlineCount;
    private bool _underlinesPermuted;

    private PolySprite[] _polySprites = [];
    private PolySprite[] _polySpritesSorted = [];
    private PolySprite[] _culledPolySprites = [];
    private ulong[] _polySpriteIds = [];
    private ulong[] _polySpriteIdsSorted = [];
    private ulong[] _culledPolySpriteIds = [];
    private int _polySpriteCount;
    private int _culledPolySpriteCount;
    private bool _polySpritesPermuted;

    private PathFill[] _paths = [];
    private PathFill[] _pathsSorted = [];
    private PathFill[] _culledPaths = [];
    private ulong[] _pathIds = [];
    private ulong[] _pathIdsSorted = [];
    private ulong[] _culledPathIds = [];
    private int _pathCount;
    private int _culledPathCount;
    private bool _pathsPermuted;
    private Point[] _pathVertices = [];
    private int _pathVertexCount;
    private PathPiece[] _pathPieces = [];
    private int _pathPieceCount;
    private PathPaint[] _pathPaints = [];
    private int _pathPaintCount;
    private GradientStop[] _pathStops = [];
    private int _pathStopCount;

    private LayerComposite[] _composites = [];
    private LayerComposite[] _compositesSorted = [];
    private int _compositeCount;
    private bool _compositesPermuted;

    private LayerMask[] _layerMasks = [];
    private int _layerMaskCount;

    private LayerEffectData[] _layerEffects = [];
    private int _layerEffectCount;
    private SceneEffectPass[] _effectPasses = [];
    private int _effectPassCount;
    private Vector4[] _effectParams = [];
    private int _effectParamCount;

    private ClipRect[] _clips = new ClipRect[16];
    private int _clipCount;
    private ClipRect[] _clipRecords = [];
    private int _clipRecordCount;
    private TransformRecord[] _transformRecords = [];
    private int _transformRecordCount;
    private DrawTransform[] _placingStack = new DrawTransform[4];
    private int _placingDepth;
    private SummaryEntry[] _mappedEntries = new SummaryEntry[SummarySize];

    private uint[] _ops = new uint[256];
    private int _opCount;

    private Batch[] _batches = new Batch[16];
    private int _batchCount;

    // Layer zero is the scene itself.
    private LayerRecord[] _layers = new LayerRecord[1];
    private int _layerCount;
    private LayerInfo[] _layerInfos = new LayerInfo[1];
    private int[] _layerStack = new int[4];
    private int _depth;
    private uint _currentLayer;
    private int[] _compositeSpace = [];

    // The open draw-order spaces, innermost last (_spaces[0] is the scene's), a tree for each depth, and the table
    // of node spaces: each one's enclosing space and its offset there, which Finish adds up into orders in layers.
    // _opSpace holds the space of each recorded primitive.
    private Space[] _spaces = new Space[16];
    private BoundsTree?[] _spaceTrees = new BoundsTree?[16];
    private PendingRect[]?[] _pendingAt = new PendingRect[]?[16];
    private int _spaceDepth;
    private int[] _spaceParent = new int[64];
    private uint[] _spaceOffset = new uint[64];
    private int _spaceCount;
    private int[] _opSpace = new int[256];
    private SummaryEntry[] _entryScratch = new SummaryEntry[16 * SummarySize];
    private SummaryRecord[] _summaries = new SummaryRecord[64];
    private int _summaryCount;
    private SummaryEntry[] _summaryEntries = new SummaryEntry[128];
    private int _summaryEntryCount;
    private int _replayedSummary = -1;
    private DissolvedLayer[] _dissolves = [];
    private int _dissolveCount;
    private float[] _alphaFactor = [];
    private bool _sortedByKeys;
    private ulong _sortIndexMask;

    // Sorting scratch, allocated the first time a frame's primitives are out of order and then reused.
    private ulong[] _keys = [];
    private ulong[] _keyScratch = [];
    private bool _finished;

    /// <summary>Creates an empty scene.</summary>
    public Scene()
    {
        Clear();
    }

    /// <summary>The quads, sorted by draw order once <see cref="Finish"/> has run.</summary>
    public ReadOnlySpan<Quad> Quads => (_quadsPermuted ? _quadsSorted : _quads).AsSpan(0, _quadCount);

    /// <summary>The monochrome sprites, sorted by draw order once <see cref="Finish"/> has run.</summary>
    public ReadOnlySpan<MonoSprite> MonoSprites => (_spritesPermuted ? _spritesSorted : _sprites).AsSpan(0, _spriteCount);

    /// <summary>
    /// What a renderer does to the coverage each of <see cref="MonoSprites"/> samples before it blends it, for the sprite's
    /// colour: the text system's (<see cref="ITextSystem.GlyphCorrection"/>). <c>default</c>, a new scene's, does nothing.
    /// </summary>
    public GlyphCorrection GlyphCorrection { get; set; }

    /// <summary>The shadows, sorted by draw order once <see cref="Finish"/> has run.</summary>
    public ReadOnlySpan<ShadowPrimitive> Shadows => (_shadowsPermuted ? _shadowsSorted : _shadows).AsSpan(0, _shadowCount);

    /// <summary>The underlines, sorted by draw order once <see cref="Finish"/> has run.</summary>
    public ReadOnlySpan<Underline> Underlines => (_underlinesPermuted ? _underlinesSorted : _underlines).AsSpan(0, _underlineCount);

    /// <summary>The colour sprites, sorted by draw order once <see cref="Finish"/> has run.</summary>
    public ReadOnlySpan<PolySprite> PolySprites => (_polySpritesPermuted ? _polySpritesSorted : _polySprites).AsSpan(0, _polySpriteCount);

    /// <summary>The filled paths, sorted by draw order once <see cref="Finish"/> has run.</summary>
    public ReadOnlySpan<PathFill> PathFills => (_pathsPermuted ? _pathsSorted : _paths).AsSpan(0, _pathCount);

    /// <summary>
    /// The points of the triangles of <see cref="PathFills"/>, three to a triangle, each relative to the top-left corner of
    /// the bounds of the path that refers to it (<see cref="PathFill.VertexStart"/>).
    /// </summary>
    public ReadOnlySpan<Point> PathVertices => _pathVertices.AsSpan(0, _pathVertexCount);

    /// <summary>The pieces of <see cref="PathFills"/> (<see cref="PathFill.PieceStart"/>).</summary>
    public ReadOnlySpan<PathPiece> PathPieces => _pathPieces.AsSpan(0, _pathPieceCount);

    /// <summary>The paints of the pieces of colour paths (<see cref="PathFill.PaintStart"/>).</summary>
    public ReadOnlySpan<PathPaint> PathPaints => _pathPaints.AsSpan(0, _pathPaintCount);

    /// <summary>The stops of the gradients of <see cref="PathPaints"/> (<see cref="PathPaint.StopStart"/>).</summary>
    public ReadOnlySpan<GradientStop> PathStops => _pathStops.AsSpan(0, _pathStopCount);

    /// <summary>The layer composites, sorted by draw order once <see cref="Finish"/> has run.</summary>
    public ReadOnlySpan<LayerComposite> LayerComposites => (_compositesPermuted ? _compositesSorted : _composites).AsSpan(0, _compositeCount);

    /// <summary>The layer path masks referenced by <see cref="LayerOptions.Mask"/> and <see cref="LayerInfo.Mask"/> (1-based indices).</summary>
    public ReadOnlySpan<LayerMask> LayerMasks => _layerMasks.AsSpan(0, _layerMaskCount);

    /// <summary>The layer effect chains referenced by <see cref="LayerComposite.Effect"/> (1-based indices).</summary>
    public ReadOnlySpan<LayerEffectData> LayerEffects => _layerEffects.AsSpan(0, _layerEffectCount);

    /// <summary>The passes of <see cref="LayerEffects"/>.</summary>
    public ReadOnlySpan<SceneEffectPass> EffectPasses => _effectPasses.AsSpan(0, _effectPassCount);

    /// <summary>The shader parameter pool referenced by <see cref="EffectPasses"/>.</summary>
    public ReadOnlySpan<Vector4> EffectParameters => _effectParams.AsSpan(0, _effectParamCount);

    /// <summary>The content ids of <see cref="Quads"/>, in the same order (see <see cref="PrimitiveIds"/>).</summary>
    internal ReadOnlySpan<ulong> QuadIds => (_quadsPermuted ? _quadIdsSorted : _quadIds).AsSpan(0, _quadCount);

    /// <summary>The content ids of <see cref="MonoSprites"/>, in the same order.</summary>
    internal ReadOnlySpan<ulong> MonoSpriteIds => (_spritesPermuted ? _spriteIdsSorted : _spriteIds).AsSpan(0, _spriteCount);

    /// <summary>The content ids of <see cref="Shadows"/>, in the same order.</summary>
    internal ReadOnlySpan<ulong> ShadowIds => (_shadowsPermuted ? _shadowIdsSorted : _shadowIds).AsSpan(0, _shadowCount);

    /// <summary>The content ids of <see cref="Underlines"/>, in the same order.</summary>
    internal ReadOnlySpan<ulong> UnderlineIds => (_underlinesPermuted ? _underlineIdsSorted : _underlineIds).AsSpan(0, _underlineCount);

    /// <summary>The content ids of <see cref="PolySprites"/>, in the same order.</summary>
    internal ReadOnlySpan<ulong> PolySpriteIds => (_polySpritesPermuted ? _polySpriteIdsSorted : _polySpriteIds).AsSpan(0, _polySpriteCount);

    /// <summary>The content ids of <see cref="PathFills"/>, in the same order.</summary>
    internal ReadOnlySpan<ulong> PathFillIds => (_pathsPermuted ? _pathIdsSorted : _pathIds).AsSpan(0, _pathCount);

    /// <summary>The clip table. Entry zero is the unbounded clip.</summary>
    public ReadOnlySpan<ClipRect> Clips => _clips.AsSpan(0, _clipCount);

    /// <summary>The batches to draw, grouped by layer and in order within each. Valid once <see cref="Finish"/> has run.</summary>
    public ReadOnlySpan<Batch> Batches => _batches.AsSpan(0, _batchCount);

    /// <summary>
    /// The layers, layer zero first. Valid once <see cref="Finish"/> has run; a scene without layers has
    /// exactly one, holding every batch.
    /// </summary>
    public ReadOnlySpan<LayerInfo> Layers => _finished ? _layerInfos.AsSpan(0, _layerCount) : default;

    /// <summary>The number of operations recorded, for replay.</summary>
    internal int OpCount => _opCount;

    /// <summary>The depth of layers currently open.</summary>
    internal int LayerDepth => _depth;

    /// <summary>Removes everything so the scene can be filled for the next frame.</summary>
    public void Clear()
    {
        _quadCount = _culledQuadCount = 0;
        _spriteCount = _culledSpriteCount = 0;
        _shadowCount = _culledShadowCount = 0;
        _underlineCount = _culledUnderlineCount = 0;
        _polySpriteCount = _culledPolySpriteCount = 0;
        _pathCount = _culledPathCount = 0;
        _pathVertexCount = 0;
        _pathPieceCount = 0;
        _pathPaintCount = 0;
        _pathStopCount = 0;
        _compositeCount = 0;
        _layerMaskCount = 0;
        _layerEffectCount = 0;
        _effectPassCount = 0;
        _effectParamCount = 0;
        _quadsPermuted = _spritesPermuted = _shadowsPermuted = _underlinesPermuted = _polySpritesPermuted = _pathsPermuted = _compositesPermuted = false;
        _batchCount = 0;
        _opCount = 0;
        _clipRecordCount = 0;
        _transformRecordCount = 0;
        _placingDepth = 0;
        _clips[0] = Unclipped;
        _clipCount = 1;
        _layers[0] = new LayerRecord { Composite = -1 };
        _layerCount = 1;
        _depth = 0;
        _currentLayer = 0;
        _spaceDepth = 0;
        _spaceCount = 1;
        _summaryCount = 0;
        _summaryEntryCount = 0;
        _replayedSummary = -1;
        _dissolveCount = 0;
        _spaces[0] = NewSpace(0, flat: true, replayed: false);
        _spaces[0].Tree = TreeAt(0);
        _finished = false;
    }

    /// <summary>Adds a clip to the clip table and returns its index.</summary>
    /// <remarks>
    /// The caller is responsible for intersecting nested clips before adding them: an entry stands on its own but for
    /// the entries it chains to (<see cref="ClipRect.Outer"/>, which must come before it), and its
    /// <see cref="ClipRect.Bounds"/> must hold all it lets through. A zero transform or frame (the default) is stored as
    /// the identity, and an empty shape as the bounds.
    /// </remarks>
    public uint AddClip(in ClipRect clip)
    {
        EnsureOpen();
        if (_clipCount == _clips.Length)
            Array.Resize(ref _clips, _clips.Length * 2);
        ref ClipRect entry = ref _clips[_clipCount];
        entry = clip;
        if (entry.Transform.IsZero)
            entry.Transform = DrawTransform.Identity;
        if (entry.Frame.IsZero)
            entry.Frame = DrawTransform.Identity;
        if (entry.Shape.Width <= 0 || entry.Shape.Height <= 0)
            entry.Shape = entry.Bounds;
        if (entry.Outer >= (uint)_clipCount)
            entry.Outer = 0;
        return (uint)_clipCount++;
    }

    /// <summary>A primitive's bounds in its target's pixels: mapped through its clip entry's transform.</summary>
    private Rect OnTarget(in Rect bounds, uint clip)
    {
        if (clip == 0)
            return bounds;
        ref readonly DrawTransform t = ref _clips[clip].Transform;
        return t.Scale == 1 && t.OffsetX == 0 && t.OffsetY == 0 ? bounds : t.Map(bounds);
    }

    /// <summary>
    /// Corner radii carried through a map that keeps rectangles axis-aligned and circles round: scaled, and moved to the
    /// corners their corners land on (a mirror swaps sides, a quarter turn moves each corner to the next).
    /// </summary>
    internal static CornerRadii MapRadii(in CornerRadii radii, in DrawTransform t)
    {
        if (t.IsScaleTranslate)
            return t.M11 == 1 ? radii : radii.Scale(t.M11);
        float s = t.Scale;
        Span<float> mapped = stackalloc float[4];
        Corner(-1, -1, radii.TopLeft, t, s, mapped);
        Corner(1, -1, radii.TopRight, t, s, mapped);
        Corner(1, 1, radii.BottomRight, t, s, mapped);
        Corner(-1, 1, radii.BottomLeft, t, s, mapped);
        return new CornerRadii(mapped[0], mapped[1], mapped[2], mapped[3]);

        static void Corner(float x, float y, float r, in DrawTransform t, float s, Span<float> mapped)
        {
            float mx = t.M11 * x + t.M21 * y, my = t.M12 * x + t.M22 * y;
            int at = my < 0 ? (mx < 0 ? 0 : 1) : (mx < 0 ? 3 : 2);
            mapped[at] = r * s;
        }
    }

    /// <summary>Appends a quad. Quads that are entirely clipped away are dropped.</summary>
    public void Add(Quad quad)
    {
        EnsureOpen();
        if (quad.Background.A > 0 && quad.BorderColor.A > 0 &&
            (quad.BorderWidths.Left > 0 || quad.BorderWidths.Top > 0 || quad.BorderWidths.Right > 0 || quad.BorderWidths.Bottom > 0))
            _spaces[_spaceDepth].SelfOverlap = true; // Its border is drawn over its fill.
        quad.Layer = _currentLayer;
        ulong id = PrimitiveIds.Of(quad);
        if (!TryPlace(1, quad.Bounds, quad.Clip, out quad.Order))
        {
            Record(0, Append(ref _culledQuads, ref _culledQuadIds, ref _culledQuadCount, quad, id) | CulledBit, CurrentSpaceId);
            return;
        }

        Record(0, Append(ref _quads, ref _quadIds, ref _quadCount, quad, id), CurrentSpaceId);
    }

    /// <summary>Appends a monochrome sprite. Sprites that are entirely clipped away are dropped.</summary>
    public void Add(MonoSprite sprite)
    {
        EnsureOpen();
        sprite.Layer = _currentLayer;
        ulong id = PrimitiveIds.Of(sprite);
        if (!TryPlace(3, sprite.Bounds, sprite.Clip, out sprite.Order))
        {
            Record(1, Append(ref _culledSprites, ref _culledSpriteIds, ref _culledSpriteCount, sprite, id) | CulledBit, CurrentSpaceId);
            return;
        }

        Record(1, Append(ref _sprites, ref _spriteIds, ref _spriteCount, sprite, id), CurrentSpaceId);
    }

    /// <summary>Appends a shadow. Shadows that are entirely clipped away are dropped.</summary>
    /// <remarks>The shadow is ordered by its <see cref="ShadowPrimitive.PaintBounds"/>.</remarks>
    public void Add(ShadowPrimitive shadow)
    {
        EnsureOpen();
        shadow.Layer = _currentLayer;
        ulong id = PrimitiveIds.Of(shadow);
        if (!TryPlace(0, shadow.PaintBounds, shadow.Clip, out shadow.Order))
        {
            Record(2, Append(ref _culledShadows, ref _culledShadowIds, ref _culledShadowCount, shadow, id) | CulledBit, CurrentSpaceId);
            return;
        }

        Record(2, Append(ref _shadows, ref _shadowIds, ref _shadowCount, shadow, id), CurrentSpaceId);
    }

    /// <summary>Appends an underline. Underlines that are entirely clipped away are dropped.</summary>
    public void Add(Underline underline)
    {
        EnsureOpen();
        underline.Layer = _currentLayer;
        ulong id = PrimitiveIds.Of(underline);
        if (!TryPlace(2, underline.Bounds, underline.Clip, out underline.Order))
        {
            Record(3, Append(ref _culledUnderlines, ref _culledUnderlineIds, ref _culledUnderlineCount, underline, id) | CulledBit, CurrentSpaceId);
            return;
        }

        Record(3, Append(ref _underlines, ref _underlineIds, ref _underlineCount, underline, id), CurrentSpaceId);
    }

    /// <summary>Appends a colour sprite. Sprites that are entirely clipped away are dropped.</summary>
    public void Add(PolySprite sprite)
    {
        EnsureOpen();
        sprite.Layer = _currentLayer;
        ulong id = PrimitiveIds.Of(sprite);
        if (!TryPlace(4, sprite.Bounds, sprite.Clip, out sprite.Order))
        {
            Record(4, Append(ref _culledPolySprites, ref _culledPolySpriteIds, ref _culledPolySpriteCount, sprite, id) | CulledBit, CurrentSpaceId);
            return;
        }

        Record(4, Append(ref _polySprites, ref _polySpriteIds, ref _polySpriteCount, sprite, id), CurrentSpaceId);
    }

    /// <summary>Appends a path filled with one colour, its pieces and their triangles. Paths that are entirely clipped away are dropped.</summary>
    /// <param name="path">The path; its <see cref="PathFill.PieceStart"/>, <see cref="PathFill.PieceCount"/>, <see cref="PathFill.VertexStart"/> and <see cref="PathFill.PaintStart"/> are set here.</param>
    /// <param name="pieces">Its pieces, in the order they are drawn, without paints.</param>
    /// <param name="triangles">
    /// The points of the pieces' triangles, piece after piece, three to a triangle, relative to the top-left corner of the
    /// path's bounds, which must hold them all.
    /// </param>
    /// <exception cref="ArgumentException">The pieces do not take the points three to a triangle, or have paints.</exception>
    public void Add(PathFill path, ReadOnlySpan<PathPiece> pieces, ReadOnlySpan<Point> triangles) => Add(path, pieces, triangles, [], []);

    /// <summary>
    /// Appends a path, its pieces, their triangles and, for a colour path, their paints and the stops of their gradients.
    /// Paths that are entirely clipped away are dropped.
    /// </summary>
    /// <param name="path">The path; its <see cref="PathFill.PieceStart"/>, <see cref="PathFill.PieceCount"/>, <see cref="PathFill.VertexStart"/> and <see cref="PathFill.PaintStart"/> are set here.</param>
    /// <param name="pieces">Its pieces, in the order they are drawn: all with paints, or all without.</param>
    /// <param name="triangles">
    /// The points of the pieces' triangles, piece after piece, three to a triangle, relative to the top-left corner of the
    /// path's bounds, which must hold them all.
    /// </param>
    /// <param name="paints">The pieces' paints, piece after piece; <see cref="PathPaint.StopStart"/> counts from the start of <paramref name="stops"/> and is moved here.</param>
    /// <param name="stops">The stops of the paints' gradients.</param>
    /// <exception cref="ArgumentException">
    /// The pieces do not take the points three to a triangle or the paints one by one, only some pieces have paints, or a
    /// gradient's stops are not in <paramref name="stops"/>.
    /// </exception>
    public void Add(PathFill path, ReadOnlySpan<PathPiece> pieces, ReadOnlySpan<Point> triangles, ReadOnlySpan<PathPaint> paints, ReadOnlySpan<GradientStop> stops)
    {
        EnsureOpen();
        long total = 0, paintTotal = 0;
        int painted = 0;
        foreach (PathPiece piece in pieces)
        {
            if (piece.VertexCount % 3 != 0)
                throw new ArgumentException("Triangles take three points each.", nameof(pieces));
            total += piece.VertexCount;
            paintTotal += piece.PaintCount;
            if (piece.PaintCount > 0)
                painted++;
        }

        if (total != triangles.Length)
            throw new ArgumentException("The pieces must take every point.", nameof(triangles));
        if (paintTotal != paints.Length)
            throw new ArgumentException("The pieces must take every paint.", nameof(paints));
        if (painted != 0 && painted != pieces.Length)
            throw new ArgumentException("Either every piece has paints or none has.", nameof(pieces));
        TextureId sampled = default;
        foreach (PathPaint paint in paints)
        {
            bool gradient = PathPaint.IsGradient(paint.Kind);
            if (gradient && (paint.StopCount == 0 || (ulong)paint.StopStart + paint.StopCount > (ulong)stops.Length))
                throw new ArgumentException("A gradient's stops must be in the stops given.", nameof(paints));
            if (paint.Kind == PathPaintKind.Image && paint.Texture.Value != 0 && paint.Texture != sampled)
                sampled = sampled.Value == 0 ? paint.Texture : PathFill.SeveralTextures;
        }

        path.SetSampled(sampled);

        path.Layer = _currentLayer;
        path.PieceStart = AppendPieces(pieces);
        path.PieceCount = (uint)pieces.Length;
        path.VertexStart = AppendVertices(triangles);
        path.PaintStart = AppendPaints(paints, stops);
        ulong id = PrimitiveIds.Of(path, pieces, triangles, paints, stops);
        if (!TryPlace(PathRank, path.Bounds, path.Clip, out path.Order))
        {
            Record((int)PrimitiveKind.Path, Append(ref _culledPaths, ref _culledPathIds, ref _culledPathCount, path, id) | CulledBit, CurrentSpaceId);
            return;
        }

        Record((int)PrimitiveKind.Path, Append(ref _paths, ref _pathIds, ref _pathCount, path, id), CurrentSpaceId);
    }

    /// <summary>Appends points to <see cref="PathVertices"/> and returns the index of the first.</summary>
    private uint AppendVertices(ReadOnlySpan<Point> points)
    {
        int start = _pathVertexCount;
        if (_pathVertices.Length - start < points.Length)
            Array.Resize(ref _pathVertices, Math.Max(Math.Max(256, start + points.Length), _pathVertices.Length * 2));
        points.CopyTo(_pathVertices.AsSpan(start));
        _pathVertexCount = start + points.Length;
        return (uint)start;
    }

    /// <summary>Appends pieces to <see cref="PathPieces"/> and returns the index of the first.</summary>
    private uint AppendPieces(ReadOnlySpan<PathPiece> pieces)
    {
        int start = _pathPieceCount;
        if (_pathPieces.Length - start < pieces.Length)
            Array.Resize(ref _pathPieces, Math.Max(Math.Max(16, start + pieces.Length), _pathPieces.Length * 2));
        pieces.CopyTo(_pathPieces.AsSpan(start));
        _pathPieceCount = start + pieces.Length;
        return (uint)start;
    }

    /// <summary>
    /// Appends paints to <see cref="PathPaints"/>, and the stops of their gradients to <see cref="PathStops"/> with their
    /// <see cref="PathPaint.StopStart"/> moved there, and returns the index of the first paint.
    /// </summary>
    private uint AppendPaints(ReadOnlySpan<PathPaint> paints, ReadOnlySpan<GradientStop> stops)
    {
        int start = _pathPaintCount;
        if (paints.IsEmpty)
            return (uint)start;
        int stopStart = _pathStopCount;
        if (_pathStops.Length - stopStart < stops.Length)
            Array.Resize(ref _pathStops, Math.Max(Math.Max(16, stopStart + stops.Length), _pathStops.Length * 2));
        stops.CopyTo(_pathStops.AsSpan(stopStart));
        _pathStopCount = stopStart + stops.Length;
        if (_pathPaints.Length - start < paints.Length)
            Array.Resize(ref _pathPaints, Math.Max(Math.Max(16, start + paints.Length), _pathPaints.Length * 2));
        paints.CopyTo(_pathPaints.AsSpan(start));
        for (int i = start; i < start + paints.Length; i++)
            _pathPaints[i].StopStart += (uint)stopStart;
        _pathPaintCount = start + paints.Length;
        return (uint)start;
    }

    /// <summary>The pieces of a path of this scene.</summary>
    internal ReadOnlySpan<PathPiece> PiecesOf(in PathFill path) => _pathPieces.AsSpan((int)path.PieceStart, (int)path.PieceCount);

    /// <summary>The points of the triangles of a path of this scene.</summary>
    internal ReadOnlySpan<Point> VerticesOf(in PathFill path)
    {
        int count = 0;
        foreach (PathPiece piece in PiecesOf(path))
            count += (int)piece.VertexCount;
        return _pathVertices.AsSpan((int)path.VertexStart, count);
    }

    /// <summary>The pieces of a layer mask of this scene.</summary>
    internal ReadOnlySpan<PathPiece> PiecesOf(in LayerMask mask) => _pathPieces.AsSpan((int)mask.PieceStart, (int)mask.PieceCount);

    /// <summary>The points of the triangles of a layer mask of this scene.</summary>
    internal ReadOnlySpan<Point> VerticesOf(in LayerMask mask)
    {
        int count = 0;
        foreach (PathPiece piece in PiecesOf(mask))
            count += (int)piece.VertexCount;
        return _pathVertices.AsSpan((int)mask.VertexStart, count);
    }

    /// <summary>Appends a layer mask's pieces and triangles and returns its one-based index for <see cref="LayerOptions.Mask"/>.</summary>
    internal uint AddLayerMask(Rect bounds, ReadOnlySpan<PathPiece> pieces, ReadOnlySpan<Point> triangles)
    {
        EnsureOpen();
        if (_layerMaskCount == _layerMasks.Length)
            Array.Resize(ref _layerMasks, Math.Max(4, _layerMasks.Length * 2));
        _layerMasks[_layerMaskCount] = new LayerMask
        {
            Bounds = bounds,
            VisibleClip = Unclipped.Bounds,
            PieceStart = AppendPieces(pieces),
            PieceCount = (uint)pieces.Length,
            VertexStart = AppendVertices(triangles),
            Transform = DrawTransform.Identity,
            IsEmitted = false,
        };
        return (uint)++_layerMaskCount;
    }

    /// <summary>The paints of a path of this scene.</summary>
    internal ReadOnlySpan<PathPaint> PaintsOf(in PathFill path)
    {
        int count = 0;
        foreach (PathPiece piece in PiecesOf(path))
            count += (int)piece.PaintCount;
        return _pathPaints.AsSpan((int)path.PaintStart, count);
    }

    /// <summary>The stops of a path's paints, from the first stop of the first gradient: what its paints' stops count from.</summary>
    internal ReadOnlySpan<GradientStop> StopsOf(ReadOnlySpan<PathPaint> paints, out uint first)
    {
        first = uint.MaxValue;
        uint end = 0;
        foreach (PathPaint paint in paints)
        {
            if (!PathPaint.IsGradient(paint.Kind))
                continue;
            first = Math.Min(first, paint.StopStart);
            end = Math.Max(end, paint.StopStart + paint.StopCount);
        }

        if (first == uint.MaxValue)
        {
            first = 0;
            return [];
        }

        return _pathStops.AsSpan((int)first, (int)(end - first));
    }

    /// <summary>Copies a path's pieces, points, paints and stops from the scene it was recorded in, pointing it at the copies.</summary>
    private void CopyPathData(ref PathFill path, Scene source)
    {
        ReadOnlySpan<PathPiece> pieces = source.PiecesOf(path);
        ReadOnlySpan<Point> points = source.VerticesOf(path);
        ReadOnlySpan<PathPaint> paints = source.PaintsOf(path);
        path.PieceStart = AppendPieces(pieces);
        path.VertexStart = AppendVertices(points);
        if (paints.IsEmpty)
        {
            path.PaintStart = (uint)_pathPaintCount;
            return;
        }

        ReadOnlySpan<GradientStop> stops = source.StopsOf(paints, out uint first);
        int start = _pathPaintCount;
        path.PaintStart = AppendPaints(paints, stops);
        for (int i = start; i < _pathPaintCount; i++)
        {
            if (PathPaint.IsGradient(_pathPaints[i].Kind))
                _pathPaints[i].StopStart -= first;
        }
    }

    /// <summary>
    /// Appends a 2D effect chain to this scene, converting radii and sample reaches to device pixels and computing
    /// per-pass intermediate margins and total backdrop reach. Returns its one-based index for <see cref="LayerOptions.Effect"/>.
    /// </summary>
    public uint AddLayerEffect(ReadOnlySpan<EffectPass> passes, ReadOnlySpan<Vector4> parameters = default, float logicalScale = 1)
    {
        EnsureOpen();
        if (passes.IsEmpty || passes.Length > EffectPass.MaxPasses)
            throw new ArgumentException("Effect chains require between 1 and EffectPass.MaxPasses passes.", nameof(passes));
        if (float.IsNaN(logicalScale) || float.IsInfinity(logicalScale) || logicalScale <= 0)
            throw new ArgumentOutOfRangeException(nameof(logicalScale), logicalScale, "Logical scale must be finite and positive.");

        bool readsBackdrop = EffectPass.ValidateChain(passes, parameters);

        bool appendComposite = passes[passes.Length - 1].KindCode == EffectPass.KindBlur;
        int totalCount = passes.Length + (appendComposite ? 1 : 0);
        int passStart = _effectPassCount;
        EnsureEffectPassCapacity(passStart + totalCount);
        for (int i = 0; i < passes.Length; i++)
        {
            ref readonly EffectPass p = ref passes[i];
            int paramStart = p.KindCode == EffectPass.KindShader && p.ParamCount > 0
                ? AppendEffectParameters(parameters.Slice(p.ParamOffset, p.ParamCount))
                : 0;
            float value = p.KindCode == EffectPass.KindComposite ? 0 : p.Value * logicalScale;
            _effectPasses[passStart + i] = new SceneEffectPass(
                p.KindCode, p.ScaleDivisor == 0 ? (byte)1 : p.ScaleDivisor,
                ResolveSource(p.Input0, i), ResolveSource(p.Input1, i),
                value, 0, p.ShaderRef, paramStart, p.ParamCount, p.ReplacesBackdrop);
        }

        if (appendComposite)
        {
            EffectSource previous = EffectSource.Pass(passes.Length - 1);
            _effectPasses[passStart + passes.Length] = readsBackdrop
                ? new SceneEffectPass(SceneEffectPass.CompositeKind, 1, EffectSource.Content, previous, 0, 0, null, 0, 0)
                : new SceneEffectPass(SceneEffectPass.CompositeKind, 1, previous, EffectSource.None, 0, 0, null, 0, 0);
        }

        _effectPassCount = passStart + totalCount;
        ComputeEffectReachAndFlags(passStart, totalCount, out float backdropReach, out byte flags);
        return AppendLayerEffect(new LayerEffectData(passStart, totalCount, backdropReach, logicalScale, flags));

        static EffectSource ResolveSource(EffectSource source, int index) =>
            source.IsPrevious ? EffectSource.Pass(index - 1) : source;
    }

    private uint AppendLayerEffect(LayerEffectData data)
    {
        if (_layerEffectCount == _layerEffects.Length)
            Array.Resize(ref _layerEffects, Math.Max(8, _layerEffects.Length * 2));
        _layerEffects[_layerEffectCount] = data;
        return (uint)++_layerEffectCount;
    }

    private int AppendEffectParameters(ReadOnlySpan<Vector4> parameters)
    {
        int start = _effectParamCount;
        if (_effectParams.Length - start < parameters.Length)
            Array.Resize(ref _effectParams, Math.Max(Math.Max(16, start + parameters.Length), _effectParams.Length * 2));
        parameters.CopyTo(_effectParams.AsSpan(start));
        _effectParamCount = start + parameters.Length;
        return start;
    }

    private void EnsureEffectPassCapacity(int required)
    {
        if (_effectPasses.Length < required)
            Array.Resize(ref _effectPasses, Math.Max(Math.Max(16, required), _effectPasses.Length * 2));
    }

    private void ComputeEffectReachAndFlags(int passStart, int count, out float backdropReach, out byte flags)
    {
        Span<float> need = stackalloc float[EffectPass.MaxPasses + 1];
        need.Slice(0, count).Clear();
        backdropReach = 0;
        flags = 0;

        for (int i = count - 1; i >= 0; i--)
        {
            ref SceneEffectPass pass = ref _effectPasses[passStart + i];
            float stepReach = pass.Kind switch
            {
                SceneEffectPass.BlurKind => LayerComposite.ComputeBlurReach(pass.Value),
                SceneEffectPass.ShaderKind => pass.Value,
                _ => 0,
            };
            if (pass.Kind == SceneEffectPass.ShaderKind)
                flags |= LayerEffectData.HasCustomShaderFlag;

            float totalNeed = need[i] + stepReach;
            AccumulateInput(pass.Input0, totalNeed, need, ref backdropReach, ref flags);
            AccumulateInput(pass.Input1, totalNeed, need, ref backdropReach, ref flags);
        }

        for (int i = 0; i < count; i++)
        {
            ref SceneEffectPass pass = ref _effectPasses[passStart + i];
            pass = new SceneEffectPass(pass.Kind, pass.ScaleDivisor, pass.Input0, pass.Input1, pass.Value,
                need[i], pass.Shader, pass.ParamStart, pass.ParamCount, pass.ReplacesBackdrop);
        }

        static void AccumulateInput(EffectSource input, float totalNeed, Span<float> need, ref float backdropReach, ref byte flags)
        {
            if (input.IsBackdrop)
            {
                flags |= LayerEffectData.ReadsBackdropFlag;
                backdropReach = MathF.Max(backdropReach, totalNeed);
            }
            else if (input.IsContent)
            {
                flags |= LayerEffectData.ReadsContentFlag;
            }
            else if (input.TryGetPass(out int target) && target < need.Length)
            {
                need[target] = MathF.Max(need[target], totalNeed);
            }
        }
    }

    private uint ScaleLayerEffect(uint effectIndex, float scale)
    {
        LayerEffectData src = _layerEffects[(int)effectIndex - 1];
        int count = src.PassCount;
        int passStart = _effectPassCount;
        EnsureEffectPassCapacity(passStart + count);
        for (int i = 0; i < count; i++)
        {
            ref readonly SceneEffectPass sp = ref _effectPasses[src.PassStart + i];
            float value = sp.Kind == SceneEffectPass.CompositeKind ? 0 : sp.Value * scale;
            _effectPasses[passStart + i] = new SceneEffectPass(
                sp.Kind, sp.ScaleDivisor, sp.Input0, sp.Input1, value, 0, sp.Shader, sp.ParamStart, sp.ParamCount, sp.ReplacesBackdrop);
        }
        _effectPassCount = passStart + count;
        ComputeEffectReachAndFlags(passStart, count, out float backdropReach, out byte flags);
        return AppendLayerEffect(new LayerEffectData(passStart, count, backdropReach, src.LogicalScale * scale, flags));
    }

    /// <summary>
    /// Starts a layer: what is added until the matching <see cref="PopLayer"/> is drawn into an offscreen
    /// target and composited back as one primitive, with <paramref name="options"/>.
    /// </summary>
    /// <remarks>
    /// Layers cost an offscreen pass each and should be rare: a group opacity, a rounded clip of a
    /// composited result, or an effect layer. A layer may be opened inside another.
    /// </remarks>
    public void PushLayer(in LayerOptions options)
    {
        EnsureOpen();
        OpenLayer(options);
        bool flat = _spaces[_spaceDepth].Flat;
        ref Space space = ref PushSpace();
        space = NewSpace(0, flat, replayed: false);
        space.Tree = TreeAt(_spaceDepth);
    }

    /// <summary>
    /// Ends the innermost layer and appends its <see cref="LayerComposite"/> to the layer around it. A layer
    /// with no visible content and no backdrop blur, or with zero opacity, produces no composite.
    /// </summary>
    /// <exception cref="InvalidOperationException">No layer is open.</exception>
    public void PopLayer()
    {
        EnsureOpen();
        if (_depth == 0)
            throw new InvalidOperationException("No layer is open.");

        // The layer's own space ends; what it held orders the composite in the space around it.
        ref Space inner = ref _spaces[_spaceDepth];
        Rect content = inner.Placed != 0 ? new Rect(inner.PlacedMinX, inner.PlacedMinY, inner.PlacedMaxX - inner.PlacedMinX, inner.PlacedMaxY - inner.PlacedMinY) : default;
        _spaceDepth--;
        ref Space space = ref _spaces[_spaceDepth];
        if (space.Flat)
        {
            CloseLayer(0, content, space: -1);
            return;
        }

        // The composite, or what a dissolved layer held, is placed in the space around it: what waits there goes first.
        if (space.DeferFrom >= 0)
            Materialize(_spaceDepth);
        if (CanDissolve(inner))
        {
            Dissolve(inner, Placed(space, content));
            return;
        }

        Rect box = Placed(space, CompositeOrderBox(_layers[(int)_currentLayer].Options, content));
        uint order = box.IsEmpty ? 1 : PlaceAt(_spaceDepth, box, LayerRank);
        AddItem(_spaceDepth, box, order, LayerRank, Key(order, LayerRank));
        CloseLayer(order, content, space.Id);
    }

    /// <summary>
    /// Whether the innermost layer, whose space has just ended, can be drawn without an offscreen pass: it only fades
    /// (no shape, no effect), opens no layer inside it, and nothing in it overlaps anything else in it, so that
    /// drawing each primitive with its alpha multiplied by the opacity gives the pixels the layer would.
    /// </summary>
    private bool CanDissolve(in Space inner)
    {
        ref readonly LayerRecord layer = ref _layers[(int)_currentLayer];
        ref readonly LayerOptions options = ref layer.Options;
        return !inner.SelfOverlap && !layer.HasInnerLayer && !options.HasShape && options.Effect == 0 &&
            options.Mask == 0 && options.Opacity > 0 && options.Opacity < 1;
    }

    /// <summary>
    /// Ends the innermost layer without a composite: what it holds is placed in the space around it as one group at one
    /// order, as its composite would have been, and drawn into the layer around it with its alpha multiplied by the
    /// opacity (by <see cref="Finish"/>, in the arrays it sorts; the record keeps the primitives as painted). The push
    /// operation becomes an <see cref="OpDissolve"/> over what follows it, which a replay repeats.
    /// </summary>
    private void Dissolve(in Space inner, in Rect content)
    {
        int id = (int)_currentLayer;
        ref LayerRecord layer = ref _layers[id];
        int pushOp = layer.PushOp;
        float opacity = layer.Options.Opacity;
        bool hasContent = layer.HasContent;
        var visible = new Rect(layer.MinX, layer.MinY, layer.MaxX - layer.MinX, layer.MaxY - layer.MinY);
        _depth--;
        _currentLayer = (uint)_layerStack[_depth];
        _layerCount--; // It is the last layer opened: none was opened inside it.

        ref Space space = ref _spaces[_spaceDepth];
        uint order = 1;
        if (!content.IsEmpty)
        {
            int low = inner.LowRank, high = inner.HighRank;
            ulong top = FindMaxAt(_spaceDepth, content);
            uint highest = (uint)(top >> 3);
            if (highest != 0)
            {
                space.SelfOverlap = true;
                order = (uint)low >= (uint)(top & 7) ? highest : highest + 1;
            }

            ulong key = Key(order, high);
            InsertAt(_spaceDepth, content, key);
            AddItem(_spaceDepth, content, order, low, key);
        }

        // Everything inside was placed at order one of the layer's space (nothing overlapped): it moves to this order of
        // the space around it, into the layer around it.
        int spaceId = space.Id;
        uint parent = _currentLayer;
        for (int i = pushOp + 1; i < _opCount; i++)
        {
            uint op = _ops[i];
            int kind = KindOf(op);
            if (kind == OpSpaceEnd)
            {
                _summaries[op & IndexMask].Base = order - 1;
                _opSpace[i] = spaceId;
                continue;
            }

            if (!IsPrimitive(kind))
                continue;
            _opSpace[i] = spaceId;
            int index = (int)(op & IndexMask);
            bool culled = (op & CulledBit) != 0;
            switch (kind)
            {
                case 0: { ref Quad p = ref culled ? ref _culledQuads[index] : ref _quads[index]; p.Order = order; p.Layer = parent; break; }
                case 1: { ref MonoSprite p = ref culled ? ref _culledSprites[index] : ref _sprites[index]; p.Order = order; p.Layer = parent; break; }
                case 2: { ref ShadowPrimitive p = ref culled ? ref _culledShadows[index] : ref _shadows[index]; p.Order = order; p.Layer = parent; break; }
                case 3: { ref Underline p = ref culled ? ref _culledUnderlines[index] : ref _underlines[index]; p.Order = order; p.Layer = parent; break; }
                case 4: { ref PolySprite p = ref culled ? ref _culledPolySprites[index] : ref _polySprites[index]; p.Order = order; p.Layer = parent; break; }
                default: { ref PathFill p = ref culled ? ref _culledPaths[index] : ref _paths[index]; p.Order = order; p.Layer = parent; break; }
            }
        }

        _ops[pushOp] = ((uint)OpDissolve << 28) | AddDissolve(pushOp + 1, _opCount, opacity);
        if (hasContent)
            AddLayerContent(visible);
    }

    private uint AddDissolve(int first, int end, float opacity)
    {
        if (_dissolveCount == _dissolves.Length)
            Array.Resize(ref _dissolves, Math.Max(4, _dissolves.Length * 2));
        _dissolves[_dissolveCount] = new DissolvedLayer { First = first, End = end, Opacity = opacity };
        return CheckIndex(_dissolveCount++);
    }

    /// <summary>
    /// Repeats a dissolved layer of a replayed range: the operations after it, as many as it covered then, are drawn at
    /// its opacity. <paramref name="index"/> is the operation's index in <paramref name="source"/>.
    /// </summary>
    internal void AddReplayedDissolve(Scene source, uint op, int index)
    {
        ref readonly DissolvedLayer old = ref source._dissolves[op & IndexMask];
        _layers[(int)_currentLayer].HasInnerLayer = true; // As the layer it was, when painted, marked the layer around it,
        _layerPushes++; // and counted as a layer opened (Scene.Culling.cs).
        int first = _opCount + 1;
        Record(OpDissolve, AddDissolve(first, first + (old.End - (index + 1)), old.Opacity), 0);
    }

    /// <summary>
    /// The rectangle a composite is ordered by outside a flat space: its shape, or else the raw bounds of its content;
    /// grown by any backdrop read reach.
    /// </summary>
    private Rect CompositeOrderBox(in LayerOptions options, in Rect content)
    {
        Rect box = options.HasShape ? options.Shape.Bounds
            : options.Mask != 0 && options.Mask <= (uint)_layerMaskCount ? OutwardsOf(_layerMasks[(int)options.Mask - 1].Bounds)
            : content;
        if (options.Effect == 0 || box.IsEmpty)
            return box;
        ref readonly LayerEffectData effect = ref _layerEffects[(int)options.Effect - 1];
        if (!effect.ReadsBackdrop || !(effect.BackdropReach > 0))
            return box;
        float margin = effect.BackdropReach;
        return new Rect(box.X - margin, box.Y - margin, box.Width + 2 * margin, box.Height + 2 * margin);
    }

    /// <summary>The bookkeeping of a layer's start: its record and the layer stack.</summary>
    private void OpenLayer(in LayerOptions options)
    {
        if (_layerCount == _layers.Length)
            Array.Resize(ref _layers, _layers.Length * 2);
        int id = _layerCount++;
        _layers[id] = new LayerRecord
        {
            Options = options,
            Parent = (int)_currentLayer,
            MinX = float.MaxValue,
            MinY = float.MaxValue,
            MaxX = float.MinValue,
            MaxY = float.MinValue,
            Composite = -1,
        };

        _layers[(int)_currentLayer].HasInnerLayer = true;
        _layers[id].PushOp = _opCount;
        _layerPushes++;
        _depth++;
        if (_depth == _layerStack.Length)
            Array.Resize(ref _layerStack, _layerStack.Length * 2);
        _layerStack[_depth] = id;
        _currentLayer = (uint)id;
        Record(OpLayerPush, CheckIndex(id), 0);
    }

    /// <summary>
    /// The bookkeeping of a layer's end and its composite, if anything is drawn. <paramref name="space"/> is the space
    /// the composite's <paramref name="order"/> is in, zero if it is the layer's own order, or -1 to place the composite
    /// now in a flat space by its visible bounds.
    /// </summary>
    private void CloseLayer(uint order, in Rect content, int space)
    {
        int id = (int)_currentLayer;
        _depth--;
        _currentLayer = (uint)_layerStack[_depth];
        Record(OpLayerPop, (uint)id, 0);

        ref LayerRecord layer = ref _layers[id];
        layer.CompositeOrder = order;
        layer.CompositeSpace = Math.Max(0, space);
        layer.OrderContent = content;
        ref readonly LayerOptions options = ref layer.Options;
        float opacity = Math.Clamp(options.Opacity, 0, 1);
        uint effectIndex = options.Effect;
        LayerEffectData effect = effectIndex != 0 ? _layerEffects[(int)effectIndex - 1] : default;
        bool hasEffect = effectIndex != 0;
        bool backdrop = effect.ReadsBackdrop;
        bool custom = effect.HasCustomShader;
        if (opacity <= 0 || (!layer.HasContent && !backdrop && !custom) || ((backdrop || custom) && !options.HasShape && !layer.HasContent))
            return;

        Rect visible = default;
        if (layer.HasContent)
        {
            float left = MathF.Floor(layer.MinX), top = MathF.Floor(layer.MinY);
            visible = new Rect(left, top, MathF.Ceiling(layer.MaxX) - left, MathF.Ceiling(layer.MaxY) - top);
        }

        // The content was drawn into the layer through its clips' transforms, so the composite is in the target's
        // pixels: under a transform its clip is an entry of its own without one, and its shape is mapped.
        uint clip = options.Clip;
        Rect shape = options.Shape.Bounds;
        CornerRadii shapeRadii = options.Shape.CornerRadii;
        uint maskIndex = options.Mask;
        Rect maskBounds = maskIndex != 0 && maskIndex <= (uint)_layerMaskCount ? _layerMasks[(int)maskIndex - 1].Bounds : default;
        bool hasShape = options.HasShape;
        bool boxOnly = clip != 0 && options.IsContentClipped && !hasEffect && _clips[clip].NeedsShape;
        if (clip != 0 && _clips[clip].Transform is { IsIdentity: false } transform)
        {
            ClipRect around = boxOnly ? new ClipRect { Bounds = _clips[clip].Bounds } : _clips[clip];
            around.Transform = DrawTransform.Identity;
            clip = AddUnpushedClip(around);
            if (hasShape && !transform.IsRectilinearSimilarity)
            {
                // A turned, skewed or unevenly scaled shape is no rounded rectangle of the target's: it confines the
                // composite as a clip in its own frame, chained to the clip around it, over the box it covers.
                Rect box = transform.Map(shape);
                clip = AddUnpushedClip(new ClipRect
                {
                    Bounds = OutwardsOf(box).Intersect(around.Bounds),
                    CornerRadii = shapeRadii,
                    Shape = shape,
                    Frame = transform.Inverse(),
                    Outer = clip,
                });
                shape = OutwardsOf(box);
                shapeRadii = default;
                hasShape = false;
            }
            else
            {
                shape = transform.Map(shape);
                shapeRadii = MapRadii(shapeRadii, transform);
            }

            if (maskIndex != 0 && maskIndex <= (uint)_layerMaskCount)
            {
                _layerMasks[(int)maskIndex - 1].Transform = transform;
                maskBounds = transform.Map(maskBounds);
            }

            if (hasEffect && transform.Scale != 1)
            {
                effectIndex = ScaleLayerEffect(effectIndex, transform.Scale);
                effect = _layerEffects[(int)effectIndex - 1];
            }
        }
        else if (boxOnly)
        {
            clip = AddUnpushedClip(new ClipRect { Bounds = _clips[clip].Bounds });
        }

        var composite = new LayerComposite
        {
            Clip = clip,
            Layer = _currentLayer,
            Source = (uint)id,
            Bounds = options.HasShape ? shape : maskIndex != 0 ? maskBounds : visible,
            CornerRadii = hasShape ? shapeRadii : default,
            ContentBounds = visible,
            Opacity = opacity,
            BackdropReach = backdrop ? effect.BackdropReach : 0,
            Flags = (hasShape ? LayerComposite.ShapeFlag : 0) |
                    (backdrop ? LayerComposite.BackdropFlag : 0) |
                    (hasEffect ? LayerComposite.EffectFlag : 0) |
                    (maskIndex != 0 ? LayerComposite.PathMaskFlag : 0),
            Effect = effectIndex,
        };

        if (space >= 0)
        {
            composite.Order = order;
            if (!IsVisible(composite.PaintBounds, composite.Clip, out Rect shown))
                return;
            AddLayerContent(shown);
        }
        else if (!backdrop)
        {
            if (!TryPlace(LayerRank, composite.PaintBounds, composite.Clip, out composite.Order))
                return;
        }
        else
        {
            // A backdrop-reading composite reads beyond the clip that confines what it writes: by its reach around the
            // part of its bounds the clip leaves, so it is ordered by that, not by what is visible of it.
            if (!IsVisible(composite.PaintBounds, composite.Clip, out Rect shown))
                return;
            Rect b = composite.Bounds;
            Rect written = Outwards(b.X - 1, b.Y - 1, b.Right + 1, b.Bottom + 1);
            if (composite.Clip != 0)
            {
                ref readonly Rect c = ref _clips[composite.Clip].Bounds;
                written = written.Intersect(Outwards(c.X, c.Y, c.Right, c.Bottom));
            }

            float reach = composite.BackdropReach;
            Rect read = written.IsEmpty ? shown : new Rect(written.X - reach, written.Y - reach, written.Width + 2 * reach, written.Height + 2 * reach);
            composite.Order = PlaceAt(_spaceDepth, read, LayerRank);
            AddLayerContent(shown);
        }

        if (maskIndex != 0 && maskIndex <= (uint)_layerMaskCount)
        {
            ref LayerMask mask = ref _layerMasks[(int)maskIndex - 1];
            mask.VisibleClip = clip != 0 ? _clips[clip].Bounds : Unclipped.Bounds;
            mask.IsEmitted = true;
        }

        layer.Composite = _compositeCount;
        if (_compositeSpace.Length <= _compositeCount)
            Array.Resize(ref _compositeSpace, Math.Max(16, _compositeCount * 2));
        _compositeSpace[_compositeCount] = layer.CompositeSpace;
        Append(ref _composites, ref _compositeCount, composite);
        if (backdrop)
            _layers[(int)_currentLayer].HasBackdrop = true;
    }

    /// <summary>Sorts the primitives by draw order and builds <see cref="Batches"/> and <see cref="Layers"/>.</summary>
    /// <exception cref="InvalidOperationException">A layer is still open.</exception>
    public void Finish()
    {
        if (_finished)
            return;
        if (_depth != 0)
            throw new InvalidOperationException("A layer is still open; every PushLayer needs a PopLayer.");
        _finished = true;
        BeginVersions();
        _finishedPathVertexCount = _pathVertexCount;
        if (_spaceCount > 1)
            ResolveOrders();

        bool layered = _layerCount > 1;
        bool dissolved = _dissolveCount > 0;
        _quadsPermuted = Sort(_quads, _quadIds, _quadCount, ref _quadsSorted, ref _quadIdsSorted, ref _quadSortedAt, layered, dissolved);
        _quadsByKeys = _sortedByKeys;
        if (dissolved)
            ApplyDissolves(0, _quadCount);
        _spritesPermuted = Sort(_sprites, _spriteIds, _spriteCount, ref _spritesSorted, ref _spriteIdsSorted, ref _spriteSortedAt, layered, dissolved);
        _spritesByKeys = _sortedByKeys;
        if (dissolved)
            ApplyDissolves(1, _spriteCount);

        if (!layered && _shadowCount == 0 && _underlineCount == 0 && _polySpriteCount == 0 && _pathCount == 0)
        {
            BatchQuadsAndSprites();
            _layerInfos[0] = new LayerInfo(0, -1, 0, _batchCount, false);
            return;
        }

        _shadowsPermuted = Sort(_shadows, _shadowIds, _shadowCount, ref _shadowsSorted, ref _shadowIdsSorted, ref _shadowSortedAt, layered, dissolved);
        _shadowsByKeys = _sortedByKeys;
        if (dissolved)
            ApplyDissolves(2, _shadowCount);
        _underlinesPermuted = Sort(_underlines, _underlineIds, _underlineCount, ref _underlinesSorted, ref _underlineIdsSorted, ref _underlineSortedAt, layered, dissolved);
        _underlinesByKeys = _sortedByKeys;
        if (dissolved)
            ApplyDissolves(3, _underlineCount);
        _polySpritesPermuted = Sort(_polySprites, _polySpriteIds, _polySpriteCount, ref _polySpritesSorted, ref _polySpriteIdsSorted, ref _polySpriteSortedAt, layered, dissolved);
        _polySpritesByKeys = _sortedByKeys;
        if (dissolved)
            ApplyDissolves(4, _polySpriteCount);
        _pathsPermuted = Sort(_paths, _pathIds, _pathCount, ref _pathsSorted, ref _pathIdsSorted, ref _pathSortedAt, layered, dissolved);
        _pathsByKeys = _sortedByKeys;
        if (dissolved)
            ApplyDissolves(6, _pathCount);
        ulong[] noIds = [];
        int[] noIndex = [];
        _compositesPermuted = Sort(_composites, noIds, _compositeCount, ref _compositesSorted, ref noIds, ref noIndex, layered, false);
        BatchAllKinds();
    }

    /// <summary>The batches of a scene with only quads and monochrome sprites and no layers.</summary>
    private void BatchQuadsAndSprites()
    {
        ReadOnlySpan<Quad> quads = Quads;
        ReadOnlySpan<MonoSprite> sprites = MonoSprites;
        int qi = 0;
        int si = 0;
        while (qi < quads.Length || si < sprites.Length)
        {
            uint quadOrder = qi < quads.Length ? quads[qi].Order : uint.MaxValue;
            uint spriteOrder = si < sprites.Length ? sprites[si].Order : uint.MaxValue;

            if (quadOrder <= spriteOrder)
            {
                // Quads come before sprites within an order, so every quad up to and including the next
                // sprite's order can go out before that sprite.
                int start = qi;
                while (qi < quads.Length && quads[qi].Order <= spriteOrder)
                    qi++;
                AddBatch(new Batch(PrimitiveKind.Quad, start, qi - start, default));
            }
            else
            {
                int start = si;
                TextureId texture = sprites[si].Texture;
                while (si < sprites.Length && sprites[si].Order < quadOrder && sprites[si].Texture == texture)
                    si++;
                AddBatch(new Batch(PrimitiveKind.MonoSprite, start, si - start, texture));
            }
        }
    }

    /// <summary>
    /// The batches of any scene: a merge of every kind by (layer, order, rank), each batch taking as many
    /// consecutive primitives of its kind as come before the next primitive of any other kind.
    /// </summary>
    private void BatchAllKinds()
    {
        Span<int> cursor = stackalloc int[RankCount];
        Span<int> count = stackalloc int[RankCount];
        count[0] = _shadowCount;
        count[1] = _quadCount;
        count[2] = _underlineCount;
        count[3] = _spriteCount;
        count[4] = _polySpriteCount;
        count[5] = _compositeCount;
        count[6] = _pathCount;

        if (_layerInfos.Length < _layerCount)
            _layerInfos = new LayerInfo[Math.Max(_layerCount, _layerInfos.Length * 2)];
        for (int l = 0; l < _layerCount; l++)
        {
            ref LayerRecord record = ref _layers[l];
            _layerInfos[l] = new LayerInfo(record.Parent, -1, 0, 0, record.HasBackdrop) { Mask = record.Options.Mask };
        }

        ReadOnlySpan<LayerComposite> composites = LayerComposites;
        for (int c = 0; c < composites.Length; c++)
            _layerInfos[(int)composites[c].Source] = _layerInfos[(int)composites[c].Source] with { Composite = c };

        // Each kind's next key, kept here and recomputed only for the kind a batch advanced.
        Span<ulong> head = stackalloc ulong[RankCount];
        for (int r = 0; r < RankCount; r++)
            head[r] = count[r] > 0 ? MergeKey(r, 0) : ulong.MaxValue;
        while (true)
        {
            int rank = -1;
            ulong lowest = ulong.MaxValue;
            ulong second = ulong.MaxValue;
            for (int r = 0; r < RankCount; r++)
            {
                ulong key = head[r];
                if (key < lowest)
                {
                    second = lowest;
                    lowest = key;
                    rank = r;
                }
                else if (key < second)
                {
                    second = key;
                }
            }

            if (rank < 0)
                break;

            int start = cursor[rank];
            uint layer = (uint)(lowest >> 40);
            TextureId texture = default;
            int i = start + 1;
            switch (rank)
            {
                case 0: i = RunEnd(Shadows, i, rank, layer, texture, second); break;
                case 1: i = RunEnd(Quads, i, rank, layer, texture, second); break;
                case 2: i = RunEnd(Underlines, i, rank, layer, texture, second); break;
                case 3: texture = MonoSprites[start].Texture; i = RunEnd(MonoSprites, i, rank, layer, texture, second); break;
                case 4: texture = PolySprites[start].Texture; i = RunEnd(PolySprites, i, rank, layer, texture, second); break;
                case PathRank: i = RunEnd(PathFills, i, rank, layer, texture, second); break;
                default: break; // A layer's composite is a batch of its own.
            }

            cursor[rank] = i;
            head[rank] = i < count[rank] ? MergeKey(rank, i) : ulong.MaxValue;
            ref LayerInfo info = ref _layerInfos[(int)layer];
            if (info.BatchCount == 0)
                info = info with { BatchStart = _batchCount };
            info = info with { BatchCount = info.BatchCount + 1 };
            AddBatch(new Batch((PrimitiveKind)KindOfRank[rank], start, i - start, texture) { Layer = (int)layer });
        }
    }

    /// <summary>
    /// The end of a batch of one kind from <paramref name="i"/>: the first primitive in another layer, with another
    /// texture, or whose merge key is not below <paramref name="second"/>, the lowest key of the other kinds.
    /// </summary>
    private static int RunEnd<T>(ReadOnlySpan<T> items, int i, int rank, uint layer, TextureId texture, ulong second)
        where T : struct, IScenePrimitive
    {
        for (; i < items.Length; i++)
        {
            // Not a readonly reference: members of a generic struct called through one copy the whole struct each time.
            ref T p = ref Unsafe.AsRef(in items[i]);
            if (p.SortLayer != layer || p.SampledTexture != texture || (((ulong)layer << 40) | ((ulong)p.SortOrder << 3) | (uint)rank) >= second)
                break;
        }

        return i;
    }

    private ulong MergeKey(int rank, int index)
    {
        uint layer, order;
        switch (rank)
        {
            case 0: { ref readonly ShadowPrimitive p = ref Shadows[index]; layer = p.Layer; order = p.Order; break; }
            case 1: { ref readonly Quad p = ref Quads[index]; layer = p.Layer; order = p.Order; break; }
            case 2: { ref readonly Underline p = ref Underlines[index]; layer = p.Layer; order = p.Order; break; }
            case 3: { ref readonly MonoSprite p = ref MonoSprites[index]; layer = p.Layer; order = p.Order; break; }
            case 4: { ref readonly PolySprite p = ref PolySprites[index]; layer = p.Layer; order = p.Order; break; }
            case PathRank: { ref readonly PathFill p = ref PathFills[index]; layer = p.Layer; order = p.Order; break; }
            default: { ref readonly LayerComposite p = ref LayerComposites[index]; layer = p.Layer; order = p.Order; break; }
        }

        return ((ulong)layer << 40) | ((ulong)order << 3) | (uint)rank;
    }

    private void EnsureOpen()
    {
        if (_finished)
            throw new InvalidOperationException("The scene is finished; call Clear before adding to it.");
    }

    private void AddBatch(Batch batch)
    {
        if (_batchCount == _batches.Length)
            Array.Resize(ref _batches, _batches.Length * 2);
        _batches[_batchCount++] = batch;
    }

    private void Record(int kind, uint payload, int space)
    {
        if (_opCount == _ops.Length)
        {
            Array.Resize(ref _ops, _ops.Length * 2);
            Array.Resize(ref _opSpace, _ops.Length);
        }

        _opSpace[_opCount] = space;
        _ops[_opCount++] = ((uint)kind << 28) | payload;
    }

    /// <summary>Appends a primitive and its content id, growing both arrays together.</summary>
    private static uint Append<T>(ref T[] items, ref ulong[] ids, ref int count, in T item, ulong id)
        where T : struct
    {
        if (count == items.Length)
            Array.Resize(ref items, Math.Max(16, items.Length * 2));
        if (ids.Length < items.Length)
            Array.Resize(ref ids, items.Length);
        items[count] = item;
        ids[count] = id;
        return CheckIndex(count++);
    }

    private static uint Append<T>(ref T[] items, ref int count, in T item)
        where T : struct
    {
        if (count == items.Length)
            Array.Resize(ref items, Math.Max(16, items.Length * 2));
        items[count] = item;
        return CheckIndex(count++);
    }

    /// <summary>
    /// An index for the record, whose operations keep it in the 27 bits below <see cref="CulledBit"/>: more of one kind
    /// would be read back as another entry, culled, so it is refused.
    /// </summary>
    /// <exception cref="NotSupportedException">The index does not fit.</exception>
    internal static uint CheckIndex(int index) => (uint)index <= IndexMask
        ? (uint)index
        : throw new NotSupportedException("A scene records at most 134,217,728 primitives of one kind, clips, layers, summaries or dissolved layers.");

    /// <summary>
    /// Assigns a draw order in the open space and reports whether the primitive is visible. In a flat space (the
    /// scene filled directly) the order is placed by the visible bounds, and a primitive its clip drops gets none. In a
    /// node's space every primitive is placed by its raw bounds, visible or not (see <see cref="BeginSpace"/>).
    /// </summary>
    private bool TryPlace(int rank, in Rect bounds, uint clip, out uint order)
    {
        ref Space space = ref _spaces[_spaceDepth];
        if (space.Flat)
        {
            Rect shown = clip == 0 ? bounds : OnTarget(bounds, clip).Intersect(_clips[clip].Bounds);
            if (shown.IsEmpty)
            {
                order = 0;
                return false;
            }

            order = PlaceAt(_spaceDepth, shown, rank);
            AddLayerContent(shown);
            return true;
        }

        if (space.DeferFrom >= 0)
        {
            // Placed later, if at all (Materialize): a range nothing of which can be seen is taken out unplaced. A space
            // with a transform open does not defer (PushTransform).
            order = 0;
            space.DeferEnd = _opCount + 1; // The operation Add records next.
            if (!bounds.IsEmpty)
                Defer(ref space, bounds);
        }
        else
        {
            Rect placed = Placed(space, bounds);
            order = placed.IsEmpty ? 1 : PlaceAt(_spaceDepth, placed, rank);
            AddItem(_spaceDepth, placed, order, rank, Key(order, rank));
        }

        return IsVisibleAdding(bounds, clip);
    }

    /// <summary>Where a rectangle painted now lies in the coordinates of a node space: mapped by the transforms open in it.</summary>
    private static Rect Placed(in Space space, in Rect bounds) =>
        space.Placing.IsIdentity || bounds.IsEmpty ? bounds : space.Placing.Map(bounds);

    /// <summary>
    /// Whether a primitive's bounds share area with its clip, as <see cref="IsVisible"/> says; if they do, the open layer's
    /// content grows by what is visible. Outside a layer nothing has to be computed but the answer.
    /// </summary>
    private bool IsVisibleAdding(in Rect bounds, uint clip)
    {
        if (_depth == 0)
        {
            if (clip == 0)
                return !bounds.IsEmpty;
            ref readonly Rect c = ref _clips[clip].Bounds;
            Rect b = OnTarget(bounds, clip);
            float right = b.Right, bottom = b.Bottom, clipRight = c.Right, clipBottom = c.Bottom;
            // Exactly when Rect.Intersect is not empty: the larger left is less than the smaller right, and so down.
            return b.X < clipRight && c.X < right && b.X < right && c.X < clipRight &&
                b.Y < clipBottom && c.Y < bottom && b.Y < bottom && c.Y < clipBottom;
        }

        if (!IsVisible(bounds, clip, out Rect visible))
            return false;
        AddLayerContent(visible);
        return true;
    }

    /// <summary>
    /// The order of a rectangle placed in a space: one if it overlaps nothing there, otherwise the highest order it
    /// overlaps, reused when this kind's rank is no lower than that of what it overlaps.
    /// </summary>
    /// <remarks>
    /// While everything in the space is at order one and of a rank no higher than this one, the answer is one whatever
    /// overlaps, and nothing is looked up (only the bounding box of what is there says whether it may overlap, for
    /// <see cref="Space.SelfOverlap"/>, conservatively): a line of glyphs, a row of cells, a card's decoration and texts.
    /// </remarks>
    private uint PlaceAt(int depth, in Rect box, int rank)
    {
        ref Space space = ref _spaces[depth];
        uint order;
        if (space.Placed != 0 && (space.Placed >> 3) == 1 && (ulong)rank >= (space.Placed & 7))
        {
            order = 1;
            if (MayOverlapPlaced(ref space, box))
                space.SelfOverlap = true;
        }
        else
        {
            ulong top = FindMaxAt(depth, box);
            uint highest = (uint)(top >> 3);
            uint highestRank = (uint)(top & 7);
            if (highest != 0)
                space.SelfOverlap = true;
            order = highest == 0 ? 1 : (uint)rank >= highestRank ? highest : highest + 1;
        }

        InsertAt(depth, box, ((ulong)order << 3) | (uint)rank);
        return order;
    }

    /// <summary>Grows the bounding box of what waits to be placed in a deferring node space.</summary>
    /// <remarks>
    /// Plain comparisons, not MathF.Min and MathF.Max, which also order zeros by sign and propagate NaN: only the box's
    /// edges, outwards to 1/256 pixel, are used (<see cref="SpaceBounds"/>), where a zero's sign makes no difference. A rectangle with
    /// a NaN coordinate, which no layout produces, may leave it narrower than placing would; replay and repaint both
    /// decide by this box, so they still agree.
    /// </remarks>
    private static void Defer(ref Space space, in Rect box)
    {
        float right = box.X + box.Width, bottom = box.Y + box.Height;
        if (space.DeferCount++ == 0)
        {
            space.DeferMinX = box.X;
            space.DeferMinY = box.Y;
            space.DeferMaxX = right;
            space.DeferMaxY = bottom;
            return;
        }

        if (box.X < space.DeferMinX)
            space.DeferMinX = box.X;
        if (box.Y < space.DeferMinY)
            space.DeferMinY = box.Y;
        if (right > space.DeferMaxX)
            space.DeferMaxX = right;
        if (bottom > space.DeferMaxY)
            space.DeferMaxY = bottom;
    }

    /// <summary>
    /// Places what a deferring node space holds, as <see cref="TryPlace"/> would have placed each primitive when it was
    /// added: in the order they were added, with the same calls, so that orders, summaries and every flag are exactly what
    /// placing them at once gives. From then on the space places as it goes.
    /// </summary>
    /// <remarks>
    /// A node's space defers because most ranges painted in a full repaint of a scrolled view are taken out again, nothing
    /// of them being visible (Scene.Culling.cs): they never pay for placement. A space must place what waits before
    /// anything else is placed in it (a child's summary, a composite, a dissolved layer) and before it ends; nothing
    /// placed in it before then depends on what waits, since nothing is placed in it before then.
    /// </remarks>
    private void Materialize(int depth)
    {
        ref Space space = ref _spaces[depth];
        // Only the space's own operations, up to the last it deferred: a child's range that ended in it is not walked again.
        int from = space.DeferFrom, end = space.DeferEnd;
        space.DeferFrom = -1;
        int id = space.Id;
        uint[] ops = _ops;
        int[] spaces = _opSpace;
        ReadOnlySpan<byte> rankOfKind = RankOfKind;
        for (int i = from; i < end; i++)
        {
            if (spaces[i] != id)
                continue;
            uint op = ops[i];
            int kind = KindOf(op);
            if (!IsPrimitive(kind))
                continue;
            int index = (int)(op & IndexMask);
            bool culled = (op & CulledBit) != 0;
            int rank = rankOfKind[kind];
            switch (kind)
            {
                case 0: { ref Quad p = ref culled ? ref _culledQuads[index] : ref _quads[index]; p.Order = PlaceDeferred(depth, p.Bounds, rank); break; }
                case 1: { ref MonoSprite p = ref culled ? ref _culledSprites[index] : ref _sprites[index]; p.Order = PlaceDeferred(depth, p.Bounds, rank); break; }
                case 2: { ref ShadowPrimitive p = ref culled ? ref _culledShadows[index] : ref _shadows[index]; p.Order = PlaceDeferred(depth, p.PaintBounds, rank); break; }
                case 3: { ref Underline p = ref culled ? ref _culledUnderlines[index] : ref _underlines[index]; p.Order = PlaceDeferred(depth, p.Bounds, rank); break; }
                case 4: { ref PolySprite p = ref culled ? ref _culledPolySprites[index] : ref _polySprites[index]; p.Order = PlaceDeferred(depth, p.Bounds, rank); break; }
                default: { ref PathFill p = ref culled ? ref _culledPaths[index] : ref _paths[index]; p.Order = PlaceDeferred(depth, p.Bounds, rank); break; }
            }
        }
    }

    /// <summary>What <see cref="TryPlace"/> does in a node space that places as it goes, but its visibility.</summary>
    private uint PlaceDeferred(int depth, in Rect bounds, int rank)
    {
        uint order = bounds.IsEmpty ? 1 : PlaceAt(depth, bounds, rank);
        AddItem(depth, bounds, order, rank, Key(order, rank));
        return order;
    }

    /// <summary>Whether a rectangle shares area with the bounding box of what the space holds.</summary>
    private static bool MayOverlapPlaced(ref Space space, in Rect box) =>
        space.Placed != 0 && box.X < space.PlacedMaxX && space.PlacedMinX < box.X + box.Width &&
        box.Y < space.PlacedMaxY && space.PlacedMinY < box.Y + box.Height;

    /// <summary>
    /// The largest key among the rectangles of the space at <paramref name="depth"/> that share area with
    /// <paramref name="box"/>, as <see cref="BoundsTree.FindMax"/>: none if it misses their bounding box; otherwise the
    /// rectangles waiting to go into the tree go in, and the tree answers.
    /// </summary>
    private ulong FindMaxAt(int depth, in Rect box)
    {
        ref Space space = ref _spaces[depth];
        if (!MayOverlapPlaced(ref space, box))
            return 0;
        if (space.PendingCount > 0)
        {
            PendingRect[] pending = _pendingAt[depth]!;
            BoundsTree tree = space.Tree!;
            for (int i = 0; i < space.PendingCount; i++)
                tree.Insert(pending[i].Box, pending[i].Key);
            space.PendingCount = 0;
        }

        return space.Tree!.FindMax(box);
    }

    /// <summary>Places a rectangle with a key in the space at <paramref name="depth"/>; it goes into the tree when first needed.</summary>
    private void InsertAt(int depth, in Rect box, ulong key)
    {
        ref Space space = ref _spaces[depth];
        PendingRect[] pending = _pendingAt[depth] ??= new PendingRect[16];
        if (space.PendingCount == pending.Length)
        {
            Array.Resize(ref pending, pending.Length * 2);
            _pendingAt[depth] = pending;
        }

        pending[space.PendingCount++] = new PendingRect { Box = box, Key = key };
        float right = box.X + box.Width, bottom = box.Y + box.Height;
        if (space.Placed == 0)
        {
            space.PlacedMinX = box.X;
            space.PlacedMinY = box.Y;
            space.PlacedMaxX = right;
            space.PlacedMaxY = bottom;
        }
        else
        {
            space.PlacedMinX = MathF.Min(space.PlacedMinX, box.X);
            space.PlacedMinY = MathF.Min(space.PlacedMinY, box.Y);
            space.PlacedMaxX = MathF.Max(space.PlacedMaxX, right);
            space.PlacedMaxY = MathF.Max(space.PlacedMaxY, bottom);
        }

        if (key > space.Placed)
            space.Placed = key;
    }

    private static ulong Key(uint order, int rank) => ((ulong)order << 3) | (uint)rank;

    /// <summary>
    /// Adds something placed in the space at <paramref name="depth"/> to what the space sums up: its bounding box,
    /// and, in a node space, the summary entry of its lowest order and rank.
    /// </summary>
    private void AddItem(int depth, in Rect box, uint minOrder, int minRank, ulong maxKey)
    {
        if (box.IsEmpty)
            return; // Draws nothing anywhere: nothing has to be ordered against it.
        ref Space space = ref _spaces[depth];
        space.LowRank = Math.Min(space.LowRank, minRank);
        space.HighRank = Math.Max(space.HighRank, (int)(maxKey & 7));

        // The space's bounding box is that of what was placed (InsertAt), the same rectangles.
        if (space.Id == 0)
            return;

        Span<SummaryEntry> entries = _entryScratch.AsSpan(depth * SummarySize, SummarySize);
        int count = space.EntryCount;
        if (count > 0)
        {
            ref SummaryEntry recent = ref entries[count - 1];
            if (recent.MinOrder == minOrder && recent.MinRank == minRank)
            {
                recent.Box = Union(recent.Box, box);
                recent.MaxKey = Math.Max(recent.MaxKey, maxKey);
                return;
            }
        }

        for (int i = 0; i < count; i++)
        {
            ref SummaryEntry e = ref entries[i];
            if (e.MinOrder == minOrder && e.MinRank == minRank)
            {
                e.Box = Union(e.Box, box);
                e.MaxKey = Math.Max(e.MaxKey, maxKey);
                return;
            }
        }

        if (count < SummarySize)
        {
            entries[count] = new SummaryEntry { Box = box, MinOrder = minOrder, MinRank = minRank, MaxKey = maxKey };
            space.EntryCount = count + 1;
            return;
        }

        ref SummaryEntry last = ref entries[SummarySize - 1];
        last.Box = Union(last.Box, box);
        last.MaxKey = Math.Max(last.MaxKey, maxKey);
        if (minOrder < last.MinOrder || (minOrder == last.MinOrder && minRank < last.MinRank))
        {
            last.MinOrder = minOrder;
            last.MinRank = minRank;
        }
    }

    private static Rect Union(in Rect a, in Rect b)
    {
        float left = MathF.Min(a.X, b.X), top = MathF.Min(a.Y, b.Y);
        return new Rect(left, top, MathF.Max(a.X + a.Width, b.X + b.Width) - left, MathF.Max(a.Y + a.Height, b.Y + b.Height) - top);
    }

    private bool IsVisible(in Rect bounds, uint clip, out Rect visible)
    {
        visible = clip == 0 ? bounds : OnTarget(bounds, clip).Intersect(_clips[clip].Bounds);
        return !visible.IsEmpty;
    }

    /// <summary>Grows the visible bounds of the open layer's content.</summary>
    private void AddLayerContent(in Rect visible)
    {
        if (_depth == 0)
            return;
        ref LayerRecord layer = ref _layers[(int)_currentLayer];
        layer.HasContent = true;
        layer.MinX = MathF.Min(layer.MinX, visible.X);
        layer.MinY = MathF.Min(layer.MinY, visible.Y);
        layer.MaxX = MathF.Max(layer.MaxX, visible.Right);
        layer.MaxY = MathF.Max(layer.MaxY, visible.Bottom);
    }

    private int CurrentSpaceId => _spaces[_spaceDepth].Id;

    private static Space NewSpace(int id, bool flat, bool replayed) => new()
    {
        Id = id,
        Flat = flat,
        Replayed = replayed,
        Rel = DrawTransform.Identity,
        Placing = DrawTransform.Identity,
        LowRank = 7,
        DeferFrom = -1,
    };

    private ref Space PushSpace()
    {
        _spaceDepth++;
        if (_spaceDepth == _spaces.Length)
        {
            Array.Resize(ref _spaces, _spaces.Length * 2);
            Array.Resize(ref _spaceTrees, _spaces.Length);
            Array.Resize(ref _pendingAt, _spaces.Length);
            Array.Resize(ref _entryScratch, _spaces.Length * SummarySize); // One summary's worth per open space.
            Array.Resize(ref _marks, _spaces.Length);
        }

        return ref _spaces[_spaceDepth];
    }

    private BoundsTree TreeAt(int depth)
    {
        BoundsTree tree = _spaceTrees[depth] ??= new BoundsTree();
        tree.Clear();
        return tree;
    }

    // ---- Node spaces, for PaintContext ----
    //
    // Painting gives each node's range a draw-order space of its own. The node's primitives are placed in it by their
    // raw bounds (not by what the clip around the node leaves visible), and each child's range is placed in it as one
    // rectangle: the bounding box of everything in it, with the child's largest key and, at the order it starts with,
    // its lowest rank. The orders inside a range therefore depend on nothing but the range, and a range replayed from
    // the previous frame keeps them: it is copied with its orders, summed up, and placed in its parent's space as one
    // rectangle, without placing anything inside it again. A full repaint computes exactly the same orders, so a
    // replayed frame equals a repainted one field for field. Orders are local to their space while painting; Finish
    // adds the spaces' offsets up into orders in each layer.

    /// <summary>Opens a node's draw-order space; with <paramref name="replayed"/>, for a range copied from the previous frame.</summary>
    internal void BeginSpace(bool replayed)
    {
        int parent = CurrentSpaceId;
        DrawTransform rel = _spaces[_spaceDepth].Placing;
        ref Space space = ref PushSpace();
        if (!replayed)
            _marks[_spaceDepth] = new Mark(this);
        if (_spaceCount == _spaceParent.Length)
        {
            Array.Resize(ref _spaceParent, _spaceCount * 2);
            Array.Resize(ref _spaceOffset, _spaceCount * 2);
        }

        int id = _spaceCount++;
        _spaceParent[id] = parent;
        _spaceOffset[id] = 0;
        space = NewSpace(id, flat: false, replayed);
        space.Rel = rel;
        space.LayerPushes = _layerPushes;
        if (!replayed)
        {
            space.Tree = TreeAt(_spaceDepth);
            space.DeferFrom = space.DeferEnd = _opCount;
        }
        else
            _replayedSummary = -1;
    }

    /// <summary>
    /// Closes the innermost node space and places what it holds in the space around it: each entry of its summary is
    /// ordered after what it overlaps there, the space's offset is the least that orders every entry so, and the
    /// entries go into the space around it at that offset. A fresh space's summary is recorded
    /// (<see cref="OpSpaceEnd"/>) as the last operation of the node's range, for the frames that replay it.
    /// </summary>
    internal void EndSpace()
    {
        int depth = _spaceDepth;
        ref Space child = ref _spaces[depth];
        int id = child.Id;
        ReadOnlySpan<SummaryEntry> entries;
        uint shift = 0;
        bool overlap;
        Rect bounds;
        bool vanished = child.Vanished;
        if (child.Replayed)
        {
            // The range's own summary was the last operation copied; its orders, and those of everything copied, are
            // the previous frame's, whose base it carries. A range that placed nothing recorded none.
            if (_replayedSummary >= 0)
            {
                ref SummaryRecord record = ref _summaries[_replayedSummary];
                entries = _summaryEntries.AsSpan(record.Start, record.Count);
                shift = record.Base;
                overlap = record.SelfOverlap;
                bounds = record.Bounds;
                vanished = record.Vanished;
                _replayedSummary = -1;
            }
            else
            {
                entries = default;
                overlap = false;
                bounds = default;
            }
        }
        else
        {
            if (child.DeferFrom >= 0)
                Materialize(depth);
            bounds = SpaceBounds();
            if (child.EntryCount == 0 && !child.SelfOverlap && bounds.IsEmpty && !child.Vanished)
            {
                entries = default; // Nothing placed (or nothing with area) and nothing left out: nothing to record or to place.
                overlap = false;
            }
            else
            {
                entries = _entryScratch.AsSpan(depth * SummarySize, child.EntryCount);
                overlap = child.SelfOverlap;
                RecordSummary(entries, id, overlap, bounds, hasLayers: _layerPushes != child.LayerPushes, child.Vanished);
                entries = _summaryEntries.AsSpan(_summaries[_summaryCount - 1].Start, entries.Length);
            }
        }

        if (!child.Rel.IsIdentity)
        {
            // What the space holds is in its own coordinates; the space around it orders it where it is drawn there.
            DrawTransform rel = child.Rel;
            if (_mappedEntries.Length < entries.Length)
                _mappedEntries = new SummaryEntry[entries.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                _mappedEntries[i] = entries[i];
                _mappedEntries[i].Box = rel.Map(entries[i].Box);
            }

            entries = _mappedEntries.AsSpan(0, entries.Length);
            if (!bounds.IsEmpty)
                bounds = ToPlaces(rel.Map(bounds));
        }

        _spaceDepth--;
        AddDropped(bounds);
        ref Space space = ref _spaces[_spaceDepth];
        if (space.DeferFrom >= 0 && entries.Length > 0)
            Materialize(_spaceDepth); // What waits in the space around it is placed before the entries go in.
        if (vanished)
            space.Vanished = true;
        if (overlap)
            space.SelfOverlap = true;
        uint offset = 0;
        bool firstOrders = space.Placed != 0 && (space.Placed >> 3) == 1;
        for (int i = 0; i < entries.Length; i++)
        {
            ref readonly SummaryEntry e = ref entries[i];
            if (firstOrders && (ulong)e.MinRank >= (space.Placed & 7))
            {
                // Only order one, of no higher rank, is there: nothing it overlaps asks for an offset (see PlaceAt).
                if (MayOverlapPlaced(ref space, e.Box))
                    space.SelfOverlap = true;
                continue;
            }

            ulong top = FindMaxAt(_spaceDepth, e.Box);
            uint highest = (uint)(top >> 3);
            if (highest == 0)
                continue;
            space.SelfOverlap = true;
            uint needed = (uint)e.MinRank >= (uint)(top & 7) ? highest : highest + 1; // The order its lowest must have.
            if (needed > e.MinOrder)
                offset = Math.Max(offset, needed - e.MinOrder);
        }

        // The entries go in after every query, so that they are not ordered against each other.
        for (int i = 0; i < entries.Length; i++)
        {
            ref readonly SummaryEntry e = ref entries[i];
            ulong key = e.MaxKey + ((ulong)offset << 3);
            InsertAt(_spaceDepth, e.Box, key);
            AddItem(_spaceDepth, e.Box, e.MinOrder + offset, e.MinRank, key);
        }

        _spaceOffset[id] = unchecked(offset - shift);
    }

    /// <summary>Records a fresh space's summary; its base is resolved by <see cref="Finish"/>.</summary>
    private void RecordSummary(ReadOnlySpan<SummaryEntry> entries, int space, bool overlap, Rect bounds, bool hasLayers, bool vanished)
    {
        int start = _summaryEntryCount;
        if (start + entries.Length > _summaryEntries.Length)
            Array.Resize(ref _summaryEntries, Math.Max(start + entries.Length, _summaryEntries.Length * 2));
        entries.CopyTo(_summaryEntries.AsSpan(start));
        _summaryEntryCount = start + entries.Length;
        if (_summaryCount == _summaries.Length)
            Array.Resize(ref _summaries, _summaries.Length * 2);
        _summaries[_summaryCount] = new SummaryRecord { Start = start, Count = entries.Length, SelfOverlap = overlap, Bounds = bounds, HasLayers = hasLayers, Vanished = vanished };
        Record(OpSpaceEnd, CheckIndex(_summaryCount++), space);
    }

    /// <summary>
    /// Copies the summary of a space that ends inside a replayed range, moved as the range moved. In the range's own
    /// layer (<paramref name="context"/>) its base is shifted with the range's orders; the last one is the range's own,
    /// which <see cref="EndSpace"/> places.
    /// </summary>
    internal void AddReplayedSummary(Scene source, uint op, float dx, float dy, bool context)
    {
        ref readonly SummaryRecord old = ref source._summaries[op & IndexMask];
        int start = _summaryEntryCount;
        if (start + old.Count > _summaryEntries.Length)
            Array.Resize(ref _summaryEntries, Math.Max(start + old.Count, _summaryEntries.Length * 2));
        Span<SummaryEntry> to = _summaryEntries.AsSpan(start, old.Count);
        source._summaryEntries.AsSpan(old.Start, old.Count).CopyTo(to);
        if (dx != 0 || dy != 0)
        {
            for (int i = 0; i < to.Length; i++)
                to[i].Box = to[i].Box.Offset(dx, dy);
        }

        _summaryEntryCount = start + old.Count;
        if (_summaryCount == _summaries.Length)
            Array.Resize(ref _summaries, _summaries.Length * 2);
        _summaries[_summaryCount] = new SummaryRecord
        {
            Start = start,
            Count = old.Count,
            Base = old.Base,
            SelfOverlap = old.SelfOverlap,
            Bounds = old.Bounds.IsEmpty || (dx == 0 && dy == 0) ? old.Bounds : old.Bounds.Offset(dx, dy),
            HasLayers = old.HasLayers,
            Vanished = old.Vanished,
        };
        _replayedSummary = context ? _summaryCount : -1;
        Record(OpSpaceEnd, CheckIndex(_summaryCount++), context ? CurrentSpaceId : 0);
    }

    /// <summary>Adds the offsets of the node spaces up into each primitive's order in its layer.</summary>
    private void ResolveOrders()
    {
        // A space's enclosing space was opened before it, so one pass in order turns offsets into bases.
        uint[] bases = _spaceOffset;
        int[] parents = _spaceParent;
        bases[0] = 0;
        for (int i = 1; i < _spaceCount; i++)
            bases[i] = unchecked(bases[parents[i]] + bases[i]);

        uint[] ops = _ops;
        int[] spaces = _opSpace;
        for (int i = 0; i < _opCount; i++)
        {
            int space = spaces[i];
            if (space == 0)
                continue;
            uint op = ops[i];
            uint b = bases[space];
            int index = (int)(op & IndexMask);
            bool culled = (op & CulledBit) != 0;
            switch (KindOf(op))
            {
                case 0: (culled ? ref _culledQuads[index] : ref _quads[index]).Order += b; break;
                case 1: (culled ? ref _culledSprites[index] : ref _sprites[index]).Order += b; break;
                case 2: (culled ? ref _culledShadows[index] : ref _shadows[index]).Order += b; break;
                case 3: (culled ? ref _culledUnderlines[index] : ref _underlines[index]).Order += b; break;
                case 4: (culled ? ref _culledPolySprites[index] : ref _polySprites[index]).Order += b; break;
                case 6: (culled ? ref _culledPaths[index] : ref _paths[index]).Order += b; break;
                case OpSpaceEnd: _summaries[index].Base += b; break;
            }
        }

        for (int i = 0; i < _compositeCount; i++)
            _composites[i].Order += bases[_compositeSpace[i]];
        for (int l = 1; l < _layerCount; l++)
        {
            ref LayerRecord layer = ref _layers[l];
            layer.CompositeOrder += bases[layer.CompositeSpace];
            layer.CompositeSpace = 0;
        }
    }

    // ---- Replay, for PaintContext ----
    //
    // A replayed primitive keeps the order it had in its layer in the previous frame. In the range's own layer
    // (context) it goes into the range's replayed space, which shifts it when it ends; in a layer the range opens
    // itself, the order is that layer's own and stays as it is.

    // A replayed primitive keeps its content id: moved or not, what it draws relative to its position is
    // what it drew (PrimitiveIds leave the position out).

    internal void AddReplayed(Quad quad, bool context, ulong id)
    {
        quad.Layer = _currentLayer;
        int space = Replayed(1, quad.Bounds, quad.Order, quad.Clip, context, out bool visible);
        Record(0, visible ? Append(ref _quads, ref _quadIds, ref _quadCount, quad, id)
            : Append(ref _culledQuads, ref _culledQuadIds, ref _culledQuadCount, quad, id) | CulledBit, space);
    }

    internal void AddReplayed(MonoSprite sprite, bool context, ulong id)
    {
        sprite.Layer = _currentLayer;
        int space = Replayed(3, sprite.Bounds, sprite.Order, sprite.Clip, context, out bool visible);
        Record(1, visible ? Append(ref _sprites, ref _spriteIds, ref _spriteCount, sprite, id)
            : Append(ref _culledSprites, ref _culledSpriteIds, ref _culledSpriteCount, sprite, id) | CulledBit, space);
    }

    internal void AddReplayed(ShadowPrimitive shadow, bool context, ulong id)
    {
        shadow.Layer = _currentLayer;
        int space = Replayed(0, shadow.PaintBounds, shadow.Order, shadow.Clip, context, out bool visible);
        Record(2, visible ? Append(ref _shadows, ref _shadowIds, ref _shadowCount, shadow, id)
            : Append(ref _culledShadows, ref _culledShadowIds, ref _culledShadowCount, shadow, id) | CulledBit, space);
    }

    internal void AddReplayed(Underline underline, bool context, ulong id)
    {
        underline.Layer = _currentLayer;
        int space = Replayed(2, underline.Bounds, underline.Order, underline.Clip, context, out bool visible);
        Record(3, visible ? Append(ref _underlines, ref _underlineIds, ref _underlineCount, underline, id)
            : Append(ref _culledUnderlines, ref _culledUnderlineIds, ref _culledUnderlineCount, underline, id) | CulledBit, space);
    }

    internal void AddReplayed(PolySprite sprite, bool context, ulong id)
    {
        sprite.Layer = _currentLayer;
        int space = Replayed(4, sprite.Bounds, sprite.Order, sprite.Clip, context, out bool visible);
        Record(4, visible ? Append(ref _polySprites, ref _polySpriteIds, ref _polySpriteCount, sprite, id)
            : Append(ref _culledPolySprites, ref _culledPolySpriteIds, ref _culledPolySpriteCount, sprite, id) | CulledBit, space);
    }

    /// <summary>Adds a path of a replayed range, copying its triangles from <paramref name="source"/>, where it was recorded.</summary>
    internal void AddReplayed(PathFill path, Scene source, bool context, ulong id)
    {
        path.Layer = _currentLayer;
        CopyPathData(ref path, source);
        int space = Replayed(PathRank, path.Bounds, path.Order, path.Clip, context, out bool visible);
        Record((int)PrimitiveKind.Path, visible ? Append(ref _paths, ref _pathIds, ref _pathCount, path, id)
            : Append(ref _culledPaths, ref _culledPathIds, ref _culledPathCount, path, id) | CulledBit, space);
    }

    /// <summary>What a replayed primitive needs: its space, its visibility, and its layer's content.</summary>
    private int Replayed(int rank, in Rect bounds, uint order, uint clip, bool context, out bool visible)
    {
        _ = rank;
        _ = order;
        visible = IsVisibleAdding(bounds, clip);
        return context ? CurrentSpaceId : 0;
    }

    /// <summary>Starts a layer of a replayed range, copying any effect chain, parameters and mask geometry from <paramref name="source"/>.</summary>
    internal void PushReplayedLayer(in LayerOptions options, Scene source, float dx, float dy)
    {
        LayerOptions adjusted = options;
        if (options.Effect != 0)
        {
            LayerEffectData src = source._layerEffects[(int)options.Effect - 1];
            int count = src.PassCount;
            int passStart = _effectPassCount;
            EnsureEffectPassCapacity(passStart + count);
            for (int i = 0; i < count; i++)
            {
                ref readonly SceneEffectPass sp = ref source._effectPasses[src.PassStart + i];
                int paramStart = sp.ParamCount > 0
                    ? AppendEffectParameters(source._effectParams.AsSpan(sp.ParamStart, sp.ParamCount))
                    : 0;
                _effectPasses[passStart + i] = new SceneEffectPass(
                    sp.Kind, sp.ScaleDivisor, sp.Input0, sp.Input1, sp.Value, sp.OutputMargin, sp.Shader, paramStart, sp.ParamCount, sp.ReplacesBackdrop);
            }
            _effectPassCount = passStart + count;
            adjusted.Effect = AppendLayerEffect(new LayerEffectData(passStart, count, src.BackdropReach, src.LogicalScale, src.Flags));
        }

        if (options.Mask != 0 && options.Mask <= (uint)source._layerMaskCount)
        {
            ref readonly LayerMask srcMask = ref source._layerMasks[(int)options.Mask - 1];
            ReadOnlySpan<PathPiece> pieces = source.PiecesOf(srcMask);
            ReadOnlySpan<Point> vertices = source.VerticesOf(srcMask);
            Rect movedBounds = dx != 0 || dy != 0 ? srcMask.Bounds.Offset(dx, dy) : srcMask.Bounds;
            adjusted.Mask = AddLayerMask(movedBounds, pieces, vertices);
        }

        OpenLayer(adjusted);
    }

    /// <summary>
    /// Ends a layer of a replayed range. Its composite keeps its previous <paramref name="order"/>; <paramref name="content"/>
    /// is the raw bounds of the layer's content then, moved as the range moved.
    /// </summary>
    internal void PopReplayedLayer(uint order, in Rect content, bool context) =>
        CloseLayer(order, content, context ? CurrentSpaceId : 0);

    // ---- Record, for replay by PaintContext ----

    internal uint OpAt(int index) => _ops[index];

    internal static int KindOf(uint op) => (int)(op >> 28);

    // The content ids of recorded primitives, one accessor per kind (Replay knows the kind).

    internal ulong RecordedQuadId(uint op) => (op & CulledBit) != 0 ? _culledQuadIds[op & IndexMask] : _quadIds[op & IndexMask];

    internal ulong RecordedMonoSpriteId(uint op) => (op & CulledBit) != 0 ? _culledSpriteIds[op & IndexMask] : _spriteIds[op & IndexMask];

    internal ulong RecordedShadowId(uint op) => (op & CulledBit) != 0 ? _culledShadowIds[op & IndexMask] : _shadowIds[op & IndexMask];

    internal ulong RecordedUnderlineId(uint op) => (op & CulledBit) != 0 ? _culledUnderlineIds[op & IndexMask] : _underlineIds[op & IndexMask];

    internal ulong RecordedPolySpriteId(uint op) => (op & CulledBit) != 0 ? _culledPolySpriteIds[op & IndexMask] : _polySpriteIds[op & IndexMask];

    internal ref readonly Quad RecordedQuad(uint op) =>
        ref (op & CulledBit) != 0 ? ref _culledQuads[op & IndexMask] : ref _quads[op & IndexMask];

    internal ref readonly MonoSprite RecordedMonoSprite(uint op) =>
        ref (op & CulledBit) != 0 ? ref _culledSprites[op & IndexMask] : ref _sprites[op & IndexMask];

    internal ref readonly ShadowPrimitive RecordedShadow(uint op) =>
        ref (op & CulledBit) != 0 ? ref _culledShadows[op & IndexMask] : ref _shadows[op & IndexMask];

    internal ref readonly Underline RecordedUnderline(uint op) =>
        ref (op & CulledBit) != 0 ? ref _culledUnderlines[op & IndexMask] : ref _underlines[op & IndexMask];

    internal ref readonly PolySprite RecordedPolySprite(uint op) =>
        ref (op & CulledBit) != 0 ? ref _culledPolySprites[op & IndexMask] : ref _polySprites[op & IndexMask];

    internal ulong RecordedPathId(uint op) => (op & CulledBit) != 0 ? _culledPathIds[op & IndexMask] : _pathIds[op & IndexMask];

    internal ref readonly PathFill RecordedPath(uint op) =>
        ref (op & CulledBit) != 0 ? ref _culledPaths[op & IndexMask] : ref _paths[op & IndexMask];

    /// <summary>The clip of a clip operation as it was before intersection with the clips around it.</summary>
    internal ref readonly ClipRect RecordedClip(uint op) => ref _clipRecords[op & IndexMask];

    internal ref readonly LayerOptions RecordedLayer(uint op) => ref _layers[op & IndexMask].Options;

    /// <summary>The order of the composite of a layer operation's layer, in the layer around it; it has one even if nothing was drawn.</summary>
    internal uint RecordedCompositeOrder(uint op) => _layers[op & IndexMask].CompositeOrder;

    /// <summary>The end (exclusive, an operation index) and the opacity of a dissolved layer's operation.</summary>
    internal (int End, float Opacity) RecordedDissolve(uint op) => (_dissolves[op & IndexMask].End, _dissolves[op & IndexMask].Opacity);

    /// <summary>The raw bounds of the content of a layer operation's layer, which its composite is ordered by.</summary>
    internal Rect RecordedLayerContent(uint op) => _layers[op & IndexMask].OrderContent;

    /// <summary>Every monochrome sprite drawn, in insertion order.</summary>
    internal ReadOnlySpan<MonoSprite> RecordedMonoSprites => _sprites.AsSpan(0, _spriteCount);

    /// <summary>The monochrome sprites dropped by their clip, kept for replay.</summary>
    internal ReadOnlySpan<MonoSprite> CulledMonoSprites => _culledSprites.AsSpan(0, _culledSpriteCount);

    /// <summary>Every colour sprite drawn, in insertion order.</summary>
    internal ReadOnlySpan<PolySprite> RecordedPolySprites => _polySprites.AsSpan(0, _polySpriteCount);

    /// <summary>The colour sprites dropped by their clip, kept for replay.</summary>
    internal ReadOnlySpan<PolySprite> CulledPolySprites => _culledPolySprites.AsSpan(0, _culledPolySpriteCount);

    /// <summary>The number of primitives dropped by their clip and kept only in the record.</summary>
    internal int CulledCount =>
        _culledQuadCount + _culledSpriteCount + _culledShadowCount + _culledUnderlineCount + _culledPolySpriteCount + _culledPathCount;

    /// <summary>
    /// Adds a clip that a paint context pushes: <paramref name="visible"/> goes into the table, and
    /// <paramref name="uncut"/>, the clip before intersection with the ones around it, into the record.
    /// </summary>
    internal uint PushClip(in ClipRect uncut, in ClipRect visible)
    {
        uint index = AddClip(visible);
        Record(OpClipPush, Append(ref _clipRecords, ref _clipRecordCount, uncut), 0);
        return index;
    }

    internal void PopClip() => Record(OpClipPop, 0, 0);

    /// <summary>
    /// Adds a clip entry that no clip operation pushes (a transform's, a layer's under one), with a record no operation
    /// reads, so that the entries stay one for each record and a push's record tells its entry's index (see <see cref="Patch"/>).
    /// </summary>
    internal uint AddUnpushedClip(in ClipRect clip)
    {
        uint index = AddClip(clip);
        Append(ref _clipRecords, ref _clipRecordCount, clip);
        return index;
    }

    /// <summary>
    /// Maps what is painted from now on, by the record's <see cref="TransformRecord.Relative"/>, to the coordinates painted
    /// in before: the open space places it where it is drawn, and a node space begun before <see cref="PopTransform"/>
    /// holds it in its own coordinates and is placed through the map when it ends. The clip entries of what is painted carry
    /// the transform to the target (the caller's); this only orders and culls.
    /// </summary>
    internal void PushTransform(in TransformRecord record)
    {
        ref Space space = ref _spaces[_spaceDepth];
        if (!space.Flat && space.DeferFrom >= 0)
            Materialize(_spaceDepth); // What waits is placed as painted; what follows is placed mapped, as it is added.
        if (_placingDepth == _placingStack.Length)
            Array.Resize(ref _placingStack, _placingDepth * 2);
        _placingStack[_placingDepth++] = space.Placing;
        space.Placing = space.Placing.After(record.Relative);
        Record(OpTransformPush, Append(ref _transformRecords, ref _transformRecordCount, record), 0);
    }

    /// <summary>Ends what <see cref="PushTransform"/> started.</summary>
    internal void PopTransform()
    {
        if (_placingDepth > 0)
            _spaces[_spaceDepth].Placing = _placingStack[--_placingDepth];
        Record(OpTransformPop, 0, 0);
    }

    /// <summary>What a transform operation recorded.</summary>
    internal ref readonly TransformRecord RecordedTransform(uint op) => ref _transformRecords[op & IndexMask];

    // ---- Sorting ----
    //
    // Sorting by layer and draw order, keeping insertion order among primitives that share both. Painting
    // mostly appends in order, so the common case is a single check. Otherwise each primitive gets a key with
    // its order (and layer) in the high bits and its index in the low bits, which makes every key unique and
    // the sort stable; the keys are sorted by KeySort and the primitives are copied once, in order, into the
    // sorted array. This replaces Array.Sort(keys, items), whose generic sorting code is instantiated for
    // every pair of types it is used with.

    private bool Sort<T>(T[] items, ulong[] ids, int count, ref T[] sorted, ref ulong[] sortedIds, ref int[] sortedAt, bool layered, bool copy)
        where T : struct, IScenePrimitive
    {
        _sortedByKeys = false;
        int i = 1;
        if (!layered)
        {
            while (i < count && items[i].SortOrder >= items[i - 1].SortOrder)
                i++;
        }
        else
        {
            while (i < count && SortKeyOf(items[i]) >= SortKeyOf(items[i - 1]))
                i++;
        }

        if (i >= count)
        {
            if (!copy)
                return false;

            // Already in order, but drawn from a copy that dissolved layers change (ApplyDissolves).
            if (sorted.Length < count)
                sorted = new T[Math.Max(count, items.Length)];
            Array.Copy(items, sorted, count);
            CopyIds(ids, ref sortedIds, count);
            return true;
        }

        // Without layers: order in the high half, index in the low half. With layers: the layer, the order and the index,
        // each in as many bits as this frame's largest needs, which bounds a layered scene only when the three together
        // need more than 64 bits (more than two million primitives of one kind, each in a layer of its own).
        Span<ulong> keys = PrepareKeys(count);
        ulong indexMask;
        if (!layered)
        {
            indexMask = 0xFFFF_FFFF;
            for (i = 0; i < count; i++)
                keys[i] = ((ulong)items[i].SortOrder << 32) | (uint)i;
        }
        else
        {
            uint maxLayer = 0, maxOrder = 0;
            for (i = 0; i < count; i++)
            {
                maxLayer = Math.Max(maxLayer, items[i].SortLayer);
                maxOrder = Math.Max(maxOrder, items[i].SortOrder);
            }

            indexMask = KeyLayout(count, maxLayer, maxOrder, out int indexBits, out int layerShift);
            for (i = 0; i < count; i++)
                keys[i] = ((ulong)items[i].SortLayer << layerShift) | ((ulong)items[i].SortOrder << indexBits) | (uint)i;
        }

        KeySort.Sort(keys, _keyScratch);
        _sortedByKeys = true;
        _sortIndexMask = indexMask;
        if (sorted.Length < count)
            sorted = new T[Math.Max(count, items.Length)];
        for (i = 0; i < count; i++)
            sorted[i] = items[(int)(keys[i] & indexMask)];
        if (ids.Length > 0)
        {
            if (sortedIds.Length < count)
                sortedIds = new ulong[Math.Max(count, ids.Length)];
            for (i = 0; i < count; i++)
                sortedIds[i] = ids[(int)(keys[i] & indexMask)];

            // Where each primitive went, for a patch that writes it again (Scene.Patch.cs).
            if (sortedAt.Length < count)
                sortedAt = new int[Math.Max(count, ids.Length)];
            for (i = 0; i < count; i++)
                sortedAt[(int)(keys[i] & indexMask)] = i;
        }

        return true;
    }

    /// <summary>Copies the content ids of primitives already in order into their sorted array (see <see cref="Sort"/>).</summary>
    private static void CopyIds(ulong[] ids, ref ulong[] sortedIds, int count)
    {
        if (ids.Length == 0)
            return;
        if (sortedIds.Length < count)
            sortedIds = new ulong[Math.Max(count, ids.Length)];
        Array.Copy(ids, sortedIds, count);
    }

    /// <summary>
    /// The bits of a layered sort key (see <see cref="Sort"/>): the index in the low <paramref name="indexBits"/>, the
    /// order above it and the layer from <paramref name="layerShift"/> up, each as wide as its largest value needs. Kept out
    /// of the generic sort, which is instantiated for every kind.
    /// </summary>
    private static ulong KeyLayout(int count, uint maxLayer, uint maxOrder, out int indexBits, out int layerShift)
    {
        indexBits = 32 - System.Numerics.BitOperations.LeadingZeroCount((uint)(count - 1));
        int orderBits = 32 - System.Numerics.BitOperations.LeadingZeroCount(maxOrder);
        int layerBits = 32 - System.Numerics.BitOperations.LeadingZeroCount(maxLayer);
        if (indexBits + orderBits + layerBits > 64)
            throw new NotSupportedException("A scene with layers sorts its layer, draw order and index in 64 bits: this one has too many primitives of one kind in too many layers.");
        layerShift = orderBits + indexBits; // 64 only when every layer is zero, which a shift by 64 (by 0, in C#) keeps.
        return (1UL << indexBits) - 1; // Below 2^31 primitives, indexBits is at most 31.
    }

    /// <summary>
    /// Multiplies the alpha of the primitives of one kind that dissolved layers hold, in the sorted copy just made
    /// (<see cref="Sort"/> with copy): the record keeps them as painted, for replay.
    /// </summary>
    private void ApplyDissolves(int kind, int count)
    {
        if (count == 0)
            return;
        if (_alphaFactor.Length < count)
            _alphaFactor = new float[Math.Max(count, _alphaFactor.Length * 2)];
        Span<float> factor = _alphaFactor.AsSpan(0, count);
        factor.Fill(1);
        bool any = false;
        for (int d = 0; d < _dissolveCount; d++)
        {
            ref readonly DissolvedLayer dissolve = ref _dissolves[d];
            for (int i = dissolve.First; i < dissolve.End; i++)
            {
                uint op = _ops[i];
                if (KindOf(op) == kind && (op & CulledBit) == 0)
                {
                    factor[(int)(op & IndexMask)] *= dissolve.Opacity;
                    any = true;
                }
            }
        }

        if (!any)
            return;
        for (int i = 0; i < count; i++)
        {
            float a = factor[_sortedByKeys ? (int)(_keys[i] & _sortIndexMask) : i];
            if (a == 1)
                continue;
            switch (kind)
            {
                case 0:
                {
                    ref Quad q = ref _quadsSorted[i];
                    q.Background = q.Background.WithAlpha(q.Background.A * a);
                    q.BorderColor = q.BorderColor.WithAlpha(q.BorderColor.A * a);
                    _quadIdsSorted[i] = PrimitiveIds.Faded(_quadIdsSorted[i], a);
                    break;
                }

                case 1:
                    _spritesSorted[i].Color = _spritesSorted[i].Color.WithAlpha(_spritesSorted[i].Color.A * a);
                    _spriteIdsSorted[i] = PrimitiveIds.Faded(_spriteIdsSorted[i], a);
                    break;
                case 2:
                    _shadowsSorted[i].Color = _shadowsSorted[i].Color.WithAlpha(_shadowsSorted[i].Color.A * a);
                    _shadowIdsSorted[i] = PrimitiveIds.Faded(_shadowIdsSorted[i], a);
                    break;
                case 3:
                    _underlinesSorted[i].Color = _underlinesSorted[i].Color.WithAlpha(_underlinesSorted[i].Color.A * a);
                    _underlineIdsSorted[i] = PrimitiveIds.Faded(_underlineIdsSorted[i], a);
                    break;
                case 4:
                    _polySpritesSorted[i].Tint = _polySpritesSorted[i].Tint.WithAlpha(_polySpritesSorted[i].Tint.A * a);
                    _polySpriteIdsSorted[i] = PrimitiveIds.Faded(_polySpriteIdsSorted[i], a);
                    break;
                default:
                    _pathsSorted[i].Color = _pathsSorted[i].Color.WithAlpha(_pathsSorted[i].Color.A * a);
                    _pathIdsSorted[i] = PrimitiveIds.Faded(_pathIdsSorted[i], a);
                    break;
            }
        }
    }

    /// <summary>The layer in the high half and the order in the low half.</summary>
    private static ulong SortKeyOf<T>(in T item)
        where T : struct, IScenePrimitive =>
        ((ulong)item.SortLayer << 32) | item.SortOrder;

    private Span<ulong> PrepareKeys(int count)
    {
        if (_keys.Length < count)
        {
            int capacity = Math.Max(count, _keys.Length * 2);
            _keys = new ulong[capacity];
            _keyScratch = new ulong[capacity];
        }

        return _keys.AsSpan(0, count);
    }
}

/// <summary>
/// What sorting needs to know of a primitive (its layer and its draw order), and what working out a frame's damage
/// needs (<see cref="DamageTracker"/>): where it draws, where it is, its clip, and the texture it samples, if any.
/// </summary>
internal interface IScenePrimitive
{
    uint SortOrder { get; }

    uint SortLayer { get; }

    /// <summary>The rectangle it can colour (a shadow's and a blurring composite's are larger than their bounds).</summary>
    Rect DrawnBounds { get; }

    /// <summary>Its bounds, whose top-left corner its content id leaves out (see <see cref="PrimitiveIds"/>).</summary>
    Rect Anchor { get; }

    uint ClipIndex { get; }

    /// <summary>The texture it samples; none (zero) for the kinds that sample none, <see cref="PathFill.SeveralTextures"/> for a path that reads several.</summary>
    /// <remarks>Implemented by every kind, not a default member, which a call on a value type would box.</remarks>
    TextureId SampledTexture { get; }

    /// <summary>The texels it samples, in <see cref="SampledTexture"/>.</summary>
    Rect SampledSource { get; }

    /// <summary>Sets what the scene assigns: the draw order, the layer and the clip (a patch keeps the old ones).</summary>
    void Place(uint order, uint layer, uint clip);
}

/// <summary>
/// Sorts 64-bit keys in ascending order: a bottom-up merge sort over runs first sorted by insertion.
/// Written for <see cref="Scene"/>, whose keys are unique and usually in long ascending runs.
/// </summary>
internal static class KeySort
{
    private const int RunLength = 16;

    /// <summary>Sorts <paramref name="keys"/>, using <paramref name="scratch"/>, which must be at least as long.</summary>
    public static void Sort(Span<ulong> keys, Span<ulong> scratch)
    {
        int count = keys.Length;
        if (scratch.Length < count)
            throw new ArgumentException("The scratch space is shorter than the keys.", nameof(scratch));

        for (int start = 0; start < count; start += RunLength)
            InsertionSort(keys.Slice(start, Math.Min(RunLength, count - start)));
        if (count <= RunLength)
            return;

        Span<ulong> from = keys;
        Span<ulong> to = scratch.Slice(0, count);
        bool inScratch = false;
        for (int width = RunLength; width < count; width *= 2)
        {
            for (int left = 0; left < count; left += 2 * width)
            {
                int middle = Math.Min(left + width, count);
                int right = Math.Min(left + 2 * width, count);
                Merge(from, to, left, middle, right);
            }

            Span<ulong> swap = from;
            from = to;
            to = swap;
            inScratch = !inScratch;
        }

        if (inScratch)
            from.CopyTo(keys);
    }

    private static void InsertionSort(Span<ulong> keys)
    {
        for (int i = 1; i < keys.Length; i++)
        {
            ulong key = keys[i];
            int j = i - 1;
            while (j >= 0 && keys[j] > key)
            {
                keys[j + 1] = keys[j];
                j--;
            }

            keys[j + 1] = key;
        }
    }

    /// <summary>Merges the sorted ranges [left, middle) and [middle, right) of <paramref name="from"/> into <paramref name="to"/>.</summary>
    private static void Merge(ReadOnlySpan<ulong> from, Span<ulong> to, int left, int middle, int right)
    {
        // Already in order across the boundary (or only one range): copy.
        if (middle >= right || from[middle - 1] <= from[middle])
        {
            from.Slice(left, right - left).CopyTo(to.Slice(left));
            return;
        }

        int a = left;
        int b = middle;
        int o = left;
        while (a < middle && b < right)
            to[o++] = from[a] <= from[b] ? from[a++] : from[b++];
        from.Slice(a, middle - a).CopyTo(to.Slice(o));
        o += middle - a;
        from.Slice(b, right - b).CopyTo(to.Slice(o));
    }
}

/// <summary>
/// A transform of the scene's as a paint context pushes it: the map from what is painted from then on to the coordinates
/// painted in before, <c>R(y) = O + L·(y − O) + shift</c>, kept as its parts, so that a range replayed moved pushes, with
/// its origin moved, the very transform that painting it there pushes.
/// </summary>
internal struct TransformRecord
{
    /// <summary>The linear part <c>L</c>: <c>(m11 x + m21 y, m12 x + m22 y)</c>.</summary>
    public float M11, M12, M21, M22;

    /// <summary>The origin <c>O</c> it maps about, in device pixels, as the paint target keeps it.</summary>
    public double OriginX, OriginY;

    /// <summary>The part of the offset that does not depend on the origin.</summary>
    public float ShiftX, ShiftY;

    /// <summary>The map, from the parts.</summary>
    public readonly DrawTransform Relative
    {
        get
        {
            float ox = (float)OriginX, oy = (float)OriginY;
            return new DrawTransform(M11, M12, M21, M22, ox - ((M11 * ox) + (M21 * oy)) + ShiftX, oy - ((M12 * ox) + (M22 * oy)) + ShiftY);
        }
    }

    /// <summary>The same transform for an origin moved.</summary>
    public readonly TransformRecord Moved(float dx, float dy)
    {
        TransformRecord moved = this;
        moved.OriginX += dx;
        moved.OriginY += dy;
        return moved;
    }
}
