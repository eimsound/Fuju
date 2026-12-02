using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary>The DirectComposition functions used by this assembly: the compositor clock and devices.</summary>
internal static unsafe partial class DComp
{
    /// <summary>
    /// <c>DCompositionWaitForCompositorClock</c>, or null where <c>dcomp.dll</c> does not export it (Windows 10): waits
    /// until the compositor's clock ticks, one of the handles (count, array) is signalled, or the timeout expires.
    /// Returns <c>WAIT_OBJECT_0 + i</c> for handle <c>i</c>, <c>WAIT_OBJECT_0 + count</c> for a clock tick,
    /// <c>WAIT_TIMEOUT</c> or <c>WAIT_FAILED</c>.
    /// </summary>
    /// <remarks>
    /// Looked up at run time instead of imported: an executable that imports a function the system lacks is refused by
    /// the loader before it runs. <c>dcomp.dll</c> is already loaded in an executable, which imports
    /// <c>DCompositionCreateDevice</c>; <c>LoadLibraryExW</c> then returns that module, and loads it where the import
    /// binds lazily (a test host).
    /// </remarks>
    internal static readonly delegate* unmanaged<uint, nint*, uint, uint> WaitForCompositorClock = ResolveWaitForCompositorClock();

    /// <summary><c>DCompositionCreateDevice</c>: a device on a DXGI device, as the interface <paramref name="iid"/> names.</summary>
    [LibraryImport(Libraries.DComp)]
    internal static partial int DCompositionCreateDevice(void* dxgiDevice, Guid* iid, void** device);

    private static delegate* unmanaged<uint, nint*, uint, uint> ResolveWaitForCompositorClock()
    {
        nint module;
        fixed (char* name = "dcomp.dll")
            module = Kernel32.LoadLibraryExW(name, 0, Kernel32.LOAD_LIBRARY_SEARCH_SYSTEM32);
        if (module == 0)
            return null;
        fixed (byte* proc = "DCompositionWaitForCompositorClock\0"u8)
            return (delegate* unmanaged<uint, nint*, uint, uint>)Kernel32.GetProcAddress(module, proc);
    }
}
