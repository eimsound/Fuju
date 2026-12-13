using Fuju.Graphics;

namespace Fuju.TestSupport;

/// <summary>
/// Checks of a renderer's drawing through transforms of any affine kind (<see cref="DrawTransform"/>) and of clips in
/// their own frames (<see cref="ClipRect.Frame"/>, <see cref="ClipRect.Outer"/>), read back from the renderer itself:
/// against the same geometry transformed on the CPU and drawn by the same renderer where the map keeps rectangles
/// axis-aligned, and against the coverage of the transformed shape where it does not. Each renderer's suite runs them
/// with its own renderer; none compares two renderers.
/// </summary>
internal static class TransformChecks
{
    private const int Size = 64;

    // Quarter turns, mirrors and a transposition, each about the target's centre.
    private static readonly DrawTransform[] Rectilinear =
    [
        new(0, 1, -1, 0, Size, 0),
        new(-1, 0, 0, -1, Size, Size),
        new(0, -1, 1, 0, 0, Size),
        new(-1, 0, 0, 1, Size, 0),
        new(1, 0, 0, -1, 0, Size),
        new(0, 1, 1, 0, 0, 0),
    ];

    public static void QuarterTurnsAndMirrorsDrawExactlyWhatTheGeometryTransformedOnTheCpuDraws(Func<IRenderer> create)
    {
        // A rounded quad with a border of four widths, a glyph-like mask, an image with rounded corners and a line: none
        // symmetric, so that a corner, side or texel put in the wrong place shows.
        byte[] mask = Texels(7, 5, 1, (x, y, _) => (byte)((x * 37 + y * 53) % 256));
        byte[] image = Texels(6, 9, 4, (x, y, c) => c == 3 ? (byte)255 : (byte)((x * 41 + y * 23 + c * 70) % 256));
        foreach (DrawTransform map in Rectilinear)
        {
            using IRenderer renderer = create();
            TextureId maskTexture = Upload(renderer, mask, 7, 5, TextureFormat.Alpha8);
            TextureId imageTexture = Upload(renderer, image, 6, 9, TextureFormat.Rgba8Premultiplied);
            var through = new Scene();
            uint clip = through.AddClip(new ClipRect { Bounds = new Rect(-1e9f, -1e9f, 2e9f, 2e9f), Transform = map });
            through.Add(new Quad
            {
                Clip = clip, Bounds = new Rect(6, 4, 30, 22), Background = Color.Rgb(30, 160, 90), BorderColor = Color.Rgb(240, 200, 20),
                BorderWidths = new Edges(1, 2, 3, 4), CornerRadii = new CornerRadii(0, 4, 9, 2),
            });
            through.Add(new MonoSprite { Clip = clip, Texture = maskTexture, Bounds = new Rect(40, 6, 7, 5), Source = new Rect(0, 0, 7, 5), Color = Color.Rgb(200, 40, 220) });
            through.Add(new PolySprite
            {
                Clip = clip, Texture = imageTexture, Bounds = new Rect(44, 30, 6, 9), Source = new Rect(0, 0, 6, 9),
                CornerRadii = new CornerRadii(3, 0, 0, 1), Tint = Color.White,
            });
            through.Add(new Underline { Clip = clip, Bounds = new Rect(8, 40, 25, 2), Color = Color.Rgb(10, 20, 250), Thickness = 2 });
            through.Finish();

            // The same, transformed on the CPU: bounds mapped, corners and sides moved where they land, texels turned.
            TextureId turnedMask = Upload(renderer, Turned(mask, 7, 5, 1, map, out int mw, out int mh), mw, mh, TextureFormat.Alpha8);
            TextureId turnedImage = Upload(renderer, Turned(image, 6, 9, 4, map, out int iw, out int ih), iw, ih, TextureFormat.Rgba8Premultiplied);
            var cpu = new Scene();
            cpu.Add(new Quad
            {
                Bounds = map.Map(new Rect(6, 4, 30, 22)), Background = Color.Rgb(30, 160, 90), BorderColor = Color.Rgb(240, 200, 20),
                BorderWidths = MapSides(new Edges(1, 2, 3, 4), map), CornerRadii = MapRadii(new CornerRadii(0, 4, 9, 2), map),
            });
            cpu.Add(new MonoSprite { Texture = turnedMask, Bounds = map.Map(new Rect(40, 6, 7, 5)), Source = new Rect(0, 0, mw, mh), Color = Color.Rgb(200, 40, 220) });
            cpu.Add(new PolySprite
            {
                Texture = turnedImage, Bounds = map.Map(new Rect(44, 30, 6, 9)), Source = new Rect(0, 0, iw, ih),
                CornerRadii = MapRadii(new CornerRadii(3, 0, 0, 1), map), Tint = Color.White,
            });
            cpu.Add(new Underline { Bounds = map.Map(new Rect(8, 40, 25, 2)), Color = Color.Rgb(10, 20, 250), Thickness = 2 });
            cpu.Finish();

            byte[] expected = Render(renderer, cpu);
            byte[] actual = Render(renderer, through);
            for (int i = 0; i < expected.Length; i++)
            {
                if (expected[i] != actual[i])
                    Assert.Fail($"map ({map.M11}, {map.M12}, {map.M21}, {map.M22}): pixel ({i / 4 % Size}, {i / 4 / Size}) channel {i % 4} is {actual[i]}, the CPU's geometry gives {expected[i]}");
            }
        }
    }

    public static void ATurnedSkewedOrUnevenlyScaledShapeCoversWhatItsGeometryCovers(Func<IRenderer> create)
    {
        AffineTransform[] maps =
        [
            AffineTransform.CreateRotationDegrees(30, new Point(32, 32)),
            AffineTransform.CreateScale(1.6f, 0.55f, new Point(32, 32)) * AffineTransform.CreateRotationDegrees(-20, new Point(32, 32)),
            AffineTransform.CreateSkew(0.45f, 0, new Point(32, 32)),
        ];
        var bounds = new Rect(14, 18, 36, 26);
        var radii = new CornerRadii(8, 2, 0, 12);
        foreach (AffineTransform map in maps)
        {
            using IRenderer renderer = create();
            var scene = new Scene();
            uint clip = scene.AddClip(new ClipRect { Bounds = new Rect(-1e9f, -1e9f, 2e9f, 2e9f), Transform = new DrawTransform(map) });
            scene.Add(new Quad { Clip = clip, Bounds = bounds, Background = Color.White, CornerRadii = radii });
            scene.Finish();
            byte[] pixels = Render(renderer, scene, Color.Transparent);

            Assert.IsTrue(map.TryInvert(out AffineTransform inverse));
            AssertCoverage(pixels, (x, y) =>
            {
                Point p = inverse.Map(new Point(x, y));
                return InsideRoundedRect(p.X, p.Y, bounds, radii);
            }, $"map ({map.M11}, {map.M12}, {map.M21}, {map.M22})", map.Map(new Point(bounds.Right, bounds.Bottom)));
        }
    }

    public static void ClipsInDifferentFramesConfineWhatTheyHoldTogether(Func<IRenderer> create)
    {
        // A rounded clip of the target's, and inside it a clip pushed under a turn: the second keeps its frame and chains
        // to the first, and a quad under both is cut by both shapes.
        AffineTransform turn = AffineTransform.CreateRotationDegrees(35, new Point(32, 32));
        Assert.IsTrue(turn.TryInvert(out AffineTransform inverse));
        var outer = new Rect(6, 6, 52, 40);
        var outerRadii = new CornerRadii(14);
        var inner = new Rect(12, 20, 40, 24);
        using IRenderer renderer = create();
        var scene = new Scene();
        uint first = scene.AddClip(new ClipRect { Bounds = outer, CornerRadii = outerRadii });
        uint second = scene.AddClip(new ClipRect
        {
            Bounds = turn.MapBounds(inner).Intersect(outer),
            Shape = inner,
            Frame = new DrawTransform(inverse),
            Outer = first,
        });
        scene.Add(new Quad { Clip = second, Bounds = new Rect(0, 0, Size, Size), Background = Color.White });
        scene.Finish();
        byte[] pixels = Render(renderer, scene, Color.Transparent);
        AssertCoverage(pixels, (x, y) =>
        {
            Point p = inverse.Map(new Point(x, y));
            return InsideRoundedRect(x, y, outer, outerRadii) && InsideRoundedRect(p.X, p.Y, inner, default);
        }, "chained clips", turn.Map(new Point(inner.X, inner.Y)), turn.Map(new Point(inner.Right, inner.Y)),
            turn.Map(new Point(inner.X, inner.Bottom)), turn.Map(new Point(inner.Right, inner.Bottom)));
    }

    // ---- Helpers

    /// <summary>
    /// Asserts each pixel's alpha against the share of a 16 × 16 grid of points in it that <paramref name="inside"/> holds,
    /// within 0.1: a coverage ramp one pixel wide across an edge against the area it cuts off. Within a pixel and a half of
    /// a sharp corner (<paramref name="corners"/>) the ramp of the nearer edge stands for an area two edges cut, and 0.3 is
    /// allowed.
    /// </summary>
    public static void AssertCoverage(byte[] pixels, Func<float, float, bool> inside, string what, params Point[] corners)
    {
        int covered = 0;
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                int hits = 0;
                for (int j = 0; j < 16; j++)
                {
                    for (int i = 0; i < 16; i++)
                    {
                        if (inside(x + (i + 0.5f) / 16, y + (j + 0.5f) / 16))
                            hits++;
                    }
                }

                float expected = hits / 256f;
                float actual = pixels[(y * Size + x) * 4 + 3] / 255f;
                float tolerance = 0.1f;
                foreach (Point c in corners)
                {
                    if (MathF.Abs(c.X - (x + 0.5f)) < 1.5f && MathF.Abs(c.Y - (y + 0.5f)) < 1.5f)
                        tolerance = 0.3f;
                }

                if (MathF.Abs(expected - actual) > tolerance)
                    Assert.Fail($"{what}: pixel ({x}, {y}) has coverage {actual:F3}, its geometry {expected:F3}");
                if (actual > 0)
                    covered++;
            }
        }

        Assert.IsGreaterThan(50, covered, what + ": something is drawn");
    }

    public static bool InsideRoundedRect(float x, float y, Rect r, CornerRadii radii)
    {
        if (x < r.X || y < r.Y || x > r.Right || y > r.Bottom)
            return false;
        bool left = x < r.X + r.Width / 2, top = y < r.Y + r.Height / 2;
        float radius = top ? (left ? radii.TopLeft : radii.TopRight) : (left ? radii.BottomLeft : radii.BottomRight);
        float cx = left ? r.X + radius : r.Right - radius, cy = top ? r.Y + radius : r.Bottom - radius;
        bool inCorner = (left ? x < cx : x > cx) && (top ? y < cy : y > cy);
        return !inCorner || (x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius;
    }

    private static byte[] Texels(int width, int height, int channels, Func<int, int, int, byte> value)
    {
        byte[] data = new byte[width * height * channels];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                for (int c = 0; c < channels; c++)
                    data[(y * width + x) * channels + c] = value(x, y, c);
            }
        }

        if (channels == 4)
        {
            for (int i = 0; i < data.Length; i += 4)
            {
                for (int c = 0; c < 3; c++)
                    data[i + c] = (byte)(data[i + c] * data[i + 3] / 255);
            }
        }

        return data;
    }

    /// <summary>A texture's texels where a map keeping rectangles axis-aligned puts them.</summary>
    private static byte[] Turned(byte[] data, int width, int height, int channels, in DrawTransform map, out int turnedWidth, out int turnedHeight)
    {
        var linear = new DrawTransform(map.M11, map.M12, map.M21, map.M22, 0, 0);
        Rect box = linear.Map(new Rect(0, 0, width, height));
        turnedWidth = (int)box.Width;
        turnedHeight = (int)box.Height;
        byte[] turned = new byte[data.Length];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Point p = linear.Map(new Point(x + 0.5f, y + 0.5f));
                int tx = (int)MathF.Floor(p.X - box.X), ty = (int)MathF.Floor(p.Y - box.Y);
                Array.Copy(data, (y * width + x) * channels, turned, (ty * turnedWidth + tx) * channels, channels);
            }
        }

        return turned;
    }

    /// <summary>The widths of a rectangle's sides, each moved to the side it lands on.</summary>
    private static Edges MapSides(Edges e, in DrawTransform map)
    {
        Span<float> mapped = stackalloc float[4];
        Side(-1, 0, e.Left, map, mapped);
        Side(0, -1, e.Top, map, mapped);
        Side(1, 0, e.Right, map, mapped);
        Side(0, 1, e.Bottom, map, mapped);
        return new Edges(mapped[0], mapped[1], mapped[2], mapped[3]);

        static void Side(float x, float y, float width, in DrawTransform t, Span<float> mapped)
        {
            float mx = t.M11 * x + t.M21 * y, my = t.M12 * x + t.M22 * y;
            int at = mx < 0 ? 0 : my < 0 ? 1 : mx > 0 ? 2 : 3;
            mapped[at] = width;
        }
    }

    private static TextureId Upload(IRenderer renderer, byte[] data, int width, int height, TextureFormat format)
    {
        TextureId id = renderer.CreateTexture(new PixelSize(width, height), format);
        renderer.UpdateTexture(id, 0, 0, width, height, data);
        return id;
    }

    public static byte[] Render(IRenderer renderer, Scene scene, Color? clear = null)
    {
        byte[] pixels = new byte[Size * Size * 4];
        renderer.RenderToPixels(scene, new PixelSize(Size, Size), clear ?? Color.Rgb(12, 12, 40), pixels);
        return pixels;
    }

    /// <summary>Corner radii moved to the corners a map keeping rectangles axis-aligned and circles round puts them at.</summary>
    private static CornerRadii MapRadii(CornerRadii radii, in DrawTransform t)
    {
        float s = MathF.Sqrt(MathF.Abs(t.M11 * t.M22 - t.M12 * t.M21));
        Span<float> mapped = stackalloc float[4];
        Corner(-1, -1, radii.TopLeft, t, s, mapped);
        Corner(1, -1, radii.TopRight, t, s, mapped);
        Corner(1, 1, radii.BottomRight, t, s, mapped);
        Corner(-1, 1, radii.BottomLeft, t, s, mapped);
        return new CornerRadii(mapped[0], mapped[1], mapped[2], mapped[3]);

        static void Corner(float x, float y, float r, in DrawTransform t, float s, Span<float> mapped)
        {
            float mx = t.M11 * x + t.M21 * y, my = t.M12 * x + t.M22 * y;
            mapped[my < 0 ? (mx < 0 ? 0 : 1) : (mx < 0 ? 3 : 2)] = r * s;
        }
    }
}
