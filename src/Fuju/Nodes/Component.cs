namespace Fuju;

/// <summary>
/// A stateful piece of interface: state in properties, the subtree in <see cref="Build"/>, inputs as
/// constructor parameters.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Build"/> runs when the component is mounted, not when it is constructed, so constructors
/// never make virtual calls and a component that is never shown never builds. Everything created while
/// it builds belongs to the component's scope and is disposed when it unmounts. A component sizes
/// itself to its content.
/// </para>
/// <para>
/// <see cref="Rebuild"/> re-runs <see cref="Build"/> and replaces the subtree while keeping the
/// instance and therefore its state. Hot Reload uses it.
/// </para>
/// </remarks>
public abstract class Component : Node
{
    private readonly Scope? _owner;
    private Scope? _scope;

    /// <summary>Creates a component, owned by the scope it is created in.</summary>
    protected Component()
    {
        _owner = Scope.Current;
    }

    /// <summary>The scope <see cref="Build"/> ran in, while the component is mounted.</summary>
    internal Scope? ContentScope => _scope;

    /// <summary>Creates the component's subtree. Reads here are not tracked.</summary>
    protected abstract Node Build();

    /// <summary>
    /// A token cancelled when the current mount ends: when the component leaves the window's tree or is rebuilt.
    /// Pass it to work the component starts (<c>await Task.Delay(500, Unmounted)</c>), or register cleanup on it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It is the token of the scope <see cref="Build"/> runs in, which asynchronous handlers created in
    /// <see cref="Build"/> also receive. While the component is not mounted it is already cancelled.
    /// </para>
    /// <para>
    /// An <c>await</c> can resume after the component has unmounted. Capture this token before
    /// awaiting to check that the same mount is still active, even if the instance is mounted again.
    /// Use <c>finally</c> or <c>using</c> for cleanup when the operation ends. Register cleanup that
    /// must happen at unmount with <c>Unmounted.Register(connection.Dispose)</c>.
    /// </para>
    /// </remarks>
    protected CancellationToken Unmounted => _scope?.CancellationToken ?? new CancellationToken(canceled: true);

    /// <summary>Discards the subtree and builds it again, keeping this instance and its state.</summary>
    /// <remarks>
    /// <para>Does nothing while the component is not mounted.</para>
    /// <para>
    /// Only this component's own state is kept. The components inside its subtree are created again by
    /// <see cref="Build"/>, so they start from their initial state. Hot Reload, which calls this after an edit, also
    /// moves each old child component's fields to its replacement; that needs reflection, so it exists only where an
    /// edit can arrive (development builds under a debugger or <c>dotnet watch</c>) and is not part of this method. Use
    /// it in tests to check what an edit keeps of this component, or to replay an entrance.
    /// </para>
    /// </remarks>
    public void Rebuild()
    {
        if (!IsMounted)
            return;
        _scope?.Dispose();
        _scope = null;
        if (Children.Length > 0)
            RemoveChildAt(0);
        BuildContent();
    }

    /// <inheritdoc/>
    protected override void OnMount()
    {
        if (HotReload.IsSupported)
            HotReload.OnComponentMounting(this);
        BuildContent();
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        if (HotReload.IsSupported)
            HotReload.OnComponentUnmounted(this);
        _scope?.Dispose();
        _scope = null;

        // The content is already unmounted; dropping it means a later mount builds afresh.
        DropChildren();
    }

    /// <summary>
    /// Builds the subtree without mounting, for reading its content while it is not shown (a lazy list's item copied out
    /// of view). The subtree's scope is owned by the scope the component was created in and ends with it.
    /// </summary>
    internal void BuildDetached()
    {
        if (!IsMounted && Children.Length == 0)
            BuildContent();
    }

    private void BuildContent()
    {
        var scope = new Scope(_owner ?? Host?.RootScope, this);
        _scope = scope;
        Node content;
        Scope.Activation activation = scope.Enter();
        try
        {
            content = Build() ?? throw new InvalidOperationException(GetType().Name + ".Build returned null.");
        }
        finally
        {
            Scope.Exit(activation);
        }

        AddChild(content);
    }
}
