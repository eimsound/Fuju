using System.Runtime.InteropServices;
using Fuju.Linux.Interop;
using Fuju.Linux.Wayland.Protocols;

namespace Fuju.Linux.Wayland.Interop;

/// <summary>struct wl_message.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct WlMessage
{
    public byte* Name;
    public byte* Signature;
    public WlInterface** Types;
}

/// <summary>struct wl_interface.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct WlInterface
{
    public byte* Name;
    public int Version;
    public int MethodCount;
    public WlMessage* Methods;
    public int EventCount;
    public WlMessage* Events;
}

/// <summary>union wl_argument.</summary>
[StructLayout(LayoutKind.Explicit, Size = 8)]
internal unsafe struct WlArgument
{
    /// <summary><c>int</c> and <c>fixed</c> (24.8 fixed point).</summary>
    [FieldOffset(0)] public int I;
    [FieldOffset(0)] public uint U;
    [FieldOffset(0)] public byte* S;
    [FieldOffset(0)] public nint O;
    [FieldOffset(0)] public WlArray* A;
    [FieldOffset(0)] public int H;
}

/// <summary>struct wl_array.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct WlArray
{
    public nuint Size;
    public nuint Alloc;
    public void* Data;
}

/// <summary>
/// libwayland-client, opened at run time. Requests go through <c>wl_proxy_marshal_array_flags</c>, the array form of
/// the variadic <c>wl_proxy_marshal_flags</c> that wayland-scanner's inline functions call (a C# function pointer
/// cannot call a variadic function portably); events of every proxy go to one dispatcher installed with
/// <c>wl_proxy_add_dispatcher</c>, as language bindings do, so no listener tables are built.
/// </summary>
internal static unsafe class WaylandClient
{
    /// <summary>WL_MARSHAL_FLAG_DESTROY: the request destroys the proxy.</summary>
    public const uint MarshalFlagDestroy = 1;

    public static delegate* unmanaged<byte*, nint> DisplayConnect;
    public static delegate* unmanaged<nint, void> DisplayDisconnect;
    public static delegate* unmanaged<nint, int> DisplayGetFd;
    public static delegate* unmanaged<nint, int> DisplayDispatchPending;
    public static delegate* unmanaged<nint, int> DisplayRoundtrip;
    public static delegate* unmanaged<nint, int> DisplayFlush;
    public static delegate* unmanaged<nint, int> DisplayPrepareRead;
    public static delegate* unmanaged<nint, int> DisplayReadEvents;
    public static delegate* unmanaged<nint, void> DisplayCancelRead;
    public static delegate* unmanaged<nint, int> DisplayGetError;
    public static delegate* unmanaged<nint, WlInterface**, uint*, uint> DisplayGetProtocolError;
    public static delegate* unmanaged<nint, uint, WlInterface*, uint, uint, WlArgument*, nint> ProxyMarshalArrayFlags;
    public static delegate* unmanaged<nint, delegate* unmanaged<void*, nint, uint, WlMessage*, WlArgument*, int>, void*, void*, int> ProxyAddDispatcher;
    public static delegate* unmanaged<nint, uint> ProxyGetVersion;
    public static delegate* unmanaged<nint, uint> ProxyGetId;
    public static delegate* unmanaged<nint, void> ProxyDestroy;

    private static string? s_error;
    private static bool s_loaded;

    /// <summary>Loads the library and the protocol tables once; returns why it could not, or null.</summary>
    public static string? Load()
    {
        if (s_loaded)
            return s_error;
        s_loaded = true;
        SharedLibrary lib = SharedLibrary.Open(Libraries.WaylandClient);
        DisplayConnect = (delegate* unmanaged<byte*, nint>)lib.Symbol("wl_display_connect"u8);
        DisplayDisconnect = (delegate* unmanaged<nint, void>)lib.Symbol("wl_display_disconnect"u8);
        DisplayGetFd = (delegate* unmanaged<nint, int>)lib.Symbol("wl_display_get_fd"u8);
        DisplayDispatchPending = (delegate* unmanaged<nint, int>)lib.Symbol("wl_display_dispatch_pending"u8);
        DisplayRoundtrip = (delegate* unmanaged<nint, int>)lib.Symbol("wl_display_roundtrip"u8);
        DisplayFlush = (delegate* unmanaged<nint, int>)lib.Symbol("wl_display_flush"u8);
        DisplayPrepareRead = (delegate* unmanaged<nint, int>)lib.Symbol("wl_display_prepare_read"u8);
        DisplayReadEvents = (delegate* unmanaged<nint, int>)lib.Symbol("wl_display_read_events"u8);
        DisplayCancelRead = (delegate* unmanaged<nint, void>)lib.Symbol("wl_display_cancel_read"u8);
        DisplayGetError = (delegate* unmanaged<nint, int>)lib.Symbol("wl_display_get_error"u8);
        DisplayGetProtocolError = (delegate* unmanaged<nint, WlInterface**, uint*, uint>)lib.Symbol("wl_display_get_protocol_error"u8);
        ProxyMarshalArrayFlags = (delegate* unmanaged<nint, uint, WlInterface*, uint, uint, WlArgument*, nint>)lib.Symbol("wl_proxy_marshal_array_flags"u8);
        ProxyAddDispatcher = (delegate* unmanaged<nint, delegate* unmanaged<void*, nint, uint, WlMessage*, WlArgument*, int>, void*, void*, int>)lib.Symbol("wl_proxy_add_dispatcher"u8);
        ProxyGetVersion = (delegate* unmanaged<nint, uint>)lib.Symbol("wl_proxy_get_version"u8);
        ProxyGetId = (delegate* unmanaged<nint, uint>)lib.Symbol("wl_proxy_get_id"u8);
        ProxyDestroy = (delegate* unmanaged<nint, void>)lib.Symbol("wl_proxy_destroy"u8);
        if (!lib.IsComplete)
            return s_error = lib.Error;
        return s_error = WaylandProtocols.Load(ref lib);
    }

    /// <summary>A double as wl_fixed_t (24.8 fixed point).</summary>
    public static int ToFixed(double value) => (int)Math.Round(value * 256.0);

    /// <summary>A wl_fixed_t as a double.</summary>
    public static double FromFixed(int value) => value / 256.0;
}
