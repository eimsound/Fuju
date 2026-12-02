using System.Runtime.InteropServices;

namespace Fuju.Graphics;

/// <summary>
/// What a renderer needs for the coverage pass of a scene's paths (see <see cref="PathFill"/>): a rectangle of its
/// coverage texture for every path that can be seen, the path's triangles mapped there, and the draws that fill them
/// piece by piece. Shared by every renderer, so that they all place and map paths alike.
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
    private Point[] _vertices = [];
    private int _vertexCount;
    private PathCoverageDraw[] _draws = [];
    private int _drawCount;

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

    /// <summary>The points of every draw's triangles, in texels of the coverage texture.</summary>
    public ReadOnlySpan<Point> Vertices => _vertices.AsSpan(0, _vertexCount);

    /// <summary>The draws of the coverage pass, one per piece of every path laid out, in order, layer by layer.</summary>
    public ReadOnlySpan<PathCoverageDraw> Draws => _draws.AsSpan(0, _drawCount);

    /// <summary>Lays out the paths of a finished scene.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="surface">The size of the surface it is drawn on.</param>
    /// <param name="maxTextureSize">The largest side of a texture the renderer can create.</param>
    /// <param name="damage">The rectangles drawn when only the damage of a frame is drawn; empty when all of it is.</param>
    public void Build(Scene scene, PixelSize surface, int maxTextureSize, ReadOnlySpan<PixelRect> damage = default)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ReadOnlySpan<PathFill> paths = scene.PathFills;
        ReadOnlySpan<ClipRect> clips = scene.Clips;
        ReadOnlySpan<PathPiece> pieces = scene.PathPieces;
        ReadOnlySpan<Point> points = scene.PathVertices;
        PathCount = paths.Length;
        if (_offsets.Length < paths.Length)
        {
            _offsets = new Point[Math.Max(paths.Length, _offsets.Length * 2)];
            _layers = new int[_offsets.Length];
        }

        _vertexCount = 0;
        _drawCount = 0;

        int limit = Math.Max(1, maxTextureSize);
        int width = MinimumWidth;
        while (width < surface.Width && width < limit)
            width *= 2;
        width = Math.Min(width, limit);
        Width = width;
        bool onlyDamage = !damage.IsEmpty && scene.Layers.Length <= 1;
        int x = 0, y = 0, rowHeight = 0, layer = 0, height = 0;
        bool used = false;
        for (int i = 0; i < paths.Length; i++)
        {
            ref readonly PathFill path = ref paths[i];
            _offsets[i] = default;
            _layers[i] = 0;
            ref readonly ClipRect clip = ref clips[path.Clip < (uint)clips.Length ? (int)path.Clip : 0];
            if (!TryCover(clip.Transform.Map(path.Bounds), clip.Bounds, surface, out PixelRect region) ||
                (onlyDamage && !Touches(region, damage)) || region.Width > width || region.Height > limit)
            {
                continue;
            }

            if (x + region.Width > width)
            {
                x = 0;
                y += rowHeight + 1;
                rowHeight = 0;
            }

            if (y + region.Height > limit)
            {
                if (layer + 1 == MaximumLayers)
                    continue;
                layer++;
                x = y = rowHeight = 0;
            }

            var place = new PixelRect(x, y, region.Width, region.Height);
            x += region.Width + 1;
            rowHeight = Math.Max(rowHeight, region.Height);
            height = Math.Max(height, y + rowHeight);
            used = true;

            float dx = place.X - region.X, dy = place.Y - region.Y;
            _offsets[i] = new Point(dx, dy);
            _layers[i] = layer;
            DrawTransform t = clip.Transform;
            int at = (int)path.VertexStart;
            int end = points.Length;
            for (uint p = path.PieceStart; p < path.PieceStart + path.PieceCount && p < (uint)pieces.Length; p++)
            {
                PathPiece piece = pieces[(int)p];
                int count = (int)Math.Min(piece.VertexCount, (uint)Math.Max(0, end - at));
                count -= count % 3;
                if (count > 0)
                {
                    EnsureVertices(count);
                    Span<Point> mapped = _vertices.AsSpan(_vertexCount, count);
                    for (int v = 0; v < count; v++)
                    {
                        Point point = points[at + v];
                        mapped[v] = new Point(t.Scale * (path.Bounds.X + point.X) + t.OffsetX + dx,
                            t.Scale * (path.Bounds.Y + point.Y) + t.OffsetY + dy);
                    }

                    if (_drawCount == _draws.Length)
                        Array.Resize(ref _draws, Math.Max(16, _draws.Length * 2));
                    _draws[_drawCount++] = new PathCoverageDraw(place, layer, _vertexCount, count,
                        (piece.Flags & PathPiece.EvenOddFlag) != 0, Math.Clamp(piece.Alpha, 0f, 1f));
                    _vertexCount += count;
                }

                at += (int)piece.VertexCount;
            }
        }

        Height = height;
        LayerCount = used ? layer + 1 : 0;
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
            copy[i].SetCoverage(_layers[i], _offsets[i]);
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
