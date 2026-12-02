using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary>The shell scaling functions used by this assembly.</summary>
internal static unsafe partial class Shcore
{
    internal const int MDT_EFFECTIVE_DPI = 0;

    /// <summary><c>GetDpiForMonitor</c>: the DPI a per-monitor aware window on that monitor uses.</summary>
    [LibraryImport(Libraries.Shcore)]
    internal static partial int GetDpiForMonitor(nint monitor, int type, uint* dpiX, uint* dpiY);
}
