using System.Numerics;
using Fuju.Typography;

namespace Fuju.Graphics;

// Text strokes: the outlines of glyphs, stroked where the atlas puts the glyphs' fill.
internal sealed partial class ScenePaintTarget
{
    private PathBuilder? _glyphOutlines; // Made for the first stroked run; reused.

    /// <summary>
    /// Strokes the outlines of glyphs (<see cref="ITextSystem.AppendGlyphOutline"/>) as one path, each glyph placed
    /// where <see cref="FillGlyphs"/> puts its mask: its origin on the same quarter of a device pixel across and the
    /// same whole pixel down, so that the stroke and the fill meet exactly. Glyphs without an outline are left out.
    /// </summary>
    private void StrokeGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, in TextStroke stroke, float opacity)
    {
        _glyphOutlines?.Clear();
        AddGlyphOutlines(glyphs, baselineOrigin, fontSize);
        StrokeGlyphOutlines(stroke, opacity);
    }

    internal override void AddGlyphOutlines(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize)
    {
        ITextSystem text = _atlas!.TextSystem;
        PathBuilder path = _glyphOutlines ??= new PathBuilder();
        float s = Scale * _k;
        float originX = LocalX(baselineOrigin.X * s);
        float originY = LocalY(baselineOrigin.Y * s);
        for (int i = 0; i < glyphs.Length; i++)
        {
            ref readonly ShapedGlyph glyph = ref glyphs[i];
            float gx = originX + glyph.X * s;
            float pixel = MathF.Floor(gx);
            float x = pixel + (MathF.Floor((gx - pixel) * GlyphAtlas.SubpixelSteps + 0.5f) / GlyphAtlas.SubpixelSteps);
            float y = Snap(originY + glyph.Y * s);

            // The path is in the node's logical pixels from its origin, which the stroke maps to _fx, _fy (and the whole
            // pixels _ix, _iy): this logical point lands on device x, y.
            text.AppendGlyphOutline(glyph.Font, glyph.Glyph, fontSize, path, Matrix3x2.CreateTranslation((x - _fx) / s, (y - _fy) / s));
        }
    }

    internal override void StrokeGlyphOutlines(in TextStroke stroke, float opacity)
    {
        if (_glyphOutlines is not { } path)
            return;
        Color color = stroke.Color;
        if (opacity < 1)
            color = color.WithAlpha(color.A * opacity);
        // A blurred stroke is the brush's soft silhouette of the stroke, with nothing sharp over it.
        if (path.Commands.Length > 0 && stroke.Blur > 0)
            Context.DrawPath(path, default, 1, PaintBrush.Solid(color).Stroked(stroke.Width, stroke.Join).Blurred(stroke.Blur));
        else if (path.Commands.Length > 0)
            Context.StrokePath(path, default, 1, color, stroke.Width, stroke.Join, StrokeCap.Butt);
        path.Clear();
    }
}
