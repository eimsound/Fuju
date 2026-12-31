using System.Runtime.InteropServices;
using Fuju.Apple.Interop;

namespace Fuju.Apple.Tests.Support;

/// <summary>
/// Gives tests access to the process's main thread, which AppKit requires.
/// </summary>
/// <remarks>
/// <see cref="Program.Main"/> runs the test platform on a worker thread and keeps the main thread in
/// its CFRunLoop, which services the main dispatch queue. <see cref="Invoke"/> queues work there and
/// waits for it. A test may call <c>ApplePlatform.Run</c> inside that work: the nested AppKit loop runs
/// on the main thread until it is told to quit. Nothing a test opens there is seen (<see cref="Unseen"/>).
/// </remarks>
internal static unsafe partial class MainThread
{
    private static volatile bool s_testsFinished;

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial int CFRunLoopRunInMode(nint mode, double seconds, byte returnAfterSourceHandled);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial nint CFRunLoopGetMain();

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void CFRunLoopWakeUp(nint runLoop);

    /// <summary>Runs <paramref name="tests"/> on a worker thread while the main thread services its run loop.</summary>
    internal static int Run(Func<Task<int>> tests)
    {
        UserDefaultsDomain domain = UserDefaultsDomain.Track();
        Unseen.Install();
        int exitCode = 1;
        Exception? failure = null;
        Thread worker = new(() =>
        {
            try
            {
                exitCode = tests().GetAwaiter().GetResult();
            }
            catch (Exception e)
            {
                failure = e;
            }
            finally
            {
                s_testsFinished = true;
                CFRunLoopWakeUp(CFRunLoopGetMain());
            }
        })
        {
            Name = "Test platform",
        };
        worker.Start();

        nint defaultMode = LibSystem.PointerSymbol("kCFRunLoopDefaultMode"u8);
        while (!s_testsFinished)
            CFRunLoopRunInMode(defaultMode, 0.25, 0);

        worker.Join();
        Unseen.Uninstall(domain);
        if (failure is not null)
            throw new InvalidOperationException("The test platform failed.", failure);
        return exitCode;
    }

    /// <summary>Runs an action on the main thread and waits for it; rethrows what it throws.</summary>
    internal static void Invoke(Action action, TimeSpan timeout)
    {
        if (LibSystem.IsMainThread)
        {
            action();
            return;
        }

        WorkItem item = new(action);
        GCHandle handle = GCHandle.Alloc(item);
        LibSystem.dispatch_async_f(LibSystem.MainQueue, (void*)GCHandle.ToIntPtr(handle), &Execute);
        if (!item.Done.Wait(timeout))
            throw new TimeoutException("The main thread did not finish the work in " + timeout.TotalSeconds.ToString() + " s.");
        handle.Free();
        if (item.Failure is not null)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(item.Failure).Throw();
    }

    [UnmanagedCallersOnly]
    private static void Execute(void* context)
    {
        WorkItem item = (WorkItem)GCHandle.FromIntPtr((nint)context).Target!;
        try
        {
            item.Action();
        }
        catch (Exception e)
        {
            item.Failure = e;
        }
        finally
        {
            item.Done.Set();
        }
    }

    private sealed class WorkItem(Action action)
    {
        public Action Action { get; } = action;

        public ManualResetEventSlim Done { get; } = new();

        public Exception? Failure { get; set; }
    }
}
