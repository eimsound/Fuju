using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary>The flat DirectWrite functions; the interfaces are in <c>Typography/Interop/</c>.</summary>
internal static unsafe partial class DWrite
{
    [LibraryImport(Libraries.DWrite)]
    internal static partial int DWriteCreateFactory(int factoryType, Guid* iid, void** factory);
}
