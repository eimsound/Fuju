using System.Runtime.InteropServices;
using Fuju.Apple.Typography.Interop;
using Fuju.Typography;

namespace Fuju.Apple.Typography;

/// <summary>
/// Draws single colour glyphs (Apple Color Emoji's sbix bitmaps, COLR and SVG glyphs) with Core Text into a reused
/// premultiplied RGBA bitmap context in sRGB, and cuts out tight pixel rectangles.
/// </summary>
/// <remarks>
/// <para>
/// Core Text draws every colour format itself: for sbix it picks the bitmap strike for the device size (the context's
/// transform included) and scales it, as AppKit does. The geometry is <see cref="GlyphRasterizer"/>'s: the font at its
/// logical size under a context transform scaled by the device scale, the origin at the subpixel offset, a padded box
/// that grows if ink touches its edge.
/// </para>
/// <para>
/// <b>Placement.</b> Core Text draws a bitmap glyph into its bounds rounded to whole pixels, up to three quarters of a
/// pixel beside where the glyph belongs. An sbix glyph is therefore drawn from an origin that puts the left and bottom
/// edges of its bounds on whole pixels, where rounding moves neither, and that shift is taken off the offsets returned,
/// with half of what rounding the size added. Outlines (COLR, SVG) are drawn where they fall.
/// </para>
/// <para>
/// <b>Colour space.</b> sRGB, the space images are decoded into (<c>ImageIODecoder</c>) and colours are given in, so that
/// an emoji and an image of it look the same; the Metal layer does no colour matching of its own. Bytes are R, G, B, A,
/// premultiplied, which is <see cref="Fuju.Graphics.TextureFormat.Rgba8Premultiplied"/>.
/// </para>
/// <para>
/// <b>Foreground.</b> The fill colour is the text colour, which reaches the layers of a COLR glyph drawn in "the text
/// colour"; a face with a <c>COLR</c> table is reported as using it, so that the core caches its glyphs per colour.
/// sbix bitmaps do not use it.
/// </para>
/// <para>
/// <b>Palette.</b> CPAL palette 0, whatever the appearance, as Core Text and AppKit draw: Core Text's published API has
/// no palette selection at all (<c>CTFont.h</c> names the <c>CPAL</c> table and nothing else), and Apple Color Emoji
/// has no <c>CPAL</c> table. <c>CTFontDrawGlyphs</c> with no palette requested draws palette 0 under the light and the
/// dark appearance alike, even for a font that flags other palettes for dark and light backgrounds.
/// </para>
/// </remarks>
internal sealed unsafe class ColorGlyphRasterizer : IDisposable
{
    private const int MaxRetainedSide = 512;
    private const int MaxSide = 8192;
    private const int InitialPadding = 2;
    private const uint ColrTag = 0x434F4C52; // 'COLR'
    private const uint SbixTag = 0x73626978; // 'sbix'

    private void* _space;
    private byte* _buffer;
    private void* _context;
    private int _width;
    private int _height;

    /// <summary>Rasterises one colour glyph. See <see cref="ITextSystem.RasterizeColorGlyph"/> for the conventions.</summary>
    /// <param name="font">The face at the logical size (borrowed).</param>
    /// <param name="glyph">The glyph index.</param>
    /// <param name="scale">Device pixels per logical pixel; positive and finite.</param>
    /// <param name="subpixelX">The fraction of a device pixel the origin is offset by, in [0, 1).</param>
    /// <param name="subpixelY">The fraction of a device pixel the origin is offset down by, in [0, 1).</param>
    /// <param name="foreground">The text colour, opaque.</param>
    public ColorGlyphBitmap Rasterize(void* font, ushort glyph, float scale, float subpixelX, float subpixelY, Color foreground)
    {
        CGRect bounds;
        CoreText.CTFontGetBoundingRectsForGlyphs(font, CoreText.kCTFontOrientationHorizontal, &glyph, &bounds, 1);
        if (!(bounds.Size.Width > 0 && bounds.Size.Height > 0))
            return default;

        bool usesForeground = HasTable(font, ColrTag);
        double width0 = bounds.Size.Width * scale, height0 = bounds.Size.Height * scale;
        double originX = subpixelX, originY = -(double)subpixelY; // Where the origin is drawn, y up.
        double shiftX = 0, shiftY = 0; // What is drawn, less where it belongs.
        if (HasTable(font, SbixTag))
        {
            double edgeX = (bounds.Origin.X * scale) + originX, edgeY = (bounds.Origin.Y * scale) + originY;
            shiftX = Math.Round(edgeX) - edgeX;
            shiftY = Math.Round(edgeY) - edgeY;
            originX += shiftX;
            originY += shiftY;
            shiftX += (Math.Round(width0, MidpointRounding.AwayFromZero) - width0) / 2;
            shiftY += (Math.Round(height0, MidpointRounding.AwayFromZero) - height0) / 2;
        }

        double x0 = (bounds.Origin.X * scale) + originX;
        double x1 = x0 + width0;
        double y0 = (bounds.Origin.Y * scale) + originY;
        double y1 = y0 + height0;
        for (int padding = InitialPadding; ; padding *= 4)
        {
            int left = (int)Math.Floor(x0) - padding;
            int right = (int)Math.Ceiling(x1) + padding;
            int bottom = (int)Math.Floor(y0) - padding;
            int top = (int)Math.Ceiling(y1) + padding;
            int width = right - left;
            int height = top - bottom;
            if (width > MaxSide || height > MaxSide)
                return default;

            bool temporary = !Reserve(width, height, out byte* buffer, out void* context, out int stride, out int contextHeight);
            try
            {
                // The box is the bottom rows of the context (Core Graphics is y-up from the bottom-left).
                byte* box = buffer + ((nint)(contextHeight - height) * stride);
                NativeMemory.Clear(box, (nuint)height * (nuint)stride);

                CoreGraphics.CGContextSaveGState(context);
                CoreGraphics.CGContextSetRGBFillColor(context, foreground.R, foreground.G, foreground.B, 1);
                CoreGraphics.CGContextScaleCTM(context, scale, scale);
                var origin = new CGPoint((originX - left) / scale, (originY - bottom) / scale);
                CoreText.CTFontDrawGlyphs(font, &glyph, &origin, 1, context);
                CoreGraphics.CGContextRestoreGState(context);

                if (!FindInk(box, stride, width, height, out int minX, out int minY, out int maxX, out int maxY))
                    return default;
                bool touchesEdge = minX == 0 || minY == 0 || maxX == width - 1 || maxY == height - 1;
                if (touchesEdge && padding < 64)
                    continue;

                int w = maxX - minX + 1;
                int h = maxY - minY + 1;
                byte[] pixels = GC.AllocateUninitializedArray<byte>(w * h * 4);
                for (int y = 0; y < h; y++)
                {
                    new ReadOnlySpan<byte>(box + ((nint)(minY + y) * stride) + (minX * 4), w * 4)
                        .CopyTo(pixels.AsSpan(y * w * 4, w * 4));
                }

                return new ColorGlyphBitmap(w, h, (float)(left + minX - shiftX), (float)(minY - top + shiftY), pixels, usesForeground);
            }
            finally
            {
                if (temporary)
                    Free(buffer, context);
            }
        }
    }

    /// <summary>Releases the retained context, its pixels and the colour space.</summary>
    public void Dispose()
    {
        Free(_buffer, _context);
        _buffer = null;
        _context = null;
        _width = _height = 0;
        if (_space != null)
        {
            CoreGraphics.CGColorSpaceRelease(_space);
            _space = null;
        }
    }

    private static bool HasTable(void* font, uint tag)
    {
        void* table = CoreText.CTFontCopyTable(font, tag, 0);
        if (table == null)
            return false;
        CF.Release(table);
        return true;
    }

    /// <summary>Provides a context at least this large; false if it is temporary and the caller must free it.</summary>
    private bool Reserve(int width, int height, out byte* buffer, out void* context, out int stride, out int contextHeight)
    {
        if (width <= _width && height <= _height)
        {
            buffer = _buffer;
            context = _context;
            stride = _width * 4;
            contextHeight = _height;
            return true;
        }

        int newWidth = RoundUp(Math.Max(width, _width));
        int newHeight = RoundUp(Math.Max(height, _height));
        if (newWidth > MaxRetainedSide || newHeight > MaxRetainedSide)
        {
            stride = RoundUp(width) * 4;
            contextHeight = height;
            Allocate(RoundUp(width), height, out buffer, out context);
            return false;
        }

        Free(_buffer, _context);
        _buffer = null;
        _context = null;
        _width = _height = 0;
        Allocate(newWidth, newHeight, out _buffer, out _context);
        _width = newWidth;
        _height = newHeight;
        buffer = _buffer;
        context = _context;
        stride = _width * 4;
        contextHeight = _height;
        return true;
    }

    private static int RoundUp(int value) => (value + 31) & ~31;

    private void Allocate(int width, int height, out byte* buffer, out void* context)
    {
        if (_space == null)
        {
            // The value of kCGColorSpaceSRGB is this string; the name is compared, not the pointer.
            void* name = CF.CreateString("kCGColorSpaceSRGB");
            _space = CoreGraphics.CGColorSpaceCreateWithName(name);
            CF.Release(name);
            if (_space == null)
                throw new InvalidOperationException("CGColorSpaceCreateWithName failed.");
        }

        buffer = (byte*)NativeMemory.AlignedAlloc((nuint)width * 4 * (nuint)height, 64);
        context = CoreGraphics.CGBitmapContextCreate(buffer, (nuint)width, (nuint)height, 8, (nuint)width * 4, _space,
            CoreGraphics.kCGImageAlphaPremultipliedLast | CoreGraphics.kCGBitmapByteOrder32Big);
        if (context == null)
        {
            NativeMemory.AlignedFree(buffer);
            buffer = null;
            throw new InvalidOperationException("CGBitmapContextCreate failed.");
        }

        CoreGraphics.CGContextSetAllowsAntialiasing(context, 1);
        CoreGraphics.CGContextSetShouldAntialias(context, 1);
        CoreGraphics.CGContextSetAllowsFontSubpixelPositioning(context, 1);
        CoreGraphics.CGContextSetShouldSubpixelPositionFonts(context, 1);
        CoreGraphics.CGContextSetAllowsFontSubpixelQuantization(context, 0);
        CoreGraphics.CGContextSetShouldSubpixelQuantizeFonts(context, 0);
        CoreGraphics.CGContextSetTextMatrix(context, CGAffineTransform.Identity);
    }

    private static void Free(byte* buffer, void* context)
    {
        if (context != null)
            CoreGraphics.CGContextRelease(context);
        if (buffer != null)
            NativeMemory.AlignedFree(buffer);
    }

    /// <summary>Finds the inclusive bounds of the pixels with any alpha.</summary>
    private static bool FindInk(byte* box, int stride, int width, int height, out int minX, out int minY, out int maxX, out int maxY)
    {
        minX = int.MaxValue;
        maxX = -1;
        minY = -1;
        maxY = -1;
        for (int y = 0; y < height; y++)
        {
            // A pixel with ink has a non-zero alpha; premultiplied, its other bytes are then at most that.
            var row = MemoryMarshal.Cast<byte, uint>(new ReadOnlySpan<byte>(box + ((nint)y * stride), width * 4));
            int first = row.IndexOfAnyExcept(0u);
            if (first < 0)
                continue;
            int last = row.LastIndexOfAnyExcept(0u);
            if (minY < 0)
                minY = y;
            maxY = y;
            minX = Math.Min(minX, first);
            maxX = Math.Max(maxX, last);
        }

        return maxY >= 0;
    }
}
