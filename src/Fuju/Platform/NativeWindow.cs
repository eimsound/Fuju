namespace Fuju.Platform;

/// <summary>
/// The window system's objects behind an open window (<see cref="AppWindow.Native"/>), for calling the system's own
/// interfaces where Fuju has no call of its own. Each platform gives the subclass for its system: test for it with a
/// pattern (<c>window.Native is WaylandNativeWindow wayland</c>). Its members read the current values: read them where
/// they are used, on the UI thread, and keep none for later.
/// </summary>
/// <remarks>
/// The objects remain Fuju's. Make requests with them; do not destroy them, replace their handlers, delegates or event
/// masks, or read and dispatch the window system's events on Fuju's connection. What Fuju sets for a window's features
/// (its title bar, always on top, size limits, state) stays Fuju's: changing it behind Fuju leaves
/// <see cref="AppWindow"/>'s values wrong. To start a system interaction with the pointer press in progress, give the
/// press to the system with <see cref="AppWindow.GivePressToSystem"/>.
/// </remarks>
public abstract class NativeWindow
{
    /// <summary>For the platform that implements its system's subclass.</summary>
    protected NativeWindow()
    {
    }
}

/// <summary>A Win32 window.</summary>
public abstract class Win32NativeWindow : NativeWindow
{
    /// <summary>The window's <c>HWND</c>; 0 once it has closed.</summary>
    public abstract nint Hwnd { get; }
}

/// <summary>An AppKit window.</summary>
/// <remarks>
/// A call that takes the event being handled (<c>performWindowDragWithEvent:</c>, say) takes
/// <c>NSApplication.currentEvent</c> from inside a pointer handler: Fuju reports a mouse event to the core while AppKit
/// dispatches it, so during the handler it is the application's current event.
/// </remarks>
public abstract class AppKitNativeWindow : NativeWindow
{
    /// <summary>The <c>NSWindow</c>; 0 once it has closed.</summary>
    public abstract nint Window { get; }
}

/// <summary>A window of an X server.</summary>
public abstract class X11NativeWindow : NativeWindow
{
    /// <summary>
    /// The connection (<c>xcb_connection_t*</c>). XCB owns its event queue, which Fuju reads: make requests and wait for
    /// their replies; events, including those of windows of the application's own, go to Fuju and are dropped.
    /// </summary>
    public abstract nint Connection { get; }

    /// <summary>The Xlib <c>Display*</c> that opened <see cref="Connection"/>, for libraries that take one. Do not read events through it.</summary>
    public abstract nint Display { get; }

    /// <summary>The window's XID; 0 once it has closed.</summary>
    public abstract uint Window { get; }

    /// <summary>The root window of the window's screen.</summary>
    public abstract uint Root { get; }
}

/// <summary>A Wayland window: an <c>xdg_toplevel</c> on a <c>wl_surface</c>.</summary>
/// <remarks>
/// Fuju dispatches the display's default event queue. Objects the application creates go on a queue of its own
/// (<c>wl_display_create_queue</c>, and <c>wl_proxy_create_wrapper</c> with <c>wl_proxy_set_queue</c> on the object that
/// creates them), which it dispatches with <c>wl_display_roundtrip_queue</c> or <c>wl_display_dispatch_queue_pending</c>.
/// </remarks>
public abstract class WaylandNativeWindow : NativeWindow
{
    /// <summary>The <c>wl_display</c>.</summary>
    public abstract nint Display { get; }

    /// <summary>The window's <c>wl_surface</c>, which lasts as long as the window; 0 once it has closed.</summary>
    public abstract nint Surface { get; }

    /// <summary>
    /// The <c>xdg_toplevel</c>, or 0 while the window is hidden: hiding destroys it and showing creates another, so read
    /// it again when <see cref="AppWindow.IsVisible"/> becomes true.
    /// </summary>
    public abstract nint Toplevel { get; }

    /// <summary>The <c>wl_seat</c> Fuju takes input from, or 0 while the compositor offers none.</summary>
    public abstract nint Seat { get; }

    /// <summary>
    /// The serial of the last pointer button press or touch down on this window, kept until the next one (also after
    /// <see cref="AppWindow.GivePressToSystem"/>); 0 when there has been none. Requests that name the user's action
    /// (<c>xdg_toplevel.move</c>, <c>resize</c>, <c>show_window_menu</c>) take it while the press is held: a compositor
    /// ignores one whose press has ended.
    /// </summary>
    public abstract uint PressSerial { get; }
}
