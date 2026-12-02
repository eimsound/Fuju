using System.Runtime.InteropServices;
using Fuju.Apple.Interop;

namespace Fuju.Apple.Tests.Support;

/// <summary>One-shot timers on the main run loop, for window tests that need to wait inside the event loop.</summary>
internal static unsafe partial class RunLoopTimer
{
    private struct TimerContext
    {
        public nint Version;
        public void* Info;
        public nint Retain;
        public nint Release;
        public nint CopyDescription;
    }

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial nint CFRunLoopTimerCreate(nint allocator, double fireDate, double interval, nuint flags, nint order,
        delegate* unmanaged<nint, void*, void> callout, TimerContext* context);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void CFRunLoopAddTimer(nint runLoop, nint timer, nint mode);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void CFRunLoopTimerInvalidate(nint timer);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial nint CFRunLoopGetMain();

    /// <summary>
    /// Calls <paramref name="action"/> on the main thread after <paramref name="seconds"/>, in every run loop
    /// mode. Disposing the result on the main thread before then cancels it; a watchdog must be cancelled,
    /// or it fires into whatever event loop a later test is running.
    /// </summary>
    /// <remarks>Exceptions are routed to <see cref="CallbackErrors"/>, which ends the running event loop.</remarks>
    public static IDisposable After(double seconds, Action action)
    {
        var scheduled = new Scheduled(action);
        TimerContext context = new() { Info = (void*)GCHandle.ToIntPtr(scheduled.Handle) };
        scheduled.Timer = CFRunLoopTimerCreate(0, CoreFoundation.CFAbsoluteTimeGetCurrent() + seconds, 0, 0, 0, &Fire, &context);
        CFRunLoopAddTimer(CFRunLoopGetMain(), scheduled.Timer, LibSystem.PointerSymbol("kCFRunLoopCommonModes"u8));
        return scheduled;
    }

    /// <summary>
    /// Polls <paramref name="condition"/> on the main thread every <paramref name="pollSeconds"/> until it holds,
    /// then invokes <paramref name="action"/> once. Disposing the result cancels polling.
    /// </summary>
    public static IDisposable When(Func<bool> condition, Action action, double pollSeconds = 0.01) =>
        new Poll(condition, action, pollSeconds);

    private sealed class Poll : IDisposable
    {
        private readonly Func<bool> _condition;
        private readonly Action _action;
        private readonly double _pollSeconds;
        private IDisposable? _timer;
        private bool _disposed;

        public Poll(Func<bool> condition, Action action, double pollSeconds)
        {
            _condition = condition;
            _action = action;
            _pollSeconds = pollSeconds;
            _timer = After(0, Tick);
        }

        private void Tick()
        {
            if (_disposed)
                return;
            _timer = null;
            if (_condition())
            {
                _disposed = true;
                _action();
                return;
            }

            _timer = After(_pollSeconds, Tick);
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _timer?.Dispose();
            _timer = null;
        }
    }

    [UnmanagedCallersOnly]
    private static void Fire(nint timer, void* info)
    {
        var scheduled = (Scheduled)GCHandle.FromIntPtr((nint)info).Target!;
        Action action = scheduled.Action;
        scheduled.Dispose();
        try
        {
            action();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    private sealed class Scheduled : IDisposable
    {
        private bool _done;

        public Scheduled(Action action)
        {
            Action = action;
            Handle = GCHandle.Alloc(this);
        }

        public Action Action { get; }

        public GCHandle Handle { get; }

        /// <summary>The timer, with the +1 reference from its creation, which this object releases.</summary>
        public nint Timer { get; set; }

        public void Dispose()
        {
            if (_done)
                return;
            _done = true;
            CFRunLoopTimerInvalidate(Timer);
            CoreFoundation.CFRelease((void*)Timer);
            Handle.Free();
        }
    }
}
