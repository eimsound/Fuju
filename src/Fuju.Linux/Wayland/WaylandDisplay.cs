using System.Runtime.InteropServices;
using Fuju.Linux.Interop;
using Fuju.Linux.Platform;
using Fuju.Linux.Wayland.Interop;
using Fuju.Linux.Wayland.Protocols;
using Fuju.Platform;
using Fuju.Wgpu;
using Fuju.Wgpu.Interop;

namespace Fuju.Linux.Wayland;

/// <summary>
/// The connection to a Wayland compositor: the registry and the globals the platform uses, the seat, and the windows.
/// </summary>
/// <remarks>
/// <para>
/// <b>Globals.</b> Required: <c>wl_compositor</c> (version 4 or later), <c>wl_shm</c>, <c>xdg_wm_base</c>. Used where
/// offered: <c>wl_subcompositor</c> (client-side decorations), <c>zxdg_decoration_manager_v1</c> (server-side
/// decorations), <c>wp_viewporter</c> and <c>wp_fractional_scale_manager_v1</c> (fractional scales),
/// <c>wp_cursor_shape_manager_v1</c> (cursors by name; otherwise the cursor theme through libwayland-cursor),
/// <c>zwp_pointer_gestures_v1</c> (a touchpad's pinch),
/// <c>zwp_text_input_manager_v3</c> (input methods), <c>wl_data_device_manager</c> (the clipboard), the first
/// <c>wl_seat</c>, and <c>zxdg_exporter_v2</c> (the parents of file dialogs; bound by the first dialog). Each is bound at the lower of the compositor's version, libwayland-client's (for core interfaces)
/// and the highest version this code handles.
/// </para>
/// <para>
/// <b>Reading events.</b> The standard multi-reader protocol: before blocking, dispatch what is queued and call
/// <c>wl_display_prepare_read</c>; after <c>poll</c>, <c>wl_display_read_events</c> or <c>wl_display_cancel_read</c>.
/// wgpu's Vulkan and EGL drivers read their own queues on the same connection with the same protocol.
/// </para>
/// </remarks>
internal sealed unsafe partial class WaylandDisplay : DisplayBackend
{
    // The highest version of each global whose events this code handles.
    private const uint CompositorVersion = 6;
    private const uint SubcompositorVersion = 1;
    private const uint ShmVersion = 1;
    private const uint WmBaseVersion = 6;
    private const uint DecorationVersion = 1;
    private const uint ViewporterVersion = 1;
    private const uint FractionalScaleVersion = 1;
    private const uint CursorShapeVersion = 1;
    private const uint PointerGesturesVersion = 1;
    private const uint TextInputVersion = 1;
    private const uint DataDeviceManagerVersion = 3;
    private const uint SeatVersion = 9;

    private readonly nint _display;
    private readonly nint _registry;
    private readonly Registry _registryListener;
    private readonly List<WaylandWindow> _windows = [];
    private WaylandSeat? _seat;
    private WgpuContext? _gpu;
    private bool _readPrepared;
    private bool _disposed;

    private WaylandDisplay(LinuxPlatform platform, nint display)
        : base(platform)
    {
        _display = display;
        _registryListener = new Registry(this);
        _registry = WlDisplay.GetRegistry(display);
        _registryListener.Listen(_registry);
    }

    /// <summary>
    /// Connects to the compositor named <paramref name="name"/> (a socket name in <c>XDG_RUNTIME_DIR</c> or an
    /// absolute path), or by <c>WAYLAND_DISPLAY</c> when it is null; returns null and the reason when it cannot.
    /// </summary>
    public static WaylandDisplay? Connect(LinuxPlatform platform, string? name, out string? error)
    {
        error = WaylandClient.Load();
        if (error is not null)
            return null;
        nint display;
        if (name is null)
        {
            display = WaylandClient.DisplayConnect(null);
        }
        else
        {
            fixed (byte* utf8 = WaylandCursor.Utf8Z(name))
                display = WaylandClient.DisplayConnect(utf8);
        }
        if (display == 0)
        {
            error = "wl_display_connect failed (" + (name ?? "WAYLAND_DISPLAY=" + (Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") ?? "unset")) + ", error " + Marshal.GetLastSystemError().ToString() + ")";
            return null;
        }

        WaylandDisplay connection = new(platform, display);
        try
        {
            // Two round trips: the globals, then the events of the objects bound from them (seat capabilities, ...).
            if (WaylandClient.DisplayRoundtrip(display) < 0 || WaylandClient.DisplayRoundtrip(display) < 0)
                error = "the first round trip failed (error " + WaylandClient.DisplayGetError(display).ToString() + ")";
            else if (connection.Compositor == 0)
                error = "the compositor offers no wl_compositor of version 4 or later";
            else if (connection.Shm == 0)
                error = "the compositor offers no wl_shm";
            else if (connection.WmBase == 0)
                error = "the compositor offers no xdg_wm_base (xdg-shell)";
        }
        catch (Exception e)
        {
            error = e.Message;
        }
        if (error is not null || platform.HasPendingError)
        {
            connection.Dispose();
            error ??= "an event handler failed";
            return null;
        }
        return connection;
    }

    public override LinuxBackend Kind => LinuxBackend.Wayland;

    public override int Fd => WaylandClient.DisplayGetFd(_display);

    public override IClipboard? Clipboard => _seat?.Clipboard;

    /// <summary>The <c>wl_display</c>.</summary>
    public nint Display => _display;

    public nint Compositor { get; private set; }

    public uint CompositorBound { get; private set; }

    public nint Subcompositor { get; private set; }

    public nint Shm { get; private set; }

    public nint WmBase { get; private set; }

    public nint DecorationManager { get; private set; }

    public nint Viewporter { get; private set; }

    public nint FractionalScaleManager { get; private set; }

    public nint CursorShapeManager { get; private set; }

    public nint PointerGestures { get; private set; }

    public nint TextInputManager { get; private set; }

    public nint DataDeviceManager { get; private set; }

    /// <summary>The seat, once the compositor has announced one.</summary>
    public WaylandSeat? Seat => _seat;

    /// <summary>The open windows.</summary>
    public IReadOnlyList<WaylandWindow> Windows => _windows;

    /// <summary>The wgpu context of this connection, created with the first window.</summary>
    public WgpuContext? Gpu => _gpu;

    /// <summary>The window whose <c>wl_surface</c> this is (its content or a decoration), or null.</summary>
    public WaylandWindow? WindowOf(nint surface)
    {
        foreach (WaylandWindow window in _windows)
        {
            if (window.Owns(surface))
                return window;
        }
        return null;
    }

    public override IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events)
    {
        WaylandWindow window = new(this, options, events);
        _windows.Add(window);
        return window;
    }

    /// <summary>Creates the window's wgpu surface, and the connection's context with the first one.</summary>
    internal WGPUSurface CreateSurface(nint surface)
    {
        WGPUSurfaceSourceWaylandSurface source = default;
        source.Chain.SType = WGPUSType.SurfaceSourceWaylandSurface;
        source.Display = (void*)_display;
        source.Surface = (void*)surface;
        if (_gpu is null)
        {
            _gpu = WgpuContext.ForSurface(new WgpuDisplay(WGPUNativeDisplayHandleType.Wayland, (void*)_display, 0), &source.Chain, out WGPUSurface created);
            return created;
        }
        return _gpu.CreateSurface(&source.Chain);
    }

    internal void OnWindowDestroyed(WaylandWindow window) => _windows.Remove(window);

    /// <summary>Adds a window created by another (a popup) to the windows events are routed to.</summary>
    internal void AddWindow(WaylandWindow window) => _windows.Add(window);

    /// <summary>Sends what is queued; called by request sites that need the compositor to act before the next poll.</summary>
    /// <returns>True when sent or queued for the next poll to send.</returns>
    internal bool Flush() => WaylandClient.DisplayFlush(_display) >= 0 || Marshal.GetLastSystemError() == Libc.EAGAIN;

    /// <summary>Dispatches events until the compositor has handled every request sent so far.</summary>
    internal void Roundtrip()
    {
        if (WaylandClient.DisplayRoundtrip(_display) < 0)
            CheckConnection();
    }

    public override short BeforePoll()
    {
        if (_disposed)
            return 0;
        while (WaylandClient.DisplayPrepareRead(_display) != 0)
        {
            if (WaylandClient.DisplayDispatchPending(_display) < 0)
            {
                CheckConnection();
                return 0;
            }
        }
        _readPrepared = true;

        // A full socket buffer (EAGAIN) leaves requests queued; poll for writability then.
        if (WaylandClient.DisplayFlush(_display) < 0)
        {
            int error = Marshal.GetLastSystemError();
            if (error == Libc.EAGAIN)
                return Libc.POLLIN | Libc.POLLOUT;
            WaylandClient.DisplayCancelRead(_display);
            _readPrepared = false;
            CheckConnection();
            return 0;
        }
        return Libc.POLLIN;
    }

    public override void AfterPoll(short revents)
    {
        if (!_readPrepared)
            return;
        _readPrepared = false;
        if ((revents & (Libc.POLLIN | Libc.POLLERR | Libc.POLLHUP)) != 0)
        {
            if (WaylandClient.DisplayReadEvents(_display) < 0)
            {
                CheckConnection();
                return;
            }
        }
        else
        {
            WaylandClient.DisplayCancelRead(_display);
        }
        if (WaylandClient.DisplayDispatchPending(_display) < 0)
            CheckConnection();
    }

    public override void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_readPrepared)
            WaylandClient.DisplayCancelRead(_display);
        _readPrepared = false;
        _seat?.Dispose();
        _gpu?.Dispose();
        _gpu = null;
        if (DataDeviceManager != 0)
        {
            if (WaylandClient.ProxyGetVersion(DataDeviceManager) >= 4) // release is since version 4.
                WlDataDeviceManager.Release(DataDeviceManager);
            else
                WaylandClient.ProxyDestroy(DataDeviceManager);
        }
        if (_exporter != 0)
            WaylandClient.ProxyDestroy(_exporter);
        if (TextInputManager != 0)
            ZwpTextInputManagerV3.Destroy(TextInputManager);
        if (CursorShapeManager != 0)
            WpCursorShapeManagerV1.Destroy(CursorShapeManager);
        if (PointerGestures != 0)
            WaylandClient.ProxyDestroy(PointerGestures); // release is since version 2.
        if (FractionalScaleManager != 0)
            WpFractionalScaleManagerV1.Destroy(FractionalScaleManager);
        if (Viewporter != 0)
            WpViewporter.Destroy(Viewporter);
        if (DecorationManager != 0)
            ZxdgDecorationManagerV1.Destroy(DecorationManager);
        if (WmBase != 0)
            XdgWmBase.Destroy(WmBase);
        if (Subcompositor != 0)
            WlSubcompositor.Destroy(Subcompositor);
        if (Shm != 0)
            WaylandClient.ProxyDestroy(Shm);
        if (Compositor != 0)
            WaylandClient.ProxyDestroy(Compositor);
        WaylandClient.ProxyDestroy(_registry);
        WaylandClient.DisplayFlush(_display);
        WaylandClient.DisplayDisconnect(_display);
        _registryListener.Release();
    }

    private void CheckConnection()
    {
        int error = WaylandClient.DisplayGetError(_display);
        if (error == 0)
            return;
        string reason;
        WlInterface* iface = null;
        uint id = 0;
        uint code = WaylandClient.DisplayGetProtocolError(_display, &iface, &id);
        if (error == 71 /* EPROTO */ && iface != null)
            reason = "protocol error " + code.ToString() + " on " + Marshal.PtrToStringUTF8((nint)iface->Name) + (id != 0 ? "@" + id.ToString() : "");
        else
            reason = "error " + error.ToString();
        _disposed = true;
        _seat?.Clipboard?.FinishWrite(false);
        Platform.ReportConnectionLost(reason);
    }

    private uint Bind(uint name, WlInterface* iface, uint offered, uint handled, out nint proxy)
    {
        uint version = Math.Min(Math.Min(offered, handled), (uint)iface->Version);
        proxy = WlRegistry.Bind(_registry, name, iface, version);
        return version;
    }

    private void OnGlobal(uint name, byte* interfaceName, uint version)
    {
        ReadOnlySpan<byte> iface = new(interfaceName, (int)Libc.strlen(interfaceName));
        nint proxy;
        if (iface.SequenceEqual("wl_compositor"u8) && version >= 4)
        {
            CompositorBound = Bind(name, WlCompositor.Interface, version, CompositorVersion, out proxy);
            Compositor = proxy;
        }
        else if (iface.SequenceEqual("wl_subcompositor"u8))
        {
            Bind(name, WlSubcompositor.Interface, version, SubcompositorVersion, out proxy);
            Subcompositor = proxy;
        }
        else if (iface.SequenceEqual("wl_shm"u8))
        {
            Bind(name, WlShm.Interface, version, ShmVersion, out proxy);
            Shm = proxy;
        }
        else if (iface.SequenceEqual("xdg_wm_base"u8))
        {
            Bind(name, XdgWmBase.Interface, version, WmBaseVersion, out proxy);
            WmBase = proxy;
            _registryListener.Listen(proxy);
        }
        else if (iface.SequenceEqual("zxdg_decoration_manager_v1"u8))
        {
            Bind(name, ZxdgDecorationManagerV1.Interface, version, DecorationVersion, out proxy);
            DecorationManager = proxy;
        }
        else if (iface.SequenceEqual("wp_viewporter"u8))
        {
            Bind(name, WpViewporter.Interface, version, ViewporterVersion, out proxy);
            Viewporter = proxy;
        }
        else if (iface.SequenceEqual("wp_fractional_scale_manager_v1"u8))
        {
            Bind(name, WpFractionalScaleManagerV1.Interface, version, FractionalScaleVersion, out proxy);
            FractionalScaleManager = proxy;
        }
        else if (iface.SequenceEqual("wp_cursor_shape_manager_v1"u8))
        {
            Bind(name, WpCursorShapeManagerV1.Interface, version, CursorShapeVersion, out proxy);
            CursorShapeManager = proxy;
        }
        else if (iface.SequenceEqual("zwp_pointer_gestures_v1"u8))
        {
            Bind(name, ZwpPointerGesturesV1.Interface, version, PointerGesturesVersion, out proxy);
            PointerGestures = proxy;
        }
        else if (iface.SequenceEqual("zwp_text_input_manager_v3"u8))
        {
            Bind(name, ZwpTextInputManagerV3.Interface, version, TextInputVersion, out proxy);
            TextInputManager = proxy;
        }
        else if (iface.SequenceEqual("wl_data_device_manager"u8))
        {
            Bind(name, WlDataDeviceManager.Interface, version, DataDeviceManagerVersion, out proxy);
            DataDeviceManager = proxy;
        }
        else if (iface.SequenceEqual("zxdg_exporter_v2"u8))
        {
            // Bound by the first file dialog (WaylandDisplay.FileDialogs.cs), so that applications without one bind nothing.
            _exporterName = name;
            _exporterOffered = version;
        }
        else if (iface.SequenceEqual("xdg_activation_v1"u8))
        {
            OnActivationGlobal(name, version); // Bound by the first activation (WaylandDisplay.Activation.cs).
        }
        else if (iface.SequenceEqual("ext_background_effect_manager_v1"u8))
        {
            OnBackgroundEffectGlobal(name, version); // Bound only when a material is first asked for (WaylandDisplay.Materials.cs).
        }
        else if (iface.SequenceEqual("wl_seat"u8) && _seat is null)
        {
            uint bound = Bind(name, WlSeat.Interface, version, SeatVersion, out proxy);
            _seat = new WaylandSeat(this, proxy, bound, name);
        }
        _seat?.OnGlobalsChanged();
    }

    private void OnGlobalRemoved(uint name)
    {
        OnBackgroundEffectGlobalRemoved(name);
        if (_seat is not null && _seat.GlobalName == name)
        {
            _seat.Dispose();
            _seat = null;
        }
    }

    /// <summary>The registry's and xdg_wm_base's events.</summary>
    private sealed class Registry(WaylandDisplay display) : WaylandListener(display.Platform)
    {
        protected override void OnEvent(nint proxy, uint opcode, WlArgument* args)
        {
            if (proxy == display._registry)
            {
                if (opcode == WlRegistry.Events.Global)
                    display.OnGlobal(args[0].U, args[1].S, args[2].U);
                else if (opcode == WlRegistry.Events.GlobalRemove)
                    display.OnGlobalRemoved(args[0].U);
            }
            else if (proxy == display.WmBase && opcode == XdgWmBase.Events.Ping)
            {
                XdgWmBase.Pong(proxy, args[0].U);
            }
        }

        public void Release() => ReleaseHandle();
    }
}
