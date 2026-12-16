namespace Fuju;

/// <summary>
/// Behaviours that start asynchronous work: <c>.Clickable(async () =&gt; ...)</c> and <c>.Clickable(command)</c>.
/// </summary>
/// <remarks>
/// These are overloads of <see cref="Modifiers.Clickable{T}(T, Action)"/> and are found together with
/// it. An asynchronous lambda picks them over the synchronous one, so <c>async void</c> handlers never
/// arise. The work belongs to the scope the node is built in.
/// </remarks>
public static class AsyncModifiers
{
    /// <summary>
    /// Starts an asynchronous handler when the node is clicked. While it runs the node is disabled, so
    /// it cannot be re-entered; failures go to <see cref="App.OnUnhandledException"/>.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="onClick">The handler; its awaits resume on the UI thread in the node's scope.</param>
    public static T Clickable<T>(this T node, Func<Task> onClick)
        where T : Node
    {
        AsyncHandler.Attach(node, onClick);
        return node;
    }

    /// <summary>
    /// Starts an asynchronous handler when the node is clicked, passing it a token that is cancelled when
    /// the node's scope is disposed. While it runs the node is disabled, so it cannot be re-entered;
    /// failures go to <see cref="App.OnUnhandledException"/>.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="onClick">The handler; its awaits resume on the UI thread in the node's scope.</param>
    public static T Clickable<T>(this T node, Func<CancellationToken, Task> onClick)
        where T : Node
    {
        AsyncHandler.Attach(node, onClick);
        return node;
    }

    /// <summary>
    /// Executes a command when the node is clicked, in the node's scope, and binds whether the node is
    /// enabled to <see cref="Command.CanExecute"/>.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="command">The command.</param>
    public static T Clickable<T>(this T node, Command command)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(command);
        Scope? scope = Scope.Current;
        // A statement lambda, so that this is the synchronous overload: the command keeps its own state.
        node.Clickable(() =>
        {
            if (scope is not { IsDisposed: true })
                command.Start(scope);
        });
        return node.Enabled(() => command.CanExecute);
    }
}
