namespace Fuju;

/// <summary>Factory functions for asynchronous work: <c>Await</c>.</summary>
public static partial class UI
{
    /// <summary>
    /// Shows a tracked asynchronous loader's progress as structure: <paramref name="loading"/> while it
    /// runs, <paramref name="error"/> if it failed, <paramref name="content"/> with its result.
    /// </summary>
    /// <param name="loader">
    /// Loads the data, for example <c>ct =&gt; api.GetUserAsync(UserId, ct)</c>. What it reads before its
    /// first <c>await</c> is tracked; a change starts a new load and cancels the running one.
    /// </param>
    /// <param name="loading">Creates the subtree shown while loading, or <see langword="null"/> for none.</param>
    /// <param name="error">Creates the subtree shown for a failure, or <see langword="null"/> for none.</param>
    /// <param name="content">Creates the subtree for a loaded value; called once per load.</param>
    public static AwaitNode<T> Await<T>(
        Func<CancellationToken, Task<T>> loader,
        Func<Node>? loading,
        Func<Exception, Node>? error,
        Func<T, Node> content) =>
        new(Resource.Create(loader), loading, error, content);

    /// <summary>
    /// Shows the loading of data for a tracked source value as structure: <paramref name="loading"/>
    /// while it runs, <paramref name="error"/> if it failed, <paramref name="content"/> with its result.
    /// </summary>
    /// <param name="source">The tracked input, for example <c>() =&gt; UserId</c>.</param>
    /// <param name="load">Loads the data for a source value; a change of value cancels the running load.</param>
    /// <param name="loading">Creates the subtree shown while loading, or <see langword="null"/> for none.</param>
    /// <param name="error">Creates the subtree shown for a failure, or <see langword="null"/> for none.</param>
    /// <param name="content">Creates the subtree for a loaded value; called once per load.</param>
    public static AwaitNode<T> Await<TSource, T>(
        Func<TSource> source,
        Func<TSource, CancellationToken, Task<T>> load,
        Func<Node>? loading,
        Func<Exception, Node>? error,
        Func<T, Node> content) =>
        new(Resource.Create(source, load), loading, error, content);

    /// <summary>
    /// Shows an existing resource's state as structure: <paramref name="loading"/> while it loads,
    /// <paramref name="error"/> if it failed, <paramref name="content"/> with its value.
    /// </summary>
    /// <param name="resource">The resource, which keeps belonging to the scope it was created in.</param>
    /// <param name="loading">Creates the subtree shown while loading, or <see langword="null"/> for none.</param>
    /// <param name="error">Creates the subtree shown for a failure, or <see langword="null"/> for none.</param>
    /// <param name="content">Creates the subtree for a loaded value; called once per load.</param>
    public static AwaitNode<T> Await<T>(
        Resource<T> resource,
        Func<Node>? loading,
        Func<Exception, Node>? error,
        Func<T, Node> content) =>
        new(resource, loading, error, content);
}
