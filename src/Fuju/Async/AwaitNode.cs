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
        _state = state;
        _generation = generation;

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
