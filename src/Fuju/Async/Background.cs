namespace Fuju;

/// <summary>
/// Runs work on the thread pool: <c>var result = await Background.Run(() =&gt; Compute(input));</c>.
/// The code after the <c>await</c> is back on the UI thread.
/// </summary>
/// <remarks>
/// <para>
/// Called on the UI thread, every overload ties the work to the current scope: the token passed to
/// the work is the scope's <see cref="Scope.CancellationToken"/>, and the returned task completes on
/// the UI thread, in that scope. If the scope is disposed first, the task never completes and nothing
/// that awaits it in that scope runs again. The work itself must not touch state; it receives its
/// inputs as captured values and hands its output back as the result.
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
        return Run(_ => work());
    }

    /// <summary>Runs an action on the thread pool, passing it the current scope's cancellation token.</summary>
    public static Task Run(Action<CancellationToken> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        CancellationToken token = TokenOf(out Scope? scope, out bool ui);
        Task task = Task.Run(() => work(token), token);
        return ui ? Return(task, scope) : task;
    }

    /// <summary>Runs a function on the thread pool and returns its result.</summary>
    public static Task<T> Run<T>(Func<T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Run(_ => work());
    }

    /// <summary>Runs a function on the thread pool, passing it the current scope's cancellation token.</summary>
    public static Task<T> Run<T>(Func<CancellationToken, T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        CancellationToken token = TokenOf(out Scope? scope, out bool ui);
        Task<T> task = Task.Run(() => work(token), token);
        return ui ? Return(task, scope) : task;
    }

    /// <summary>Runs asynchronous work on the thread pool; its awaits stay on the thread pool.</summary>
    public static Task Run(Func<Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Run(_ => work());
    }

    /// <summary>Runs asynchronous work on the thread pool, passing it the current scope's cancellation token.</summary>
    public static Task Run(Func<CancellationToken, Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        CancellationToken token = TokenOf(out Scope? scope, out bool ui);
        Task task = Task.Run(() => work(token), token);
        return ui ? Return(task, scope) : task;
    }

    /// <summary>Runs asynchronous work on the thread pool and returns its result.</summary>
    public static Task<T> Run<T>(Func<Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Run(_ => work());
    }

    /// <summary>Runs asynchronous work on the thread pool, passing it the current scope's cancellation token.</summary>
    public static Task<T> Run<T>(Func<CancellationToken, Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        CancellationToken token = TokenOf(out Scope? scope, out bool ui);
        Task<T> task = Task.Run(() => work(token), token);
        return ui ? Return(task, scope) : task;
    }

    private static CancellationToken TokenOf(out Scope? scope, out bool ui)
    {
        UIDispatcher? dispatcher = UIDispatcher.Current;
        ui = dispatcher is not null && dispatcher.IsUIThread;
        scope = ui ? Scope.Current : null;
        return scope?.CancellationToken ?? CancellationToken.None;
    }

    // The returned task is completed on the UI thread, in the scope, so that a continuation awaiting it
    // there runs inline in the same work item, and never once the scope is gone.
    private static Task Return(Task work, Scope? scope)
    {
        var completion = new TaskCompletionSource();
        UIDispatcher.WhenDone(work, scope, Completion.Callback, new Completion(completion, work));
        if (IsTracked)
            Track(completion.Task, scope);
        return completion.Task;
    }

    private sealed class Completion(TaskCompletionSource source, Task task)
    {
        public static readonly SendOrPostCallback Callback = static s => ((Completion)s!).Complete();

        private void Complete() => source.TrySetFromTask(task);
    }

    private static Task<T> Return<T>(Task<T> work, Scope? scope)
    {
        var completion = new TaskCompletionSource<T>();
        UIDispatcher.WhenDone(work, scope, Completion<T>.Callback, new Completion<T>(completion, work));
        if (IsTracked)
            Track(completion.Task, scope);
        return completion.Task;
    }

    private sealed class Completion<T>(TaskCompletionSource<T> source, Task<T> task)
    {
        public static readonly SendOrPostCallback Callback = static s => ((Completion<T>)s!).Complete();

        private void Complete() => source.TrySetFromTask(task);
    }
}
