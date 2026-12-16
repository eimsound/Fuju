namespace Fuju;

/// <summary>
/// An asynchronous click handler attached to a node: <c>.Clickable(async () =&gt; ...)</c> and
/// <c>Button("Save", async () =&gt; ...)</c>.
/// </summary>
/// <remarks>
/// <para>
/// A click starts the handler in the scope the node was built in, so its awaits resume there, and passes
/// it that scope's cancellation token. While the task runs the node is disabled (it shows its
/// <c>Disabled</c> style and ignores clicks) and a click that arrives anyway is ignored, so the handler
/// is never re-entered. When the task ends the node is enabled again if the click disabled it. The
/// handler owns <see cref="Node.IsEnabled"/> while it runs; a control that must also be disabled for
/// other reasons is better bound to a <see cref="Command"/>, whose <c>canExecute</c> combines both.
/// </para>
/// <para>
/// A failure goes to <see cref="App.OnUnhandledException"/>; cancellation through the scope's token is
/// not a failure. A handler can finish and report failures after its node has gone.
/// </para>
/// </remarks>
internal sealed class AsyncHandler
{
    private static readonly SendOrPostCallback s_finish = static h => ((AsyncHandler)h!).Finish();

    private readonly Node _node;
    private readonly Func<CancellationToken, Task> _handler;
    private readonly Scope? _scope;
    private Task? _task;
    private CancellationToken _token;
    private bool _disabledNode;

    private AsyncHandler(Node node, Func<CancellationToken, Task> handler)
    {
        _node = node;
        _handler = handler;
        _scope = Scope.Current;
        Click = OnClick;
    }

    /// <summary>The action stored as the node's click handler.</summary>
    internal Action Click { get; }

    /// <summary>Whether a task started by a click is still running.</summary>
    internal bool IsRunning => _task is not null;

    /// <summary>Attaches a handler to a node, replacing any click handler it had.</summary>
    internal static void Attach(Node node, Func<CancellationToken, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        node.Interaction.Click = new AsyncHandler(node, handler).Click;
    }

    /// <summary>Attaches a handler that takes no token.</summary>
    internal static void Attach(Node node, Func<Task> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Attach(node, _ => handler());
    }

    private void OnClick()
    {
        Scope? scope = _scope;
        if (_task is not null || scope is { IsDisposed: true })
            return;

        if (_node.IsEnabled)
        {
            _node.IsEnabled = false;
            _disabledNode = true;
        }

        _token = scope?.CancellationToken ?? CancellationToken.None;
        Task task = AsyncInvoke.Start(scope, _handler, _token);
        _task = task;
        if (task.IsCompleted)
            Finish();
        else
            UIDispatcher.WhenDone(task, scope, s_finish, this);
    }

    private void Finish()
    {
        Task task = _task!;
        _task = null;
        if (_disabledNode)
        {
            _disabledNode = false;
            if (_scope is not { IsDisposed: true })
                _node.IsEnabled = true;
        }

        if (AsyncErrors.FailureOf(task, _token) is { } failure)
            AsyncErrors.Report(failure);
    }
}
