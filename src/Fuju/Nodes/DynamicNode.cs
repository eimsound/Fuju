namespace Fuju;

/// <summary>
/// Runs a block of ordinary code (<c>if</c>/<c>else</c>, <c>switch</c>) that returns a subtree, and runs it again,
/// replacing the subtree, whenever state the block read changes. Created with <c>UI.Dynamic</c>.
/// </summary>
/// <remarks>
/// <para>
/// The whole block is tracked: every state it reads itself, in conditions and in arguments alike. Reads made later
/// by the nodes it created (their bindings, a component's <c>Build</c>, a nested <c>Show</c>, <c>For</c> or
/// <c>Dynamic</c>) are theirs, not the block's. A block that reads no state runs once.
/// </para>
/// <para>
/// Each run builds in a scope of its own. When the block runs again, the subtree it returned before is destroyed
/// and the new one created, and the previous run's scope is disposed with everything in it, so nothing it created
/// keeps a subscription. This happens even when the block takes the same branch as before: unlike
/// <see cref="ShowNode"/>, which tracks only its condition and rebuilds only when it flips, a <c>Dynamic</c> block
/// that reads <c>Count</c> rebuilds on every change of <c>Count</c>, and focus, scroll position, text being edited,
/// component state and running animations inside the subtree are lost each time. Use it for coarse state such as
/// the current page, and <see cref="ShowNode"/> for fine-grained conditions. Returning <see langword="null"/> shows
/// nothing.
/// </para>
/// <para>
/// If a run returns the very instance the previous run returned, it is kept and nothing is rebuilt; what the new
/// run created is disposed. To switch between expensive subtrees without rebuilding them, create them outside the
/// block (in <c>Build</c>, say) and return them from its branches: such a node belongs to the scope it was created
/// in, not to a run, so it survives being switched away from and can be returned again later. While it is not shown
/// its bindings keep running; a component returned this way keeps its instance and its state, but builds its subtree
/// again each time it is shown, as every component does when it is mounted again. A node created <i>inside</i> the
/// block belongs to that run and dies with it: caching one there and returning it from a later run, after another
/// node was shown in between, would show a node whose bindings no longer run, so that run throws
/// <see cref="InvalidOperationException"/> instead and the previous content stays.
/// </para>
/// <para>
/// The node itself is transparent to layout, painting and hit testing: its content is laid out as a child of its
/// parent. A subtree whose root has an exit animation (<c>.Exit(...)</c>) stays while it plays, beside the subtree
/// that replaced it, and is removed when it ends; its scope is disposed at once. Each run that replaces a subtree
/// starts one such exit, so rapid runs can leave several exiting subtrees, each removed when its own exit ends. If a
/// run returns a node that is still exiting, it stays where it is and its exit reverses from where it has got to.
/// </para>
/// <para>
/// If the block throws, what the failed run created is disposed, the previous subtree stays as it was and the
/// exception propagates from the flush, as one from any computation does. What the block read before throwing is
/// still tracked, so a change to it runs the block again. If the first run throws, the exception propagates from
/// <c>UI.Dynamic</c> and the block is disposed.
/// </para>
/// </remarks>
public sealed class DynamicNode : Node
{
    private readonly Func<Node?> _content;
    private readonly Scope? _owner;
    private Scope? _scope;
    private Scope? _spareScope;
    private Node? _current;
    private Action<Node>? _exited;

    internal DynamicNode(Func<Node?> content)
    {
        ArgumentNullException.ThrowIfNull(content);
        _content = content;
        _owner = Scope.Current;
        MarkAsFragment();
        var block = new Block(this);
        try
        {
            block.Run();
        }
        catch
        {
            // The node is never returned, so nothing may keep running it.
            block.Dispose();
            throw;
        }
    }

    /// <summary>The node the block returned on its last successful run, or <see langword="null"/>.</summary>
    public Node? Content => _current;

    /// <summary>Runs of the block so far, including failed ones; for tests and diagnostics.</summary>
    internal int Runs { get; private set; }

    private void Update()
    {
        Runs++;

        // Tracked: the block itself, with a clean scope current so that what it creates belongs to this run.
        Scope scope = AcquireScope(_owner ?? Host?.RootScope);
        Scope? outer = Scope.Current;
        Node? node;
        Scope.Current = scope;
        DynamicBlocksRunning++;
        try
        {
            node = _content();
        }
        catch
        {
            DynamicBlocksRunning--;
            Scope.Current = outer;
            scope.Dispose();
            throw;
        }

        DynamicBlocksRunning--;
        Scope.Current = outer;

        // Untracked: replacing the subtree must not make the block depend on what mounting it reads.
        Computation? tracking = Computation.Current;
        Computation.Current = null;
        try
        {
            Replace(node, scope);
        }
        finally
        {
            Computation.Current = tracking;
        }
    }

    private void Replace(Node? node, Scope scope)
    {
        if (ReferenceEquals(node, _current))
        {
            // The same instance again (or nothing again): keep it, and the scope it was first returned in.
            ReleaseScope(scope);
            return;
        }

        if (node is not null && node.OutlivedItsBlockRun)
        {
            scope.Dispose();
            throw new InvalidOperationException(
                "A Dynamic block returned a node it created in an earlier run, which has ended: that run's bindings, " +
                "handlers and components inside the node were disposed with it, so it would no longer follow state. " +
                "Create a node that more than one run returns outside the block (in Build), or create it afresh in each run.");
        }

        if (node is not null && node.Parent is { } parent && (parent != this || !node.IsExiting))
        {
            scope.Dispose();
            throw new InvalidOperationException("A Dynamic block returned a node that is already in the tree elsewhere.");
        }

        _scope?.Dispose();
        _scope = null;
        if (_current is { } old)
        {
            _current = null;
            old.EndBlockRun();
            if (!old.TryBeginExit(_exited ??= OnExited))
                RemoveChildAt(IndexOfChild(old));
        }

        if (node is null)
        {
            ReleaseScope(scope);
            return;
        }

        // A node still exiting from an earlier run stays where it is and reverses its exit.
        _scope = scope;
        if (node.Parent == this)
            node.CancelExit();
        else
            AddChild(node);
        _current = node;
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        if (_spareScope is not null && !ReferenceEquals(_spareScope.Parent, _owner))
        {
            _spareScope.Dispose();
            _spareScope = null;
        }

        // Unmounting ended any exit in progress; an exiting subtree must not come back if this node is mounted again.
        for (int i = Children.Length - 1; i >= 0; i--)
        {
            if (Children[i] != _current)
                RemoveChildAt(i);
        }
    }

    private Scope AcquireScope(Scope? targetParent)
    {
        if (_spareScope is { IsDisposed: false } spare &&
            ReferenceEquals(spare.Parent, targetParent) &&
            ReferenceEquals(spare.Anchor, this) &&
            ReferenceEquals(spare.Host, targetParent?.Host))
        {
            _spareScope = null;
            return spare;
        }

        if (_spareScope is { } stale)
        {
            _spareScope = null;
            stale.Dispose();
        }

        return new Scope(targetParent, this);
    }

    private void ReleaseScope(Scope scope)
    {
        if (scope.IsEmpty && _spareScope is null && ReferenceEquals(scope.Anchor, this))
        {
            _spareScope = scope;
            return;
        }

        scope.Dispose();
    }

    private void OnExited(Node node)
    {
        int index = IndexOfChild(node);
        if (index >= 0)
            RemoveChildAt(index);
    }

    private sealed class Block(DynamicNode node) : Computation
    {
        private protected override void Execute() => node.Update();
    }
}
