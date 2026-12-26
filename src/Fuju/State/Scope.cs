namespace Fuju;

/// <summary>
/// An ownership scope for computations: a component, a <c>Show</c> branch and a <c>For</c> item
/// each have one. Disposing a scope disposes every computation created in it and every scope nested
/// in it, which removes all their subscriptions.
/// </summary>
/// <remarks>
/// <para>
/// Computations and child scopes are kept on intrusive linked lists, so creating and disposing
/// them costs O(1) each regardless of how many siblings they have.
/// </para>
/// <para>
/// Asynchronous work belongs to a scope too. While a scope is current on the UI thread of a running
/// application, its own synchronization context is installed, so an <c>await</c> in code that runs in
/// the scope (a build, a binding, an effect, an event handler, a continuation) resumes on the UI thread
/// in the same scope. Disposing the scope cancels its <see cref="CancellationToken"/>. Pending methods
/// can still finish, but this scope no longer accepts computations or child scopes.
/// </para>
/// </remarks>
public sealed class Scope : IDisposable
{
    // Ambient scope belongs to the UI thread; keep it invisible to worker threads.
    [ThreadStatic]
    private static Scope? s_current;

    // Set while a UI dispatcher is installed: changing the current scope then also changes the
    // thread's synchronization context, to the scope's own or, outside any scope, to s_outer.
    private static bool s_contexts;
    private static SynchronizationContext? s_outer;

    private Scope? _parent;
    private Scope? _firstChild;
    private Scope? _prevSibling;
    private Scope? _nextSibling;
    private Computation? _firstComputation;
    private CancellationTokenSource? _cancellation;
    private ScopeContext? _context;
    private bool _disposed;

    /// <summary>The window whose frames this scope's computations request; inherited from the parent.</summary>
    internal WindowHost? Host;

    /// <summary>
    /// The node this scope's code runs at: the component, <c>Show</c>, <c>For</c>, <c>Dynamic</c> or <c>List</c>
    /// that created it, or the parent's. <see cref="ContextKey{T}.Get()"/> starts its walk here.
    /// </summary>
    internal Node? Anchor;

    /// <summary>Creates a scope nested in the current scope, if there is one.</summary>
    public Scope()
        : this(Current)
    {
    }

    /// <summary>Creates a scope nested in another one.</summary>
    /// <param name="parent">The scope that owns the new one, or <see langword="null"/> for a root scope.</param>
    public Scope(Scope? parent)
        : this(parent, null)
    {
    }

    /// <summary>Creates a scope nested in another one whose code runs at a node of the tree.</summary>
    /// <param name="parent">The scope that owns the new one, or <see langword="null"/> for a root scope.</param>
    /// <param name="anchor">The node the scope's code runs at, or <see langword="null"/> to take the parent's.</param>
    public Scope(Scope? parent, Node? anchor)
    {
        Anchor = anchor ?? parent?.Anchor;
        if (parent is null || parent._disposed)
        {
            _disposed = parent is not null;
            return;
        }

        _parent = parent;
        Host = parent.Host;
        _nextSibling = parent._firstChild;
        if (_nextSibling is not null)
            _nextSibling._prevSibling = this;
        parent._firstChild = this;
    }

    /// <summary>The scope of the running code, or <see langword="null"/> outside any scope. After an
    /// <c>await</c> it can be disposed, with its token cancelled.</summary>
    public static Scope? CurrentScope => s_current;

    /// <summary>The scope this one is nested in, or <see langword="null"/> for a root scope or a disposed one.</summary>
    internal Scope? Parent => _parent;

    /// <summary>Whether the scope has been disposed.</summary>
    public bool IsDisposed => _disposed;

    /// <summary>
    /// Whether nothing lives in this scope (no child scopes, computations, or cancellation token),
    /// so it can be reused without disposing.
    /// </summary>
    internal bool IsEmpty => !_disposed && _firstChild is null && _firstComputation is null && _cancellation is null;

    /// <summary>
    /// A token that is cancelled when the scope is disposed: when its component unmounts, its
    /// <c>Show</c> branch goes or its <c>For</c> item is removed. Read it on the UI thread.
    /// </summary>
    /// <remarks>
    /// Callbacks registered on the token run synchronously on the UI thread while the scope is being
    /// disposed. A disposed scope returns a token that is already cancelled.
    /// </remarks>
    public CancellationToken CancellationToken =>
        _disposed ? new CancellationToken(canceled: true) : (_cancellation ??= new CancellationTokenSource()).Token;

    /// <summary>
    /// The scope of the code running now, which new computations and child scopes are created in; null outside any. Setting
    /// it on the UI thread while a UI dispatcher is installed also installs the scope's synchronization context.
    /// </summary>
    public static Scope? Current
    {
        get => s_current;
        internal set
        {
            if (s_contexts && !ReferenceEquals(s_current, value))
                SynchronizationContext.SetSynchronizationContext(value is null ? s_outer : value.Context);
            s_current = value;
        }
    }

    /// <summary>The synchronization context of code running in this scope; created on first use.</summary>
    internal ScopeContext Context => _context ??= new ScopeContext(this, UIDispatcher.Current!);

    /// <summary>The original window of a continuation after its subtree has gone, while still open.</summary>
    internal WindowHost? ContinuationWindow => _context?.WindowRoot?.Host is { IsClosed: false } window ? window : null;

    /// <summary>Called when a UI dispatcher is installed, on the UI thread.</summary>
    /// <param name="outer">The synchronization context of code outside any scope.</param>
    internal static void UseContexts(SynchronizationContext? outer)
    {
        s_outer = outer;
        s_contexts = true;
    }

    /// <summary>Called when the UI dispatcher is uninstalled.</summary>
    internal static void StopUsingContexts()
    {
        s_contexts = false;
        s_outer = null;
    }

    /// <summary>
    /// Runs code with this as the current scope and with no computation tracking reads, so that
    /// building a subtree inside a computation does not make the computation depend on what the
    /// build reads.
    /// </summary>
    public T Run<T>(Func<T> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        Scope? previousScope = Current;
        Computation? previousComputation = Computation.Current;
        Current = this;
        Computation.Current = null;
        try
        {
            return body();
        }
        finally
        {
            Current = previousScope;
            Computation.Current = previousComputation;
        }
    }

    /// <inheritdoc cref="Run{T}(Func{T})"/>
    public void Run(Action body)
    {
        ArgumentNullException.ThrowIfNull(body);
        Scope? previousScope = Current;
        Computation? previousComputation = Computation.Current;
        Current = this;
        Computation.Current = null;
        try
        {
            body();
        }
        finally
        {
            Current = previousScope;
            Computation.Current = previousComputation;
        }
    }

    /// <summary>
    /// Makes this the current scope with tracking suspended, like <see cref="Run{T}(Func{T})"/>, for
    /// callers that would otherwise need a closure. Undo with <see cref="Exit"/> in a <c>finally</c>.
    /// </summary>
    internal Activation Enter()
    {
        var activation = new Activation(Current, Computation.Current);
        Current = this;
        Computation.Current = null;
        return activation;
    }

    /// <summary>Leaves every scope, with tracking suspended; undo with <see cref="Exit"/>.</summary>
    internal static Activation EnterNone()
    {
        var activation = new Activation(Current, Computation.Current);
        Current = null;
        Computation.Current = null;
        return activation;
    }

    internal static void Exit(in Activation activation)
    {
        Current = activation.Scope;
        Computation.Current = activation.Computation;
    }

    internal readonly struct Activation(Scope? scope, Computation? computation)
    {
        public readonly Scope? Scope = scope;
        public readonly Computation? Computation = computation;
    }

    /// <summary>Disposes every computation and nested scope created in this scope.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        Exception? failure = null;
        DisposeContents(ref failure);

        Scope? parent = _parent;
        if (parent is not null)
        {
            if (_prevSibling is not null)
                _prevSibling._nextSibling = _nextSibling;
            else
                parent._firstChild = _nextSibling;
            if (_nextSibling is not null)
                _nextSibling._prevSibling = _prevSibling;
            _parent = _prevSibling = _nextSibling = null;
        }

        // Only now that everything is disposed: without a UI dispatcher, reporting throws.
        if (failure is not null)
            AsyncErrors.Report(failure);
    }

    internal bool Adopt(Computation computation)
    {
        if (_disposed)
            return false;
        computation.NextInScope = _firstComputation;
        if (_firstComputation is not null)
            _firstComputation.PrevInScope = computation;
        _firstComputation = computation;
        return true;
    }

    internal void Release(Computation computation)
    {
        if (computation.PrevInScope is not null)
            computation.PrevInScope.NextInScope = computation.NextInScope;
        else if (_firstComputation == computation)
            _firstComputation = computation.NextInScope;
        if (computation.NextInScope is not null)
            computation.NextInScope.PrevInScope = computation.PrevInScope;
        computation.PrevInScope = computation.NextInScope = null;
    }

    /// <param name="failure">Receives what a callback on the cancellation token threw, if anything did.</param>
    private void DisposeContents(ref Exception? failure)
    {
        _disposed = true;

        // A cancellation callback can resume an await inline. It must see the scope as disposed.
        CancellationTokenSource? cancellation = _cancellation;
        _cancellation = null;
        if (cancellation is not null)
        {
            try
            {
                cancellation.Cancel();
            }
            catch (AggregateException e)
            {
                failure ??= e.InnerExceptions.Count == 1 ? e.InnerExceptions[0] : e;
            }
        }

        // Children are detached as they go, so the list is consumed from its head.
        for (Scope? child = _firstChild; child is not null; child = _firstChild)
        {
            _firstChild = child._nextSibling;
            child._parent = child._prevSibling = child._nextSibling = null;
            child.DisposeContents(ref failure);
        }

        for (Computation? computation = _firstComputation; computation is not null; computation = _firstComputation)
            computation.Dispose(); // Releases itself from this scope.

        Anchor = null;
        Host = null;
    }
}
