namespace Fuju.Graphics;

/// <summary>
/// The textures of one window's renderer that hold the <see cref="Bitmap"/>s it draws.
/// </summary>
/// <remarks>
/// <para>
/// A bitmap no larger than <see cref="SmallLimit"/> on either side is packed into a shared
/// <see cref="TextureFormat.Rgba8Premultiplied"/> page of <see cref="PreferredPageSize"/> texels, one texel apart;
/// sprites never sample outside their source, so neighbours never bleed. A larger bitmap gets a texture
/// of its own, with mipmaps where the renderer supports them, for drawing it much smaller than its size.
/// </para>
/// <para>
/// Lifetimes are explicit. A bitmap's own texture lives until the bitmap is disposed or the window
/// closes: it is never evicted. A packed bitmap is also released then, and besides may be evicted to keep the shared
/// pages within <see cref="BudgetBytes"/>, under the policy of <see cref="AtlasAllocator"/> (as glyphs): never while
/// the frame being painted or the previous frame's scene draws it. A bitmap keeps its pixels for as long as it lives,
/// so whatever the atlas lets go of is uploaded again from them when it is next drawn, and the image cache need not be
/// told. Disposing a bitmap that either of the window's last two scenes drew (replayed and clipped-away sprites
/// included) repaints that window in full, because a texture or a page slot that is given back may be given to
/// something else, and a replayed range must never draw it; disposing one they did not draw repaints nothing.
/// </para>
/// <para>
/// <see cref="Bitmap.Update"/> changes a bitmap's pixels in place: its texture or slot is written again, and a window
/// whose last scene drew it renders again (replaying, since no node changed).
/// </para>
/// </remarks>
internal sealed class ImageAtlas : IDisposable, IAtlasClient
{
    /// <summary>The largest side of a bitmap that is packed into a shared page.</summary>
    public const int SmallLimit = 256;

    /// <summary>The side of a shared page, unless the renderer's maximum is smaller.</summary>
    public const int PreferredPageSize = 1024;

    /// <summary>The memory the shared pages may take unless set otherwise: four full pages.</summary>
    public const long DefaultBudgetBytes = 4L * 4 * PreferredPageSize * PreferredPageSize;

    private readonly IRenderer _renderer;
    private readonly Action _repaint;
    private readonly Action? _render;
    private Scene? _current;
    private Scene? _previous;
    private readonly AtlasAllocator _allocator;
    private readonly Dictionary<Bitmap, Entry> _entries = new(ReferenceEqualityComparer.Instance);
    private Bitmap?[] _bitmapOfSlot = new Bitmap?[16];

    /// <summary>Creates the atlas of one renderer.</summary>
    /// <param name="renderer">The renderer that owns the textures.</param>
    /// <param name="repaint">Asks the window to repaint everything; called when a drawn bitmap is released.</param>
    /// <param name="render">Asks the window for a frame that renders again; called when a drawn bitmap's pixels change.</param>
    public ImageAtlas(IRenderer renderer, Action repaint, Action? render = null)
    {
        _renderer = renderer;
        _repaint = repaint;
        _render = render;
        _allocator = new AtlasAllocator(renderer, TextureFormat.Rgba8Premultiplied, PreferredPageSize, DefaultBudgetBytes, ownTextures: false) { Pins = Pins };
    }

    /// <summary>The scenes (recordings) whose sprites no entry is evicted from.</summary>
    internal ScenePins Pins { get; } = new();

    /// <summary>Counts the bitmaps released: a scene recorded before may sample one that is gone, so it is stale after it.</summary>
    internal int Epoch { get; private set; }

    /// <summary>The number of bitmaps held.</summary>
    public int Count => _entries.Count;

    /// <summary>The number of shared pages.</summary>
    public int PageCount => _allocator.PageCount;

    /// <summary>The number of packed bitmaps evicted so far.</summary>
    public int EvictedCount => _allocator.EvictedCount;

    /// <summary>How many painted frames a packed bitmap must go unused before it is evicted ahead of the budget's need.</summary>
    public uint EvictionAge
    {
        get => _allocator.EvictionAge;
        set => _allocator.EvictionAge = value;
    }

    /// <summary>The memory the shared pages may take, in bytes; see <see cref="AtlasAllocator.BudgetBytes"/>.</summary>
    public long BudgetBytes
    {
        get => _allocator.BudgetBytes;
        set => _allocator.BudgetBytes = value;
    }

    /// <summary>The shared pages' allocator, for tests.</summary>
    internal AtlasAllocator Allocator => _allocator;

    /// <summary>Starts a painted frame, as <see cref="GlyphAtlas.BeginFrame"/>.</summary>
    public void BeginFrame(Scene current, Scene? previous)
    {
        _current = current;
        _previous = previous;
        _allocator.BeginFrame(previous);
    }

    /// <summary>Whether the window draws a bitmap now: it is held and a sprite of the last two scenes samples it, drawn or clipped away.</summary>
    internal bool IsDrawn(Bitmap bitmap) => _entries.TryGetValue(bitmap, out Entry entry) && Draws(_current, entry) || _entries.TryGetValue(bitmap, out entry) && Draws(_previous, entry);

    private static bool Draws(Scene? scene, in Entry entry)
    {
        if (scene is null)
            return false;
        if (Samples(scene.RecordedPolySprites, entry) || Samples(scene.CulledPolySprites, entry))
            return true;

        // A picture brush (a pattern) of a path reads it too.
        foreach (ref readonly PathPaint paint in scene.PathPaints)
        {
            if (paint.Kind == PathPaintKind.Image && paint.Texture == entry.Texture && (entry.Slot < 0 || paint.Source.Intersects(entry.Source)))
                return true;
        }

        return false;

        static bool Samples(ReadOnlySpan<PolySprite> sprites, in Entry entry)
        {
            foreach (ref readonly PolySprite sprite in sprites)
            {
                if (sprite.Texture == entry.Texture && (entry.Slot < 0 || sprite.Source.Intersects(entry.Source)))
                    return true;
            }

            return false;
        }
    }

    /// <summary>
    /// Writes a bitmap's new pixels into its texture or slot, if this atlas holds it, and asks for a frame that renders
    /// them if the last scene drew it.
    /// </summary>
    public void Update(Bitmap bitmap, bool render)
    {
        if (!_entries.TryGetValue(bitmap, out Entry entry))
            return; // Uploaded when next drawn.
        _renderer.UpdateTexture(entry.Texture, (int)entry.Source.X, (int)entry.Source.Y, bitmap.Width, bitmap.Height, bitmap.Pixels);
        if (render && Draws(_current, entry))
            _render?.Invoke();
    }

    /// <summary>The texture and source rectangle of a bitmap, uploading it on first use.</summary>
    /// <exception cref="ObjectDisposedException">The bitmap has been disposed.</exception>
    public (TextureId Texture, Rect Source) Get(Bitmap bitmap)
    {
        ObjectDisposedException.ThrowIf(bitmap.IsDisposed, bitmap);
        if (_entries.TryGetValue(bitmap, out Entry entry))
        {
            if (entry.Slot >= 0)
                _allocator.Touch(entry.Slot);
            return (entry.Texture, entry.Source);
        }

        entry = Upload(bitmap);
        _entries.Add(bitmap, entry);
        bitmap.Register(this);
        return (entry.Texture, entry.Source);
    }

    /// <summary>Gives back a disposed bitmap's texture or slot, and repaints if either of the last two scenes drew it.</summary>
    public void Release(Bitmap bitmap)
    {
        if (!_entries.Remove(bitmap, out Entry entry))
            return;
        Epoch++;
        bool drawn = Draws(_current, entry) || Draws(_previous, entry);
        Free(entry);
        if (drawn)
            _repaint();
    }

    /// <summary>
    /// The renderer lost its textures' contents: every bitmap the atlas holds is written again, from its pixels, where it
    /// was (its slot or its own texture, which kept their identifiers and sizes; mipmaps are derived again).
    /// </summary>
    public void ResetContents()
    {
        foreach (KeyValuePair<Bitmap, Entry> pair in _entries)
        {
            Bitmap bitmap = pair.Key;
            Entry entry = pair.Value;
            _renderer.UpdateTexture(entry.Texture, (int)entry.Source.X, (int)entry.Source.Y, bitmap.Width, bitmap.Height, bitmap.Pixels);
        }
    }

    public void Dispose()
    {
        foreach (KeyValuePair<Bitmap, Entry> pair in _entries)
        {
            pair.Key.Unregister(this);
            if (pair.Value.Slot < 0)
                _renderer.DestroyTexture(pair.Value.Texture);
        }

        _allocator.Dispose();
        _entries.Clear();
    }

    void IAtlasClient.Evicted(int slot)
    {
        Bitmap bitmap = _bitmapOfSlot[slot]!;
        _bitmapOfSlot[slot] = null;
        _entries.Remove(bitmap);
        bitmap.Unregister(this);
    }

    private Entry Upload(Bitmap bitmap)
    {
        int width = bitmap.Width;
        int height = bitmap.Height;
        int slot = width > SmallLimit || height > SmallLimit ? -1 : _allocator.Allocate(width, height, this);
        if (slot < 0)
        {
            if (width > _renderer.MaxTextureSize || height > _renderer.MaxTextureSize)
                throw new NotSupportedException("The bitmap is larger than the renderer's largest texture.");
            TextureId own = _renderer.CreateTexture(new PixelSize(width, height), TextureFormat.Rgba8Premultiplied, _renderer.SupportsMipmaps);
            _renderer.UpdateTexture(own, 0, 0, width, height, bitmap.Pixels);
            return new Entry(own, new Rect(0, 0, width, height), -1);
        }

        if (slot >= _bitmapOfSlot.Length)
            Array.Resize(ref _bitmapOfSlot, Math.Max(slot + 1, _bitmapOfSlot.Length * 2));
        _bitmapOfSlot[slot] = bitmap;
        TextureId texture = _allocator.TextureOf(slot);
        Rect source = _allocator.SourceOf(slot);
        _renderer.UpdateTexture(texture, (int)source.X, (int)source.Y, width, height, bitmap.Pixels);
        return new Entry(texture, source, slot);
    }

    private void Free(in Entry entry)
    {
        if (entry.Slot < 0)
        {
            _renderer.DestroyTexture(entry.Texture);
        }
        else
        {
            _bitmapOfSlot[entry.Slot] = null;
            _allocator.Free(entry.Slot);
        }
    }

    private readonly struct Entry(TextureId texture, Rect source, int slot)
    {
        public TextureId Texture { get; } = texture;

        public Rect Source { get; } = source;

        /// <summary>The slot in a shared page, or -1 for a texture of its own.</summary>
        public int Slot { get; } = slot;
    }
}
