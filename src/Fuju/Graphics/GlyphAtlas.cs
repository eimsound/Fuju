using System.Runtime.InteropServices;
using Fuju.Typography;

namespace Fuju.Graphics;

/// <summary>
/// Caches rasterised glyphs and packs their coverage masks into <see cref="TextureFormat.Alpha8"/>
/// textures owned by one renderer. Rasterised paths share the same textures (see <see cref="PathMasks"/>).
/// </summary>
/// <remarks>
/// <para>
/// A glyph is cached per font, glyph index, font size, device scale and horizontal subpixel bucket.
/// Glyph origins are placed on whole device pixels vertically and on quarter pixels horizontally, so
/// that text at fractional positions keeps its spacing without one rasterisation per position.
/// </para>
/// <para>
/// Pages are square, <see cref="PreferredPageSize"/> texels on a side or the renderer's maximum if that
/// is smaller, and packed by <see cref="AtlasPage"/>. One texel of empty space separates neighbouring
/// masks so that filtering never reads a neighbour. A mask too large for a page gets a texture of its own.
/// </para>
/// <para>
/// <b>Eviction.</b> The textures stay within <see cref="BudgetBytes"/> under the policy of <see cref="AtlasAllocator"/>:
/// entries unused for <see cref="EvictionAge"/> painted frames go first, then whole pages, least recently used
/// first; an entry drawn in the frame being painted or by the previous frame's scene is never evicted. The previous
/// scene holds every range a node can replay, so no replayed sprite ever samples an evicted entry: eviction never
/// invalidates retained paint.
/// </para>
/// <para>
/// A colour glyph (<see cref="GlyphBitmap.IsColor"/>) is cached here only as that fact, per face, glyph and font size,
/// without a mask, and drawn from <see cref="Colors"/>, a colour atlas with the same rules.
/// </para>
/// </remarks>
internal sealed class GlyphAtlas : IDisposable, IAtlasClient
{
    /// <summary>The side of a page, unless the renderer's maximum texture size is smaller.</summary>
    public const int PreferredPageSize = 1024;

    /// <summary>The memory the masks may take unless set otherwise: sixteen full pages.</summary>
    public const long DefaultBudgetBytes = 16L * PreferredPageSize * PreferredPageSize;

    /// <summary>The number of horizontal subpixel positions a glyph is rasterised at.</summary>
    public const int SubpixelSteps = 4;

    /// <summary>Contract for the lazy multi-colour path cache so monochrome-only applications link none of it.</summary>
    internal interface IColorPathCache : IDisposable
    {
        void BeginFrame(Scene? previous);
        void ResetContents();
    }

    private readonly ITextSystem _textSystem;
    private readonly Dictionary<GlyphKey, GlyphEntry> _entries = [];
    private GlyphKey[] _keyOfSlot = new GlyphKey[64];
    private Dictionary<GlyphKey, GlyphEntry>? _colorGlyphs;

    public GlyphAtlas(IRenderer renderer, ITextSystem textSystem)
    {
        Renderer = renderer;
        _textSystem = textSystem;
        Allocator = new AtlasAllocator(renderer, TextureFormat.Alpha8, PreferredPageSize, DefaultBudgetBytes, ownTextures: true);
    }

    /// <summary>The renderer that owns the textures.</summary>
    public IRenderer Renderer { get; }

    /// <summary>The textures and their eviction policy, shared with <see cref="Paths"/>.</summary>
    public AtlasAllocator Allocator { get; }

    /// <summary>The cache of rasterised paths, created when the first path is painted.</summary>
    public PathMasks? Paths { get; set; }

    /// <summary>The cache of rasterised multi-colour paths, created when the first colour path is painted.</summary>
    public IColorPathCache? ColorPaths { get; set; }

    /// <summary>The cache of colour glyphs, created when the first colour glyph is painted.</summary>
    public ColorGlyphAtlas? Colors { get; private set; }

    /// <summary>The cache of colour glyphs, created on first use.</summary>
    public ColorGlyphAtlas GetColors() => Colors ??= new ColorGlyphAtlas(Renderer, _textSystem);

    /// <summary>The side of every page, in texels.</summary>
    public int PageSize => Allocator.PageSize;

    /// <summary>The number of pages.</summary>
    public int PageCount => Allocator.PageCount;

    /// <summary>The number of cached glyphs, including those without ink and colour glyphs.</summary>
    public int Count => _entries.Count + (_colorGlyphs?.Count ?? 0);

    /// <summary>The number of entries, glyphs and paths, evicted so far.</summary>
    public int EvictedCount => Allocator.EvictedCount;

    /// <summary>How many painted frames an entry must go unused before it is evicted ahead of the budget's need.</summary>
    public uint EvictionAge
    {
        get => Allocator.EvictionAge;
        set => Allocator.EvictionAge = value;
    }

    /// <summary>The memory the masks may take, in bytes; see <see cref="AtlasAllocator.BudgetBytes"/>.</summary>
    public long BudgetBytes
    {
        get => Allocator.BudgetBytes;
        set => Allocator.BudgetBytes = value;
    }

    /// <summary>Starts a painted frame: <paramref name="current"/> is being filled, <paramref name="previous"/> was drawn last.</summary>
    public void BeginFrame(Scene current, Scene? previous)
    {
        _ = current;
        Allocator.BeginFrame(previous);
        ColorPaths?.BeginFrame(previous);
        if (ColorGlyphSupport.IsSupported)
            Colors?.BeginFrame(previous);
    }

    /// <summary>Looks a glyph up, rasterising and uploading it on first use.</summary>
    /// <param name="font">The font the glyph comes from.</param>
    /// <param name="glyph">The glyph index.</param>
    /// <param name="size">The font size, in logical pixels.</param>
    /// <param name="scale">Device pixels per logical pixel.</param>
    /// <param name="subpixel">The horizontal subpixel bucket, from 0 to <see cref="SubpixelSteps"/> - 1.</param>
    /// <returns>The entry; one with zero width for glyphs without ink or too large for any texture.</returns>
    public GlyphEntry Get(FontId font, ushort glyph, float size, float scale, int subpixel)
    {
        var key = new GlyphKey(font, glyph, size, scale, (byte)subpixel);
        ref GlyphEntry entry = ref CollectionsMarshal.GetValueRefOrNullRef(_entries, key);
        if (!System.Runtime.CompilerServices.Unsafe.IsNullRef(ref entry))
        {
            if (entry.Slot >= 0)
                Allocator.Touch(entry.Slot);
            return entry;
        }

        // A colour glyph is known as such per face, glyph and size, whatever the scale and subpixel position, so that
        // a scale animation neither asks the text system again every frame nor grows the cache.
        // Without colour glyphs (FujuColorGlyphs=false) the branches go: a colour glyph is then an entry like a blank one.
        var colorKey = new GlyphKey(font, glyph, size, 0, 0);
        if (ColorGlyphSupport.IsSupported && _colorGlyphs is { } colors && colors.ContainsKey(colorKey))
            return GlyphEntry.Color;

        GlyphEntry added = Add(key);
        if (ColorGlyphSupport.IsSupported && added.IsColor)
            (_colorGlyphs ??= []).Add(colorKey, added);
        else
            _entries.Add(key, added);
        return added;
    }

    /// <summary>
    /// The renderer lost its textures' contents: every glyph and path mask, and every colour glyph, is forgotten, and
    /// rasterised again when next drawn.
    /// </summary>
    public void ResetContents()
    {
        Allocator.ResetContents();
        ColorPaths?.ResetContents();
        if (ColorGlyphSupport.IsSupported)
            Colors?.ResetContents();
    }

    /// <summary>Whether a cached entry occupies exactly this rectangle of this texture.</summary>
    public bool Holds(TextureId texture, Rect source) => Allocator.Holds(texture, source);

    public void Dispose()
    {
        // The path cache, if any, is dropped with this atlas: its slots go with the allocator's textures.
        Allocator.Dispose();
        ColorPaths?.Dispose();
        if (ColorGlyphSupport.IsSupported)
            Colors?.Dispose();
        _entries.Clear();
    }

    void IAtlasClient.Evicted(int slot) => _entries.Remove(_keyOfSlot[slot]);

    private GlyphEntry Add(in GlyphKey key)
    {
        GlyphBitmap bitmap = _textSystem.RasterizeGlyph(
            key.Font, key.Glyph, key.Size, key.Scale, key.Subpixel / (float)SubpixelSteps);

        if (ColorGlyphSupport.IsSupported && bitmap.IsColor)
            return GlyphEntry.Color; // without colour glyphs, a blank entry (the bitmap has no mask)
        int width = bitmap.Width;
        int height = bitmap.Height;
        int slot = width <= 0 || height <= 0 ? -1 : Allocator.Allocate(width, height, this);
        if (slot < 0)
            return new GlyphEntry(default, default, bitmap.Left, bitmap.Top, 0, 0, -1);

        if (slot >= _keyOfSlot.Length)
            Array.Resize(ref _keyOfSlot, Math.Max(slot + 1, _keyOfSlot.Length * 2));
        _keyOfSlot[slot] = key;
        TextureId texture = Allocator.TextureOf(slot);
        Rect source = Allocator.SourceOf(slot);
        Renderer.UpdateTexture(texture, (int)source.X, (int)source.Y, width, height, bitmap.Coverage.AsSpan(0, width * height));
        return new GlyphEntry(texture, source, bitmap.Left, bitmap.Top, width, height, slot);
    }
}

/// <summary>
/// The key of a cached glyph: face, glyph index, font size, scale, subpixel bucket and, for a colour glyph that uses the
/// text colour, that colour. One type for masks and colour glyphs, so that both caches share one dictionary instantiation.
/// </summary>
internal readonly struct GlyphKey(FontId font, ushort glyph, float size, float scale, byte subpixel, uint color = 0) : IEquatable<GlyphKey>
{
    public FontId Font { get; } = font;

    public ushort Glyph { get; } = glyph;

    public float Size { get; } = size;

    public float Scale { get; } = scale;

    public byte Subpixel { get; } = subpixel;

    /// <summary>Zero, or the packed text colour of a colour glyph that uses it.</summary>
    public uint Color { get; } = color;

    public bool Equals(GlyphKey other) =>
        Font == other.Font && Glyph == other.Glyph && Size.Equals(other.Size) && Scale.Equals(other.Scale) && Subpixel == other.Subpixel && Color == other.Color;

    public override bool Equals(object? obj) => obj is GlyphKey other && Equals(other);

    /// <remarks>
    /// Looked up for every glyph painted, so three multiplications instead of HashCode.Combine's rounds over six values.
    /// The floats are hashed as <see cref="float.Equals(float)"/> compares them: both zeros alike, every NaN alike.
    /// </remarks>
    public override int GetHashCode()
    {
        ulong a = ((ulong)(uint)Font.Value << 32) | ((uint)Glyph << 8) | Subpixel;
        ulong b = ((ulong)Bits(Size) << 32) | Bits(Scale);
        ulong h = (a * 0x9E3779B97F4A7C15UL) ^ (b * 0xC2B2AE3D27D4EB4FUL) ^ (Color * 0x165667B19E3779F9UL);
        return (int)(h ^ (h >> 29));
    }

    private static uint Bits(float value) =>
        value == 0 ? 0 : float.IsNaN(value) ? 0x7FC0_0000u : BitConverter.SingleToUInt32Bits(value);
}

/// <summary>Where a cached mask is and how it sits relative to its origin, in device pixels.</summary>
internal readonly struct GlyphEntry(TextureId texture, Rect source, int left, int top, int width, int height, int slot)
{
    /// <summary>The entry of a colour glyph: no mask; it is drawn from <see cref="ColorGlyphAtlas"/>.</summary>
    public static GlyphEntry Color => new(default, default, 0, 0, 0, 0, -2);

    public TextureId Texture { get; } = texture;

    public Rect Source { get; } = source;

    public int Left { get; } = left;

    public int Top { get; } = top;

    public int Width { get; } = width;

    public int Height { get; } = height;

    /// <summary>The allocator's slot, -1 for an entry without a mask, or -2 for a colour glyph.</summary>
    public int Slot { get; } = slot;

    /// <summary>Whether the glyph is a colour glyph, drawn from <see cref="ColorGlyphAtlas"/>.</summary>
    public bool IsColor => Slot == -2;
}
