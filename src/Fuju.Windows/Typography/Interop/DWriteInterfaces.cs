using System.Runtime.CompilerServices;

// The table pointer is written by native code, never by C#.
#pragma warning disable CS0169, CS0649

using Fuju.Windows.Interop;

namespace Fuju.Windows.Typography.Interop;

// The DirectWrite interfaces the text system calls, as described in Com. Each method is one vtable call;
// the slot comes from Slots and the parameter list from the SDK declaration (enums as int, BOOL as int).

/// <summary>
/// The text system's DirectWrite factory: <c>IDWriteFactory8</c> where the system has it (Windows 11), else
/// <c>IDWriteFactory4</c>, with the methods of their base interfaces the text system uses.
/// </summary>
/// <remarks>
/// Every method but the two forms of <c>TranslateColorGlyphRun</c> belongs to <c>IDWriteFactory4</c> or a base of it,
/// at the same slot in both. <see cref="TranslateColorGlyphRun"/> may be called only on an <c>IDWriteFactory8</c>.
/// </remarks>
internal unsafe struct DWriteFactory
{
    private readonly void** _vtbl;

    private DWriteFactory* Self => (DWriteFactory*)Unsafe.AsPointer(ref this);

    public int GetSystemFontCollection(IDWriteFontCollection** collection, int checkForUpdates) =>
        ((delegate* unmanaged[Stdcall]<DWriteFactory*, IDWriteFontCollection**, int, int>)_vtbl[Slots.IDWriteFactory_GetSystemFontCollection])(Self, collection, checkForUpdates);

    public int CreateRenderingParams(void** renderingParams) =>
        ((delegate* unmanaged[Stdcall]<DWriteFactory*, void**, int>)_vtbl[Slots.IDWriteFactory_CreateRenderingParams])(Self, renderingParams);

    public int CreateTextFormat(char* family, IDWriteFontCollection* collection, int weight, int style, int stretch, float size, char* locale, IDWriteTextFormat** format) =>
        ((delegate* unmanaged[Stdcall]<DWriteFactory*, char*, IDWriteFontCollection*, int, int, int, float, char*, IDWriteTextFormat**, int>)_vtbl[Slots.IDWriteFactory_CreateTextFormat])(Self, family, collection, weight, style, stretch, size, locale, format);

    public int CreateTypography(IDWriteTypography** typography) =>
        ((delegate* unmanaged[Stdcall]<DWriteFactory*, IDWriteTypography**, int>)_vtbl[Slots.IDWriteFactory_CreateTypography])(Self, typography);

    public int GetGdiInterop(IDWriteGdiInterop** interop) =>
        ((delegate* unmanaged[Stdcall]<DWriteFactory*, IDWriteGdiInterop**, int>)_vtbl[Slots.IDWriteFactory_GetGdiInterop])(Self, interop);

    public int CreateTextLayout(char* text, uint length, IDWriteTextFormat* format, float maxWidth, float maxHeight, IDWriteTextLayout** layout) =>
        ((delegate* unmanaged[Stdcall]<DWriteFactory*, char*, uint, IDWriteTextFormat*, float, float, IDWriteTextLayout**, int>)_vtbl[Slots.IDWriteFactory_CreateTextLayout])(Self, text, length, format, maxWidth, maxHeight, layout);

    /// <summary><c>IDWriteFactory4::TranslateColorGlyphRun</c>: the layers in the formats asked for, without COLRv1 paint graphs.</summary>
    public int TranslateColorGlyphRun4(D2D1_POINT_2F origin, DWRITE_GLYPH_RUN* run, DWRITE_GLYPH_RUN_DESCRIPTION* description, int desiredFormats, int measuringMode, DWRITE_MATRIX* transform, uint paletteIndex, void** layers) =>
        ((delegate* unmanaged[Stdcall]<DWriteFactory*, D2D1_POINT_2F, DWRITE_GLYPH_RUN*, DWRITE_GLYPH_RUN_DESCRIPTION*, int, int, DWRITE_MATRIX*, uint, void**, int>)_vtbl[Slots.IDWriteFactory4_TranslateColorGlyphRun])(Self, origin, run, description, desiredFormats, measuringMode, transform, paletteIndex, layers);

    /// <summary><c>IDWriteFactory8::TranslateColorGlyphRun</c>; only on an <c>IDWriteFactory8</c>.</summary>
    public int TranslateColorGlyphRun(D2D1_POINT_2F origin, DWRITE_GLYPH_RUN* run, DWRITE_GLYPH_RUN_DESCRIPTION* description, int desiredFormats, int paintFeatureLevel, int measuringMode, DWRITE_MATRIX* transform, uint paletteIndex, void** layers) =>
        ((delegate* unmanaged[Stdcall]<DWriteFactory*, D2D1_POINT_2F, DWRITE_GLYPH_RUN*, DWRITE_GLYPH_RUN_DESCRIPTION*, int, int, int, DWRITE_MATRIX*, uint, void**, int>)_vtbl[Slots.IDWriteFactory8_TranslateColorGlyphRun])(Self, origin, run, description, desiredFormats, paintFeatureLevel, measuringMode, transform, paletteIndex, layers);

    public int CreateGlyphRunAnalysis(DWRITE_GLYPH_RUN* run, DWRITE_MATRIX* transform, int renderingMode, int measuringMode, int gridFitMode, int antialiasMode, float originX, float originY, IDWriteGlyphRunAnalysis** analysis) =>
        ((delegate* unmanaged[Stdcall]<DWriteFactory*, DWRITE_GLYPH_RUN*, DWRITE_MATRIX*, int, int, int, int, float, float, IDWriteGlyphRunAnalysis**, int>)_vtbl[Slots.IDWriteFactory2_CreateGlyphRunAnalysis])(Self, run, transform, renderingMode, measuringMode, gridFitMode, antialiasMode, originX, originY, analysis);
}

/// <summary><c>IDWriteFactory5</c>, with the methods of its base interfaces that loading an application's fonts uses.</summary>
internal unsafe struct IDWriteFactory5
{
    private readonly void** _vtbl;

    private IDWriteFactory5* Self => (IDWriteFactory5*)Unsafe.AsPointer(ref this);

    public int RegisterFontFileLoader(void* loader) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFactory5*, void*, int>)_vtbl[Slots.IDWriteFactory_RegisterFontFileLoader])(Self, loader);

    public int UnregisterFontFileLoader(void* loader) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFactory5*, void*, int>)_vtbl[Slots.IDWriteFactory_UnregisterFontFileLoader])(Self, loader);

    public int GetSystemFontSet(void** fontSet) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFactory5*, void**, int>)_vtbl[Slots.IDWriteFactory3_GetSystemFontSet])(Self, fontSet);

    public int CreateFontCollectionFromFontSet(void* fontSet, IDWriteFontCollection** collection) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFactory5*, void*, IDWriteFontCollection**, int>)_vtbl[Slots.IDWriteFactory3_CreateFontCollectionFromFontSet])(Self, fontSet, collection);

    public int CreateFontSetBuilder(IDWriteFontSetBuilder1** builder) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFactory5*, IDWriteFontSetBuilder1**, int>)_vtbl[Slots.IDWriteFactory5_CreateFontSetBuilder])(Self, builder);

    public int CreateInMemoryFontFileLoader(IDWriteInMemoryFontFileLoader** loader) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFactory5*, IDWriteInMemoryFontFileLoader**, int>)_vtbl[Slots.IDWriteFactory5_CreateInMemoryFontFileLoader])(Self, loader);
}

internal unsafe struct IDWriteInMemoryFontFileLoader
{
    private readonly void** _vtbl;

    /// <param name="factory">The factory the font file is used with.</param>
    /// <param name="data">The font file.</param>
    /// <param name="size">Its length.</param>
    /// <param name="owner">An object that keeps <paramref name="data"/> alive, or null for DirectWrite to copy it.</param>
    /// <param name="file">Receives the file.</param>
    public int CreateInMemoryFontFileReference(void* factory, void* data, uint size, void* owner, void** file) =>
        ((delegate* unmanaged[Stdcall]<IDWriteInMemoryFontFileLoader*, void*, void*, uint, void*, void**, int>)_vtbl[Slots.IDWriteInMemoryFontFileLoader_CreateInMemoryFontFileReference])(
            (IDWriteInMemoryFontFileLoader*)Unsafe.AsPointer(ref this), factory, data, size, owner, file);
}

internal unsafe struct IDWriteFontSetBuilder1
{
    private readonly void** _vtbl;

    private IDWriteFontSetBuilder1* Self => (IDWriteFontSetBuilder1*)Unsafe.AsPointer(ref this);

    public int AddFontSet(void* fontSet) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontSetBuilder1*, void*, int>)_vtbl[Slots.IDWriteFontSetBuilder_AddFontSet])(Self, fontSet);

    public int CreateFontSet(void** fontSet) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontSetBuilder1*, void**, int>)_vtbl[Slots.IDWriteFontSetBuilder_CreateFontSet])(Self, fontSet);

    public int AddFontFile(void* file) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontSetBuilder1*, void*, int>)_vtbl[Slots.IDWriteFontSetBuilder1_AddFontFile])(Self, file);
}

internal unsafe struct IDWriteGdiInterop
{
    private readonly void** _vtbl;

    public int CreateFontFromLOGFONT(LOGFONTW* logFont, IDWriteFont** font) =>
        ((delegate* unmanaged[Stdcall]<IDWriteGdiInterop*, LOGFONTW*, IDWriteFont**, int>)_vtbl[Slots.IDWriteGdiInterop_CreateFontFromLOGFONT])((IDWriteGdiInterop*)Unsafe.AsPointer(ref this), logFont, font);
}

internal unsafe struct IDWriteFontCollection
{
    private readonly void** _vtbl;

    private IDWriteFontCollection* Self => (IDWriteFontCollection*)Unsafe.AsPointer(ref this);

    public uint GetFontFamilyCount() => ((delegate* unmanaged[Stdcall]<IDWriteFontCollection*, uint>)_vtbl[Slots.IDWriteFontCollection_GetFontFamilyCount])(Self);

    public int GetFontFamily(uint index, IDWriteFontFamily** family) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontCollection*, uint, IDWriteFontFamily**, int>)_vtbl[Slots.IDWriteFontCollection_GetFontFamily])(Self, index, family);

    public int FindFamilyName(char* name, uint* index, int* exists) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontCollection*, char*, uint*, int*, int>)_vtbl[Slots.IDWriteFontCollection_FindFamilyName])(Self, name, index, exists);

    public int GetFontFromFontFace(IDWriteFontFace* face, IDWriteFont** font) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontCollection*, IDWriteFontFace*, IDWriteFont**, int>)_vtbl[Slots.IDWriteFontCollection_GetFontFromFontFace])(Self, face, font);
}

internal unsafe struct IDWriteFontFamily
{
    private readonly void** _vtbl;

    private IDWriteFontFamily* Self => (IDWriteFontFamily*)Unsafe.AsPointer(ref this);

    public uint GetFontCount() => ((delegate* unmanaged[Stdcall]<IDWriteFontFamily*, uint>)_vtbl[Slots.IDWriteFontList_GetFontCount])(Self);

    public int GetFont(uint index, IDWriteFont** font) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontFamily*, uint, IDWriteFont**, int>)_vtbl[Slots.IDWriteFontList_GetFont])(Self, index, font);

    public int GetFamilyNames(IDWriteLocalizedStrings** names) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontFamily*, IDWriteLocalizedStrings**, int>)_vtbl[Slots.IDWriteFontFamily_GetFamilyNames])(Self, names);

    public int GetFirstMatchingFont(int weight, int stretch, int style, IDWriteFont** font) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontFamily*, int, int, int, IDWriteFont**, int>)_vtbl[Slots.IDWriteFontFamily_GetFirstMatchingFont])(Self, weight, stretch, style, font);
}

internal unsafe struct IDWriteFont
{
    private readonly void** _vtbl;

    private IDWriteFont* Self => (IDWriteFont*)Unsafe.AsPointer(ref this);

    public int GetFontFamily(IDWriteFontFamily** family) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFont*, IDWriteFontFamily**, int>)_vtbl[Slots.IDWriteFont_GetFontFamily])(Self, family);

    public int GetWeight() => ((delegate* unmanaged[Stdcall]<IDWriteFont*, int>)_vtbl[Slots.IDWriteFont_GetWeight])(Self);

    public int GetStretch() => ((delegate* unmanaged[Stdcall]<IDWriteFont*, int>)_vtbl[Slots.IDWriteFont_GetStretch])(Self);

    public int GetStyle() => ((delegate* unmanaged[Stdcall]<IDWriteFont*, int>)_vtbl[Slots.IDWriteFont_GetStyle])(Self);

    public int GetFaceNames(IDWriteLocalizedStrings** names) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFont*, IDWriteLocalizedStrings**, int>)_vtbl[Slots.IDWriteFont_GetFaceNames])(Self, names);

    public int GetInformationalStrings(int id, IDWriteLocalizedStrings** strings, int* exists) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFont*, int, IDWriteLocalizedStrings**, int*, int>)_vtbl[Slots.IDWriteFont_GetInformationalStrings])(Self, id, strings, exists);

    public int CreateFontFace(IDWriteFontFace** face) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFont*, IDWriteFontFace**, int>)_vtbl[Slots.IDWriteFont_CreateFontFace])(Self, face);
}

internal unsafe struct IDWriteLocalizedStrings
{
    private readonly void** _vtbl;

    private IDWriteLocalizedStrings* Self => (IDWriteLocalizedStrings*)Unsafe.AsPointer(ref this);

    public uint GetCount() => ((delegate* unmanaged[Stdcall]<IDWriteLocalizedStrings*, uint>)_vtbl[Slots.IDWriteLocalizedStrings_GetCount])(Self);

    public int FindLocaleName(char* locale, uint* index, int* exists) =>
        ((delegate* unmanaged[Stdcall]<IDWriteLocalizedStrings*, char*, uint*, int*, int>)_vtbl[Slots.IDWriteLocalizedStrings_FindLocaleName])(Self, locale, index, exists);

    public int GetStringLength(uint index, uint* length) =>
        ((delegate* unmanaged[Stdcall]<IDWriteLocalizedStrings*, uint, uint*, int>)_vtbl[Slots.IDWriteLocalizedStrings_GetStringLength])(Self, index, length);

    public int GetString(uint index, char* buffer, uint size) =>
        ((delegate* unmanaged[Stdcall]<IDWriteLocalizedStrings*, uint, char*, uint, int>)_vtbl[Slots.IDWriteLocalizedStrings_GetString])(Self, index, buffer, size);

    /// <summary>The en-us string if there is one, else the first. Allocates; for registration and diagnostics only.</summary>
    public string GetPreferredString()
    {
        uint index = 0;
        int exists = 0;
        fixed (char* enUs = "en-us")
        {
            if (FindLocaleName(enUs, &index, &exists) < 0 || exists == 0)
            {
                index = 0;
            }
        }

        if (GetCount() == 0)
        {
            return string.Empty;
        }

        uint length;
        Com.Check(GetStringLength(index, &length), "IDWriteLocalizedStrings::GetStringLength");
        var result = new string('\0', (int)length);
        fixed (char* buffer = result)
        {
            Com.Check(GetString(index, buffer, length + 1), "IDWriteLocalizedStrings::GetString");
        }

        return result;
    }
}

/// <summary>Any version of the font face interface; only <c>IDWriteFontFace</c>'s own methods may be called.</summary>
internal unsafe struct IDWriteFontFace
{
    private readonly void** _vtbl;
}

/// <summary><c>IDWriteFontFace5</c>, with the methods of its base interfaces that the text system uses.</summary>
internal unsafe struct IDWriteFontFace5
{
    private readonly void** _vtbl;

    private IDWriteFontFace5* Self => (IDWriteFontFace5*)Unsafe.AsPointer(ref this);

    /// <summary>The face as the base interface, for glyph runs.</summary>
    public IDWriteFontFace* AsFontFace => (IDWriteFontFace*)Self;

    public int GetSimulations() => ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, int>)_vtbl[Slots.IDWriteFontFace_GetSimulations])(Self);

    public void GetMetrics(DWRITE_FONT_METRICS* metrics) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, DWRITE_FONT_METRICS*, void>)_vtbl[Slots.IDWriteFontFace_GetMetrics])(Self, metrics);

    public ushort GetGlyphCount() => ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, ushort>)_vtbl[Slots.IDWriteFontFace_GetGlyphCount])(Self);

    public int GetDesignGlyphMetrics(ushort* glyphs, uint count, DWRITE_GLYPH_METRICS* metrics, int isSideways) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, ushort*, uint, DWRITE_GLYPH_METRICS*, int, int>)_vtbl[Slots.IDWriteFontFace_GetDesignGlyphMetrics])(Self, glyphs, count, metrics, isSideways);

    public int GetGlyphRunOutline(float emSize, ushort* glyphs, float* advances, DWRITE_GLYPH_OFFSET* offsets, uint count, int isSideways, int isRightToLeft, void* sink) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, float, ushort*, float*, DWRITE_GLYPH_OFFSET*, uint, int, int, void*, int>)_vtbl[Slots.IDWriteFontFace_GetGlyphRunOutline])(
            Self, emSize, glyphs, advances, offsets, count, isSideways, isRightToLeft, sink);

    public int GetGlyphIndices(uint* codePoints, uint count, ushort* glyphs) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, uint*, uint, ushort*, int>)_vtbl[Slots.IDWriteFontFace_GetGlyphIndices])(Self, codePoints, count, glyphs);

    public int IsColorFont() => ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, int>)_vtbl[Slots.IDWriteFontFace2_IsColorFont])(Self);

    public int GetWeight() => ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, int>)_vtbl[Slots.IDWriteFontFace3_GetWeight])(Self);

    public int GetStretch() => ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, int>)_vtbl[Slots.IDWriteFontFace3_GetStretch])(Self);

    public int GetStyle() => ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, int>)_vtbl[Slots.IDWriteFontFace3_GetStyle])(Self);

    public int GetFamilyNames(IDWriteLocalizedStrings** names) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, IDWriteLocalizedStrings**, int>)_vtbl[Slots.IDWriteFontFace3_GetFamilyNames])(Self, names);

    public int GetInformationalStrings(int id, IDWriteLocalizedStrings** strings, int* exists) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, int, IDWriteLocalizedStrings**, int*, int>)_vtbl[Slots.IDWriteFontFace3_GetInformationalStrings])(Self, id, strings, exists);

    public int GetRecommendedRenderingMode(float emSize, float dpiX, float dpiY, DWRITE_MATRIX* transform, int isSideways, int outlineThreshold, int measuringMode, void* renderingParams, int* renderingMode, int* gridFitMode) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, float, float, float, DWRITE_MATRIX*, int, int, int, void*, int*, int*, int>)_vtbl[Slots.IDWriteFontFace3_GetRecommendedRenderingMode])(Self, emSize, dpiX, dpiY, transform, isSideways, outlineThreshold, measuringMode, renderingParams, renderingMode, gridFitMode);

    public uint GetFontAxisValueCount() => ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, uint>)_vtbl[Slots.IDWriteFontFace5_GetFontAxisValueCount])(Self);

    public int GetFontAxisValues(DWRITE_FONT_AXIS_VALUE* values, uint count) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, DWRITE_FONT_AXIS_VALUE*, uint, int>)_vtbl[Slots.IDWriteFontFace5_GetFontAxisValues])(Self, values, count);

    public int HasVariations() => ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, int>)_vtbl[Slots.IDWriteFontFace5_HasVariations])(Self);

    public int GetFontResource(IDWriteFontResource** resource) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, IDWriteFontResource**, int>)_vtbl[Slots.IDWriteFontFace5_GetFontResource])(Self, resource);

    public int FaceEquals(IDWriteFontFace* other) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontFace5*, IDWriteFontFace*, int>)_vtbl[Slots.IDWriteFontFace5_Equals])(Self, other);
}

internal unsafe struct IDWriteRenderingParams1
{
    private readonly void** _vtbl;

    private IDWriteRenderingParams1* Self => (IDWriteRenderingParams1*)Unsafe.AsPointer(ref this);

    public float GetGamma() => ((delegate* unmanaged[Stdcall]<IDWriteRenderingParams1*, float>)_vtbl[Slots.IDWriteRenderingParams_GetGamma])(Self);

    public float GetEnhancedContrast() => ((delegate* unmanaged[Stdcall]<IDWriteRenderingParams1*, float>)_vtbl[Slots.IDWriteRenderingParams_GetEnhancedContrast])(Self);

    public float GetGrayscaleEnhancedContrast() => ((delegate* unmanaged[Stdcall]<IDWriteRenderingParams1*, float>)_vtbl[Slots.IDWriteRenderingParams1_GetGrayscaleEnhancedContrast])(Self);
}

/// <summary><c>IDWriteFontResource</c>: a font file's face before its axis values are chosen.</summary>
internal unsafe struct IDWriteFontResource
{
    private readonly void** _vtbl;

    private IDWriteFontResource* Self => (IDWriteFontResource*)Unsafe.AsPointer(ref this);

    public uint GetFontAxisCount() => ((delegate* unmanaged[Stdcall]<IDWriteFontResource*, uint>)_vtbl[Slots.IDWriteFontResource_GetFontAxisCount])(Self);

    public int GetFontAxisRanges(DWRITE_FONT_AXIS_RANGE* ranges, uint count) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontResource*, DWRITE_FONT_AXIS_RANGE*, uint, int>)_vtbl[Slots.IDWriteFontResource_GetFontAxisRanges])(Self, ranges, count);

    public int CreateFontFace(int simulations, DWRITE_FONT_AXIS_VALUE* values, uint count, IDWriteFontFace5** face) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontResource*, int, DWRITE_FONT_AXIS_VALUE*, uint, IDWriteFontFace5**, int>)_vtbl[Slots.IDWriteFontResource_CreateFontFace])(Self, simulations, values, count, face);
}

/// <summary><c>IDWriteTextFormat3</c>, for the axis values of the faces a format selects.</summary>
internal unsafe struct IDWriteTextFormat3
{
    private readonly void** _vtbl;

    public int SetFontAxisValues(DWRITE_FONT_AXIS_VALUE* values, uint count) =>
        ((delegate* unmanaged[Stdcall]<IDWriteTextFormat3*, DWRITE_FONT_AXIS_VALUE*, uint, int>)_vtbl[Slots.IDWriteTextFormat3_SetFontAxisValues])((IDWriteTextFormat3*)Unsafe.AsPointer(ref this), values, count);
}

internal unsafe struct IDWriteTextFormat
{
    private readonly void** _vtbl;

    public int SetWordWrapping(int wrapping) =>
        ((delegate* unmanaged[Stdcall]<IDWriteTextFormat*, int, int>)_vtbl[Slots.IDWriteTextFormat_SetWordWrapping])((IDWriteTextFormat*)Unsafe.AsPointer(ref this), wrapping);
}

internal unsafe struct IDWriteTextLayout
{
    private readonly void** _vtbl;

    private IDWriteTextLayout* Self => (IDWriteTextLayout*)Unsafe.AsPointer(ref this);

    public int SetReadingDirection(int direction) =>
        ((delegate* unmanaged[Stdcall]<IDWriteTextLayout*, int, int>)_vtbl[Slots.IDWriteTextFormat_SetReadingDirection])(Self, direction);

    public int SetFontFamilyName(char* family, DWRITE_TEXT_RANGE range) =>
        ((delegate* unmanaged[Stdcall]<IDWriteTextLayout*, char*, DWRITE_TEXT_RANGE, int>)_vtbl[Slots.IDWriteTextLayout_SetFontFamilyName])(Self, family, range);

    public int SetLocaleName(char* locale, DWRITE_TEXT_RANGE range) =>
        ((delegate* unmanaged[Stdcall]<IDWriteTextLayout*, char*, DWRITE_TEXT_RANGE, int>)_vtbl[Slots.IDWriteTextLayout_SetLocaleName])(Self, locale, range);

    public int SetFontSize(float size, DWRITE_TEXT_RANGE range) =>
        ((delegate* unmanaged[Stdcall]<IDWriteTextLayout*, float, DWRITE_TEXT_RANGE, int>)_vtbl[Slots.IDWriteTextLayout_SetFontSize])(Self, size, range);

    public int SetTypography(IDWriteTypography* typography, DWRITE_TEXT_RANGE range) =>
        ((delegate* unmanaged[Stdcall]<IDWriteTextLayout*, IDWriteTypography*, DWRITE_TEXT_RANGE, int>)_vtbl[Slots.IDWriteTextLayout_SetTypography])(Self, typography, range);

    public int Draw(void* context, void* renderer, float originX, float originY) =>
        ((delegate* unmanaged[Stdcall]<IDWriteTextLayout*, void*, void*, float, float, int>)_vtbl[Slots.IDWriteTextLayout_Draw])(Self, context, renderer, originX, originY);

    public int GetMetrics(DWRITE_TEXT_METRICS* metrics) =>
        ((delegate* unmanaged[Stdcall]<IDWriteTextLayout*, DWRITE_TEXT_METRICS*, int>)_vtbl[Slots.IDWriteTextLayout_GetMetrics])(Self, metrics);
}

/// <summary><c>IDWriteTypography</c>: the OpenType features a layout applies over a range.</summary>
internal unsafe struct IDWriteTypography
{
    private readonly void** _vtbl;

    public int AddFontFeature(DWRITE_FONT_FEATURE feature) =>
        ((delegate* unmanaged[Stdcall]<IDWriteTypography*, DWRITE_FONT_FEATURE, int>)_vtbl[Slots.IDWriteTypography_AddFontFeature])((IDWriteTypography*)Unsafe.AsPointer(ref this), feature);
}

internal unsafe struct IDWriteGlyphRunAnalysis
{
    private readonly void** _vtbl;

    private IDWriteGlyphRunAnalysis* Self => (IDWriteGlyphRunAnalysis*)Unsafe.AsPointer(ref this);

    public int GetAlphaTextureBounds(int textureType, RECT* bounds) =>
        ((delegate* unmanaged[Stdcall]<IDWriteGlyphRunAnalysis*, int, RECT*, int>)_vtbl[Slots.IDWriteGlyphRunAnalysis_GetAlphaTextureBounds])(Self, textureType, bounds);

    public int CreateAlphaTexture(int textureType, RECT* bounds, byte* buffer, uint size) =>
        ((delegate* unmanaged[Stdcall]<IDWriteGlyphRunAnalysis*, int, RECT*, byte*, uint, int>)_vtbl[Slots.IDWriteGlyphRunAnalysis_CreateAlphaTexture])(Self, textureType, bounds, buffer, size);
}
