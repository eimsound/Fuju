using System.Diagnostics;
using System.Runtime.InteropServices;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// A thread that waits for the next display refresh whenever a frame has been requested and then posts
/// one message to the UI thread. While no frame is requested it is blocked on an event and costs nothing.
/// </summary>
/// <remarks>
/// <para>
/// The refresh comes from the compositor clock (<c>DCompositionWaitForCompositorClock</c>, Windows 11),
/// which ticks once per composition of the desktop window manager, at the refresh rate of the display.
/// Where the system has no compositor clock (Windows 10) the pacer waits for the next composition with
/// <c>DwmFlush</c> instead; see <see cref="WaitForComposition"/>.
/// Each <see cref="Wake"/> yields at most one posted message; the UI thread wakes the pacer again
/// only after it has handled that message, so ticks never pile up in its queue, and a frame requested
/// while one is pending simply joins it.
/// </para>
/// <para>
/// A posted message is dispatched by any message loop running on the UI thread, including the modal
/// loops Windows runs while the user moves or resizes a window or a menu is open, so frames keep
/// coming during those. The message carries the time of the tick (<see cref="Stopwatch"/> ticks) in its
/// <c>LPARAM</c>.
/// </para>
/// <para>
/// The thread is a native one (<c>CreateThread</c> with an <c>[UnmanagedCallersOnly]</c> entry point):
/// a managed <see cref="Thread"/> would bring the execution-context machinery into every executable,
/// about 13 KB, for a thread that never needs it.
/// </para>
/// </remarks>
internal sealed unsafe class FramePacer : IDisposable
{
    /// <summary>How long a wait for the compositor clock may take before a frame is delivered anyway.</summary>
    private const uint CompositorClockTimeoutMilliseconds = 100; // Ours: a wait that bounds a missed compositor tick, not a design value.

    /// <summary>How long the pacer waits instead when <c>DwmFlush</c> did not wait for a composition.</summary>
    private const uint UncomposedWaitMilliseconds = 16; // Ours: one refresh at 60 Hz, the rate assumed when the desktop window manager gives none.

    /// <summary>A <c>DwmFlush</c> that returns sooner than this did not wait for a composition.</summary>
    private const long ImmediateReturnMicroseconds = 1000; // Ours: shorter than any refresh interval, longer than a call that returns at once.

    private readonly nint _target;
    private readonly uint _message;
    private readonly bool _compositorClock;
    private readonly nint _wake;
    private readonly nint _stop;
    private readonly nint _thread;
    private GCHandle _self;
    private int _ticks;
    private bool _disposed;

    /// <param name="target">The window that receives the tick messages.</param>
    /// <param name="message">The message to post.</param>
    /// <param name="withoutCompositorClock">
    /// Takes the route of a system without the compositor clock, for tests. Otherwise the pacer waits with
    /// <see cref="WaitForCompositorClock"/> where the system has the compositor clock and with
    /// <see cref="WaitForComposition"/> where it has not.
    /// </param>
    internal FramePacer(nint target, uint message, bool withoutCompositorClock = false)
    {
        _target = target;
        _message = message;
        _compositorClock = DComp.WaitForCompositorClock != null && !withoutCompositorClock;
        _wake = Kernel32.CreateEventW(null, 0, 0, null);
        _stop = Kernel32.CreateEventW(null, 1, 0, null);
        if (_wake == 0 || _stop == 0)
            throw new InvalidOperationException("CreateEventW failed.");
        _self = GCHandle.Alloc(this);
        uint id;
        _thread = Kernel32.CreateThread(null, 0, &ThreadStart, (void*)GCHandle.ToIntPtr(_self), 0, &id);
        if (_thread == 0)
        {
            int error = Marshal.GetLastPInvokeError();
            _self.Free();
            Kernel32.CloseHandle(_wake);
            Kernel32.CloseHandle(_stop);
            throw new InvalidOperationException("CreateThread failed with error " + error.ToString() + ".");
        }
        Kernel32.SetThreadPriority(_thread, Kernel32.THREAD_PRIORITY_ABOVE_NORMAL);
        fixed (char* name = "Fuju frame pacing")
            Kernel32.SetThreadDescription(_thread, name);
    }

    /// <summary>How many tick messages the pacer has posted, for tests of idle behaviour.</summary>
    internal int Ticks => Volatile.Read(ref _ticks);

    /// <summary>Asks for one tick at the next refresh. Calls before that tick has no further effect.</summary>
    internal void Wake() => Kernel32.SetEvent(_wake);

    /// <summary>Stops the thread and waits for it.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        Kernel32.SetEvent(_stop);
        Kernel32.WaitForSingleObject(_thread, Kernel32.INFINITE);
        Kernel32.CloseHandle(_thread);
        Kernel32.CloseHandle(_wake);
        Kernel32.CloseHandle(_stop);
        _self.Free();
    }

    [UnmanagedCallersOnly]
    private static uint ThreadStart(void* parameter)
    {
        try
        {
            ((FramePacer)GCHandle.FromIntPtr((nint)parameter).Target!).Run();
        }
        catch
        {
            // Nothing may unwind into the native thread start; the pacer then stops delivering ticks.
        }
        return 0;
    }

    private void Run()
    {
        nint* handles = stackalloc nint[2] { _stop, _wake };
        while (true)
        {
            uint woken = Kernel32.WaitForMultipleObjects(2, handles, 0, Kernel32.INFINITE);
            if (woken != Kernel32.WAIT_OBJECT_0 + 1)
                return; // Stopped, or the wait failed because the handles are gone.
            if (!(_compositorClock ? WaitForCompositorClock(_stop) : WaitForComposition(_stop)))
                return;
            long timestamp = Stopwatch.GetTimestamp();
            Interlocked.Increment(ref _ticks);
            User32.PostMessageW(_target, _message, 0, (nint)timestamp);
        }
    }

    /// <summary>Waits for the compositor clock; returns false when <paramref name="stop"/> is signalled.</summary>
    private bool WaitForCompositorClock(nint stop)
    {
        uint result = DComp.WaitForCompositorClock(1, &stop, CompositorClockTimeoutMilliseconds);
        if (result == Kernel32.WAIT_OBJECT_0)
            return false;
        if (result == Kernel32.WAIT_TIMEOUT)
        {
            // No composition happened (the desktop window manager is not composing for this session);
            // the frame is delivered anyway so that the application does not stall.
        }
        else if (result == Kernel32.WAIT_FAILED)
        {
            Kernel32.Sleep(16);
        }
        return true;
    }

    /// <summary>
    /// Waits for the desktop window manager's next composition (<c>DwmFlush</c>), on a system without the compositor
    /// clock; returns false when <paramref name="stop"/> is signalled.
    /// </summary>
    /// <remarks>
    /// The desktop window manager composes once per refresh of the display while anything on it changes, so
    /// <c>DwmFlush</c> returns at the instants the compositor clock ticks at: frames come at the display's refresh and
    /// in step with the compositions that show them. A timer at the refresh period would drift against the display and
    /// now and then deliver two frames in one refresh or none; waiting for a display's vertical blank
    /// (<c>IDXGIOutput::WaitForVBlank</c>) would need the output the desktop window manager follows, which changes with
    /// the display configuration. When <c>DwmFlush</c> returns at once (nothing was waiting to be composed) or fails
    /// (the desktop window manager is not composing, as in a session without a desktop), the pacer waits one refresh
    /// at 60 Hz on the stop event instead, so that it never spins.
    /// </remarks>
    private bool WaitForComposition(nint stop)
    {
        long start = Stopwatch.GetTimestamp();
        int result = Dwmapi.DwmFlush();
        long elapsed = Stopwatch.GetTimestamp() - start;
        if (result < 0 || elapsed * 1_000_000 < ImmediateReturnMicroseconds * Stopwatch.Frequency)
            return Kernel32.WaitForSingleObject(stop, UncomposedWaitMilliseconds) != Kernel32.WAIT_OBJECT_0;
        return Kernel32.WaitForSingleObject(stop, 0) != Kernel32.WAIT_OBJECT_0;
    }
}
