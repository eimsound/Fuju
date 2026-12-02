namespace Fuju.Imaging;

/// <summary>How an animation frame is combined with the canvas.</summary>
public enum FrameBlend : byte
{
    /// <summary>Drawn over the canvas (GIF, and APNG's and WebP's "over").</summary>
    Over,

    /// <summary>Replaces the canvas in its rectangle, transparent pixels included (APNG's and WebP's "source").</summary>
    Source,
}

/// <summary>What happens to a frame's rectangle after the frame has shown, before the next is drawn.</summary>
public enum FrameDisposal : byte
{
    /// <summary>The frame stays (GIF's "unspecified" and "do not dispose").</summary>
    Keep,

    /// <summary>The rectangle is cleared to transparent (GIF's "restore to background", as browsers do it).</summary>
    Background,

    /// <summary>The rectangle goes back to what it was before the frame was drawn.</summary>
    Previous,
}

/// <summary>
/// Composites the frames of a GIF, APNG or WebP animation, which store each frame as a rectangle to combine with
/// what the previous frames left, into whole frames. Works in premultiplied RGBA, the result's format.
/// </summary>
/// <param name="width">The canvas width, in pixels.</param>
/// <param name="height">The canvas height, in pixels.</param>
public sealed class FrameCompositor(int width, int height)
{
    private readonly byte[] _canvas = new byte[checked(width * height * 4)];
    private byte[]? _saved;

    /// <summary>The canvas width, in pixels.</summary>
    public int Width => width;

    /// <summary>The canvas height, in pixels.</summary>
    public int Height => height;

    /// <summary>
    /// Draws a frame's rectangle, returns a copy of the canvas as it then shows, and applies the frame's disposal for
    /// the next. Parts of the rectangle outside the canvas are ignored.
    /// </summary>
    /// <param name="pixels">The rectangle's pixels, RGBA, rows top to bottom.</param>
    /// <param name="premultiplied">Whether <paramref name="pixels"/> are premultiplied; if not, they are premultiplied here.</param>
    /// <param name="left">The rectangle's left edge on the canvas.</param>
    /// <param name="top">The rectangle's top edge on the canvas.</param>
    /// <param name="frameWidth">The rectangle's width.</param>
    /// <param name="frameHeight">The rectangle's height.</param>
    /// <param name="blend">How the rectangle is combined with the canvas.</param>
    /// <param name="disposal">What happens to the rectangle afterwards.</param>
    /// <returns>The whole canvas, premultiplied RGBA.</returns>
    public byte[] Compose(ReadOnlySpan<byte> pixels, bool premultiplied, int left, int top, int frameWidth, int frameHeight, FrameBlend blend, FrameDisposal disposal)
    {
        if (pixels.Length < frameWidth * frameHeight * 4)
            throw new ArgumentException("The pixels must be frameWidth * frameHeight * 4 bytes.", nameof(pixels));
        int x0 = Math.Max(0, left), y0 = Math.Max(0, top);
        int x1 = Math.Min(width, left + frameWidth), y1 = Math.Min(height, top + frameHeight);

        if (disposal == FrameDisposal.Previous)
        {
            _saved ??= new byte[_canvas.Length];
            _canvas.CopyTo(_saved, 0);
        }

        for (int y = y0; y < y1; y++)
        {
            int s = ((y - top) * frameWidth + (x0 - left)) * 4;
            int d = (y * width + x0) * 4;
            for (int x = x0; x < x1; x++, s += 4, d += 4)
            {
                int a = pixels[s + 3];
                int r = pixels[s], g = pixels[s + 1], b = pixels[s + 2];
                if (!premultiplied && a != 255)
                {
                    r = (r * a + 127) / 255;
                    g = (g * a + 127) / 255;
                    b = (b * a + 127) / 255;
                }

                if (blend == FrameBlend.Over && a != 255)
                {
                    if (a == 0)
                        continue;
                    int inv = 255 - a;
                    r += (_canvas[d] * inv + 127) / 255;
                    g += (_canvas[d + 1] * inv + 127) / 255;
                    b += (_canvas[d + 2] * inv + 127) / 255;
                    a += (_canvas[d + 3] * inv + 127) / 255;
                }

                _canvas[d] = (byte)Math.Min(r, 255);
                _canvas[d + 1] = (byte)Math.Min(g, 255);
                _canvas[d + 2] = (byte)Math.Min(b, 255);
                _canvas[d + 3] = (byte)Math.Min(a, 255);
            }
        }

        byte[] shown = (byte[])_canvas.Clone();
        switch (disposal)
        {
            case FrameDisposal.Background:
                for (int y = y0; y < y1; y++)
                    _canvas.AsSpan((y * width + x0) * 4, (x1 - x0) * 4).Clear();
                break;
            case FrameDisposal.Previous:
                _saved!.CopyTo(_canvas, 0);
                break;
        }

        return shown;
    }
}
