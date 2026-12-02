using Fuju.Graphics;
using Fuju.Typography;
using Fuju.Typography.Rasterization;

namespace Fuju.Tests.PathCoverage;

/// <summary>
/// The exact area coverage of a filled path, for tests that check a path's shape rather than how a renderer draws it: an
/// encoded icon against its source, a stroked centre line against a drawn outline. A path of several layers (see
/// <c>VectorPath.FromEncoded</c>) has each layer filled on its own and composited, each at its alpha, source over.
/// </summary>
internal static class ExactCoverage
{
    public static GlyphBitmap Fill(VectorPath path, in OutlineTransform transform) => Fill(new OutlineRasterizer(), path, transform);

    public static GlyphBitmap Fill(OutlineRasterizer rasterizer, VectorPath path, in OutlineTransform transform)
    {
        rasterizer.EvenOdd = path.FillRule == FillRule.EvenOdd;
        if (!path.HasLayers)
        {
            rasterizer.Begin(transform);
            rasterizer.Append(path.Commands, path.Coordinates);
            return rasterizer.Finish();
        }

        int count = path.LayerCount;
        var masks = new GlyphBitmap[count];
        var alphas = new byte[count];
        int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
        for (int i = 0; i < count; i++)
        {
            path.GetLayer(i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates, out alphas[i]);
            rasterizer.Begin(transform);
            rasterizer.Append(verbs, coordinates);
            GlyphBitmap mask = rasterizer.Finish();
            masks[i] = mask;
            if (mask.Width <= 0 || mask.Height <= 0)
                continue;
            left = Math.Min(left, mask.Left);
            top = Math.Min(top, mask.Top);
            right = Math.Max(right, mask.Left + mask.Width);
            bottom = Math.Max(bottom, mask.Top + mask.Height);
        }

        if (right <= left || bottom <= top)
            return new GlyphBitmap(0, 0, 0, 0, []);
        int width = right - left, height = bottom - top;
        var output = new byte[width * height];
        for (int i = 0; i < count; i++)
        {
            GlyphBitmap mask = masks[i];
            int alpha = alphas[i];
            for (int y = 0; y < mask.Height; y++)
            {
                ReadOnlySpan<byte> source = mask.Coverage.AsSpan(y * mask.Width, mask.Width);
                Span<byte> target = output.AsSpan((mask.Top - top + y) * width + mask.Left - left, mask.Width);
                for (int x = 0; x < source.Length; x++)
                {
                    int c = alpha == 255 ? source[x] : (source[x] * alpha + 127) / 255;
                    int d = target[x];
                    target[x] = (byte)(d + c - (d * c + 127) / 255);
                }
            }
        }

        return new GlyphBitmap(width, height, left, top, output);
    }
}
