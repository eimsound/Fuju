using Fuju.Graphics;

namespace Fuju.Testing.Tests.Rendering;

/// <summary>
/// Scenes that exercise every primitive kind, built against a given renderer (which owns the textures).
/// The software renderer's tests use them, and the GPU comparison tests render each with both renderers.
/// </summary>
internal static class ReferenceScenes
{
    internal static readonly Color White = new(1, 1, 1, 1);
    internal static readonly Color Black = new(0, 0, 0, 1);
    internal static readonly Color Red = new(1, 0, 0, 1);
    internal static readonly Color Green = new(0, 1, 0, 1);
    internal static readonly Color Blue = new(0, 0, 1, 1);

    /// <summary>One scene: its name, the primitive kind it is about, its size, clear colour and builder.</summary>
    internal sealed record Case(string Name, string Kind, int Width, int Height, Color Clear, Func<IRenderer, Scene> Build)
    {
        public override string ToString() => Name;
    }

    internal static Quad Quad(float x, float y, float w, float h, Color background, uint clip = 0) => new()
    {
        Bounds = new Rect(x, y, w, h),
        Background = background,
        Clip = clip,
    };

    /// <summary>A mask texture whose coverage varies over the texels: a ramp crossed with a checker pattern.</summary>
    internal static TextureId Mask(IRenderer renderer, int width, int height)
    {
        TextureId texture = renderer.CreateTexture(new PixelSize(width, height), TextureFormat.Alpha8);
        var data = new byte[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
                data[y * width + x] = (byte)(((x + y) & 1) == 0 ? 255 * x / Math.Max(1, width - 1) : 255 - 200 * y / Math.Max(1, height - 1));
        }

        renderer.UpdateTexture(texture, 0, 0, width, height, data);
        return texture;
    }

    /// <summary>A premultiplied colour texture: four coloured quadrants with a translucent band.</summary>
    internal static TextureId Picture(IRenderer renderer, int width, int height)
    {
        TextureId texture = renderer.CreateTexture(new PixelSize(width, height), TextureFormat.Rgba8Premultiplied);
        var data = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = (y * width + x) * 4;
                byte a = (byte)(y == height / 2 ? 128 : 255);
                byte r = (byte)(x < width / 2 ? 255 : 30), g = (byte)(y < height / 2 ? 200 : 40), b = (byte)(x * 255 / Math.Max(1, width - 1));
                data[i] = (byte)(r * a / 255);
                data[i + 1] = (byte)(g * a / 255);
                data[i + 2] = (byte)(b * a / 255);
                data[i + 3] = a;
            }
        }

        renderer.UpdateTexture(texture, 0, 0, width, height, data);
        return texture;
    }

    /// <summary>Every case, in order.</summary>
    internal static IEnumerable<Case> All()
    {
        foreach (Case c in Quads())
            yield return c;
        foreach (Case c in Clips())
            yield return c;
        foreach (Case c in MonoSprites())
            yield return c;
        foreach (Case c in PolySprites())
            yield return c;
        foreach (Case c in Shadows())
            yield return c;
        foreach (Case c in Underlines())
            yield return c;
        foreach (Case c in Layers())
            yield return c;
        foreach (Case c in Backdrops())
            yield return c;
        foreach (Case c in Transforms())
            yield return c;
        foreach (Case c in Paths())
            yield return c;
        yield return CounterLike(1);
        yield return CounterLike(2);
    }

    internal static IEnumerable<Case> Quads()
    {
        yield return new("solid and fractional fills", "quad", 64, 48, Black, _ =>
        {
            var s = new Scene();
            s.Add(Quad(10, 10, 20, 20, Red));
            s.Add(Quad(30.5f, 5.25f, 10.3f, 9.6f, White));
            s.Add(Quad(2, 30, 40, 10, new Color(0, 1, 0, 0.25f)));
            s.Add(Quad(20, 25, 30, 18, new Color(0.2f, 0.4f, 0.9f, 0.6f)));
            return s;
        });
        yield return new("per-corner radii", "quad", 100, 80, Black, _ =>
        {
            var s = new Scene();
            s.Add(Quad(10, 10, 80, 60, White) with { CornerRadii = new CornerRadii(20, 10, 30, 0) });
            return s;
        });
        yield return new("uniform border with radius", "quad", 80, 60, White, _ =>
        {
            var s = new Scene();
            s.Add(Quad(8, 8, 60, 40, new Color(0.9f, 0.9f, 0.2f, 1)) with { BorderColor = Blue, BorderWidths = new Edges(2, 2, 2, 2), CornerRadii = new CornerRadii(10) });
            s.Add(Quad(40.5f, 30.5f, 30, 20, Color.Transparent) with { BorderColor = Red, BorderWidths = new Edges(1, 1, 1, 1), CornerRadii = new CornerRadii(4) });
            return s;
        });
        yield return new("unequal borders and radii", "quad", 90, 70, White, _ =>
        {
            var s = new Scene();
            s.Add(Quad(10, 10, 70, 50, new Color(0.3f, 0.8f, 0.5f, 0.8f)) with
            {
                BorderColor = new Color(0.1f, 0.1f, 0.6f, 0.9f),
                BorderWidths = new Edges(1, 4, 6, 2),
                CornerRadii = new CornerRadii(12, 3, 18, 0),
            });
            return s;
        });
        yield return new("scale 2 rounded border", "quad", 160, 120, Black, _ =>
        {
            var s = new Scene();
            s.Add(Quad(20, 20, 120, 80, new Color(0.5f, 0.5f, 0.5f, 1)) with { BorderColor = White, BorderWidths = new Edges(2, 2, 2, 2), CornerRadii = new CornerRadii(16) });
            return s;
        });
        yield return new("translucent button at scale 2", "quad", 80, 80, new Color(0.953f, 0.953f, 0.953f, 1), _ =>
        {
            var s = new Scene();
            s.Add(Quad(8, 8, 64, 64, new Color(1, 1, 1, 0.7f)) with
            {
                BorderColor = new Color(0, 0, 0, 0.06f),
                BorderWidths = new Edges(2, 2, 2, 2),
                CornerRadii = new CornerRadii(8),
            });
            return s;
        });
    }

    internal static IEnumerable<Case> Clips()
    {
        yield return new("rectangular and rounded clips", "clip", 80, 60, White, _ =>
        {
            var s = new Scene();
            uint rect = s.AddClip(new ClipRect { Bounds = new Rect(5, 5, 30, 30) });
            uint rounded = s.AddClip(new ClipRect { Bounds = new Rect(40, 10, 34, 40), CornerRadii = new CornerRadii(12, 4, 8, 16) });
            s.Add(Quad(0, 0, 60, 60, Red, rect));
            s.Add(Quad(30, 0, 50, 60, Blue, rounded));
            s.Add(Quad(45.5f, 15.5f, 10, 10, Green, rounded) with { CornerRadii = new CornerRadii(3) });
            return s;
        });
    }

    internal static IEnumerable<Case> MonoSprites()
    {
        yield return new("glyph-like masks", "mono sprite", 64, 40, White, r =>
        {
            TextureId mask = Mask(r, 16, 12);
            var s = new Scene();
            s.Add(new MonoSprite { Texture = mask, Bounds = new Rect(4, 4, 16, 12), Source = new Rect(0, 0, 16, 12), Color = new Color(0.1f, 0.2f, 0.7f, 1) });
            s.Add(new MonoSprite { Texture = mask, Bounds = new Rect(24, 4, 8, 6), Source = new Rect(8, 6, 8, 6), Color = Red });
            // Scaled by 3/2 from a position a quarter pixel off the grid, so that no pixel centre falls exactly on a
            // texel boundary: there the GPU's interpolation rounding decides, which no reference can reproduce.
            s.Add(new MonoSprite { Texture = mask, Bounds = new Rect(36.25f, 4.25f, 24, 18), Source = new Rect(0, 0, 16, 12), Color = new Color(0, 0.5f, 0, 0.7f) });
            uint clip = s.AddClip(new ClipRect { Bounds = new Rect(4, 20, 30, 16), CornerRadii = new CornerRadii(6) });
            s.Add(new MonoSprite { Texture = mask, Bounds = new Rect(2, 20, 32, 24), Source = new Rect(0, 0, 16, 12), Color = Black, Clip = clip });
            return s;
        });
    }

    internal static IEnumerable<Case> PolySprites()
    {
        yield return new("images: linear, nearest, rounded, tinted", "poly sprite", 96, 64, White, r =>
        {
            TextureId picture = Picture(r, 8, 8);
            var s = new Scene();
            s.Add(new PolySprite { Texture = picture, Bounds = new Rect(2, 2, 40, 40), Source = new Rect(0, 0, 8, 8), Tint = White });
            s.Add(new PolySprite { Texture = picture, Bounds = new Rect(46, 2, 24, 24), Source = new Rect(0, 0, 8, 8), Tint = White, Nearest = 1 });
            s.Add(new PolySprite { Texture = picture, Bounds = new Rect(46.5f, 30.25f, 40, 30), Source = new Rect(2, 2, 4, 4), Tint = new Color(1, 0.5f, 1, 0.8f), CornerRadii = new CornerRadii(8) });
            s.Add(new PolySprite { Texture = picture, Bounds = new Rect(74, 4, 6, 6), Source = new Rect(0, 0, 8, 8), Tint = White });
            return s;
        });
    }

    internal static IEnumerable<Case> Shadows()
    {
        yield return new("drop, inset and sharp shadows", "shadow", 120, 90, White, _ =>
        {
            var s = new Scene();
            s.Add(new ShadowPrimitive
            {
                Bounds = new Rect(20, 20, 40, 30),
                CornerRadii = new CornerRadii(8),
                ShapeBounds = new Rect(22, 24, 40, 30),
                ShapeRadii = new CornerRadii(8),
                Color = new Color(0, 0, 0, 0.5f),
                Sigma = 4,
            });
            s.Add(new ShadowPrimitive
            {
                Inset = 1,
                Bounds = new Rect(70, 10, 40, 40),
                CornerRadii = new CornerRadii(6),
                ShapeBounds = new Rect(73, 13, 34, 34),
                ShapeRadii = new CornerRadii(3),
                Color = new Color(0.2f, 0, 0.4f, 0.6f),
                Sigma = 3,
            });
            s.Add(new ShadowPrimitive
            {
                Bounds = new Rect(20, 62, 40, 20),
                ShapeBounds = new Rect(23, 65, 40, 20),
                Color = new Color(0, 0, 0, 0.4f),
                Sigma = 0,
            });
            return s;
        });
        yield return new("scale 2 elevation shadow", "shadow", 160, 120, new Color(0.95f, 0.95f, 0.95f, 1), _ =>
        {
            var s = new Scene();
            s.Add(new ShadowPrimitive
            {
                Bounds = new Rect(30, 30, 100, 60),
                CornerRadii = new CornerRadii(16),
                ShapeBounds = new Rect(30, 34, 100, 60),
                ShapeRadii = new CornerRadii(16),
                Color = new Color(0, 0, 0, 0.28f),
                Sigma = 10.7f,
            });
            s.Add(Quad(30, 30, 100, 60, White) with { CornerRadii = new CornerRadii(16) });
            return s;
        });
        yield return new("small blur at rounded corners", "shadow", 80, 80, new Color(0.953f, 0.953f, 0.953f, 1), _ =>
        {
            var s = new Scene();
            s.Add(new ShadowPrimitive
            {
                Bounds = new Rect(8, 8, 64, 64),
                CornerRadii = new CornerRadii(8),
                ShapeBounds = new Rect(8, 10, 64, 64),
                ShapeRadii = new CornerRadii(8),
                Color = new Color(0, 0, 0, 0.14f),
                Sigma = 1,
            });
            return s;
        });
    }

    internal static IEnumerable<Case> Underlines()
    {
        yield return new("straight and wavy underlines", "underline", 120, 40, White, _ =>
        {
            var s = new Scene();
            s.Add(new Underline { Bounds = new Rect(4, 6, 100, 2), Color = Black, Thickness = 2 });
            s.Add(new Underline { Bounds = new Rect(4, 14, 110, 8), Color = Red, Thickness = 1.5f, Amplitude = 2, Wavelength = 8, Wavy = 1 });
            s.Add(new Underline { Bounds = new Rect(4, 26, 110, 12), Color = new Color(0, 0, 1, 0.7f), Thickness = 3, Amplitude = 3, Wavelength = 14, Wavy = 1 });
            return s;
        });
    }

    /// <summary>
    /// Every kind drawn through a clip entry's transform, as a subtree whose scale animates is: scaled by 11/8 and moved by a
    /// fraction of a pixel, inside a rounded clip given in the target's pixels.
    /// </summary>
    internal static IEnumerable<Case> Transforms()
    {
        yield return new("every kind scaled and moved by a clip entry's transform", "transform", 160, 120, White, r =>
        {
            TextureId mask = Mask(r, 16, 12);
            TextureId picture = Picture(r, 8, 8);
            var s = new Scene();
            var transform = new DrawTransform(1.375f, 3.25f, 2.5f);
            uint plain = s.AddClip(new ClipRect { Bounds = new Rect(-1e9f, -1e9f, 2e9f, 2e9f), Transform = transform });
            uint rounded = s.AddClip(new ClipRect { Bounds = new Rect(4, 60, 150, 56), CornerRadii = new CornerRadii(14), Transform = transform });
            s.Add(new ShadowPrimitive
            {
                Bounds = new Rect(8, 8, 40, 26),
                CornerRadii = new CornerRadii(6),
                ShapeBounds = new Rect(9, 11, 40, 26),
                ShapeRadii = new CornerRadii(6),
                Color = new Color(0, 0, 0, 0.5f),
                Sigma = 3,
                Clip = plain,
            });
            s.Add(Quad(8, 8, 40, 26, new Color(0.9f, 0.9f, 0.2f, 1), plain) with { BorderColor = Blue, BorderWidths = new Edges(1, 2, 1, 2), CornerRadii = new CornerRadii(6) });
            s.Add(new MonoSprite { Texture = mask, Bounds = new Rect(60, 8, 16, 12), Source = new Rect(0, 0, 16, 12), Color = new Color(0.1f, 0.2f, 0.7f, 1), Clip = plain });
            s.Add(new PolySprite { Texture = picture, Bounds = new Rect(82, 6, 24, 24), Source = new Rect(0, 0, 8, 8), Tint = White, CornerRadii = new CornerRadii(5), Clip = plain });
            s.Add(new Underline { Bounds = new Rect(8, 38, 90, 6), Color = Red, Thickness = 1.5f, Amplitude = 2, Wavelength = 8, Wavy = 1, Clip = plain });
            s.Add(Quad(0, 40, 120, 50, new Color(0.2f, 0.6f, 0.9f, 0.8f), rounded));
            s.Add(new MonoSprite { Texture = mask, Bounds = new Rect(10, 46, 32, 24), Source = new Rect(0, 0, 16, 12), Color = Black, Clip = rounded });
            return s;
        });
    }

    /// <summary>
    /// Paths: a star by each fill rule, a circle, thin slivers, pieces at alphas over each other, a rounded clip, a
    /// translucent colour and a clip entry's transform.
    /// </summary>
    internal static IEnumerable<Case> Paths()
    {
        yield return new("stars, a circle, slivers and pieces", "path", 160, 120, White, _ =>
        {
            var s = new Scene();
            Point[] star = Star(30, 30, 24);
            AddPath(s, Red, 0, (star, false, 1));
            AddPath(s, Blue, 0, (Offset(star, 50, 0), true, 1));
            AddPath(s, new Color(0.1f, 0.6f, 0.2f, 1), 0, (Polygon(130, 30, 22.3f, 64), false, 1));
            AddPath(s, Black, 0, ([new Point(5, 70), new Point(150, 72), new Point(150, 72.6f)], false, 1),
                ([new Point(10.25f, 80), new Point(11.1f, 80), new Point(60, 115)], false, 1));
            uint rounded = s.AddClip(new ClipRect { Bounds = new Rect(70, 62, 80, 52), CornerRadii = new CornerRadii(12) });
            AddPath(s, new Color(0.8f, 0.3f, 0.1f, 0.7f), rounded, (Polygon(105.5f, 90.25f, 30, 7), false, 1),
                (Offset(Polygon(105.5f, 90.25f, 18, 5), 8, 4), false, 0.5f));
            return s;
        });

        yield return new("paths scaled and moved by a clip entry's transform", "path", 160, 120, White, _ =>
        {
            var s = new Scene();
            var transform = new DrawTransform(1.375f, 3.25f, 2.5f);
            uint plain = s.AddClip(new ClipRect { Bounds = new Rect(-1e9f, -1e9f, 2e9f, 2e9f), Transform = transform });
            uint rounded = s.AddClip(new ClipRect { Bounds = new Rect(4, 50, 150, 64), CornerRadii = new CornerRadii(14), Transform = transform });
            AddPath(s, new Color(0.2f, 0.3f, 0.8f, 1), plain, (Star(25, 22, 18), false, 1));
            AddPath(s, Red, rounded, (Polygon(60, 55, 30, 48), true, 1), (Polygon(60, 55, 15, 48), false, 1));
            return s;
        });
    }

    private static void AddPath(Scene scene, Color color, uint clip, params (Point[] Fan, bool EvenOdd, float Alpha)[] pieces)
    {
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach ((Point[] fan, _, _) in pieces)
        {
            foreach (Point p in fan)
            {
                minX = MathF.Min(minX, p.X);
                minY = MathF.Min(minY, p.Y);
                maxX = MathF.Max(maxX, p.X);
                maxY = MathF.Max(maxY, p.Y);
            }
        }

        var triangles = new List<Point>();
        var parts = new List<PathPiece>();
        foreach ((Point[] fan, bool evenOdd, float alpha) in pieces)
        {
            int start = triangles.Count;
            for (int i = 1; i + 1 < fan.Length; i++)
            {
                triangles.Add(new Point(fan[0].X - minX, fan[0].Y - minY));
                triangles.Add(new Point(fan[i].X - minX, fan[i].Y - minY));
                triangles.Add(new Point(fan[i + 1].X - minX, fan[i + 1].Y - minY));
            }

            parts.Add(new PathPiece((uint)(triangles.Count - start), evenOdd, alpha));
        }

        scene.Add(new PathFill { Bounds = new Rect(minX, minY, maxX - minX, maxY - minY), Color = color, Clip = clip },
            parts.ToArray(), triangles.ToArray());
    }

    /// <summary>A five-pointed star drawn in one stroke, which crosses itself: its centre is filled by the non-zero rule only.</summary>
    private static Point[] Star(float cx, float cy, float r)
    {
        var points = new Point[5];
        for (int i = 0; i < 5; i++)
        {
            double a = -Math.PI / 2 + i * 4 * Math.PI / 5;
            points[i] = new Point(cx + r * (float)Math.Cos(a), cy + r * (float)Math.Sin(a));
        }

        return points;
    }

    private static Point[] Polygon(float cx, float cy, float r, int sides)
    {
        var points = new Point[sides];
        for (int i = 0; i < sides; i++)
        {
            double a = i * 2 * Math.PI / sides;
            points[i] = new Point(cx + r * (float)Math.Cos(a), cy + r * (float)Math.Sin(a));
        }

        return points;
    }

    private static Point[] Offset(Point[] points, float dx, float dy)
    {
        var moved = new Point[points.Length];
        for (int i = 0; i < points.Length; i++)
            moved[i] = new Point(points[i].X + dx, points[i].Y + dy);
        return moved;
    }

    internal static IEnumerable<Case> Layers()
    {
        yield return new("group opacity", "layer", 100, 100, White, _ =>
        {
            var s = new Scene();
            s.Add(Quad(0, 0, 100, 100, White));
            s.PushLayer(new LayerOptions { Opacity = 0.5f });
            s.Add(Quad(10, 10, 40, 40, Red));
            s.Add(Quad(30, 30, 40, 40, Blue));
            s.PopLayer();
            return s;
        });
        yield return new("rounded layer and nesting", "layer", 100, 80, White, _ =>
        {
            var s = new Scene();
            s.PushLayer(new LayerOptions { Opacity = 1, HasShape = true, Shape = new ClipRect { Bounds = new Rect(10, 10, 40, 40), CornerRadii = new CornerRadii(10) } });
            s.Add(Quad(0, 0, 80, 80, Red));
            s.PopLayer();
            s.PushLayer(new LayerOptions { Opacity = 0.5f });
            s.Add(Quad(55, 5, 20, 20, Green));
            s.PushLayer(new LayerOptions { Opacity = 0.5f, HasShape = true, Shape = new ClipRect { Bounds = new Rect(60, 30, 30, 40), CornerRadii = new CornerRadii(5) } });
            s.Add(Quad(58, 28, 40, 50, Blue));
            s.PopLayer();
            s.PopLayer();
            return s;
        });
    }

    internal static IEnumerable<Case> Backdrops()
    {
        foreach (float sigma in new[] { 4f, 12f, 40f })
        {
            yield return new("backdrop blur sigma " + sigma.ToString(System.Globalization.CultureInfo.InvariantCulture), "backdrop", 160, 120, White, _ =>
            {
                var s = new Scene();
                for (int i = 0; i < 8; i++)
                    s.Add(Quad(i * 20, 0, 10, 120, i % 2 == 0 ? Red : Blue));
                s.PushLayer(new LayerOptions
                {
                    Opacity = 1,
                    BackdropSigma = sigma,
                    HasShape = true,
                    Shape = new ClipRect { Bounds = new Rect(30, 20, 100, 70), CornerRadii = new CornerRadii(12) },
                });
                s.Add(Quad(30, 20, 100, 70, new Color(1, 1, 1, 0.3f)) with { CornerRadii = new CornerRadii(12) });
                s.PopLayer();
                return s;
            });
        }
    }

    /// <summary>A frame like the counter's: a window background, text-like masks, two rounded bordered buttons.</summary>
    internal static Case CounterLike(int scale) => new("counter-like frame at scale " + scale.ToString(System.Globalization.CultureInfo.InvariantCulture), "frame", 640 * scale, 480 * scale,
        new Color(0.953f, 0.953f, 0.953f, 1), r =>
        {
            float k = scale;
            TextureId mask = Mask(r, 12, 16);
            var s = new Scene();
            for (int i = 0; i < 15; i++)
            {
                s.Add(new MonoSprite
                {
                    Texture = mask,
                    Bounds = new Rect((16 + i * 12) * k, 16 * k, 12 * k, 16 * k),
                    Source = new Rect(0, 0, 12, 16),
                    Color = new Color(0, 0, 0, 0.9f),
                });
            }

            for (int b = 0; b < 2; b++)
            {
                float x = (16 + b * 40) * k;
                s.Add(new ShadowPrimitive
                {
                    Bounds = new Rect(x, 52 * k, 32 * k, 32 * k),
                    CornerRadii = new CornerRadii(4 * k),
                    ShapeBounds = new Rect(x, 53 * k, 32 * k, 32 * k),
                    ShapeRadii = new CornerRadii(4 * k),
                    Color = new Color(0, 0, 0, 0.14f),
                    Sigma = 0.5f * k,
                });
                s.Add(Quad(x, 52 * k, 32 * k, 32 * k, new Color(1, 1, 1, 0.7f)) with
                {
                    BorderColor = new Color(0, 0, 0, 0.06f),
                    BorderWidths = new Edges(k, k, k, k),
                    CornerRadii = new CornerRadii(4 * k),
                });
                s.Add(new MonoSprite { Texture = mask, Bounds = new Rect(x + 10 * k, 60 * k, 12 * k, 16 * k), Source = new Rect(0, 0, 12, 16), Color = Black });
            }

            return s;
        });
}
