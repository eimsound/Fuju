using System.Runtime.InteropServices;
using Fuju.Typography;
using Fuju.Windows.Interop;
using Fuju.Windows.Typography.Interop;

namespace Fuju.Windows.Typography;

/// <summary>
/// Draws single colour glyphs with Direct2D's colour-font rendering into a software (WIC) bitmap and cuts out tight,
/// premultiplied RGBA rectangles.
/// </summary>
/// <remarks>
/// <para>
/// <b>Route.</b> Windows 11's Segoe UI Emoji is a COLR version 1 font: of its 3,487 colour glyphs only 159 also have
/// version 0 layers, so translating a run into COLRv0 layers (<c>IDWriteFactory8::TranslateColorGlyphRun</c>) and
/// filling each layer's mask with its palette colour would leave nearly every emoji blank. Its paint graphs
/// (gradients, compositing, transforms, clips) are drawn by Direct2D, which is how Windows' own applications draw
/// them: <c>ID2D1DeviceContext7::DrawPaintGlyphRun</c> for a COLRv1 glyph, <c>ID2D1DeviceContext7::DrawGlyphRunWithColorSupport</c>
/// for the other colour formats (COLRv0 layers, PNG, JPEG, TIFF and BGRA bitmaps, SVG), both on a software render
/// target over a premultiplied BGRA WIC bitmap (<c>ID2D1Factory::CreateWicBitmapRenderTarget</c>), so no GPU device is
/// involved and the result does not depend on the renderer. DirectWrite's own
/// <c>IDWriteBitmapRenderTarget3</c>, which would avoid Direct2D, is not implemented by Windows' DirectWrite
/// (only by DWriteCore): querying for it fails on Windows 11 26H2.
/// </para>
/// <para>
/// <b>Without <c>ID2D1DeviceContext7</c></b> (Windows 10, whose render target does not implement it) there is no
/// renderer for paint graphs, so the paint reader is not asked and a glyph is a colour glyph only if
/// <c>TranslateColorGlyphRun</c> finds it in an older format (<c>IDWriteFactory4</c>'s where the factory is not an
/// <c>IDWriteFactory8</c>). Such a glyph is drawn layer by layer, from the runs <c>TranslateColorGlyphRun</c> gives: COLRv0
/// layers and outlines with <c>ID2D1RenderTarget::DrawGlyphRun</c> in the layer's palette colour or the text colour,
/// bitmaps with <c>ID2D1DeviceContext4::DrawColorBitmapGlyphRun</c>, SVG with <c>DrawSvgGlyphRun</c> (both skipped
/// where the target is not an <c>ID2D1DeviceContext4</c> either). A glyph of a colour face with none of these
/// formats is rasterised as a mask of its outline, like any other glyph; one that has no layers when it is drawn
/// anyway is drawn as its outline in the text colour.
/// </para>
/// <para>
/// <b>Geometry.</b> The glyph is drawn at an em size of <c>size * scale</c> device pixels (the target's DPI is 96, so
/// a DIP is a pixel), with its origin at <c>(left + subpixelX, baseline + subpixelY)</c> of a box with a margin of half an em (more
/// if ink touches the edge), and the ink is cut out tight; offsets are from the pixel containing the origin,
/// y down, as for masks. Text anti-aliasing is grayscale, and neither the outlines of a
/// layer nor a bitmap is moved onto whole pixels.
/// </para>
/// <para>
/// <b>Colour.</b> Direct2D blends in sRGB-encoded premultiplied BGRA; the bytes are reordered to RGBA. The text colour
/// is the brush, which reaches the parts of a glyph in "the text colour"; whether a glyph has any is read from the
/// face's paint reader (<c>DWRITE_PAINT_ATTRIBUTES_USES_TEXT_COLOR</c>) or, for other formats, from its layers.
/// </para>
/// <para>
/// <b>Palette.</b> CPAL palette 0, whatever the theme, as Windows does. Every Direct2D and DirectWrite entry point
/// takes the palette as an explicit <c>colorPaletteIndex</c> argument ("the index used to select a color palette
/// within a color font"; <c>TranslateColorGlyphRun</c>: "zero-based index of the color palette to use") with no
/// theme input, and XAML's <c>TextBlock</c> has only <c>IsColorFontEnabled</c>. <c>DrawTextLayout</c> with
/// <c>D2D1_DRAW_TEXT_OPTIONS_ENABLE_COLOR_FONT</c> draws palette 0, not a palette the font flags for light
/// backgrounds. Segoe UI Emoji has a single palette (CPAL version 0, no
/// palette types), so there is nothing to choose for it in any case.
/// </para>
/// <para>
/// <b>Detection.</b> <see cref="IsColorGlyph"/> asks the face's paint reader first (<c>IDWritePaintReader::SetCurrentGlyph</c>,
/// about 2 µs), which knows every COLRv1 glyph and, at this feature level, every COLRv0 one; only a glyph without a
/// paint graph (a bitmap or SVG glyph, or a plain outline in a colour face) goes on to <c>TranslateColorGlyphRun</c>,
/// which builds a run enumerator and is much slower.
/// </para>
/// <para>
/// <b>Cost.</b> The factory, the WIC bitmap, the render target and the brush are created on the first colour glyph and
/// kept (the bitmap up to 512 pixels on a side); each glyph then costs one draw and one copy of its box. The draw is
/// almost all of it: Direct2D realises a glyph at a size once, whatever its pixel size, and draws it again much
/// faster. A Direct2D device context on a Direct3D 11 device is no faster, needs a readback, and antialiases
/// differently; Direct2D and DirectWrite serialise drawing on several threads. A window therefore draws one new glyph a
/// frame itself and has <see cref="ColorGlyphQueue"/> draw the others beside its frames.
/// </para>
/// </remarks>
internal sealed unsafe class ColorGlyphRasterizer : IDisposable
{
    private const int MaxRetainedSide = 512;
    private const int MaxSide = 4096;

    /// <summary>What the render target is asked as (<see cref="_route"/>).</summary>
    private const byte RouteUnknown = 0, RouteRenderTarget = 1, RouteDeviceContext4 = 4, RouteDeviceContext7 = 7;

    private readonly DWriteFactory* _factory;
    private readonly GlyphRendering _rendering;
    private readonly bool _factory8;
    private readonly bool _withoutDeviceContext7;
    private ID2D1Factory1* _d2d;
    private void* _wic;
    private void* _bitmap;
    private ID2D1RenderTarget* _target; // As the interface _route names; each derives from ID2D1RenderTarget.
    private byte _route;
    private ID2D1SolidColorBrush* _brush;
    private int _width;
    private int _height;
    private byte[] _copy = [];
    private nint[] _readers = new nint[8]; // IDWritePaintReader* per face id; -1 where the face has none.

    /// <param name="factory">The DirectWrite factory (borrowed).</param>
    /// <param name="factory8">Whether <paramref name="factory"/> is an <c>IDWriteFactory8</c>.</param>
    /// <param name="rendering">The rendering decisions.</param>
    /// <param name="withoutDeviceContext7">Draws as where the system has no <c>ID2D1DeviceContext7</c>, for tests.</param>
    public ColorGlyphRasterizer(DWriteFactory* factory, bool factory8, GlyphRendering rendering, bool withoutDeviceContext7 = false)
    {
        _factory = factory;
        _rendering = rendering;
        _factory8 = factory8;
        _withoutDeviceContext7 = withoutDeviceContext7;
    }

    /// <summary>
    /// Whether a glyph of a colour face has a colour representation (a COLR paint graph or layers, SVG or a bitmap):
    /// the paint reader's answer, or for a glyph without a paint graph, <c>TranslateColorGlyphRun</c>'s, which fails with
    /// <c>DWRITE_E_NOCOLOR</c> for a plain outline. (<c>IDWriteFontFace4::GetGlyphImageFormats</c> was tried and reports
    /// no formats at all for Segoe UI Emoji's glyphs on Windows 11, not even outlines.)
    /// </summary>
    /// <exception cref="COMException">DirectWrite failed for another reason.</exception>
    public bool IsColorGlyph(IDWriteFontFace5* face, int faceId, ushort glyph, float emSize)
    {
        if (UsesPaintTree(face, faceId, glyph, out _))
            return true;
        int hr = TranslateColorGlyph(face, glyph, emSize, GlyphRendering.ColorGlyphImageFormats);
        if (hr == DW.DWRITE_E_NOCOLOR)
            return false;

        // Anything else is a failure of the call itself: guessing either way would blank or misdraw whole faces.
        Com.Check(hr, "TranslateColorGlyphRun");
        return true;
    }

    /// <summary>The HRESULT of <c>TranslateColorGlyphRun</c> for one glyph and some formats: <c>S_OK</c> for a colour glyph, <c>DWRITE_E_NOCOLOR</c> otherwise.</summary>
    public int TranslateColorGlyph(IDWriteFontFace5* face, ushort glyph, float emSize, int formats)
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
        void* layers = null;
        int hr = Translate(default, &run, formats, &layers);
        Com.Release(layers);
        return hr;
    }

    /// <summary>
    /// <c>TranslateColorGlyphRun</c> of the factory there is: <c>IDWriteFactory8</c>'s, or <c>IDWriteFactory4</c>'s,
    /// which knows no paint graphs and is not asked for them.
    /// </summary>
    private int Translate(D2D1_POINT_2F origin, DWRITE_GLYPH_RUN* run, int formats, void** layers) =>
        _factory8
            ? _factory->TranslateColorGlyphRun(origin, run, null, formats, DW.DWRITE_PAINT_FEATURE_LEVEL_COLR_V1, GlyphRendering.MeasuringMode, null, 0, layers)
            : _factory->TranslateColorGlyphRun4(origin, run, null, formats & ~DW.DWRITE_GLYPH_IMAGE_FORMATS_COLR_PAINT_TREE, GlyphRendering.MeasuringMode, null, 0, layers);

    /// <summary>Rasterises one colour glyph. See <see cref="ITextSystem.RasterizeColorGlyph"/> for the conventions.</summary>
    /// <param name="face">The face (borrowed).</param>
    /// <param name="faceId">The face's id, for the cached paint reader.</param>
    /// <param name="glyph">The glyph index.</param>
    /// <param name="emSize">The em size in device pixels.</param>
    /// <param name="subpixelX">The origin's offset within its pixel, in [0, 1).</param>
    /// <param name="subpixelY">The origin's offset within its pixel, in [0, 1).</param>
    /// <param name="foreground">The text colour.</param>
    public ColorGlyphBitmap Rasterize(IDWriteFontFace5* face, int faceId, ushort glyph, float emSize, float subpixelX, float subpixelY, Color foreground)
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
        bool paintTree = UsesPaintTree(face, faceId, glyph, out bool usesForeground);
        if (!paintTree)
            usesForeground = LayersUseForeground(&run);

        for (float margin = MathF.Max(emSize * 0.5f, 4); ; margin *= 2)
        {
            int left = (int)MathF.Ceiling(margin);
            int top = (int)MathF.Ceiling(emSize + margin);
            int width = (int)MathF.Ceiling(emSize + (2 * margin)) + 1;
            int height = (int)MathF.Ceiling(emSize + (2 * margin)) + 1;
            if (width > MaxSide || height > MaxSide)
                return default;

            bool temporary = Reserve(width, height);
            try
            {
                var color = new D2D1_COLOR_F { R = foreground.R, G = foreground.G, B = foreground.B, A = 1 };
                _brush->SetColor(&color);
                var clip = new D2D_RECT_F { Right = width, Bottom = height };
                var clear = default(D2D1_COLOR_F);
                var origin = new D2D1_POINT_2F { X = left + subpixelX, Y = top + subpixelY };
                _target->BeginDraw();
                _target->PushAxisAlignedClip(&clip, DW.D2D1_ANTIALIAS_MODE_ALIASED);
                _target->Clear(&clear);
                if (paintTree)
                    ((ID2D1DeviceContext7*)_target)->DrawPaintGlyphRun(origin, &run, _brush, 0, GlyphRendering.MeasuringMode);
                else if (_route == RouteDeviceContext7)
                    ((ID2D1DeviceContext7*)_target)->DrawGlyphRunWithColorSupport(origin, &run, null, _brush, null, 0, GlyphRendering.MeasuringMode, DW.D2D1_COLOR_BITMAP_GLYPH_SNAP_OPTION_DISABLE);
                else
                    DrawLayers(origin, &run, color);
                _target->PopAxisAlignedClip();
                Com.Check(_target->EndDraw(null, null), "ID2D1RenderTarget::EndDraw");

                int bytes = width * height * 4;
                if (_copy.Length < bytes)
                    _copy = new byte[Math.Max(bytes, _copy.Length * 2)];
                var rect = new WICRect { X = 0, Y = 0, Width = width, Height = height };
                fixed (byte* copy = _copy)
                    Com.Check(Wic.CopyPixels(_bitmap, &rect, (uint)(width * 4), (uint)bytes, copy), "IWICBitmapSource::CopyPixels");

                ReadOnlySpan<uint> pixels = MemoryMarshal.Cast<byte, uint>(_copy.AsSpan(0, bytes));
                if (!FindInk(pixels, width, height, out int minX, out int minY, out int maxX, out int maxY))
                    return default;
                bool touchesEdge = minX == 0 || minY == 0 || maxX == width - 1 || maxY == height - 1;
                if (touchesEdge && margin < emSize * 8)
                    continue;

                int w = maxX - minX + 1;
                int h = maxY - minY + 1;
                byte[] result = GC.AllocateUninitializedArray<byte>(w * h * 4);
                Span<uint> target = MemoryMarshal.Cast<byte, uint>(result.AsSpan());
                for (int y = 0; y < h; y++)
                {
                    ReadOnlySpan<uint> row = pixels.Slice(((minY + y) * width) + minX, w);
                    Span<uint> to = target.Slice(y * w, w);
                    for (int x = 0; x < w; x++)
                    {
                        // BGRA in memory (0xAARRGGBB as a little-endian word) to RGBA.
                        uint p = row[x];
                        to[x] = (p & 0xFF00FF00u) | ((p >> 16) & 0xFFu) | ((p & 0xFFu) << 16);
                    }
                }

                return new ColorGlyphBitmap(w, h, minX - left, minY - top, result, usesForeground);
            }
            finally
            {
                if (temporary)
                    ReleaseTarget();
            }
        }
    }

    /// <summary>Releases every Direct2D, WIC and DirectWrite object this rasteriser created.</summary>
    public void Dispose()
    {
        ReleaseTarget();
        Com.Release(ref _d2d);
        Com.Release(ref _wic);
        for (int i = 0; i < _readers.Length; i++)
        {
            if (_readers[i] > 0)
                Com.Release((void*)_readers[i]);
            _readers[i] = 0;
        }
    }

    /// <summary>
    /// Whether a glyph is a COLRv1 paint graph, from the face's paint reader (created once per face), and whether the
    /// graph uses the text colour.
    /// </summary>
    private bool UsesPaintTree(IDWriteFontFace5* face, int faceId, ushort glyph, out bool usesForeground)
    {
        usesForeground = false;
        if (_route == RouteUnknown)
            Reserve(1, 1); // Which interface the render target has decides whether paint graphs can be drawn.
        if (_route != RouteDeviceContext7)
            return false;
        if (faceId >= _readers.Length)
            Array.Resize(ref _readers, Math.Max(faceId + 1, _readers.Length * 2));
        if (_readers[faceId] == 0)
        {
            _readers[faceId] = -1;
            var face7 = (IDWriteFontFace7*)Com.Query(face, Iids.IDWriteFontFace7);
            if (face7 != null)
            {
                IDWritePaintReader* created = null;
                if (face7->CreatePaintReader(DW.DWRITE_GLYPH_IMAGE_FORMATS_COLR_PAINT_TREE, DW.DWRITE_PAINT_FEATURE_LEVEL_COLR_V1, &created) >= 0 && created != null)
                    _readers[faceId] = (nint)created;
                Com.Release(face7);
            }
        }

        if (_readers[faceId] <= 0)
            return false;
        byte* element = stackalloc byte[AbiSizes.DWRITE_PAINT_ELEMENT];
        D2D_RECT_F clip;
        int attributes = 0;
        var reader = (IDWritePaintReader*)_readers[faceId];
        if (reader->SetCurrentGlyph(glyph, element, AbiSizes.DWRITE_PAINT_ELEMENT, &clip, &attributes) < 0)
            return false;

        // The element's first field is its DWRITE_PAINT_TYPE; DWRITE_PAINT_TYPE_NONE (0) means no paint graph.
        if (*(int*)element == 0)
            return false;
        usesForeground = (attributes & DW.DWRITE_PAINT_ATTRIBUTES_USES_TEXT_COLOR) != 0;
        return true;
    }

    /// <summary>Whether a glyph's COLRv0 layers include one in the text colour (palette index <c>0xFFFF</c>).</summary>
    private bool LayersUseForeground(DWRITE_GLYPH_RUN* run)
    {
        void* layers = null;
        int hr = Translate(default, run, DW.DWRITE_GLYPH_IMAGE_FORMATS_COLR, &layers);
        if (hr < 0 || layers == null)
            return false;
        try
        {
            var enumerator = (IDWriteColorGlyphRunEnumerator1*)layers;
            int hasRun;
            while (enumerator->MoveNext(&hasRun) >= 0 && hasRun != 0)
            {
                DWRITE_COLOR_GLYPH_RUN1* current;
                if (enumerator->GetCurrentRun(&current) >= 0 && current->PaletteIndex == 0xFFFF)
                    return true;
            }

            return false;
        }
        finally
        {
            Com.Release(layers);
        }
    }

    /// <summary>
    /// Draws a glyph without <c>ID2D1DeviceContext7</c>, layer by layer (see the remarks), between <c>BeginDraw</c> and
    /// <c>EndDraw</c>; a glyph with no layers in those formats as its outline in the text colour.
    /// </summary>
    private void DrawLayers(D2D1_POINT_2F origin, DWRITE_GLYPH_RUN* run, D2D1_COLOR_F foreground)
    {
        void* layers = null;
        if (Translate(origin, run, GlyphRendering.ColorGlyphImageFormats, &layers) < 0 || layers == null)
        {
            _target->DrawGlyphRun(origin, run, _brush, GlyphRendering.MeasuringMode);
            return;
        }

        try
        {
            var enumerator = (IDWriteColorGlyphRunEnumerator1*)layers;
            var context4 = _route == RouteDeviceContext4 ? (ID2D1DeviceContext4*)_target : null;
            int hasRun;
            while (enumerator->MoveNext(&hasRun) >= 0 && hasRun != 0)
            {
                DWRITE_COLOR_GLYPH_RUN1* layer;
                if (enumerator->GetCurrentRun(&layer) < 0)
                    break;
                var at = new D2D1_POINT_2F { X = layer->BaselineOriginX, Y = layer->BaselineOriginY };
                int format = layer->GlyphImageFormat;
                if (format is DW.DWRITE_GLYPH_IMAGE_FORMATS_PNG or DW.DWRITE_GLYPH_IMAGE_FORMATS_JPEG or DW.DWRITE_GLYPH_IMAGE_FORMATS_TIFF or DW.DWRITE_GLYPH_IMAGE_FORMATS_PREMULTIPLIED_B8G8R8A8)
                {
                    if (context4 != null)
                        context4->DrawColorBitmapGlyphRun(format, at, &layer->GlyphRun, layer->MeasuringMode, DW.D2D1_COLOR_BITMAP_GLYPH_SNAP_OPTION_DISABLE);
                }
                else if (format == DW.DWRITE_GLYPH_IMAGE_FORMATS_SVG)
                {
                    _brush->SetColor(&foreground);
                    if (context4 != null)
                        context4->DrawSvgGlyphRun(at, &layer->GlyphRun, _brush, null, 0, layer->MeasuringMode);
                }
                else
                {
                    // A COLRv0 layer in its palette colour, or in the text colour (palette index 0xFFFF); or an outline.
                    D2D1_COLOR_F color = layer->PaletteIndex == 0xFFFF ? foreground : layer->RunColor;
                    _brush->SetColor(&color);
                    _target->DrawGlyphRun(at, &layer->GlyphRun, _brush, layer->MeasuringMode);
                }
            }
        }
        finally
        {
            Com.Release(layers);
        }
    }

    /// <summary>
    /// The render target as the newest interface used of it: <c>ID2D1DeviceContext7</c>, else <c>ID2D1DeviceContext4</c>,
    /// else itself (+1). Sets <see cref="_route"/> the first time.
    /// </summary>
    private ID2D1RenderTarget* Narrow(void* target)
    {
        if (_route is RouteUnknown or RouteDeviceContext7 && !_withoutDeviceContext7)
        {
            void* context7 = Com.Query(target, Iids.ID2D1DeviceContext7);
            if (context7 != null)
            {
                _route = RouteDeviceContext7;
                return (ID2D1RenderTarget*)context7;
            }
        }

        if (_route is RouteUnknown or RouteDeviceContext4 or RouteDeviceContext7)
        {
            void* context4 = Com.Query(target, Iids.ID2D1DeviceContext4);
            if (context4 != null)
            {
                _route = RouteDeviceContext4;
                return (ID2D1RenderTarget*)context4;
            }
        }

        _route = RouteRenderTarget;
        Com.AddRef(target);
        return (ID2D1RenderTarget*)target;
    }

    /// <summary>Provides a target at least this large; true if it is temporary and must be released after use.</summary>
    private bool Reserve(int width, int height)
    {
        if (_target != null && width <= _width && height <= _height)
            return false;
        int newWidth = Math.Max(width, _width);
        int newHeight = Math.Max(height, _height);
        bool temporary = newWidth > MaxRetainedSide || newHeight > MaxRetainedSide;
        if (temporary)
        {
            newWidth = width;
            newHeight = height;
        }

        ReleaseTarget();
        if (_d2d == null)
        {
            Guid iid = Iids.ID2D1Factory1;
            ID2D1Factory1* d2d;
            Com.Check(D2D1.D2D1CreateFactory(DW.D2D1_FACTORY_TYPE_SINGLE_THREADED, &iid, null, (void**)&d2d), "D2D1CreateFactory");
            _d2d = d2d;
            Guid clsid = WicGuids.CLSID_WICImagingFactory2;
            Guid wiid = WicIids.IWICImagingFactory;
            void* wic;
            Com.Check(Ole32.CoCreateInstance(&clsid, null, WicConstants.CLSCTX_INPROC_SERVER, &wiid, &wic), "CoCreateInstance(WICImagingFactory)");
            _wic = wic;
        }

        Guid format = WicGuids.GUID_WICPixelFormat32bppPBGRA;
        void* bitmap;
        Com.Check(Wic.CreateBitmap(_wic, (uint)newWidth, (uint)newHeight, &format, WicConstants.WICBitmapCacheOnLoad, &bitmap), "IWICImagingFactory::CreateBitmap");
        _bitmap = bitmap;
        var properties = new D2D1_RENDER_TARGET_PROPERTIES
        {
            Type = DW.D2D1_RENDER_TARGET_TYPE_SOFTWARE,
            Format = DW.DXGI_FORMAT_B8G8R8A8_UNORM,
            AlphaMode = DW.D2D1_ALPHA_MODE_PREMULTIPLIED,
        };
        void* target;
        Com.Check(_d2d->CreateWicBitmapRenderTarget(bitmap, &properties, &target), "ID2D1Factory::CreateWicBitmapRenderTarget");
        _target = Narrow(target);
        Com.Release(target);
        _target->SetTextAntialiasMode(DW.D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
        void* parameters;
        Com.Check(
            _factory->CreateCustomRenderingParams(
                _rendering.Gamma, _rendering.GrayscaleEnhancedContrast, _rendering.GrayscaleEnhancedContrast, 0, DW.DWRITE_PIXEL_GEOMETRY_FLAT,
                DW.DWRITE_RENDERING_MODE_DEFAULT, GlyphRendering.GridFitMode, &parameters),
            "IDWriteFactory2::CreateCustomRenderingParams");
        _target->SetTextRenderingParams(parameters);
        Com.Release(parameters);
        var black = new D2D1_COLOR_F { A = 1 };
        ID2D1SolidColorBrush* brush;
        Com.Check(_target->CreateSolidColorBrush(&black, null, &brush), "ID2D1RenderTarget::CreateSolidColorBrush");
        _brush = brush;
        _width = newWidth;
        _height = newHeight;
        return temporary;
    }

    private void ReleaseTarget()
    {
        Com.Release(ref _brush);
        Com.Release(ref _target);
        Com.Release(ref _bitmap);
        _width = _height = 0;
    }

    /// <summary>The inclusive bounds of the pixels with any ink in a tightly packed image.</summary>
    private static bool FindInk(ReadOnlySpan<uint> pixels, int width, int height, out int minX, out int minY, out int maxX, out int maxY)
    {
        minX = int.MaxValue;
        maxX = -1;
        minY = -1;
        maxY = -1;
        for (int y = 0; y < height; y++)
        {
            ReadOnlySpan<uint> row = pixels.Slice(y * width, width);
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

/// <summary>Sizes of header structures the text system only passes on, as the SDK headers define them.</summary>
internal static class AbiSizes
{
    /// <summary><c>sizeof(DWRITE_PAINT_ELEMENT)</c>.</summary>
    public const int DWRITE_PAINT_ELEMENT = 36;
}
