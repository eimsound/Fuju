using Fuju.Typography;

namespace Fuju.Graphics;

public sealed partial class PaintContext
{
    private readonly List<Node> _missingGlyphs = [];
    private int _missingGlyphCount;

    /// <summary>
    /// Whether a frame may be painted without colour glyphs that take long to rasterise. A window's frames may, as another
    /// follows when the glyphs are done (<see cref="RepaintMissingGlyphs"/>); a picture painted once may not.
    /// </summary>
    internal bool DefersColorGlyphs { get; init; }

    /// <summary>Glyphs left out of frames have been rasterised: marks the nodes that lack some as needing paint.</summary>
    internal void RepaintMissingGlyphs()
    {
        foreach (Node node in _missingGlyphs)
            node.InvalidatePaint();
        _missingGlyphs.Clear();
    }

    /// <summary>The node being painted lacks a glyph; so does a recording being made (<see cref="Record"/>).</summary>
    private void NoteMissingGlyph()
    {
        _missingGlyphCount++;
        if (_frameDepth > 0 && _frames[_frameDepth - 1].Node is { } node && (_missingGlyphs.Count == 0 || _missingGlyphs[^1] != node))
            _missingGlyphs.Add(node);
    }

    /// <summary>
    /// Draws one colour glyph from the colour atlas, in its own colours at full opacity: as Core Text and Direct2D draw
    /// colour glyphs, the text colour's alpha (Fluent's text colours are translucent black) does not reach them. Text
    /// fades with the node's opacity, which reaches every primitive, and with a text effect's opacity, which reaches the
    /// sprite as its tint's alpha.
    /// </summary>
    /// <param name="glyph">The glyph.</param>
    /// <param name="x">The device x position of its origin.</param>
    /// <param name="baseline">The device baseline, on a whole pixel.</param>
    /// <param name="fontSize">The font size, in logical pixels.</param>
    /// <param name="scale">Device pixels per logical pixel, paint-time scale included.</param>
    /// <param name="color">The text colour, for the parts of glyphs that use it.</param>
    /// <param name="opacity">The opacity of a text effect, from 0 to 1; 1 for text drawn as it is.</param>
    private void DrawColorGlyph(in ShapedGlyph glyph, float x, float baseline, float fontSize, float scale, Color color, float opacity)
    {
        if (!SceneRendering.IsSupported || _sink is not null)
            return;
        bool paintScaled = _k != 1;
        float rasterScale = ColorGlyphAtlas.RasterScale(scale, paintScaled);
        GlyphEntry entry = _atlas!.GetColors().Get(glyph.Font, glyph.Glyph, fontSize, rasterScale, color, DefersColorGlyphs, out float stretch, out bool missing);
        if (missing)
            NoteMissingGlyph();
        if (entry.Width == 0)
            return;

        Rect bounds;
        bool exact = !paintScaled && stretch == 1;
        if (exact)
        {
            // Rasterised at the drawn size: placed on the nearest whole pixel and copied texel for texel.
            float pixel = MathF.Floor(x + 0.5f);
            bounds = new Rect(pixel + entry.Left, baseline + entry.Top, entry.Width, entry.Height);
        }
        else
        {
            float f = scale / rasterScale * stretch;
            bounds = new Rect(x + entry.Left * f, baseline + entry.Top * f, entry.Width * f, entry.Height * f);
        }

        _scene.Add(new PolySprite
        {
            Clip = _clip.Index,
            Texture = entry.Texture,
            Bounds = bounds,
            Source = entry.Source,
            Tint = opacity >= 1 ? Color.White : new Color(1, 1, 1, opacity), // A colour glyph draws its own colours: no tint but an effect's opacity.
            Nearest = exact ? 1u : 0u,
        });
    }
}
