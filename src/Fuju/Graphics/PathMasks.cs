using System.Runtime.InteropServices;
using Fuju.Typography;
using Fuju.Typography.Rasterization;

namespace Fuju.Graphics;

/// <summary>
/// Caches the coverage masks of filled and stroked paths, rasterised on the CPU by <see cref="OutlineRasterizer"/>
/// (exact area coverage), in the textures of a window's <see cref="GlyphAtlas"/>. Painted as monochrome sprites,
/// like glyphs.
/// </summary>
/// <remarks>
/// <para>
/// A mask is cached per path geometry (see <see cref="VectorPath"/>: equal geometry shares a mask), device scale, quarter
/// pixel of the origin along each axis, mirroring, and for a stroke its width, join, cap and miter limit. It is
/// created by the first <see cref="PaintContext.FillPath(VectorPath, Point, float, Color)"/> or <see cref="PaintContext.StrokePath(VectorPath, Point, float, Color, float, StrokeJoin, StrokeCap, float)"/>, so an
/// application that paints no path links none of it, and the rasteriser only through it.
/// </para>
/// <para>
/// A path whose mask would be wider or taller than <see cref="OutlineRasterizer.MaxDimension"/> device pixels, or than the
/// renderer's largest texture, is rasterised only inside a window the paint context gives (what of it can be seen, tiled
/// into slices within the limit), with its <see cref="OutlineTransform"/> shifted to the slice origin, cropped to the
/// slice's exact pixel bounds and cached with that window.
/// </para>
/// </remarks>
internal sealed class PathMasks : IAtlasClient
{
    /// <summary>The number of positions per device pixel, along each axis, a path's origin is rasterised at.</summary>
    public const int SubpixelSteps = 4;

    private readonly GlyphAtlas _atlas;
    private readonly OutlineRasterizer _rasterizer = new();
    private readonly Dictionary<Key, GlyphEntry> _entries = [];
    private Key[] _keyOfSlot = new Key[64];
    private byte[] _buffer = new byte[4096];
    private byte[] _padded = [];

    /// <summary>The largest mask buffer kept between rasterisations: 256 KB, a 512-pixel square.</summary>
    private const int MaxReusedBuffer = 512 * 512;

    public PathMasks(GlyphAtlas atlas) => _atlas = atlas;

    /// <summary>The number of cached masks, including empty ones.</summary>
    public int Count => _entries.Count;

    /// <summary>
    /// Turns strokes into outlines; set by the first <see cref="PaintContext.StrokePath(VectorPath, Point, float, Color, float, StrokeJoin, StrokeCap, float)"/>. Reached through an
    /// interface so that an application that only fills paths (icons) links no stroker.
    /// </summary>
    public IPathStroker? Stroker { get; set; }

    /// <summary>The number of rasterisations so far.</summary>
    public int RasterizeCount { get; private set; }

    /// <summary>Looks a mask up, rasterising and uploading it on first use.</summary>
    /// <param name="path">The path.</param>
    /// <param name="scale">Device pixels per path unit.</param>
    /// <param name="subX">The origin's horizontal position inside its pixel, in steps of <see cref="SubpixelSteps"/>.</param>
    /// <param name="subY">The same, vertically.</param>
    /// <param name="mirrored">Whether x is negated (the path mirrored about its x = 0) before the origin is added.</param>
    /// <param name="stroke">The stroke, or a zero width for a fill.</param>
    /// <returns>The mask, placed relative to the origin's whole pixel; zero width if it covers nothing.</returns>
    /// <param name="window">
    /// For a path too large to rasterise whole, the rectangle of device pixels (relative to the origin's whole pixel) to
    /// rasterise; empty for all of it.
    /// </param>
    public GlyphEntry Get(VectorPath path, float scale, int subX, int subY, bool mirrored, in StrokeStyle stroke, Rect window = default)
    {
        var key = new Key(path, scale, (byte)subX, (byte)subY, mirrored, stroke, window);
        ref GlyphEntry entry = ref CollectionsMarshal.GetValueRefOrNullRef(_entries, key);
        if (!System.Runtime.CompilerServices.Unsafe.IsNullRef(ref entry))
        {
            if (entry.Slot >= 0)
                _atlas.Allocator.Touch(entry.Slot);
            return entry;
        }

        // A mask that covers nothing (or is too large to rasterise) is not cached: it has no slot to evict, so an
        // animated scale would grow the cache without bound.
        GlyphEntry added = Add(key);
        if (added.Slot >= 0)
            _entries.Add(key, added);
        return added;
    }

    void IAtlasClient.Evicted(int slot) => _entries.Remove(_keyOfSlot[slot]);

    /// <summary>
    /// Rasterises the mask of a builder's geometry into a slot of the builder's own, redrawn in place, without caching
    /// it by geometry: for a shape rebuilt every frame (see <see cref="PaintContext.FillPath(PathBuilder, Point, float, Color)"/>).
    /// </summary>
    /// <remarks>
    /// A fill with an <c>extent</c> (a rectangle in the builder's coordinates) covers it whatever the shape: a shape that
    /// changes inside it keeps one mask size, slot and placement from frame to frame.
    /// </remarks>
    /// <returns>The mask, placed as <see cref="Get"/> places it; zero width if it covers nothing.</returns>
    public GlyphEntry Draw(PathBuilder builder, float scale, int subX, int subY, bool mirrored, in StrokeStyle stroke, Rect window = default, Rect extent = default)
    {
        GlyphBitmap bitmap = Rasterize(builder.Commands, builder.Coordinates, builder.FillRule, scale, subX, subY, mirrored, stroke, window, extent);
        if (bitmap.Width <= 0 || bitmap.Height <= 0)
            return new GlyphEntry(default, default, bitmap.Left, bitmap.Top, 0, 0, -1);
        BuilderMasks masks = builder.Masks ??= new BuilderMasks();
        return masks.Draw(_atlas, bitmap, ref _padded);
    }

    private GlyphBitmap Rasterize(ReadOnlySpan<byte> verbs, ReadOnlySpan<float> coordinates, FillRule fillRule, float s, int subX, int subY, bool mirrored, in StrokeStyle stroke, Rect window, Rect extent = default)
    {
        if (window.IsEmpty)
            return RasterizeCore(verbs, coordinates, fillRule, s, subX, subY, mirrored, stroke, 0, 0, extent);

        if (!TryGetCropWindow(window, out int cropX, out int cropY, out int cropW, out int cropH))
            return default;
        int shiftX = cropX - 1;
        int shiftY = cropY - 1;
        _rasterizer.SetWindow(new Rect(0, 0, cropW + 2, cropH + 2));
        GlyphBitmap bitmap;
        try
        {
            bitmap = RasterizeCore(verbs, coordinates, fillRule, s, subX, subY, mirrored, stroke, shiftX, shiftY);
        }
        finally
        {
            _rasterizer.ClearWindow();
        }

        return CropBitmap(bitmap, cropW, cropH, shiftX, shiftY);
    }

    private GlyphBitmap RasterizeCore(ReadOnlySpan<byte> verbs, ReadOnlySpan<float> coordinates, FillRule fillRule, float s, int subX, int subY, bool mirrored, in StrokeStyle stroke, int shiftX, int shiftY, Rect extent = default)
    {
        RasterizeCount++;
        var transform = new OutlineTransform(mirrored ? -s : s, 0, 0, s, subX / (float)SubpixelSteps - shiftX, subY / (float)SubpixelSteps - shiftY);
        if (stroke.Width > 0)
        {
            _rasterizer.EvenOdd = false;
            _rasterizer.Begin(new OutlineTransform(1, 0, 0, 1, 0, 0));
            Stroker!.Stroke(_rasterizer, verbs, coordinates, transform, stroke.Width * s / 2, stroke.Join, stroke.Cap, stroke.MiterLimit);
        }
        else
        {
            _rasterizer.EvenOdd = fillRule == FillRule.EvenOdd;
            _rasterizer.Begin(transform);
            _rasterizer.Append(verbs, coordinates);
            if (!extent.IsEmpty)
            {
                _rasterizer.Include(extent.X, extent.Y);
                _rasterizer.Include(extent.Right, extent.Bottom);
            }
        }

        GlyphBitmap bitmap = _rasterizer.FinishInto(_buffer);
        if (bitmap.Coverage.Length > _buffer.Length && bitmap.Coverage.Length <= MaxReusedBuffer)
            _buffer = bitmap.Coverage; // Kept for the next mask: animated paths then rasterise without allocating.
        return bitmap;
    }

    /// <summary>The fill of a path of several layers (see <c>VectorPath.FromEncoded</c>), placed as Rasterize places it.</summary>
    private GlyphBitmap RasterizeLayered(VectorPath path, float s, int subX, int subY, bool mirrored, Rect window)
    {
        if (window.IsEmpty)
        {
            RasterizeCount++;
            var transform = new OutlineTransform(mirrored ? -s : s, 0, 0, s, subX / (float)SubpixelSteps, subY / (float)SubpixelSteps);
            GlyphBitmap bitmap = RasterizeFill(_rasterizer, path, transform, _buffer);
            if (bitmap.Coverage.Length > _buffer.Length && bitmap.Coverage.Length <= MaxReusedBuffer)
                _buffer = bitmap.Coverage;
            return bitmap;
        }

        if (!TryGetCropWindow(window, out int cropX, out int cropY, out int cropW, out int cropH))
            return default;
        int shiftX = cropX - 1;
        int shiftY = cropY - 1;
        var shifted = new OutlineTransform(mirrored ? -s : s, 0, 0, s, subX / (float)SubpixelSteps - shiftX, subY / (float)SubpixelSteps - shiftY);
        _rasterizer.SetWindow(new Rect(0, 0, cropW + 2, cropH + 2));
        GlyphBitmap raw;
        try
        {
            RasterizeCount++;
            raw = RasterizeFill(_rasterizer, path, shifted, _buffer);
        }
        finally
        {
            _rasterizer.ClearWindow();
        }

        if (raw.Coverage.Length > _buffer.Length && raw.Coverage.Length <= MaxReusedBuffer)
            _buffer = raw.Coverage;
        return CropBitmap(raw, cropW, cropH, shiftX, shiftY);
    }

    private static bool TryGetCropWindow(Rect window, out int cropX, out int cropY, out int cropW, out int cropH)
    {
        float left = MathF.Floor(window.X);
        float top = MathF.Floor(window.Y);
        float right = MathF.Ceiling(window.Right);
        float bottom = MathF.Ceiling(window.Bottom);
        if (!float.IsFinite(left) || !float.IsFinite(top) || !float.IsFinite(right) || !float.IsFinite(bottom) ||
            MathF.Abs(left) > 1e7f || MathF.Abs(top) > 1e7f ||
            right - left > OutlineRasterizer.MaxDimension - 2 || bottom - top > OutlineRasterizer.MaxDimension - 2)
        {
            cropX = cropY = cropW = cropH = 0;
            return false;
        }

        cropX = (int)left;
        cropY = (int)top;
        cropW = (int)(right - left);
        cropH = (int)(bottom - top);
        return cropW > 0 && cropH > 0;
    }

    /// <summary>
    /// Crops a guard-banded mask (rasterised inside [0, cropW + 2] x [0, cropH + 2]) strictly to the requested
    /// tile [1, 1 + cropW) x [1, 1 + cropH), tight-trims empty margins and translates back by (shiftX, shiftY),
    /// so adjacent tiles partition the device pixel grid without overlap.
    /// </summary>
    private static GlyphBitmap CropBitmap(in GlyphBitmap bitmap, int cropW, int cropH, int shiftX, int shiftY)
    {
        if (bitmap.Width <= 0 || bitmap.Height <= 0)
            return new GlyphBitmap(0, 0, 0, 0, []);

        int x0 = Math.Max(1, bitmap.Left);
        int y0 = Math.Max(1, bitmap.Top);
        int x1 = Math.Min(1 + cropW, bitmap.Left + bitmap.Width);
        int y1 = Math.Min(1 + cropH, bitmap.Top + bitmap.Height);
        if (x1 <= x0 || y1 <= y0)
            return new GlyphBitmap(0, 0, 0, 0, []);

        int srcX = x0 - bitmap.Left;
        int srcY = y0 - bitmap.Top;
        int scanW = x1 - x0;
        int scanH = y1 - y0;
        int firstRow = -1, lastRow = -1, firstCol = scanW, lastCol = -1;
        ReadOnlySpan<byte> src = bitmap.Coverage;
        for (int r = 0; r < scanH; r++)
        {
            ReadOnlySpan<byte> row = src.Slice((srcY + r) * bitmap.Width + srcX, scanW);
            int first = row.IndexOfAnyExcept((byte)0);
            if (first < 0)
                continue;
            if (firstRow < 0)
                firstRow = r;
            lastRow = r;
            firstCol = Math.Min(firstCol, first);
            lastCol = Math.Max(lastCol, row.LastIndexOfAnyExcept((byte)0));
        }

        if (firstRow < 0)
            return new GlyphBitmap(0, 0, 0, 0, []);

        int w = lastCol - firstCol + 1;
        int h = lastRow - firstRow + 1;
        int rowStart = srcY + firstRow;
        int colStart = srcX + firstCol;
        if (rowStart != 0 || colStart != 0 || w != bitmap.Width)
        {
            byte[] data = bitmap.Coverage;
            for (int r = 0; r < h; r++)
                data.AsSpan((rowStart + r) * bitmap.Width + colStart, w).CopyTo(data.AsSpan(r * w, w));
        }

        return new GlyphBitmap(w, h, shiftX + x0 + firstCol, shiftY + y0 + firstRow, bitmap.Coverage);
    }

    private GlyphEntry Add(in Key key)
    {
        GlyphBitmap bitmap = key.Stroke.Width <= 0 && key.Path.HasLayers
            ? RasterizeLayered(key.Path, key.Scale, key.SubX, key.SubY, key.Mirrored, key.Window)
            : Rasterize(key.Path.Commands, key.Path.Coordinates, key.Path.FillRule, key.Scale, key.SubX, key.SubY, key.Mirrored, key.Stroke, key.Window);

        int width = bitmap.Width, height = bitmap.Height;
        AtlasAllocator allocator = _atlas.Allocator;
        int slot = width <= 0 || height <= 0 ? -1 : allocator.Allocate(width, height, this);
        if (slot < 0)
            return new GlyphEntry(default, default, bitmap.Left, bitmap.Top, 0, 0, -1);

        if (slot >= _keyOfSlot.Length)
            Array.Resize(ref _keyOfSlot, Math.Max(slot + 1, _keyOfSlot.Length * 2));
        _keyOfSlot[slot] = key;
        TextureId texture = allocator.TextureOf(slot);
        Rect source = allocator.SourceOf(slot);
        _atlas.Renderer.UpdateTexture(texture, (int)source.X, (int)source.Y, width, height, bitmap.Coverage.AsSpan(0, width * height));
        return new GlyphEntry(texture, source, bitmap.Left, bitmap.Top, width, height, slot);
    }

    /// <summary>
    /// Fills each layer of a layered path on its own (see <c>VectorPath.FromEncoded</c>) and composites them, each at its
    /// alpha, one over another (source over, as an SVG renderer paints separate paths of one colour).
    /// </summary>
    /// <summary>
    /// The coverage of a filled path: in one pass, or for a path of several layers (see <c>VectorPath.FromEncoded</c>)
    /// each layer on its own, composited. Writes into <paramref name="buffer"/> when it is large enough.
    /// </summary>
    internal static GlyphBitmap RasterizeFill(OutlineRasterizer rasterizer, VectorPath path, in OutlineTransform transform, byte[]? buffer)
    {
        rasterizer.EvenOdd = path.FillRule == FillRule.EvenOdd;
        if (!path.HasLayers)
        {
            rasterizer.Begin(transform);
            rasterizer.Append(path.Commands, path.Coordinates);
            return rasterizer.FinishInto(buffer);
        }

        return RasterizeLayers(rasterizer, path, transform, buffer);
    }

    private static GlyphBitmap RasterizeLayers(OutlineRasterizer rasterizer, VectorPath path, in OutlineTransform transform, byte[]? buffer)
    {
        int count = path.LayerCount;
        var masks = new GlyphBitmap[count];
        var alphas = new byte[count];
        int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
        for (int i = 0; i < count; i++)
        {
            path.GetLayer(i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates, out alphas[i]);
            rasterizer.Begin(transform);
            rasterizer.Append(verbs, coordinates);
            GlyphBitmap mask = rasterizer.Finish();
            masks[i] = mask;
            if (mask.Width <= 0 || mask.Height <= 0)
                continue;
            left = Math.Min(left, mask.Left);
            top = Math.Min(top, mask.Top);
            right = Math.Max(right, mask.Left + mask.Width);
            bottom = Math.Max(bottom, mask.Top + mask.Height);
        }

        if (right <= left || bottom <= top || right - left > OutlineRasterizer.MaxDimension || bottom - top > OutlineRasterizer.MaxDimension)
            return new GlyphBitmap(0, 0, 0, 0, []);
        int width = right - left, height = bottom - top;
        byte[] output = buffer is not null && buffer.Length >= width * height ? buffer : new byte[width * height];
        output.AsSpan(0, width * height).Clear();
        for (int i = 0; i < count; i++)
        {
            GlyphBitmap mask = masks[i];
            int alpha = alphas[i];
            for (int y = 0; y < mask.Height; y++)
            {
                ReadOnlySpan<byte> source = mask.Coverage.AsSpan(y * mask.Width, mask.Width);
                Span<byte> target = output.AsSpan((mask.Top - top + y) * width + mask.Left - left, mask.Width);
                for (int x = 0; x < source.Length; x++)
                {
                    int c = alpha == 255 ? source[x] : (source[x] * alpha + 127) / 255;
                    int d = target[x];
                    target[x] = (byte)(d + c - (d * c + 127) / 255);
                }
            }
        }

        return new GlyphBitmap(width, height, left, top, output);
    }

    private readonly struct Key(VectorPath path, float scale, byte subX, byte subY, bool mirrored, StrokeStyle stroke, Rect window) : IEquatable<Key>
    {
        public Rect Window { get; } = window;

        public VectorPath Path { get; } = path;

        public float Scale { get; } = scale;

        public byte SubX { get; } = subX;

        public byte SubY { get; } = subY;

        public bool Mirrored { get; } = mirrored;

        public StrokeStyle Stroke { get; } = stroke;

        public bool Equals(Key other) =>
            Scale.Equals(other.Scale) && SubX == other.SubX && SubY == other.SubY && Mirrored == other.Mirrored &&
            Stroke.Equals(other.Stroke) && Window == other.Window && Path.GeometryEquals(other.Path);

        public override bool Equals(object? obj) => obj is Key other && Equals(other);

        public override int GetHashCode() =>
            HashCode.Combine((long)Path.GeometryHash, Scale, SubX | (SubY << 8) | (Mirrored ? 1 << 16 : 0), Stroke.GetHashCode(), Window.GetHashCode());
    }
}

/// <summary>How a path is stroked: its width (zero for a fill), join, cap and miter limit.</summary>
internal readonly struct StrokeStyle(float width, StrokeJoin join, StrokeCap cap, float miterLimit) : IEquatable<StrokeStyle>
{
    public float Width { get; } = width;

    public StrokeJoin Join { get; } = join;

    public StrokeCap Cap { get; } = cap;

    public float MiterLimit { get; } = miterLimit;

    public bool Equals(StrokeStyle other) =>
        Width.Equals(other.Width) && Join == other.Join && Cap == other.Cap && MiterLimit.Equals(other.MiterLimit);

    public override bool Equals(object? obj) => obj is StrokeStyle other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Width, (int)Join | ((int)Cap << 8), MiterLimit);
}
