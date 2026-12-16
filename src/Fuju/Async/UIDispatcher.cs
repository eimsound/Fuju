using Fuju.Platform;

namespace Fuju;

/// <summary>
/// Runs work on the UI thread on top of <see cref="IPlatform.Post"/>: the queue behind every
/// <c>await</c> continuation, <see cref="Background"/> completion and <see cref="Inbox{T}"/> delivery.
/// </summary>
/// <remarks>
/// <para>
/// Work items are kept in one first-in, first-out queue and run in the order they were posted. The
/// platform is asked to run <see cref="Drain"/> only when the queue goes from empty to non-empty, so a
/// burst of continuations costs one platform post. A drain runs the items that were queued when it
/// started; items posted meanwhile go to the next drain, so continuations that keep posting cannot
/// starve input and frames.
/// </para>
/// <para>
/// <b>Nested pumping.</b> Before a drain runs an item while others are still queued, it makes sure
/// another drain is posted. If the item runs a nested event loop (a modal dialog, say), that loop
/// keeps draining the queue in order instead of waiting for the outer item to return. Order is kept
/// because items are dequeued in order on the one UI thread.
/// </para>
/// <para>
/// <b>Scopes.</b> An item may belong to a <see cref="Scope"/>. It runs with that scope current, with
/// its synchronization context installed and with no computation tracking reads. A continuation must
/// run even after disposal so that the method can unwind. Deliveries to a removed UI can opt out.
/// </para>
/// <para>
/// <b>Shutdown.</b> <see cref="Uninstall"/> drops every queued item; a drain the platform delivers
/// afterwards does nothing, and items posted afterwards are dropped. By then every window has closed,
/// so every scope that could have owned an item is already disposed.
/// </para>
/// </remarks>
internal sealed class UIDispatcher
{
    private static readonly object s_windowsOwner = new();
    private static UIDispatcher? s_current;

    private readonly IPlatform _platform;

    /// <summary>The platform whose UI thread this dispatcher runs on.</summary>
    internal IPlatform Platform => _platform;
    private readonly Action _drain;
    private readonly Lock _gate = new();
    private readonly SynchronizationContext? _outer;
    private readonly SynchronizationContext? _previous;
    private readonly bool _replacedThreadContext;

    private WorkItem[] _items = new WorkItem[16];
    private int _head;
    private int _count;
    private bool _scheduled;
    private bool _shutDown;
    private CancellationTokenSource? _stopping;
    private int _windows;
    private bool _claimedThread;
    private int _previousThreadOwner;

    private UIDispatcher(IPlatform platform, object owner, bool installContext)
    {
        _platform = platform;
        Owner = owner;
        ThreadId = Environment.CurrentManagedThreadId;
        Context = new UIContext(this);
        _drain = Drain;
        _previous = SynchronizationContext.Current;
        if (installContext)
        {
            // The whole event loop runs with the UI context installed: code outside any scope resumes
            // on the UI thread too.
            SynchronizationContext.SetSynchronizationContext(Context);
            _replacedThreadContext = true;
            _outer = Context;
        }
        else
        {
            // A window opened without App.Run (tests, offscreen rendering) leaves the thread's own
            // context alone outside scopes, so nothing of ours stays installed on a thread we do not own.
            _outer = _previous;
        }
    }

    /// <summary>The dispatcher of the running application or open window, if any. May be read from any thread.</summary>
    internal static UIDispatcher? Current => Volatile.Read(ref s_current);

    /// <summary>The synchronization context of code outside any scope on the UI thread.</summary>
    internal UIContext Context { get; }

    /// <summary>The UI thread.</summary>
    internal int ThreadId { get; }

    /// <summary>Who installed the dispatcher: an application session or a window host.</summary>
    internal object Owner { get; }

    /// <summary>Whether the calling thread is the UI thread.</summary>
    internal bool IsUIThread => Environment.CurrentManagedThreadId == ThreadId;

    /// <summary>Discarded deliveries and work posted to a stopped dispatcher, for tests.</summary>
    internal static long Dropped;

    /// <summary>Workers still handing results back to this event loop when background tracking is on.</summary>
    internal int PendingBackground;

    /// <summary>Releases native data held by work that can outlive a window but needs this loop to finish.</summary>
    internal CancellationToken Stopping => (_stopping ??= new CancellationTokenSource()).Token;

    /// <summary>The number of items waiting; for tests.</summary>
    internal int Pending
    {
        get
        {
            lock (_gate)
                return _count;
        }
    }

    /// <summary>
    /// Installs a dispatcher for a platform on the calling thread, which becomes the UI thread.
    /// </summary>
    /// <param name="platform">The platform whose <see cref="IPlatform.Post"/> carries the work.</param>
    /// <param name="owner">Identifies the installer, so that only it uninstalls the dispatcher.</param>
    /// <param name="installContext">
    /// Whether to make the UI context the thread's synchronization context until <see cref="Uninstall"/>.
    /// </param>
    internal static UIDispatcher Install(IPlatform platform, object owner, bool installContext)
    {
        var dispatcher = new UIDispatcher(platform, owner, installContext);
        UIDispatcher? previous = Interlocked.Exchange(ref s_current, dispatcher);
        previous?.ReleaseThread();
        previous?.ShutDown();
        Scope.UseContexts(dispatcher._outer);
        return dispatcher;
    }

    /// <summary>
    /// Shuts the dispatcher down: queued items are dropped, later posts are dropped, and the thread's
    /// synchronization context is restored if <see cref="Install"/> replaced it.
    /// </summary>
    internal void Uninstall()
    {
        if (Interlocked.CompareExchange(ref s_current, null, this) == this)
            Scope.StopUsingContexts();
        ShutDown();
        ReleaseThread();
        if (_replacedThreadContext && IsUIThread && SynchronizationContext.Current == Context)
            SynchronizationContext.SetSynchronizationContext(_previous);
    }

    /// <summary>
    /// Called by a window opened on the UI thread. Outside <see cref="App.Run"/> there may be no
    /// dispatcher, so the window installs one for its platform (leaving the thread's own context alone)
    /// and windows share it until the last of them closes.
    /// </summary>
    /// <returns>The dispatcher to hand to <see cref="ReleaseForWindow"/>, or <see langword="null"/> if an application owns it.</returns>
    internal static UIDispatcher? AcquireForWindow(IPlatform platform)
    {
        UIDispatcher? dispatcher = Current;
        if (dispatcher is not null && dispatcher.Owner != s_windowsOwner)
            return null;
        if (dispatcher is null || dispatcher._platform != platform)
        {
            dispatcher = Install(platform, s_windowsOwner, installContext: false);

            // The thread that opens a window outside App.Run (a test's, through Fuju.Testing's UITest.Mount) is the UI
            // thread for as long as windows share this dispatcher, so state used from another thread meanwhile throws as
            // it does under App.Run. Where the check is trimmed out (every configuration but Debug) nothing is claimed.
            if (ThreadAccess.IsChecked && ThreadAccess.Owner == 0)
            {
                dispatcher._previousThreadOwner = ThreadAccess.Claim();
                dispatcher._claimedThread = true;
            }
        }

        dispatcher._windows++;
        return dispatcher;
    }

    /// <summary>Called when a window that acquired a dispatcher has closed.</summary>
    internal static void ReleaseForWindow(UIDispatcher dispatcher)
    {
        if (--dispatcher._windows == 0)
            dispatcher.Uninstall();
    }

    /// <summary>Gives back the claim on the UI thread that opening a window took, if it took one.</summary>
    private void ReleaseThread()
    {
        if (!_claimedThread)
            return;
        _claimedThread = false;
        if (ThreadAccess.IsChecked && ThreadAccess.Owner == ThreadId)
            ThreadAccess.Restore(_previousThreadOwner);
    }

    /// <summary>For tests: forgets any installed dispatcher, as if no application had ever run.</summary>
    internal static void Reset()
    {
        UIDispatcher? current = Interlocked.Exchange(ref s_current, null);
        current?.ReleaseThread();
        current?.ShutDown();
        Scope.StopUsingContexts();
    }

    /// <summary>Queues work to run on the UI thread. May be called from any thread.</summary>
    /// <param name="callback">The work.</param>
    /// <param name="state">Its argument.</param>
    /// <param name="scope">The scope to make current, even if its token has since been cancelled.</param>
    /// <param name="requireLiveScope">Skip a delivery whose recipient has gone. Never set for an await continuation.</param>
    internal void Post(SendOrPostCallback callback, object? state, Scope? scope, bool requireLiveScope = false)
    {
        bool post = false;
        lock (_gate)
        {
            if (_shutDown)
            {
                Interlocked.Increment(ref Dropped);
                return;
            }

            if (_count == _items.Length)
                Grow();
            _items[(_head + _count) % _items.Length] = new WorkItem(callback, state, scope, requireLiveScope);
            _count++;
            if (!_scheduled)
                _scheduled = post = true;
        }

        if (post)
            _platform.Post(_drain);
    }

    /// <summary>Runs work inline on the UI thread; see <see cref="SynchronizationContext.Send"/>.</summary>
    /// <exception cref="NotSupportedException">Called on another thread.</exception>
    /// <remarks>
    /// Blocking another thread until the UI thread gets round to its work is how deadlocks start, and
    /// supporting it would link the runtime's wait machinery into every application; WinUI's dispatcher
    /// context refuses it for the same reason.
    /// </remarks>
    internal void Send(SendOrPostCallback callback, object? state, Scope? scope)
    {
        if (!IsUIThread)
            throw new NotSupportedException("Waiting for the UI thread is not supported. Post the work instead, or hand data to the UI thread through an Inbox<T>.");
        if (_shutDown)
            throw new OperationCanceledException("The UI dispatcher has stopped.");
        Run(new WorkItem(callback, state, scope, requireLiveScope: false));
    }

    /// <summary>Calls back on the UI thread, in a scope, once a task has completed. Call it on the UI thread.</summary>
    /// <remarks>
    /// The callback is registered as an <c>await</c> continuation would be, through the scope's
    /// synchronization context: if the task completes on the UI thread in the same scope (a continuation
    /// of that scope finishing an asynchronous method, say) it runs right there; otherwise it is queued.
    /// Disposal cancels the scope's token but leaves this completion attached. The callback must not
    /// throw. Without a dispatcher it runs on the completing thread.
    /// </remarks>
    internal static void WhenDone(Task task, Scope? scope, SendOrPostCallback callback, object? state)
    {
        Action continuation = () => callback(state);
        UIDispatcher? dispatcher = Current;
        if (dispatcher is null)
        {
            task.ConfigureAwait(false).GetAwaiter().UnsafeOnCompleted(continuation);
            return;
        }

        SynchronizationContext? previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(scope is null ? dispatcher.Context : scope.Context);
        try
        {
            task.GetAwaiter().UnsafeOnCompleted(continuation);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    private void Drain()
    {
        int budget;
        lock (_gate)
        {
            if (_shutDown)
                return;
            _scheduled = false;
            budget = _count;
        }

        while (budget-- > 0)
        {
            WorkItem item;
            bool post = false;
            lock (_gate)
            {
                if (_shutDown || _count == 0)
                    return;
                item = _items[_head];
                _items[_head] = default;
                _head = (_head + 1) % _items.Length;
                _count--;

                // Whatever happens inside the item (a nested loop, an exception), what is left gets drained.
                if (_count > 0 && !_scheduled)
                    _scheduled = post = true;
            }

            if (post)
                _platform.Post(_drain);
            Run(item);
        }
    }

    private void Run(in WorkItem item)
    {
        Scope? scope = item.Scope;
        if (item.RequireLiveScope && scope is { IsDisposed: true })
        {
            Interlocked.Increment(ref Dropped);
            return;
        }

        SynchronizationContext? previousContext = SynchronizationContext.Current;
        Scope.Activation activation = scope is null ? Scope.EnterNone() : scope.Enter();
        SynchronizationContext.SetSynchronizationContext(scope is null ? Context : scope.Context);
        try
        {
            item.Callback(item.State);
        }
        finally
        {
            Scope.Exit(activation);
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }
    }

    private void ShutDown()
    {
        lock (_gate)
        {
            if (_shutDown)
                return;
            _shutDown = true;
            Interlocked.Add(ref Dropped, _count);
            Array.Clear(_items);
            _head = _count = 0;
        }

        _stopping?.Cancel();
        _stopping?.Dispose();
    }

    private void Grow()
    {
        var items = new WorkItem[_items.Length * 2];
        for (int i = 0; i < _count; i++)
            items[i] = _items[(_head + i) % _items.Length];
        _items = items;
        _head = 0;
    }

    private readonly struct WorkItem(SendOrPostCallback callback, object? state, Scope? scope, bool requireLiveScope)
    {
        public readonly SendOrPostCallback Callback = callback;
        public readonly object? State = state;
        public readonly Scope? Scope = scope;
        public readonly bool RequireLiveScope = requireLiveScope;
    }

}

/// <summary>
/// The synchronization context of the UI thread outside any scope. <c>await</c> resumes through it on
/// the UI thread, in order.
/// </summary>
internal sealed class UIContext(UIDispatcher dispatcher) : SynchronizationContext
{
    /// <inheritdoc/>
    public override void Post(SendOrPostCallback d, object? state)
    {
        ArgumentNullException.ThrowIfNull(d);
        dispatcher.Post(d, state, null);
    }

    /// <inheritdoc/>
    public override void Send(SendOrPostCallback d, object? state)
    {
        ArgumentNullException.ThrowIfNull(d);
        dispatcher.Send(d, state, null);
    }

    /// <inheritdoc/>
    public override SynchronizationContext CreateCopy() => this;
}

/// <summary>
/// The synchronization context of code running in a <see cref="Scope"/>. A continuation posted to it
/// runs on the original UI thread with the original scope, including its cancellation state.
/// </summary>
/// <remarks>
/// It is installed whenever its scope is current (see <see cref="Scope.Current"/>), so an <c>await</c>
/// anywhere in a component's code, its bindings, effects and handlers captures it.
/// </remarks>
internal sealed class ScopeContext(Scope scope, UIDispatcher dispatcher) : SynchronizationContext
{
    // The root loses its host on close. A continuation can still address the original window after
    // a branch or popup has gone, without keeping the closed window alive or following a remount.
    internal Scope? WindowRoot { get; } = scope.Host?.TopLevel.RootScope;

    /// <inheritdoc/>
    public override void Post(SendOrPostCallback d, object? state)
    {
        ArgumentNullException.ThrowIfNull(d);
        dispatcher.Post(d, state, scope);
    }

    /// <inheritdoc/>
    public override void Send(SendOrPostCallback d, object? state)
    {
        ArgumentNullException.ThrowIfNull(d);
        dispatcher.Send(d, state, scope);
    }

    /// <inheritdoc/>
    public override SynchronizationContext CreateCopy() => this;
}
