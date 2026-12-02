using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary>
/// Calls into COM objects without any marshalling layer; the one COM helper of this assembly, used by the
/// renderer (<c>Direct3D/</c>), the text system (<c>Typography/</c>) and the platform alike.
/// </summary>
/// <remarks>
/// <para>
/// An interface pointer points at an object whose first field is a pointer to a table of function
/// pointers, the vtable. Method N is <c>(*(void***)obj)[N]</c>, called with the object itself as the
/// first argument. The interfaces this assembly uses are declared as structs whose only field is that
/// table pointer, with one method per COM method calling through a slot number (<c>Direct3D/Slots.cs</c>,
/// <c>Typography/Interop/Slots.cs</c>, and the <c>IUnknown</c> slots here); they are only ever used
/// through pointers. Slot numbers, interface identifiers, constants and struct layouts are checked against
/// the Windows SDK headers by <c>Fuju.Windows.Tests</c>, through a C++ probe generated from these sources
/// and compiled against the headers at build time (<c>Interop/AbiProbe.targets</c>).
/// </para>
/// <para>
/// On x64 there is one calling convention, so <c>unmanaged[Stdcall]</c> is documentation only. A COM
/// method that returns a struct by value would need <c>[MemberFunction]</c>; none of the methods used
/// here does.
/// </para>
/// <para>
/// <b>Failures.</b> <see cref="Check"/> throws a <see cref="COMException"/> whose message names the call
/// and whose <see cref="Exception.HResult"/> is the failing HRESULT, so that callers that must react to a
/// particular code (a removed device, say) can tell it from the exception.
/// </para>
/// </remarks>
internal static unsafe class Com
{
    // IUnknown, the first three slots of every interface. A trailing "// overload Result(Arguments)" selects one
    // of several C++ overloads for the ABI probe.
    public const int IUnknown_QueryInterface = 0; // overload HRESULT(REFIID, void**)
    public const int IUnknown_AddRef = 1;
    public const int IUnknown_Release = 2;

    /// <summary>The address of vtable slot <paramref name="slot"/> of a COM object.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void* Slot(void* obj, int slot) => (*(void***)obj)[slot];

    /// <summary><c>IUnknown::QueryInterface</c>.</summary>
    internal static int QueryInterface(void* obj, Guid* iid, void** result) =>
        ((delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)Slot(obj, IUnknown_QueryInterface))(obj, iid, result);

    /// <summary><c>IUnknown::AddRef</c>.</summary>
    internal static uint AddRef(void* obj) =>
        ((delegate* unmanaged[Stdcall]<void*, uint>)Slot(obj, IUnknown_AddRef))(obj);

    /// <summary><c>IUnknown::Release</c>; returns the remaining reference count. Does nothing for null.</summary>
    internal static uint Release(void* obj) =>
        obj == null ? 0 : ((delegate* unmanaged[Stdcall]<void*, uint>)Slot(obj, IUnknown_Release))(obj);

    /// <summary>Releases a reference if there is one and clears the pointer.</summary>
    internal static void Release(ref void* obj)
    {
        void* p = obj;
        obj = null;
        Release(p);
    }

    /// <summary>Releases a reference if there is one and clears the pointer.</summary>
    internal static void Release<T>(ref T* obj)
        where T : unmanaged
    {
        T* p = obj;
        obj = null;
        Release(p);
    }

    /// <summary>Queries for an interface; returns null if the object does not implement it.</summary>
    internal static void* Query(void* obj, in Guid iid)
    {
        Guid copy = iid;
        void* result = null;
        return QueryInterface(obj, &copy, &result) < 0 ? null : result;
    }

    /// <summary>Throws if an HRESULT reports failure. Positive "success with information" codes pass.</summary>
    /// <param name="hr">The HRESULT.</param>
    /// <param name="what">The call that returned it, for the message.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Check(int hr, string what)
    {
        if (hr < 0)
            Fail(hr, what);
    }

    /// <summary>Throws the exception that <see cref="Check"/> throws for a failed call.</summary>
    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Fail(int hr, string what) =>
        throw new COMException(what + " failed with HRESULT 0x" + ((uint)hr).ToString("X8", CultureInfo.InvariantCulture) + ".", hr);
}
