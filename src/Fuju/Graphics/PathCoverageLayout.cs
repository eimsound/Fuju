using System.Numerics;
using System.Runtime.InteropServices;

namespace Fuju.Graphics;

/// <summary>
/// What a renderer needs to draw a scene's paths (see <see cref="PathFill"/>) into textures of its own before the scene:
/// a rectangle of those textures for every path that can be seen, the path's triangles mapped there, and the draws that
/// fill them. Shared by every renderer, so that they all place, map and paint paths alike.
/// </summary>
/// <remarks>
/// <para>
/// A path's rectangle holds every pixel of the target the path can be drawn on: the whole pixels its bounds touch, once
/// mapped through its clip entry's transform, within the whole pixels of its clip and the surface. Rectangles are packed
/// in rows, a texel apart, into the layers of an array texture as wide as the surface (a power of two, at least 256 and
/// at most the largest size the renderer allows) and as tall as they need: a rectangle that does not fit below the last
/// row of a layer starts the next layer. A path is left out when it touches none of <c>damage</c> while the scene has no
/// layers and only the damage is drawn, or when the coverage would need more than <see cref="MaximumLayers"/> layers.
/// </para>
/// <para>
/// The offset of a path (<see cref="Offsets"/>) takes a pixel of the target to the texel of its layer
/// (<see cref="Layers"/>) that holds its coverage; it is a whole number of pixels, so a triangle's point keeps its
/// position inside its pixel. A renderer writes both into its copy of the path (<see cref="WriteOffsets"/>). A path is
/// mapped as <c>scale · (bounds + point) + offset of the transform + offset of the path</c>, in floats, which is what
/// the software renderer of <c>Fuju.Testing</c> rasterises too.
/// </para>
/// <para>
/// A renderer has three array textures of the same size: an R8 coverage texture, an R8 blur texture and an RGBA colour
/// texture, and draws three passes per layer, the first two only for layers with draws of theirs:
/// </para>
/// <list type="number">
/// <item><description>
/// <see cref="Draws"/> into the coverage texture: a path filled with one colour, or the silhouette of a piece of a colour
/// path that casts a shadow, each into its own rectangle (see <see cref="PathCoverageDraw"/>).
/// </description></item>
/// <item><description>
/// <see cref="BlurDraws"/> into the blur texture: each blurs a silhouette along its rows, reading the coverage texture.
/// </description></item>
/// <item><description>
/// <see cref="ColorDraws"/> into the colour texture, four samples per pixel with a stencil, resolved: the picture of every
/// colour path, piece by piece, paint by paint (see <see cref="PathColorDraw"/>), shadows reading the blur texture.
/// </description></item>
/// </list>
/// <para>
/// Building a layout allocates nothing once its arrays have grown.
/// </para>
/// </remarks>
public sealed class PathCoverageLayout
{
    /// <summary>The narrowest coverage texture.</summary>
    public const int MinimumWidth = 256;

    /// <summary>The most layers a coverage texture has.</summary>
    public const int MaximumLayers = 64;

    private Point[] _offsets = [];
    private int[] _layers = [];
    private Point[] _maskOffsets = [];
    private int[] _maskLayers = [];
    private Point[] _vertices = [];
    private int _vertexCount;
    private PathCoverageDraw[] _draws = [];
    private int _drawCount;
    private bool[] _colors = [];
    private PathColorDraw[] _colorDraws = [];
    private int _colorDrawCount;
    private PathBlurDraw[] _blurDraws = [];
    private int _blurDrawCount;
    private PathPaintUniforms[] _uniforms = [];
    private int _uniformCount;
    private int _x, _y, _rowHeight, _layer, _height, _width, _limit;
    private bool _used;

    /// <summary>The width the coverage texture must have: a power of two.</summary>
    public int Width { get; private set; }

    /// <summary>The height the coverage texture must have, at least: what the rectangles of its fullest layer take.</summary>
    public int Height { get; private set; }

    /// <summary>The number of layers the coverage texture must have, at least; zero when no path is drawn.</summary>
    public int LayerCount { get; private set; }

    /// <summary>The offset of each path of <see cref="Scene.PathFills"/>, in its order; zero for one left out.</summary>
    public ReadOnlySpan<Point> Offsets => _offsets.AsSpan(0, PathCount);

    /// <summary>The layer of the coverage texture each path of <see cref="Scene.PathFills"/> is in, in its order.</summary>
    public ReadOnlySpan<int> Layers => _layers.AsSpan(0, PathCount);

    /// <summary>The number of paths laid out: every path of the scene.</summary>
    public int PathCount { get; private set; }

    /// <summary>The offset of each layer mask of <see cref="Scene.LayerMasks"/>, in its order; zero for one left out.</summary>
    public ReadOnlySpan<Point> MaskOffsets => _maskOffsets.AsSpan(0, MaskCount);

    /// <summary>The layer of the coverage texture each layer mask of <see cref="Scene.LayerMasks"/> is in, in its order; <c>-1</c> for one left out.</summary>
    public ReadOnlySpan<int> MaskLayers => _maskLayers.AsSpan(0, MaskCount);

    /// <summary>The number of layer masks laid out: every mask of <see cref="Scene.LayerMasks"/>.</summary>
    public int MaskCount { get; private set; }

    /// <summary>
    /// Where the path mask of a composite with <see cref="LayerComposite.PathMaskFlag"/> lies in the coverage texture:
    /// the offset from a target pixel to its texel and the texture's layer.
    /// </summary>
    /// <returns><see langword="false"/> if the mask was left out, in which case nothing of the composite shows.</returns>
    public bool TryGetMask(Scene scene, in LayerComposite composite, out Point offset, out int layer)
    {
        ArgumentNullException.ThrowIfNull(scene);
        uint source = composite.Source;
        uint mask = source < (uint)scene.Layers.Length ? scene.Layers[(int)source].Mask : 0;
        int index = (int)mask - 1;
        if ((uint)index >= (uint)MaskCount || _maskLayers[index] < 0)
        {
            offset = default;
            layer = -1;
            return false;
        }

        offset = _maskOffsets[index];
        layer = _maskLayers[index];
        return true;
    }

    /// <summary>The points of every draw's triangles, in texels of the coverage texture.</summary>
    public ReadOnlySpan<Point> Vertices => _vertices.AsSpan(0, _vertexCount);

    /// <summary>
    /// The draws of the coverage pass, one per piece of every path filled with one colour and per silhouette of a shadow,
    /// layer by layer.
    /// </summary>
    public ReadOnlySpan<PathCoverageDraw> Draws => _draws.AsSpan(0, _drawCount);

    /// <summary>The draws of the blur pass, one per shadow, layer by layer.</summary>
    public ReadOnlySpan<PathBlurDraw> BlurDraws => _blurDraws.AsSpan(0, _blurDrawCount);

    /// <summary>The draws of the colour pass, those of each colour path in order, layer by layer.</summary>
    public ReadOnlySpan<PathColorDraw> ColorDraws => _colorDraws.AsSpan(0, _colorDrawCount);

    /// <summary>What the fragments of <see cref="BlurDraws"/> and <see cref="ColorDraws"/> read (their <c>Uniforms</c>).</summary>
    public ReadOnlySpan<PathPaintUniforms> Uniforms => _uniforms.AsSpan(0, _uniformCount);

    /// <summary>The number of layers the colour texture must have, at least; zero when no colour path is drawn.</summary>
    public int ColorLayerCount { get; private set; }

    /// <summary>The number of layers the blur texture must have, at least; zero when no shadow is drawn.</summary>
    public int BlurLayerCount { get; private set; }

    /// <summary>Whether a path of <see cref="Scene.PathFills"/> is a colour path, held by the colour texture.</summary>
    public ReadOnlySpan<bool> Colors => _colors.AsSpan(0, PathCount);

    /// <summary>Lays out the paths of a finished scene.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="surface">The size of the surface it is drawn on.</param>
    /// <param name="maxTextureSize">The largest side of a texture the renderer can create.</param>
    /// <param name="damage">The rectangles drawn when only the damage of a frame is drawn; empty when all of it is.</param>
    public void Build(Scene scene, PixelSize surface, int maxTextureSize, ReadOnlySpan<PixelRect> damage = default)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ReadOnlySpan<PathFill> paths = scene.PathFills;
        ReadOnlySpan<LayerMask> masks = scene.LayerMasks;
        ReadOnlySpan<ClipRect> clips = scene.Clips;
        PathCount = paths.Length;
        MaskCount = masks.Length;
        if (_offsets.Length < paths.Length)
        {
            _offsets = new Point[Math.Max(paths.Length, _offsets.Length * 2)];
            _layers = new int[_offsets.Length];
            _colors = new bool[_offsets.Length];
        }

        if (_maskOffsets.Length < masks.Length)
        {
            _maskOffsets = new Point[Math.Max(masks.Length, _maskOffsets.Length * 2)];
            _maskLayers = new int[_maskOffsets.Length];
        }

        _vertexCount = 0;
        _drawCount = 0;
        _colorDrawCount = 0;
        _blurDrawCount = 0;
        _uniformCount = 0;
        ColorLayerCount = 0;
        BlurLayerCount = 0;

        _limit = Math.Max(1, maxTextureSize);
        int width = MinimumWidth;
        while (width < surface.Width && width < _limit)
            width *= 2;
        _width = Math.Min(width, _limit);
        Width = _width;
        bool onlyDamage = !damage.IsEmpty && scene.Layers.Length <= 1;
        _x = _y = _rowHeight = _layer = _height = 0;
        _used = false;
        for (int i = 0; i < paths.Length; i++)
        {
            ref readonly PathFill path = ref paths[i];
            _offsets[i] = default;
            _layers[i] = 0;
            ReadOnlySpan<PathPiece> pieces = scene.PiecesOf(path);
            bool color = !pieces.IsEmpty && pieces[0].PaintCount > 0;
            _colors[i] = color;
            ref readonly ClipRect clip = ref clips[path.Clip < (uint)clips.Length ? (int)path.Clip : 0];
            if (!TryCover(clip.Transform.Map(path.Bounds), clip.Bounds, surface, out PixelRect region) ||
                (onlyDamage && !Touches(region, damage)) || !TryPlace(region.Width, region.Height, out PixelRect place, out int layer))
            {
                continue;
            }

            float dx = place.X - region.X, dy = place.Y - region.Y;
            _offsets[i] = new Point(dx, dy);
            _layers[i] = layer;
            if (color)
                AddColorPath(scene, path, pieces, clip.Transform, region, place, layer);
            else
                AddCoverageDraws(scene, path.VertexStart, path.Bounds, pieces, clip.Transform, place, layer, dx, dy);
        }

        for (int i = 0; i < masks.Length; i++)
        {
            ref readonly LayerMask mask = ref masks[i];
            _maskOffsets[i] = default;
            _maskLayers[i] = -1;
            if (!mask.IsEmitted || mask.PieceCount == 0)
                continue;
            ReadOnlySpan<PathPiece> pieces = scene.PiecesOf(mask);
            if (pieces.IsEmpty)
                continue;
            DrawTransform t = mask.Transform;
            Rect mapped = t.IsIdentity ? mask.Bounds : t.Map(mask.Bounds);
            if (!TryCover(mapped, mask.VisibleClip, surface, out PixelRect region) ||
                !TryPlace(region.Width, region.Height, out PixelRect place, out int layer))
            {
                continue;
            }

            float dx = place.X - region.X, dy = place.Y - region.Y;
            _maskOffsets[i] = new Point(dx, dy);
            _maskLayers[i] = layer;
            AddCoverageDraws(scene, mask.VertexStart, mask.Bounds, pieces, t, place, layer, dx, dy);
        }

        Height = _height;
        LayerCount = _used ? _layer + 1 : 0;
    }

    /// <summary>Places a rectangle in the next row of the current layer, or in the next layer; false when none is left.</summary>
    private bool TryPlace(int width, int height, out PixelRect place, out int layer)
    {
        place = default;
        layer = 0;
        if (width > _width || height > _limit)
            return false;
        if (_x + width > _width)
        {
            _x = 0;
            _y += _rowHeight + 1;
            _rowHeight = 0;
        }

        if (_y + height > _limit)
        {
            if (_layer + 1 == MaximumLayers)
                return false;
            _layer++;
            _x = _y = _rowHeight = 0;
        }

        place = new PixelRect(_x, _y, width, height);
        layer = _layer;
        _x += width + 1;
        _rowHeight = Math.Max(_rowHeight, height);
        _height = Math.Max(_height, _y + _rowHeight);
        _used = true;
        return true;
    }

    /// <summary>The draws of a single-colour path or layer mask: one coverage draw per piece.</summary>
    private void AddCoverageDraws(Scene scene, uint vertexStart, Rect bounds, ReadOnlySpan<PathPiece> pieces,
        DrawTransform t, PixelRect place, int layer, float dx, float dy)
    {
        ReadOnlySpan<Point> points = scene.PathVertices;
        int at = (int)vertexStart;
        foreach (PathPiece piece in pieces)
        {
            int count = Map(points, at, (int)piece.VertexCount, bounds, t, dx, dy, out int start);
            if (count > 0)
                AddDraw(new PathCoverageDraw(place, layer, start, count, (piece.Flags & PathPiece.EvenOddFlag) != 0, Math.Clamp(piece.Alpha, 0f, 1f)));
            at += (int)piece.VertexCount;
        }
    }

    /// <summary>
    /// Maps a piece's points from the scene's arrays through the clip entry's transform and then by the offset of the
    /// rectangle placed for them, into <see cref="Vertices"/>, and returns how many there are, three to a triangle.
    /// </summary>
    private int Map(ReadOnlySpan<Point> points, int at, int vertexCount, Rect bounds, DrawTransform t, float dx, float dy, out int start)
    {
        start = _vertexCount;
        int count = Math.Min(vertexCount, Math.Max(0, points.Length - at));
        count -= count % 3;
        if (count <= 0)
            return 0;
        EnsureVertices(count);
        Span<Point> mapped = _vertices.AsSpan(_vertexCount, count);
        if (t.IsScaleTranslate)
        {
            float k = t.M11;
            for (int v = 0; v < count; v++)
            {
                Point point = points[at + v];
                mapped[v] = new Point(k * (bounds.X + point.X) + t.OffsetX + dx, k * (bounds.Y + point.Y) + t.OffsetY + dy);
            }
        }
        else
        {
            for (int v = 0; v < count; v++)
            {
                Point point = points[at + v];
                float x = bounds.X + point.X, y = bounds.Y + point.Y;
                mapped[v] = new Point(t.M11 * x + t.M21 * y + t.OffsetX + dx, t.M12 * x + t.M22 * y + t.OffsetY + dy);
            }
        }

        _vertexCount += count;
        return count;
    }

    private void AddDraw(PathCoverageDraw draw)
    {
        if (_drawCount == _draws.Length)
            Array.Resize(ref _draws, Math.Max(16, _draws.Length * 2));
        _draws[_drawCount++] = draw;
    }

    private void AddColorDraw(PathColorDraw draw)
    {
        if (_colorDrawCount == _colorDraws.Length)
            Array.Resize(ref _colorDraws, Math.Max(16, _colorDraws.Length * 2));
        _colorDraws[_colorDrawCount++] = draw;
        ColorLayerCount = Math.Max(ColorLayerCount, draw.Layer + 1);
    }

    private int AddUniforms(in PathPaintUniforms uniforms)
    {
        if (_uniformCount == _uniforms.Length)
            Array.Resize(ref _uniforms, Math.Max(16, _uniforms.Length * 2));
        _uniforms[_uniformCount] = uniforms;
        return _uniformCount++;
    }

    /// <summary>
    /// The draws of a colour path: for each piece in turn, its paints in turn; the piece's triangles are filled into the
    /// stencil before its first paint that is not a shadow, and the stencil is cleared after its last.
    /// </summary>
    private void AddColorPath(Scene scene, in PathFill path, ReadOnlySpan<PathPiece> pieces, DrawTransform t, PixelRect region, PixelRect place, int layer)
    {
        ReadOnlySpan<Point> points = scene.PathVertices;
        ReadOnlySpan<PathPaint> paints = scene.PathPaints;
        ReadOnlySpan<GradientStop> stops = scene.PathStops;
        float colorDx = place.X - region.X, colorDy = place.Y - region.Y;
        // A texel q of the colour texture is the pixel q − offset of the target, the point T⁻¹(q − offset) of the path's
        // pixels, and relative to its bounds that minus their corner: the map below, from texels to the path's pixels.
        DrawTransform inverse = t.Inverse();
        var texelToPath = new DrawTransform(inverse.M11, inverse.M12, inverse.M21, inverse.M22,
            inverse.OffsetX - inverse.M11 * colorDx - inverse.M21 * colorDy - path.Bounds.X,
            inverse.OffsetY - inverse.M12 * colorDx - inverse.M22 * colorDy - path.Bounds.Y);
        int at = (int)path.VertexStart;
        int paint = (int)path.PaintStart;
        foreach (PathPiece piece in pieces)
        {
            int count = Map(points, at, (int)piece.VertexCount, path.Bounds, t, colorDx, colorDy, out int start);
            bool evenOdd = (piece.Flags & PathPiece.EvenOddFlag) != 0;
            int lastFill = -1;
            for (int p = 0; p < (int)piece.PaintCount; p++)
            {
                if (paint + p < paints.Length && paints[paint + p].Kind != PathPaintKind.Shadow)
                    lastFill = p;
            }

            bool filled = false;
            for (int p = 0; p < (int)piece.PaintCount && paint + p < paints.Length && count > 0; p++)
            {
                PathPaint pp = paints[paint + p];
                if (pp.Kind == PathPaintKind.Shadow)
                {
                    AddShadow(points, at, (int)piece.VertexCount, path.Bounds, t, region, place, layer, evenOdd, pp);
                    continue;
                }

                if (!filled)
                {
                    AddColorDraw(new PathColorDraw(PathColorDrawKind.Stencil, place, layer, start, count, evenOdd, false, -1));
                    filled = true;
                }

                AddPaint(pp, stops, texelToPath, place, layer, p == lastFill);
            }

            at += (int)piece.VertexCount;
            paint += (int)piece.PaintCount;
        }
    }

    /// <summary>The draws of a paint that is not a shadow: one, or one per run of 16 stops of a longer gradient.</summary>
    private void AddPaint(in PathPaint paint, ReadOnlySpan<GradientStop> stops, in DrawTransform m, PixelRect place, int layer, bool last)
    {
        var u = new PathPaintUniforms { Kind = (uint)paint.Kind, Color = paint.Color };
        float a = paint.A, b = paint.B, c = paint.C, d = paint.D, e = paint.E, f = paint.F;
        // m maps a texel to the path's pixels relative to its bounds: x = m11·qx + m21·qy + ox, y = m12·qx + m22·qy + oy.
        if (paint.Kind == PathPaintKind.LinearGradient)
        {
            u.Map0 = new Vector4(a * m.M11 + b * m.M12, a * m.M21 + b * m.M22, c + a * m.OffsetX + b * m.OffsetY, 0);
        }
        else if (paint.Kind == PathPaintKind.Image)
        {
            if (!(paint.Source.Width > 0 && paint.Source.Height > 0))
            {
                if (last)
                    AddColorDraw(new PathColorDraw(PathColorDrawKind.ResetStencil, place, layer, 0, 0, false, true, -1));
                return;
            }

            u.Map0 = new Vector4(a * m.M11 + c * m.M12, b * m.M11 + d * m.M12, a * m.M21 + c * m.M22, b * m.M21 + d * m.M22);
            u.Map1 = new Vector4(a * m.OffsetX + c * m.OffsetY + e, b * m.OffsetX + d * m.OffsetY + f, 0, 0);
            u.Shift = new Vector4(paint.G, paint.H, paint.I, 0);
            u.Blur = new Vector4(paint.Source.X, paint.Source.Y, paint.Source.Width, paint.Source.Height);
            AddColorDraw(new PathColorDraw(PathColorDrawKind.Paint, place, layer, 0, 0, false, last, AddUniforms(u), paint.Texture));
            return;
        }
        else if (paint.Kind is PathPaintKind.RadialGradient or PathPaintKind.FocalRadialGradient or PathPaintKind.SweepGradient)
        {
            u.Map0 = new Vector4(a * m.M11 + c * m.M12, b * m.M11 + d * m.M12, a * m.M21 + c * m.M22, b * m.M21 + d * m.M22);
            u.Map1 = new Vector4(a * m.OffsetX + c * m.OffsetY + e, b * m.OffsetX + d * m.OffsetY + f, 0, 0);
            if (paint.Kind != PathPaintKind.RadialGradient)
                u.Shift = new Vector4(paint.G, paint.H, paint.I, 0);
        }

        bool gradient = PathPaint.IsGradient(paint.Kind);
        int first = (int)paint.StopStart, n = gradient ? (int)paint.StopCount : 0;
        if (gradient && (n <= 0 || first < 0 || first + n > stops.Length))
            return;
        if (n <= PathPaintUniforms.MaximumStops)
        {
            u.SetStops(stops.Slice(first, n), float.MinValue, float.MaxValue);
            AddColorDraw(new PathColorDraw(PathColorDrawKind.Paint, place, layer, 0, 0, false, last, AddUniforms(u)));
            return;
        }

        // Runs of 16 stops that share their ends, each drawn where t falls in its run: every sample is painted by one.
        for (int run = 0; run + 1 < n; run += PathPaintUniforms.MaximumStops - 1)
        {
            int runCount = Math.Min(PathPaintUniforms.MaximumStops, n - run);
            bool final = run + runCount >= n;
            u.SetStops(stops.Slice(first + run, runCount), run == 0 ? float.MinValue : stops[first + run].Offset,
                final ? float.MaxValue : stops[first + run + runCount - 1].Offset);
            AddColorDraw(new PathColorDraw(PathColorDrawKind.Paint, place, layer, 0, 0, false, false, AddUniforms(u)));
        }

        if (last)
            AddColorDraw(new PathColorDraw(PathColorDrawKind.ResetStencil, place, layer, 0, 0, false, true, -1));
    }

    /// <summary>
    /// The draws of a shadow: the piece's silhouette into a rectangle of the coverage texture, blurred along its rows into
    /// the same rectangle of the blur texture, then along its columns into the colour path's rectangle.
    /// </summary>
    private void AddShadow(ReadOnlySpan<Point> points, int at, int vertexCount, Rect bounds, DrawTransform t,
        PixelRect region, PixelRect colorPlace, int colorLayer, bool evenOdd, in PathPaint paint)
    {
        float s = t.Scale;
        float sx = t.M11 * paint.A + t.M21 * paint.B, sy = t.M12 * paint.A + t.M22 * paint.B, sigma = paint.C * s;
        if (!(sigma > 0) || !(paint.Color.A > 0) || !float.IsFinite(sx) || !float.IsFinite(sy) || !float.IsFinite(sigma))
            return;
        int radius = Math.Min(64, (int)MathF.Ceiling(3f * sigma) + 1);
        float fx = MathF.Floor(sx), fy = MathF.Floor(sy);
        int ix = (int)fx, iy = (int)fy;

        // The silhouette's whole pixels, where it can reach the visible rectangle once moved and blurred.
        float minX = float.PositiveInfinity, minY = float.PositiveInfinity, maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
        int count = Math.Min(vertexCount, Math.Max(0, points.Length - at));
        for (int v = 0; v < count; v++)
        {
            Point point = points[at + v];
            float px = bounds.X + point.X, py = bounds.Y + point.Y;
            float x = t.M11 * px + t.M21 * py + t.OffsetX, y = t.M12 * px + t.M22 * py + t.OffsetY;
            minX = MathF.Min(minX, x);
            minY = MathF.Min(minY, y);
            maxX = MathF.Max(maxX, x);
            maxY = MathF.Max(maxY, y);
        }

        if (!(maxX >= minX && maxY >= minY))
            return;
        int left = Math.Max((int)MathF.Floor(minX), region.X - ix - radius);
        int top = Math.Max((int)MathF.Floor(minY), region.Y - iy - radius);
        int right = Math.Min((int)MathF.Ceiling(maxX), region.X + region.Width - ix + radius);
        int bottom = Math.Min((int)MathF.Ceiling(maxY), region.Y + region.Height - iy + radius);
        if (right <= left || bottom <= top)
            return;

        // Its rectangle is wider by the kernel's radius on each side, which the blur along rows fills.
        var mask = new PixelRect(left - radius, top, right - left + 2 * radius, bottom - top);
        if (!TryPlace(mask.Width, mask.Height, out PixelRect place, out int layer))
            return;
        int mapped = Map(points, at, vertexCount, bounds, t, place.X - mask.X, place.Y - mask.Y, out int start);
        if (mapped == 0)
            return;
        AddDraw(new PathCoverageDraw(place, layer, start, mapped, evenOdd, 1));

        var u = new PathPaintUniforms
        {
            Kind = PathPaintUniforms.KindBlur,
            Radius = radius,
            Layer = layer,
            RegionX = place.X,
            RegionY = place.Y,
            RegionWidth = place.Width,
            RegionHeight = place.Height,
            Blur = new Vector4(sigma, sx - fx, 0, 0),
        };
        if (_blurDrawCount == _blurDraws.Length)
            Array.Resize(ref _blurDraws, Math.Max(16, _blurDraws.Length * 2));
        _blurDraws[_blurDrawCount++] = new PathBlurDraw(place, layer, AddUniforms(u));
        BlurLayerCount = Math.Max(BlurLayerCount, layer + 1);

        // A colour texel p reads the blur texel p + shift: the target pixel p − colour offset, moved back by the whole
        // pixels of the shadow's offset, at the silhouette's offset.
        u.Kind = (uint)PathPaintKind.Shadow;
        u.Color = paint.Color;
        u.Shift = new Vector4(place.X - mask.X - (colorPlace.X - region.X) - ix, place.Y - mask.Y - (colorPlace.Y - region.Y) - iy, 0, 0);
        u.Blur = new Vector4(sigma, sy - fy, 0, 0);
        AddColorDraw(new PathColorDraw(PathColorDrawKind.Shadow, colorPlace, colorLayer, 0, 0, false, false, AddUniforms(u)));
    }

    /// <summary>
    /// Writes the layers and offsets into a renderer's copy of <see cref="Scene.PathFills"/>, as its bytes: the three last
    /// words of each path (see <see cref="PathFill"/>).
    /// </summary>
    /// <param name="paths">The copy, at least <see cref="PathCount"/> paths of 64 bytes.</param>
    public void WriteOffsets(Span<byte> paths)
    {
        Span<PathFill> copy = MemoryMarshal.Cast<byte, PathFill>(paths);
        for (int i = 0; i < PathCount && i < copy.Length; i++)
            copy[i].SetCoverage(_colors[i], _layers[i], _offsets[i]);
    }

    /// <summary>
    /// Brings a renderer's copy of <see cref="Scene.PathFills"/> up to the scene laid out, the layers and offsets written in
    /// as <see cref="WriteOffsets"/> does, and tells which paths differ from what the copy held: those to send to a buffer on
    /// the GPU that holds what the copy did.
    /// </summary>
    /// <param name="scene">The scene last given to <see cref="Build"/>.</param>
    /// <param name="paths">The copy, 64 bytes a path; made larger if it is too small.</param>
    /// <param name="isHeld">
    /// Whether the buffer holds what the copy does. A buffer made anew, after a lost device for one, does not: the copy
    /// starts over with it.
    /// </param>
    /// <returns>The paths to send.</returns>
    public SceneRanges UpdateCopy(Scene scene, ref byte[] paths, bool isHeld)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(paths);
        ReadOnlySpan<PathFill> fills = scene.PathFills;
        int bytes = MemoryMarshal.AsBytes(fills).Length;
        if (paths.Length < bytes)
            Array.Resize(ref paths, (int)BitOperations.RoundUpToPowerOf2((uint)bytes));
        if (!isHeld)
            Array.Clear(paths); // Past this scene's paths too: a later one with more is compared with them.
        Span<PathFill> copy = MemoryMarshal.Cast<byte, PathFill>(paths.AsSpan(0, bytes));
        ulong parts = 0;
        for (int i = 0; i < fills.Length; i++)
        {
            PathFill next = fills[i];
            next.SetCoverage(_colors[i], _layers[i], _offsets[i]);
            if (MemoryMarshal.AsBytes(new ReadOnlySpan<PathFill>(in next)).SequenceEqual(MemoryMarshal.AsBytes(new ReadOnlySpan<PathFill>(in copy[i]))))
                continue;
            copy[i] = next;
            parts |= SceneRanges.PartOf(i, fills.Length);
        }

        return isHeld ? new SceneRanges(fills.Length, parts) : SceneRanges.All(fills.Length);
    }

    private void EnsureVertices(int count)
    {
        if (_vertices.Length - _vertexCount < count)
            Array.Resize(ref _vertices, Math.Max(_vertexCount + count, Math.Max(256, _vertices.Length * 2)));
    }

    /// <summary>
    /// The whole pixels a path may be drawn on: those its mapped bounds touch, within the whole pixels of its clip and the
    /// surface.
    /// </summary>
    private static bool TryCover(in Rect bounds, in Rect clip, PixelSize surface, out PixelRect region)
    {
        float left = MathF.Max(MathF.Max(MathF.Floor(bounds.X), MathF.Floor(clip.X)), 0);
        float top = MathF.Max(MathF.Max(MathF.Floor(bounds.Y), MathF.Floor(clip.Y)), 0);
        float right = MathF.Min(MathF.Min(MathF.Ceiling(bounds.X + bounds.Width), MathF.Ceiling(clip.X + clip.Width)), surface.Width);
        float bottom = MathF.Min(MathF.Min(MathF.Ceiling(bounds.Y + bounds.Height), MathF.Ceiling(clip.Y + clip.Height)), surface.Height);
        if (!(right > left && bottom > top))
        {
            region = default;
            return false;
        }

        region = new PixelRect((int)left, (int)top, (int)(right - left), (int)(bottom - top));
        return true;
    }

    private static bool Touches(PixelRect region, ReadOnlySpan<PixelRect> damage)
    {
        foreach (PixelRect rect in damage)
        {
            if (!region.Intersect(rect).IsEmpty)
                return true;
        }

        return false;
    }
}

/// <summary>
/// One draw of a coverage pass (see <see cref="PathCoverageLayout"/>): a piece of a path, its triangles filled into the
/// stencil inside <see cref="Scissor"/> of layer <see cref="Layer"/> and then covered with <see cref="Alpha"/> where the
/// stencil is not zero.
/// </summary>
public readonly struct PathCoverageDraw : IEquatable<PathCoverageDraw>
{
    /// <summary>Creates a draw.</summary>
    /// <param name="scissor">The path's rectangle of the coverage texture.</param>
    /// <param name="layer">The layer of the coverage texture the rectangle is in.</param>
    /// <param name="vertexStart">The index of its first point in <see cref="PathCoverageLayout.Vertices"/>.</param>
    /// <param name="vertexCount">The number of points, three per triangle.</param>
    /// <param name="evenOdd">Whether it fills by the even-odd rule rather than the non-zero rule.</param>
    /// <param name="alpha">The coverage it writes, blended over what the pieces before it wrote.</param>
    public PathCoverageDraw(PixelRect scissor, int layer, int vertexStart, int vertexCount, bool evenOdd, float alpha)
    {
        Scissor = scissor;
        Layer = layer;
        VertexStart = vertexStart;
        VertexCount = vertexCount;
        EvenOdd = evenOdd;
        Alpha = alpha;
    }

    /// <summary>The path's rectangle of the coverage texture.</summary>
    public PixelRect Scissor { get; }

    /// <summary>The layer of the coverage texture the rectangle is in.</summary>
    public int Layer { get; }

    /// <summary>The index of its first point in <see cref="PathCoverageLayout.Vertices"/>.</summary>
    public int VertexStart { get; }

    /// <summary>The number of points, three per triangle.</summary>
    public int VertexCount { get; }

    /// <summary>Whether it fills by the even-odd rule rather than the non-zero rule.</summary>
    public bool EvenOdd { get; }

    /// <summary>The coverage it writes, blended over what the pieces before it wrote.</summary>
    public float Alpha { get; }

    /// <inheritdoc/>
    public bool Equals(PathCoverageDraw other) =>
        Scissor.Equals(other.Scissor) && Layer == other.Layer && VertexStart == other.VertexStart && VertexCount == other.VertexCount &&
        EvenOdd == other.EvenOdd && Alpha.Equals(other.Alpha);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PathCoverageDraw other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Scissor, Layer, VertexStart, VertexCount, EvenOdd, Alpha);

    /// <summary>Whether two draws are equal.</summary>
    public static bool operator ==(PathCoverageDraw left, PathCoverageDraw right) => left.Equals(right);

    /// <summary>Whether two draws differ.</summary>
    public static bool operator !=(PathCoverageDraw left, PathCoverageDraw right) => !left.Equals(right);
}

/// <summary>What a draw of the colour pass does (see <see cref="PathColorDraw"/>).</summary>
public enum PathColorDrawKind
{
    /// <summary>
    /// Fills the piece's triangles into the stencil, as a draw of the coverage pass does, writing no colour: incremented
    /// with wrap by front faces and decremented by back faces for the non-zero rule, inverted for the even-odd rule.
    /// </summary>
    Stencil,

    /// <summary>
    /// Covers the rectangle where the stencil is not zero with the fragment of its uniforms, blended (One,
    /// OneMinusSourceAlpha), and zeroes the stencil there if <see cref="PathColorDraw.ZeroStencil"/>.
    /// </summary>
    Paint,

    /// <summary>Zeroes the stencil where it is not zero, writing no colour.</summary>
    ResetStencil,

    /// <summary>Covers the rectangle with the shadow fragment of its uniforms, blended (One, OneMinusSourceAlpha), without the stencil.</summary>
    Shadow,
}

/// <summary>
/// One draw of the colour pass (see <see cref="PathCoverageLayout"/>), inside <see cref="Scissor"/> of layer
/// <see cref="Layer"/> of the colour texture.
/// </summary>
public readonly struct PathColorDraw : IEquatable<PathColorDraw>
{
    /// <summary>Creates a draw.</summary>
    /// <param name="kind">What it does.</param>
    /// <param name="scissor">The colour path's rectangle of the colour texture.</param>
    /// <param name="layer">The layer of the colour texture the rectangle is in.</param>
    /// <param name="vertexStart">For a stencil fill, the index of its first point in <see cref="PathCoverageLayout.Vertices"/>.</param>
    /// <param name="vertexCount">For a stencil fill, the number of points, three per triangle.</param>
    /// <param name="evenOdd">For a stencil fill, whether it fills by the even-odd rule rather than the non-zero rule.</param>
    /// <param name="zeroStencil">For a paint, whether it zeroes the stencil where it draws.</param>
    /// <param name="uniforms">For a paint or a shadow, the index of what its fragment reads in <see cref="PathCoverageLayout.Uniforms"/>; otherwise -1.</param>
    /// <param name="texture">For a paint of <see cref="PathPaintKind.Image"/>, the texture it reads; otherwise none.</param>
    public PathColorDraw(PathColorDrawKind kind, PixelRect scissor, int layer, int vertexStart, int vertexCount, bool evenOdd, bool zeroStencil, int uniforms,
        TextureId texture = default)
    {
        Kind = kind;
        Scissor = scissor;
        Layer = layer;
        VertexStart = vertexStart;
        VertexCount = vertexCount;
        EvenOdd = evenOdd;
        ZeroStencil = zeroStencil;
        Uniforms = uniforms;
        Texture = texture;
    }

    /// <summary>What it does.</summary>
    public PathColorDrawKind Kind { get; }

    /// <summary>The colour path's rectangle of the colour texture.</summary>
    public PixelRect Scissor { get; }

    /// <summary>The layer of the colour texture the rectangle is in.</summary>
    public int Layer { get; }

    /// <summary>For a stencil fill, the index of its first point in <see cref="PathCoverageLayout.Vertices"/>.</summary>
    public int VertexStart { get; }

    /// <summary>For a stencil fill, the number of points, three per triangle.</summary>
    public int VertexCount { get; }

    /// <summary>For a stencil fill, whether it fills by the even-odd rule rather than the non-zero rule.</summary>
    public bool EvenOdd { get; }

    /// <summary>For a paint, whether it zeroes the stencil where it draws; for a reset, true.</summary>
    public bool ZeroStencil { get; }

    /// <summary>For a paint or a shadow, the index of what its fragment reads in <see cref="PathCoverageLayout.Uniforms"/>; otherwise -1.</summary>
    public int Uniforms { get; }

    /// <summary>
    /// For a paint of <see cref="PathPaintKind.Image"/>, the texture its fragment reads (not part of the uniforms, which
    /// stay the same size); none for every other draw. A renderer that does not know the texture binds a transparent one.
    /// </summary>
    public TextureId Texture { get; }

    /// <inheritdoc/>
    public bool Equals(PathColorDraw other) =>
        Kind == other.Kind && Scissor.Equals(other.Scissor) && Layer == other.Layer && VertexStart == other.VertexStart &&
        VertexCount == other.VertexCount && EvenOdd == other.EvenOdd && ZeroStencil == other.ZeroStencil && Uniforms == other.Uniforms && Texture == other.Texture;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PathColorDraw other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Kind, Scissor, Layer, VertexStart, VertexCount, EvenOdd, ZeroStencil, HashCode.Combine(Uniforms, Texture));

    /// <summary>Whether two draws are equal.</summary>
    public static bool operator ==(PathColorDraw left, PathColorDraw right) => left.Equals(right);

    /// <summary>Whether two draws differ.</summary>
    public static bool operator !=(PathColorDraw left, PathColorDraw right) => !left.Equals(right);
}

/// <summary>
/// One draw of the blur pass (see <see cref="PathCoverageLayout"/>): covers <see cref="Scissor"/> of layer
/// <see cref="Layer"/> of the blur texture, single-sampled and unblended, with the blur fragment of its uniforms.
/// </summary>
public readonly struct PathBlurDraw : IEquatable<PathBlurDraw>
{
    /// <summary>Creates a draw.</summary>
    /// <param name="scissor">The silhouette's rectangle.</param>
    /// <param name="layer">The layer the rectangle is in, of the blur texture and of the coverage texture it reads.</param>
    /// <param name="uniforms">The index of what its fragment reads in <see cref="PathCoverageLayout.Uniforms"/>.</param>
    public PathBlurDraw(PixelRect scissor, int layer, int uniforms)
    {
        Scissor = scissor;
        Layer = layer;
        Uniforms = uniforms;
    }

    /// <summary>The silhouette's rectangle.</summary>
    public PixelRect Scissor { get; }

    /// <summary>The layer the rectangle is in, of the blur texture and of the coverage texture it reads.</summary>
    public int Layer { get; }

    /// <summary>The index of what its fragment reads in <see cref="PathCoverageLayout.Uniforms"/>.</summary>
    public int Uniforms { get; }

    /// <inheritdoc/>
    public bool Equals(PathBlurDraw other) => Scissor.Equals(other.Scissor) && Layer == other.Layer && Uniforms == other.Uniforms;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PathBlurDraw other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Scissor, Layer, Uniforms);

    /// <summary>Whether two draws are equal.</summary>
    public static bool operator ==(PathBlurDraw left, PathBlurDraw right) => left.Equals(right);

    /// <summary>Whether two draws differ.</summary>
    public static bool operator !=(PathBlurDraw left, PathBlurDraw right) => !left.Equals(right);
}

/// <summary>
/// What a fragment of the blur and colour passes reads (see <see cref="PathCoverageLayout"/>), laid out for a uniform
/// buffer: <c>PathPaintUniforms</c> in the shaders. 432 bytes.
/// </summary>
/// <remarks>
/// <para>
/// By <see cref="Kind"/>, at the centre <c>p</c> of a texel of the target, in texels:
/// </para>
/// <list type="bullet">
/// <item><description>
/// <see cref="PathPaintKind.Solid"/>: <see cref="Color"/>, premultiplied.
/// </description></item>
/// <item><description>
/// <see cref="PathPaintKind.LinearGradient"/>: <c>t = Map0.x · p.x + Map0.y · p.y + Map0.z</c>;
/// <see cref="PathPaintKind.RadialGradient"/>: <c>t = |g|</c> with <c>g = (Map0.x · p.x + Map0.z · p.y + Map1.x, Map0.y · p.x + Map0.w · p.y + Map1.y)</c>;
/// <see cref="PathPaintKind.FocalRadialGradient"/>: <c>g</c> as above, the focal circle's centre <c>(Shift.x, Shift.y)</c> and
/// radius <c>Shift.z</c>, and <c>t</c> as <see cref="PathPaintKind.FocalRadialGradient"/> describes (nothing is drawn where there
/// is none);
/// <see cref="PathPaintKind.SweepGradient"/>: <c>g</c> as above and <c>t = (θ − Shift.x) / (Shift.y − Shift.x)</c>, θ being the
/// angle of <c>g</c> in <c>[0, 2π)</c>.
/// A fragment whose <c>t</c> is below <c>Map1.z</c> or not below <c>Map1.w</c> is discarded; otherwise the colour of the
/// <see cref="StopCount"/> stops at <c>t</c> (see <see cref="PathPaint"/>), its alpha times <see cref="Color"/>'s, premultiplied.
/// </description></item>
/// <item><description>
/// <see cref="PathPaintKind.Image"/>: the position <c>(u, v)</c> in the picture's texels is <c>g</c>, as for the radial gradients. The picture is
/// the rectangle <c>(Blur.x, Blur.y, Blur.z, Blur.w)</c> of the texture bound for the draw (<see cref="PathColorDraw.Texture"/>;
/// a transparent texel where there is none). <c>Shift.x</c> is the wrap (bits 0 and 1 for <c>u</c>, 2 and 3 for <c>v</c>:
/// 0 clamp to the edge texel, 1 repeat, 2 mirror), <c>Shift.y</c> 1 to read the texel <c>(⌊u⌋, ⌊v⌋)</c> and otherwise the bilinear mix of the
/// four texels about <c>(u − ½, v − ½)</c>, each wrapped as its axis says before it is read, and <c>Shift.z</c> 1 when
/// the texture's alpha is straight (a texel is premultiplied before the mix). The result is the mix times <see cref="Color"/>'s alpha.
/// </description></item>
/// <item><description>
/// <see cref="KindBlur"/>, into the blur texture: <c>Σ w(k − Blur.y) · v(c(x − k, y))</c> for <c>k</c> from
/// −<see cref="Radius"/> to <see cref="Radius"/>, where <c>(x, y)</c> is the texel, <c>c</c> the texel of layer
/// <see cref="Layer"/> of the coverage texture (zero outside the region), <c>v(c)</c> 1 where <c>c</c> is above zero and
/// 0 elsewhere, and <c>w(d) = exp(−d² / 2σ²)</c> divided by the sum of the kernel's weights, σ being <c>Blur.x</c>.
/// </description></item>
/// <item><description>
/// <see cref="PathPaintKind.Shadow"/>: <c>a = Σ w(k − Blur.y) · b(x + Shift.x, y + Shift.y − k)</c>, <c>b</c> being the
/// texel of layer <see cref="Layer"/> of the blur texture (zero outside the region); discarded where <c>a</c> is at most
/// 0.0001, otherwise <see cref="Color"/> premultiplied, times <c>min(a, 1)</c>.
/// </description></item>
/// </list>
/// <para>
/// The region is <see cref="RegionX"/>, <see cref="RegionY"/>, <see cref="RegionWidth"/> and <see cref="RegionHeight"/>,
/// in texels.
/// </para>
/// </remarks>
[StructLayout(LayoutKind.Sequential, Size = 432)]
public struct PathPaintUniforms
{
    /// <summary>The most stops one draw reads; a gradient with more is drawn in runs.</summary>
    public const int MaximumStops = 16;

    /// <summary>The <see cref="Kind"/> of a draw of the blur pass.</summary>
    public const uint KindBlur = 16;

    /// <summary>A <see cref="PathPaintKind"/>, or <see cref="KindBlur"/>.</summary>
    public uint Kind;

    /// <summary>The number of stops.</summary>
    public uint StopCount;

    /// <summary>The radius of a blur's kernel, in texels.</summary>
    public int Radius;

    /// <summary>The layer a blur or a shadow reads.</summary>
    public int Layer;

    /// <summary>The colour, straight alpha.</summary>
    public Color Color;

    /// <summary>The coefficients of a gradient's map.</summary>
    public Vector4 Map0;

    /// <summary>The last coefficients of a radial gradient's map, and the range of <c>t</c> drawn.</summary>
    public Vector4 Map1;

    /// <summary>The left edge of the region a blur or a shadow reads.</summary>
    public int RegionX;

    /// <summary>The top edge of the region.</summary>
    public int RegionY;

    /// <summary>The width of the region.</summary>
    public int RegionWidth;

    /// <summary>The height of the region.</summary>
    public int RegionHeight;

    /// <summary>What a shadow adds to a texel to read the blur texture, in whole texels; a focal radial gradient's focal circle (x, y, radius); a sweep gradient's start and end angles (x, y); an image's wrap, nearest and straight flags (x, y, z).</summary>
    public Vector4 Shift;

    /// <summary>The blur's standard deviation and the fraction of a texel its kernel is moved by; an image's rectangle of its texture (x, y, width, height).</summary>
    public Vector4 Blur;

    /// <summary>The stops' offsets, four to a vector.</summary>
    public StopOffsetArray StopOffsets;

    /// <summary>The stops' colours, straight alpha.</summary>
    public StopColorArray StopColors;

    /// <summary>Sets the stops and the range of <c>t</c> drawn.</summary>
    internal void SetStops(ReadOnlySpan<GradientStop> stops, float low, float high)
    {
        StopCount = (uint)Math.Min(stops.Length, MaximumStops);
        Map1 = new Vector4(Map1.X, Map1.Y, low, high);
        Span<float> offsets = MemoryMarshal.Cast<Vector4, float>((Span<Vector4>)StopOffsets);
        Span<Color> colors = StopColors;
        offsets.Clear();
        colors.Clear();
        for (int i = 0; i < (int)StopCount; i++)
        {
            offsets[i] = stops[i].Offset;
            colors[i] = stops[i].Color;
        }
    }

    /// <summary>Sixteen offsets, four to a vector.</summary>
    [System.Runtime.CompilerServices.InlineArray(MaximumStops / 4)]
    public struct StopOffsetArray
    {
        private Vector4 _element;
    }

    /// <summary>Sixteen colours.</summary>
    [System.Runtime.CompilerServices.InlineArray(MaximumStops)]
    public struct StopColorArray
    {
        private Color _element;
    }
}
