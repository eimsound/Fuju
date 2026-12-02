using Fuju.Graphics;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>
/// The same scene with every device coordinate doubled renders consistently: flat areas keep their
/// colour pixel for pixel, and the total coverage scales with the area.
/// </summary>
[TestClass]
public sealed class ScaleConsistencyTests
{
    private const int Width = 100;
    private const int Height = 80;

    private static Scene BuildScene(float s, TextureId texture)
    {
        Scene scene = new();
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
    private static TextureId CreateMask(D3D11Renderer renderer, int scale)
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
    [DataRow(OffscreenRenderer.Hardware)]
    [DataRow(OffscreenRenderer.Warp)]
    public void DoubledSceneMatchesTheSingleScaleScene(string adapter)
    {
        D3D11Renderer renderer = OffscreenRenderer.For(adapter);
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

            // Integrated over the image, each channel scales with the area (anti-aliased edges included).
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
        }
    }

    [TestMethod]
    public void HardwareAndWarpAgreeWithinOneLevelAtEdges()
    {
        // Different rasterisers may round anti-aliased edge pixels differently, by at most one level.
        D3D11Renderer hardware = OffscreenRenderer.For(OffscreenRenderer.Hardware);
        D3D11Renderer warp = OffscreenRenderer.For(OffscreenRenderer.Warp);
        TextureId maskHardware = CreateMask(hardware, 1);
        TextureId maskWarp = CreateMask(warp, 1);
        try
        {
            Color clear = new(0.05f, 0.05f, 0.1f, 1);
            Image a = OffscreenRenderer.Render(hardware, BuildScene(1, maskHardware), Width, Height, clear);
            Image b = OffscreenRenderer.Render(warp, BuildScene(1, maskWarp), Width, Height, clear);
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                    a.AssertPixel(x, y, b[x, y], 1, "hardware against WARP");
            }
        }
        finally
        {
            hardware.DestroyTexture(maskHardware);
            warp.DestroyTexture(maskWarp);
        }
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
