using System.Runtime.InteropServices;
using Fuju.Typography;

namespace Fuju.Graphics;

/// <summary>
/// Caches rasterised colour glyphs (emoji) and packs their premultiplied pixels into
/// <see cref="TextureFormat.Rgba8Premultiplied"/> textures owned by one renderer. Created by <see cref="GlyphAtlas"/>
/// when it first meets a colour glyph.
/// </summary>
/// <remarks>
/// <para>
/// <b>Keys.</b> A colour glyph is cached per face, glyph index, font size and rasterisation scale, and, only for a glyph
/// whose pixels use the text colour (<see cref="ColorGlyphBitmap.UsesForeground"/>), per colour. It has no subpixel
/// variants: colour glyphs are placed on the nearest whole device pixel, as GPUI does, which costs a quarter of the
/// memory and rasterisations of four positions and moves a picture by at most half a pixel, where a mask's stems would show it.
/// </para>
/// <para>
/// <b>Scale.</b> At the window's own scale (no paint-time scale, see <see cref="RasterScale"/>) a glyph is rasterised at
/// exactly the size it is drawn, so it matches the platform's own rendering pixel for pixel and is copied, not
/// filtered. Under a paint-time scale it is rasterised at the next step of a ladder of quarter octaves and drawn
/// filtered at up to 16 % below that size, so that a scale animation rasterises each emoji a few times rather than once
/// per frame; within that range bilinear filtering needs no mipmaps.
/// </para>
/// <para>
/// <b>Eviction</b> is <see cref="GlyphAtlas"/>'s: <see cref="AtlasAllocator"/> keeps the textures within
/// <see cref="BudgetBytes"/>, and never evicts an entry the frame being painted drew or the previous frame's scene
/// samples. Every sprite drawn from this cache samples exactly one whole slot, so the previous scene's colour sprites
/// protect their slots by texel origin, as glyph masks do, and a replayed sprite never samples an evicted entry.
/// </para>
/// <para>
/// <b>Renderer reset.</b> The cache keeps no pixels: everything evicted or lost is rasterised again from the text system
/// when next drawn. After the renderer loses its textures' contents, <see cref="ResetContents"/> (called through
/// <see cref="GlyphAtlas.ResetContents"/>) evicts every entry, and the window paints the next frame in full, since
/// recorded sprites name slots that are empty.
/// </para>
/// </remarks>
internal sealed class ColorGlyphAtlas : IDisposable, IAtlasClient
{
    /// <summary>The side of a page, unless the renderer's maximum texture size is smaller.</summary>
    public const int PreferredPageSize = 1024;

    /// <summary>The memory the pixels may take unless set otherwise: two full pages (8 MiB).</summary>
    public const long DefaultBudgetBytes = 2L * 4 * PreferredPageSize * PreferredPageSize;

    /// <summary>Steps of the rasterisation scale under a paint-time scale, per octave.</summary>
    public const int LadderStepsPerOctave = 4;

    private readonly IRenderer _renderer;
    private readonly ITextSystem _textSystem;
    private readonly Dictionary<GlyphKey, GlyphEntry> _entries = [];
    private GlyphKey[] _keyOfSlot = new GlyphKey[64];
    private readonly ScenePins? _pins;
    private AtlasAllocator _allocator;
    private long _budgetBytes = DefaultBudgetBytes;
    private uint _evictionAge = 120;

    public ColorGlyphAtlas(IRenderer renderer, ITextSystem textSystem, ScenePins? pins = null)
    {
        _pins = pins;
        _renderer = renderer;
        _textSystem = textSystem;
        _allocator = CreateAllocator();
    }

    /// <summary>The textures and their eviction policy.</summary>
    public AtlasAllocator Allocator => _allocator;

    /// <summary>The number of cached entries, including those with nothing to draw.</summary>
    public int Count => _entries.Count;

    /// <summary>The number of colour glyphs rasterised so far.</summary>
    public int RasterizeCount { get; private set; }

    /// <summary>The memory the pixels may take, in bytes; see <see cref="AtlasAllocator.BudgetBytes"/>.</summary>
    public long BudgetBytes
    {
        get => _budgetBytes;
        set
        {
            _budgetBytes = value;
            _allocator.BudgetBytes = value;
        }
    }

    /// <summary>How many painted frames an entry must go unused before it is evicted ahead of the budget's need.</summary>
    public uint EvictionAge
    {
        get => _evictionAge;
        set
        {
            _evictionAge = value;
            _allocator.EvictionAge = value;
        }
    }

    /// <summary>Starts a painted frame; see <see cref="GlyphAtlas.BeginFrame"/>.</summary>
    public void BeginFrame(Scene? previous) => _allocator.BeginFrame(previous);

    /// <summary>
    /// The scale a colour glyph drawn at device scale <paramref name="scale"/> is rasterised at: the scale itself without
    /// a paint-time scale, otherwise the next step of the ladder at or above it.
    /// </summary>
    /// <param name="scale">Device pixels per logical pixel, paint-time scale included.</param>
    /// <param name="paintScaled">Whether a paint-time scale applies.</param>
    public static float RasterScale(float scale, bool paintScaled)
    {
        if (!paintScaled)
            return scale;
        float steps = MathF.Ceiling(MathF.Log2(scale) * LadderStepsPerOctave - 1e-4f);
        return MathF.Pow(2, steps / LadderStepsPerOctave);
    }

    /// <summary>Looks a colour glyph up, rasterising and uploading it on first use.</summary>
    /// <param name="font">The font the glyph comes from.</param>
    /// <param name="glyph">The glyph index.</param>
    /// <param name="size">The font size, in logical pixels.</param>
    /// <param name="scale">The rasterisation scale (<see cref="RasterScale"/>).</param>
    /// <param name="foreground">The text colour; only its colour, not its alpha, can matter.</param>
    /// <returns>The entry; one with zero width for a glyph with nothing to draw or too large for any texture.</returns>
    public GlyphEntry Get(FontId font, ushort glyph, float size, float scale, Color foreground)
    {
        var key = new GlyphKey(font, glyph, size, scale, 0);
        ref GlyphEntry entry = ref CollectionsMarshal.GetValueRefOrNullRef(_entries, key);
        if (System.Runtime.CompilerServices.Unsafe.IsNullRef(ref entry))
        {
            GlyphEntry added = Add(key, foreground, out bool usesForeground);
            if (!usesForeground)
            {
                _entries.Add(key, added);
                return added;
            }

            // The glyph uses the text colour: the colourless key only says so, and each colour has its own entry.
            _entries.Add(key, GlyphEntry.Color);
            var coloured = new GlyphKey(font, glyph, size, scale, 0, Pack(foreground));
            _entries.Add(coloured, added);
            if (added.Slot >= 0)
                _keyOfSlot[added.Slot] = coloured;
            return added;
        }

        if (entry.IsColor)
        {
            var coloured = new GlyphKey(font, glyph, size, scale, 0, Pack(foreground));
            entry = ref CollectionsMarshal.GetValueRefOrNullRef(_entries, coloured);
            if (System.Runtime.CompilerServices.Unsafe.IsNullRef(ref entry))
            {
                GlyphEntry added = Add(coloured, foreground, out _);
                _entries.Add(coloured, added);
                return added;
            }
        }

        if (entry.Slot >= 0)
            _allocator.Touch(entry.Slot);
        return entry;
    }

    /// <summary>
    /// The renderer lost its textures' contents (<see cref="GlyphAtlas.ResetContents"/>): every entry is evicted and
    /// rasterised again from the text system when next drawn; the pages stay, empty.
    /// </summary>
    public void ResetContents() => _allocator.ResetContents();

    public void Dispose()
    {
        _allocator.Dispose();
        _entries.Clear();
    }

    void IAtlasClient.Evicted(int slot) => _entries.Remove(_keyOfSlot[slot]);

    private AtlasAllocator CreateAllocator() =>
        new(_renderer, TextureFormat.Rgba8Premultiplied, PreferredPageSize, _budgetBytes, ownTextures: true, exactSources: true)
        {
            EvictionAge = _evictionAge,
            Pins = _pins,
        };

    private GlyphEntry Add(in GlyphKey key, Color foreground, out bool usesForeground)
    {
        RasterizeCount++;
        var opaque = new Color(foreground.R, foreground.G, foreground.B, 1);
        ColorGlyphBitmap bitmap = _textSystem.RasterizeColorGlyph(key.Font, key.Glyph, key.Size, key.Scale, 0, opaque);
        usesForeground = bitmap.UsesForeground;
        int width = bitmap.Width;
        int height = bitmap.Height;
        if (width <= 0 || height <= 0 || !HasPixels(bitmap))
            return new GlyphEntry(default, default, 0, 0, 0, 0, -1);
        int slot = _allocator.Allocate(width, height, this);
        if (slot < 0)
            return new GlyphEntry(default, default, 0, 0, 0, 0, -1);

        if (slot >= _keyOfSlot.Length)
            Array.Resize(ref _keyOfSlot, Math.Max(slot + 1, _keyOfSlot.Length * 2));
        _keyOfSlot[slot] = key;
        TextureId texture = _allocator.TextureOf(slot);
        Rect source = _allocator.SourceOf(slot);
        _renderer.UpdateTexture(texture, (int)source.X, (int)source.Y, width, height, bitmap.Pixels.AsSpan(0, width * height * 4));
        return new GlyphEntry(texture, source, bitmap.Left, bitmap.Top, width, height, slot);
    }

    private static bool HasPixels(in ColorGlyphBitmap bitmap) => bitmap.Pixels is { } pixels && pixels.Length >= bitmap.Width * bitmap.Height * 4;

    /// <summary>The colour's red, green and blue bytes, with a high byte that is never zero so that a key with a colour differs from one without.</summary>
    private static uint Pack(Color color) =>
        0xFF000000u | ((uint)Byte(color.R) << 16) | ((uint)Byte(color.G) << 8) | Byte(color.B);

    private static byte Byte(float value) => (byte)(Math.Clamp(value, 0f, 1f) * 255f + 0.5f);
}
