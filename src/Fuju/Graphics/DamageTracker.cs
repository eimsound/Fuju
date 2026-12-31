using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Fuju.Graphics;

/// <summary>What a frame changes on its surface: nothing, some rectangles, or everything.</summary>
internal enum DamageKind : byte
{
    /// <summary>The frame draws the same pixels as the last one presented: it need not be presented.</summary>
    None,

    /// <summary>The frame differs only inside <see cref="DamageTracker.Rects"/>.</summary>
    Partial,

    /// <summary>The whole surface is drawn again.</summary>
    Full,
}

/// <summary>
/// Works out which parts of a window's surface a frame changes, by comparing what each frame draws with what the last
/// one drew, tile by tile: the region a renderer has to draw again (<see cref="IRenderer.Render(Scene, Color, FrameDamage)"/>).
/// </summary>
/// <remarks>
/// <para>
/// <b>How.</b> The surface is cut into tiles of <see cref="TileSize"/> device pixels. Every primitive a finished scene
/// draws, in the order the renderer draws it (its batches, in order), is mixed into each tile its visible bounds touch,
/// grown by a pixel for anti-aliasing: its content id (<see cref="PrimitiveIds"/>, which the scene keeps beside it and
/// copies when a range replays), its position and its clip's hash. A tile whose sequence is the one of the last frame
/// draws the same primitives in the same order and therefore the same pixels; every other tile is damaged. The
/// comparison knows nothing of how the scene was built, so nothing that paints has to report what it changed: a moved
/// range, a removed node, a reordered stack, a changed clip or a new colour all change the tiles they touch.
/// </para>
/// <para>
/// <b>What hashing cannot see</b> is reported: texture contents (<see cref="TextureChanged"/>: a bitmap updated in place,
/// an external surface's new frame, a texture number reused), which make every sprite
/// sampling the changed texels differ; and a surface whose contents are gone or unknown (<see cref="InvalidateAll"/>:
/// a resize, a renderer reset), which makes the next frame full.
/// </para>
/// <para>
/// <b>Backdrop blurs</b> read their surroundings: a change anywhere a blur reads damages everything it reads, so that
/// the renderer draws the backdrop again before blurring it (pixels kept from the last frame would hold what was drawn
/// over the blur), and each such region ends up inside one rectangle.
/// </para>
/// <para>
/// The rectangles are disjoint, within the surface, and on tile boundaries (clamped to the surface); a frame whose
/// damage would cover most of the surface is reported <see cref="DamageKind.Full"/>. A warm tracker allocates nothing.
/// </para>
/// </remarks>
internal sealed partial class DamageTracker
{
    /// <summary>The side of a tile, in device pixels.</summary>
    internal const int TileSize = 1 << TileShift;

    private const int TileShift = 6;

    /// <summary>The most rectangles reported; more are merged.</summary>
    internal const int MaxRects = 16;

    /// <summary>Above this share of the surface's pixels, a frame is reported full.</summary>
    private const float FullShare = 0.85f;

    /// <summary>Texture changes kept apart before those of one texture are merged into their bounding box.</summary>
    private const int MaxChanges = 64;

    private PixelSize _size;
    private int _columns;
    private int _rows;
    private ulong[] _tiles = [];
    private ulong[] _previous = [];
    private bool[] _changed = [];
    private bool[] _forced = []; // Tiles of sprites whose texels changed: damaged whatever their hashes say.
    private bool _anyForced;
    private bool _full = true;
    private Color _clear;
    private ulong[] _clipHashes = new ulong[16];
    private int _clipCount;
    private Blur[] _blurs = new Blur[4];
    private int _blurCount;
    private TextureChange[] _changes = new TextureChange[8];
    private int _changeCount;
    private PixelRect[] _rects = new PixelRect[MaxRects * 2];
    private int _rectCount;
    private PixelRect[] _runs = new PixelRect[64];

    // The frames that changed something, numbered from one, and what each changed: what a renderer drawing into one of
    // several buffers in turn draws again (TryGetSince). A frame that changes nothing is not presented and gets no number.
    private const int HistoryLength = 8;
    private readonly HistoryEntry[] _history = new HistoryEntry[HistoryLength];
    private bool[] _union = [];
    private PixelRect[] _sinceRects = new PixelRect[MaxRects * 2];
    private int _sinceCount;

    private struct HistoryEntry
    {
        public long Frame; // Zero: no entry.
        public bool Whole;
        public bool[] Tiles;
    }

    /// <summary>A backdrop blur of the frame: what it draws over and what it reads, in device pixels.</summary>
    private struct Blur
    {
        public PixelRect Drawn;
        public PixelRect Read;

        // Drawn into the surface (layer zero), whose pixels outside the damage are the last frame's: whoever draws any of
        // it must draw again all it reads. A blur inside a layer reads that layer's target, which is drawn whole.
        public bool OnSurface;
    }

    private struct TextureChange
    {
        public uint Texture;
        public PixelRect Region; // Empty: the whole texture.
        public bool Exclusive; // Sampled only by sprites painted in the same frame (TrackingRenderer).
    }

    /// <summary>The rectangles of the last <see cref="DamageKind.Partial"/> frame.</summary>
    internal ReadOnlySpan<PixelRect> Rects => _rects.AsSpan(0, _rectCount);

    /// <summary>What the last frame compared changes.</summary>
    internal DamageKind LastKind { get; private set; } = DamageKind.Full;

    /// <summary>The number of the last frame that changed something (zero before the first).</summary>
    internal long Frame { get; private set; }

    /// <summary>
    /// What changed between the frame numbered <paramref name="frame"/> and the last one, as disjoint rectangles that
    /// keep the rules of <see cref="Rects"/> (every blur on the surface within the rectangle that draws it): empty if it is
    /// the last one. False when that frame is not known any more (too old, before a whole frame, or after the last), or
    /// when the change would cover most of the surface: then everything is drawn. The span is valid until the next call.
    /// </summary>
    internal bool TryGetSince(long frame, out ReadOnlySpan<PixelRect> rects)
    {
        rects = default;
        if (frame == Frame && frame > 0)
            return true;
        if (frame <= 0 || frame > Frame || Frame - frame > HistoryLength)
            return false;
        if (frame == Frame - 1 && LastKind == DamageKind.Partial)
        {
            rects = Rects;
            return true;
        }

        int count = _columns * _rows;
        Span<bool> union = _union.AsSpan(0, count);
        union.Clear();
        for (long f = frame + 1; f <= Frame; f++)
        {
            ref readonly HistoryEntry entry = ref _history[(int)(f % HistoryLength)];
            if (entry.Frame != f || entry.Whole)
                return false;
            ReadOnlySpan<bool> tiles = entry.Tiles.AsSpan(0, count);
            for (int i = 0; i < count; i++)
                union[i] |= tiles[i];
        }

        // The union is spread over this frame's blurs and cut into rectangles, as one frame's change is.
        (bool[] changed, PixelRect[] kept, int keptCount) = (_changed, _rects, _rectCount);
        (_changed, _rects, _rectCount) = (_union, _sinceRects, 0);
        SpreadOverBlurs();
        BuildRects();
        (_union, _sinceRects, _sinceCount) = (_changed, _rects, _rectCount);
        (_changed, _rects, _rectCount) = (changed, kept, keptCount);

        long area = 0;
        for (int i = 0; i < _sinceCount; i++)
            area += (long)_sinceRects[i].Width * _sinceRects[i].Height;
        if (area > FullShare * _size.Width * _size.Height)
            return false;
        rects = _sinceRects.AsSpan(0, _sinceCount);
        return true;
    }

    /// <summary>Numbers a frame that changes something and remembers what it changes.</summary>
    private DamageKind Record(DamageKind kind)
    {
        LastKind = kind;
        if (kind == DamageKind.None)
            return kind;
        Frame++;
        ref HistoryEntry entry = ref _history[(int)(Frame % HistoryLength)];
        entry.Frame = Frame;
        entry.Whole = kind == DamageKind.Full;
        if (!entry.Whole)
        {
            _changed.AsSpan(0, _columns * _rows).CopyTo(entry.Tiles);
        }

        return kind;
    }

    /// <summary>The number of pixels the last frame drew again: the surface's for a full frame, zero for none.</summary>
    internal long DamagedPixels { get; private set; }

    /// <summary>Makes the next frame full: what the surface shows is no longer known to be the last frame.</summary>
    internal void InvalidateAll() => _full = true;

    /// <summary>Texels of a texture changed (or the texture was created, replaced or destroyed): every sprite sampling them is drawn again.</summary>
    /// <param name="texture">The texture.</param>
    /// <param name="region">The texels that changed; empty for the whole texture.</param>
    /// <param name="exclusive">Whether only sprites painted in the same frame can sample them (see <see cref="TrackingRenderer"/>).</param>
    internal void TextureChanged(TextureId texture, PixelRect region, bool exclusive = false)
    {
        if (texture.Value == 0)
            return;
        for (int i = 0; i < _changeCount; i++)
        {
            ref TextureChange change = ref _changes[i];
            if (change.Texture != texture.Value)
                continue;
            change.Exclusive &= exclusive; // A number handed from one owner to another: the stricter one counts.
            if (change.Region.IsEmpty || region.IsEmpty)
            {
                change.Region = default;
                return;
            }

            if (change.Region.Contains(region))
                return;
            if (_changeCount >= MaxChanges)
            {
                change.Region = change.Region.Union(region); // Too many apart: one box per texture.
                return;
            }
        }

        if (_changeCount == _changes.Length)
            Array.Resize(ref _changes, _changes.Length * 2);
        _changes[_changeCount++] = new TextureChange { Texture = texture.Value, Region = region, Exclusive = exclusive };
    }

    /// <summary>
    /// Compares a finished scene, about to be presented on a surface of <paramref name="size"/> cleared to
    /// <paramref name="clear"/>, with the last one compared, and says what it changes.
    /// </summary>
    internal DamageKind Compute(Scene scene, PixelSize size, Color clear)
    {
        _rectCount = 0;
        if (size.Width <= 0 || size.Height <= 0)
        {
            _full = true;
            _changeCount = 0;
            DamagedPixels = 0;
            return Record(DamageKind.Full);
        }

        if (size != _size)
            Resize(size);
        if (clear != _clear)
        {
            _clear = clear;
            _full = true;
        }

        HashScene(scene);
        _changeCount = 0;
        (_tiles, _previous) = (_previous, _tiles);
        bool stale = _anyStale;
        _anyStale = false;
        if (_full)
        {
            _full = false;
            if (stale)
                _stale.AsSpan(0, _columns * _rows).Clear();
            DamagedPixels = (long)size.Width * size.Height;
            return Record(DamageKind.Full);
        }

        int count = _columns * _rows;
        bool any = false;
        for (int i = 0; i < count; i++)
        {
            bool changed = _tiles[i] != _previous[i] || _forced[i];
            _changed[i] = changed;
            any |= changed;
        }

        if (stale)
        {
            // Tiles a patched frame changed: their hashes kept are of what they showed before it.
            for (int i = 0; i < count; i++)
            {
                if (_stale[i])
                {
                    _changed[i] = true;
                    _stale[i] = false;
                    any = true;
                }
            }
        }

        if (!any)
        {
            DamagedPixels = 0;
            return Record(DamageKind.None);
        }

        SpreadOverBlurs();
        BuildRects();
        long area = 0;
        for (int i = 0; i < _rectCount; i++)
            area += (long)_rects[i].Width * _rects[i].Height;
        if (area > FullShare * size.Width * size.Height)
        {
            _rectCount = 0;
            DamagedPixels = (long)size.Width * size.Height;
            return Record(DamageKind.Full);
        }

        DamagedPixels = area;
        return Record(DamageKind.Partial);
    }

    private void Resize(PixelSize size)
    {
        _size = size;
        _columns = (size.Width + TileSize - 1) / TileSize;
        _rows = (size.Height + TileSize - 1) / TileSize;
        int count = _columns * _rows;
        if (_tiles.Length < count)
        {
            _tiles = new ulong[count];
            _previous = new ulong[count];
            _changed = new bool[count];
            _forced = new bool[count];
            _stale = new bool[count];
            _union = new bool[count];
            for (int i = 0; i < HistoryLength; i++)
                _history[i].Tiles = new bool[count]; // With the grid, so that frames after it allocate nothing.
        }

        for (int i = 0; i < HistoryLength; i++)
            _history[i].Frame = 0; // Tiles of another grid: no frame before the whole one that follows is known.
        _stale.AsSpan(0, count).Clear();
        _anyStale = false;

        _full = true;
    }

    // ---- Hashing ----

    private void HashScene(Scene scene)
    {
        int count = _columns * _rows;
        // A seed that differs from any sequence of mixes, so that a tile nothing touches has a hash of its own.
        _tiles.AsSpan(0, count).Fill(0x6A09E667F3BCC909UL);
        if (_anyForced)
        {
            _forced.AsSpan(0, count).Clear();
            _anyForced = false;
        }

        _blurCount = 0;

        ReadOnlySpan<ClipRect> clips = scene.Clips;
        if (_clipHashes.Length < clips.Length)
            _clipHashes = new ulong[Math.Max(clips.Length, _clipHashes.Length * 2)];
        _clipCount = clips.Length;
        for (int i = 0; i < clips.Length; i++)
        {
            // An entry's chain confines what references it too: its hash holds that of the entry it chains to.
            uint outer = clips[i].Outer;
            ulong seed = outer != 0 && outer < (uint)i ? _clipHashes[outer] ^ 0x0C7E_12C0_FFEEUL : 0xC11Bu;
            _clipHashes[i] = PrimitiveIds.OfAll(seed, MemoryMarshal.Cast<ClipRect, ulong>(clips.Slice(i, 1)));
        }

        ReadOnlySpan<Batch> batches = scene.Batches;
        for (int b = 0; b < batches.Length; b++)
        {
            Batch batch = batches[b];
            ulong layer = (ulong)(uint)batch.Layer << 8;
            switch (batch.Kind)
            {
                case PrimitiveKind.Quad:
                    HashBatch(scene.Quads.Slice(batch.Start, batch.Count), scene.QuadIds.Slice(batch.Start, batch.Count), layer, clips, scene);
                    break;
                case PrimitiveKind.MonoSprite:
                    HashBatch(scene.MonoSprites.Slice(batch.Start, batch.Count), scene.MonoSpriteIds.Slice(batch.Start, batch.Count), layer, clips, scene);
                    break;
                case PrimitiveKind.Shadow:
                    HashBatch(scene.Shadows.Slice(batch.Start, batch.Count), scene.ShadowIds.Slice(batch.Start, batch.Count), layer, clips, scene);
                    break;
                case PrimitiveKind.Underline:
                    HashBatch(scene.Underlines.Slice(batch.Start, batch.Count), scene.UnderlineIds.Slice(batch.Start, batch.Count), layer, clips, scene);
                    break;
                case PrimitiveKind.PolySprite:
                    HashBatch(scene.PolySprites.Slice(batch.Start, batch.Count), scene.PolySpriteIds.Slice(batch.Start, batch.Count), layer, clips, scene);
                    break;
                case PrimitiveKind.Path:
                    HashBatch(scene.PathFills.Slice(batch.Start, batch.Count), scene.PathFillIds.Slice(batch.Start, batch.Count), layer, clips, scene);
                    break;
                case PrimitiveKind.Layer:
                {
                    ReadOnlySpan<LayerComposite> items = scene.LayerComposites.Slice(batch.Start, batch.Count);
                    for (int i = 0; i < items.Length; i++)
                    {
                        ref readonly LayerComposite p = ref items[i];
                        Touch(PrimitiveIds.Placed(PrimitiveIds.Of(p, scene) ^ layer, p.Bounds, ClipHash(p.Clip)), p.PaintBounds, p.Clip, clips);
                        if ((p.Flags & LayerComposite.BackdropFlag) != 0)
                            AddBlur(p, clips, batch.Layer == 0);
                    }

                    break;
                }
            }
        }
    }

    /// <summary>
    /// Mixes a batch's primitives into the tiles they touch, in order: what <see cref="Touch"/> does for one, in one loop
    /// whose state stays in registers. A run of primitives in one tile (a line of glyphs) is mixed in a register and
    /// stored once, which is where most of a frame's primitives are.
    /// </summary>
    private void HashBatch<T>(ReadOnlySpan<T> items, ReadOnlySpan<ulong> ids, ulong layer, ReadOnlySpan<ClipRect> clips, Scene scene)
        where T : struct, IScenePrimitive
    {
        ulong[] tiles = _tiles;
        ulong[] clipHashes = _clipHashes;
        int clipCount = _clipCount, columns = _columns, rows = _rows;
        float width = _size.Width, height = _size.Height;
        bool changes = _changeCount > 0;
        int run = -1; // The tile whose hash is in runHash, not yet stored.
        ulong runHash = 0;
        for (int i = 0; i < items.Length; i++)
        {
            // Not a readonly reference: members of a generic struct called through one copy the whole struct each time.
            ref T p = ref Unsafe.AsRef(in items[i]);
            Rect drawn = p.DrawnBounds;
            uint clip = p.ClipIndex;
            if (clip != 0 && clip < (uint)clips.Length && clips[(int)clip].Transform is { IsIdentity: false } transform)
                drawn = transform.Map(drawn); // Drawn where its clip entry's transform puts it.
            float left = drawn.X, top = drawn.Y, right = drawn.X + drawn.Width, bottom = drawn.Y + drawn.Height;
            if (clip != 0 && clip < (uint)clips.Length)
            {
                ref readonly Rect c = ref clips[(int)clip].Bounds;
                left = MathF.Max(left, c.X);
                top = MathF.Max(top, c.Y);
                right = MathF.Min(right, c.X + c.Width);
                bottom = MathF.Min(bottom, c.Y + c.Height);
            }

            // Nothing visible (or NaN, which compares false), or nothing within the surface a pixel around it.
            if (!(right > left && bottom > top) || !(right + 1 > 0 && bottom + 1 > 0 && left - 1 < width && top - 1 < height))
                continue;
            int x0 = left - 1 <= 0 ? 0 : (int)(left - 1) >> TileShift;
            int y0 = top - 1 <= 0 ? 0 : (int)(top - 1) >> TileShift;
            int x1 = right + 1 >= width ? columns - 1 : (int)(right + 1) >> TileShift;
            int y1 = bottom + 1 >= height ? rows - 1 : (int)(bottom + 1) >> TileShift;
            ulong hash = PrimitiveIds.Placed(ids[i] ^ layer, p.Anchor, clip < (uint)clipCount ? clipHashes[clip] : clip);
            bool forced = changes && SamplesChanged(ref p, scene);

            if (x0 == x1 && y0 == y1 && !forced)
            {
                int index = y0 * columns + x0;
                if (index != run)
                {
                    if (run >= 0)
                        tiles[run] = runHash;
                    run = index;
                    runHash = tiles[index];
                }

                runHash = (BitOperations.RotateLeft(runHash, 7) ^ hash) * 0x9E3779B97F4A7C15UL;
                continue;
            }

            if (run >= 0)
            {
                tiles[run] = runHash;
                run = -1;
            }

            for (int y = y0; y <= y1; y++)
            {
                int row = y * columns;
                for (int x = x0; x <= x1; x++)
                {
                    ref ulong tile = ref tiles[row + x];
                    tile = (BitOperations.RotateLeft(tile, 7) ^ hash) * 0x9E3779B97F4A7C15UL;
                }

                if (forced)
                    _forced.AsSpan(row + x0, x1 - x0 + 1).Fill(true);
            }

            _anyForced |= forced;
        }

        if (run >= 0)
            tiles[run] = runHash;
    }

    private ulong ClipHash(uint clip) => clip < (uint)_clipCount ? _clipHashes[clip] : clip;

    /// <summary>Whether a primitive of a scene samples texels that changed since the last frame, in any of the textures it reads.</summary>
    private bool SamplesChanged<T>(ref T p, Scene scene)
        where T : struct, IScenePrimitive
    {
        TextureId texture = p.SampledTexture;
        if (texture.Value == 0)
            return false;
        if (texture != PathFill.SeveralTextures)
            return Sampled(texture, p.SampledSource);
        foreach (ref readonly PathPaint paint in scene.PaintsOf(Unsafe.As<T, PathFill>(ref p)))
        {
            if (paint.Kind == PathPaintKind.Image && Sampled(paint.Texture, PathFill.WholeTexture))
                return true;
        }

        return false;
    }

    /// <summary>Whether a sprite samples texels that changed since the last frame.</summary>
    private bool Sampled(TextureId texture, Rect source)
    {
        PixelRect texels = Cover(source).Inflate(1); // Filtering reads a texel around the source.
        for (int i = 0; i < _changeCount; i++)
        {
            ref readonly TextureChange change = ref _changes[i];
            if (change.Texture == texture.Value && (change.Region.IsEmpty || change.Region.Intersects(texels)))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Mixes a hash into every tile the visible part of a primitive touches, a pixel wider on each side; with
    /// <paramref name="forced"/> (it samples texels that changed), also damages them.
    /// </summary>
    private void Touch(ulong hash, in Rect bounds, uint clip, ReadOnlySpan<ClipRect> clips, bool forced = false)
    {
        float left = bounds.X, top = bounds.Y, right = bounds.X + bounds.Width, bottom = bounds.Y + bounds.Height;
        if (clip != 0 && clip < (uint)clips.Length)
        {
            ref readonly Rect c = ref clips[(int)clip].Bounds;
            left = MathF.Max(left, c.X);
            top = MathF.Max(top, c.Y);
            right = MathF.Min(right, c.X + c.Width);
            bottom = MathF.Min(bottom, c.Y + c.Height);
        }

        // Nothing visible (or NaN, which compares false), or nothing within the surface a pixel around it.
        if (!(right > left && bottom > top) || !(right + 1 > 0 && bottom + 1 > 0 && left - 1 < _size.Width && top - 1 < _size.Height))
            return;
        int x0 = left - 1 <= 0 ? 0 : (int)(left - 1) >> TileShift;
        int y0 = top - 1 <= 0 ? 0 : (int)(top - 1) >> TileShift;
        int x1 = right + 1 >= _size.Width ? _columns - 1 : (int)(right + 1) >> TileShift;
        int y1 = bottom + 1 >= _size.Height ? _rows - 1 : (int)(bottom + 1) >> TileShift;
        ulong[] tiles = _tiles;
        if (x0 == x1 && y0 == y1)
        {
            // Most primitives (glyphs, icons, small boxes) touch one tile.
            ref ulong tile = ref tiles[y0 * _columns + x0];
            tile = (BitOperations.RotateLeft(tile, 7) ^ hash) * 0x9E3779B97F4A7C15UL;
            if (forced)
            {
                _forced[y0 * _columns + x0] = true;
                _anyForced = true;
            }

            return;
        }

        for (int y = y0; y <= y1; y++)
        {
            int row = y * _columns;
            for (int x = x0; x <= x1; x++)
            {
                ref ulong tile = ref tiles[row + x];
                tile = (BitOperations.RotateLeft(tile, 7) ^ hash) * 0x9E3779B97F4A7C15UL;
            }

            if (forced)
                _forced.AsSpan(row + x0, x1 - x0 + 1).Fill(true);
        }

        _anyForced |= forced;
    }

    // ---- Backdrop blurs ----

    /// <summary>
    /// Notes where a backdrop-reading composite draws (its bounds, a pixel wider, within its clip) and what it reads:
    /// that grown by <see cref="LayerComposite.BackdropReach"/>.
    /// </summary>
    private void AddBlur(in LayerComposite composite, ReadOnlySpan<ClipRect> clips, bool onSurface)
    {
        var surface = new PixelRect(0, 0, _size.Width, _size.Height);
        PixelRect region = Cover(composite.Bounds).Inflate(1);
        if (composite.Clip != 0 && composite.Clip < (uint)clips.Length)
            region = region.Intersect(Cover(clips[(int)composite.Clip].Bounds));
        PixelRect drawn = region.Intersect(surface);
        if (drawn.IsEmpty)
            return;
        int reach = composite.BackdropReach > 0 ? (int)MathF.Ceiling(composite.BackdropReach) + 1 : 0;
        PixelRect read = (reach > 0 ? region.Inflate(reach) : region).Intersect(surface);
        if (_blurCount == _blurs.Length)
            Array.Resize(ref _blurs, _blurs.Length * 2);
        _blurs[_blurCount++] = new Blur { Drawn = drawn, Read = read, OnSurface = onSurface };
    }

    /// <summary>Damages all of what each blur reads where any of it is damaged, until no blur adds more.</summary>
    private void SpreadOverBlurs()
    {
        bool spread = _blurCount > 0;
        while (spread)
        {
            spread = false;
            for (int b = 0; b < _blurCount; b++)
            {
                TileRange(_blurs[b].Read, out int x0, out int y0, out int x1, out int y1);
                bool touched = false, complete = true;
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        bool changed = _changed[y * _columns + x];
                        touched |= changed;
                        complete &= changed;
                    }
                }

                if (!touched || complete)
                    continue;
                for (int y = y0; y <= y1; y++)
                    _changed.AsSpan(y * _columns + x0, x1 - x0 + 1).Fill(true);
                spread = true;
            }
        }
    }

    private void TileRange(PixelRect rect, out int x0, out int y0, out int x1, out int y1)
    {
        x0 = Math.Clamp(rect.X / TileSize, 0, _columns - 1);
        y0 = Math.Clamp(rect.Y / TileSize, 0, _rows - 1);
        x1 = Math.Clamp((rect.Right - 1) / TileSize, 0, _columns - 1);
        y1 = Math.Clamp((rect.Bottom - 1) / TileSize, 0, _rows - 1);
    }

    // ---- Rectangles ----

    /// <summary>
    /// Turns the damaged tiles into disjoint rectangles: runs of tiles in each row, a run joined to the one above it that
    /// spans the same columns; then every blur's region that was damaged inside one rectangle, and at most
    /// <see cref="MaxRects"/>.
    /// </summary>
    private void BuildRects()
    {
        int runCount = 0;
        int open = 0; // Runs of the row above that may still grow downwards: _runs[openStart .. runCount).
        for (int y = 0; y < _rows; y++)
        {
            int rowStart = runCount;
            int x = 0;
            while (x < _columns)
            {
                if (!_changed[y * _columns + x])
                {
                    x++;
                    continue;
                }

                int start = x;
                while (x < _columns && _changed[y * _columns + x])
                    x++;
                var run = new PixelRect(start * TileSize, y * TileSize, (x - start) * TileSize, TileSize);

                // Joins a run of the row above with the same columns.
                bool joined = false;
                for (int r = open; r < rowStart; r++)
                {
                    ref PixelRect above = ref _runs[r];
                    if (above.X == run.X && above.Width == run.Width && above.Bottom == run.Y)
                    {
                        // Moved to this row's list, so that the next row can join it too.
                        PixelRect grown = new(above.X, above.Y, above.Width, above.Height + TileSize);
                        above = default;
                        AddRun(ref runCount, grown);
                        joined = true;
                        break;
                    }
                }

                if (!joined)
                    AddRun(ref runCount, run);
            }

            open = rowStart;
        }

        PixelRect surface = new(0, 0, _size.Width, _size.Height);
        _rectCount = 0;
        for (int r = 0; r < runCount; r++)
        {
            PixelRect rect = _runs[r].Intersect(surface);
            if (!rect.IsEmpty)
                AddRect(rect);
        }

        // A rectangle that draws any of a blur on the surface must hold all the blur reads (pixels outside the damage are
        // the last frame's, with whatever was drawn over the blur). Merging rectangles can bring one over a blur, so the
        // rule and the limit on their number are applied again until neither changes anything.
        bool changed = true;
        while (changed)
        {
            changed = false;
            for (int b = 0; b < _blurCount; b++)
            {
                ref readonly Blur blur = ref _blurs[b];
                if (!blur.OnSurface)
                    continue;
                for (int i = 0; i < _rectCount; i++)
                {
                    PixelRect rect = _rects[i];
                    if (!rect.Intersects(blur.Drawn) || rect.Contains(blur.Read))
                        continue;
                    Absorb(rect.Union(blur.Read).Intersect(surface)); // Takes the rectangle out and its union in.
                    changed = true;
                    break;
                }
            }

            if (!changed && _rectCount > MaxRects)
            {
                MergeCheapestPair();
                changed = true;
            }
        }
    }

    private void AddRun(ref int count, PixelRect run)
    {
        if (count == _runs.Length)
            Array.Resize(ref _runs, _runs.Length * 2);
        _runs[count++] = run;
    }

    private void AddRect(PixelRect rect)
    {
        if (_rectCount == _rects.Length)
            Array.Resize(ref _rects, _rects.Length * 2);
        _rects[_rectCount++] = rect;
    }

    /// <summary>Replaces every rectangle that shares a pixel with <paramref name="rect"/> by their bounding box, until none overlaps.</summary>
    private void Absorb(PixelRect rect)
    {
        bool grew = true;
        while (grew)
        {
            grew = false;
            int kept = 0;
            for (int i = 0; i < _rectCount; i++)
            {
                if (_rects[i].Intersects(rect))
                {
                    if (!rect.Contains(_rects[i]))
                    {
                        rect = rect.Union(_rects[i]);
                        grew = true;
                    }

                    continue;
                }

                _rects[kept++] = _rects[i];
            }

            _rectCount = kept;
        }

        AddRect(rect);
    }

    /// <summary>Merges the two rectangles whose bounding box adds the fewest pixels.</summary>
    private void MergeCheapestPair()
    {
        int a = 0, b = 1;
        long best = long.MaxValue;
        for (int i = 0; i < _rectCount; i++)
        {
            for (int j = i + 1; j < _rectCount; j++)
            {
                PixelRect u = _rects[i].Union(_rects[j]);
                long added = (long)u.Width * u.Height - (long)_rects[i].Width * _rects[i].Height - (long)_rects[j].Width * _rects[j].Height;
                if (added < best)
                {
                    best = added;
                    a = i;
                    b = j;
                }
            }
        }

        PixelRect merged = _rects[a].Union(_rects[b]);
        _rects[b] = _rects[--_rectCount]; // b > a: the last one moves into b, then the new last one into a.
        _rects[a] = _rects[--_rectCount];
        Absorb(merged); // Their bounding box may overlap others.
    }

    /// <summary>The smallest rectangle of whole pixels covering a rectangle, limited to a sane range.</summary>
    internal static PixelRect Cover(Rect rect)
    {
        if (!(rect.Width > 0 && rect.Height > 0))
            return default;
        float left = MathF.Max(MathF.Floor(rect.X), -1e7f), top = MathF.Max(MathF.Floor(rect.Y), -1e7f);
        float right = MathF.Min(MathF.Ceiling(rect.X + rect.Width), 1e7f), bottom = MathF.Min(MathF.Ceiling(rect.Y + rect.Height), 1e7f);
        return right > left && bottom > top ? new PixelRect((int)left, (int)top, (int)(right - left), (int)(bottom - top)) : default;
    }
}

/// <summary>Helpers on <see cref="PixelRect"/> that only the core needs.</summary>
internal static class PixelRectExtensions
{
    /// <summary>The rectangle grown by <paramref name="amount"/> pixels on every side.</summary>
    internal static PixelRect Inflate(this PixelRect rect, int amount) =>
        new(rect.X - amount, rect.Y - amount, rect.Width + 2 * amount, rect.Height + 2 * amount);
}
