using System.Numerics;
using Fuju.Typography;

namespace Fuju.Graphics;

// Text strokes: the outlines of glyphs, stroked where the atlas puts the glyphs' fill.
internal sealed partial class ScenePaintTarget
{
    private PathBuilder? _glyphOutlines; // Made for the first stroked run; reused.

    /// <summary>
    /// Strokes the outlines of glyphs (<see cref="ITextSystem.AppendGlyphOutline"/>) as one path, each glyph placed
    /// where <see cref="FillGlyphs"/> puts its mask or its filled outline, so that the stroke and the fill meet exactly. Glyphs without an outline are left out.
    /// </summary>
    private void StrokeGlyphs(in PaintGlyphRun run)
    {
        _glyphOutlines?.Clear();
        AddGlyphOutlines(run.Glyphs, run.BaselineOrigin, run.FontSize);
        StrokeGlyphOutlines(run.Stroke, run.Opacity);
    }

    internal override void AddGlyphOutlines(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize)
    {
        ITextSystem text = _atlas!.TextSystem;
        PathBuilder path = _glyphOutlines ??= new PathBuilder();
        float s = Scale * _k;
        float originX = baselineOrigin.X * s;
        float originY = baselineOrigin.Y * s;
        float insideX = PixelOf(_ox).Fraction, insideY = PixelOf(_oy).Fraction;
        bool outlines = DrawsGlyphsAsOutlines;
        if (!outlines)
            _pixelBound++;
        for (int i = 0; i < glyphs.Length; i++)
        {
            ref readonly ShapedGlyph glyph = ref glyphs[i];
            float gx = originX + glyph.X * s;
            float gy = originY + glyph.Y * s;
            float x = outlines ? Quantize(gx) : (float)GlyphAtlas.StepOf(insideX + gx) / GlyphAtlas.SubpixelSteps - insideX;
            float y = outlines ? Quantize(gy) : (float)GlyphAtlas.StepOf(insideY + gy) / GlyphAtlas.SubpixelSteps - insideY;

            // The path is in the node's logical pixels from its origin.
            text.AppendGlyphOutline(glyph.Font, glyph.Glyph, fontSize, path, Matrix3x2.CreateTranslation(x / s, y / s));
        }
    }

    internal override void StrokeGlyphOutlines(in TextStroke stroke, float opacity)
    {
        if (_glyphOutlines is not { } path)
            return;
        Color color = stroke.Color;
        if (opacity < 1)
            color = color.WithAlpha(color.A * opacity);
        if (!path.Commands.IsEmpty && stroke.IsVisible && color.A > 0)
        {
            // A blurred stroke is the brush's soft silhouette of the stroke, with nothing sharp over it.
            EnsureStroker();
            var brush = new PaintBrush(color, new StrokeStyle(stroke.Width, stroke.Join, StrokeCap.Butt, miterLimit: 4));
            var outlines = new PaintPath(path, default, 1, stroked: true);
            if (stroke.Blur > 0)
                DrawPaintedPath(in outlines, brush.Blurred(stroke.Blur));
            else
                DrawPath(in outlines, in brush);
        }

        path.Clear();
    }
}
