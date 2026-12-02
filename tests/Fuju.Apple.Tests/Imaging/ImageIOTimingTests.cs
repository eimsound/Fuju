using System.Diagnostics;
using System.Runtime.InteropServices;
using Fuju.Apple.Imaging;
using Fuju.Apple.Interop;
using Fuju.Apple.Metal;
using Fuju.Apple.Tests.Support;
using Fuju.Graphics;
using Fuju.Imaging;

namespace Fuju.Apple.Tests.Imaging;

/// <summary>
/// Decode and upload times of a 12-megapixel JPEG and a 512-pixel PNG through <see cref="ImageIODecoder"/> and the
/// Metal renderer, printed (and recorded in the test log) rather than asserted. The images are made in the test
/// with ImageIO's encoder from synthetic photographic content: smooth gradients, texture and noise.
/// </summary>
[TestClass]
public sealed unsafe partial class ImageIOTimingTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly ImageIODecoder Decoder = new();

    [TestMethod]
    public void DecodeAndUploadTimes()
    {
        byte[] jpeg = Encode(4000, 3000, "public.jpeg", 0.9);
        byte[] png = Encode(512, 512, "public.png", 1);
        TestContext.WriteLine($"12 MP JPEG: {jpeg.Length:N0} bytes; 512 px PNG: {png.Length:N0} bytes");

        Time("12 MP JPEG, ReadInfo", 5, () => Decoder.ReadInfo(jpeg));
        DecodedImage full = Time("12 MP JPEG, full size (4000 x 3000)", 3, () => Decoder.Decode(jpeg, default, CancellationToken.None));
        Assert.AreEqual(4000, full.Width);
        DecodedImage large = Time("12 MP JPEG, covering 1600 x 1200", 5, () => Decoder.Decode(jpeg, new PixelSize(1600, 1200), CancellationToken.None));
        Assert.IsTrue(large.Width >= 1600 && large.Height >= 1200);
        DecodedImage small = Time("12 MP JPEG, covering 400 x 300", 5, () => Decoder.Decode(jpeg, new PixelSize(400, 300), CancellationToken.None));
        Assert.IsTrue(small.Width >= 400 && small.Height >= 300);
        DecodedImage icon = Time("512 px PNG, full size", 9, () => Decoder.Decode(png, default, CancellationToken.None));
        Assert.AreEqual(512, icon.Width);

        MetalRenderer renderer = OffscreenRenderer.Shared;
        Upload(renderer, "12 MP", full);
        Upload(renderer, "1600 x 1200", large);
        Upload(renderer, "512 px", icon);
    }

    private void Upload(MetalRenderer renderer, string name, DecodedImage image)
    {
        // As ImageAtlas does for a bitmap larger than its pages: a mipmapped texture of its own.
        var samples = new double[5];
        var draws = new double[5];
        for (int i = 0; i < samples.Length; i++)
        {
            long start = Stopwatch.GetTimestamp();
            using var bitmap = new Bitmap(image.Width, image.Height, image.Frames[0].Pixels);
            TextureId texture = renderer.CreateTexture(new PixelSize(image.Width, image.Height), TextureFormat.Rgba8Premultiplied, mipmapped: true);
            renderer.UpdateTexture(texture, 0, 0, image.Width, image.Height, image.Frames[0].Pixels);
            long uploaded = Stopwatch.GetTimestamp();

            // The first frame that draws it: the staging copy into the texture and the mipmap generation run on the GPU
            // before it, and RenderToPixels waits for the GPU.
            var scene = new Scene();
            scene.Add(new PolySprite { Texture = texture, Bounds = new Rect(0, 0, 4, 4), Source = new Rect(0, 0, image.Width, image.Height), Tint = new Color(1, 1, 1, 1) });
            OffscreenRenderer.Render(scene, 4, 4, default, renderer);
            long drawn = Stopwatch.GetTimestamp();
            renderer.DestroyTexture(texture);
            samples[i] = Stopwatch.GetElapsedTime(start, uploaded).TotalMilliseconds;
            draws[i] = Stopwatch.GetElapsedTime(uploaded, drawn).TotalMilliseconds;
        }

        Array.Sort(samples);
        Array.Sort(draws);
        TestContext.WriteLine($"upload {name}: new Bitmap + CreateTexture (mipmapped) + UpdateTexture median {samples[2]:F2} ms; " +
            $"first draw (GPU copy, mipmaps, 4 x 4 render, waited) median {draws[2]:F2} ms");
    }

    private T Time<T>(string what, int runs, Func<T> action)
    {
        T result = action(); // Warm-up: JIT, ImageIO's codec plug-ins.
        var samples = new double[runs];
        for (int i = 0; i < runs; i++)
        {
            long start = Stopwatch.GetTimestamp();
            result = action();
            samples[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        Array.Sort(samples);
        TestContext.WriteLine($"{what}: median {samples[runs / 2]:F2} ms, min {samples[0]:F2} ms ({runs} runs)");
        return result;
    }

    /// <summary>Synthetic photographic content, encoded by ImageIO.</summary>
    private static byte[] Encode(int width, int height, string type, double quality)
    {
        var pixels = new byte[width * height * 4];
        var random = new Random(7);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                double u = (double)x / width, v = (double)y / height;
                double texture = 18 * Math.Sin(x * 0.031 + Math.Sin(y * 0.017) * 3) * Math.Cos(y * 0.023);
                int noise = random.Next(-6, 7);
                int i = (y * width + x) * 4;
                pixels[i] = Clamp(60 + 150 * u + texture + noise);
                pixels[i + 1] = Clamp(90 + 100 * v - texture * 0.5 + noise);
                pixels[i + 2] = Clamp(200 - 120 * u * v + texture * 0.3 + noise);
                pixels[i + 3] = 255;
            }
        }

        void* space = ImageIO.CGColorSpaceCreateWithName(ImageIO.Keys.kCGColorSpaceSRGB);
        void* data = CFDataCreateMutable(null, 0);
        try
        {
            fixed (byte* p = pixels)
            {
                void* context = ImageIO.CGBitmapContextCreate(p, (nuint)width, (nuint)height, 8, (nuint)(width * 4), space,
                    ImageIO.kCGImageAlphaPremultipliedLast | ImageIO.kCGBitmapByteOrder32Big);
                void* image = CGBitmapContextCreateImage(context);
                ImageIO.CGContextRelease(context);
                void* uti = Fuju.Apple.Typography.Interop.CF.CreateString(type);
                void* destination = CGImageDestinationCreateWithData(data, uti, 1, null);
                ImageIO.Release(uti);
                void* key = (void*)LibSystem.PointerSymbol("kCGImageDestinationLossyCompressionQuality\0"u8);
                void* value = ImageIO.CFNumberCreate(null, ImageIO.kCFNumberDoubleType, &quality);
                void* options = ImageIO.CFDictionaryCreate(null, &key, &value, 1, ImageIO.Keys.kCFTypeDictionaryKeyCallBacks, ImageIO.Keys.kCFTypeDictionaryValueCallBacks);
                CGImageDestinationAddImage(destination, image, options);
                Assert.AreNotEqual((byte)0, CGImageDestinationFinalize(destination));
                ImageIO.Release(options);
                ImageIO.Release(value);
                ImageIO.Release(destination);
                ImageIO.CGImageRelease(image);
            }

            return new ReadOnlySpan<byte>(CFDataGetBytePtr(data), (int)CFDataGetLength(data)).ToArray();
        }
        finally
        {
            ImageIO.Release(data);
            ImageIO.CGColorSpaceRelease(space);
        }
    }

    private static byte Clamp(double v) => (byte)Math.Clamp((int)v, 0, 255);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void* CFDataCreateMutable(void* allocator, nint capacity);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial nint CFDataGetLength(void* data);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial byte* CFDataGetBytePtr(void* data);

    [LibraryImport(Libraries.CoreGraphics)]
    private static partial void* CGBitmapContextCreateImage(void* context);

    [LibraryImport(Libraries.ImageIO)]
    private static partial void* CGImageDestinationCreateWithData(void* data, void* type, nint count, void* options);

    [LibraryImport(Libraries.ImageIO)]
    private static partial void CGImageDestinationAddImage(void* destination, void* image, void* properties);

    [LibraryImport(Libraries.ImageIO)]
    private static partial byte CGImageDestinationFinalize(void* destination);
}
