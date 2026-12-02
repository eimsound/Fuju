using Fuju.Graphics;
using Fuju.Linux.Tests.Support;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>
/// The scene of the Metal and Direct3D scale tests at scales 1, 1.5 and 2: flat areas keep their colour pixel for
/// pixel, and the total coverage scales with the area. Also: the four renderer configurations agree with each other.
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

    /// <summary>An 8x8 gradient mask, sampled at <paramref name="scale"/> device pixels per texel (12x12 at 1.5).</summary>
    private static TextureId CreateMask(WgpuRenderer renderer, float scale)
    {
        int size = (int)(8 * scale);
        TextureId texture = renderer.CreateTexture(new PixelSize(size, size), TextureFormat.Alpha8);
        byte[] pixels = new byte[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = (byte)(((int)(x / scale) * 8 + (int)(y / scale)) * 4);
        }
        renderer.UpdateTexture(texture, 0, 0, size, size, pixels);
        return texture;
    }

    private static Image RenderAt(WgpuRenderer renderer, float scale, out TextureId mask)
    {
        mask = CreateMask(renderer, scale);
        Color clear = new(0.05f, 0.05f, 0.1f, 1);
        return OffscreenRenderer.Render(renderer, BuildScene(scale, mask), (int)(Width * scale), (int)(Height * scale), clear);
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan, 2f)]
    [DataRow(OffscreenRenderer.Gl, 1.5f)]
    [DataRow(OffscreenRenderer.VulkanTexels, 1.5f)]
    [DataRow(OffscreenRenderer.GlTexels, 2f)]
    public void ScaledSceneMatchesTheSingleScaleScene(string configuration, float scale)
    {
        WgpuRenderer renderer = OffscreenRenderer.For(configuration);
        Image one = RenderAt(renderer, 1, out TextureId mask1);
        Image scaled = RenderAt(renderer, scale, out TextureId maskScaled);
        try
        {
            // Every pixel of the scaled image whose centre falls inside a flat pixel of the single-scale image (one
            // whose 3x3 neighbourhood has a single colour) has that colour.
            int compared = 0;
            for (int y = 0; y < scaled.Height; y++)
            {
                for (int x = 0; x < scaled.Width; x++)
                {
                    int sx = (int)((x + 0.5f) / scale);
                    int sy = (int)((y + 0.5f) / scale);
                    if (sx < 1 || sy < 1 || sx >= Width - 1 || sy >= Height - 1 || !IsFlat(one, sx, sy))
                        continue;
                    compared++;
                    scaled.AssertPixel(x, y, one[sx, sy], 1, "flat area at (" + sx + ", " + sy + ") of the single-scale image");
                }
            }
            Assert.IsTrue(compared > scaled.Width * scaled.Height / 2, "most of the image is flat");

            // Integrated over the quads, each channel scales with the area (anti-aliased edges included).
            for (int channel = 0; channel < 3; channel++)
            {
                double sumOne = Sum(one, channel, 80) * scale * scale;
                double sumScaled = Sum(scaled, channel, (int)(80 * scale));
                Assert.AreEqual(sumOne, sumScaled, sumOne * 0.005, "channel " + channel);
            }
        }
        finally
        {
            renderer.DestroyTexture(mask1);
            renderer.DestroyTexture(maskScaled);
        }
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(1.5f)]
    [DataRow(2f)]
    public void TheConfigurationsAgree(float scale)
    {
        // The data path must not change a single value: storage buffers and data textures give identical images on
        // the same rasteriser. Vulkan (lavapipe) and GL (llvmpipe) may round anti-aliased edges differently, by at most
        // one level, as two GPUs may.
        Image vulkan = RenderAt(OffscreenRenderer.For(OffscreenRenderer.Vulkan), scale, out TextureId m1);
        Image vulkanTexels = RenderAt(OffscreenRenderer.For(OffscreenRenderer.VulkanTexels), scale, out TextureId m2);
        Image gl = RenderAt(OffscreenRenderer.For(OffscreenRenderer.Gl), scale, out TextureId m3);
        Image glTexels = RenderAt(OffscreenRenderer.For(OffscreenRenderer.GlTexels), scale, out TextureId m4);
        OffscreenRenderer.For(OffscreenRenderer.Vulkan).DestroyTexture(m1);
        OffscreenRenderer.For(OffscreenRenderer.VulkanTexels).DestroyTexture(m2);
        OffscreenRenderer.For(OffscreenRenderer.Gl).DestroyTexture(m3);
        OffscreenRenderer.For(OffscreenRenderer.GlTexels).DestroyTexture(m4);

        CollectionAssert.AreEqual(vulkan.Bytes, vulkanTexels.Bytes, "Vulkan: storage buffers against data textures");
        CollectionAssert.AreEqual(gl.Bytes, glTexels.Bytes, "GL: storage buffers against data textures");
        for (int y = 0; y < vulkan.Height; y++)
        {
            for (int x = 0; x < vulkan.Width; x++)
                vulkan.AssertPixel(x, y, gl[x, y], 1, "Vulkan against GL");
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

    private static double Sum(Image image, int channel, int columns)
    {
        // Only the columns left of the sprite: a mask resampled at 1.5 repeats its texels unevenly.
        double sum = 0;
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < columns; x++)
            {
                Rgba p = image[x, y];
                sum += channel switch { 0 => p.R, 1 => p.G, _ => p.B };
            }
        }
        return sum;
    }
}
