using Fuju.Linux.Interop;
using Fuju.Linux.X11.Interop;

namespace Fuju.Linux.X11;

/// <summary>The atoms the X11 backend uses, interned together at connection time (one round trip).</summary>
internal sealed unsafe class X11Atoms
{
    private readonly nint _connection;
    private readonly int _screen;

    public X11Atoms(nint connection, int screen)
    {
        _connection = connection;
        _screen = screen;
    }

    public uint WmProtocols;
    public uint WmDeleteWindow;
    public uint NetWmPing;
    public uint NetWmSyncRequest;
    public uint NetWmSyncRequestCounter;
    public uint NetWmName;
    public uint NetWmPid;
    public uint NetWmWindowType;
    public uint NetWmWindowTypeNormal;
    public uint NetWmUserTime;
    public uint NetActiveWindow;
    public uint NetSupportingWmCheck;
    public uint Utf8String;
    public uint Clipboard;
    public uint Targets;
    public uint Text;
    public uint Incr;
    public uint Timestamp;
    public uint FujuSelection;
    public uint ResourceManager;
    public uint XSettingsSelection;
    public uint XSettingsSettings;
    public uint LibinputTappingEnabled;
    public uint SynapticsOff;

    /// <summary>Interns every atom: all requests first, then all replies.</summary>
    public void Resolve()
    {
        string[] names =
        [
            "WM_PROTOCOLS", "WM_DELETE_WINDOW", "_NET_WM_PING", "_NET_WM_SYNC_REQUEST", "_NET_WM_SYNC_REQUEST_COUNTER",
            "_NET_WM_NAME", "_NET_WM_PID", "_NET_WM_WINDOW_TYPE", "_NET_WM_WINDOW_TYPE_NORMAL", "_NET_WM_USER_TIME",
            "_NET_ACTIVE_WINDOW", "_NET_SUPPORTING_WM_CHECK", "UTF8_STRING", "CLIPBOARD", "TARGETS", "TEXT", "INCR",
            "TIMESTAMP", "FUJU_SELECTION", "RESOURCE_MANAGER", "_XSETTINGS_S" + _screen.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "_XSETTINGS_SETTINGS", "libinput Tapping Enabled", "Synaptics Off",
        ];
        uint* cookies = stackalloc uint[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            byte[] name = System.Text.Encoding.ASCII.GetBytes(names[i]);
            fixed (byte* p = name)
                cookies[i] = Xcb.InternAtom(_connection, 0, (ushort)name.Length, p);
        }
        uint* atoms = stackalloc uint[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            XcbGenericError* error = null;
            XcbInternAtomReply* reply = Xcb.InternAtomReply(_connection, cookies[i], &error);
            atoms[i] = reply == null ? 0 : reply->Atom;
            Libc.free(reply);
            Libc.free(error);
        }
        int n = 0;
        WmProtocols = atoms[n++];
        WmDeleteWindow = atoms[n++];
        NetWmPing = atoms[n++];
        NetWmSyncRequest = atoms[n++];
        NetWmSyncRequestCounter = atoms[n++];
        NetWmName = atoms[n++];
        NetWmPid = atoms[n++];
        NetWmWindowType = atoms[n++];
        NetWmWindowTypeNormal = atoms[n++];
        NetWmUserTime = atoms[n++];
        NetActiveWindow = atoms[n++];
        NetSupportingWmCheck = atoms[n++];
        Utf8String = atoms[n++];
        Clipboard = atoms[n++];
        Targets = atoms[n++];
        Text = atoms[n++];
        Incr = atoms[n++];
        Timestamp = atoms[n++];
        FujuSelection = atoms[n++];
        ResourceManager = atoms[n++];
        XSettingsSelection = atoms[n++];
        XSettingsSettings = atoms[n++];
        LibinputTappingEnabled = atoms[n++];
        SynapticsOff = atoms[n++];
    }
}
