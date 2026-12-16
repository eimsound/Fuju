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
    /// Requests cancellation of the previous action and starts the next one immediately. The previous
    /// action still counts as running until it finishes, but its outcome is ignored.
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
/// that is cancelled by <see cref="Cancel"/> and when that scope is disposed. The command stays busy
/// until the action finishes, including any asynchronous cleanup. An action that takes no token can
/// finish a save even after the button has gone.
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
    /// An already completed task if no execution started. Otherwise the task completes when the action
    /// finishes and is cancelled if the action honoured cancellation or a later execution superseded it.
    /// </returns>
    public Task ExecuteAsync() => Start(Scope.Current);

    /// <summary>Cancels every running execution through its token. Each ends when its action observes that.</summary>
    public void Cancel()
    {
        for (Execution? execution = _first; execution is not null;)
        {
            // Cancellation can complete the action inline and unlink it.
            Execution? next = execution.Next;
            execution.Source.Cancel();
            execution = next;
        }
    }

    /// <summary>Clears <see cref="Error"/>.</summary>
    public void ClearError() => Error = null;

    internal Task Start(Scope? scope)
    {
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

        if (_reentrancy == CommandReentrancy.CancelPrevious && _first is { } previous)
        {
            previous.Superseded = true;
            previous.Source.Cancel();
        }

        var execution = new Execution(this, scope);
        Error = null;
        Running(+1);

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

        public bool Superseded { get; set; }

        public Execution? Next { get; private set; }

        public Execution? Previous { get; private set; }

        public void Completed()
        {
            Task task = Task!;
            CancellationToken token = Source.Token;
            Exception? error = AsyncErrors.FailureOf(task, token);

            Command command = _command;
            if (Previous is not null)
                Previous.Next = Next;
            else
                command._first = Next;
            if (Next is not null)
                Next.Previous = Previous;
            Next = Previous = null;

            Source.Dispose();
            command.Running(-1);
            if (!Superseded && error is not null)
                command.Error = error;

            // Last, because continuations awaiting the execution may run inline.
            if (Superseded || (!task.IsCompletedSuccessfully && error is null))
                Done.TrySetCanceled(token);
            else
                Done.TrySetResult();
        }
    }
}
