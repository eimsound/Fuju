using Fuju.Graphics;
using Fuju.Web.Tests.Support;

namespace Fuju.Web.Tests.Browser;

/// <summary>
/// The same scene with every device coordinate doubled renders consistently, and the two web renderers agree
/// with each other: the Direct3D 11 renderer's tests (doubled scene; hardware against WARP), ported.
/// </summary>
[TestClass]
public sealed class ScaleConsistencyTests
{
    private const int Width = 100;
    private const int Height = 80;

    internal static SceneScript BuildScene(float s, TextureId texture)
    {
        SceneScript scene = new();
        scene.Add(Prim.Bordered(10 * s, 10 * s, 60 * s, 40 * s, new Color(1, 1, 1, 1), new Color(0.1f, 0.3f, 0.9f, 1),
            new Edges(2 * s, 3 * s, 4 * s, 5 * s), new CornerRadii(8 * s, 12 * s, 6 * s, 0)));
        scene.Add(Prim.Rounded(15.5f * s, 55 * s, 20 * s, 15 * s, new Color(0.2f, 0.8f, 0.3f, 1), new CornerRadii(5 * s)));
        uint clip = scene.AddClip(new ClipRect { Bounds = new Rect(50 * s, 30 * s, 40 * s, 40 * s), CornerRadii = new CornerRadii(10 * s) });
        scene.Add(Prim.Quad(40 * s, 20 * s, 60 * s, 60 * s, new Color(1, 0, 0, 0.5f), clip));
        uint rectClip = scene.AddClip(new ClipRect { Bounds = new Rect(0, 0, 90 * s, 100 * s) });
        scene.Add(Prim.Sprite(texture, new Rect(84 * s, 5 * s, 8 * s, 8 * s), new Rect(0, 0, 8 * s, 8 * s), new Color(1, 0.5f, 0, 1), rectClip));
        return scene;
    }

    /// <summary>An 8x8 gradient mask, with each texel repeated <paramref name="scale"/> times on each axis.</summary>
    internal static TextureId CreateMask(RemoteRenderer renderer, int scale)
    {
        int size = 8 * scale;
        TextureId texture = renderer.CreateTexture(new PixelSize(size, size), TextureFormat.Alpha8);
        byte[] pixels = new byte[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = (byte)((x / scale * 8 + y / scale) * 4);
        }
        renderer.UpdateTexture(texture, 0, 0, size, size, pixels);
        return texture;
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    public void DoubledSceneMatchesTheSingleScaleScene(string browser, string backend)
    {
        RemoteRenderer renderer = OffscreenRenderer.For(browser, backend);
        TextureId mask1 = CreateMask(renderer, 1);
        TextureId mask2 = CreateMask(renderer, 2);
        try
        {
            Color clear = new(0.05f, 0.05f, 0.1f, 1);
            Image one = OffscreenRenderer.Render(renderer, BuildScene(1, mask1), Width, Height, clear);
            Image two = OffscreenRenderer.Render(renderer, BuildScene(2, mask2), Width * 2, Height * 2, clear);

            int compared = 0;
            for (int y = 1; y < Height - 1; y++)
            {
                for (int x = 1; x < Width - 1; x++)
                {
                    if (!IsFlat(one, x, y))
                        continue;
                    compared++;
                    Rgba expected = one[x, y];
                    for (int dy = 0; dy < 2; dy++)
                    {
                        for (int dx = 0; dx < 2; dx++)
                            two.AssertPixel(2 * x + dx, 2 * y + dy, expected, 1, "flat area at (" + x + ", " + y + ")");
                    }
                }
            }
            Assert.IsTrue(compared > Width * Height / 2, "most of the image is flat");

            for (int channel = 0; channel < 3; channel++)
            {
                double sumOne = Sum(one, channel) * 4;
                double sumTwo = Sum(two, channel);
                Assert.AreEqual(sumOne, sumTwo, sumOne * 0.005, "channel " + channel);
            }
        }
        finally
        {
            renderer.DestroyTexture(mask1);
            renderer.DestroyTexture(mask2);
            OffscreenRenderer.Render(renderer, new SceneScript(), 1, 1, clear: new Color(0, 0, 0, 1));
        }
    }

    /// <summary>
    /// The stated tolerance between the renderers: the same scene from WebGPU and from WebGL 2, in the same
    /// browser, differs by at most one level per channel, and only at anti-aliased edges.
    /// </summary>
    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen-window")]
    public void WebGpuAndWebGlAgreeWithinOneLevel(string browser)
    {
        RemoteRenderer gpu = OffscreenRenderer.For(browser, "webgpu");
        RemoteRenderer gl = OffscreenRenderer.For(browser, "webgl");
        TextureId maskGpu = CreateMask(gpu, 1);
        TextureId maskGl = CreateMask(gl, 1);
        Color clear = new(0.05f, 0.05f, 0.1f, 1);
        Image a = OffscreenRenderer.Render(gpu, BuildScene(1, maskGpu), Width, Height, clear);
        Image b = OffscreenRenderer.Render(gl, BuildScene(1, maskGl), Width, Height, clear);
        gpu.DestroyTexture(maskGpu);
        gl.DestroyTexture(maskGl);
        int different = 0;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                a.AssertPixel(x, y, b[x, y], 1, "WebGPU against WebGL 2");
                if (a[x, y] != b[x, y])
                    different++;
            }
        }
        Assert.IsTrue(different < Width * Height / 50, different + " pixels differ by one level; expected only edge pixels");
    }

    /// <summary>
    /// The same for the expanded scene: shadows, underlines, a colour sprite, nested layers with group opacity and a
    /// rounded shape, and a backdrop blur. The blur reads bilinear samples of the layer pass, so its pixels may differ by
    /// two levels; everything else keeps the one-level tolerance.
    /// </summary>
    [TestMethod]
    [DataRow("chrome")]
    [DataRow("zen-window")]
    public void WebGpuAndWebGlAgreeOnTheExpandedScene(string browser)
    {
        RemoteRenderer gpu = OffscreenRenderer.For(browser, "webgpu");
        RemoteRenderer gl = OffscreenRenderer.For(browser, "webgl");
        Color clear = new(0.95f, 0.95f, 0.97f, 1);
        Image a = OffscreenRenderer.Render(gpu, BuildExpandedScene(gpu, out TextureId imageGpu), 200, 160, clear);
        Image b = OffscreenRenderer.Render(gl, BuildExpandedScene(gl, out TextureId imageGl), 200, 160, clear);
        gpu.DestroyTexture(imageGpu);
        gl.DestroyTexture(imageGl);
        var blurred = new Rect(110, 20, 70, 60);
        int different = 0;
        for (int y = 0; y < 160; y++)
        {
            for (int x = 0; x < 200; x++)
            {
                bool inBlur = x >= blurred.X - 1 && x <= blurred.Right && y >= blurred.Y - 1 && y <= blurred.Bottom;
                a.AssertPixel(x, y, b[x, y], inBlur ? 2 : 1, "WebGPU against WebGL 2");
                if (a[x, y] != b[x, y])
                    different++;
            }
        }
        Assert.IsTrue(different < 200 * 160 / 10, different + " pixels differ");
    }

    private static SceneScript BuildExpandedScene(RemoteRenderer renderer, out TextureId image)
    {
        image = renderer.CreateTexture(new PixelSize(8, 8), TextureFormat.Rgba8Premultiplied);
        byte[] pixels = new byte[8 * 8 * 4];
        for (int i = 0; i < 64; i++)
        {
            pixels[i * 4] = (byte)(i * 4);
            pixels[i * 4 + 1] = (byte)(255 - i * 3);
            pixels[i * 4 + 2] = 128;
            pixels[i * 4 + 3] = 255;
        }
        renderer.UpdateTexture(image, 0, 0, 8, 8, pixels);

        SceneScript scene = new();
        for (int i = 0; i < 200; i += 10)
            scene.Add(Prim.Quad(i, 0, 4, 160, new Color(0.2f, 0.4f, 0.9f, 1)));
        scene.Add(new ShadowPrimitive { Bounds = new Rect(20, 20, 60, 40), CornerRadii = new CornerRadii(8), ShapeBounds = new Rect(20, 26, 60, 40), ShapeRadii = new CornerRadii(8), Sigma = 6, Color = new Color(0, 0, 0, 0.4f) });
        scene.Add(Prim.Rounded(20, 20, 60, 40, new Color(1, 1, 1, 1), new CornerRadii(8)));
        scene.Add(new Underline { Bounds = new Rect(20, 70, 60, 2), Color = new Color(0.8f, 0.1f, 0.1f, 1) });
        scene.Add(new Underline { Wavy = 1, Bounds = new Rect(20, 76, 60, 6), Color = new Color(0.1f, 0.6f, 0.1f, 1), Thickness = 1, Amplitude = 1.5f, Wavelength = 7 });
        scene.Add(new PolySprite { Texture = image, Bounds = new Rect(20, 90, 37, 29), Source = new Rect(0, 0, 8, 8), Tint = new Color(1, 1, 1, 1), CornerRadii = new CornerRadii(6) });
        scene.PushLayer(new LayerOptions { Opacity = 0.6f, HasShape = true, Shape = new ClipRect { Bounds = new Rect(70, 90, 100, 60), CornerRadii = new CornerRadii(12) } });
        scene.Add(Prim.Quad(60, 80, 60, 50, new Color(1, 0.5f, 0, 1)));
        scene.PushLayer(new LayerOptions { Opacity = 0.5f });
        scene.Add(Prim.Quad(100, 100, 60, 40, new Color(0.5f, 0, 1, 1)));
        scene.PopLayer();
        scene.PopLayer();
        scene.PushLayer(new LayerOptions { Opacity = 1, BackdropSigma = 5, HasShape = true, Shape = new ClipRect { Bounds = new Rect(110, 20, 70, 60), CornerRadii = new CornerRadii(10) } });
        scene.Add(Prim.Rounded(110, 20, 70, 60, new Color(1, 1, 1, 0.3f), new CornerRadii(10)));
        scene.PopLayer();
        return scene;
    }

    private static bool IsFlat(Image image, int x, int y)
    {
        Rgba centre = image[x, y];
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (image[x + dx, y + dy] != centre)
                    return false;
            }
        }
        return true;
    }

    private static double Sum(Image image, int channel)
    {
        double sum = 0;
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                Rgba p = image[x, y];
                sum += channel switch { 0 => p.R, 1 => p.G, _ => p.B };
            }
        }
        return sum;
    }
}
