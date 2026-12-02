namespace Fuju;

/// <summary>Calls asynchronous application code in a scope.</summary>
internal static class AsyncInvoke
{
    /// <summary>
    /// Calls <paramref name="body"/> with <paramref name="scope"/> current, so that its awaits resume in
    /// that scope, and with no computation tracking its reads. A synchronous exception becomes a faulted task.
    /// </summary>
    internal static Task Start(Scope? scope, Func<CancellationToken, Task> body, CancellationToken token)
    {
        Scope.Activation activation = scope is null ? Scope.EnterNone() : scope.Enter();
        try
        {
            return body(token) ?? Task.CompletedTask;
        }
        catch (Exception e)
        {
            return Task.FromException(e);
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    /// <inheritdoc cref="Start(Scope?, Func{CancellationToken, Task}, CancellationToken)"/>
    internal static Task<T> Start<T>(Scope? scope, Func<CancellationToken, Task<T>> body, CancellationToken token)
    {
        Scope.Activation activation = scope is null ? Scope.EnterNone() : scope.Enter();
        try
        {
            return body(token) ?? throw new InvalidOperationException("An asynchronous function returned null instead of a task.");
        }
        catch (Exception e)
        {
            return Task.FromException<T>(e);
        }
        finally
        {
            Scope.Exit(activation);
        }
    }
}
