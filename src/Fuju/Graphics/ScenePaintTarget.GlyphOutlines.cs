using System.Numerics;
using Fuju.Typography;

namespace Fuju.Graphics;

// Text under a transform that turns, skews, mirrors or scales unevenly: filled from the glyphs' outlines.
internal sealed partial class ScenePaintTarget
{
    private GlyphMeshCache? _glyphMeshes; // Made by the first run drawn under such a transform; reused.
    private PathBuilder? _glyphShape;

    /// <summary>
    /// Whether what is painted now is drawn through a transform that is not a scale and a translation: upright glyph masks
    /// would be resampled, so mono glyphs are filled from their outlines, which the GPU covers exactly at any angle.
    /// </summary>
    private bool DrawsGlyphsAsOutlines => _transformDepth > 0 && !_transform.IsScaleTranslate;

    /// <summary>
    /// Fills a glyph from its outline, tessellated once for its font, size and device scale and kept, with its origin at a
    /// device position without the origin's whole pixels. Returns false for a glyph the text system gives no outline for (a colour glyph, or any glyph of a
    /// text system without outlines), which the caller draws from the atlas.
    /// </summary>
    private bool FillGlyphOutline(in ShapedGlyph glyph, float fontSize, float scale, float x, float y, Color color)
    {
        GlyphMeshCache cache = _glyphMeshes ??= new GlyphMeshCache();
        var key = new GlyphMeshKey(glyph.Font.Value, glyph.Glyph, fontSize, scale);
        if (!cache.TryGet(key, out PathMesh? mesh))
        {
            mesh = BuildGlyphMesh(glyph, fontSize, scale);
            cache.Add(key, mesh);
        }

        if (mesh is null)
            return false;
        if (!mesh.Points.IsEmpty)
            AddPath(mesh.Bounds, Quantize(x), Quantize(y), color, mesh.Pieces, mesh.Points);
        return true;
    }

    private PathMesh? BuildGlyphMesh(in ShapedGlyph glyph, float fontSize, float scale)
    {
        PathBuilder path = _glyphShape ??= new PathBuilder();
        path.Clear();
        if (!_atlas!.TextSystem.AppendGlyphOutline(glyph.Font, glyph.Glyph, fontSize, path, Matrix3x2.Identity))
        {
            path.Clear();
            return null;
        }

        var mesh = new PathMesh();
        if (!path.Commands.IsEmpty)
        {
            PathTriangulator triangles = _triangulator ??= new PathTriangulator();
            triangles.Reset();
            Outline(triangles, path.Commands, path.Coordinates, scale, mirrored: false, default);
            triangles.EndPiece(path.FillRule == FillRule.EvenOdd, 1);
            triangles.Finish();
            mesh.Set(scale, mirrored: false, default, 0, triangles);
        }

        path.Clear();
        return mesh;
    }
}

/// <summary>What a glyph's tessellated outline depends on: its face, glyph, size and the device scale it is drawn at.</summary>
internal readonly struct GlyphMeshKey(int font, ushort glyph, float size, float scale) : IEquatable<GlyphMeshKey>
{
    private readonly int _font = font;
    private readonly ushort _glyph = glyph;
    private readonly float _size = size;
    private readonly float _scale = scale;

    public bool Equals(GlyphMeshKey other) => _font == other._font && _glyph == other._glyph && _size == other._size && _scale == other._scale;

    public override bool Equals(object? obj) => obj is GlyphMeshKey other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_font, _glyph, _size, _scale);
}

/// <summary>
/// Glyph outlines' triangles by <see cref="GlyphMeshKey"/> (a null mesh: the glyph has no outline), for text drawn through
/// a turn. Bounded: when full it starts over, which a screenful of text at a few sizes does not reach.
/// </summary>
internal sealed class GlyphMeshCache
{
    internal const int Capacity = 4096;
    private readonly Dictionary<GlyphMeshKey, PathMesh?> _meshes = new(256);

    public int Count => _meshes.Count;

    public bool TryGet(in GlyphMeshKey key, out PathMesh? mesh) => _meshes.TryGetValue(key, out mesh);

    public void Add(in GlyphMeshKey key, PathMesh? mesh)
    {
        if (_meshes.Count >= Capacity)
            _meshes.Clear();
        _meshes[key] = mesh;
    }
}
