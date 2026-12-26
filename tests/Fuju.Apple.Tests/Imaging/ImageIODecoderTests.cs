using Fuju.Apple.Imaging;
using Fuju.Imaging;

namespace Fuju.Apple.Tests.Imaging;

/// <summary>
/// <see cref="ImageIODecoder"/> against the corpus in <c>tests/data/images</c>: covering decode size and
/// truncated JPEG/GIF guards.
/// </summary>
[TestClass]
public sealed class ImageIODecoderTests
{
    private static readonly ImageIODecoder Decoder = new();

    internal static byte[] Load(string name) => File.ReadAllBytes(Path.Combine(TestPaths.ImageDirectory, name));

    [TestMethod]
    public void TheResultCoversTheDesiredSizeInBothDimensions()
    {
        byte[] data = Load("quadrants.png");
        // Both limiting axes, a fractional thumbnail (19 x 14.25) and the full-size limit.
        foreach ((int w, int h) in new[] { (1, 1), (16, 6), (19, 1), (1, 16), (64, 46) })
        {
            var desired = new PixelSize(w, h);
            PixelSize cover = ImagePixels.CoverSize(new PixelSize(64, 48), desired);
            DecodedImage image = Decoder.Decode(data, desired, CancellationToken.None);
            Assert.IsTrue(image.Width >= cover.Width && image.Height >= cover.Height,
                $"desired {w} x {h}: cover {cover.Width} x {cover.Height}, got {image.Width} x {image.Height}");
            Assert.IsTrue(image.Width <= 64 && image.Height <= 48);
        }
    }

    [TestMethod]
    public void IsTruncatedDetectsIncompleteJpegAndGifAndToleratesTrailingPadding()
    {
        byte[] jpeg = Load("quadrants.jpg");
        Assert.IsFalse(ImageIODecoder.IsTruncated(jpeg));
        Assert.IsTrue(ImageIODecoder.IsTruncated(jpeg.AsSpan(0, jpeg.Length - 2)), "JPEG missing EOI marker");
        byte[] paddedJpeg = [.. jpeg, 0, 0, 0, 0];
        Assert.IsFalse(ImageIODecoder.IsTruncated(paddedJpeg), "JPEG allows trailing padding bytes after EOI");
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.Decode(jpeg[..^2], default, CancellationToken.None));

        byte[] gif = Load("anim.gif");
        Assert.IsFalse(ImageIODecoder.IsTruncated(gif));
        Assert.IsTrue(ImageIODecoder.IsTruncated(gif.AsSpan(0, gif.Length - 1)), "GIF missing 0x3B trailer");
        byte[] paddedGif = [.. gif, 0, 0];
        Assert.IsFalse(ImageIODecoder.IsTruncated(paddedGif), "GIF allows trailing NUL padding after trailer");
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.Decode(gif[..^1], default, CancellationToken.None));
    }
}
