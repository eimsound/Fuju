using System.Runtime.InteropServices;
using Fuju.Typography;

namespace Fuju.Graphics;

/// <summary>
/// Caches rasterised glyphs and packs their coverage masks into <see cref="TextureFormat.Alpha8"/>
/// textures owned by one renderer.
/// </summary>
/// <remarks>
/// <para>
/// A glyph is cached per font, glyph index, font size, device scale and the step inside a device pixel, across and down,
/// that its origin falls nearest to (<see cref="StepOf"/>): text is drawn within half a step of its position, without one
/// rasterisation per position. The masks of each tone (<see cref="ITextSystem.GetGlyphTone"/>) are kept apart, under the same
/// keys: a colour adds masks only when it is the first of its tone, and a text system without tones has one set.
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

    /// <summary>The number of positions inside a device pixel a glyph is rasterised at, on either axis: 1 &lt;&lt; <see cref="SubpixelBits"/>.</summary>
    public const int SubpixelSteps = 1 << SubpixelBits;

    /// <summary>
    /// How many low bits of a position in steps are the step inside the pixel; those above are the whole pixel.
    /// </summary>
    public const int SubpixelBits = 2;

    private readonly ITextSystem _textSystem;
    private readonly Dictionary<GlyphKey, GlyphEntry> _entries = [];
    private Dictionary<GlyphKey, GlyphEntry>?[] _tonedEntries = []; // Those of the tones above 0, from tone 1.
    private GlyphKey[] _keyOfSlot = new GlyphKey[64];
    private byte[] _toneOfSlot = new byte[64];
    private Dictionary<GlyphKey, GlyphEntry>? _colorGlyphs;

    public GlyphAtlas(IRenderer renderer, ITextSystem textSystem)
    {
        Renderer = renderer;
        _textSystem = textSystem;
        Allocator = new AtlasAllocator(renderer, TextureFormat.Alpha8, PreferredPageSize, DefaultBudgetBytes, ownTextures: true) { Pins = Pins };
    }

    /// <summary>The renderer that owns the textures.</summary>
    public IRenderer Renderer { get; }

    /// <summary>The scenes (recordings) whose sprites no entry is evicted from, for this atlas and its colour atlas.</summary>
    internal ScenePins Pins { get; } = new();

    /// <summary>Counts the times the textures' contents were lost: a scene recorded before is stale after it (<see cref="ResetContents"/>).</summary>
    internal int Epoch { get; private set; }

    /// <summary>The text system the glyphs are rasterised by, which also gives their outlines.</summary>
    internal ITextSystem TextSystem => _textSystem;

    /// <summary>The textures and their eviction policy.</summary>
    public AtlasAllocator Allocator { get; }

    /// <summary>The cache of colour glyphs, created when the first colour glyph is painted.</summary>
    public ColorGlyphAtlas? Colors { get; private set; }

    /// <summary>The cache of colour glyphs, created on first use.</summary>
    public ColorGlyphAtlas GetColors() => Colors ??= new ColorGlyphAtlas(Renderer, _textSystem, Pins) { Arrived = ColorGlyphArrived };

    /// <summary>Called on any thread when a colour glyph left out of a frame has been rasterised; see <see cref="ColorGlyphAtlas.Arrived"/>.</summary>
    internal Action? ColorGlyphArrived { get; init; }

    /// <summary>The side of every page, in texels.</summary>
    public int PageSize => Allocator.PageSize;

    /// <summary>The number of pages.</summary>
    public int PageCount => Allocator.PageCount;

    /// <summary>The number of cached glyphs, including those without ink and colour glyphs.</summary>
    public int Count
    {
        get
        {
            int count = _entries.Count + (_colorGlyphs?.Count ?? 0);
            foreach (Dictionary<GlyphKey, GlyphEntry>? toned in _tonedEntries)
                count += toned?.Count ?? 0;
            return count;
        }
    }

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
        current.GlyphCorrection = _textSystem.GlyphCorrection;
        Allocator.BeginFrame(previous);
        if (ColorGlyphSupport.IsSupported)
            Colors?.BeginFrame(previous);
    }

    /// <summary>
    /// The position a glyph is drawn at for an exact one, in steps: the nearest, at most half a step away. Its whole pixel is
    /// this over <see cref="SubpixelSteps"/>, rounded down (<c>&gt;&gt; SubpixelBits</c>).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public static int StepOf(float position) => (int)MathF.Floor(position * SubpixelSteps + 0.5f);

    /// <summary>The steps inside the pixel of a position in steps on both axes, as <see cref="Get"/> takes them.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public static byte SubpixelOf(int stepX, int stepY) => (byte)((stepX & (SubpixelSteps - 1)) | ((stepY & (SubpixelSteps - 1)) << SubpixelBits));

    /// <summary>Looks a glyph up, rasterising and uploading it on first use.</summary>
    /// <param name="font">The font the glyph comes from.</param>
    /// <param name="glyph">The glyph index.</param>
    /// <param name="size">The font size, in logical pixels.</param>
    /// <param name="scale">Device pixels per logical pixel.</param>
    /// <param name="subpixel">The steps inside the pixel, across and down, that its origin is at (<see cref="SubpixelOf"/>).</param>
    /// <param name="tone">The tone of the colour the glyph is drawn in (<see cref="ITextSystem.GetGlyphTone"/>).</param>
    /// <returns>The entry; one with zero width for glyphs without ink or too large for any texture.</returns>
    public GlyphEntry Get(FontId font, ushort glyph, float size, float scale, byte subpixel, int tone)
    {
        Dictionary<GlyphKey, GlyphEntry> entries = tone == 0 ? _entries : EntriesOf(tone);
        var key = new GlyphKey(font, glyph, size, scale, subpixel);
        ref GlyphEntry entry = ref CollectionsMarshal.GetValueRefOrNullRef(entries, key);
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

        GlyphEntry added = Add(key, tone);
        if (ColorGlyphSupport.IsSupported && added.IsColor)
            (_colorGlyphs ??= []).Add(colorKey, added);
        else
            entries.Add(key, added);
        return added;
    }

    /// <summary>
    /// The renderer lost its textures' contents: every glyph and colour glyph is forgotten, and rasterised
    /// again when next drawn.
    /// </summary>
    public void ResetContents()
    {
        Epoch++;
        Allocator.ResetContents();
        if (ColorGlyphSupport.IsSupported)
            Colors?.ResetContents();
    }

    /// <summary>Whether a cached entry occupies exactly this rectangle of this texture.</summary>
    public bool Holds(TextureId texture, Rect source) => Allocator.Holds(texture, source);

    public void Dispose()
    {
        Allocator.Dispose();
        if (ColorGlyphSupport.IsSupported)
            Colors?.Dispose();
        _entries.Clear();
        _tonedEntries = [];
    }

    void IAtlasClient.Evicted(int slot) => EntriesOf(_toneOfSlot[slot]).Remove(_keyOfSlot[slot]);

    private Dictionary<GlyphKey, GlyphEntry> EntriesOf(int tone)
    {
        if (tone == 0)
            return _entries;
        if (tone > _tonedEntries.Length)
            Array.Resize(ref _tonedEntries, tone);
        return _tonedEntries[tone - 1] ??= [];
    }

    private GlyphEntry Add(in GlyphKey key, int tone)
    {
        GlyphBitmap bitmap = _textSystem.RasterizeGlyph(
            key.Font, key.Glyph, key.Size, key.Scale,
            (key.Subpixel & (SubpixelSteps - 1)) / (float)SubpixelSteps, (key.Subpixel >> SubpixelBits) / (float)SubpixelSteps, tone);

        if (ColorGlyphSupport.IsSupported && bitmap.IsColor)
            return GlyphEntry.Color; // without colour glyphs, a blank entry (the bitmap has no mask)
        int width = bitmap.Width;
        int height = bitmap.Height;
        int slot = width <= 0 || height <= 0 ? -1 : Allocator.Allocate(width, height, this);
        if (slot < 0)
            return new GlyphEntry(default, default, bitmap.Left, bitmap.Top, 0, 0, -1);

        if (slot >= _keyOfSlot.Length)
        {
            Array.Resize(ref _keyOfSlot, Math.Max(slot + 1, _keyOfSlot.Length * 2));
            Array.Resize(ref _toneOfSlot, _keyOfSlot.Length);
        }

        _keyOfSlot[slot] = key;
        _toneOfSlot[slot] = (byte)tone;
        TextureId texture = Allocator.TextureOf(slot);
        Rect source = Allocator.SourceOf(slot);
        Renderer.UpdateTexture(texture, (int)source.X, (int)source.Y, width, height, bitmap.Coverage.AsSpan(0, width * height));
        return new GlyphEntry(texture, source, bitmap.Left, bitmap.Top, width, height, slot);
    }
}

/// <summary>
/// The key of a cached glyph: face, glyph index, font size, scale, step inside the pixel and, for a colour glyph that uses the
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

/// <summary>Where a cached mask or picture is and how it sits relative to its origin, in device pixels: a mask at whole ones, a picture at fractions where <see cref="ColorGlyphBitmap"/> says so.</summary>
internal readonly struct GlyphEntry(TextureId texture, Rect source, float left, float top, int width, int height, int slot)
{
    /// <summary>The entry of a colour glyph: no mask; it is drawn from <see cref="ColorGlyphAtlas"/>.</summary>
    public static GlyphEntry Color => new(default, default, 0, 0, 0, 0, -2);

    public TextureId Texture { get; } = texture;

    public Rect Source { get; } = source;

    public float Left { get; } = left;

    public float Top { get; } = top;

    public int Width { get; } = width;

    public int Height { get; } = height;

    /// <summary>The allocator's slot, -1 for an entry without a mask, or -2 for a colour glyph.</summary>
    public int Slot { get; } = slot;

    /// <summary>Whether the glyph is a colour glyph, drawn from <see cref="ColorGlyphAtlas"/>.</summary>
    public bool IsColor => Slot == -2;
}
