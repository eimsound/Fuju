using System.Runtime.InteropServices;

namespace Fuju.Apple.Interop;

/// <summary>
/// Runs actions on the main thread in the order they were posted, from any thread.
/// </summary>
/// <remarks>
/// <para>
/// Actions go into a lock-protected queue. A version-0 <c>CFRunLoopSource</c> on the main run loop,
/// registered for the common modes, drains it: posting signals the source and wakes the loop. The
/// common modes include the event-tracking mode AppKit runs during a live resize or while a menu is
/// open, so posted actions keep running then. A run-loop source is used rather than the main dispatch
/// queue because that queue is serial: while the event loop runs inside a main-queue block, nothing
/// else queued there runs.
/// </para>
/// <para>
/// An action never runs inline, even when posted from the main thread. Actions posted while the queue
/// is being drained run in a later pass. Exceptions are reported to <see cref="CallbackErrors"/>; the
/// remaining actions of the pass still run.
/// </para>
/// </remarks>
internal static unsafe partial class MainThreadQueue
{
    private struct SourceContext
    {
        public nint Version;
        public void* Info;
        public nint Retain;
        public nint Release;
        public nint CopyDescription;
        public nint Equal;
        public nint Hash;
        public nint Schedule;
        public nint Cancel;
        public delegate* unmanaged<void*, void> Perform;
    }

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial nint CFRunLoopSourceCreate(nint allocator, nint order, SourceContext* context);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void CFRunLoopAddSource(nint runLoop, nint source, nint mode);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void CFRunLoopSourceSignal(nint source);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void CFRunLoopWakeUp(nint runLoop);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial nint CFRunLoopGetMain();

    private static readonly Lock s_lock = new();
    private static readonly Queue<Action> s_pending = new();
    private static nint s_source;
    private static nint s_mainRunLoop;

    /// <summary>Queues an action for the main thread. Safe to call from any thread.</summary>
    internal static void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        nint source;
        lock (s_lock)
        {
            if (s_source == 0)
                CreateSource();
            s_pending.Enqueue(action);
            source = s_source;
        }
        CFRunLoopSourceSignal(source);
        CFRunLoopWakeUp(s_mainRunLoop);
    }

    private static void CreateSource()
    {
        SourceContext context = new() { Perform = &Perform };
        nint source = CFRunLoopSourceCreate(0, 0, &context);
        if (source == 0)
            throw new InvalidOperationException("Could not create the main-thread run loop source.");
        s_mainRunLoop = CFRunLoopGetMain();
        CFRunLoopAddSource(s_mainRunLoop, source, LibSystem.PointerSymbol("kCFRunLoopCommonModes"u8));
        s_source = source; // Kept for the life of the process.
    }

    [UnmanagedCallersOnly]
    private static void Perform(void* info)
    {
        // Only what was queued when the pass began runs now; later posts wait for the next pass.
        // Dequeuing one at a time keeps the order intact even if an action runs a nested event
        // loop that drains the queue as well.
        int count;
        lock (s_lock)
            count = s_pending.Count;

        for (int i = 0; i < count; i++)
        {
            Action? action;
            lock (s_lock)
            {
                if (!s_pending.TryDequeue(out action))
                    return;
            }
            try
            {
                action();
            }
            catch (Exception e)
            {
                CallbackErrors.Report(e);
            }
        }
    }
}
