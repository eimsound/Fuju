using System.Runtime.InteropServices;
using Fuju.Typography.Rasterization;

namespace Fuju.Graphics;

/// <summary>
/// Caches rasterised multi-colour vector paths and packs their premultiplied RGBA pixels into
/// <see cref="TextureFormat.Rgba8Premultiplied"/> textures owned by one renderer. Created on demand when the
/// first colour path is painted, so monochrome-only applications link none of it.
/// </summary>
internal sealed class ColorPathAtlas : GlyphAtlas.IColorPathCache, IAtlasClient
{
    /// <summary>The number of positions per device pixel, along each axis, a colour path's origin is rasterised at.</summary>
    public const int SubpixelSteps = 4;

    public const int PreferredPageSize = 1024;
    public const long DefaultBudgetBytes = 2L * 4 * PreferredPageSize * PreferredPageSize;
    private const int MaxScratchFloats = 256 * 256 * 4;

    private readonly IRenderer _renderer;
    private readonly OutlineRasterizer _rasterizer = new();
    private readonly Dictionary<Key, GlyphEntry> _entries = [];
    private Key[] _keyOfSlot = new Key[64];
    private AtlasAllocator _allocator;
    private float[] _scratch = new float[64 * 64 * 4];
    private long _budgetBytes = DefaultBudgetBytes;
    private uint _evictionAge = 120;

    public ColorPathAtlas(IRenderer renderer)
    {
        _renderer = renderer;
        _allocator = new(_renderer, TextureFormat.Rgba8Premultiplied, PreferredPageSize, _budgetBytes, ownTextures: true, exactSources: true)
        {
            EvictionAge = _evictionAge,
        };
    }

    public AtlasAllocator Allocator => _allocator;
    public int Count => _entries.Count;
    public int RasterizeCount { get; private set; }

    public long BudgetBytes
    {
        get => _budgetBytes;
        set
        {
            _budgetBytes = value;
            _allocator.BudgetBytes = value;
        }
    }

    public uint EvictionAge
    {
        get => _evictionAge;
        set
        {
            _evictionAge = value;
            _allocator.EvictionAge = value;
        }
    }

    public void BeginFrame(Scene? previous) => _allocator.BeginFrame(previous);

    public GlyphEntry Get(VectorPath path, ColorPath colorPath, float scale, int subX, int subY, bool mirrored, Rect window = default)
    {
        var key = new Key(path, scale, (byte)subX, (byte)subY, mirrored, window);
        ref GlyphEntry entry = ref CollectionsMarshal.GetValueRefOrNullRef(_entries, key);
        if (!System.Runtime.CompilerServices.Unsafe.IsNullRef(ref entry))
        {
            if (entry.Slot >= 0)
                _allocator.Touch(entry.Slot);
            return entry;
        }

        GlyphEntry added = Add(key, colorPath);
        if (added.Slot >= 0)
            _entries.Add(key, added);
        return added;
    }

    public void ResetContents() => _allocator.ResetContents();

    public void Dispose()
    {
        _allocator.Dispose();
        _entries.Clear();
    }

    void IAtlasClient.Evicted(int slot) => _entries.Remove(_keyOfSlot[slot]);

    private GlyphEntry Add(in Key key, ColorPath colorPath)
    {
        RasterizeCount++;
        float s = key.Scale;
        var transform = new OutlineTransform(key.Mirrored ? -s : s, 0, 0, s,
            key.SubX / (float)ColorPathAtlas.SubpixelSteps, key.SubY / (float)ColorPathAtlas.SubpixelSteps);
        ColorPathBitmap bitmap = ColorPathRasterizer.Rasterize(_rasterizer, key.Path, colorPath, transform, key.Window, _scratch);
        int width = bitmap.Width, height = bitmap.Height;
        if (width <= 0 || height <= 0)
            return new GlyphEntry(default, default, bitmap.Left, bitmap.Top, 0, 0, -1);

        int neededFloats = width * height * 4;
        if (neededFloats > _scratch.Length && neededFloats <= MaxScratchFloats)
            _scratch = new float[neededFloats];

        int slot = _allocator.Allocate(width, height, this);
        if (slot < 0)
            return new GlyphEntry(default, default, bitmap.Left, bitmap.Top, 0, 0, -1);

        if (slot >= _keyOfSlot.Length)
            Array.Resize(ref _keyOfSlot, Math.Max(slot + 1, _keyOfSlot.Length * 2));
        _keyOfSlot[slot] = key;
        TextureId texture = _allocator.TextureOf(slot);
        Rect source = _allocator.SourceOf(slot);
        _renderer.UpdateTexture(texture, (int)source.X, (int)source.Y, width, height, bitmap.Pixels.AsSpan(0, width * height * 4));
        return new GlyphEntry(texture, source, bitmap.Left, bitmap.Top, width, height, slot);
    }

    private readonly struct Key(VectorPath path, float scale, byte subX, byte subY, bool mirrored, Rect window) : IEquatable<Key>
    {
        public VectorPath Path { get; } = path;
        public float Scale { get; } = scale;
        public byte SubX { get; } = subX;
        public byte SubY { get; } = subY;
        public bool Mirrored { get; } = mirrored;
        public Rect Window { get; } = window;

        public bool Equals(Key other) =>
            Scale.Equals(other.Scale) && SubX == other.SubX && SubY == other.SubY &&
            Mirrored == other.Mirrored && Window == other.Window && Path.GeometryEquals(other.Path);

        public override bool Equals(object? obj) => obj is Key other && Equals(other);

        public override int GetHashCode() =>
            HashCode.Combine((long)Path.GeometryHash, Scale, SubX | (SubY << 8) | (Mirrored ? 1 << 16 : 0), Window.GetHashCode());
    }
}
