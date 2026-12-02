using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary>
/// The managed side of a COM object implemented in C# that the system keeps references to: OLE holds an
/// <c>IDropTarget</c> while its window is registered and an <c>IDataObject</c> for as long as a target or the clipboard
/// wants it. <see cref="ComObject"/> creates the native object; its reference count is real, and this object is
/// released when the count reaches zero.
/// </summary>
internal abstract class ComOwner(WindowsPlatform? platform)
{
    /// <summary>The platform whose message loop rethrows what the object's methods throw.</summary>
    public WindowsPlatform? Platform { get; } = platform;

    /// <summary>The last reference to the native object went away; it is freed after this returns.</summary>
    public virtual void OnFinalRelease()
    {
    }

    /// <summary>Hands an exception caught at the COM boundary to the platform; never throws.</summary>
    public void Report(Exception exception)
    {
        try
        {
            Platform?.ReportCallbackError(exception);
        }
        catch
        {
            // Reporting must not throw into the native caller either.
        }
    }
}

/// <summary>
/// Native COM objects whose methods are C#: a block of native memory whose first field points at a table of
/// <c>[UnmanagedCallersOnly]</c> functions, followed by a <see cref="GCHandle"/> to the <see cref="ComOwner"/> and the
/// reference count. No <c>ComWrappers</c>, no generated marshalling, as for <c>TextRenderer</c>.
/// </summary>
/// <remarks>
/// <para>
/// <c>AddRef</c> and <c>Release</c> are shared by every object with this layout (<see cref="AddRef"/>,
/// <see cref="Release"/>); each table points its slots 1 and 2 at them. The count is changed with interlocked
/// operations, although every object here lives in the UI thread's single-threaded apartment and is only called on
/// that thread. A method that finds its owner gone (a late call after the final release cannot happen, but a call on
/// an object whose owner threw while being created can) fails with <c>E_UNEXPECTED</c>.
/// </para>
/// <para>
/// A managed exception must never unwind into OLE: every method catches, hands the exception to the platform (which
/// rethrows it from its message loop) and returns a failure code.
/// </para>
/// </remarks>
internal static unsafe class ComObject
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Block
    {
        public void** Vtable;
        public nint Owner;
        public int Count;
    }

    /// <summary>Creates a native object with one reference, which the caller owns.</summary>
    public static void* Create(void** vtable, ComOwner owner)
    {
        var block = (Block*)NativeMemory.Alloc((nuint)sizeof(Block));
        block->Vtable = vtable;
        block->Owner = GCHandle.ToIntPtr(GCHandle.Alloc(owner));
        block->Count = 1;
        return block;
    }

    /// <summary>The managed owner of a native object created here, or null.</summary>
    public static T? Owner<T>(void* self)
        where T : ComOwner
    {
        nint handle = ((Block*)self)->Owner;
        return handle == 0 ? null : GCHandle.FromIntPtr(handle).Target as T;
    }

    /// <summary>Whether a COM pointer is an object created here with the given table.</summary>
    public static bool Is(void* obj, void** vtable) => obj != null && ((Block*)obj)->Vtable == vtable;

    /// <summary>Allocates a method table that lives as long as the process, with the shared <c>AddRef</c> and <c>Release</c>.</summary>
    public static void** CreateVtable(Type owner, int methods)
    {
        void** table = (void**)RuntimeHelpers.AllocateTypeAssociatedMemory(owner, methods * sizeof(void*));
        table[Com.IUnknown_AddRef] = (delegate* unmanaged[Stdcall]<void*, uint>)&AddRef;
        table[Com.IUnknown_Release] = (delegate* unmanaged[Stdcall]<void*, uint>)&Release;
        return table;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint AddRef(void* self) => (uint)Interlocked.Increment(ref ((Block*)self)->Count);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint Release(void* self)
    {
        var block = (Block*)self;
        int count = Interlocked.Decrement(ref block->Count);
        if (count != 0)
            return (uint)count;

        nint handle = block->Owner;
        block->Owner = 0;
        if (handle != 0)
        {
            GCHandle gc = GCHandle.FromIntPtr(handle);
            var owner = gc.Target as ComOwner;
            gc.Free();
            try
            {
                owner?.OnFinalRelease();
            }
            catch (Exception e)
            {
                owner?.Report(e);
            }
        }

        NativeMemory.Free(block);
        return 0;
    }

    /// <summary>
    /// A <c>QueryInterface</c> answer for an object that implements <c>IUnknown</c> and one interface: the same pointer,
    /// with a reference added.
    /// </summary>
    public static int Answer(void* self, Guid* iid, void** result, in Guid implemented)
    {
        if (result == null)
            return Ole.E_POINTER;
        if (*iid == OleIids.IUnknown || *iid == implemented)
        {
            Interlocked.Increment(ref ((Block*)self)->Count);
            *result = self;
            return 0;
        }

        *result = null;
        return Ole.E_NOINTERFACE;
    }
}
