namespace Fuju;

/// <summary>
/// Shows the state of a <see cref="Resource{T}"/> as UI structure: one subtree while it loads, one when
/// it failed, one for its value. Created with <c>UI.Await</c>.
/// </summary>
/// <remarks>
/// <para>
/// Like <c>Show</c>, each subtree is built in a scope of its own when its state begins and destroyed
/// with that scope, and everything in it, when the state ends; a new value is a new state, so the
/// content is rebuilt from it. Only the resource's state is tracked. The node is transparent to layout.
/// </para>
/// <para>
/// A resource the node created itself belongs to the scope the node was created in, so removing the
/// node's owner cancels the load.
/// </para>
/// <para>
/// Loading again shows the loading subtree in the content's place. With <see cref="KeepsContentWhileReloading"/> the
/// content stays until the next result.
/// </para>
/// </remarks>
/// <typeparam name="T">The type of the data.</typeparam>
public sealed class AwaitNode<T> : Node
{
    private const int Loading = 0;
    private const int Failed = 1;
    private const int Loaded = 2;
    private const int Empty = 3;

    private readonly Func<Node>? _loading;
    private readonly Func<Exception, Node>? _error;
    private readonly Func<T, Node> _content;
    private readonly Scope? _owner;
    private Scope? _branch;
    private int _state = -1;
    private int _generation = -1;
    private T? _shown;

    internal AwaitNode(Resource<T> resource, Func<Node>? loading, Func<Exception, Node>? error, Func<T, Node> content)
    {
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(content);
        Resource = resource;
        _loading = loading;
        _error = error;
        _content = content;
        _owner = Scope.Current;
        MarkAsFragment();
        new StateWatcher(this).Run();
    }

    /// <summary>The resource whose state the node shows.</summary>
    public Resource<T> Resource { get; }

    /// <summary>
    /// Whether the content stays while the resource loads again, instead of giving way to the loading subtree: a list that
    /// refreshes keeps its scroll position and focus until the new value comes, and beyond if the value is equal to the
    /// one shown. Another value rebuilds the content from it, and a failure shows the error subtree. The first load, and
    /// one after a failure, show the loading subtree. Off by default. Set with <c>.KeepContentWhileReloading()</c>.
    /// </summary>
    /// <remarks>To show that a reload is in progress, read the resource's <see cref="Resource{T}.IsLoading"/>.</remarks>
    public bool KeepsContentWhileReloading { get; set; }

    private void Update()
    {
        Resource<T> resource = Resource;
        int generation = resource.Generation;
        int state = resource.IsLoading ? Loading
            : resource.Error is not null ? Failed
            : resource.HasValue ? Loaded
            : Empty;

        // Loading looks the same whichever load it is; a result is new whenever a load completed.
        if (state == _state && (state is Loading or Empty || generation == _generation))
            return;
        if (KeepsContentWhileReloading && _state == Loaded)
        {
            if (state == Loading)
                return;
            if (state == Loaded && EqualityComparer<T?>.Default.Equals(resource.Value, _shown))
            {
                _generation = generation;
                return;
            }
        }

        _state = state;
        _generation = generation;
        _shown = state == Loaded ? resource.Value : default;

        _branch?.Dispose();
        _branch = null;
        if (Children.Length > 0)
            RemoveChildAt(0);

        Func<Node>? factory = state switch
        {
            Loading => _loading,
            Failed when _error is not null => () => _error(resource.Error!),
            Loaded => () => _content(resource.Value!),
            _ => null,
        };
        if (factory is null)
            return;

        var branch = new Scope(_owner ?? Host?.RootScope, this);
        _branch = branch;
        AddChild(branch.Run(factory));
    }

    private sealed class StateWatcher(AwaitNode<T> node) : Computation
    {
        private protected override void Execute() => node.Update();
    }
}

public static partial class Modifiers
{
    /// <summary>
    /// Keeps an <c>Await</c>'s content shown while its data loads again; see
    /// <see cref="AwaitNode{T}.KeepsContentWhileReloading"/>.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="keep">Whether to keep it.</param>
    /// <example><c>Await(messages, Spinner, Failure, list =&gt; MessageList(list)).KeepContentWhileReloading()</c></example>
    public static AwaitNode<T> KeepContentWhileReloading<T>(this AwaitNode<T> node, bool keep = true)
    {
        ArgumentNullException.ThrowIfNull(node);
        node.KeepsContentWhileReloading = keep;
        return node;
    }
}
