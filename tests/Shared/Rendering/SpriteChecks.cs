using Fuju.Graphics;
using Fuju.Imaging;

namespace Fuju.TestSupport;

/// <summary>
/// Checks of how a renderer samples a colour sprite (<see cref="PolySprite"/>): its <see cref="PolySprite.Orientation"/>
/// against the same texels turned on the CPU (by the EXIF orientation that image decoding applies) and drawn upright, and
/// its <see cref="PolySprite.Alpha"/> against texels premultiplied or made opaque on the CPU. Each renderer's suite runs
/// them with its own renderer; none compares two renderers.
/// </summary>
internal static class SpriteChecks
{
    private const int Size = 64;

    public static void ATurnedOrMirroredSpriteDrawsWhatItsTexelsTurnedOnTheCpuDraw(Func<IRenderer> create)
    {
        // Six by nine texels, none alike, opaque, so that a texel in the wrong place shows; a crop of it, so that the
        // source rectangle is turned with the texture and not the other way round.
        const int width = 6, height = 9;
        byte[] image = Opaque(width, height);
        var crop = new PixelRect(1, 2, 4, 5);
        byte[] cropped = Crop(image, width, crop);
        using IRenderer renderer = create();
        TextureId texture = Upload(renderer, image, width, height);
        for (uint value = 0; value < 8; value++)
        {
            var orientation = (ImageOrientation)value;
            byte[] turned = ImagePixels.Orient(cropped, crop.Width, crop.Height, orientation.ToExif());
            Size shown = orientation.Apply(new Size(crop.Width, crop.Height));
            TextureId upright = Upload(renderer, turned, (int)shown.Width, (int)shown.Height);
            foreach ((float scale, bool nearest, int tolerance) in new[] { (1f, true, 0), (1f, false, 0), (3f, true, 0), (2.5f, false, 1) })
            {
                // Rounded on two corners of what is shown, which stay there whatever the turn.
                var bounds = new Rect(7, 5, shown.Width * scale, shown.Height * scale);
                var radii = new CornerRadii(5, 0, 2, 0);
                var oriented = new Scene();
                oriented.Add(new PolySprite
                {
                    Texture = texture, Bounds = bounds, Source = new Rect(crop.X, crop.Y, crop.Width, crop.Height),
                    CornerRadii = radii, Tint = Color.White, Nearest = nearest ? 1u : 0u, Orientation = orientation,
                });
                oriented.Finish();
                var cpu = new Scene();
                cpu.Add(new PolySprite
                {
                    Texture = upright, Bounds = bounds, Source = new Rect(0, 0, shown.Width, shown.Height),
                    CornerRadii = radii, Tint = Color.White, Nearest = nearest ? 1u : 0u,
                });
                cpu.Finish();
                Same(Render(renderer, cpu), Render(renderer, oriented), tolerance, $"{orientation} at {scale}x, {(nearest ? "nearest" : "filtered")}");
            }

            renderer.DestroyTexture(upright);
        }
    }

    public static void ATurnedOrMirroredSpriteUnderATurnedFrameDrawsWhatItsTexelsTurnedOnTheCpuDraw(Func<IRenderer> create)
    {
        const int width = 5, height = 8;
        byte[] image = Opaque(width, height);
        using IRenderer renderer = create();
        TextureId texture = Upload(renderer, image, width, height);
        float c = MathF.Cos(0.5f), s = MathF.Sin(0.5f);
        var frame = new DrawTransform(c * 3, s * 3, -s * 3, c * 3, 34, 8);
        foreach (ImageOrientation orientation in new[] { ImageOrientation.Rotate90, ImageOrientation.Transverse, ImageOrientation.FlipVertical })
        {
            byte[] turned = ImagePixels.Orient(image, width, height, orientation.ToExif());
            Size shown = orientation.Apply(new Size(width, height));
            TextureId upright = Upload(renderer, turned, (int)shown.Width, (int)shown.Height);
            var bounds = new Rect(1, 1, shown.Width, shown.Height);
            Scene Draw(TextureId id, Rect source, ImageOrientation o)
            {
                var scene = new Scene();
                uint clip = scene.AddClip(new ClipRect { Bounds = new Rect(-1e9f, -1e9f, 2e9f, 2e9f), Transform = frame });
                scene.Add(new PolySprite
                {
                    Clip = clip, Texture = id, Bounds = bounds, Source = source, CornerRadii = new CornerRadii(2, 0, 0, 0),
                    Tint = Color.White, Orientation = o,
                });
                scene.Finish();
                return scene;
            }

            Same(Render(renderer, Draw(upright, new Rect(0, 0, shown.Width, shown.Height), ImageOrientation.Normal)),
                Render(renderer, Draw(texture, new Rect(0, 0, width, height), orientation)), 1, $"{orientation} under a turned frame");
            renderer.DestroyTexture(upright);
        }
    }

    public static void StraightAndOpaqueTexturesDrawAsTheirTexelsPremultipliedOrMadeOpaqueOnTheCpu(Func<IRenderer> create)
    {
        const int width = 7, height = 6;
        // Colours that premultiplied texels could not hold (above their alpha), and alpha of every kind, from none to all.
        byte[] straight = Texels(width, height, (x, y, ch) => ch == 3 ? (byte)((x * 43 + y * 71) % 256) : (byte)((x * 29 + y * 61 + ch * 97 + 40) % 256));
        byte[] premultiplied = new byte[straight.Length];
        byte[] opaque = new byte[straight.Length];
        for (int i = 0; i < straight.Length; i += 4)
        {
            byte a = straight[i + 3];
            for (int ch = 0; ch < 3; ch++)
            {
                premultiplied[i + ch] = (byte)((straight[i + ch] * a + 127) / 255);
                opaque[i + ch] = straight[i + ch];
            }

            premultiplied[i + 3] = a;
            opaque[i + 3] = 255;
        }

        using IRenderer renderer = create();
        TextureId mixed = Upload(renderer, straight, width, height);
        TextureId expectedStraight = Upload(renderer, premultiplied, width, height);
        TextureId expectedOpaque = Upload(renderer, opaque, width, height);
        foreach ((float scale, bool nearest) in new[] { (1f, true), (4f, true), (3f, false) })
        {
            var bounds = new Rect(3, 4, width * scale, height * scale);
            Scene Draw(TextureId id, TextureAlpha alpha)
            {
                var scene = new Scene();
                scene.Add(new PolySprite
                {
                    Texture = id, Bounds = bounds, Source = new Rect(0, 0, width, height), Tint = Color.Rgba(255, 255, 255, 230),
                    Nearest = nearest ? 1u : 0u, Alpha = alpha,
                });
                scene.Finish();
                return scene;
            }

            // Opaque: the same colour channels, filtered alike, with the fourth one not read.
            Same(Render(renderer, Draw(expectedOpaque, TextureAlpha.Premultiplied)), Render(renderer, Draw(mixed, TextureAlpha.Opaque)), 0,
                $"opaque at {scale}x");

            // Straight: premultiplied as it is sampled, which differs from texels premultiplied in eight bits by rounding
            // (and, filtered, by filtering before the product rather than after, which only the nearest texel avoids).
            if (nearest)
            {
                Same(Render(renderer, Draw(expectedStraight, TextureAlpha.Premultiplied)), Render(renderer, Draw(mixed, TextureAlpha.Straight)), 1,
                    $"straight at {scale}x");
            }
        }
    }

    private static void Same(byte[] expected, byte[] actual, int tolerance, string what)
    {
        for (int i = 0; i < expected.Length; i++)
        {
            if (Math.Abs(expected[i] - actual[i]) > tolerance)
                Assert.Fail($"{what}: pixel ({i / 4 % Size}, {i / 4 / Size}) channel {i % 4} is {actual[i]}, the texels prepared on the CPU give {expected[i]}");
        }
    }

    private static byte[] Opaque(int width, int height) =>
        Texels(width, height, (x, y, ch) => ch == 3 ? (byte)255 : (byte)((x * 41 + y * 23 + ch * 70 + 17) % 256));

    private static byte[] Texels(int width, int height, Func<int, int, int, byte> value)
    {
        byte[] data = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                for (int ch = 0; ch < 4; ch++)
                    data[((y * width) + x) * 4 + ch] = value(x, y, ch);
            }
        }

        return data;
    }

    private static byte[] Crop(byte[] data, int width, PixelRect crop)
    {
        byte[] result = new byte[crop.Width * crop.Height * 4];
        for (int y = 0; y < crop.Height; y++)
            data.AsSpan(((crop.Y + y) * width + crop.X) * 4, crop.Width * 4).CopyTo(result.AsSpan(y * crop.Width * 4));
        return result;
    }

    private static TextureId Upload(IRenderer renderer, byte[] data, int width, int height)
    {
        TextureId id = renderer.CreateTexture(new PixelSize(width, height), TextureFormat.Rgba8Premultiplied);
        renderer.UpdateTexture(id, 0, 0, width, height, data);
        return id;
    }

    private static byte[] Render(IRenderer renderer, Scene scene)
    {
        byte[] pixels = new byte[Size * Size * 4];
        renderer.RenderToPixels(scene, new PixelSize(Size, Size), Color.Rgb(12, 12, 40), pixels);
        return pixels;
    }
}
