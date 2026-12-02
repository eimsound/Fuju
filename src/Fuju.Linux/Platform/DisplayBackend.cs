using Fuju.Platform;

namespace Fuju.Linux.Platform;

/// <summary>A connection to a window system: Wayland or X11. Owned by a <see cref="LinuxPlatform"/>.</summary>
internal abstract class DisplayBackend : IDisposable
{
    protected DisplayBackend(LinuxPlatform platform) => Platform = platform;

    /// <summary>The platform that owns the connection.</summary>
    public LinuxPlatform Platform { get; }

    /// <summary>Which window system this is.</summary>
    public abstract LinuxBackend Kind { get; }

    /// <summary>The connection's descriptor, which the event loop polls.</summary>
    public abstract int Fd { get; }

    /// <summary>The system clipboard of this connection.</summary>
    public abstract IClipboard? Clipboard { get; }

    /// <summary>Opens a window.</summary>
    public abstract IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events);

    /// <summary>
    /// Called before the loop blocks: dispatch what is already queued, flush outgoing requests, and return the poll
    /// events to wait for on <see cref="Fd"/> (POLLOUT too when the outgoing buffer is full).
    /// </summary>
    public abstract short BeforePoll();

    /// <summary>Called after the loop woke up, with the connection's <c>revents</c>: read and dispatch events.</summary>
    public abstract void AfterPoll(short revents);

    /// <summary>Releases the connection; windows have been closed.</summary>
    public abstract void Dispose();
}
