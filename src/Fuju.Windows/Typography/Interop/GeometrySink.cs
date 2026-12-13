using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

using Fuju.Windows.Interop;

namespace Fuju.Windows.Typography.Interop;

/// <summary>
/// An <c>ID2D1SimplifiedGeometrySink</c> (DirectWrite's <c>IDWriteGeometrySink</c>) implemented in C#, as
/// <see cref="TextRenderer"/> is: a block of native memory holding a pointer to a table of
/// <c>[UnmanagedCallersOnly]</c> functions and a <see cref="GCHandle"/> to the sink, which appends the figures
/// <c>IDWriteFontFace::GetGlyphRunOutline</c> gives to a <see cref="PathBuilder"/> through a transform.
/// </summary>
/// <remarks>
/// <para>
/// Every figure is closed, whatever its end flag says, so that a stroke never caps a glyph's contour. The fill mode
/// and segment flags are ignored: a glyph outline fills with the non-zero rule, which paths use.
/// </para>
/// <para>
/// Lifetime: the owner frees the object with <see cref="Dispose"/>. DirectWrite holds references only for the
/// duration of the call, so <c>AddRef</c> and <c>Release</c> count nothing. A managed exception never unwinds into
/// DirectWrite: it is caught, recorded and rethrown by <see cref="End"/>.
/// </para>
/// </remarks>
internal sealed unsafe class GeometrySink : IDisposable
{
    private const int MethodCount = 10;

    [StructLayout(LayoutKind.Sequential)]
    private struct Block
    {
        public void** Vtable;
        public nint Sink;
    }

    private static readonly void** s_vtable = CreateVtable();

    private readonly GCHandle _handle;
    private PathBuilder? _path;
    private Matrix3x2 _transform;
    private bool _open;
    private ExceptionDispatchInfo? _failure;

    public GeometrySink()
    {
        _handle = GCHandle.Alloc(this);
        var block = (Block*)NativeMemory.Alloc((nuint)sizeof(Block));
        block->Vtable = s_vtable;
        block->Sink = GCHandle.ToIntPtr(_handle);
        Native = block;
    }

    /// <summary>The COM object to pass to DirectWrite.</summary>
    public void* Native { get; private set; }

    /// <summary>Starts appending to a path, the outline's points mapped by a transform.</summary>
    public void Begin(PathBuilder path, Matrix3x2 transform)
    {
        _path = path;
        _transform = transform;
        _open = false;
        _failure = null;
    }

    /// <summary>Closes the last figure, forgets the path and throws what a method caught.</summary>
    public void End()
    {
        ExceptionDispatchInfo? failure = _failure;
        try
        {
            if (failure is null && _open)
            {
                _path!.Close();
            }
        }
        finally
        {
            _path = null;
            _failure = null;
            _open = false;
        }

        failure?.Throw();
    }

    public void Dispose()
    {
        if (Native != null)
        {
            NativeMemory.Free(Native);
            Native = null;
            _handle.Free();
        }
    }

    private Vector2 Map(D2D1_POINT_2F p) => Vector2.Transform(new Vector2(p.X, p.Y), _transform);

    private static GeometrySink From(void* self) => Unsafe.As<GeometrySink>(GCHandle.FromIntPtr(((Block*)self)->Sink).Target!);

    private static void** CreateVtable()
    {
        void** table = (void**)RuntimeHelpers.AllocateTypeAssociatedMemory(typeof(GeometrySink), MethodCount * sizeof(void*));
        table[Com.IUnknown_QueryInterface] = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)&QueryInterface;
        table[Com.IUnknown_AddRef] = (delegate* unmanaged[Stdcall]<void*, uint>)&AddRef;
        table[Com.IUnknown_Release] = (delegate* unmanaged[Stdcall]<void*, uint>)&Release;
        table[Slots.ID2D1SimplifiedGeometrySink_SetFillMode] = (delegate* unmanaged[Stdcall]<void*, int, void>)&SetFillMode;
        table[Slots.ID2D1SimplifiedGeometrySink_SetSegmentFlags] = (delegate* unmanaged[Stdcall]<void*, int, void>)&SetSegmentFlags;
        table[Slots.ID2D1SimplifiedGeometrySink_BeginFigure] = (delegate* unmanaged[Stdcall]<void*, D2D1_POINT_2F, int, void>)&BeginFigure;
        table[Slots.ID2D1SimplifiedGeometrySink_AddLines] = (delegate* unmanaged[Stdcall]<void*, D2D1_POINT_2F*, uint, void>)&AddLines;
        table[Slots.ID2D1SimplifiedGeometrySink_AddBeziers] = (delegate* unmanaged[Stdcall]<void*, D2D1_BEZIER_SEGMENT*, uint, void>)&AddBeziers;
        table[Slots.ID2D1SimplifiedGeometrySink_EndFigure] = (delegate* unmanaged[Stdcall]<void*, int, void>)&EndFigure;
        table[Slots.ID2D1SimplifiedGeometrySink_Close] = (delegate* unmanaged[Stdcall]<void*, int>)&Close;
        return table;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int QueryInterface(void* self, Guid* iid, void** result)
    {
        if (*iid == Iids.IUnknown || *iid == Iids.ID2D1SimplifiedGeometrySink)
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
    private static void SetFillMode(void* self, int mode)
    {
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void SetSegmentFlags(void* self, int flags)
    {
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void BeginFigure(void* self, D2D1_POINT_2F start, int figureBegin)
    {
        GeometrySink sink = From(self);
        if (sink._failure is not null)
        {
            return;
        }

        try
        {
            if (sink._open)
            {
                sink._path!.Close();
            }

            Vector2 p = sink.Map(start);
            sink._path!.MoveTo(p.X, p.Y);
            sink._open = true;
        }
        catch (Exception e)
        {
            sink._failure = ExceptionDispatchInfo.Capture(e);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void AddLines(void* self, D2D1_POINT_2F* points, uint count)
    {
        GeometrySink sink = From(self);
        if (sink._failure is not null)
        {
            return;
        }

        try
        {
            for (uint i = 0; i < count; i++)
            {
                Vector2 p = sink.Map(points[i]);
                sink._path!.LineTo(p.X, p.Y);
            }

            sink._open = true;
        }
        catch (Exception e)
        {
            sink._failure = ExceptionDispatchInfo.Capture(e);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void AddBeziers(void* self, D2D1_BEZIER_SEGMENT* beziers, uint count)
    {
        GeometrySink sink = From(self);
        if (sink._failure is not null)
        {
            return;
        }

        try
        {
            for (uint i = 0; i < count; i++)
            {
                Vector2 c1 = sink.Map(beziers[i].Point1), c2 = sink.Map(beziers[i].Point2), p = sink.Map(beziers[i].Point3);
                sink._path!.CubicTo(c1.X, c1.Y, c2.X, c2.Y, p.X, p.Y);
            }

            sink._open = true;
        }
        catch (Exception e)
        {
            sink._failure = ExceptionDispatchInfo.Capture(e);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void EndFigure(void* self, int figureEnd)
    {
        GeometrySink sink = From(self);
        if (sink._failure is not null)
        {
            return;
        }

        try
        {
            if (sink._open)
            {
                sink._path!.Close();
            }

            sink._open = false;
        }
        catch (Exception e)
        {
            sink._failure = ExceptionDispatchInfo.Capture(e);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int Close(void* self) => DW.S_OK;
}
