using Fuju.Typography;

namespace Fuju.Graphics;

// Glyphs that each have a transform of their own: text laid along a road, a ring or a river.
internal sealed partial class ScenePaintTarget
{
    private Point[] _mappedGlyphPoints = [];

    /// <summary>
    /// A glyph whose transform is a uniform scale and a translation is drawn from the atlas at the scale it ends up at; any
    /// other is filled from its outline, its cached triangles moved by the transform; one without an outline is drawn under
    /// its own pushed transform.
    /// </summary>
    internal override void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, ReadOnlySpan<AffineTransform> transforms, float fontSize, Color color)
    {
        if (!SceneRendering.IsSupported)
            return;

        float s = Scale * _k;
        for (int i = 0; i < glyphs.Length; i++)
        {
            AffineTransform t = transforms[i];
            if (!float.IsFinite(t.M11 + t.M12 + t.M21 + t.M22 + t.OffsetX + t.OffsetY))
                continue;
            ref readonly ShapedGlyph glyph = ref glyphs[i];
            if (t.M12 == 0 && t.M21 == 0 && t.M11 > 0 && t.M11 == t.M22)
            {
                FillScaledGlyph(in glyph, t, fontSize, s, color);
                continue;
            }

            if (FillMappedGlyphOutline(in glyph, t, fontSize, s, color))
                continue;
            Context.DrawGlyphUnderOwnTransform(in glyph, t, fontSize, color);
        }
    }

    /// <summary>A glyph under a uniform scale and a translation: from the atlas, or its outline under a turned node.</summary>
    private void FillScaledGlyph(in ShapedGlyph glyph, AffineTransform t, float fontSize, float s, Color color)
    {
        float scale = s * t.M11;
        float gx = LocalX(t.OffsetX * s);
        float pixel = MathF.Floor(gx);
        int subpixel = (int)MathF.Floor((gx - pixel) * GlyphAtlas.SubpixelSteps + 0.5f);
        if (subpixel == GlyphAtlas.SubpixelSteps)
        {
            pixel += 1;
            subpixel = 0;
        }

        float baselineOffset = LocalY((t.OffsetY + t.M22 * glyph.Y) * s);
        if (DrawsGlyphsAsOutlines && FillGlyphOutline(in glyph, fontSize, scale, _ix + pixel + ((float)subpixel / GlyphAtlas.SubpixelSteps), _iy + Snap(baselineOffset), color))
            return;

        pixel += _ix;
        float baseline = _iy + Snap(baselineOffset);
        GlyphEntry entry = _atlas!.Get(glyph.Font, glyph.Glyph, fontSize, scale, subpixel);
        if (entry.Width == 0)
        {
            if (entry.IsColor && ColorGlyphSupport.IsSupported)
                DrawColorGlyph(in glyph, gx + _ix, baseline, fontSize, scale, color, 1);
            return;
        }

        _scene.Add(new MonoSprite
        {
            Clip = _clip.Index,
            Texture = entry.Texture,
            Bounds = new Rect(pixel + entry.Left, baseline + entry.Top, entry.Width, entry.Height),
            Color = color,
            Source = entry.Source,
        });
    }

    /// <summary>
    /// A glyph's cached outline triangles with their points moved by its transform. False when the glyph has no outline.
    /// </summary>
    private bool FillMappedGlyphOutline(in ShapedGlyph glyph, AffineTransform t, float fontSize, float s, Color color)
    {
        float det = MathF.Abs(t.M11 * t.M22 - t.M12 * t.M21);
        if (!(det > 0) || !float.IsFinite(det))
            return true; // Collapsed to a line or a point: nothing to see.
        float meshScale = s * MathF.Max(1f / 16, MathF.Round(MathF.Sqrt(det) * 16) / 16);
        GlyphMeshCache cache = _glyphMeshes ??= new GlyphMeshCache();
        var key = new GlyphMeshKey(glyph.Font.Value, glyph.Glyph, fontSize, meshScale);
        if (!cache.TryGet(key, out PathMesh? mesh))
        {
            mesh = BuildGlyphMesh(in glyph, fontSize, meshScale);
            cache.Add(key, mesh);
        }

        if (mesh is null)
            return false;
        ReadOnlySpan<Point> points = mesh.Points;
        if (points.IsEmpty)
            return true;
        if (_mappedGlyphPoints.Length < points.Length)
            _mappedGlyphPoints = new Point[Math.Max(points.Length, _mappedGlyphPoints.Length * 2)];
        Span<Point> mapped = _mappedGlyphPoints.AsSpan(0, points.Length);

        // A mesh point is in device pixels at meshScale from the glyph's pen position on the baseline, relative to the mesh's
        // bounds; in the glyph's space it is that over meshScale, plus the glyph's vertical offset. The transform takes it to
        // the node's logical units, and those to device pixels by s.
        float inv = 1 / meshScale;
        float oy = glyph.Y;
        float bx = mesh.Bounds.X, by = mesh.Bounds.Y;
        float baseX = _ix + LocalX(0), baseY = _iy + LocalY(0);
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < points.Length; i++)
        {
            float gx = (points[i].X + bx) * inv;
            float gy = (points[i].Y + by) * inv + oy;
            float x = baseX + (t.M11 * gx + t.M21 * gy + t.OffsetX) * s;
            float y = baseY + (t.M12 * gx + t.M22 * gy + t.OffsetY) * s;
            mapped[i] = new Point(x, y);
            minX = MathF.Min(minX, x);
            maxX = MathF.Max(maxX, x);
            minY = MathF.Min(minY, y);
            maxY = MathF.Max(maxY, y);
        }

        minX = MathF.Round(minX * 256) / 256;
        minY = MathF.Round(minY * 256) / 256;
        for (int i = 0; i < mapped.Length; i++)
            mapped[i] = new Point(mapped[i].X - minX, mapped[i].Y - minY);
        AddPath(new Rect(0, 0, MathF.Max(0, maxX - minX), MathF.Max(0, maxY - minY)), minX, minY, color, mesh.Pieces, mapped);
        return true;
    }
}
