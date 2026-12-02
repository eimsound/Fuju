using System.Runtime.InteropServices;
using Fuju.Linux.Interop;

namespace Fuju.Linux.X11.Interop;

/// <summary>xcb_translate_coordinates_reply_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 16)]
internal struct XcbTranslateCoordinatesReply
{
    [FieldOffset(1)] public byte SameScreen;
    [FieldOffset(8)] public uint Child;
    [FieldOffset(12)] public short DstX;
    [FieldOffset(14)] public short DstY;
}

/// <summary>
/// The requests only window features and popups make (coordinates, colormaps for an ARGB visual, ungrabbing the pointer
/// before a window-manager move, a light-dismissed popup's pointer grab), bound on first use from the libraries <see cref="Xcb"/> has already opened, so that an
/// application that uses none of those features neither binds nor keeps them.
/// </summary>
internal static unsafe class XcbWindowing
{
    public const uint CwBorderPixel = 0x8;
    public const uint CwWinGravity = 0x20;
    public const uint CwOverrideRedirect = 0x200;
    public const uint CwColormap = 0x2000;
    public const ushort ConfigWindowX = 0x1;
    public const ushort ConfigWindowY = 0x2;
    public const ushort ConfigWindowStackMode = 0x40;
    public const uint StackModeAbove = 0;
    public const byte ColormapAllocNone = 0;
    public const byte VisualClassTrueColor = 4;
    public const uint GravityStatic = 10;

    private static bool s_loaded;

    public static delegate* unmanaged<nint, uint, uint, short, short, uint> TranslateCoordinates;
    public static delegate* unmanaged<nint, uint, XcbGenericError**, XcbTranslateCoordinatesReply*> TranslateCoordinatesReply;
    public static delegate* unmanaged<nint, byte, uint, uint, uint, uint> CreateColormap;
    public static delegate* unmanaged<nint, uint, uint> FreeColormap;
    public static delegate* unmanaged<nint, uint, uint> UngrabPointer;
    public static delegate* unmanaged<nint, uint, uint> UnmapWindow;
    public static delegate* unmanaged<nint, uint, ushort, uint> InputXiUngrabDevice;
    public static delegate* unmanaged<nint, uint, uint, uint, ushort, byte, byte, byte, ushort, uint*, uint> InputXiGrabDevice;
    public static delegate* unmanaged<nint, uint, XcbGenericError**, XiGrabDeviceReply*> InputXiGrabDeviceReply;

    /// <summary>Binds the functions; false if one is missing (an incomplete libxcb).</summary>
    public static bool Load()
    {
        if (s_loaded)
            return TranslateCoordinates != null;
        s_loaded = true;
        SharedLibrary xcb = SharedLibrary.Open(Libraries.Xcb);
        TranslateCoordinates = (delegate* unmanaged<nint, uint, uint, short, short, uint>)xcb.OptionalSymbol("xcb_translate_coordinates"u8);
        TranslateCoordinatesReply = (delegate* unmanaged<nint, uint, XcbGenericError**, XcbTranslateCoordinatesReply*>)xcb.OptionalSymbol("xcb_translate_coordinates_reply"u8);
        CreateColormap = (delegate* unmanaged<nint, byte, uint, uint, uint, uint>)xcb.OptionalSymbol("xcb_create_colormap"u8);
        FreeColormap = (delegate* unmanaged<nint, uint, uint>)xcb.OptionalSymbol("xcb_free_colormap"u8);
        UngrabPointer = (delegate* unmanaged<nint, uint, uint>)xcb.OptionalSymbol("xcb_ungrab_pointer"u8);
        UnmapWindow = (delegate* unmanaged<nint, uint, uint>)xcb.OptionalSymbol("xcb_unmap_window"u8);
        SharedLibrary input = SharedLibrary.Open(Libraries.XcbXInput);
        InputXiUngrabDevice = (delegate* unmanaged<nint, uint, ushort, uint>)input.OptionalSymbol("xcb_input_xi_ungrab_device"u8);
        InputXiGrabDevice = (delegate* unmanaged<nint, uint, uint, uint, ushort, byte, byte, byte, ushort, uint*, uint>)input.OptionalSymbol("xcb_input_xi_grab_device"u8);
        InputXiGrabDeviceReply = (delegate* unmanaged<nint, uint, XcbGenericError**, XiGrabDeviceReply*>)input.OptionalSymbol("xcb_input_xi_grab_device_reply"u8);
        if (TranslateCoordinatesReply == null || CreateColormap == null || FreeColormap == null || UngrabPointer == null || UnmapWindow == null)
            TranslateCoordinates = null;
        return TranslateCoordinates != null;
    }

    /// <summary>
    /// The first 32-bit TrueColor visual of a screen (the ARGB visual of the Composite extension), or 0. Reads the
    /// screen's depth list, which follows <c>xcb_screen_t</c> in the connection's setup data.
    /// </summary>
    public static uint FindArgbVisual(XcbScreen* screen)
    {
        byte* p = (byte*)screen;
        int depths = p[39]; // allowed_depths_len
        p += 40; // sizeof(xcb_screen_t)
        for (int d = 0; d < depths; d++)
        {
            byte depth = p[0];
            int visuals = *(ushort*)(p + 2);
            byte* visual = p + 8; // sizeof(xcb_depth_t)
            for (int v = 0; v < visuals; v++, visual += 24) // sizeof(xcb_visualtype_t)
            {
                if (depth == 32 && visual[4] == VisualClassTrueColor)
                    return *(uint*)visual;
            }
            p = visual;
        }
        return 0;
    }
}
