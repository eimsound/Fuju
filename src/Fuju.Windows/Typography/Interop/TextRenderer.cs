using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

using Fuju.Windows.Interop;

namespace Fuju.Windows.Typography.Interop;

/// <summary>
/// Receives the glyph runs of a text layout. <c>IDWriteTextLayout::Draw</c> is called with a
/// <see cref="GCHandle"/> to a sink as its drawing context, and <see cref="TextRenderer"/> forwards each run here.
/// </summary>
internal abstract unsafe class GlyphRunSink
{
    private ExceptionDispatchInfo? _failure;

    /// <summary>Called once per glyph run, in the order DirectWrite draws them. The pointers are valid only during the call.</summary>
    /// <param name="baselineOriginX">The run's origin: its left end for left-to-right runs, its right end for right-to-left runs.</param>
    /// <param name="baselineOriginY">The baseline, in the layout's coordinates (y down).</param>
    /// <param name="run">The glyphs, in logical order.</param>
    /// <param name="description">The run's text and cluster map; may be null.</param>
    public abstract void OnGlyphRun(float baselineOriginX, float baselineOriginY, DWRITE_GLYPH_RUN* run, DWRITE_GLYPH_RUN_DESCRIPTION* description);

    /// <summary>Records an exception thrown by <see cref="OnGlyphRun"/>; the first one is kept.</summary>
    public void Fail(Exception exception) => _failure ??= ExceptionDispatchInfo.Capture(exception);

    /// <summary>Rethrows a recorded exception, with its original stack trace, and clears it.</summary>
    public void ThrowIfFailed()
    {
        ExceptionDispatchInfo? failure = _failure;
        _failure = null;
        failure?.Throw();
    }
}

/// <summary>
/// An <c>IDWriteTextRenderer</c> implemented in C#: a block of native memory whose only field points at a table of
/// <c>[UnmanagedCallersOnly]</c> functions. No <c>ComWrappers</c>, no generated marshalling.
/// </summary>
/// <remarks>
/// <para>
/// The object never draws: it hands each glyph run to the <see cref="GlyphRunSink"/> passed as the drawing context,
/// and ignores underlines, strikethroughs and inline objects (the text system creates none). Pixel snapping is
/// disabled, the transform is the identity and a DIP is one pixel, so positions arrive in exact logical pixels.
/// </para>
/// <para>
/// Lifetime: the owner frees the object with <see cref="Free"/>. DirectWrite holds references only for the
/// duration of <c>Draw</c>, so <c>AddRef</c> and <c>Release</c> count nothing. A managed exception never unwinds
/// into DirectWrite: it is caught, recorded on the sink and rethrown by the caller after <c>Draw</c> returns.
/// </para>
/// </remarks>
internal static unsafe class TextRenderer
{
    private const int MethodCount = 10;

    /// <summary>The shared method table, allocated once for the process and never freed.</summary>
    private static readonly void** s_vtable = CreateVtable();

    /// <summary>Creates a renderer object; free it with <see cref="Free"/>.</summary>
    public static void* Create()
    {
        void** obj = (void**)NativeMemory.Alloc((nuint)sizeof(void*));
        *obj = s_vtable;
        return obj;
    }

    public static void Free(void* obj) => NativeMemory.Free(obj);

    private static void** CreateVtable()
    {
        void** table = (void**)RuntimeHelpers.AllocateTypeAssociatedMemory(typeof(TextRenderer), MethodCount * sizeof(void*));
        table[Com.IUnknown_QueryInterface] = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)&QueryInterface;
        table[Com.IUnknown_AddRef] = (delegate* unmanaged[Stdcall]<void*, uint>)&AddRef;
        table[Com.IUnknown_Release] = (delegate* unmanaged[Stdcall]<void*, uint>)&Release;
        table[Slots.IDWritePixelSnapping_IsPixelSnappingDisabled] = (delegate* unmanaged[Stdcall]<void*, void*, int*, int>)&IsPixelSnappingDisabled;
        table[Slots.IDWritePixelSnapping_GetCurrentTransform] = (delegate* unmanaged[Stdcall]<void*, void*, DWRITE_MATRIX*, int>)&GetCurrentTransform;
        table[Slots.IDWritePixelSnapping_GetPixelsPerDip] = (delegate* unmanaged[Stdcall]<void*, void*, float*, int>)&GetPixelsPerDip;
        table[Slots.IDWriteTextRenderer_DrawGlyphRun] = (delegate* unmanaged[Stdcall]<void*, void*, float, float, int, DWRITE_GLYPH_RUN*, DWRITE_GLYPH_RUN_DESCRIPTION*, void*, int>)&DrawGlyphRun;
        table[Slots.IDWriteTextRenderer_DrawUnderline] = (delegate* unmanaged[Stdcall]<void*, void*, float, float, void*, void*, int>)&DrawDecoration;
        table[Slots.IDWriteTextRenderer_DrawStrikethrough] = (delegate* unmanaged[Stdcall]<void*, void*, float, float, void*, void*, int>)&DrawDecoration;
        table[Slots.IDWriteTextRenderer_DrawInlineObject] = (delegate* unmanaged[Stdcall]<void*, void*, float, float, void*, int, int, void*, int>)&DrawInlineObject;
        return table;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int QueryInterface(void* self, Guid* iid, void** result)
    {
        if (*iid == Iids.IUnknown || *iid == Iids.IDWritePixelSnapping || *iid == Iids.IDWriteTextRenderer)
        {
            *result = self;
            return DW.S_OK;
        }

        *result = null;
        return DW.E_NOINTERFACE;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint AddRef(void* self) => 2;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint Release(void* self) => 1;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int IsPixelSnappingDisabled(void* self, void* context, int* disabled)
    {
        *disabled = 1;
        return DW.S_OK;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int GetCurrentTransform(void* self, void* context, DWRITE_MATRIX* transform)
    {
        *transform = new DWRITE_MATRIX { M11 = 1, M22 = 1 };
        return DW.S_OK;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int GetPixelsPerDip(void* self, void* context, float* pixelsPerDip)
    {
        *pixelsPerDip = 1;
        return DW.S_OK;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int DrawGlyphRun(void* self, void* context, float x, float y, int measuringMode, DWRITE_GLYPH_RUN* run, DWRITE_GLYPH_RUN_DESCRIPTION* description, void* effect)
    {
        GlyphRunSink? sink = null;
        try
        {
            sink = (GlyphRunSink)GCHandle.FromIntPtr((nint)context).Target!;
            sink.OnGlyphRun(x, y, run, description);
            return DW.S_OK;
        }
        catch (Exception e)
        {
            sink?.Fail(e);
            return DW.E_FAIL;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int DrawDecoration(void* self, void* context, float x, float y, void* decoration, void* effect) => DW.S_OK;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int DrawInlineObject(void* self, void* context, float x, float y, void* inlineObject, int isSideways, int isRightToLeft, void* effect) => DW.S_OK;
}
