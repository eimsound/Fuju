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

    // Quarter turns, mirrors and a transposition, each about the target's centre. Made at each call: under Native AOT on
    // arm64 a preinitialised static array of them is read through an address that is not relocated, and crashes.
    private static DrawTransform[] Rectilinear() =>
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
        foreach (DrawTransform map in Rectilinear())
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

    public static void WhatAQuarterTurnOrMirrorDrawsIsWhatItDrawsTurnedOrMirrored(Func<IRenderer> create)
    {
        // Every kind of primitive, among them those whose shading is not the same along x and y (a blurred shadow, a wavy
        // line), drawn once as it is and once through each map; a map that keeps rectangles axis-aligned and is centred on
        // the target puts pixel centres on pixel centres, so each pixel drawn through it must be the pixel it came from.
        // The two draws take different paths through the renderer (mapped and shaded in the target's pixels, or shaded in
        // the primitives' own coordinates), so a difference of one in a channel, from the precision of interpolated
        // coordinates, is allowed and nothing more.
        byte[] mask = Texels(7, 5, 1, (x, y, _) => (byte)((x * 37 + y * 53) % 256));
        byte[] image = Texels(6, 9, 4, (x, y, c) => c == 3 ? (byte)255 : (byte)((x * 41 + y * 23 + c * 70) % 256));
        using IRenderer renderer = create();
        TextureId maskTexture = Upload(renderer, mask, 7, 5, TextureFormat.Alpha8);
        TextureId imageTexture = Upload(renderer, image, 6, 9, TextureFormat.Rgba8Premultiplied);
        byte[] plain = Render(renderer, Build(0));
        foreach (DrawTransform map in Rectilinear())
        {
            var scene = new Scene();
            byte[] actual = Render(renderer, Build(scene.AddClip(new ClipRect { Bounds = new Rect(-1e9f, -1e9f, 2e9f, 2e9f), Transform = map }), scene));
            DrawTransform inverse = map.Inverse();
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    Point from = inverse.Map(new Point(x + 0.5f, y + 0.5f));
                    int i = (y * Size + x) * 4, j = ((int)from.Y * Size + (int)from.X) * 4;
                    for (int c = 0; c < 4; c++)
                    {
                        if (Math.Abs(actual[i + c] - plain[j + c]) > 1)
                            Assert.Fail($"map ({map.M11}, {map.M12}, {map.M21}, {map.M22}): pixel ({x}, {y}) channel {c} is {actual[i + c]}, the pixel it comes from ({(int)from.X}, {(int)from.Y}) is {plain[j + c]}");
                    }
                }
            }
        }

        Scene Build(uint clip, Scene? scene = null)
        {
            scene ??= new Scene();
            scene.Add(new ShadowPrimitive
            {
                Clip = clip, Bounds = new Rect(2, 2, 40, 30), ShapeBounds = new Rect(8, 7, 26, 15), CornerRadii = new CornerRadii(2, 5, 0, 9),
                ShapeRadii = new CornerRadii(6, 0, 3, 1), Color = Color.Rgb(0, 0, 0).WithAlpha(0.8f), Sigma = 2.5f,
            });
            scene.Add(new ShadowPrimitive
            {
                Clip = clip, Inset = 1, Bounds = new Rect(36, 34, 24, 26), ShapeBounds = new Rect(40, 39, 15, 14), CornerRadii = new CornerRadii(7, 0, 2, 4),
                ShapeRadii = new CornerRadii(3, 1, 0, 5), Color = Color.Rgb(200, 30, 30), Sigma = 1.75f,
            });
            // No edge of the quad, outer or inner, lies on a pixel's centre: where an inner edge meets a rounded corner,
            // shading switches between the straight border and the corner's, and the two draws' coordinates may differ
            // there by the last bit.
            scene.Add(new Quad
            {
                Clip = clip, Bounds = new Rect(6.25f, 40.3f, 21.5f, 17.05f), Background = Color.Rgb(30, 160, 90), BorderColor = Color.Rgb(240, 200, 20),
                BorderWidths = new Edges(1.5f, 2, 0.5f, 3), CornerRadii = new CornerRadii(0, 4.5f, 7, 2),
            });
            scene.Add(new MonoSprite { Clip = clip, Texture = maskTexture, Bounds = new Rect(44, 4, 7, 5), Source = new Rect(0, 0, 7, 5), Color = Color.Rgb(200, 40, 220) });
            scene.Add(new PolySprite
            {
                Clip = clip, Texture = imageTexture, Bounds = new Rect(52, 12, 6, 9), Source = new Rect(0, 0, 6, 9),
                CornerRadii = new CornerRadii(3, 0, 0, 1), Tint = Color.White,
            });
            scene.Add(new Underline { Clip = clip, Bounds = new Rect(4, 24, 29, 2), Color = Color.Rgb(10, 20, 250), Thickness = 2 });
            scene.Add(new Underline
            {
                Clip = clip, Wavy = 1, Bounds = new Rect(30, 26, 30, 7), Color = Color.Rgb(250, 120, 10), Thickness = 1.25f, Amplitude = 2, Wavelength = 6.5f,
            });
            scene.Finish();
            return scene;
        }
    }

    public static void TurnedSpritesSampleTheirTexelsWhereTheTurnPutsThem(Func<IRenderer> create)
    {
        // A mask and an image under a turn: their edges cover what the turned rectangle covers, and inside, every pixel is
        // the texture sampled bilinearly at the point of the sprite it shows (to within the 8-bit weights of a GPU's
        // filtering).
        AffineTransform turn = AffineTransform.CreateRotationDegrees(30, new Point(32, 32));
        Assert.IsTrue(turn.TryInvert(out AffineTransform inverse));
        var bounds = new Rect(14, 20, 36, 24);
        var radii = new CornerRadii(6, 0, 9, 3);
        byte[] mask = Texels(6, 4, 1, (x, y, _) => (byte)(80 + (x * 29 + y * 61) % 176));
        byte[] image = Texels(6, 4, 4, (x, y, c) => c == 3 ? (byte)255 : (byte)((x * 41 + y * 67 + c * 70) % 256));
        foreach (bool poly in new[] { false, true })
        {
            using IRenderer renderer = create();
            var scene = new Scene();
            uint clip = scene.AddClip(new ClipRect { Bounds = new Rect(-1e9f, -1e9f, 2e9f, 2e9f), Transform = new DrawTransform(turn) });
            if (poly)
            {
                TextureId texture = Upload(renderer, image, 6, 4, TextureFormat.Rgba8Premultiplied);
                scene.Add(new PolySprite { Clip = clip, Texture = texture, Bounds = bounds, Source = new Rect(0, 0, 6, 4), CornerRadii = radii, Tint = Color.White });
            }
            else
            {
                TextureId texture = Upload(renderer, mask, 6, 4, TextureFormat.Alpha8);
                scene.Add(new MonoSprite { Clip = clip, Texture = texture, Bounds = bounds, Source = new Rect(0, 0, 6, 4), Color = Color.White });
            }

            scene.Finish();
            byte[] pixels = Render(renderer, scene, Color.Transparent);
            string what = poly ? "turned image" : "turned mask";
            CornerRadii shapeRadii = poly ? radii : default;
            int inside = 0;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    Point p = inverse.Map(new Point(x + 0.5f, y + 0.5f));
                    if (!InsideRoundedRect(p.X - 2, p.Y - 2, bounds, shapeRadii) || !InsideRoundedRect(p.X + 2, p.Y + 2, bounds, shapeRadii) ||
                        !InsideRoundedRect(p.X - 2, p.Y + 2, bounds, shapeRadii) || !InsideRoundedRect(p.X + 2, p.Y - 2, bounds, shapeRadii))
                        continue;
                    inside++;
                    float tx = (p.X - bounds.X) * 6 / bounds.Width, ty = (p.Y - bounds.Y) * 4 / bounds.Height;
                    int i = (y * Size + x) * 4;
                    for (int c = poly ? 0 : 3; c < 4; c++)
                    {
                        float expected = poly ? Bilinear(image, 6, 4, 4, c, tx, ty) : Bilinear(mask, 6, 4, 1, 0, tx, ty);
                        if (MathF.Abs(pixels[i + c] - expected) > 3)
                            Assert.Fail($"{what}: pixel ({x}, {y}) channel {c} is {pixels[i + c]}, the texture at ({tx:F2}, {ty:F2}) is {expected:F1}");
                    }
                }
            }

            Assert.IsGreaterThan(300, inside, what + ": pixels inside");
            byte[] alphaOnly = poly ? pixels : WithOpaqueMask(pixels);
            AssertCoverage(alphaOnly, (x, y) =>
            {
                Point q = inverse.Map(new Point(x, y));
                return InsideRoundedRect(q.X, q.Y, bounds, shapeRadii);
            }, what, turn.Map(new Point(bounds.Right, bounds.Y)), turn.Map(new Point(bounds.X, bounds.Y)),
                turn.Map(new Point(bounds.X, bounds.Bottom)), turn.Map(new Point(bounds.Right, bounds.Bottom)));
        }

        // The mask's own texels vary its alpha; its edge is checked against a pixel's alpha divided by the texture's.
        byte[] WithOpaqueMask(byte[] pixels)
        {
            byte[] result = (byte[])pixels.Clone();
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    Point p = inverse.Map(new Point(x + 0.5f, y + 0.5f));
                    float tx = (p.X - bounds.X) * 6 / bounds.Width, ty = (p.Y - bounds.Y) * 4 / bounds.Height;
                    float texel = Bilinear(mask, 6, 4, 1, 0, tx, ty);
                    int i = (y * Size + x) * 4 + 3;
                    result[i] = (byte)Math.Clamp(MathF.Round(pixels[i] * 255f / texel), 0, 255);
                }
            }

            return result;
        }
    }

    public static void APathAndALayerUnderATurnAreDrawnTurnedAndClippedByClipsInTwoFrames(Func<IRenderer> create)
    {
        AffineTransform turn = AffineTransform.CreateRotationDegrees(-28, new Point(32, 32));
        Assert.IsTrue(turn.TryInvert(out AffineTransform inverse));
        var targetClip = new Rect(4, 8, 56, 50);
        var targetRadii = new CornerRadii(12);
        var ownClip = new Rect(10, 14, 44, 30);

        // A triangle path, its points in its own coordinates, under the turn, clipped by a rounded clip of the target's
        // and a clip of its own frame chained to it. Paths are covered at four samples a pixel, so a pixel an edge crosses
        // may be off by what one sample stands for and a little more; one wholly inside or outside is not.
        using (IRenderer renderer = create())
        {
            var scene = new Scene();
            uint outer = scene.AddClip(new ClipRect { Bounds = targetClip, CornerRadii = targetRadii });
            uint clip = scene.AddClip(new ClipRect
            {
                Bounds = turn.MapBounds(ownClip).Intersect(targetClip), Transform = new DrawTransform(turn), Shape = ownClip,
                Frame = new DrawTransform(inverse), Outer = outer,
            });
            Point a = new(2, 40), b = new(60, 6), c = new(50, 62);
            // A path's points are relative to its bounds.
            var pathBounds = new Rect(2, 6, 58, 56);
            scene.Add(new PathFill { Clip = clip, Bounds = pathBounds, Color = Color.White }, [new PathPiece(3, false, 1f)],
                [new Point(a.X - 2, a.Y - 6), new Point(b.X - 2, b.Y - 6), new Point(c.X - 2, c.Y - 6)]);
            scene.Finish();
            byte[] pixels = Render(renderer, scene, Color.Transparent);
            AssertCoverage(pixels, (x, y) =>
            {
                Point p = inverse.Map(new Point(x, y));
                return InsideRoundedRect(x, y, targetClip, targetRadii) && InsideRoundedRect(p.X, p.Y, ownClip, default) && InsideTriangle(p, a, b, c);
            }, "turned path", edgeTolerance: 0.4f);
        }

        // A layer whose composite has a rounded shape in the turned frame: the shape becomes a clip entry of its own frame,
        // chained to the composite's.
        using (IRenderer renderer = create())
        {
            var scene = new Scene();
            uint clip = scene.AddClip(new ClipRect { Bounds = targetClip, CornerRadii = targetRadii, Transform = new DrawTransform(turn) });
            var shape = new Rect(8, 18, 48, 28);
            var shapeRadii = new CornerRadii(7, 10, 5, 9);
            scene.PushLayer(new LayerOptions { Clip = clip, Opacity = 1, HasShape = true, Shape = new ClipRect { Bounds = shape, CornerRadii = shapeRadii } });
            scene.Add(new Quad { Bounds = new Rect(0, 0, Size, Size), Background = Color.White });
            scene.PopLayer();
            scene.Finish();
            byte[] pixels = Render(renderer, scene, Color.Transparent);
            AssertCoverage(pixels, (x, y) =>
            {
                Point p = inverse.Map(new Point(x, y));
                return InsideRoundedRect(x, y, targetClip, targetRadii) && InsideRoundedRect(p.X, p.Y, shape, shapeRadii);
            }, "layer turned");
        }

        // A chain of six entries, each a square in a frame turned once more: a renderer follows the whole chain.
        using (IRenderer renderer = create())
        {
            var scene = new Scene();
            var square = new Rect(12, 12, 40, 40);
            AffineTransform step = AffineTransform.CreateRotationDegrees(13, new Point(32, 32));
            AffineTransform map = AffineTransform.Identity;
            var inverses = new AffineTransform[6];
            uint clip = 0;
            for (int i = 0; i < inverses.Length; i++)
            {
                map = step * map;
                Assert.IsTrue(map.TryInvert(out inverses[i]));
                clip = scene.AddClip(new ClipRect
                {
                    Bounds = map.MapBounds(square), Shape = square, Frame = new DrawTransform(inverses[i]), Outer = clip,
                });
            }

            scene.Add(new Quad { Clip = clip, Bounds = new Rect(0, 0, Size, Size), Background = Color.White });
            scene.Finish();
            byte[] pixels = Render(renderer, scene, Color.Transparent);
            AssertCoverage(pixels, (x, y) =>
            {
                foreach (AffineTransform inverse in inverses)
                {
                    Point p = inverse.Map(new Point(x, y));
                    if (!InsideRoundedRect(p.X, p.Y, square, default))
                        return false;
                }

                return true;
            }, "six entries chained", edgeTolerance: 0.25f); // Coverages multiply: at the intersection's many corners two ramps share a pixel.
        }
    }

    // ---- Helpers

    /// <summary>
    /// Asserts each pixel's alpha against the share of a 16 × 16 grid of points in it that <paramref name="inside"/> holds,
    /// within 0.1: a coverage ramp one pixel wide across an edge against the area it cuts off. Within a pixel and a half of
    /// a sharp corner (<paramref name="corners"/>) the ramp of the nearer edge stands for an area two edges cut, and 0.3 is
    /// allowed.
    /// </summary>
    public static void AssertCoverage(byte[] pixels, Func<float, float, bool> inside, string what, params Point[] corners) =>
        AssertCoverage(pixels, inside, what, 0.1f, corners);

    /// <summary>
    /// As above, within <paramref name="edgeTolerance"/> where an edge crosses the pixel (its geometry covers part of it)
    /// and within 0.1 where none does.
    /// </summary>
    public static void AssertCoverage(byte[] pixels, Func<float, float, bool> inside, string what, float edgeTolerance) =>
        AssertCoverage(pixels, inside, what, edgeTolerance, []);

    private static void AssertCoverage(byte[] pixels, Func<float, float, bool> inside, string what, float edgeTolerance, Point[] corners)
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
                float tolerance = expected is > 0 and < 1 ? edgeTolerance : 0.1f;
                foreach (Point c in corners)
                {
                    if (MathF.Abs(c.X - (x + 0.5f)) < 1.5f && MathF.Abs(c.Y - (y + 0.5f)) < 1.5f)
                        tolerance = MathF.Max(tolerance, 0.3f);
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

    private static bool InsideTriangle(Point p, Point a, Point b, Point c)
    {
        float d1 = Cross(a, b, p), d2 = Cross(b, c, p), d3 = Cross(c, a, p);
        return (d1 >= 0 && d2 >= 0 && d3 >= 0) || (d1 <= 0 && d2 <= 0 && d3 <= 0);

        static float Cross(Point a, Point b, Point p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
    }

    /// <summary>A texture's channel sampled bilinearly at a point in texels, clamped to the centres of its edge texels.</summary>
    private static float Bilinear(byte[] data, int width, int height, int channels, int channel, float x, float y)
    {
        x = Math.Clamp(x, 0.5f, width - 0.5f) - 0.5f;
        y = Math.Clamp(y, 0.5f, height - 0.5f) - 0.5f;
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        int x1 = Math.Min(x0 + 1, width - 1), y1 = Math.Min(y0 + 1, height - 1);
        float fx = x - x0, fy = y - y0;
        float At(int tx, int ty) => data[(ty * width + tx) * channels + channel];
        return (At(x0, y0) * (1 - fx) + At(x1, y0) * fx) * (1 - fy) + (At(x0, y1) * (1 - fx) + At(x1, y1) * fx) * fy;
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
