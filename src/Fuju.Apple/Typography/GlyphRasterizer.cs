using System.Runtime.InteropServices;
using Fuju.Apple.Typography.Interop;
using Fuju.Typography;

namespace Fuju.Apple.Typography;

/// <summary>
/// Draws single glyphs into a reused alpha-only bitmap context and cuts out tight coverage masks.
/// </summary>
/// <remarks>
/// <para>
/// Coordinates: Core Graphics is y-up with the origin at the bottom-left of the context; the mask is
/// y-down. The glyph is drawn with its origin at device position
/// <c>(-left + subpixelX, -bottom - subpixelY)</c> from the bottom-left of a box of the context, where <c>left</c> and <c>bottom</c> are the integer device
/// offsets of the box's edges from the pixel containing the glyph origin. Because the box is the bottom
/// rows of the context, box row <c>r</c> (top to bottom) is context memory row <c>contextHeight - h + r</c>.
/// </para>
/// <para>
/// The font is used at its logical size and the context's transform is scaled by the device scale, rather
/// than using a font of <c>size * scale</c> points: the system font's optical size and tracking depend on the
/// point size, so only this draws the outlines that shaping measured.
/// </para>
/// </remarks>
internal sealed unsafe class GlyphRasterizer : IDisposable
{
    /// <summary>Contexts up to this many pixels on a side are kept for reuse; larger ones are temporary.</summary>
    private const int MaxRetainedSide = 1024;

    /// <summary>Masks larger than this on a side are refused; no legitimate glyph is that large.</summary>
    private const int MaxSide = 16384;

    /// <summary>Initial margin, in device pixels, between the outline bounds and the drawing box.</summary>
    private const int InitialPadding = 2;

    private static readonly GlyphBitmap Empty = new(0, 0, 0, 0, []);

    private byte* _buffer;
    private void* _context;
    private int _width;
    private int _height;

    /// <summary>Rasterises one glyph. See <see cref="ITextSystem.RasterizeGlyph"/> for the conventions.</summary>
    /// <param name="font">The face at the logical size (borrowed).</param>
    /// <param name="glyph">The glyph index.</param>
    /// <param name="scale">Device pixels per logical pixel; positive and finite.</param>
    /// <param name="subpixelX">The fraction of a device pixel the origin is offset by, in [0, 1).</param>
    /// <param name="subpixelY">The fraction of a device pixel the origin is offset down by, in [0, 1).</param>
    /// <param name="tone">The font smoothing to draw with (<see cref="GlyphRendering.ToneOf"/>).</param>
    public GlyphBitmap Rasterize(void* font, ushort glyph, float scale, float subpixelX, float subpixelY, int tone)
    {
        CGRect bounds;
        CoreText.CTFontGetBoundingRectsForGlyphs(font, CoreText.kCTFontOrientationHorizontal, &glyph, &bounds, 1);
        if (!(bounds.Size.Width > 0 && bounds.Size.Height > 0))
        {
            return Empty;
        }

        // Core Text fits a small glyph to the pixel rows when its baseline is within about 1/1000 of a pixel of one, and
        // only then: a baseline kept 1/256 of a pixel off is drawn from the same outline as at every other position.
        double down = Math.Clamp((double)subpixelY, 1 / 256d, 255 / 256d);
        double x0 = (bounds.Origin.X * scale) + subpixelX;
        double x1 = ((bounds.Origin.X + bounds.Size.Width) * scale) + subpixelX;
        double y0 = (bounds.Origin.Y * scale) - down;
        double y1 = ((bounds.Origin.Y + bounds.Size.Height) * scale) - down;

        // The outline bounds do not include anti-aliasing and smoothing dilation, and are not guaranteed
        // tight for every font, so draw into a padded box and grow the padding if ink touches its edge.
        for (int padding = InitialPadding; ; padding *= 4)
        {
            int left = (int)Math.Floor(x0) - padding;
            int right = (int)Math.Ceiling(x1) + padding;
            int bottom = (int)Math.Floor(y0) - padding;
            int top = (int)Math.Ceiling(y1) + padding;
            int width = right - left;
            int height = top - bottom;
            if (width > MaxSide || height > MaxSide)
            {
                throw new ArgumentOutOfRangeException(nameof(scale), "The glyph is too large to rasterise.");
            }

            bool temporary = !Reserve(width, height, out byte* buffer, out void* context, out int stride, out int contextHeight);
            try
            {
                byte* box = buffer + ((nint)(contextHeight - height) * stride);
                NativeMemory.Clear(box, (nuint)height * (nuint)stride);

                CoreGraphics.CGContextSaveGState(context);
                GlyphRendering.SetTone(context, tone);
                CoreGraphics.CGContextScaleCTM(context, scale, scale);
                var origin = new CGPoint(((double)subpixelX - left) / scale, (-down - bottom) / scale);
                CoreText.CTFontDrawGlyphs(font, &glyph, &origin, 1, context);
                CoreGraphics.CGContextRestoreGState(context);

                if (!FindInk(box, stride, width, height, out int minX, out int minY, out int maxX, out int maxY))
                {
                    return Empty;
                }

                bool touchesEdge = minX == 0 || minY == 0 || maxX == width - 1 || maxY == height - 1;
                if (touchesEdge && padding < 64)
                {
                    continue;
                }

                int maskWidth = maxX - minX + 1;
                int maskHeight = maxY - minY + 1;
                byte[] coverage = GC.AllocateUninitializedArray<byte>(maskWidth * maskHeight);
                for (int y = 0; y < maskHeight; y++)
                {
                    new ReadOnlySpan<byte>(box + ((nint)(minY + y) * stride) + minX, maskWidth)
                        .CopyTo(coverage.AsSpan(y * maskWidth, maskWidth));
                }

                // Box row 0 is `top` device pixels above the baseline; y-down offsets are negative above it.
                return new GlyphBitmap(maskWidth, maskHeight, left + minX, minY - top, coverage);
            }
            finally
            {
                if (temporary)
                {
                    Free(buffer, context);
                }
            }
        }
    }

    /// <summary>Releases the retained context and its pixels.</summary>
    public void Dispose()
    {
        Free(_buffer, _context);
        _buffer = null;
        _context = null;
        _width = 0;
        _height = 0;
    }

    /// <summary>
    /// Provides a context at least <paramref name="width"/> by <paramref name="height"/> pixels. Returns
    /// false if the context is temporary and must be freed by the caller.
    /// </summary>
    private bool Reserve(int width, int height, out byte* buffer, out void* context, out int stride, out int contextHeight)
    {
        if (width <= _width && height <= _height)
        {
            buffer = _buffer;
            context = _context;
            stride = _width;
            contextHeight = _height;
            return true;
        }

        int newWidth = RoundUp(Math.Max(width, _width));
        int newHeight = RoundUp(Math.Max(height, _height));
        if (newWidth > MaxRetainedSide || newHeight > MaxRetainedSide)
        {
            stride = RoundUp(width);
            contextHeight = height;
            Allocate(stride, contextHeight, out buffer, out context);
            return false;
        }

        Free(_buffer, _context);
        _buffer = null;
        _context = null;
        _width = 0;
        _height = 0;
        Allocate(newWidth, newHeight, out _buffer, out _context);
        _width = newWidth;
        _height = newHeight;
        buffer = _buffer;
        context = _context;
        stride = _width;
        contextHeight = _height;
        return true;
    }

    private static int RoundUp(int value) => (value + 63) & ~63;

    private static void Allocate(int width, int height, out byte* buffer, out void* context)
    {
        buffer = (byte*)NativeMemory.AlignedAlloc((nuint)width * (nuint)height, 64);
        context = CoreGraphics.CGBitmapContextCreate(
            buffer, (nuint)width, (nuint)height, 8, (nuint)width, null, CoreGraphics.kCGImageAlphaOnly);
        if (context == null)
        {
            NativeMemory.AlignedFree(buffer);
            buffer = null;
            throw new InvalidOperationException("CGBitmapContextCreate failed.");
        }

        GlyphRendering.Configure(context);
    }

    private static void Free(byte* buffer, void* context)
    {
        if (context != null)
        {
            CoreGraphics.CGContextRelease(context);
        }

        if (buffer != null)
        {
            NativeMemory.AlignedFree(buffer);
        }
    }

    /// <summary>Finds the inclusive bounds of the non-zero pixels in a box.</summary>
    private static bool FindInk(byte* box, int stride, int width, int height, out int minX, out int minY, out int maxX, out int maxY)
    {
        minX = int.MaxValue;
        maxX = -1;
        minY = -1;
        maxY = -1;
        for (int y = 0; y < height; y++)
        {
            var row = new ReadOnlySpan<byte>(box + ((nint)y * stride), width);
            int first = row.IndexOfAnyExcept((byte)0);
            if (first < 0)
            {
                continue;
            }

            int last = row.LastIndexOfAnyExcept((byte)0);
            if (minY < 0)
            {
                minY = y;
            }

            maxY = y;
            minX = Math.Min(minX, first);
            maxX = Math.Max(maxX, last);
        }

        return maxY >= 0;
    }
}
