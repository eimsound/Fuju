namespace Fuju.Windows.Typography.Interop;

/// <summary>
/// The vtable slot of every COM method the text system calls or implements.
/// </summary>
/// <remarks>
/// <para>
/// Named <c>Interface_Method</c> after the interface that declares the method; a method is reached through any
/// interface derived from it at the same slot. Overloaded methods are numbered by the overload the call sites use
/// (MSVC does not lay overloads out in declaration order, so these were not derived by counting).
/// </para>
/// <para>
/// An overloaded method names the overload in a trailing <c>// overload Result(Arguments)</c> comment, in the
/// header's types. The <c>IUnknown</c> slots are in <see cref="Fuju.Windows.Interop.Com"/>.
/// </para>
/// </remarks>
internal static class Slots
{
    // Implemented by the text system: IDWriteTextRenderer : IDWritePixelSnapping : IUnknown.
    public const int IDWritePixelSnapping_IsPixelSnappingDisabled = 3;
    public const int IDWritePixelSnapping_GetCurrentTransform = 4;
    public const int IDWritePixelSnapping_GetPixelsPerDip = 5;
    public const int IDWriteTextRenderer_DrawGlyphRun = 6;
    public const int IDWriteTextRenderer_DrawUnderline = 7;
    public const int IDWriteTextRenderer_DrawStrikethrough = 8;
    public const int IDWriteTextRenderer_DrawInlineObject = 9;

    // Implemented by the text system: ID2D1SimplifiedGeometrySink (IDWriteGeometrySink) : IUnknown.
    public const int ID2D1SimplifiedGeometrySink_SetFillMode = 3;
    public const int ID2D1SimplifiedGeometrySink_SetSegmentFlags = 4;
    public const int ID2D1SimplifiedGeometrySink_BeginFigure = 5;
    public const int ID2D1SimplifiedGeometrySink_AddLines = 6;
    public const int ID2D1SimplifiedGeometrySink_AddBeziers = 7;
    public const int ID2D1SimplifiedGeometrySink_EndFigure = 8;
    public const int ID2D1SimplifiedGeometrySink_Close = 9;

    // IDWriteFactory8 : ... : IDWriteFactory2 : IDWriteFactory1 : IDWriteFactory.
    public const int IDWriteFactory_GetSystemFontCollection = 3;
    public const int IDWriteFactory_CreateRenderingParams = 10; // overload HRESULT(IDWriteRenderingParams**)
    public const int IDWriteFactory_CreateTextFormat = 15;
    public const int IDWriteFactory_CreateTypography = 16;
    public const int IDWriteFactory_GetGdiInterop = 17;
    public const int IDWriteFactory_CreateTextLayout = 18;
    public const int IDWriteFactory2_CreateCustomRenderingParams = 29; // overload HRESULT(FLOAT, FLOAT, FLOAT, FLOAT, DWRITE_PIXEL_GEOMETRY, DWRITE_RENDERING_MODE, DWRITE_GRID_FIT_MODE, IDWriteRenderingParams2**)
    public const int IDWriteFactory2_CreateGlyphRunAnalysis = 30; // overload HRESULT(DWRITE_GLYPH_RUN const*, DWRITE_MATRIX const*, DWRITE_RENDERING_MODE, DWRITE_MEASURING_MODE, DWRITE_GRID_FIT_MODE, DWRITE_TEXT_ANTIALIAS_MODE, FLOAT, FLOAT, IDWriteGlyphRunAnalysis**)
    public const int IDWriteFactory_RegisterFontFileLoader = 13;
    public const int IDWriteFactory_UnregisterFontFileLoader = 14;
    public const int IDWriteFactory3_GetSystemFontSet = 35;
    public const int IDWriteFactory3_CreateFontCollectionFromFontSet = 37;
    public const int IDWriteFactory5_CreateFontSetBuilder = 43; // overload HRESULT(IDWriteFontSetBuilder1**)
    public const int IDWriteFactory5_CreateInMemoryFontFileLoader = 44;

    public const int IDWriteGdiInterop_CreateFontFromLOGFONT = 3;

    public const int IDWriteFontCollection_GetFontFamilyCount = 3;
    public const int IDWriteFontCollection_GetFontFamily = 4;
    public const int IDWriteFontCollection_FindFamilyName = 5;
    public const int IDWriteFontCollection_GetFontFromFontFace = 6;

    // IDWriteFontFamily : IDWriteFontList.
    public const int IDWriteFontList_GetFontCount = 4;
    public const int IDWriteFontList_GetFont = 5;
    public const int IDWriteFontFamily_GetFamilyNames = 6;
    public const int IDWriteFontFamily_GetFirstMatchingFont = 7;

    public const int IDWriteFont_GetFontFamily = 3;
    public const int IDWriteFont_GetWeight = 4;
    public const int IDWriteFont_GetStretch = 5;
    public const int IDWriteFont_GetStyle = 6;
    public const int IDWriteFont_GetFaceNames = 8;
    public const int IDWriteFont_GetInformationalStrings = 9;
    public const int IDWriteFont_CreateFontFace = 13;

    public const int IDWriteLocalizedStrings_GetCount = 3;
    public const int IDWriteLocalizedStrings_FindLocaleName = 4;
    public const int IDWriteLocalizedStrings_GetStringLength = 7;
    public const int IDWriteLocalizedStrings_GetString = 8;

    // IDWriteFontFace5 : IDWriteFontFace4 : IDWriteFontFace3 : IDWriteFontFace2 : IDWriteFontFace1 : IDWriteFontFace.
    public const int IDWriteFontFace_GetSimulations = 6;
    public const int IDWriteFontFace_GetMetrics = 8; // overload void(DWRITE_FONT_METRICS*)
    public const int IDWriteFontFace_GetGlyphCount = 9;
    public const int IDWriteFontFace_GetDesignGlyphMetrics = 10;
    public const int IDWriteFontFace_GetGlyphIndices = 11;
    public const int IDWriteFontFace_GetGlyphRunOutline = 14;
    public const int IDWriteFontFace2_IsColorFont = 30;
    public const int IDWriteFontFace3_GetWeight = 37;
    public const int IDWriteFontFace3_GetStretch = 38;
    public const int IDWriteFontFace3_GetStyle = 39;
    public const int IDWriteFontFace3_GetFamilyNames = 40;
    public const int IDWriteFontFace3_GetInformationalStrings = 42;
    public const int IDWriteFontFace5_GetFontAxisValueCount = 53;
    public const int IDWriteFontFace5_GetFontAxisValues = 54;
    public const int IDWriteFontFace5_HasVariations = 55;
    public const int IDWriteFontFace5_GetFontResource = 56;
    public const int IDWriteFontFace5_Equals = 57;

    public const int IDWriteFontResource_GetFontAxisCount = 5;
    public const int IDWriteFontResource_GetFontAxisRanges = 7;
    public const int IDWriteFontResource_CreateFontFace = 13;

    // IDWriteRenderingParams1 : IDWriteRenderingParams.
    public const int IDWriteRenderingParams_GetGamma = 3;
    public const int IDWriteRenderingParams_GetEnhancedContrast = 4;
    public const int IDWriteRenderingParams1_GetGrayscaleEnhancedContrast = 8;

    // IDWriteTextLayout : IDWriteTextFormat.
    public const int IDWriteTextFormat_SetWordWrapping = 5;
    public const int IDWriteTextFormat_SetReadingDirection = 6;
    public const int IDWriteTextFormat3_SetFontAxisValues = 38;
    public const int IDWriteTextLayout_SetFontFamilyName = 31;
    public const int IDWriteTextLayout_SetFontSize = 35;
    public const int IDWriteTextLayout_SetTypography = 40;
    public const int IDWriteTextLayout_SetLocaleName = 41;
    public const int IDWriteTextLayout_Draw = 58;
    public const int IDWriteTextLayout_GetMetrics = 60;

    // IDWriteInMemoryFontFileLoader : IDWriteFontFileLoader.
    public const int IDWriteInMemoryFontFileLoader_CreateInMemoryFontFileReference = 4;

    // IDWriteFontSetBuilder1 : IDWriteFontSetBuilder.
    public const int IDWriteFontSetBuilder_AddFontSet = 5;
    public const int IDWriteFontSetBuilder_CreateFontSet = 6;
    public const int IDWriteFontSetBuilder1_AddFontFile = 7;

    public const int IDWriteTypography_AddFontFeature = 3;

    public const int IDWriteGlyphRunAnalysis_GetAlphaTextureBounds = 3;
    public const int IDWriteGlyphRunAnalysis_CreateAlphaTexture = 4;

    public const int IDWriteFactory4_TranslateColorGlyphRun = 40; // overload HRESULT(D2D1_POINT_2F, DWRITE_GLYPH_RUN const*, DWRITE_GLYPH_RUN_DESCRIPTION const*, DWRITE_GLYPH_IMAGE_FORMATS, DWRITE_MEASURING_MODE, DWRITE_MATRIX const*, UINT32, IDWriteColorGlyphRunEnumerator1**)
    public const int IDWriteFactory8_TranslateColorGlyphRun = 57; // overload HRESULT(D2D1_POINT_2F, DWRITE_GLYPH_RUN const*, DWRITE_GLYPH_RUN_DESCRIPTION const*, DWRITE_GLYPH_IMAGE_FORMATS, DWRITE_PAINT_FEATURE_LEVEL, DWRITE_MEASURING_MODE, DWRITE_MATRIX const*, UINT32, IDWriteColorGlyphRunEnumerator1**)

    public const int IDWriteColorGlyphRunEnumerator_MoveNext = 3;
    public const int IDWriteColorGlyphRunEnumerator1_GetCurrentRun = 5; // overload HRESULT(DWRITE_COLOR_GLYPH_RUN1 const**)

    // IDWriteFontFace7 : IDWriteFontFace6 : IDWriteFontFace5.
    public const int IDWriteFontFace7_CreatePaintReader = 61;
    public const int IDWritePaintReader_SetCurrentGlyph = 3; // overload HRESULT(UINT32, DWRITE_PAINT_ELEMENT*, UINT32, D2D_RECT_F*, DWRITE_PAINT_ATTRIBUTES*)

    // Direct2D: ID2D1Factory1 : ID2D1Factory; ID2D1DeviceContext7 : ... : ID2D1DeviceContext4 : ... : ID2D1RenderTarget.
    public const int ID2D1Factory_CreateWicBitmapRenderTarget = 13; // overload HRESULT(IWICBitmap*, D2D1_RENDER_TARGET_PROPERTIES const*, ID2D1RenderTarget**)
    public const int ID2D1RenderTarget_CreateSolidColorBrush = 8; // overload HRESULT(D2D1_COLOR_F const*, D2D1_BRUSH_PROPERTIES const*, ID2D1SolidColorBrush**)
    public const int ID2D1RenderTarget_SetTextAntialiasMode = 34;
    public const int ID2D1RenderTarget_SetTextRenderingParams = 36;
    public const int ID2D1RenderTarget_PushAxisAlignedClip = 45; // overload void(D2D1_RECT_F const*, D2D1_ANTIALIAS_MODE)
    public const int ID2D1RenderTarget_PopAxisAlignedClip = 46;
    public const int ID2D1RenderTarget_Clear = 47; // overload void(D2D1_COLOR_F const*)
    public const int ID2D1RenderTarget_BeginDraw = 48;
    public const int ID2D1RenderTarget_EndDraw = 49;
    public const int ID2D1RenderTarget_DrawGlyphRun = 29;
    public const int ID2D1DeviceContext4_DrawColorBitmapGlyphRun = 111;
    public const int ID2D1DeviceContext4_DrawSvgGlyphRun = 112;
    public const int ID2D1DeviceContext7_DrawGlyphRunWithColorSupport = 122; // overload void(D2D1_POINT_2F, DWRITE_GLYPH_RUN const*, DWRITE_GLYPH_RUN_DESCRIPTION const*, ID2D1Brush*, ID2D1SvgGlyphStyle*, UINT32, DWRITE_MEASURING_MODE, D2D1_COLOR_BITMAP_GLYPH_SNAP_OPTION)
    public const int ID2D1DeviceContext7_DrawPaintGlyphRun = 121; // overload void(D2D1_POINT_2F, DWRITE_GLYPH_RUN const*, ID2D1Brush*, UINT32, DWRITE_MEASURING_MODE)
    public const int ID2D1SolidColorBrush_SetColor = 8; // overload void(D2D1_COLOR_F const*)
}
