using System.Runtime.InteropServices;
using Fuju.Linux.Interop;

namespace Fuju.Linux.X11.Interop;

/// <summary>xcb_query_tree_reply_t; the children follow it.</summary>
[StructLayout(LayoutKind.Explicit, Size = 32)]
internal struct XcbQueryTreeReply
{
    [FieldOffset(8)] public uint Root;
    [FieldOffset(12)] public uint Parent;
    [FieldOffset(16)] public ushort ChildrenLength;
}

/// <summary>xcb_get_geometry_reply_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 24)]
internal struct XcbGetGeometryReply
{
    [FieldOffset(1)] public byte Depth;
    [FieldOffset(12)] public short X;
    [FieldOffset(14)] public short Y;
    [FieldOffset(16)] public ushort Width;
    [FieldOffset(18)] public ushort Height;
    [FieldOffset(20)] public ushort BorderWidth;
}

/// <summary>xcb_get_window_attributes_reply_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 44)]
internal struct XcbGetWindowAttributesReply
{
    [FieldOffset(12)] public ushort Class;
    [FieldOffset(26)] public byte MapState;
    [FieldOffset(27)] public byte OverrideRedirect;
}

/// <summary>xcb_get_atom_name_reply_t; the name follows it.</summary>
[StructLayout(LayoutKind.Explicit, Size = 32)]
internal struct XcbGetAtomNameReply
{
    [FieldOffset(8)] public ushort NameLength;
}

/// <summary>xcb_query_pointer_reply_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 28)]
internal struct XcbQueryPointerReply
{
    [FieldOffset(16)] public short RootX;
    [FieldOffset(18)] public short RootY;
    [FieldOffset(24)] public ushort Mask;
}

/// <summary>xcb_grab_keyboard_reply_t (and xcb_grab_pointer_reply_t).</summary>
[StructLayout(LayoutKind.Explicit, Size = 8)]
internal struct XcbGrabReply
{
    [FieldOffset(1)] public byte Status;
}

/// <summary>xcb_input_xi_grab_device_reply_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 32)]
internal struct XiGrabDeviceReply
{
    [FieldOffset(8)] public byte Status;
}

/// <summary>
/// The requests only drag and drop makes (the drag loop's grabs, the window tree the drop target is looked up in, the
/// drag image, atom names), bound on first use from the libraries <see cref="Xcb"/> has already opened, so that an
/// application without drag and drop neither binds nor keeps them.
/// </summary>
internal static unsafe class XcbDragDrop
{
    public const byte MapStateViewable = 2;
    public const ushort WindowClassInputOnly = 2;
    public const byte GrabModeAsync = 1;
    public const byte ImageFormatZPixmap = 2;
    public const ushort Button1Mask = 0x100;
    public const ushort ShiftMask = 1;
    public const ushort ControlMask = 4;
    public const ushort Mod1Mask = 8;
    public const ushort Mod4Mask = 0x40;

    private static bool s_loaded;

    public static delegate* unmanaged<nint, uint, uint> QueryTree;
    public static delegate* unmanaged<nint, uint, XcbGenericError**, XcbQueryTreeReply*> QueryTreeReply;
    public static delegate* unmanaged<nint, uint, uint> GetGeometry;
    public static delegate* unmanaged<nint, uint, XcbGenericError**, XcbGetGeometryReply*> GetGeometryReply;
    public static delegate* unmanaged<nint, uint, uint> GetWindowAttributes;
    public static delegate* unmanaged<nint, uint, XcbGenericError**, XcbGetWindowAttributesReply*> GetWindowAttributesReply;
    public static delegate* unmanaged<nint, uint, uint> GetAtomName;
    public static delegate* unmanaged<nint, uint, XcbGenericError**, XcbGetAtomNameReply*> GetAtomNameReply;
    public static delegate* unmanaged<nint, uint, uint> QueryPointer;
    public static delegate* unmanaged<nint, uint, XcbGenericError**, XcbQueryPointerReply*> QueryPointerReply;
    public static delegate* unmanaged<nint, byte, uint, uint, byte, byte, uint> GrabKeyboard;
    public static delegate* unmanaged<nint, uint, XcbGenericError**, XcbGrabReply*> GrabKeyboardReply;
    public static delegate* unmanaged<nint, uint, uint> UngrabKeyboard;
    public static delegate* unmanaged<nint, uint, uint, uint, void*, uint> CreateGc;
    public static delegate* unmanaged<nint, uint, uint> FreeGc;
    public static delegate* unmanaged<nint, byte, uint, uint, ushort, ushort, short, short, byte, byte, uint, byte*, uint> PutImage;
    public static delegate* unmanaged<nint, uint, uint, uint, ushort, byte, byte, byte, ushort, uint*, uint> InputXiGrabDevice;
    public static delegate* unmanaged<nint, uint, XcbGenericError**, XiGrabDeviceReply*> InputXiGrabDeviceReply;

    /// <summary>Binds the functions; false if one is missing (an incomplete libxcb). Needs <see cref="XcbWindowing.Load"/> too.</summary>
    public static bool Load()
    {
        if (s_loaded)
            return QueryTree != null;
        s_loaded = true;
        if (!XcbWindowing.Load())
            return false;
        SharedLibrary xcb = SharedLibrary.Open(Libraries.Xcb);
        QueryTree = (delegate* unmanaged<nint, uint, uint>)xcb.OptionalSymbol("xcb_query_tree"u8);
        QueryTreeReply = (delegate* unmanaged<nint, uint, XcbGenericError**, XcbQueryTreeReply*>)xcb.OptionalSymbol("xcb_query_tree_reply"u8);
        GetGeometry = (delegate* unmanaged<nint, uint, uint>)xcb.OptionalSymbol("xcb_get_geometry"u8);
        GetGeometryReply = (delegate* unmanaged<nint, uint, XcbGenericError**, XcbGetGeometryReply*>)xcb.OptionalSymbol("xcb_get_geometry_reply"u8);
        GetWindowAttributes = (delegate* unmanaged<nint, uint, uint>)xcb.OptionalSymbol("xcb_get_window_attributes"u8);
        GetWindowAttributesReply = (delegate* unmanaged<nint, uint, XcbGenericError**, XcbGetWindowAttributesReply*>)xcb.OptionalSymbol("xcb_get_window_attributes_reply"u8);
        GetAtomName = (delegate* unmanaged<nint, uint, uint>)xcb.OptionalSymbol("xcb_get_atom_name"u8);
        GetAtomNameReply = (delegate* unmanaged<nint, uint, XcbGenericError**, XcbGetAtomNameReply*>)xcb.OptionalSymbol("xcb_get_atom_name_reply"u8);
        QueryPointer = (delegate* unmanaged<nint, uint, uint>)xcb.OptionalSymbol("xcb_query_pointer"u8);
        QueryPointerReply = (delegate* unmanaged<nint, uint, XcbGenericError**, XcbQueryPointerReply*>)xcb.OptionalSymbol("xcb_query_pointer_reply"u8);
        GrabKeyboard = (delegate* unmanaged<nint, byte, uint, uint, byte, byte, uint>)xcb.OptionalSymbol("xcb_grab_keyboard"u8);
        GrabKeyboardReply = (delegate* unmanaged<nint, uint, XcbGenericError**, XcbGrabReply*>)xcb.OptionalSymbol("xcb_grab_keyboard_reply"u8);
        UngrabKeyboard = (delegate* unmanaged<nint, uint, uint>)xcb.OptionalSymbol("xcb_ungrab_keyboard"u8);
        CreateGc = (delegate* unmanaged<nint, uint, uint, uint, void*, uint>)xcb.OptionalSymbol("xcb_create_gc"u8);
        FreeGc = (delegate* unmanaged<nint, uint, uint>)xcb.OptionalSymbol("xcb_free_gc"u8);
        PutImage = (delegate* unmanaged<nint, byte, uint, uint, ushort, ushort, short, short, byte, byte, uint, byte*, uint>)xcb.OptionalSymbol("xcb_put_image"u8);
        SharedLibrary input = SharedLibrary.Open(Libraries.XcbXInput);
        InputXiGrabDevice = (delegate* unmanaged<nint, uint, uint, uint, ushort, byte, byte, byte, ushort, uint*, uint>)input.OptionalSymbol("xcb_input_xi_grab_device"u8);
        InputXiGrabDeviceReply = (delegate* unmanaged<nint, uint, XcbGenericError**, XiGrabDeviceReply*>)input.OptionalSymbol("xcb_input_xi_grab_device_reply"u8);
        if (QueryTreeReply == null || GetGeometry == null || GetGeometryReply == null || GetWindowAttributes == null ||
            GetWindowAttributesReply == null || GetAtomName == null || GetAtomNameReply == null || QueryPointer == null ||
            QueryPointerReply == null || GrabKeyboard == null || GrabKeyboardReply == null || UngrabKeyboard == null ||
            CreateGc == null || FreeGc == null || PutImage == null || InputXiGrabDevice == null || InputXiGrabDeviceReply == null ||
            XcbWindowing.InputXiUngrabDevice == null)
        {
            QueryTree = null;
        }
        return QueryTree != null;
    }
}
