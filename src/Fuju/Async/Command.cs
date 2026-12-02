namespace Fuju;

/// <summary>What a <see cref="Command"/> does when it is executed while it is already running.</summary>
public enum CommandReentrancy : byte
{
    /// <summary>
    /// The new execution is ignored, and <see cref="Command.CanExecute"/> is false while the command
    /// runs, so a button bound to it is disabled. The default.
    /// </summary>
    Disallow,

    /// <summary>
    /// The running execution is cancelled and abandoned (its outcome is ignored) and the new one starts.
    /// For searches and refreshes, where only the latest request matters.
    /// </summary>
    CancelPrevious,

    /// <summary>Executions run side by side. <see cref="Command.IsRunning"/> is true while any of them runs.</summary>
    Allow,
}

/// <summary>
/// An asynchronous action with tracked state: whether it is running, whether it can run, and how its
/// last execution failed. Bound to a button (<c>Button("Save", Save)</c>), it enables and disables the
/// button by itself.
/// </summary>
/// <remarks>
/// <para>
/// The usual declaration is a lazily created property:
/// <c>public Command Save =&gt; field ??= new(SaveAsync, canExecute: () =&gt; Title.Length &gt; 0);</c>.
/// A command is an ordinary state object and may be shared, so it belongs to no scope itself. Each
/// execution belongs to the scope that started it (the scope of the button that was clicked, or the
/// current scope when <see cref="Execute"/> is called), runs in it on the UI thread and receives a token
/// that is cancelled by <see cref="Cancel"/> and when that scope is disposed. When the scope is disposed
/// the execution is abandoned at once: the command stops running and nothing of the execution runs again.
/// </para>
/// <para>
/// An execution that fails sets <see cref="Error"/>; one that is cancelled through its token does not.
/// Starting an execution clears <see cref="Error"/>. Errors are not reported to
/// <see cref="App.OnUnhandledException"/>: showing <see cref="Error"/> is the command's way of handling them.
/// </para>
/// </remarks>
public sealed class Command : Observable
{
    private static readonly SendOrPostCallback s_completed = static e => ((Execution)e!).Completed();
    private static readonly Action<object?> s_abandon = static e => ((Execution)e!).Abandon();

    private readonly Func<CancellationToken, Task> _execute;
    private readonly Func<bool>? _canExecute;
    private readonly CommandReentrancy _reentrancy;
    private Execution? _first;
    private int _running;

    /// <summary>Creates a command.</summary>
    /// <param name="execute">The action.</param>
    /// <param name="canExecute">A tracked condition for running it; <see langword="null"/> for always.</param>
    /// <param name="reentrancy">What executing it while it runs does.</param>
    public Command(Func<Task> execute, Func<bool>? canExecute = null, CommandReentrancy reentrancy = CommandReentrancy.Disallow)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _execute = _ => execute();
        _canExecute = canExecute;
        _reentrancy = reentrancy;
    }

    /// <summary>Creates a command whose action takes a cancellation token.</summary>
    /// <param name="execute">The action. Its token is cancelled by <see cref="Cancel"/> and when the starting scope is disposed.</param>
    /// <param name="canExecute">A tracked condition for running it; <see langword="null"/> for always.</param>
    /// <param name="reentrancy">What executing it while it runs does.</param>
    public Command(Func<CancellationToken, Task> execute, Func<bool>? canExecute = null, CommandReentrancy reentrancy = CommandReentrancy.Disallow)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _execute = execute;
        _canExecute = canExecute;
        _reentrancy = reentrancy;
    }

    /// <summary>Whether an execution is running. Tracked.</summary>
    public bool IsRunning => Get(ref _running) != 0;

    /// <summary>
    /// Whether executing now would start an execution: the <c>canExecute</c> condition holds and, under
    /// <see cref="CommandReentrancy.Disallow"/>, the command is not running. Tracked.
    /// </summary>
    public bool CanExecute => (_reentrancy != CommandReentrancy.Disallow || !IsRunning) && (_canExecute?.Invoke() ?? true);

    /// <summary>How the last execution failed, or <see langword="null"/>. Tracked.</summary>
    public Exception? Error { get => Get(ref field); private set => Set(ref field, value); }

    /// <summary>What executing the command while it runs does.</summary>
    public CommandReentrancy Reentrancy => _reentrancy;

    /// <summary>Starts an execution in the current scope if <see cref="CanExecute"/> holds; otherwise does nothing.</summary>
    public void Execute() => Start(Scope.Current);

    /// <summary>
    /// Starts an execution in the current scope if <see cref="CanExecute"/> holds, and returns a task
    /// that completes when it ends. The task does not fail: a failure is in <see cref="Error"/>.
    /// </summary>
    /// <returns>
    /// A task that completes when the execution ends; already complete if none started; cancelled if
    /// the execution is abandoned.
    /// </returns>
    public Task ExecuteAsync() => Start(Scope.Current);

    /// <summary>Cancels every running execution through its token. Each ends when its action observes that.</summary>
    public void Cancel()
    {
        for (Execution? execution = _first; execution is not null; execution = execution.Next)
            execution.Source.Cancel();
    }

    /// <summary>Clears <see cref="Error"/>.</summary>
    public void ClearError() => Error = null;

    internal Task Start(Scope? scope)
    {
        if (scope is { IsDisposed: true })
            return Task.CompletedTask;

        // Nothing here is a dependency of a computation that happens to call it.
        Computation? tracking = Computation.Current;
        Computation.Current = null;
        try
        {
            return StartUntracked(scope);
        }
        finally
        {
            Computation.Current = tracking;
        }
    }

    private Task StartUntracked(Scope? scope)
    {
        bool can = _reentrancy == CommandReentrancy.Disallow ? CanExecute : (_canExecute?.Invoke() ?? true);
        if (!can)
            return Task.CompletedTask;

        if (_reentrancy == CommandReentrancy.CancelPrevious)
        {
            while (_first is { } previous)
            {
                previous.Source.Cancel();
                previous.End(error: null, abandoned: true);
            }
        }

        var execution = new Execution(this, scope);
        Error = null;
        Running(+1);
        if (scope is not null)
            execution.ScopeRegistration = scope.CancellationToken.UnsafeRegister(s_abandon, execution);

        Task task = AsyncInvoke.Start(scope, _execute, execution.Source.Token);
        execution.Task = task;
        if (task.IsCompleted)
            execution.Completed();
        else
            UIDispatcher.WhenDone(task, scope, s_completed, execution);
        return execution.Done.Task;
    }

    private void Running(int delta) => Set(ref _running, _running + delta);

    /// <summary>One execution: its token, its task and its place in the list of running executions.</summary>
    private sealed class Execution
    {
        private readonly Command _command;
        private bool _ended;

        public Execution(Command command, Scope? scope)
        {
            _command = command;
            Source = scope is null ? new CancellationTokenSource() : CancellationTokenSource.CreateLinkedTokenSource(scope.CancellationToken);
            Next = command._first;
            if (Next is not null)
                Next.Previous = this;
            command._first = this;
        }

        public CancellationTokenSource Source { get; }

        public TaskCompletionSource Done { get; } = new();

        public Task? Task { get; set; }

        public CancellationTokenRegistration ScopeRegistration { get; set; }

        public Execution? Next { get; private set; }

        public Execution? Previous { get; private set; }

        public void Completed()
        {
            if (_ended)
                return;
            End(AsyncErrors.FailureOf(Task!, Source.Token), abandoned: false);
        }

        /// <summary>The starting scope was disposed: nothing of the execution will run again.</summary>
        /// <remarks>
        /// Cancels first: registrations run in reverse order, so this can run before the scope's token
        /// reaches the linked source, and disposing the source would unlink it uncancelled.
        /// </remarks>
        public void Abandon()
        {
            Source.Cancel();
            End(error: null, abandoned: true);
        }

        public void End(Exception? error, bool abandoned)
        {
            if (_ended)
                return;
            _ended = true;

            Command command = _command;
            if (Previous is not null)
                Previous.Next = Next;
            else
                command._first = Next;
            if (Next is not null)
                Next.Previous = Previous;
            Next = Previous = null;

            ScopeRegistration.Dispose();
            Source.Dispose();
            command.Running(-1);
            if (error is not null)
                command.Error = error;

            // Last, because continuations awaiting the execution may run inline.
            if (abandoned)
                Done.TrySetCanceled();
            else
                Done.TrySetResult();
        }
    }
}
