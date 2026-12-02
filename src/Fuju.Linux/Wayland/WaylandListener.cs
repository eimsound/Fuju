using System.Runtime.InteropServices;
using Fuju.Linux.Wayland.Interop;

namespace Fuju.Linux.Wayland;

/// <summary>
/// Receives the events of the proxies it listens to. One dispatcher serves every proxy: libwayland passes the
/// listener's GC handle back with each event, and the listener switches on the proxy and the opcode.
/// </summary>
/// <remarks>
/// An exception thrown while handling an event cannot unwind into libwayland; the dispatcher hands it to the platform,
/// which stops the event loop and rethrows it from <see cref="LinuxPlatform.Run"/>. Once an exception is pending,
/// further events are dropped.
/// </remarks>
internal abstract unsafe class WaylandListener
{
    private GCHandle _handle;

    protected WaylandListener(LinuxPlatform platform) => Owner = platform;

    /// <summary>The platform whose loop dispatches the events.</summary>
    protected LinuxPlatform Owner { get; }

    /// <summary>Starts delivering <paramref name="proxy"/>'s events to <see cref="OnEvent"/>.</summary>
    public void Listen(nint proxy)
    {
        if (proxy == 0)
            return;
        if (!_handle.IsAllocated)
            _handle = GCHandle.Alloc(this);
        WaylandClient.ProxyAddDispatcher(proxy, &Dispatch, (void*)GCHandle.ToIntPtr(_handle), null);
    }

    /// <summary>Frees the handle that keeps the listener reachable from native code; its proxies must be gone.</summary>
    protected void ReleaseHandle()
    {
        if (_handle.IsAllocated)
            _handle.Free();
    }

    /// <summary>An event of one of the listener's proxies.</summary>
    protected abstract void OnEvent(nint proxy, uint opcode, WlArgument* args);

    [UnmanagedCallersOnly]
    private static int Dispatch(void* implementation, nint proxy, uint opcode, WlMessage* message, WlArgument* args)
    {
        WaylandListener? listener = null;
        try
        {
            listener = (WaylandListener?)GCHandle.FromIntPtr((nint)implementation).Target;
            if (listener is null || listener.Owner.HasPendingError)
                return 0;
            listener.OnEvent(proxy, opcode, args);
        }
        catch (Exception e)
        {
            listener?.Owner.ReportCallbackError(e);
        }
        return 0;
    }
}
