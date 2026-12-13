using Fuju.Graphics;
using Fuju.Testing;

namespace Fuju.TestSupport;

/// <summary>
/// Checks of how a renderer turns a video frame's samples into RGB (<see cref="IRenderer.CreateVideoTexture"/>): NV12
/// planes and YUY2 pairs of an odd size, rows padded past their samples, in each matrix and range, drawn texel for pixel
/// against what <see cref="SoftwareRenderer"/> draws from the same samples, whose conversion is written out on the CPU.
/// </summary>
internal static class VideoChecks
{
    private const int Size = 32;

    // Odd in both directions, so that the last chroma column and row and the last pair stand for one pixel.
    private const int Width = 13, Height = 9;

    private static readonly VideoColorimetry[] s_colorimetries =
    [
        new(VideoColorMatrix.Bt601, VideoColorRange.Limited),
        new(VideoColorMatrix.Bt709, VideoColorRange.Full),
        new(VideoColorMatrix.Bt2020, VideoColorRange.Limited),
    ];

    public static void AVideoFrameIsConvertedAsTheSoftwareRendererConvertsIt(Func<IRenderer> create)
    {
        using IRenderer renderer = create();
        using var reference = new SoftwareRenderer();
        Assert.IsTrue(renderer.SupportsVideoTextures, "The renderer draws video textures.");
        foreach (VideoPixelFormat format in new[] { VideoPixelFormat.Nv12, VideoPixelFormat.Yuy2 })
        {
            TextureId texture = renderer.CreateVideoTexture(new PixelSize(Width, Height), format);
            TextureId expected = reference.CreateVideoTexture(new PixelSize(Width, Height), format);
            for (int frame = 0; frame < s_colorimetries.Length; frame++)
            {
                // A new frame in each colorimetry, so that a conversion that ran once and never again shows.
                VideoColorimetry colorimetry = s_colorimetries[frame];
                Write(renderer, texture, format, frame, colorimetry);
                Write(reference, expected, format, frame, colorimetry);
                Same(Render(reference, expected), Render(renderer, texture), tolerance: 3, $"{format}, {colorimetry.Matrix} {colorimetry.Range}, frame {frame}");
            }

            renderer.DestroyTexture(texture);
            reference.DestroyTexture(expected);
        }
    }

    public static void AVideoTextureOfTheOtherFormatRefusesAFrame(Func<IRenderer> create)
    {
        using IRenderer renderer = create();
        TextureId nv12 = renderer.CreateVideoTexture(new PixelSize(4, 4), VideoPixelFormat.Nv12);
        TextureId yuy2 = renderer.CreateVideoTexture(new PixelSize(4, 4), VideoPixelFormat.Yuy2);
        byte[] samples = new byte[64];
        var colorimetry = new VideoColorimetry(VideoColorMatrix.Bt709, VideoColorRange.Limited);
        Assert.ThrowsExactly<ArgumentException>(() => renderer.UpdateVideoTexture(nv12, samples, 8, colorimetry));
        Assert.ThrowsExactly<ArgumentException>(() => renderer.UpdateVideoTexture(yuy2, samples, 4, samples, 4, colorimetry));
    }

    /// <summary>Writes frame <paramref name="frame"/>'s samples, no two alike, in rows seven bytes longer than their samples.</summary>
    private static void Write(IRenderer renderer, TextureId texture, VideoPixelFormat format, int frame, VideoColorimetry colorimetry)
    {
        const int padding = 7;
        if (format == VideoPixelFormat.Nv12)
        {
            int chromaWidth = (Width + 1) / 2, chromaHeight = (Height + 1) / 2;
            int lumaStride = Width + padding, chromaStride = chromaWidth * 2 + padding;
            byte[] luma = Samples(lumaStride * Height, frame, lumaStride, Width);
            byte[] chroma = Samples(chromaStride * chromaHeight, frame + 5, chromaStride, chromaWidth * 2);
            renderer.UpdateVideoTexture(texture, luma, lumaStride, chroma, chromaStride, colorimetry);
        }
        else
        {
            int pairs = (Width + 1) / 2, stride = pairs * 4 + padding;
            renderer.UpdateVideoTexture(texture, Samples(stride * Height, frame, stride, pairs * 4), stride, colorimetry);
        }
    }

    /// <summary>Samples over the whole 0..255 range, varying along rows and down columns; the padding is 0xEE.</summary>
    private static byte[] Samples(int length, int seed, int stride, int rowBytes)
    {
        byte[] data = new byte[length];
        for (int i = 0; i < length; i++)
        {
            int x = i % stride, y = i / stride;
            data[i] = x < rowBytes ? (byte)((x * 53 + y * 91 + seed * 37 + 11) % 256) : (byte)0xEE;
        }
        return data;
    }

    private static byte[] Render(IRenderer renderer, TextureId texture)
    {
        var scene = new Scene();
        scene.Add(new PolySprite
        {
            Texture = texture, Bounds = new Rect(3, 2, Width, Height), Source = new Rect(0, 0, Width, Height),
            Tint = Color.White, Nearest = 1, Alpha = TextureAlpha.Opaque,
        });
        scene.Finish();
        byte[] pixels = new byte[Size * Size * 4];
        renderer.RenderToPixels(scene, new PixelSize(Size, Size), Color.Rgb(12, 12, 40), pixels);
        return pixels;
    }

    private static void Same(byte[] expected, byte[] actual, int tolerance, string what)
    {
        for (int i = 0; i < expected.Length; i++)
        {
            if (Math.Abs(expected[i] - actual[i]) > tolerance)
                Assert.Fail($"{what}: pixel ({i / 4 % Size}, {i / 4 / Size}) channel {i % 4} is {actual[i]}, the software renderer's conversion gives {expected[i]}");
        }
    }
}
