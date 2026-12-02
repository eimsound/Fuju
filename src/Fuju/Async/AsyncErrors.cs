using System.Runtime.ExceptionServices;

namespace Fuju;

/// <summary>
/// The one place exceptions from asynchronous work go when nothing else handles them: an asynchronous
/// event handler that failed, an asynchronous stream that failed, a cancellation callback that threw.
/// </summary>
/// <remarks>
/// <para>
/// A report is queued on the UI thread as a work item of its own and handed there to the application's
/// <see cref="App.OnUnhandledException"/>. Its default rethrows the exception, with its original stack
/// trace, from that work item: the exception leaves the platform callback that ran it, exactly as an
/// exception thrown by a synchronous click handler leaves the pointer callback. On every platform that
/// ends the event loop and makes <see cref="App.Run"/> throw.
/// </para>
/// <para>
/// Without an application (a window opened directly, as in tests) the exception is rethrown from the
/// work item in the same way. Without any UI dispatcher it is rethrown where it is reported: from
/// <see cref="Scope.Dispose"/>, or on the thread that completed the work, which on a thread-pool
/// thread ends the process, as an exception escaping an <c>async void</c> method would.
/// </para>
/// <para>
/// Cancellation is not an error: an <see cref="OperationCanceledException"/> is ignored when the token
/// of the work's own scope or command was cancelled. One thrown for any other reason, a timeout say,
/// is reported.
/// </para>
/// </remarks>
internal static class AsyncErrors
{
    private static readonly SendOrPostCallback s_raise = static e => Raise((Exception)e!);

    /// <summary>The application's handler, while <see cref="App.Run"/> is running.</summary>
    internal static Action<Exception>? Handler;

    /// <summary>Queues an exception for the application's handler on the UI thread. May be called from any thread.</summary>
    internal static void Report(Exception exception)
    {
        if (UIDispatcher.Current is { } dispatcher)
        {
            dispatcher.Post(s_raise, exception, null);
            return;
        }

        // No event loop to leave: throw from here. On a thread-pool thread (a continuation without a
        // UI thread) that ends the process, as an exception escaping an async void method does.
        ExceptionDispatchInfo.Capture(exception).Throw();
    }

    /// <summary>
    /// Reports how a task ended unless it succeeded or was cancelled through <paramref name="token"/>.
    /// The task must have completed.
    /// </summary>
    /// <returns>The exception it ended with, other than such a cancellation; <see langword="null"/> otherwise.</returns>
    internal static Exception? FailureOf(Task task, CancellationToken token)
    {
        if (task.IsCompletedSuccessfully)
            return null;
        if (task.IsCanceled && token.IsCancellationRequested)
            return null;

        try
        {
            task.GetAwaiter().GetResult();
            return null;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception e)
        {
            return e;
        }
    }

    private static void Raise(Exception exception)
    {
        Action<Exception>? handler = Handler;
        if (handler is not null)
            handler(exception);
        else
            ExceptionDispatchInfo.Capture(exception).Throw();
    }
}
