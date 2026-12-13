namespace Fuju.Graphics;

/// <summary>What an <see cref="AtlasAllocator"/> tells the cache that owns a slot when it evicts it.</summary>
internal interface IAtlasClient
{
    /// <summary>The allocator took the slot back; the cache must forget it. The slot's number may be reused at once.</summary>
    void Evicted(int slot);
}

/// <summary>
/// The textures of one renderer that an atlas packs entries into, and the policy that keeps them within a memory
/// budget: shared pages, packed by <see cref="AtlasPage"/>, and textures of their own for entries too large for a page.
/// </summary>
/// <remarks>
/// <para>
/// <b>Never evicted:</b> a slot used in the frame being painted (its <see cref="Touch"/> or allocation is this frame's),
/// or drawn by the previous frame's scene, which holds every range a node can replay. Every sprite of the scene being
/// painted is one or the other: freshly painted sprites looked their slot up this frame, replayed ones are copies of
/// the previous scene's. So no sprite that is drawn, now or by a later replay, ever samples an evicted slot. The
/// previous scene's slots are found by scanning its sprites once per frame, and only in a frame that must evict.
/// </para>
/// <para>
/// <b>Policy</b>, when a rectangle fits in no page:
/// </para>
/// <list type="number">
/// <item>Evict every slot unused for <see cref="EvictionAge"/> painted frames, and try every page again.</item>
/// <item>Open a new page if that keeps the textures within <see cref="BudgetBytes"/>.</item>
/// <item>
/// Otherwise empty the page least recently used as a whole (that none of whose slots may be evicted), which also
/// undoes its packing: shelf heights are fixed only until a page is empty. Its entries are rasterised again when
/// next drawn.
/// </item>
/// <item>Otherwise evict textures of their own, least recently used first, to make room for a page.</item>
/// <item>
/// Otherwise (everything is on screen) open a page beyond the budget. Pages above the budget are destroyed as soon
/// as they are empty.
/// </item>
/// </list>
/// <para>
/// A texture of its own is created to the entry's size; first the least recently used textures of their own and
/// then aged slots are evicted until it fits the budget, and it exceeds the budget only when what is on screen needs it.
/// </para>
/// <para>
/// Cost: steps 1 to 4 walk the slots once (hundreds to a few thousand) and, once per frame, the previous scene's
/// sprites; a page emptied in step 3 then takes many entries before the next eviction, so the cost is amortised.
/// </para>
/// </remarks>
internal sealed class AtlasAllocator : IDisposable
{
    /// <summary>Texels of empty space after each entry, so that filtering never reads a neighbour.</summary>
    public const int Spacing = 1;

    private struct Slot
    {
        public TextureId Texture;
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public int Page;     // -1: a texture of its own; -2: free
        public int Shelf;
        public uint LastUsed;
        public IAtlasClient? Client;
        public int NextFree;
    }

    private readonly IRenderer _renderer;
    private readonly TextureFormat _format;
    private readonly int _bytesPerTexel;
    private readonly bool _ownTextures;
    private readonly bool _exactSources;
    private readonly List<AtlasPage?> _pages = [];
    private Slot[] _slots = new Slot[64];
    private int _slotCount;
    private int _freeSlot = -1;
    private int _liveSlots;
    private Scene? _previous;
    private uint _frame = 1;
    private uint _protectedFrame;
    private readonly HashSet<ulong> _protected = [];
    private readonly List<Rect> _protectedRects = [];
    private readonly List<TextureId> _protectedTextures = [];

    /// <summary>Creates an allocator.</summary>
    /// <param name="renderer">The renderer that owns the textures.</param>
    /// <param name="format">The format of every texture.</param>
    /// <param name="pageSize">The side of a page; limited to the renderer's largest texture.</param>
    /// <param name="budgetBytes">The memory the textures may take; see <see cref="BudgetBytes"/>.</param>
    /// <param name="ownTextures">Whether entries too large for a page get textures of their own; otherwise they cannot be allocated.</param>
    /// <param name="exactSources">
    /// Whether every colour sprite drawn from these textures samples exactly one whole slot (colour glyphs), so that the
    /// previous scene protects slots by their origin, as for masks, rather than by any overlap (images, which may draw part of a slot).
    /// </param>
    public AtlasAllocator(IRenderer renderer, TextureFormat format, int pageSize, long budgetBytes, bool ownTextures, bool exactSources = false)
    {
        _renderer = renderer;
        _format = format;
        _exactSources = format == TextureFormat.Alpha8 || exactSources;
        _bytesPerTexel = format == TextureFormat.Alpha8 ? 1 : 4;
        _ownTextures = ownTextures;
        PageSize = Math.Min(pageSize, renderer.MaxTextureSize);
        BudgetBytes = budgetBytes;
    }

    /// <summary>The side of every page, in texels.</summary>
    public int PageSize { get; }

    /// <summary>
    /// The memory the textures may take, in bytes: pages and textures of their own together. Exceeded only while what
    /// the frame draws needs more (see the remarks).
    /// </summary>
    public long BudgetBytes { get; set; }

    /// <summary>How many painted frames a slot must go unused before it is evicted ahead of the budget's need.</summary>
    public uint EvictionAge { get; set; } = 120;

    /// <summary>The number of pages.</summary>
    public int PageCount { get; private set; }

    /// <summary>The number of textures of their own.</summary>
    public int OwnTextureCount { get; private set; }

    /// <summary>The memory the textures take now, in bytes.</summary>
    public long Bytes { get; private set; }

    /// <summary>The largest <see cref="Bytes"/> has been.</summary>
    public long PeakBytes { get; private set; }

    /// <summary>The number of slots allocated and not freed or evicted.</summary>
    public int LiveSlots => _liveSlots;

    /// <summary>The number of slots evicted so far.</summary>
    public int EvictedCount { get; private set; }

    /// <summary>The number of pages emptied as a whole so far (step 3 of the policy).</summary>
    public int PagesRecycled { get; private set; }

    /// <summary>The current painted frame, as the slots' last use counts it.</summary>
    public uint Frame => _frame;

    /// <summary>Starts a painted frame, whose scene is being filled; <paramref name="previous"/> is the scene drawn last.</summary>
    public void BeginFrame(Scene? previous)
    {
        _frame++;
        _previous = previous;
        if (Bytes > BudgetBytes)
            DestroyEmptyPages();
    }

    /// <summary>Marks a slot as used in this frame.</summary>
    public void Touch(int slot) => _slots[slot].LastUsed = _frame;

    /// <summary>The texture of a slot.</summary>
    public TextureId TextureOf(int slot) => _slots[slot].Texture;

    /// <summary>The rectangle of a slot in its texture, in texels.</summary>
    public Rect SourceOf(int slot)
    {
        ref Slot s = ref _slots[slot];
        return new Rect(s.X, s.Y, s.Width, s.Height);
    }

    /// <summary>
    /// Finds room for a rectangle, evicting under the policy if it must, and records its owner.
    /// </summary>
    /// <param name="width">The width, in texels; at least one.</param>
    /// <param name="height">The height, in texels; at least one.</param>
    /// <param name="client">Told if the slot is evicted.</param>
    /// <returns>The slot's number, or -1 if the rectangle is larger than this allocator can ever hold.</returns>
    public int Allocate(int width, int height, IAtlasClient client)
    {
        int w = width + Spacing, h = height + Spacing;
        if (w > PageSize || h > PageSize)
            return _ownTextures ? AllocateOwn(width, height, client) : -1;

        if (TryPlace(w, h, out int page, out int x, out int y, out int shelf) ||
            EvictAged() > 0 && TryPlace(w, h, out page, out x, out y, out shelf))
            return NewSlot(page, x, y, shelf, width, height, client);

        long pageBytes = (long)PageSize * PageSize * _bytesPerTexel;
        if (Bytes + pageBytes > BudgetBytes)
        {
            page = RecycleLeastRecentPage();
            if (page < 0 && EvictOwnUntil(BudgetBytes - pageBytes))
                page = -1;
            if (page >= 0)
            {
                _pages[page]!.TryAllocate(w, h, out x, out y, out shelf);
                return NewSlot(page, x, y, shelf, width, height, client);
            }
        }

        page = OpenPage();
        _pages[page]!.TryAllocate(w, h, out x, out y, out shelf);
        return NewSlot(page, x, y, shelf, width, height, client);
    }

    /// <summary>Whether <see cref="Dispose"/> has run: every texture is gone and slots mean nothing.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Gives a slot back at its owner's request (the owner already forgot it). Does nothing once disposed.</summary>
    public void Free(int slot)
    {
        if (!IsDisposed)
            Release(slot, notify: false);
    }

    /// <summary>Whether a live slot occupies exactly this rectangle of this texture; for tests.</summary>
    public bool Holds(TextureId texture, Rect source)
    {
        for (int i = 0; i < _slotCount; i++)
        {
            ref Slot s = ref _slots[i];
            if (s.Page != -2 && s.Texture == texture && s.X == source.X && s.Y == source.Y && s.Width == source.Width && s.Height == source.Height)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The renderer lost its textures' contents (<see cref="Platform.IWindowEvents.OnRendererReset"/>): every slot is
    /// evicted, its owner told, so that what is drawn next is written again. The pages stay, empty.
    /// </summary>
    public void ResetContents()
    {
        if (IsDisposed)
            return;
        for (int i = 0; i < _slotCount; i++)
            Release(i, notify: true);
    }

    /// <summary>Destroys every texture. The owners' caches must be dropped too.</summary>
    public void Dispose()
    {
        foreach (AtlasPage? page in _pages)
        {
            if (page is not null)
                _renderer.DestroyTexture(page.Texture);
        }

        for (int i = 0; i < _slotCount; i++)
        {
            if (_slots[i].Page == -1)
                _renderer.DestroyTexture(_slots[i].Texture);
        }

        _pages.Clear();
        _slotCount = 0;
        _freeSlot = -1;
        _liveSlots = 0;
        PageCount = OwnTextureCount = 0;
        Bytes = 0;
        IsDisposed = true;
    }

    private bool TryPlace(int w, int h, out int page, out int x, out int y, out int shelf)
    {
        // The newest page first (where packing is still going on), then the others.
        for (int i = _pages.Count - 1; i >= 0; i--)
        {
            if (_pages[i] is { } p && p.TryAllocate(w, h, out x, out y, out shelf))
            {
                page = i;
                return true;
            }
        }

        page = x = y = shelf = 0;
        return false;
    }

    private int OpenPage()
    {
        TextureId texture = _renderer.CreateTexture(new PixelSize(PageSize, PageSize), _format);
        var page = new AtlasPage(texture, PageSize);
        int index = _pages.IndexOf(null);
        if (index < 0)
        {
            index = _pages.Count;
            _pages.Add(page);
        }
        else
        {
            _pages[index] = page;
        }

        PageCount++;
        AddBytes((long)PageSize * PageSize * _bytesPerTexel);
        return index;
    }

    private int AllocateOwn(int width, int height, IAtlasClient client)
    {
        if (width > _renderer.MaxTextureSize || height > _renderer.MaxTextureSize)
            return -1;
        long need = (long)width * height * _bytesPerTexel;
        if (Bytes + need > BudgetBytes && !EvictOwnUntil(BudgetBytes - need))
        {
            EvictAged();
            DestroyEmptyPages();
        }

        TextureId texture = _renderer.CreateTexture(new PixelSize(width, height), _format);
        OwnTextureCount++;
        AddBytes(need);
        return NewSlot(-1, 0, 0, 0, width, height, client, texture);
    }

    private int NewSlot(int page, int x, int y, int shelf, int width, int height, IAtlasClient client, TextureId own = default)
    {
        int index;
        if (_freeSlot >= 0)
        {
            index = _freeSlot;
            _freeSlot = _slots[index].NextFree;
        }
        else
        {
            if (_slotCount == _slots.Length)
                Array.Resize(ref _slots, _slots.Length * 2);
            index = _slotCount++;
        }

        _slots[index] = new Slot
        {
            Texture = page >= 0 ? _pages[page]!.Texture : own,
            X = x,
            Y = y,
            Width = width,
            Height = height,
            Page = page,
            Shelf = shelf,
            LastUsed = _frame,
            Client = client,
            NextFree = -1,
        };
        _liveSlots++;
        return index;
    }

    private void Release(int index, bool notify)
    {
        ref Slot s = ref _slots[index];
        if (s.Page == -2)
            return;
        IAtlasClient? client = s.Client;
        if (s.Page == -1)
        {
            _renderer.DestroyTexture(s.Texture);
            OwnTextureCount--;
            Bytes -= (long)s.Width * s.Height * _bytesPerTexel;
        }
        else
        {
            _pages[s.Page]!.Free(s.Shelf, s.X, s.Width + Spacing);
        }

        s = new Slot { Page = -2, NextFree = _freeSlot };
        _freeSlot = index;
        _liveSlots--;
        if (notify)
        {
            EvictedCount++;
            client!.Evicted(index);
        }
    }

    /// <summary>Whether a slot may be evicted now: not used this frame and not drawn by the previous scene.</summary>
    private bool Evictable(ref Slot s)
    {
        if (s.Page == -2 || s.LastUsed == _frame)
            return false;
        PrepareProtection();
        if (_exactSources)
            return !_protected.Contains(TexelKey(s.Texture, s.X, s.Y));

        // A colour sprite may sample part of a slot: any overlap with its source protects the slot.
        var rect = new Rect(s.X, s.Y, s.Width, s.Height);
        for (int i = 0; i < _protectedRects.Count; i++)
        {
            if (_protectedTextures[i] == s.Texture && _protectedRects[i].Intersects(rect))
                return false;
        }

        return true;
    }

    private void PrepareProtection()
    {
        if (_protectedFrame == _frame)
            return;
        _protectedFrame = _frame;
        _protected.Clear();
        _protectedRects.Clear();
        _protectedTextures.Clear();
        if (_previous is { } previous)
            Protect(previous);
        if (Pins is { } pins)
        {
            for (int i = 0; i < pins.Count; i++)
            {
                if (pins.TryGet(i, out Scene? pinned))
                    Protect(pinned);
            }
        }
    }

    /// <summary>The scenes kept for drawing again (<see cref="PaintRecording"/>s), whose sprites' slots are not evicted.</summary>
    internal ScenePins? Pins { get; set; }

    private void Protect(Scene scene)
    {
        if (_format == TextureFormat.Alpha8)
        {
            foreach (MonoSprite sprite in scene.RecordedMonoSprites)
                _protected.Add(TexelKey(sprite.Texture, (int)sprite.Source.X, (int)sprite.Source.Y));
            foreach (MonoSprite sprite in scene.CulledMonoSprites)
                _protected.Add(TexelKey(sprite.Texture, (int)sprite.Source.X, (int)sprite.Source.Y));
        }
        else if (Fuju.Typography.ColorGlyphSupport.IsSupported && _exactSources)
        {
            // Only the colour glyph atlas has exact colour sources; trimmed without colour glyphs.
            foreach (PolySprite sprite in scene.RecordedPolySprites)
                _protected.Add(TexelKey(sprite.Texture, (int)sprite.Source.X, (int)sprite.Source.Y));
            foreach (PolySprite sprite in scene.CulledPolySprites)
                _protected.Add(TexelKey(sprite.Texture, (int)sprite.Source.X, (int)sprite.Source.Y));
        }
        else
        {
            foreach (PolySprite sprite in scene.RecordedPolySprites)
            {
                _protectedRects.Add(sprite.Source);
                _protectedTextures.Add(sprite.Texture);
            }

            foreach (PolySprite sprite in scene.CulledPolySprites)
            {
                _protectedRects.Add(sprite.Source);
                _protectedTextures.Add(sprite.Texture);
            }

            // A picture brush of a path (a pattern of a bitmap) reads a slot as a sprite does.
            foreach (PathPaint paint in scene.PathPaints)
            {
                if (paint.Kind != PathPaintKind.Image)
                    continue;
                _protectedRects.Add(paint.Source);
                _protectedTextures.Add(paint.Texture);
            }
        }
    }

    /// <summary>Evicts every evictable slot unused for <see cref="EvictionAge"/> frames.</summary>
    private int EvictAged()
    {
        int evicted = 0;
        for (int i = 0; i < _slotCount; i++)
        {
            ref Slot s = ref _slots[i];
            if (s.Page != -2 && _frame - s.LastUsed >= EvictionAge && Evictable(ref s))
            {
                Release(i, notify: true);
                evicted++;
            }
        }

        return evicted;
    }

    /// <summary>Empties the least recently used page all of whose slots may be evicted. Returns it, or -1.</summary>
    private int RecycleLeastRecentPage()
    {
        int pages = _pages.Count;
        Span<uint> newest = pages <= 64 ? stackalloc uint[pages] : new uint[pages];
        Span<bool> pinned = pages <= 64 ? stackalloc bool[pages] : new bool[pages];
        newest.Clear();
        pinned.Clear();
        for (int i = 0; i < _slotCount; i++)
        {
            ref Slot s = ref _slots[i];
            if (s.Page < 0 || pinned[s.Page])
                continue;
            if (!Evictable(ref s))
                pinned[s.Page] = true;
            else
                newest[s.Page] = Math.Max(newest[s.Page], s.LastUsed);
        }

        int best = -1;
        for (int p = 0; p < pages; p++)
        {
            if (_pages[p] is not null && !pinned[p] && (best < 0 || newest[p] < newest[best]))
                best = p;
        }

        if (best < 0)
            return -1;
        for (int i = 0; i < _slotCount; i++)
        {
            if (_slots[i].Page == best)
                Release(i, notify: true);
        }

        PagesRecycled++;
        return best;
    }

    /// <summary>Evicts textures of their own, least recently used first, until the bytes are at most <paramref name="target"/>. Returns whether they are.</summary>
    private bool EvictOwnUntil(long target)
    {
        while (Bytes > target)
        {
            int oldest = -1;
            for (int i = 0; i < _slotCount; i++)
            {
                ref Slot s = ref _slots[i];
                if (s.Page == -1 && Evictable(ref s) && (oldest < 0 || s.LastUsed < _slots[oldest].LastUsed))
                    oldest = i;
            }

            if (oldest < 0)
                return false;
            Release(oldest, notify: true);
        }

        return true;
    }

    /// <summary>Destroys empty pages while the textures exceed the budget.</summary>
    private void DestroyEmptyPages()
    {
        long pageBytes = (long)PageSize * PageSize * _bytesPerTexel;
        for (int p = _pages.Count - 1; p >= 0 && Bytes > BudgetBytes; p--)
        {
            if (_pages[p] is { LiveCount: 0 } page)
            {
                _renderer.DestroyTexture(page.Texture);
                _pages[p] = null;
                PageCount--;
                Bytes -= pageBytes;
            }
        }
    }

    private void AddBytes(long bytes)
    {
        Bytes += bytes;
        PeakBytes = Math.Max(PeakBytes, Bytes);
    }

    private static ulong TexelKey(TextureId texture, int x, int y) =>
        ((ulong)texture.Value << 40) | ((ulong)(uint)x << 20) | (uint)y;
}
