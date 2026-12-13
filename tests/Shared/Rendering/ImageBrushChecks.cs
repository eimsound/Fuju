using Fuju.Graphics;
using Fuju.Testing;

namespace Fuju.TestSupport;

/// <summary>
/// Checks of how a renderer paints the picture of an image paint of a colour path (<see cref="PathPaintKind.Image"/>): clamped,
/// repeated and mirrored, nearest and bilinear, turned, from part of a texture and from a straight-alpha one, drawn against what
/// <see cref="SoftwareRenderer"/> draws, whose evaluation is written out on the CPU.
/// </summary>
internal static class ImageBrushChecks
{
    private const int Size = 64, Square = 30, Texels = 8;

    /// <summary>Premultiplied texels of varied colour and alpha, so that a wrong read, wrap or filter shows.</summary>
    private static byte[] Texture(bool straight)
    {
        byte[] pixels = new byte[Texels * Texels * 4];
        for (int y = 0; y < Texels; y++)
        {
            for (int x = 0; x < Texels; x++)
            {
                int alpha = (x + y) % 5 == 0 ? 120 : 255;
                int r = 255 * x / (Texels - 1), g = 255 * y / (Texels - 1), b = (x * 37 + y * 91) % 256;
                int i = (y * Texels + x) * 4;
                pixels[i] = (byte)(straight ? r : r * alpha / 255);
                pixels[i + 1] = (byte)(straight ? g : g * alpha / 255);
                pixels[i + 2] = (byte)(straight ? b : b * alpha / 255);
                pixels[i + 3] = (byte)alpha;
            }
        }

        return pixels;
    }

    public static void ImagesAreDrawnAsTheSoftwareRendererDrawsThem(Func<IRenderer> create)
    {
        using IRenderer renderer = create();
        using var reference = new SoftwareRenderer();
        byte[] expected = Render(reference, Build(reference)), actual = Render(renderer, Build(renderer));
        int painted = 0, outliers = 0;
        for (int i = 0; i < expected.Length; i += 4)
        {
            if (expected[i + 3] != 0 && (expected[i] != 12 || expected[i + 1] != 12 || expected[i + 2] != 40))
                painted++;
            int worst = 0;
            for (int k = 0; k < 4; k++)
                worst = Math.Max(worst, Math.Abs(expected[i + k] - actual[i + k]));
            if (worst > 5)
            {
                // A texel boundary may fall on either side of a pixel's centre; no more than a few do.
                outliers++;
                Assert.IsTrue(outliers <= 24, $"pixel ({i / 4 % Size}, {i / 4 / Size}) is ({actual[i]}, {actual[i + 1]}, {actual[i + 2]}, {actual[i + 3]}), the software renderer draws ({expected[i]}, {expected[i + 1]}, {expected[i + 2]}, {expected[i + 3]})");
            }
        }

        Assert.IsTrue(painted > 3 * Square * Square, "the images are drawn");
    }

    public static void ATextureThatIsNotThereAndAnEmptySourcePaintNothing(Func<IRenderer> create)
    {
        using IRenderer renderer = create();
        TextureId texture = Upload(renderer, Texture(false), TextureFormat.Rgba8Premultiplied);
        var scene = new Scene();
        PathPaint missing = Image(new TextureId(texture.Value + 40), new Rect(0, 0, Texels, Texels), 3, 0, 0, 0, false, false, 1, 0);
        PathPaint empty = Image(texture, new Rect(0, 0, 0, 0), 3, 0, 0, 0, false, false, 1, 0);
        AddSquare(scene, 1, 1, missing);
        AddSquare(scene, 33, 1, empty);
        scene.Finish();
        byte[] pixels = Render(renderer, scene);
        for (int i = 0; i < pixels.Length; i += 4)
            Assert.IsTrue(pixels[i] == 12 && pixels[i + 1] == 12 && pixels[i + 2] == 40, $"pixel {i / 4} is painted");
    }

    private static Scene Build(IRenderer renderer)
    {
        TextureId premultiplied = Upload(renderer, Texture(false), TextureFormat.Rgba8Premultiplied);
        TextureId straight = Upload(renderer, Texture(true), TextureFormat.Rgba8);
        var scene = new Scene();
        var whole = new Rect(0, 0, Texels, Texels);
        AddSquare(scene, 1, 1, Image(premultiplied, whole, 3.4f, 0, 0, 0, false, false, 1, 1.5f));
        AddSquare(scene, 33, 1, Image(premultiplied, new Rect(2, 2, 4, 4), 4, 0, 0, 5, true, false, 1, 0));
        AddSquare(scene, 1, 33, Image(premultiplied, whole, 3, 2, 1, 0.35f, false, false, 0.7f, 0));
        AddSquare(scene, 33, 33, Image(straight, whole, 2.7f, 1, 2, 0, false, true, 0.9f, 0));
        scene.Finish();
        return scene;
    }

    private static TextureId Upload(IRenderer renderer, byte[] pixels, TextureFormat format)
    {
        TextureId texture = renderer.CreateTexture(new PixelSize(Texels, Texels), format);
        renderer.UpdateTexture(texture, 0, 0, Texels, Texels, pixels);
        return texture;
    }

    /// <summary>An image paint: a pixel of the square is <paramref name="scale"/> pixels to the texel, turned by <paramref name="turn"/> radians and moved.</summary>
    private static PathPaint Image(TextureId texture, Rect source, float scale, int wrapX, int wrapY, float turn, bool nearest, bool straight,
        float opacity, float shift)
    {
        float cos = MathF.Cos(turn) / scale, sin = MathF.Sin(turn) / scale;
        return new PathPaint
        {
            Kind = PathPaintKind.Image, Color = new Color(1, 1, 1, opacity), Texture = texture, Source = source,
            A = cos, B = -sin, C = sin, D = cos, E = shift, F = -shift,
            G = wrapX | (wrapY << 2), H = nearest ? 1 : 0, I = straight ? 1 : 0,
        };
    }

    private static void AddSquare(Scene scene, float x, float y, PathPaint paint)
    {
        Point[] triangles = [new(0, 0), new(Square, 0), new(Square, Square), new(0, 0), new(Square, Square), new(0, Square)];
        scene.Add(new PathFill { Bounds = new Rect(x, y, Square, Square), Color = Color.White }, [new PathPiece(6, false, 1u)],
            triangles, [paint], []);
    }

    private static byte[] Render(IRenderer renderer, Scene scene)
    {
        byte[] pixels = new byte[Size * Size * 4];
        renderer.RenderToPixels(scene, new PixelSize(Size, Size), Color.Rgb(12, 12, 40), pixels);
        return pixels;
    }
}
