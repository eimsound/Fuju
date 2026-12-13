using Fuju.Typography;

namespace Fuju.Graphics;

// Glyphs that each have a transform of their own: text laid along a road, a ring or a river.
public sealed partial class PaintContext
{
    private Point[] _mappedGlyphPoints = [];
    private ShapedGlyph[]? _oneGlyph;

    /// <summary>
    /// Draws glyphs that each have a transform of their own, such as the letters of a street name laid along a bend:
    /// <c>transforms[i]</c> carries glyph <c>i</c> from its own space to the painting node's.
    /// </summary>
    /// <param name="glyphs">The glyphs. Only their font, glyph, and vertical offset (<see cref="ShapedGlyph.Y"/>) are used.</param>
    /// <param name="transforms">
    /// One transform per glyph, at least as many as <paramref name="glyphs"/>. A glyph's own space has its origin on the baseline
    /// at the pen position and its y axis down, in the font size's logical pixels, so <c>transforms[i]</c> maps that origin to where
    /// the glyph's pen goes, relative to the painting node. The glyph's horizontal position (<see cref="ShapedGlyph.X"/>) is
    /// ignored, because the transform places the glyph; its vertical offset (a superscript's) is kept, applied in the glyph's own
    /// space before the transform, so the glyph keeps standing off the baseline in the direction the transform turns it to.
    /// A glyph whose transform is not finite is left out.
    /// </param>
    /// <param name="fontSize">The font size the glyphs were shaped at, in logical pixels.</param>
    /// <param name="color">The colour.</param>
    /// <exception cref="ArgumentException"><paramref name="transforms"/> holds fewer transforms than there are glyphs.</exception>
    /// <remarks>
    /// <para>
    /// A glyph whose transform, with the one the painting node is under, is a uniform scale and a translation is drawn from the
    /// atlas, rasterised at the scale it ends up at, as <see cref="DrawGlyphs(ReadOnlySpan{ShapedGlyph}, Point, float, Color)"/>
    /// draws it. Any other (a turn, a skew, a mirror) is filled from its outline: the outline's triangles are made once for the
    /// font, glyph, size and scale and kept (as for text under a turn), and each frame only their points are moved by the glyph's
    /// transform, which keeps every triangle valid, so hundreds of turned glyphs cost no tessellation and no allocation once warm.
    /// The triangles' size is that of the transform's scale, to a sixteenth, so a glyph enlarged by a transform stays smooth.
    /// </para>
    /// <para>
    /// A glyph with no outline (a colour glyph such as an emoji, or a glyph of a text system that cannot outline) that is turned is
    /// drawn from the atlas under the glyph's own pushed transform, one glyph at a time, which is slower and, for a mono glyph of
    /// such a system, resamples the mask. A paint sink (<see cref="IPaintSink"/>) receives one glyph run per glyph, between
    /// a push and a pop of that glyph's transform, so a recording shows the transforms as it shows any others.
    /// </para>
    /// </remarks>
    public void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, ReadOnlySpan<AffineTransform> transforms, float fontSize, Color color)
    {
        if (transforms.Length < glyphs.Length)
            throw new ArgumentException("There must be a transform for every glyph.", nameof(transforms));
        if (glyphs.IsEmpty || color.A <= 0)
            return;
        if (_sink is null && !SceneRendering.IsSupported)
            return;

        float s = Scale * _k;
        for (int i = 0; i < glyphs.Length; i++)
        {
            AffineTransform t = transforms[i];
            if (!float.IsFinite(t.M11 + t.M12 + t.M21 + t.M22 + t.OffsetX + t.OffsetY))
                continue;
            ref readonly ShapedGlyph glyph = ref glyphs[i];
            if (_sink is null && t.M12 == 0 && t.M21 == 0 && t.M11 > 0 && t.M11 == t.M22)
            {
                FillScaledGlyph(in glyph, t, fontSize, s, color);
                continue;
            }

            if (_sink is null && FillMappedGlyphOutline(in glyph, t, fontSize, s, color))
                continue;
            DrawGlyphUnderOwnTransform(in glyph, t, fontSize, color);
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

    /// <summary>One glyph drawn between a push and a pop of its own transform, as a colour glyph or a sink needs.</summary>
    private void DrawGlyphUnderOwnTransform(in ShapedGlyph glyph, AffineTransform t, float fontSize, Color color)
    {
        _oneGlyph ??= new ShapedGlyph[1];
        _oneGlyph[0] = new ShapedGlyph { Font = glyph.Font, Glyph = glyph.Glyph, Cluster = glyph.Cluster };
        var own = new AffineTransform(t.M11, t.M12, t.M21, t.M22,
            t.OffsetX + t.M21 * glyph.Y, t.OffsetY + t.M22 * glyph.Y);
        TransformState saved = PushTransform(own);
        DrawGlyphs(_oneGlyph, default, fontSize, color, colorGlyphs: true);
        PopTransform(saved);
    }
}
