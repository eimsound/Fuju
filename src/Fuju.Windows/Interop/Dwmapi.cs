using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary>The desktop window manager functions used by this assembly.</summary>
internal static unsafe partial class Dwmapi
{
    internal const uint DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    internal const uint DWMWA_SYSTEMBACKDROP_TYPE = 38;
    internal const uint DWMSBT_NONE = 1;
    internal const uint DWMSBT_MAINWINDOW = 2;
    internal const uint DWMSBT_TRANSIENTWINDOW = 3;
    internal const uint DWMSBT_TABBEDWINDOW = 4;
    internal const uint DWMWA_CLOAKED = 14;
    internal const uint DWMWA_USE_HOSTBACKDROPBRUSH = 17;

    /// <summary>What <c>DwmSetWindowAttribute</c> returns for an attribute the system does not know.</summary>
    internal const int E_INVALIDARG = unchecked((int)0x80070057);

    /// <summary><c>MARGINS</c>: all -1 extends the frame over the whole client area.</summary>
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    internal struct MARGINS
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [LibraryImport(Libraries.Dwmapi)]
    internal static partial int DwmSetWindowAttribute(nint window, uint attribute, void* value, uint size);

    /// <summary>Blocks until the desktop window manager's next composition; fails at once where it is not composing.</summary>
    [LibraryImport(Libraries.Dwmapi)]
    internal static partial int DwmFlush();

    [LibraryImport(Libraries.Dwmapi)]
    internal static partial int DwmExtendFrameIntoClientArea(nint window, MARGINS* margins);

    /// <summary>The colour of window frames, <c>0xAARRGGBB</c>; <paramref name="opaqueBlend"/> is a BOOL.</summary>
    [LibraryImport(Libraries.Dwmapi)]
    internal static partial int DwmGetColorizationColor(uint* color, int* opaqueBlend);

    [LibraryImport(Libraries.Dwmapi)]
    internal static partial int DwmGetWindowAttribute(nint window, uint attribute, void* value, uint size);

    /// <summary>Whether the desktop window manager has cloaked a window (any reason); false if it cannot tell.</summary>
    internal static bool IsCloaked(nint window)
    {
        uint cloaked = 0;
        return DwmGetWindowAttribute(window, DWMWA_CLOAKED, &cloaked, sizeof(uint)) >= 0 && cloaked != 0;
    }
}
