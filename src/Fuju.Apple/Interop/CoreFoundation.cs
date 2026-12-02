using System.Runtime.InteropServices;

namespace Fuju.Apple.Interop;

/// <summary>The part of Core Foundation shared by the rest of this assembly.</summary>
internal static unsafe partial class CoreFoundation
{
    [LibraryImport(Libraries.CoreFoundation)]
    internal static partial void CFRelease(void* cf);

    [LibraryImport(Libraries.CoreFoundation)]
    internal static partial void* CFRetain(void* cf);

    [LibraryImport(Libraries.CoreFoundation)]
    internal static partial double CFAbsoluteTimeGetCurrent();
}
