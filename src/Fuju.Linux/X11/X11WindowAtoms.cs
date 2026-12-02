using Fuju.Linux.Interop;
using Fuju.Linux.X11.Interop;

namespace Fuju.Linux.X11;

/// <summary>
/// The atoms of window states, hints and popups, interned together (one round trip) when the first window is created,
/// apart from <see cref="X11Atoms"/> so that the two lists can grow independently.
/// </summary>
internal sealed unsafe class X11WindowAtoms
{
    public uint NetWmState;
    public uint NetWmStateAbove;
    public uint NetWmStateMaximizedVert;
    public uint NetWmStateMaximizedHorz;
    public uint NetWmStateFullscreen;
    public uint NetWmStateHidden;
    public uint WmState;
    public uint WmChangeState;
    public uint MotifWmHints;
    public uint NetWmMoveResize;
    public uint NetWorkArea;
    public uint NetWmWindowTypePopupMenu;
    public uint GtkShowWindowMenu;
    public uint GtkThemeVariant;

    /// <summary>Interns every atom: all requests first, then all replies.</summary>
    public static X11WindowAtoms Resolve(nint connection)
    {
        ReadOnlySpan<string> names =
        [
            "_NET_WM_STATE", "_NET_WM_STATE_ABOVE", "_NET_WM_STATE_MAXIMIZED_VERT", "_NET_WM_STATE_MAXIMIZED_HORZ",
            "_NET_WM_STATE_FULLSCREEN", "_NET_WM_STATE_HIDDEN", "WM_STATE", "WM_CHANGE_STATE", "_MOTIF_WM_HINTS",
            "_NET_WM_MOVERESIZE", "_NET_WORKAREA", "_NET_WM_WINDOW_TYPE_POPUP_MENU", "_GTK_SHOW_WINDOW_MENU",
            "_GTK_THEME_VARIANT",
        ];
        uint* cookies = stackalloc uint[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            byte[] name = System.Text.Encoding.ASCII.GetBytes(names[i]);
            fixed (byte* p = name)
                cookies[i] = Xcb.InternAtom(connection, 0, (ushort)name.Length, p);
        }
        uint* atoms = stackalloc uint[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            XcbGenericError* error = null;
            XcbInternAtomReply* reply = Xcb.InternAtomReply(connection, cookies[i], &error);
            atoms[i] = reply == null ? 0 : reply->Atom;
            Libc.free(reply);
            Libc.free(error);
        }
        int n = 0;
        return new X11WindowAtoms
        {
            NetWmState = atoms[n++],
            NetWmStateAbove = atoms[n++],
            NetWmStateMaximizedVert = atoms[n++],
            NetWmStateMaximizedHorz = atoms[n++],
            NetWmStateFullscreen = atoms[n++],
            NetWmStateHidden = atoms[n++],
            WmState = atoms[n++],
            WmChangeState = atoms[n++],
            MotifWmHints = atoms[n++],
            NetWmMoveResize = atoms[n++],
            NetWorkArea = atoms[n++],
            NetWmWindowTypePopupMenu = atoms[n++],
            GtkShowWindowMenu = atoms[n++],
            GtkThemeVariant = atoms[n++],
        };
    }
}
