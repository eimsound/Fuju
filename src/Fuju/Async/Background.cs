namespace Fuju;

/// <summary>
/// Runs work on the thread pool: <c>var result = await Background.Run(() =&gt; Compute(input));</c>.
/// The code after the <c>await</c> is back on the UI thread.
/// </summary>
/// <remarks>
/// <para>
/// Called on the UI thread, the returned task completes there, even if the caller's scope has since
/// been disposed. Choose an overload that takes a token to pass the scope's
/// <see cref="Scope.CancellationToken"/> to the work. Overloads without a token let the work finish
/// independently of the scope. Capture inputs on the UI thread and return the result to it. The worker
/// must not touch UI state.
/// </para>
/// <para>
/// Called on any other thread, it simply runs the work on the thread pool.
/// </para>
/// </remarks>
public static partial class Background
{
    /// <summary>Runs an action on the thread pool.</summary>
    public static Task Run(Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Return(Task.Run(work));
    }

    /// <summary>Runs an action on the thread pool, passing it the current scope's cancellation token.</summary>
    public static Task Run(Action<CancellationToken> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        CancellationToken token = CurrentToken;
        return Return(Task.Run(() => work(token), token));
    }

    /// <summary>Runs a function on the thread pool and returns its result.</summary>
    public static Task<T> Run<T>(Func<T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Return(Task.Run(work));
    }

    /// <summary>Runs a function on the thread pool, passing it the current scope's cancellation token.</summary>
    public static Task<T> Run<T>(Func<CancellationToken, T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        CancellationToken token = CurrentToken;
        return Return(Task.Run(() => work(token), token));
    }

    /// <summary>Runs asynchronous work on the thread pool; its awaits stay on the thread pool.</summary>
    public static Task Run(Func<Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Return(Task.Run(work));
    }

    /// <summary>Runs asynchronous work on the thread pool, passing it the current scope's cancellation token.</summary>
    public static Task Run(Func<CancellationToken, Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        CancellationToken token = CurrentToken;
        return Return(Task.Run(() => work(token), token));
    }

    /// <summary>Runs asynchronous work on the thread pool and returns its result.</summary>
    public static Task<T> Run<T>(Func<Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Return(Task.Run(work));
    }

    /// <summary>Runs asynchronous work on the thread pool, passing it the current scope's cancellation token.</summary>
    public static Task<T> Run<T>(Func<CancellationToken, Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        CancellationToken token = CurrentToken;
        return Return(Task.Run(() => work(token), token));
    }

    private static CancellationToken CurrentToken =>
        UIDispatcher.Current is { IsUIThread: true } && Scope.Current is { } scope
            ? scope.CancellationToken
            : CancellationToken.None;

    // Complete on the UI thread so a caller awaiting in this scope can resume inline in the
    // same work item. RunUntilIdle can then account for the handoff as well as the worker.
    private static Task Return(Task work)
    {
        if (UIDispatcher.Current is not { IsUIThread: true } dispatcher)
            return work;

        if (IsTracked)
            dispatcher.PendingBackground++;
        var completion = new TaskCompletionSource();
        UIDispatcher.WhenDone(work, Scope.Current, Completion.Callback, new Completion(completion, work));
        return completion.Task;
    }

    private sealed class Completion(TaskCompletionSource source, Task task)
    {
        public static readonly SendOrPostCallback Callback = static s => ((Completion)s!).Complete();

        private void Complete()
        {
            if (IsTracked)
                UIDispatcher.Current!.PendingBackground--;
            source.TrySetFromTask(task);
        }
    }

    private static Task<T> Return<T>(Task<T> work)
    {
        if (UIDispatcher.Current is not { IsUIThread: true } dispatcher)
            return work;

        if (IsTracked)
            dispatcher.PendingBackground++;
        var completion = new TaskCompletionSource<T>();
        UIDispatcher.WhenDone(work, Scope.Current, Completion<T>.Callback, new Completion<T>(completion, work));
        return completion.Task;
    }

    private sealed class Completion<T>(TaskCompletionSource<T> source, Task<T> task)
    {
        public static readonly SendOrPostCallback Callback = static s => ((Completion<T>)s!).Complete();

        private void Complete()
        {
            if (IsTracked)
                UIDispatcher.Current!.PendingBackground--;
            source.TrySetFromTask(task);
        }
    }
}
