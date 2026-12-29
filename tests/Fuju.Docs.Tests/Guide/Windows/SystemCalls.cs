using System.Runtime.InteropServices;
using Fuju;
using Fuju.Platform;
using static Fuju.UI;

namespace Windows;

// snippet: give-press
public sealed partial class DragHandle : Component
{
    private Point _pressedAt;
    private bool _pressed;

    protected override Node Build() =>
        Text("Drag me").Width(160).Height(160).TestId("handle")
            .OnPointerPressed(e => (_pressedAt, _pressed) = (e.WindowPosition, true))
            .OnPointerReleased(_ => _pressed = false)
            .OnPointerMoved(e =>
            {
                float dx = e.WindowPosition.X - _pressedAt.X, dy = e.WindowPosition.Y - _pressedAt.Y;
                if (_pressed && dx * dx + dy * dy > 16)
                {
                    _pressed = false;
                    SystemMove.Start(AppWindow.Current); // From the handler, while the press is held.
                }
            });
}

/// <summary>Moves a window with the press in progress through each window system's own call.</summary>
public static class SystemMove
{
    public static void Start(AppWindow window)
    {
        switch (window.Native)
        {
            case Win32NativeWindow win32:
                if (!window.GivePressToSystem()) // Fuju lets go of the mouse capture.
                    return;
                GetCursorPos(out Point32 cursor);
                PostMessageW(win32.Hwnd, 0x00A1 /* WM_NCLBUTTONDOWN */, 2 /* HTCAPTION */, (cursor.X & 0xFFFF) | (cursor.Y << 16));
                break;

            case AppKitNativeWindow appKit:
                // The event being handled: the press, or a move with the button held.
                nint app = objc_msgSend(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
                nint current = objc_msgSend(app, sel_registerName("currentEvent"));
                if (current == 0 || !window.GivePressToSystem())
                    return;
                objc_msgSend(appKit.Window, sel_registerName("performWindowDragWithEvent:"), current);
                break;

            case X11NativeWindow x11:
                if (!window.GivePressToSystem()) // Fuju ungrabs the pointer, as the window manager needs.
                    return;
                nint pointer = xcb_query_pointer_reply(x11.Connection, xcb_query_pointer(x11.Connection, x11.Root), 0);
                nint atom = xcb_intern_atom_reply(x11.Connection, xcb_intern_atom(x11.Connection, 0, 18, "_NET_WM_MOVERESIZE"), 0);
                if (pointer == 0 || atom == 0)
                    return;
                byte[] message = new byte[32];
                message[0] = 33; // XCB_CLIENT_MESSAGE
                message[1] = 32; // format
                BitConverter.TryWriteBytes(message.AsSpan(4), x11.Window);
                BitConverter.TryWriteBytes(message.AsSpan(8), (uint)Marshal.ReadInt32(atom, 8));
                BitConverter.TryWriteBytes(message.AsSpan(12), (int)Marshal.ReadInt16(pointer, 16)); // root x
                BitConverter.TryWriteBytes(message.AsSpan(16), (int)Marshal.ReadInt16(pointer, 18)); // root y
                BitConverter.TryWriteBytes(message.AsSpan(20), 8);   // _NET_WM_MOVERESIZE_MOVE
                BitConverter.TryWriteBytes(message.AsSpan(24), 1);   // the button
                BitConverter.TryWriteBytes(message.AsSpan(28), 1);   // asked by an application
                free(pointer); // XCB's replies are the C library's to free.
                free(atom);
                xcb_send_event(x11.Connection, 0, x11.Root, 0x00180000 /* substructure redirect and notify */, message);
                xcb_flush(x11.Connection);
                break;

            case WaylandNativeWindow wayland when wayland.Toplevel != 0 && wayland.Seat != 0:
                uint serial = wayland.PressSerial;
                if (!window.GivePressToSystem()) // The seat forgets the press: the compositor sends no release.
                    return;
                long[] arguments = [wayland.Seat, serial];
                wl_proxy_marshal_array_flags(wayland.Toplevel, 5 /* xdg_toplevel.move */, 0,
                    wl_proxy_get_version(wayland.Toplevel), 0, arguments);
                wl_display_flush(wayland.Display);
                break;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32
    {
        public int X, Y;
    }

    [DllImport("user32.dll")]
    private static extern int GetCursorPos(out Point32 point);

    [DllImport("user32.dll")]
    private static extern int PostMessageW(nint window, uint message, nint wParam, nint lParam);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern nint objc_getClass(string name);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern nint sel_registerName(string name);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern nint objc_msgSend(nint receiver, nint selector);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern nint objc_msgSend(nint receiver, nint selector, nint argument);

    [DllImport("libxcb.so.1")]
    private static extern uint xcb_query_pointer(nint connection, uint window);

    [DllImport("libxcb.so.1")]
    private static extern nint xcb_query_pointer_reply(nint connection, uint cookie, nint error);

    [DllImport("libxcb.so.1")]
    private static extern uint xcb_intern_atom(nint connection, byte onlyIfExists, ushort length, string name);

    [DllImport("libxcb.so.1")]
    private static extern nint xcb_intern_atom_reply(nint connection, uint cookie, nint error);

    [DllImport("libxcb.so.1")]
    private static extern uint xcb_send_event(nint connection, byte propagate, uint destination, uint mask, byte[] message);

    [DllImport("libxcb.so.1")]
    private static extern int xcb_flush(nint connection);

    [DllImport("libc.so.6")]
    private static extern void free(nint memory);

    [DllImport("libwayland-client.so.0")]
    private static extern nint wl_proxy_marshal_array_flags(nint proxy, uint opcode, nint type, uint version, uint flags, long[] arguments);

    [DllImport("libwayland-client.so.0")]
    private static extern uint wl_proxy_get_version(nint proxy);

    [DllImport("libwayland-client.so.0")]
    private static extern int wl_display_flush(nint display);
}
// endsnippet: give-press
