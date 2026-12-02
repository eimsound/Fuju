using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary>The session's end: <c>WM_QUERYENDSESSION</c>, <c>WM_ENDSESSION</c> and shutdown-block reasons (WinUser.h).</summary>
internal static unsafe partial class User32
{
    internal const uint WM_QUERYENDSESSION = 0x0011;
    internal const uint WM_ENDSESSION = 0x0016;

    /// <summary>In <c>lParam</c>: the system is ending the session whatever the application answers.</summary>
    internal const uint ENDSESSION_CRITICAL = 0x40000000;

    [LibraryImport(Libraries.User32, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int ShutdownBlockReasonCreate(nint window, string reason);

    [LibraryImport(Libraries.User32)]
    internal static partial int ShutdownBlockReasonDestroy(nint window);
}
