using System.Runtime.InteropServices;
using Fuju.Typography;
using Fuju.Windows.Interop;
using Fuju.Windows.Typography.Interop;

namespace Fuju.Windows.Typography;

/// <summary>
/// Rasterises glyph runs with <c>IDWriteGlyphRunAnalysis</c> into a reused native buffer and cuts out tight,
/// corrected coverage masks.
/// </summary>
/// <remarks>
/// Coordinates: the analysis is created with the run's origin at device position <c>(subpixelX, subpixelY)</c>, so the
/// texture bounds DirectWrite reports are already the mask's offsets from the pixel containing the glyph origin, y
/// down. The glyph is rasterised at an em size of <c>size * scale</c> device pixels with no
/// transform. Glyphs too large for DirectWrite's texture limit are rasterised smaller and scaled up (see
/// <see cref="Rasterize"/>).
/// </remarks>
internal sealed unsafe class GlyphRasterizer : IDisposable
{
    /// <summary>Masks larger than this on a side are refused; no legitimate glyph is that large.</summary>
    private const int MaxSide = 16384;

    /// <summary>Below this em size in device pixels a glyph's texture is always small enough for DirectWrite.</summary>
    private const float MinReducedEmSize = 128;

    private static readonly GlyphBitmap Empty = new(0, 0, 0, 0, []);

    private readonly DWriteFactory* _factory;
    private readonly GlyphRendering _rendering;
    private byte* _buffer;
    private nuint _capacity;

    /// <param name="factory">The factory (borrowed; must outlive the rasteriser).</param>
    /// <param name="rendering">The rendering decisions.</param>
    public GlyphRasterizer(DWriteFactory* factory, GlyphRendering rendering)
    {
        _factory = factory;
        _rendering = rendering;
    }

    /// <summary>Rasterises one glyph. See <see cref="ITextSystem.RasterizeGlyph"/> for the conventions.</summary>
    /// <param name="face">The face (borrowed).</param>
    /// <param name="glyph">The glyph index.</param>
    /// <param name="emSize">The em size in device pixels; positive and finite.</param>
    /// <param name="subpixelX">The fraction of a device pixel the origin is offset by, in [0, 1).</param>
    /// <param name="subpixelY">The fraction of a device pixel the origin is offset down by, in [0, 1).</param>
    public GlyphBitmap Rasterize(IDWriteFontFace5* face, ushort glyph, float emSize, float subpixelX, float subpixelY)
    {
        float advance = 0;
        var run = new DWRITE_GLYPH_RUN
        {
            FontFace = face->AsFontFace,
            FontEmSize = emSize,
            GlyphCount = 1,
            GlyphIndices = &glyph,
            GlyphAdvances = &advance,
        };

        if (RasterizeRun(&run, subpixelX, subpixelY, out RECT bounds))
        {
            return Cut(_buffer, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top, bounds.Left, bounds.Top);
        }

        // DirectWrite returns no texture at all when the texture would exceed about 2^19 pixels, whatever
        // the transform. Such glyphs are rasterised at half
        // the size, as often as needed, and scaled up: softer than a direct rendering, but present.
        for (float factor = 2; emSize / factor >= MinReducedEmSize; factor *= 2)
        {
            run.FontEmSize = emSize / factor;
            if (RasterizeRun(&run, subpixelX / factor, subpixelY / factor, out bounds))
            {
                return Upscale(bounds, (int)factor);
            }
        }

        return Empty;
    }

    /// <summary>
    /// Scales the texture in the buffer up by an integer factor with bilinear filtering and cuts out the mask.
    /// A device pixel centred at <c>x + 0.5</c> samples the reduced texture at <c>(x + 0.5) / factor</c>, on either axis:
    /// the glyph origin sits at the subpixel offset in device pixels and at that offset over <c>factor</c> in the reduced
    /// texture.
    /// </summary>
    private GlyphBitmap Upscale(RECT reduced, int factor)
    {
        int sourceWidth = reduced.Right - reduced.Left;
        int sourceHeight = reduced.Bottom - reduced.Top;
        int left = (reduced.Left * factor) - factor;
        int top = (reduced.Top * factor) - factor;
        int width = (sourceWidth + 2) * factor;
        int height = (sourceHeight + 2) * factor;
        byte* scaled = (byte*)NativeMemory.Alloc((nuint)width * (nuint)height);
        try
        {
            for (int y = 0; y < height; y++)
            {
                double v = ((top + y + 0.5) / factor) - reduced.Top - 0.5;
                int y0 = (int)Math.Floor(v);
                double ty = v - y0;
                for (int x = 0; x < width; x++)
                {
                    double u = ((left + x + 0.5) / factor) - reduced.Left - 0.5;
                    int x0 = (int)Math.Floor(u);
                    double tx = u - x0;
                    double a = Sample(x0, y0, sourceWidth, sourceHeight);
                    double b = Sample(x0 + 1, y0, sourceWidth, sourceHeight);
                    double c = Sample(x0, y0 + 1, sourceWidth, sourceHeight);
                    double d = Sample(x0 + 1, y0 + 1, sourceWidth, sourceHeight);
                    double value = ((a + ((b - a) * tx)) * (1 - ty)) + ((c + ((d - c) * tx)) * ty);
                    scaled[((nint)y * width) + x] = (byte)Math.Clamp((int)(value + 0.5), 0, 255);
                }
            }

            return Cut(scaled, width, height, left, top);
        }
        finally
        {
            NativeMemory.Free(scaled);
        }
    }

    private double Sample(int x, int y, int width, int height) =>
        (uint)x < (uint)width && (uint)y < (uint)height ? _buffer[((nint)y * width) + x] : 0;

    /// <summary>Cuts the tight mask out of a linear coverage image whose top-left pixel is at (<paramref name="left"/>, <paramref name="top"/>), applying the correction.</summary>
    private GlyphBitmap Cut(byte* image, int width, int height, int left, int top)
    {
        if (!FindInk(image, width, height, out int minX, out int minY, out int maxX, out int maxY))
        {
            return Empty;
        }

        int maskWidth = maxX - minX + 1;
        int maskHeight = maxY - minY + 1;
        byte[] coverage = GC.AllocateUninitializedArray<byte>(maskWidth * maskHeight);
        ReadOnlySpan<byte> correct = _rendering.Correct;
        for (int y = 0; y < maskHeight; y++)
        {
            byte* row = image + ((nint)(minY + y) * width) + minX;
            Span<byte> target = coverage.AsSpan(y * maskWidth, maskWidth);
            for (int x = 0; x < maskWidth; x++)
            {
                target[x] = correct[row[x]];
            }
        }

        return new GlyphBitmap(maskWidth, maskHeight, left + minX, top + minY, coverage);
    }

    /// <summary>
    /// Rasterises a glyph run into the internal buffer as uncorrected linear coverage, <c>bounds</c> wide and
    /// high, rows tightly packed. Returns false if the run has no ink. The buffer stays valid until the next call.
    /// </summary>
    /// <param name="run">The run, with its em size, advances and offsets in device pixels.</param>
    /// <param name="originX">The run's origin in device pixels.</param>
    /// <param name="originY">The run's baseline in device pixels.</param>
    /// <param name="bounds">The texture's bounds in device pixels relative to the coordinate origin.</param>
    /// <param name="transform">An optional transform from the run's coordinates to device pixels.</param>
    internal bool RasterizeRun(DWRITE_GLYPH_RUN* run, float originX, float originY, out RECT bounds, DWRITE_MATRIX* transform = null)
    {
        bounds = default;
        IDWriteGlyphRunAnalysis* analysis;
        Com.Check(
            _factory->CreateGlyphRunAnalysis(
                run, transform, GlyphRendering.RenderingMode, GlyphRendering.MeasuringMode, GlyphRendering.GridFitMode,
                GlyphRendering.AntialiasMode, originX, originY, &analysis),
            "IDWriteFactory2::CreateGlyphRunAnalysis");
        try
        {
            RECT rect;
            Com.Check(analysis->GetAlphaTextureBounds(GlyphRendering.TextureType, &rect), "IDWriteGlyphRunAnalysis::GetAlphaTextureBounds");
            int width = rect.Right - rect.Left;
            int height = rect.Bottom - rect.Top;
            if (width <= 0 || height <= 0)
            {
                return false;
            }

            if (width > MaxSide || height > MaxSide)
            {
                throw new ArgumentOutOfRangeException(nameof(run), "The glyph is too large to rasterise.");
            }

            nuint size = (nuint)width * (nuint)height;
            if (size > _capacity)
            {
                NativeMemory.Free(_buffer);
                _buffer = null;
                _capacity = 0;
                nuint capacity = Math.Max(size, 4096);
                _buffer = (byte*)NativeMemory.Alloc(capacity);
                _capacity = capacity;
            }

            Com.Check(analysis->CreateAlphaTexture(GlyphRendering.TextureType, &rect, _buffer, (uint)size), "IDWriteGlyphRunAnalysis::CreateAlphaTexture");
            bounds = rect;
            return true;
        }
        finally
        {
            Com.Release(analysis);
        }
    }

    /// <summary>The buffer <see cref="RasterizeRun"/> filled.</summary>
    internal byte* Buffer => _buffer;

    /// <summary>Frees the buffer.</summary>
    public void Dispose()
    {
        NativeMemory.Free(_buffer);
        _buffer = null;
        _capacity = 0;
    }

    /// <summary>Finds the inclusive bounds of the non-zero pixels in a tightly packed image.</summary>
    private static bool FindInk(byte* image, int width, int height, out int minX, out int minY, out int maxX, out int maxY)
    {
        minX = int.MaxValue;
        maxX = -1;
        minY = -1;
        maxY = -1;
        for (int y = 0; y < height; y++)
        {
            var row = new ReadOnlySpan<byte>(image + ((nint)y * width), width);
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
