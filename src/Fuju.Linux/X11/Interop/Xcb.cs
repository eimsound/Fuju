using System.Runtime.InteropServices;
using Fuju.Linux.Interop;

namespace Fuju.Linux.X11.Interop;

/// <summary>xcb_generic_event_t: the 32 bytes every event starts with, plus XCB's full sequence number.</summary>
[StructLayout(LayoutKind.Explicit, Size = 36)]
internal struct XcbGenericEvent
{
    [FieldOffset(0)] public byte ResponseType;
    [FieldOffset(1)] public byte Pad0;
    [FieldOffset(2)] public ushort Sequence;
    [FieldOffset(32)] public uint FullSequence;
}

/// <summary>xcb_ge_generic_event_t: an extension (Generic Event) event; its payload follows at offset 36 in XCB's copy.</summary>
[StructLayout(LayoutKind.Explicit, Size = 36)]
internal struct XcbGeGenericEvent
{
    [FieldOffset(0)] public byte ResponseType;
    [FieldOffset(1)] public byte Extension;
    [FieldOffset(4)] public uint Length;
    [FieldOffset(8)] public ushort EventType;
    [FieldOffset(32)] public uint FullSequence;
}

/// <summary>xcb_key_press_event_t (also key release).</summary>
[StructLayout(LayoutKind.Explicit, Size = 32)]
internal struct XcbKeyPressEvent
{
    [FieldOffset(0)] public byte ResponseType;
    [FieldOffset(1)] public byte Detail;
    [FieldOffset(4)] public uint Time;
    [FieldOffset(8)] public uint Root;
    [FieldOffset(12)] public uint Event;
    [FieldOffset(16)] public uint Child;
    [FieldOffset(20)] public short RootX;
    [FieldOffset(22)] public short RootY;
    [FieldOffset(24)] public short EventX;
    [FieldOffset(26)] public short EventY;
    [FieldOffset(28)] public ushort State;
    [FieldOffset(30)] public byte SameScreen;
}

/// <summary>xcb_focus_in_event_t (also focus out).</summary>
[StructLayout(LayoutKind.Explicit, Size = 12)]
internal struct XcbFocusInEvent
{
    [FieldOffset(0)] public byte ResponseType;
    [FieldOffset(1)] public byte Detail;
    [FieldOffset(4)] public uint Event;
    [FieldOffset(8)] public byte Mode;
}

/// <summary>xcb_configure_notify_event_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 28)]
internal struct XcbConfigureNotifyEvent
{
    [FieldOffset(0)] public byte ResponseType;
    [FieldOffset(4)] public uint Event;
    [FieldOffset(8)] public uint Window;
    [FieldOffset(12)] public uint AboveSibling;
    [FieldOffset(16)] public short X;
    [FieldOffset(18)] public short Y;
    [FieldOffset(20)] public ushort Width;
    [FieldOffset(22)] public ushort Height;
    [FieldOffset(24)] public ushort BorderWidth;
    [FieldOffset(26)] public byte OverrideRedirect;
}

/// <summary>xcb_client_message_event_t, with the data as five 32-bit words.</summary>
[StructLayout(LayoutKind.Explicit, Size = 32)]
internal unsafe struct XcbClientMessageEvent
{
    [FieldOffset(0)] public byte ResponseType;
    [FieldOffset(1)] public byte Format;
    [FieldOffset(2)] public ushort Sequence;
    [FieldOffset(4)] public uint Window;
    [FieldOffset(8)] public uint Type;
    [FieldOffset(12)] public fixed uint Data32[5];
}

/// <summary>xcb_property_notify_event_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 20)]
internal struct XcbPropertyNotifyEvent
{
    [FieldOffset(0)] public byte ResponseType;
    [FieldOffset(4)] public uint Window;
    [FieldOffset(8)] public uint Atom;
    [FieldOffset(12)] public uint Time;
    [FieldOffset(16)] public byte State;
}

/// <summary>xcb_selection_request_event_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 28)]
internal struct XcbSelectionRequestEvent
{
    [FieldOffset(0)] public byte ResponseType;
    [FieldOffset(4)] public uint Time;
    [FieldOffset(8)] public uint Owner;
    [FieldOffset(12)] public uint Requestor;
    [FieldOffset(16)] public uint Selection;
    [FieldOffset(20)] public uint Target;
    [FieldOffset(24)] public uint Property;
}

/// <summary>xcb_selection_notify_event_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 24)]
internal struct XcbSelectionNotifyEvent
{
    [FieldOffset(0)] public byte ResponseType;
    [FieldOffset(2)] public ushort Sequence;
    [FieldOffset(4)] public uint Time;
    [FieldOffset(8)] public uint Requestor;
    [FieldOffset(12)] public uint Selection;
    [FieldOffset(16)] public uint Target;
    [FieldOffset(20)] public uint Property;
}

/// <summary>xcb_selection_clear_event_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 16)]
internal struct XcbSelectionClearEvent
{
    [FieldOffset(0)] public byte ResponseType;
    [FieldOffset(4)] public uint Time;
    [FieldOffset(8)] public uint Owner;
    [FieldOffset(12)] public uint Selection;
}

/// <summary>xcb_screen_t (the fields used).</summary>
[StructLayout(LayoutKind.Explicit, Size = 40)]
internal struct XcbScreen
{
    [FieldOffset(0)] public uint Root;
    [FieldOffset(4)] public uint DefaultColormap;
    [FieldOffset(8)] public uint WhitePixel;
    [FieldOffset(12)] public uint BlackPixel;
    [FieldOffset(20)] public ushort WidthInPixels;
    [FieldOffset(22)] public ushort HeightInPixels;
    [FieldOffset(32)] public uint RootVisual;
    [FieldOffset(38)] public byte RootDepth;
}

/// <summary>xcb_screen_iterator_t.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct XcbScreenIterator
{
    public XcbScreen* Data;
    public int Rem;
    public int Index;
}

/// <summary>xcb_query_extension_reply_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 12)]
internal struct XcbQueryExtensionReply
{
    [FieldOffset(8)] public byte Present;
    [FieldOffset(9)] public byte MajorOpcode;
    [FieldOffset(10)] public byte FirstEvent;
    [FieldOffset(11)] public byte FirstError;
}

/// <summary>xcb_intern_atom_reply_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 12)]
internal struct XcbInternAtomReply
{
    [FieldOffset(8)] public uint Atom;
}

/// <summary>xcb_get_selection_owner_reply_t.</summary>
[StructLayout(LayoutKind.Explicit, Size = 12)]
internal struct XcbGetSelectionOwnerReply
{
    [FieldOffset(8)] public uint Owner;
}

/// <summary>xcb_get_property_reply_t (the value follows; see <see cref="Xcb.GetPropertyValue"/>).</summary>
[StructLayout(LayoutKind.Explicit, Size = 32)]
internal struct XcbGetPropertyReply
{
    [FieldOffset(1)] public byte Format;
    [FieldOffset(8)] public uint Type;
    [FieldOffset(12)] public uint BytesAfter;
    [FieldOffset(16)] public uint ValueLength;
}

/// <summary>xcb_generic_error_t (the fields used).</summary>
[StructLayout(LayoutKind.Explicit, Size = 36)]
internal struct XcbGenericError
{
    [FieldOffset(0)] public byte ResponseType;
    [FieldOffset(1)] public byte ErrorCode;
    [FieldOffset(4)] public uint ResourceId;
    [FieldOffset(8)] public ushort MinorCode;
    [FieldOffset(10)] public byte MajorCode;
}

/// <summary>xcb_sync_int64_t.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct XcbSyncInt64
{
    public int Hi;
    public uint Lo;
}

/// <summary>
/// libxcb and the libraries around it, all opened at run time: the core protocol (libxcb), the Xlib connection the
/// platform opens first (libX11, libX11-xcb), XInput 2 (libxcb-xinput), XKB event selection (libxcb-xkb), XSync
/// (libxcb-sync), Present (libxcb-present) and cursor themes (libXcursor). Cookies are returned as their 32-bit
/// sequence number (<c>xcb_void_cookie_t</c> and the reply cookies are one <c>unsigned int</c>).
/// </summary>
internal static unsafe class Xcb
{
    // Event codes (xproto.h).
    public const byte KeyPress = 2;
    public const byte KeyRelease = 3;
    public const byte FocusIn = 9;
    public const byte FocusOut = 10;
    public const byte Expose = 12;
    public const byte DestroyNotify = 17;
    public const byte UnmapNotify = 18;
    public const byte MapNotify = 19;
    public const byte ConfigureNotify = 22;
    public const byte PropertyNotify = 28;
    public const byte SelectionClear = 29;
    public const byte SelectionRequest = 30;
    public const byte SelectionNotify = 31;
    public const byte ClientMessage = 33;
    public const byte MappingNotify = 34;
    public const byte GeGeneric = 35;

    // Event masks.
    public const uint EventMaskKeyPress = 1;
    public const uint EventMaskKeyRelease = 2;
    public const uint EventMaskExposure = 0x8000;
    public const uint EventMaskStructureNotify = 0x20000;
    public const uint EventMaskSubstructureNotify = 0x80000;
    public const uint EventMaskSubstructureRedirect = 0x100000;
    public const uint EventMaskFocusChange = 0x200000;
    public const uint EventMaskPropertyChange = 0x400000;

    // Window attributes and configuration.
    public const uint CwBackPixmap = 0x1;
    public const uint CwBitGravity = 0x10;
    public const uint CwEventMask = 0x800;
    public const uint CwCursor = 0x4000;
    public const ushort ConfigWindowWidth = 0x4;
    public const ushort ConfigWindowHeight = 0x8;
    public const ushort WindowClassInputOutput = 1;
    public const ushort WindowClassInputOnly = 2;
    public const byte PropModeReplace = 0;
    public const byte PropModeAppend = 2;
    public const uint AtomNone = 0;
    public const uint AtomAny = 0;
    public const uint AtomAtom = 4;
    public const uint AtomCardinal = 6;
    public const uint AtomInteger = 19;
    public const uint AtomString = 31;
    public const uint AtomWindow = 33;
    public const uint AtomWmName = 39;
    public const uint AtomWmClass = 67;
    public const uint AtomWmHints = 35;
    public const uint TimeCurrentTime = 0;
    public const byte PropertyNewValue = 0;
    public const byte PropertyDelete = 1;
    public const byte NotifyModeNormal = 0;
    public const byte NotifyModeWhileGrabbed = 3;
    public const byte NotifyDetailPointer = 5;
    public const byte NotifyDetailInferior = 2;
    public const byte InputFocusParent = 2;
    public const int XcbOwnsEventQueue = 1;

    // libxcb.
    public static delegate* unmanaged<nint, int> GetFileDescriptor;
    public static delegate* unmanaged<nint, int> ConnectionHasError;
    public static delegate* unmanaged<nint, int> Flush;
    public static delegate* unmanaged<nint, XcbGenericEvent*> PollForEvent;
    public static delegate* unmanaged<nint, XcbGenericEvent*> PollForQueuedEvent;
    public static delegate* unmanaged<nint, uint> GenerateId;
    public static delegate* unmanaged<nint, void*> GetSetup;
    public static delegate* unmanaged<void*, XcbScreenIterator> SetupRootsIterator;
    public static delegate* unmanaged<XcbScreenIterator*, void> ScreenNext;
    public static delegate* unmanaged<nint, uint> GetMaximumRequestLength;
    public static delegate* unmanaged<nint, void*, XcbQueryExtensionReply*> GetExtensionData;
    public static delegate* unmanaged<nint, uint, void> DiscardReply;
    public static delegate* unmanaged<nint, uint, XcbGenericError*> RequestCheck;
    public static delegate* unmanaged<nint, byte, ushort, byte*, uint> InternAtom;
    public static delegate* unmanaged<nint, uint, XcbGenericError**, XcbInternAtomReply*> InternAtomReply;
    public static delegate* unmanaged<nint, byte, uint, uint, short, short, ushort, ushort, ushort, ushort, uint, uint, uint*, uint> CreateWindow;
    public static delegate* unmanaged<nint, uint, uint> DestroyWindow;
    public static delegate* unmanaged<nint, uint, uint> MapWindow;
    public static delegate* unmanaged<nint, byte, uint, uint, uint, byte, uint, void*, uint> ChangeProperty;
    public static delegate* unmanaged<nint, uint, uint, uint> DeleteProperty;
    public static delegate* unmanaged<nint, byte, uint, uint, uint, uint, uint, uint> GetProperty;
    public static delegate* unmanaged<nint, uint, XcbGenericError**, XcbGetPropertyReply*> GetPropertyReply;
    public static delegate* unmanaged<XcbGetPropertyReply*, void*> GetPropertyValue;
    public static delegate* unmanaged<XcbGetPropertyReply*, int> GetPropertyValueLength;
    public static delegate* unmanaged<nint, uint, uint, uint*, uint> ChangeWindowAttributes;
    public static delegate* unmanaged<nint, uint, ushort, uint*, uint> ConfigureWindow;
    public static delegate* unmanaged<nint, byte, uint, uint, byte*, uint> SendEvent;
    public static delegate* unmanaged<nint, uint, uint, uint, uint> SetSelectionOwner;
    public static delegate* unmanaged<nint, uint, uint> GetSelectionOwner;
    public static delegate* unmanaged<nint, uint, XcbGenericError**, XcbGetSelectionOwnerReply*> GetSelectionOwnerReply;
    public static delegate* unmanaged<nint, uint, uint, uint, uint, uint, uint> ConvertSelection;
    public static delegate* unmanaged<nint, byte, uint, uint, uint> SetInputFocus;
    public static delegate* unmanaged<nint, uint, ushort, byte*, uint> OpenFont;
    public static delegate* unmanaged<nint, uint, uint> CloseFont;
    public static delegate* unmanaged<nint, uint, uint, uint, ushort, ushort, ushort, ushort, ushort, ushort, ushort, ushort, uint> CreateGlyphCursor;
    public static delegate* unmanaged<nint, uint, uint> FreeCursor;
    public static delegate* unmanaged<nint, byte, uint, uint, ushort, ushort, uint> CreatePixmap;
    public static delegate* unmanaged<nint, uint, uint> FreePixmap;
    public static delegate* unmanaged<nint, uint, uint, uint, ushort, ushort, ushort, ushort, ushort, ushort, ushort, ushort, uint> CreateCursor;

    // libX11, libX11-xcb.
    public static delegate* unmanaged<int> XInitThreads;
    public static delegate* unmanaged<byte*, nint> XOpenDisplay;
    public static delegate* unmanaged<nint, int> XCloseDisplay;
    public static delegate* unmanaged<nint, int> XDefaultScreen;
    public static delegate* unmanaged<nint, nint> XGetXCBConnection;
    public static delegate* unmanaged<nint, int, void> XSetEventQueueOwner;

    // libxcb-xinput.
    public static void* InputId;
    public static delegate* unmanaged<nint, ushort, ushort, uint> InputXiQueryVersion;
    public static delegate* unmanaged<nint, uint, XcbGenericError**, void*> InputXiQueryVersionReply;
    public static delegate* unmanaged<nint, uint, ushort, void*, uint> InputXiSelectEvents;
    public static delegate* unmanaged<nint, ushort, uint> InputXiQueryDevice;
    public static delegate* unmanaged<nint, uint, XcbGenericError**, byte*> InputXiQueryDeviceReply;
    public static delegate* unmanaged<nint, ushort, byte, uint, uint, uint, uint, uint> InputXiGetProperty;
    public static delegate* unmanaged<nint, uint, XcbGenericError**, XiGetPropertyReply*> InputXiGetPropertyReply;

    // libxcb-xkb.
    public static void* XkbId;
    public static delegate* unmanaged<nint, ushort, ushort, ushort, ushort, ushort, ushort, void*, uint> XkbSelectEvents;
    public static delegate* unmanaged<nint, ushort, uint, uint, uint, uint, uint, uint> XkbPerClientFlags;

    // libxcb-sync.
    public static void* SyncId;
    public static delegate* unmanaged<nint, byte, byte, uint> SyncInitialize;
    public static delegate* unmanaged<nint, uint, XcbSyncInt64, uint> SyncCreateCounter;
    public static delegate* unmanaged<nint, uint, XcbSyncInt64, uint> SyncSetCounter;
    public static delegate* unmanaged<nint, uint, uint> SyncDestroyCounter;

    // libxcb-present.
    public static void* PresentId;
    public static delegate* unmanaged<nint, uint, uint, uint> PresentQueryVersion;
    public static delegate* unmanaged<nint, uint, uint, uint, uint> PresentSelectInput;
    public static delegate* unmanaged<nint, uint, uint, ulong, ulong, ulong, uint> PresentNotifyMsc;

    // libXcursor (optional).
    public static delegate* unmanaged<nint, byte*, nuint> XcursorLibraryLoadCursor;

    private static bool s_loaded;
    private static string? s_error;

    /// <summary>Whether libxcb-present was found (frames are then paced by Present's MSC notifications).</summary>
    public static bool HasPresent { get; private set; }

    /// <summary>Whether libxcb-sync was found (live resize is then synchronised through _NET_WM_SYNC_REQUEST).</summary>
    public static bool HasSync { get; private set; }

    /// <summary>Opens the libraries once; returns why the required ones could not be, or null.</summary>
    public static string? Load()
    {
        if (s_loaded)
            return s_error;
        s_loaded = true;

        SharedLibrary xcb = SharedLibrary.Open(Libraries.Xcb);
        GetFileDescriptor = (delegate* unmanaged<nint, int>)xcb.Symbol("xcb_get_file_descriptor"u8);
        ConnectionHasError = (delegate* unmanaged<nint, int>)xcb.Symbol("xcb_connection_has_error"u8);
        Flush = (delegate* unmanaged<nint, int>)xcb.Symbol("xcb_flush"u8);
        PollForEvent = (delegate* unmanaged<nint, XcbGenericEvent*>)xcb.Symbol("xcb_poll_for_event"u8);
        PollForQueuedEvent = (delegate* unmanaged<nint, XcbGenericEvent*>)xcb.Symbol("xcb_poll_for_queued_event"u8);
        GenerateId = (delegate* unmanaged<nint, uint>)xcb.Symbol("xcb_generate_id"u8);
        GetSetup = (delegate* unmanaged<nint, void*>)xcb.Symbol("xcb_get_setup"u8);
        SetupRootsIterator = (delegate* unmanaged<void*, XcbScreenIterator>)xcb.Symbol("xcb_setup_roots_iterator"u8);
        ScreenNext = (delegate* unmanaged<XcbScreenIterator*, void>)xcb.Symbol("xcb_screen_next"u8);
        GetMaximumRequestLength = (delegate* unmanaged<nint, uint>)xcb.Symbol("xcb_get_maximum_request_length"u8);
        GetExtensionData = (delegate* unmanaged<nint, void*, XcbQueryExtensionReply*>)xcb.Symbol("xcb_get_extension_data"u8);
        DiscardReply = (delegate* unmanaged<nint, uint, void>)xcb.Symbol("xcb_discard_reply"u8);
        RequestCheck = (delegate* unmanaged<nint, uint, XcbGenericError*>)xcb.Symbol("xcb_request_check"u8);
        InternAtom = (delegate* unmanaged<nint, byte, ushort, byte*, uint>)xcb.Symbol("xcb_intern_atom"u8);
        InternAtomReply = (delegate* unmanaged<nint, uint, XcbGenericError**, XcbInternAtomReply*>)xcb.Symbol("xcb_intern_atom_reply"u8);
        CreateWindow = (delegate* unmanaged<nint, byte, uint, uint, short, short, ushort, ushort, ushort, ushort, uint, uint, uint*, uint>)xcb.Symbol("xcb_create_window"u8);
        DestroyWindow = (delegate* unmanaged<nint, uint, uint>)xcb.Symbol("xcb_destroy_window"u8);
        MapWindow = (delegate* unmanaged<nint, uint, uint>)xcb.Symbol("xcb_map_window"u8);
        ChangeProperty = (delegate* unmanaged<nint, byte, uint, uint, uint, byte, uint, void*, uint>)xcb.Symbol("xcb_change_property"u8);
        DeleteProperty = (delegate* unmanaged<nint, uint, uint, uint>)xcb.Symbol("xcb_delete_property"u8);
        GetProperty = (delegate* unmanaged<nint, byte, uint, uint, uint, uint, uint, uint>)xcb.Symbol("xcb_get_property"u8);
        GetPropertyReply = (delegate* unmanaged<nint, uint, XcbGenericError**, XcbGetPropertyReply*>)xcb.Symbol("xcb_get_property_reply"u8);
        GetPropertyValue = (delegate* unmanaged<XcbGetPropertyReply*, void*>)xcb.Symbol("xcb_get_property_value"u8);
        GetPropertyValueLength = (delegate* unmanaged<XcbGetPropertyReply*, int>)xcb.Symbol("xcb_get_property_value_length"u8);
        ChangeWindowAttributes = (delegate* unmanaged<nint, uint, uint, uint*, uint>)xcb.Symbol("xcb_change_window_attributes"u8);
        ConfigureWindow = (delegate* unmanaged<nint, uint, ushort, uint*, uint>)xcb.Symbol("xcb_configure_window"u8);
        SendEvent = (delegate* unmanaged<nint, byte, uint, uint, byte*, uint>)xcb.Symbol("xcb_send_event"u8);
        SetSelectionOwner = (delegate* unmanaged<nint, uint, uint, uint, uint>)xcb.Symbol("xcb_set_selection_owner"u8);
        GetSelectionOwner = (delegate* unmanaged<nint, uint, uint>)xcb.Symbol("xcb_get_selection_owner"u8);
        GetSelectionOwnerReply = (delegate* unmanaged<nint, uint, XcbGenericError**, XcbGetSelectionOwnerReply*>)xcb.Symbol("xcb_get_selection_owner_reply"u8);
        ConvertSelection = (delegate* unmanaged<nint, uint, uint, uint, uint, uint, uint>)xcb.Symbol("xcb_convert_selection"u8);
        SetInputFocus = (delegate* unmanaged<nint, byte, uint, uint, uint>)xcb.Symbol("xcb_set_input_focus"u8);
        OpenFont = (delegate* unmanaged<nint, uint, ushort, byte*, uint>)xcb.Symbol("xcb_open_font"u8);
        CloseFont = (delegate* unmanaged<nint, uint, uint>)xcb.Symbol("xcb_close_font"u8);
        CreateGlyphCursor = (delegate* unmanaged<nint, uint, uint, uint, ushort, ushort, ushort, ushort, ushort, ushort, ushort, ushort, uint>)xcb.Symbol("xcb_create_glyph_cursor"u8);
        FreeCursor = (delegate* unmanaged<nint, uint, uint>)xcb.Symbol("xcb_free_cursor"u8);
        CreatePixmap = (delegate* unmanaged<nint, byte, uint, uint, ushort, ushort, uint>)xcb.Symbol("xcb_create_pixmap"u8);
        FreePixmap = (delegate* unmanaged<nint, uint, uint>)xcb.Symbol("xcb_free_pixmap"u8);
        CreateCursor = (delegate* unmanaged<nint, uint, uint, uint, ushort, ushort, ushort, ushort, ushort, ushort, ushort, ushort, uint>)xcb.Symbol("xcb_create_cursor"u8);
        if (!xcb.IsComplete)
            return s_error = xcb.Error;

        SharedLibrary x11 = SharedLibrary.Open(Libraries.X11);
        XInitThreads = (delegate* unmanaged<int>)x11.Symbol("XInitThreads"u8);
        XOpenDisplay = (delegate* unmanaged<byte*, nint>)x11.Symbol("XOpenDisplay"u8);
        XCloseDisplay = (delegate* unmanaged<nint, int>)x11.Symbol("XCloseDisplay"u8);
        XDefaultScreen = (delegate* unmanaged<nint, int>)x11.Symbol("XDefaultScreen"u8);
        if (!x11.IsComplete)
            return s_error = x11.Error;
        SharedLibrary x11xcb = SharedLibrary.Open(Libraries.X11Xcb);
        XGetXCBConnection = (delegate* unmanaged<nint, nint>)x11xcb.Symbol("XGetXCBConnection"u8);
        XSetEventQueueOwner = (delegate* unmanaged<nint, int, void>)x11xcb.Symbol("XSetEventQueueOwner"u8);
        if (!x11xcb.IsComplete)
            return s_error = x11xcb.Error;

        SharedLibrary input = SharedLibrary.Open(Libraries.XcbXInput);
        InputId = input.Symbol("xcb_input_id"u8);
        InputXiQueryVersion = (delegate* unmanaged<nint, ushort, ushort, uint>)input.Symbol("xcb_input_xi_query_version"u8);
        InputXiQueryVersionReply = (delegate* unmanaged<nint, uint, XcbGenericError**, void*>)input.Symbol("xcb_input_xi_query_version_reply"u8);
        InputXiSelectEvents = (delegate* unmanaged<nint, uint, ushort, void*, uint>)input.Symbol("xcb_input_xi_select_events"u8);
        InputXiQueryDevice = (delegate* unmanaged<nint, ushort, uint>)input.Symbol("xcb_input_xi_query_device"u8);
        InputXiQueryDeviceReply = (delegate* unmanaged<nint, uint, XcbGenericError**, byte*>)input.Symbol("xcb_input_xi_query_device_reply"u8);
        InputXiGetProperty = (delegate* unmanaged<nint, ushort, byte, uint, uint, uint, uint, uint>)input.Symbol("xcb_input_xi_get_property"u8);
        InputXiGetPropertyReply = (delegate* unmanaged<nint, uint, XcbGenericError**, XiGetPropertyReply*>)input.Symbol("xcb_input_xi_get_property_reply"u8);
        if (!input.IsComplete)
            return s_error = input.Error;

        SharedLibrary xkb = SharedLibrary.Open(Libraries.XcbXkb);
        XkbId = xkb.Symbol("xcb_xkb_id"u8);
        XkbSelectEvents = (delegate* unmanaged<nint, ushort, ushort, ushort, ushort, ushort, ushort, void*, uint>)xkb.Symbol("xcb_xkb_select_events"u8);
        XkbPerClientFlags = (delegate* unmanaged<nint, ushort, uint, uint, uint, uint, uint, uint>)xkb.Symbol("xcb_xkb_per_client_flags"u8);
        if (!xkb.IsComplete)
            return s_error = xkb.Error;

        // Optional: without them, live resize is not synchronised and frames are released after each present.
        SharedLibrary sync = SharedLibrary.Open(Libraries.XcbSync);
        SyncId = sync.Symbol("xcb_sync_id"u8);
        SyncInitialize = (delegate* unmanaged<nint, byte, byte, uint>)sync.Symbol("xcb_sync_initialize"u8);
        SyncCreateCounter = (delegate* unmanaged<nint, uint, XcbSyncInt64, uint>)sync.Symbol("xcb_sync_create_counter"u8);
        SyncSetCounter = (delegate* unmanaged<nint, uint, XcbSyncInt64, uint>)sync.Symbol("xcb_sync_set_counter"u8);
        SyncDestroyCounter = (delegate* unmanaged<nint, uint, uint>)sync.Symbol("xcb_sync_destroy_counter"u8);
        HasSync = sync.IsComplete;

        SharedLibrary present = SharedLibrary.Open(Libraries.XcbPresent);
        PresentId = present.Symbol("xcb_present_id"u8);
        PresentQueryVersion = (delegate* unmanaged<nint, uint, uint, uint>)present.Symbol("xcb_present_query_version"u8);
        PresentSelectInput = (delegate* unmanaged<nint, uint, uint, uint, uint>)present.Symbol("xcb_present_select_input"u8);
        PresentNotifyMsc = (delegate* unmanaged<nint, uint, uint, ulong, ulong, ulong, uint>)present.Symbol("xcb_present_notify_msc"u8);
        HasPresent = present.IsComplete;

        SharedLibrary cursor = SharedLibrary.Open(Libraries.Xcursor);
        XcursorLibraryLoadCursor = (delegate* unmanaged<nint, byte*, nuint>)cursor.OptionalSymbol("XcursorLibraryLoadCursor"u8);
        return null;
    }
}
