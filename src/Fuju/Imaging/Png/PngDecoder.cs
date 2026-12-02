using Fuju.Imaging.Png;

namespace Fuju.Imaging;

/// <summary>
/// A PNG and APNG decoder written in C#, for platforms without a system decoder (Linux, through
/// <see cref="NativeImageDecoder"/>, and the web) and as the tests' platform-independent reference.
/// </summary>
/// <remarks>
/// <para>
/// It reads every colour type and bit depth of the specification (grey, RGB, palette, grey with alpha, RGBA at
/// 1, 2, 4, 8 and 16 bits as each allows), <c>tRNS</c> transparency, Adam7 interlacing and APNG animations
/// (<c>acTL</c>, <c>fcTL</c>, <c>fdAT</c>), composited with <see cref="FrameCompositor"/>. 16-bit samples are
/// rounded to 8 bits.
/// </para>
/// <para>
/// Colour: an <c>iCCP</c> profile of the matrix/TRC kind (RGB or grey, ICC v2 or v4), else <c>gAMA</c> with
/// <c>cHRM</c>, converts the colours to sRGB; the <c>sRGB</c> chunk, and no colour chunk at all, mean sRGB. A
/// profile that is only lookup tables is treated as sRGB. Out-of-gamut colours are clipped. <c>cICP</c> (HDR
/// signalling) is not read: such an image shows its stored values as if they were sRGB.
/// </para>
/// <para>
/// <c>eXIf</c> orientation is applied. <c>pHYs</c> is ignored: as in WinUI, an image's pixel density does not set
/// its logical size; a high-density variant is chosen by its name (<c>@2x</c>) instead.
/// </para>
/// <para>
/// Robustness: the signature, every chunk's length and the CRC of every critical chunk are checked (an ancillary
/// chunk with a wrong CRC is ignored); an unknown critical chunk, a missing palette, an invalid filter type and
/// damaged or short image data fail with <see cref="ImageDecodeException"/>. An image of more than 2^28 pixels
/// (1 GiB of RGBA) is refused before anything is inflated, and an animation whose frames would take more than
/// 1 GiB at the requested size likewise. A damaged APNG animation shows as its still image, as browsers do.
/// </para>
/// </remarks>
public sealed class PngDecoder : IImageDecoder
{
    private const long MaxOutputBytes = 1L << 30;

    /// <summary>Whether data starts with the PNG signature.</summary>
    public static bool IsPng(ReadOnlySpan<byte> data) => PngFile.HasSignature(data);

    /// <inheritdoc/>
    public ImageInfo ReadInfo(ReadOnlySpan<byte> data)
    {
        PngFile file = PngFile.Read(data, headerOnly: false);
        bool swap = ImagePixels.SwapsAxes(file.Orientation);
        return new ImageInfo(swap ? file.Height : file.Width, swap ? file.Width : file.Height, file.IsAnimated);
    }

    /// <inheritdoc/>
    public DecodedImage Decode(ReadOnlySpan<byte> data, PixelSize desiredSize, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        PngFile file = PngFile.Read(data, headerOnly: false);
        PngColor? color = PngColor.Create(file, data);
        byte[]? palette = Palette(file, color);

        int orientation = file.Orientation;
        bool swap = ImagePixels.SwapsAxes(orientation);
        var upright = new PixelSize(swap ? file.Height : file.Width, swap ? file.Width : file.Height);
        PixelSize cover = ImagePixels.CoverSize(upright, desiredSize);
        int storedWidth = swap ? cover.Height : cover.Width;
        int storedHeight = swap ? cover.Width : cover.Height;

        if (!file.IsAnimated)
        {
            byte[] pixels = PngRaster.Decode(file, data, file.ImageData, file.Width, file.Height, palette, cancellationToken);
            if (palette is null)
                color?.Apply(pixels);
            byte[] frame = Finish(pixels, file.Width, file.Height, storedWidth, storedHeight, orientation);
            return new DecodedImage(cover.Width, cover.Height, upright.Width, upright.Height, [new ImageFrame(frame, 0)]);
        }

        if ((long)cover.Width * cover.Height * 4 * file.Frames.Count > MaxOutputBytes)
            throw new ImageDecodeException("The PNG animation is too large to decode.");
        var compositor = new FrameCompositor(file.Width, file.Height);
        var frames = new ImageFrame[file.Frames.Count];
        for (int i = 0; i < frames.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ApngFrame control = file.Frames[i];
            byte[] pixels = i == 0 && file.ImageDataIsFirstFrame
                ? PngRaster.Decode(file, data, file.ImageData, file.Width, file.Height, palette, cancellationToken)
                : PngRaster.Decode(file, data, control.Data, control.Width, control.Height, palette, cancellationToken);
            if (palette is null)
                color?.Apply(pixels);
            ImagePixels.Premultiply(pixels);

            // The first frame's "previous" is the transparent canvas, which is what "background" leaves.
            FrameDisposal disposal = i == 0 && control.Disposal == FrameDisposal.Previous ? FrameDisposal.Background : control.Disposal;
            byte[] canvas = compositor.Compose(pixels, premultiplied: true, control.Left, control.Top, control.Width, control.Height, control.Blend, disposal);
            byte[] shown = Resize(canvas, file.Width, file.Height, storedWidth, storedHeight);
            frames[i] = new ImageFrame(ImagePixels.Orient(shown, storedWidth, storedHeight, orientation), control.DelayMilliseconds);
        }

        return new DecodedImage(cover.Width, cover.Height, upright.Width, upright.Height, frames, file.Plays);
    }

    /// <summary>
    /// The still image's pixels as stored (no orientation, no resampling), straight alpha; for tests, which compare
    /// them with another decoder's.
    /// </summary>
    internal static byte[] DecodeStraight(ReadOnlySpan<byte> data, bool convertColors, out int width, out int height)
    {
        PngFile file = PngFile.Read(data, headerOnly: false);
        PngColor? color = convertColors ? PngColor.Create(file, data) : null;
        byte[]? palette = Palette(file, color);
        byte[] pixels = PngRaster.Decode(file, data, file.ImageData, file.Width, file.Height, palette, CancellationToken.None);
        if (palette is null)
            color?.Apply(pixels);
        width = file.Width;
        height = file.Height;
        return pixels;
    }

    private static byte[]? Palette(PngFile file, PngColor? color)
    {
        if (file.ColorType != 3)
            return null;
        byte[] palette = PngRaster.ExpandPalette(file);
        color?.Apply(palette);
        return palette;
    }

    private static byte[] Finish(byte[] straight, int width, int height, int targetWidth, int targetHeight, int orientation)
    {
        ImagePixels.Premultiply(straight);
        byte[] resized = Resize(straight, width, height, targetWidth, targetHeight);
        return ImagePixels.Orient(resized, targetWidth, targetHeight, orientation);
    }

    private static byte[] Resize(byte[] pixels, int width, int height, int targetWidth, int targetHeight) =>
        targetWidth == width && targetHeight == height ? pixels : ImagePixels.Downsample(pixels, width, height, targetWidth, targetHeight);
}
