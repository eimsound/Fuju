using Fuju.Graphics;

namespace Fuju.Testing;

/// <summary>
/// The conversion of a video frame's Y'CbCr samples to opaque RGBA that the GPU renderers make in a pass of their own
/// (<c>yuv_fragment</c>), on the CPU: each pixel's luma at its texel and its chroma sampled bilinearly at the pixel's
/// centre in the half-size plane, clamped to the edge, multiplied by <see cref="VideoColorimetry.ToRgbMatrix"/>'s rows.
/// </summary>
internal static class VideoConversion
{
    /// <summary>Converts NV12 planes into premultiplied (opaque) RGBA, rows tightly packed.</summary>
    public static void Nv12(ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, int width, int height,
        VideoColorimetry colorimetry, Span<byte> rgba)
    {
        int chromaWidth = (width + 1) / 2, chromaHeight = (height + 1) / 2;
        if (lumaStride < width || luma.Length < (long)lumaStride * (height - 1) + width)
            throw new ArgumentException("The luma plane is smaller than its rows and stride require.", nameof(luma));
        if (chromaStride < chromaWidth * 2 || chroma.Length < (long)chromaStride * (chromaHeight - 1) + chromaWidth * 2)
            throw new ArgumentException("The chroma plane is smaller than its rows and stride require.", nameof(chroma));

        Span<float> m = stackalloc float[12];
        colorimetry.ToRgbMatrix(m);
        const float s = 1f / 255;
        for (int y = 0; y < height; y++)
        {
            // The pixel's centre in the chroma plane, less half a texel: where the bilinear sample's four texels start.
            float cy = ((y + 0.5f) / height * chromaHeight) - 0.5f;
            int cy0 = (int)MathF.Floor(cy);
            float ty = cy - cy0;
            int row0 = Math.Clamp(cy0, 0, chromaHeight - 1) * chromaStride, row1 = Math.Clamp(cy0 + 1, 0, chromaHeight - 1) * chromaStride;
            for (int x = 0; x < width; x++)
            {
                float cx = ((x + 0.5f) / width * chromaWidth) - 0.5f;
                int cx0 = (int)MathF.Floor(cx);
                float tx = cx - cx0;
                int c0 = Math.Clamp(cx0, 0, chromaWidth - 1) * 2, c1 = Math.Clamp(cx0 + 1, 0, chromaWidth - 1) * 2;
                float cb = Bilinear(chroma[row0 + c0], chroma[row0 + c1], chroma[row1 + c0], chroma[row1 + c1], tx, ty) * s;
                float cr = Bilinear(chroma[row0 + c0 + 1], chroma[row0 + c1 + 1], chroma[row1 + c0 + 1], chroma[row1 + c1 + 1], tx, ty) * s;
                Store(m, luma[y * lumaStride + x] * s, cb, cr, rgba.Slice((y * width + x) * 4, 4));
            }
        }
    }

    private static float Bilinear(float a, float b, float c, float d, float tx, float ty)
    {
        float top = a + (b - a) * tx;
        float bottom = c + (d - c) * tx;
        return top + (bottom - top) * ty;
    }

    /// <summary>One pixel: (Y', Cb, Cr, 1) by the matrix's rows, clamped, opaque.</summary>
    internal static void Store(ReadOnlySpan<float> m, float luma, float cb, float cr, Span<byte> pixel)
    {
        pixel[0] = Quantise(m[0] * luma + m[1] * cb + m[2] * cr + m[3]);
        pixel[1] = Quantise(m[4] * luma + m[5] * cb + m[6] * cr + m[7]);
        pixel[2] = Quantise(m[8] * luma + m[9] * cb + m[10] * cr + m[11]);
        pixel[3] = 255;
    }

    private static byte Quantise(float v) => (byte)(Math.Clamp(v, 0f, 1f) * 255 + 0.5f);
}
