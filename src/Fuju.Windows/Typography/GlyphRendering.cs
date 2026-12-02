using Fuju.Windows.Typography.Interop;

namespace Fuju.Windows.Typography;

/// <summary>
/// The one place that decides how glyphs look: rendering mode, grid fitting, anti-aliasing, gamma and contrast.
/// Every glyph the text system rasterises, and the reference rendering the tests compare against, goes through here.
/// </summary>
/// <remarks>
/// <para>
/// <b>Rendering mode.</b> Always <c>DWRITE_RENDERING_MODE_NATURAL_SYMMETRIC</c>: anti-aliased in both directions,
/// with glyphs at their exact fractional horizontal position, in the natural (resolution-independent) measuring
/// mode that shaping uses. The user's ClearType choices do not change it. Outline mode, which DirectWrite
/// recommends at large sizes, cannot produce a bitmap; aliased and GDI modes would not match natural advances.
/// </para>
/// <para>
/// <b>Grid fitting.</b> As DirectWrite recommends for the face at the device size
/// (<c>IDWriteFontFace3::GetRecommendedRenderingMode</c>, which reads the font's <c>gasp</c> table and the system
/// rendering parameters). In the symmetric mode hinting acts vertically only, so it never disturbs horizontal
/// subpixel positions, and the contract's whole-pixel baselines are what vertical hinting assumes.
/// </para>
/// <para>
/// <b>Anti-aliasing.</b> Grayscale only (<c>DWRITE_TEXT_ANTIALIAS_MODE_GRAYSCALE</c> with
/// <c>DWRITE_TEXTURE_ALIASED_1x1</c>, which then holds 8-bit coverage). No ClearType colour fringes.
/// </para>
/// <para>
/// <b>Gamma and enhanced contrast.</b> <c>CreateAlphaTexture</c> returns linear coverage. Direct2D does not blend
/// that directly: it raises the coverage with the grayscale enhanced contrast and then applies an alpha correction
/// that depends on the gamma and on the text colour's brightness (the algorithm published in Windows Terminal's
/// <c>dwrite_helpers.hlsl</c> and <c>dwrite_helpers.cpp</c>, described there as DirectWrite's own). The framework
/// blends coverage in gamma space, as Direct2D does, but <see cref="Fuju.Typography.ITextSystem.RasterizeGlyph"/>
/// does not receive the colour. The masks therefore carry the whole correction for a black foreground, computed
/// from the system's rendering parameters (<c>IDWriteRenderingParams1::GetGamma</c> and
/// <c>GetGrayscaleEnhancedContrast</c>, read once): black text composited by the framework gets the blend that
/// algorithm gives black grayscale text (not compared here with Direct2D's own output), and lighter colours come
/// out thinner than it would draw them, white text most. This is the
/// same choice as on macOS, where the smoothing level of a black fill is used for every colour. The correction is a
/// 256-entry table, <see cref="Correct"/>. The thin-font boost Direct2D applies to a few legacy families (Courier
/// New and others) is not applied.
/// </para>
/// </remarks>
internal sealed unsafe class GlyphRendering
{
    public const int RenderingMode = DW.DWRITE_RENDERING_MODE_NATURAL_SYMMETRIC;
    public const int MeasuringMode = DW.DWRITE_MEASURING_MODE_NATURAL;

    /// <summary>
    /// The colour glyph image formats other than COLRv1 paint graphs (<c>COLR_PAINT_TREE</c>, which the paint reader
    /// answers for) and plain outlines, for <c>TranslateColorGlyphRun</c>.
    /// </summary>
    public const int ColorGlyphImageFormats =
        DW.DWRITE_GLYPH_IMAGE_FORMATS_COLR | DW.DWRITE_GLYPH_IMAGE_FORMATS_SVG | DW.DWRITE_GLYPH_IMAGE_FORMATS_PNG |
        DW.DWRITE_GLYPH_IMAGE_FORMATS_JPEG | DW.DWRITE_GLYPH_IMAGE_FORMATS_TIFF | DW.DWRITE_GLYPH_IMAGE_FORMATS_PREMULTIPLIED_B8G8R8A8;
    public const int AntialiasMode = DW.DWRITE_TEXT_ANTIALIAS_MODE_GRAYSCALE;
    public const int TextureType = DW.DWRITE_TEXTURE_ALIASED_1x1;

    private readonly byte[] _correction = new byte[256];
    private readonly void* _params;

    /// <summary>Reads the system rendering parameters and builds the coverage correction.</summary>
    /// <param name="renderingParams">The system's <c>IDWriteRenderingParams1</c> (borrowed; must outlive this object).</param>
    public GlyphRendering(IDWriteRenderingParams1* renderingParams)
    {
        _params = renderingParams;
        Gamma = renderingParams->GetGamma();
        GrayscaleEnhancedContrast = renderingParams->GetGrayscaleEnhancedContrast();
        BuildCorrection(Gamma, GrayscaleEnhancedContrast, _correction);
    }

    /// <summary>The system's text gamma (1.8 unless the ClearType tuner changed it).</summary>
    public float Gamma { get; }

    /// <summary>The system's grayscale enhanced contrast (1.0 unless changed).</summary>
    public float GrayscaleEnhancedContrast { get; }

    /// <summary>Maps linear coverage to the coverage the framework should blend in gamma space.</summary>
    public ReadOnlySpan<byte> Correct => _correction;

    /// <summary>The grid-fit mode for a face at a size in device pixels.</summary>
    public int GridFitMode(IDWriteFontFace5* face, float emSize)
    {
        int mode, gridFit;
        int hr = face->GetRecommendedRenderingMode(
            emSize, 96, 96, null, 0, DW.DWRITE_OUTLINE_THRESHOLD_ANTIALIASED, MeasuringMode, _params, &mode, &gridFit);
        return hr < 0 ? DW.DWRITE_GRID_FIT_MODE_DEFAULT : gridFit;
    }

    /// <summary>
    /// Fills the correction table: DirectWrite's grayscale enhanced contrast followed by its alpha correction,
    /// both for a black foreground (lightness 0, intensity 0).
    /// </summary>
    internal static void BuildCorrection(float gamma, float contrast, Span<byte> table)
    {
        // DWrite_GetGammaRatios: the ratios for gamma 1.0 to 2.2 in steps of 0.1, each divided by 4.
        ReadOnlySpan<float> ratios =
        [
            0.0000f, 0.0000f, 0.0000f, 0.0000f,
            0.0166f, -0.0807f, 0.2227f, -0.0751f,
            0.0350f, -0.1760f, 0.4325f, -0.1370f,
            0.0543f, -0.2821f, 0.6302f, -0.1876f,
            0.0739f, -0.3963f, 0.8167f, -0.2287f,
            0.0933f, -0.5161f, 0.9926f, -0.2616f,
            0.1121f, -0.6395f, 1.1588f, -0.2877f,
            0.1300f, -0.7649f, 1.3159f, -0.3080f,
            0.1469f, -0.8911f, 1.4644f, -0.3234f,
            0.1627f, -1.0170f, 1.6051f, -0.3347f,
            0.1773f, -1.1420f, 1.7385f, -0.3426f,
            0.1908f, -1.2652f, 1.8650f, -0.3476f,
            0.2031f, -1.3864f, 1.9851f, -0.3501f,
        ];
        int index = Math.Clamp((int)((gamma * 10.0f) + 0.5f), 10, 22) - 10;
        const float norm24 = (float)(256.0 / 255 * 4);

        // With a black foreground only the second and fourth ratios matter: the first and third are multiplied
        // by the colour's intensity, which is zero.
        float g1 = norm24 * (ratios[(index * 4) + 1] / 4f);
        float g3 = norm24 * (ratios[(index * 4) + 3] / 4f);

        // DWrite_ApplyLightOnDarkContrastAdjustment for lightness 0: the full contrast applies.
        float k = Math.Max(0f, contrast);
        for (int i = 0; i < 256; i++)
        {
            float a = i / 255f;
            float contrasted = a * (k + 1f) / ((a * k) + 1f);
            float corrected = contrasted + (contrasted * (1f - contrasted) * ((g1 * contrasted) + g3));
            table[i] = (byte)Math.Clamp((int)MathF.Round(corrected * 255f), 0, 255);
        }
    }
}
