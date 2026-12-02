using System.Runtime.CompilerServices;

namespace Fuju.Imaging;

/// <summary>
/// Pixel operations shared by image decoders that do not get them from the system: sizing, premultiplying,
/// resampling, orientation and frame timing. All of them run on any thread.
/// </summary>
public static class ImagePixels
{
    /// <summary>
    /// The size an image of <paramref name="intrinsic"/> pixels is decoded at to cover <paramref name="desired"/>:
    /// the smallest size with the image's aspect ratio that is at least the desired size in both dimensions, and
    /// never larger than the image. A zero or negative desired dimension places no demand on that dimension;
    /// <c>default</c> gives the full size.
    /// </summary>
    public static PixelSize CoverSize(PixelSize intrinsic, PixelSize desired)
    {
        if (intrinsic.Width <= 0 || intrinsic.Height <= 0)
            return intrinsic;
        double sx = desired.Width > 0 ? (double)desired.Width / intrinsic.Width : 0;
        double sy = desired.Height > 0 ? (double)desired.Height / intrinsic.Height : 0;
        double s = Math.Max(sx, sy);
        if (s <= 0 || s >= 1)
            return intrinsic;

        // The dimension that sets the scale is met exactly; the other is rounded up so that it still covers.
        int width = sx >= sy ? desired.Width : (int)Math.Ceiling(intrinsic.Width * s - 1e-9);
        int height = sy >= sx ? desired.Height : (int)Math.Ceiling(intrinsic.Height * s - 1e-9);
        return new PixelSize(Math.Clamp(width, 1, intrinsic.Width), Math.Clamp(height, 1, intrinsic.Height));
    }

    /// <summary>
    /// How long an animation frame shows, from the delay its file gives: a delay of 10 ms or less shows for 100 ms,
    /// as browsers do (many files say zero and mean "as fast as is reasonable").
    /// </summary>
    /// <param name="milliseconds">The delay the file gives.</param>
    public static int FrameDuration(int milliseconds) => milliseconds <= 10 ? 100 : milliseconds;

    /// <summary>Premultiplies straight-alpha RGBA pixels in place.</summary>
    public static void Premultiply(Span<byte> rgba)
    {
        for (int i = 0; i + 3 < rgba.Length; i += 4)
        {
            int a = rgba[i + 3];
            if (a == 255)
                continue;
            if (a == 0)
            {
                rgba[i] = rgba[i + 1] = rgba[i + 2] = 0;
                continue;
            }

            rgba[i] = Mul(rgba[i], a);
            rgba[i + 1] = Mul(rgba[i + 1], a);
            rgba[i + 2] = Mul(rgba[i + 2], a);
        }
    }

    /// <summary>Expands RGB pixels to opaque RGBA.</summary>
    /// <param name="rgb">Three bytes per pixel.</param>
    /// <param name="rgba">Receives four bytes per pixel; as many pixels as <paramref name="rgb"/> holds.</param>
    public static void ExpandRgb(ReadOnlySpan<byte> rgb, Span<byte> rgba)
    {
        int pixels = rgb.Length / 3;
        if (rgba.Length < pixels * 4)
            throw new ArgumentException("The destination is too small.", nameof(rgba));
        for (int p = 0, s = 0, d = 0; p < pixels; p++, s += 3, d += 4)
        {
            rgba[d] = rgb[s];
            rgba[d + 1] = rgb[s + 1];
            rgba[d + 2] = rgb[s + 2];
            rgba[d + 3] = 255;
        }
    }

    /// <summary>
    /// Resamples premultiplied RGBA pixels to a smaller (or equal) size by area averaging: each destination pixel
    /// is the average of the source area it covers, which neither aliases nor blurs more than it must. Enlarging
    /// is not supported; the framework never decodes above an image's size.
    /// </summary>
    /// <param name="source">The source pixels, premultiplied RGBA, rows top to bottom.</param>
    /// <param name="width">The source width.</param>
    /// <param name="height">The source height.</param>
    /// <param name="targetWidth">The destination width, from 1 to <paramref name="width"/>.</param>
    /// <param name="targetHeight">The destination height, from 1 to <paramref name="height"/>.</param>
    /// <returns>The destination pixels; <paramref name="source"/> itself, copied, if the size is unchanged.</returns>
    public static byte[] Downsample(ReadOnlySpan<byte> source, int width, int height, int targetWidth, int targetHeight)
    {
        if (source.Length != width * height * 4)
            throw new ArgumentException("The source must be width * height * 4 bytes.", nameof(source));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(targetWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(targetHeight);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(targetWidth, width);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(targetHeight, height);
        if (targetWidth == width && targetHeight == height)
            return source.ToArray();

        var result = new byte[targetWidth * targetHeight * 4];
        float sx = (float)targetWidth / width;
        float sy = (float)targetHeight / height;

        // Each source row is resampled horizontally once and spread over the one or two destination rows it
        // overlaps, with weights that are the overlap in destination pixels; a destination row's weights sum to one.
        var row = new float[targetWidth * 4];
        var current = new float[targetWidth * 4];
        var next = new float[targetWidth * 4];
        int currentRow = 0;
        for (int y = 0; y < height; y++)
        {
            ResampleRow(source.Slice(y * width * 4, width * 4), row, sx);
            float y0 = y * sy;
            float y1 = (y + 1) * sy;
            int j = Math.Min((int)y0, targetHeight - 1);
            while (j > currentRow)
            {
                Store(current, result.AsSpan(currentRow * targetWidth * 4, targetWidth * 4));
                (current, next) = (next, current);
                Array.Clear(next);
                currentRow++;
            }

            float split = j + 1;
            if (y1 <= split || j + 1 >= targetHeight)
            {
                Accumulate(current, row, y1 - y0);
            }
            else
            {
                Accumulate(current, row, split - y0);
                Accumulate(next, row, y1 - split);
            }
        }

        while (currentRow < targetHeight)
        {
            Store(current, result.AsSpan(currentRow * targetWidth * 4, targetWidth * 4));
            (current, next) = (next, current);
            Array.Clear(next);
            currentRow++;
        }

        return result;
    }

    private static void ResampleRow(ReadOnlySpan<byte> source, float[] row, float sx)
    {
        Array.Clear(row);
        int targetWidth = row.Length / 4;
        int width = source.Length / 4;
        if (targetWidth == width)
        {
            for (int i = 0; i < source.Length; i++)
                row[i] = source[i];
            return;
        }

        for (int x = 0; x < width; x++)
        {
            float x0 = x * sx;
            float x1 = (x + 1) * sx;
            int j = Math.Min((int)x0, targetWidth - 1);
            int s = x * 4;
            float split = j + 1;
            if (x1 <= split || j + 1 >= targetWidth)
            {
                float w = x1 - x0;
                int d = j * 4;
                row[d] += source[s] * w;
                row[d + 1] += source[s + 1] * w;
                row[d + 2] += source[s + 2] * w;
                row[d + 3] += source[s + 3] * w;
            }
            else
            {
                float w0 = split - x0;
                float w1 = x1 - split;
                int d = j * 4;
                row[d] += source[s] * w0;
                row[d + 1] += source[s + 1] * w0;
                row[d + 2] += source[s + 2] * w0;
                row[d + 3] += source[s + 3] * w0;
                row[d + 4] += source[s] * w1;
                row[d + 5] += source[s + 1] * w1;
                row[d + 6] += source[s + 2] * w1;
                row[d + 7] += source[s + 3] * w1;
            }
        }

        // Weights so far are in destination pixels per source pixel; a destination pixel's sum is one.
    }

    private static void Accumulate(float[] into, float[] row, float weight)
    {
        for (int i = 0; i < into.Length; i++)
            into[i] += row[i] * weight;
    }

    private static void Store(float[] values, Span<byte> into)
    {
        for (int i = 0; i < values.Length; i += 4)
        {
            // Premultiplied: no colour may exceed alpha after rounding.
            byte a = ToByte(values[i + 3]);
            into[i] = Math.Min(ToByte(values[i]), a);
            into[i + 1] = Math.Min(ToByte(values[i + 1]), a);
            into[i + 2] = Math.Min(ToByte(values[i + 2]), a);
            into[i + 3] = a;
        }
    }

    /// <summary>
    /// Applies an EXIF orientation (1 to 8) to RGBA pixels: the result is the upright image, whose width and height
    /// are swapped for orientations 5 to 8. Orientation 1, or an unknown value, returns <paramref name="pixels"/> itself.
    /// </summary>
    /// <param name="pixels">The pixels as stored, four bytes each.</param>
    /// <param name="width">The stored width.</param>
    /// <param name="height">The stored height.</param>
    /// <param name="orientation">The EXIF orientation tag's value.</param>
    public static byte[] Orient(byte[] pixels, int width, int height, int orientation)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        if (orientation is < 2 or > 8)
            return pixels;
        var result = new byte[pixels.Length];
        bool swap = orientation >= 5;
        int outWidth = swap ? height : width;
        Span<uint> source = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(pixels);
        Span<uint> target = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(result);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                // Where the stored pixel (x, y) lands in the upright image.
                (int ox, int oy) = orientation switch
                {
                    2 => (width - 1 - x, y),
                    3 => (width - 1 - x, height - 1 - y),
                    4 => (x, height - 1 - y),
                    5 => (y, x),
                    6 => (height - 1 - y, x),
                    7 => (height - 1 - y, width - 1 - x),
                    _ => (y, width - 1 - x),
                };
                target[oy * outWidth + ox] = source[y * width + x];
            }
        }

        return result;
    }

    /// <summary>Turns premultiplied pixels into premultiplied white at their alpha: an image's coverage, for drawing tinted.</summary>
    internal static void ToCoverage(Span<byte> pixels)
    {
        for (int i = 0; i + 3 < pixels.Length; i += 4)
        {
            byte a = pixels[i + 3];
            pixels[i] = a;
            pixels[i + 1] = a;
            pixels[i + 2] = a;
        }
    }

    /// <summary>Whether an EXIF orientation swaps width and height.</summary>
    public static bool SwapsAxes(int orientation) => orientation is >= 5 and <= 8;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte Mul(int c, int a) => (byte)((c * a + 127) / 255);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte ToByte(float v) => v <= 0 ? (byte)0 : v >= 255 ? (byte)255 : (byte)(v + 0.5f);
}
