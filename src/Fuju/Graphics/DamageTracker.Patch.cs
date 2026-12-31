using System.Runtime.CompilerServices;

namespace Fuju.Graphics;

/// <summary>What a patched frame changed (see ScenePaintTarget.Patch.cs): rectangles of the surface, and the sprites it wrote.</summary>
internal sealed class PatchDamage
{
    private Rect[] _rects = new Rect[16];
    private int _rectCount;
    private Sample[] _samples = new Sample[16];
    private int _sampleCount;

    /// <summary>A sprite the patch wrote: the texels it samples and where it is visible.</summary>
    internal struct Sample
    {
        public TextureId Texture;
        public Rect Source;
        public Rect Visible;
    }

    /// <summary>The visible bounds, in device pixels, of what the patch changed, before and after.</summary>
    internal ReadOnlySpan<Rect> Rects => _rects.AsSpan(0, _rectCount);

    /// <summary>The sprites the patch wrote, changed or not: texels redrawn in their slots change them.</summary>
    internal ReadOnlySpan<Sample> Samples => _samples.AsSpan(0, _sampleCount);

    internal void Clear()
    {
        _rectCount = 0;
        _sampleCount = 0;
    }

    /// <summary>Adds a rectangle that changed; nothing if it is empty.</summary>
    internal void Add(Rect visible)
    {
        if (!(visible.Width > 0 && visible.Height > 0))
            return;
        if (_rectCount == _rects.Length)
            Array.Resize(ref _rects, _rects.Length * 2);
        _rects[_rectCount++] = visible;
    }

    /// <summary>Adds a sprite the patch wrote.</summary>
    internal void AddSample(TextureId texture, Rect source, Rect visible)
    {
        if (!(visible.Width > 0 && visible.Height > 0))
            return;
        if (_sampleCount == _samples.Length)
            Array.Resize(ref _samples, _samples.Length * 2);
        _samples[_sampleCount++] = new Sample { Texture = texture, Source = source, Visible = visible };
    }
}

/// <summary>Damage of patched frames.</summary>
/// <remarks>
/// A patched frame changes the last scene in place, a few ranges of it, and knows what it changed: the damage is the tiles
/// those primitives touch, before and after, without hashing the scene. The hashes kept for those tiles are then those of
/// what they showed before, so the next frame compared draws them again whatever its hashes say (stale tiles), as it does
/// the tiles of sprites whose texels changed.
/// </remarks>
internal sealed partial class DamageTracker
{
    private bool[] _stale = [];
    private bool _anyStale;

    /// <summary>
    /// What a patched frame changes on a surface of <paramref name="size"/> cleared to <paramref name="clear"/>:
    /// <paramref name="patch"/>, and the sprites of <paramref name="scene"/> whose texels changed.
    /// </summary>
    internal DamageKind ComputePatched(Scene scene, PixelSize size, Color clear, PatchDamage patch)
    {
        _rectCount = 0;
        if (_full || size != _size || clear != _clear || size.Width <= 0 || size.Height <= 0)
        {
            // What the surface shows next is not known from the tiles kept: all of it is drawn, now and in the next frame
            // compared, which hashes it again.
            _full = true;
            _changeCount = 0;
            DamagedPixels = (long)Math.Max(0, size.Width) * Math.Max(0, size.Height);
            return Record(DamageKind.Full);
        }

        int count = _columns * _rows;
        Span<bool> changed = _changed.AsSpan(0, count);
        changed.Clear();
        foreach (Rect rect in patch.Rects)
            MarkTiles(rect);

        if (_changeCount > 0)
        {
            bool scan = false;
            for (int i = 0; i < _changeCount; i++)
                scan |= !_changes[i].Exclusive;

            // Texels written for this frame only are sampled only by sprites it wrote; others (a bitmap updated in place, an
            // external surface's new frame) by any sprite of the scene.
            if (scan)
            {
                ScanSprites(scene.MonoSprites, scene);
                ScanSprites(scene.PolySprites, scene);
                ScanSprites(scene.PathFills, scene);
            }
            else
            {
                foreach (ref readonly PatchDamage.Sample sample in patch.Samples)
                {
                    if (Sampled(sample.Texture, sample.Source))
                        MarkTiles(sample.Visible);
                }
            }

            _changeCount = 0;
        }

        bool any = false;
        for (int i = 0; i < count; i++)
        {
            if (changed[i])
            {
                _stale[i] = true;
                any = true;
            }
        }

        _anyStale |= any;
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

    /// <summary>Damages the tiles a sprite sampling changed texels touches, for every sprite of a kind.</summary>
    private void ScanSprites<T>(ReadOnlySpan<T> items, Scene scene)
        where T : struct, IScenePrimitive
    {
        ReadOnlySpan<ClipRect> clips = scene.Clips;
        for (int i = 0; i < items.Length; i++)
        {
            ref T p = ref Unsafe.AsRef(in items[i]);
            if (!SamplesChanged(ref p, scene))
                continue;
            Rect drawn = p.DrawnBounds;
            uint clip = p.ClipIndex;
            if (clip != 0 && clip < (uint)clips.Length && clips[(int)clip].Transform is { IsIdentity: false } transform)
                drawn = transform.Map(drawn);
            MarkTiles(clip != 0 && clip < (uint)clips.Length ? drawn.Intersect(clips[(int)clip].Bounds) : drawn);
        }
    }

    /// <summary>Damages the tiles a visible rectangle touches, a pixel wider on each side, as hashing it would (<see cref="Touch"/>).</summary>
    private void MarkTiles(in Rect visible)
    {
        float left = visible.X, top = visible.Y, right = visible.X + visible.Width, bottom = visible.Y + visible.Height;
        if (!(right > left && bottom > top) || !(right + 1 > 0 && bottom + 1 > 0 && left - 1 < _size.Width && top - 1 < _size.Height))
            return;
        int x0 = left - 1 <= 0 ? 0 : (int)(left - 1) >> TileShift;
        int y0 = top - 1 <= 0 ? 0 : (int)(top - 1) >> TileShift;
        int x1 = right + 1 >= _size.Width ? _columns - 1 : (int)(right + 1) >> TileShift;
        int y1 = bottom + 1 >= _size.Height ? _rows - 1 : (int)(bottom + 1) >> TileShift;
        for (int y = y0; y <= y1; y++)
            _changed.AsSpan(y * _columns + x0, x1 - x0 + 1).Fill(true);
    }
}
