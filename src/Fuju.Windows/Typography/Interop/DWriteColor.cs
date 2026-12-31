using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fuju.Windows.Interop;

// The table pointer is written by native code, never by C#.
#pragma warning disable CS0169, CS0649

namespace Fuju.Windows.Typography.Interop;

// The DirectWrite and Direct2D interfaces that only colour glyphs use, as in DWriteInterfaces.cs.

/// <summary><c>IDWriteFontFace7</c>, for its paint reader.</summary>
internal unsafe struct IDWriteFontFace7
{
    private readonly void** _vtbl;

    public int CreatePaintReader(int glyphImageFormat, int paintFeatureLevel, IDWritePaintReader** reader) =>
        ((delegate* unmanaged[Stdcall]<IDWriteFontFace7*, int, int, IDWritePaintReader**, int>)_vtbl[Slots.IDWriteFontFace7_CreatePaintReader])((IDWriteFontFace7*)Unsafe.AsPointer(ref this), glyphImageFormat, paintFeatureLevel, reader);
}

/// <summary><c>IDWritePaintReader</c>; only a glyph's attributes are read.</summary>
internal unsafe struct IDWritePaintReader
{
    private readonly void** _vtbl;

    public int SetCurrentGlyph(uint glyph, void* paintElement, uint structSize, D2D_RECT_F* clipBox, int* attributes) =>
        ((delegate* unmanaged[Stdcall]<IDWritePaintReader*, uint, void*, uint, D2D_RECT_F*, int*, int>)_vtbl[Slots.IDWritePaintReader_SetCurrentGlyph])((IDWritePaintReader*)Unsafe.AsPointer(ref this), glyph, paintElement, structSize, clipBox, attributes);
}

/// <summary><c>IDWriteColorGlyphRunEnumerator1</c>.</summary>
internal unsafe struct IDWriteColorGlyphRunEnumerator1
{
    private readonly void** _vtbl;

    private IDWriteColorGlyphRunEnumerator1* Self => (IDWriteColorGlyphRunEnumerator1*)Unsafe.AsPointer(ref this);

    public int MoveNext(int* hasRun) =>
        ((delegate* unmanaged[Stdcall]<IDWriteColorGlyphRunEnumerator1*, int*, int>)_vtbl[Slots.IDWriteColorGlyphRunEnumerator_MoveNext])(Self, hasRun);

    public int GetCurrentRun(DWRITE_COLOR_GLYPH_RUN1** run) =>
        ((delegate* unmanaged[Stdcall]<IDWriteColorGlyphRunEnumerator1*, DWRITE_COLOR_GLYPH_RUN1**, int>)_vtbl[Slots.IDWriteColorGlyphRunEnumerator1_GetCurrentRun])(Self, run);
}

/// <summary><c>DWRITE_COLOR_GLYPH_RUN1</c> (which begins with <c>DWRITE_COLOR_GLYPH_RUN</c>).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct DWRITE_COLOR_GLYPH_RUN1
{
    public DWRITE_GLYPH_RUN GlyphRun;
    public DWRITE_GLYPH_RUN_DESCRIPTION* GlyphRunDescription;
    public float BaselineOriginX;
    public float BaselineOriginY;
    public D2D1_COLOR_F RunColor;
    public ushort PaletteIndex;

    // DWRITE_COLOR_GLYPH_RUN is padded to its pointer alignment before DWRITE_COLOR_GLYPH_RUN1's own fields.
    private readonly ushort _padding0;
    private readonly int _padding1;

    public int GlyphImageFormat;
    public int MeasuringMode;
}

/// <summary>The flat Direct2D function.</summary>
internal static unsafe partial class D2D1
{
    [LibraryImport(Libraries.D2D1)]
    internal static partial int D2D1CreateFactory(int factoryType, Guid* iid, void* options, void** factory);
}

/// <summary><c>ID2D1Factory1</c>; only its WIC render target is used.</summary>
internal unsafe struct ID2D1Factory1
{
    private readonly void** _vtbl;

    public int CreateWicBitmapRenderTarget(void* bitmap, D2D1_RENDER_TARGET_PROPERTIES* properties, void** target) =>
        ((delegate* unmanaged[Stdcall]<ID2D1Factory1*, void*, D2D1_RENDER_TARGET_PROPERTIES*, void**, int>)_vtbl[Slots.ID2D1Factory_CreateWicBitmapRenderTarget])((ID2D1Factory1*)Unsafe.AsPointer(ref this), bitmap, properties, target);
}

/// <summary>
/// <c>ID2D1RenderTarget</c>, the methods every route for colour glyphs uses; reached through an
/// <c>ID2D1DeviceContext4</c> or <c>ID2D1DeviceContext7</c> as well, which derive from it.
/// </summary>
internal unsafe struct ID2D1RenderTarget
{
    private readonly void** _vtbl;

    private ID2D1RenderTarget* Self => (ID2D1RenderTarget*)Unsafe.AsPointer(ref this);

    public int CreateSolidColorBrush(D2D1_COLOR_F* color, void* properties, ID2D1SolidColorBrush** brush) =>
        ((delegate* unmanaged[Stdcall]<ID2D1RenderTarget*, D2D1_COLOR_F*, void*, ID2D1SolidColorBrush**, int>)_vtbl[Slots.ID2D1RenderTarget_CreateSolidColorBrush])(Self, color, properties, brush);

    public void SetTextAntialiasMode(int mode) =>
        ((delegate* unmanaged[Stdcall]<ID2D1RenderTarget*, int, void>)_vtbl[Slots.ID2D1RenderTarget_SetTextAntialiasMode])(Self, mode);

    public void SetTextRenderingParams(void* renderingParams) =>
        ((delegate* unmanaged[Stdcall]<ID2D1RenderTarget*, void*, void>)_vtbl[Slots.ID2D1RenderTarget_SetTextRenderingParams])(Self, renderingParams);

    public void PushAxisAlignedClip(D2D_RECT_F* clip, int antialiasMode) =>
        ((delegate* unmanaged[Stdcall]<ID2D1RenderTarget*, D2D_RECT_F*, int, void>)_vtbl[Slots.ID2D1RenderTarget_PushAxisAlignedClip])(Self, clip, antialiasMode);

    public void PopAxisAlignedClip() =>
        ((delegate* unmanaged[Stdcall]<ID2D1RenderTarget*, void>)_vtbl[Slots.ID2D1RenderTarget_PopAxisAlignedClip])(Self);

    public void Clear(D2D1_COLOR_F* color) =>
        ((delegate* unmanaged[Stdcall]<ID2D1RenderTarget*, D2D1_COLOR_F*, void>)_vtbl[Slots.ID2D1RenderTarget_Clear])(Self, color);

    public void BeginDraw() => ((delegate* unmanaged[Stdcall]<ID2D1RenderTarget*, void>)_vtbl[Slots.ID2D1RenderTarget_BeginDraw])(Self);

    public int EndDraw(ulong* tag1, ulong* tag2) =>
        ((delegate* unmanaged[Stdcall]<ID2D1RenderTarget*, ulong*, ulong*, int>)_vtbl[Slots.ID2D1RenderTarget_EndDraw])(Self, tag1, tag2);

    /// <summary>Draws a run's outlines in one brush: a COLRv0 layer, or a glyph without colour.</summary>
    public void DrawGlyphRun(D2D1_POINT_2F origin, DWRITE_GLYPH_RUN* run, ID2D1SolidColorBrush* brush, int measuringMode) =>
        ((delegate* unmanaged[Stdcall]<ID2D1RenderTarget*, D2D1_POINT_2F, DWRITE_GLYPH_RUN*, ID2D1SolidColorBrush*, int, void>)_vtbl[Slots.ID2D1RenderTarget_DrawGlyphRun])(Self, origin, run, brush, measuringMode);
}

/// <summary><c>ID2D1DeviceContext4</c>: the bitmap and SVG layers of a translated colour glyph run.</summary>
internal unsafe struct ID2D1DeviceContext4
{
    private readonly void** _vtbl;

    private ID2D1DeviceContext4* Self => (ID2D1DeviceContext4*)Unsafe.AsPointer(ref this);

    public void DrawColorBitmapGlyphRun(int glyphImageFormat, D2D1_POINT_2F origin, DWRITE_GLYPH_RUN* run, int measuringMode, int snapOption) =>
        ((delegate* unmanaged[Stdcall]<ID2D1DeviceContext4*, int, D2D1_POINT_2F, DWRITE_GLYPH_RUN*, int, int, void>)_vtbl[Slots.ID2D1DeviceContext4_DrawColorBitmapGlyphRun])(Self, glyphImageFormat, origin, run, measuringMode, snapOption);

    public void DrawSvgGlyphRun(D2D1_POINT_2F origin, DWRITE_GLYPH_RUN* run, ID2D1SolidColorBrush* defaultFill, void* svgStyle, uint paletteIndex, int measuringMode) =>
        ((delegate* unmanaged[Stdcall]<ID2D1DeviceContext4*, D2D1_POINT_2F, DWRITE_GLYPH_RUN*, ID2D1SolidColorBrush*, void*, uint, int, void>)_vtbl[Slots.ID2D1DeviceContext4_DrawSvgGlyphRun])(Self, origin, run, defaultFill, svgStyle, paletteIndex, measuringMode);
}

/// <summary><c>ID2D1DeviceContext7</c>: whole colour glyphs, COLRv1 paint graphs included (Windows 11).</summary>
internal unsafe struct ID2D1DeviceContext7
{
    private readonly void** _vtbl;

    private ID2D1DeviceContext7* Self => (ID2D1DeviceContext7*)Unsafe.AsPointer(ref this);

    public void DrawGlyphRunWithColorSupport(D2D1_POINT_2F origin, DWRITE_GLYPH_RUN* run, DWRITE_GLYPH_RUN_DESCRIPTION* description, ID2D1SolidColorBrush* brush, void* svgStyle, uint paletteIndex, int measuringMode, int snapOption) =>
        ((delegate* unmanaged[Stdcall]<ID2D1DeviceContext7*, D2D1_POINT_2F, DWRITE_GLYPH_RUN*, DWRITE_GLYPH_RUN_DESCRIPTION*, ID2D1SolidColorBrush*, void*, uint, int, int, void>)_vtbl[Slots.ID2D1DeviceContext7_DrawGlyphRunWithColorSupport])(Self, origin, run, description, brush, svgStyle, paletteIndex, measuringMode, snapOption);

    public void DrawPaintGlyphRun(D2D1_POINT_2F origin, DWRITE_GLYPH_RUN* run, ID2D1SolidColorBrush* brush, uint paletteIndex, int measuringMode) =>
        ((delegate* unmanaged[Stdcall]<ID2D1DeviceContext7*, D2D1_POINT_2F, DWRITE_GLYPH_RUN*, ID2D1SolidColorBrush*, uint, int, void>)_vtbl[Slots.ID2D1DeviceContext7_DrawPaintGlyphRun])(Self, origin, run, brush, paletteIndex, measuringMode);
}

/// <summary><c>ID2D1SolidColorBrush</c>.</summary>
internal unsafe struct ID2D1SolidColorBrush
{
    private readonly void** _vtbl;

    public void SetColor(D2D1_COLOR_F* color) =>
        ((delegate* unmanaged[Stdcall]<ID2D1SolidColorBrush*, D2D1_COLOR_F*, void>)_vtbl[Slots.ID2D1SolidColorBrush_SetColor])((ID2D1SolidColorBrush*)Unsafe.AsPointer(ref this), color);
}

/// <summary><c>D2D1_RENDER_TARGET_PROPERTIES</c>, with its <c>D2D1_PIXEL_FORMAT</c> inline.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct D2D1_RENDER_TARGET_PROPERTIES
{
    public int Type;
    public int Format;
    public int AlphaMode;
    public float DpiX;
    public float DpiY;
    public int Usage;
    public int MinLevel;
}

/// <summary><c>D2D1_COLOR_F</c>: straight-alpha floats.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct D2D1_COLOR_F
{
    public float R;
    public float G;
    public float B;
    public float A;
}

/// <summary><c>D2D_RECT_F</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct D2D_RECT_F
{
    public float Left;
    public float Top;
    public float Right;
    public float Bottom;
}
