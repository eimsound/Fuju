using Fuju.Typography;
using Fuju.Windows.Typography.Interop;

namespace Fuju.Windows.Typography;

/// <summary>
/// The one place that decides how glyphs look: rendering mode, grid fitting, anti-aliasing, gamma and contrast.
/// Every glyph the text system rasterises, and the reference rendering the tests compare against, goes through here.
/// </summary>
/// <remarks>
/// <para>
/// <b>Rendering mode.</b> Always <c>DWRITE_RENDERING_MODE_NATURAL_SYMMETRIC</c>: anti-aliased in both directions,
/// with glyphs at their exact fractional position on both axes, in the natural (resolution-independent) measuring
/// mode that shaping uses. The user's ClearType choices do not change it. Outline mode, which DirectWrite
/// recommends at large sizes, cannot produce a bitmap; aliased and GDI modes would not match natural advances.
/// </para>
/// <para>
/// <b>Grid fitting.</b> Off (<c>DWRITE_GRID_FIT_MODE_DISABLED</c>), whatever the font's <c>gasp</c> table and the system
/// recommend. In the symmetric mode hinting moves outlines vertically onto whole pixels: a glyph would keep its rows
/// wherever its baseline falls inside a pixel, and change its height from one size to the next. Without it a glyph has
/// the shape its outline has at its exact position, on both axes.
/// </para>
/// <para>
/// <b>Anti-aliasing.</b> Grayscale only (<c>DWRITE_TEXT_ANTIALIAS_MODE_GRAYSCALE</c> with
/// <c>DWRITE_TEXTURE_ALIASED_1x1</c>, which then holds 8-bit coverage). No ClearType colour fringes.
/// </para>
/// <para>
/// <b>Gamma and enhanced contrast.</b> <c>CreateAlphaTexture</c> returns linear coverage, and the masks hold it as it is.
/// Direct2D does not blend that directly: it raises the coverage with the grayscale enhanced contrast and then applies an
/// alpha correction that depends on the gamma and on the text colour's brightness (the algorithm published in Windows
/// Terminal's <c>dwrite_helpers.hlsl</c> and <c>dwrite_helpers.cpp</c>, described there as DirectWrite's own). The renderer
/// does the same in the glyph shader, for the colour of each glyph (<see cref="Correction"/>, from the system's rendering
/// parameters, <c>IDWriteRenderingParams1::GetGamma</c> and <c>GetGrayscaleEnhancedContrast</c>, read once), so text of
/// every colour gets the blend that algorithm gives it (not compared here with Direct2D's own output). The thin-font boost
/// Direct2D applies to a few legacy families (Courier New and others) is not applied.
/// </para>
/// </remarks>
internal sealed unsafe class GlyphRendering
{
    public const int RenderingMode = DW.DWRITE_RENDERING_MODE_NATURAL_SYMMETRIC;
    public const int MeasuringMode = DW.DWRITE_MEASURING_MODE_NATURAL;
    public const int GridFitMode = DW.DWRITE_GRID_FIT_MODE_DISABLED;

    /// <summary>
    /// The colour glyph image formats other than COLRv1 paint graphs (<c>COLR_PAINT_TREE</c>, which the paint reader
    /// answers for) and plain outlines, for <c>TranslateColorGlyphRun</c>.
    /// </summary>
    public const int ColorGlyphImageFormats =
        DW.DWRITE_GLYPH_IMAGE_FORMATS_COLR | DW.DWRITE_GLYPH_IMAGE_FORMATS_SVG | DW.DWRITE_GLYPH_IMAGE_FORMATS_PNG |
        DW.DWRITE_GLYPH_IMAGE_FORMATS_JPEG | DW.DWRITE_GLYPH_IMAGE_FORMATS_TIFF | DW.DWRITE_GLYPH_IMAGE_FORMATS_PREMULTIPLIED_B8G8R8A8;
    public const int AntialiasMode = DW.DWRITE_TEXT_ANTIALIAS_MODE_GRAYSCALE;
    public const int TextureType = DW.DWRITE_TEXTURE_ALIASED_1x1;

    /// <summary>Reads the system rendering parameters and makes the coverage correction.</summary>
    /// <param name="renderingParams">The system's <c>IDWriteRenderingParams1</c> (borrowed).</param>
    public GlyphRendering(IDWriteRenderingParams1* renderingParams)
    {
        Gamma = renderingParams->GetGamma();
        GrayscaleEnhancedContrast = renderingParams->GetGrayscaleEnhancedContrast();
        Correction = GlyphCorrection.Create(Gamma, GrayscaleEnhancedContrast);
    }

    /// <summary>The system's text gamma (1.8 unless the ClearType tuner changed it).</summary>
    public float Gamma { get; }

    /// <summary>The system's grayscale enhanced contrast (1.0 unless changed).</summary>
    public float GrayscaleEnhancedContrast { get; }

    /// <summary>What the renderer does to the masks' linear coverage for a glyph's colour.</summary>
    public GlyphCorrection Correction { get; }
}
