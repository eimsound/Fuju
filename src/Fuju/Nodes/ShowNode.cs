namespace Fuju;

/// <summary>
/// Creates a subtree while a condition holds and destroys it when the condition stops holding.
/// Created with <c>UI.Show</c>.
/// </summary>
/// <remarks>
/// Only the condition is tracked. A branch is built in a scope of its own, which is disposed with
/// everything in it when the branch goes, so a destroyed branch leaves no subscriptions behind.
/// The node itself is transparent to layout: its content is laid out as a child of its parent.
/// A branch whose root has an exit animation (<c>.Exit(...)</c>) stays while it plays, beside the branch that
/// replaced it, and is removed when it ends; its scope is disposed at once. If the condition flips back while it
/// plays, the branch is built again in its place and starts from where the exit had got to, so the exit appears to
/// reverse; the rebuilt branch is new, as a branch always is when it is shown.
/// </remarks>
public sealed class ShowNode : Node
{
    private readonly Func<bool> _when;
    private readonly Func<Node> _then;
    private readonly Func<Node>? _otherwise;
    private readonly Scope? _owner;
    private Scope? _branch;
    private Node? _current;
    private Node? _exitingThen;
    private Node? _exitingOtherwise;
    private Action<Node>? _exited;
    private int _state = -1;

    internal ShowNode(Func<bool> when, Func<Node> then, Func<Node>? otherwise)
    {
        ArgumentNullException.ThrowIfNull(when);
        ArgumentNullException.ThrowIfNull(then);
        _when = when;
        _then = then;
        _otherwise = otherwise;
        _owner = Scope.Current;
        MarkAsFragment();
        new Condition(this).Run();
    }

    /// <summary>Whether the condition held at the last evaluation.</summary>
    public bool IsShowing => _state == 1;

    private void Update()
    {
        bool value = _when();
        int state = value ? 1 : 0;
        if (state == _state)
            return;
        _state = state;

        _branch?.Dispose();
        _branch = null;
        if (_current is { } old)
        {
            _current = null;
            if (!old.TryBeginExit(_exited ??= OnExited))
                RemoveChildAt(IndexOfChild(old));
            else if (value)
                _exitingOtherwise = old;
            else
                _exitingThen = old;
        }

        // The branch now shown may still be exiting from the last time it went: the new one takes its place.
        Node? twin = value ? _exitingThen : _exitingOtherwise;
        if (value)
            _exitingThen = null;
        else
            _exitingOtherwise = null;

        Func<Node>? factory = value ? _then : _otherwise;
        if (factory is null)
            return;

        var branch = new Scope(_owner ?? Host?.RootScope, this);
        _branch = branch;
        Node node = branch.Run(factory);
        int at = twin is null ? -1 : IndexOfChild(twin);
        if (at >= 0)
        {
            node.ContinueFrom(twin!);
            RemoveChildAt(at);
            InsertChild(at, node);
        }
        else
        {
            AddChild(node);
        }

        _current = node;
    }

    private void OnExited(Node node)
    {
        if (node == _exitingThen)
            _exitingThen = null;
        else if (node == _exitingOtherwise)
            _exitingOtherwise = null;
        int index = IndexOfChild(node);
        if (index >= 0)
            RemoveChildAt(index);
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        // Unmounting ended any exit in progress; an exiting branch must not come back if this node is mounted again.
        _exitingThen = _exitingOtherwise = null;
        for (int i = Children.Length - 1; i >= 0; i--)
        {
            if (Children[i] != _current)
                RemoveChildAt(i);
        }
    }

    private sealed class Condition(ShowNode node) : Computation
    {
        private protected override void Execute() => node.Update();
    }
}
