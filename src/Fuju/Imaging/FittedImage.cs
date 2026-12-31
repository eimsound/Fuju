using Fuju.Platform;

namespace Fuju.Imaging;

/// <summary>An image decoded for something the system draws (a tray icon, a notification), with its natural size.</summary>
internal sealed class FittedImage(DecodedImage image, Size size)
{
    /// <summary>The image, whose first frame is used.</summary>
    public DecodedImage Image { get; } = image;

    /// <summary>The image's size in logical pixels.</summary>
    public Size Size { get; } = size;

    /// <summary>
    /// Reads an image and decodes it to fit <paramref name="box"/>, keeping its aspect ratio; a decoder may give more
    /// pixels than asked for, unless <paramref name="exact"/>. Off the UI thread.
    /// </summary>
    public static async Task<FittedImage> Decode(ImageSource source, PixelSize box, int scale, IPlatform platform, bool exact = false)
    {
        EncodedImage encoded = await source.Data.ReadAsync(Math.Max(scale, 1), CancellationToken.None).ConfigureAwait(false);
        ReadOnlySpan<byte> data = encoded.Data.Span;
        SourceInfo info = source.ReadInfo(data, platform);
        float fit = Math.Min((float)Math.Max(box.Width, 1) / info.Width, (float)Math.Max(box.Height, 1) / info.Height);
        var desired = new PixelSize(Math.Max(1, (int)MathF.Round(info.Width * fit)), Math.Max(1, (int)MathF.Round(info.Height * fit)));
        DecodedImage image = source.Decode(data, desired, monochrome: false, platform, CancellationToken.None);
        if (exact && (image.Width > desired.Width || image.Height > desired.Height))
        {
            int width = Math.Min(image.Width, desired.Width), height = Math.Min(image.Height, desired.Height);
            byte[] pixels = ImagePixels.Downsample(image.Frames[0].Pixels, image.Width, image.Height, width, height);
            image = new DecodedImage(width, height, image.IntrinsicWidth, image.IntrinsicHeight, [new ImageFrame(pixels, 0)]);
        }

        return new FittedImage(image, new Size(info.Width / encoded.Scale, info.Height / encoded.Scale));
    }
}
