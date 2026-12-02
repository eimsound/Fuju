using System.Runtime.InteropServices;

namespace Fuju.Linux.Tests.Typography;

/// <summary>
/// A reference rendering of colour glyphs: cairo's FreeType backend (cairo 1.18 draws COLR version 1 itself and scales
/// CBDT and sbix bitmaps that FreeType loads with <c>FT_LOAD_COLOR</c>), loaded at run time from the system's libcairo
/// and libfreetype, which both test images have. Unhinted, grey anti-aliasing, so that it draws what the font says.
/// </summary>
internal sealed unsafe class CairoReference : IDisposable
{
    private const int FT_LOAD_NO_HINTING = 1 << 1;
    private const int FT_LOAD_COLOR = 1 << 20;

    private readonly nint _cairo;
    private readonly nint _freetype;
    private readonly nint _fontFace;

    private readonly delegate* unmanaged<int, int, int, nint> _imageSurfaceCreate;
    private readonly delegate* unmanaged<nint, nint> _create;
    private readonly delegate* unmanaged<nint, nint, void> _setFontFace;
    private readonly delegate* unmanaged<nint, double, void> _setFontSize;
    private readonly delegate* unmanaged<nint, nint, void> _setFontOptions;
    private readonly delegate* unmanaged<nint, CairoGlyph*, int, void> _showGlyphs;
    private readonly delegate* unmanaged<nint, void> _flush;
    private readonly delegate* unmanaged<nint, byte*> _getData;
    private readonly delegate* unmanaged<nint, int> _getStride;
    private readonly delegate* unmanaged<nint, void> _destroy;
    private readonly delegate* unmanaged<nint, void> _surfaceDestroy;
    private readonly nint _options;

    [StructLayout(LayoutKind.Sequential)]
    private struct CairoGlyph
    {
        public nuint Index;
        public double X;
        public double Y;
    }

    public CairoReference(string fontPath, int index = 0)
    {
        _cairo = NativeLibrary.Load("libcairo.so.2");
        _freetype = NativeLibrary.Load("libfreetype.so.6");
        var init = (delegate* unmanaged<nint*, int>)NativeLibrary.GetExport(_freetype, "FT_Init_FreeType");
        var newFace = (delegate* unmanaged<nint, byte*, nint, nint*, int>)NativeLibrary.GetExport(_freetype, "FT_New_Face");
        nint library, face;
        if (init(&library) != 0)
            throw new InvalidOperationException("FT_Init_FreeType failed");
        byte[] path = System.Text.Encoding.UTF8.GetBytes(fontPath + "\0");
        fixed (byte* p = path)
        {
            if (newFace(library, p, index, &face) != 0)
                throw new InvalidOperationException("FT_New_Face failed for " + fontPath);
        }

        var forFace = (delegate* unmanaged<nint, int, nint>)Export("cairo_ft_font_face_create_for_ft_face");
        _fontFace = forFace(face, FT_LOAD_COLOR | FT_LOAD_NO_HINTING);
        _imageSurfaceCreate = (delegate* unmanaged<int, int, int, nint>)Export("cairo_image_surface_create");
        _create = (delegate* unmanaged<nint, nint>)Export("cairo_create");
        _setFontFace = (delegate* unmanaged<nint, nint, void>)Export("cairo_set_font_face");
        _setFontSize = (delegate* unmanaged<nint, double, void>)Export("cairo_set_font_size");
        _setFontOptions = (delegate* unmanaged<nint, nint, void>)Export("cairo_set_font_options");
        _showGlyphs = (delegate* unmanaged<nint, CairoGlyph*, int, void>)Export("cairo_show_glyphs");
        _flush = (delegate* unmanaged<nint, void>)Export("cairo_surface_flush");
        _getData = (delegate* unmanaged<nint, byte*>)Export("cairo_image_surface_get_data");
        _getStride = (delegate* unmanaged<nint, int>)Export("cairo_image_surface_get_stride");
        _destroy = (delegate* unmanaged<nint, void>)Export("cairo_destroy");
        _surfaceDestroy = (delegate* unmanaged<nint, void>)Export("cairo_surface_destroy");
        _options = ((delegate* unmanaged<nint>)Export("cairo_font_options_create"))();
        ((delegate* unmanaged<nint, int, void>)Export("cairo_font_options_set_antialias"))(_options, 2);   // CAIRO_ANTIALIAS_GRAY
        ((delegate* unmanaged<nint, int, void>)Export("cairo_font_options_set_hint_style"))(_options, 1);  // CAIRO_HINT_STYLE_NONE
        ((delegate* unmanaged<nint, int, void>)Export("cairo_font_options_set_hint_metrics"))(_options, 1); // CAIRO_HINT_METRICS_OFF
    }

    private nint Export(string name) => NativeLibrary.GetExport(_cairo, name);

    /// <summary>
    /// Draws a glyph at <paramref name="pixelsPerEm"/> with its origin at (<paramref name="originX"/>, <paramref name="originY"/>)
    /// of a transparent <paramref name="width"/> by <paramref name="height"/> canvas; returns premultiplied RGBA rows.
    /// </summary>
    public byte[] Draw(ushort glyph, float pixelsPerEm, int width, int height, int originX, int originY)
    {
        nint surface = _imageSurfaceCreate(0, width, height); // CAIRO_FORMAT_ARGB32
        nint cr = _create(surface);
        _setFontFace(cr, _fontFace);
        _setFontSize(cr, pixelsPerEm);
        _setFontOptions(cr, _options);
        var g = new CairoGlyph { Index = glyph, X = originX, Y = originY };
        _showGlyphs(cr, &g, 1);
        _flush(surface);
        byte* data = _getData(surface);
        int stride = _getStride(surface);
        byte[] rgba = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            uint* row = (uint*)(data + ((nint)y * stride));
            for (int x = 0; x < width; x++)
            {
                uint argb = row[x];
                int i = ((y * width) + x) * 4;
                rgba[i] = (byte)(argb >> 16);
                rgba[i + 1] = (byte)(argb >> 8);
                rgba[i + 2] = (byte)argb;
                rgba[i + 3] = (byte)(argb >> 24);
            }
        }

        _destroy(cr);
        _surfaceDestroy(surface);
        return rgba;
    }

    public void Dispose()
    {
        ((delegate* unmanaged<nint, void>)Export("cairo_font_face_destroy"))(_fontFace);
        ((delegate* unmanaged<nint, void>)Export("cairo_font_options_destroy"))(_options);
        // The FreeType face and library stay: cairo's font caches may still hold the face.
    }
}
