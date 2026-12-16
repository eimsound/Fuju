namespace Fuju;

/// <summary>Creates <see cref="Resource{T}"/> objects.</summary>
public static class Resource
{
    /// <summary>
    /// Creates a resource that loads from a tracked source value: whenever the value <paramref name="source"/>
    /// returns changes, the running load is cancelled and <paramref name="load"/> runs again with the new value.
    /// </summary>
    /// <param name="source">The tracked input, for example <c>() =&gt; UserId</c>. Compared with <see cref="EqualityComparer{T}.Default"/>.</param>
    /// <param name="load">Loads the data for a source value; not tracked. Its awaits resume on the UI thread.</param>
    /// <param name="debounce">
    /// How long the source must stay unchanged before a load starts after a change. Zero starts it at
    /// once. The first load always starts at once.
    /// </param>
    /// <param name="timeProvider">The clock for the debounce; <see cref="TimeProvider.System"/> if <see langword="null"/>.</param>
    public static Resource<T> Create<TSource, T>(
        Func<TSource> source,
        Func<TSource, CancellationToken, Task<T>> load,
        TimeSpan debounce = default,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(load);
        // A comparison, not ArgumentOutOfRangeException.ThrowIfLessThan: its generic message boxes the TimeSpan,
        // which keeps TimeSpan's and the calendar's formatting in every application that uses a resource.
        if (debounce.Ticks < 0)
            ThrowNegativeDebounce();
        return new Resource<T>(new SourcedInput<TSource, T>(source, load), debounce, timeProvider);
    }

    private static void ThrowNegativeDebounce() =>
        throw new ArgumentOutOfRangeException("debounce", "The debounce must not be negative.");

    /// <summary>
    /// Creates a resource from a tracked asynchronous loader. What the loader reads before its first
    /// <c>await</c> is tracked; when any of it changes, the running load is cancelled and the loader runs again.
    /// </summary>
    /// <param name="load">The loader, for example <c>ct =&gt; api.GetUserAsync(UserId, ct)</c>.</param>
    public static Resource<T> Create<T>(Func<CancellationToken, Task<T>> load)
    {
        ArgumentNullException.ThrowIfNull(load);
        return new Resource<T>(new TrackedInput<T>(load), TimeSpan.Zero, null);
    }
}

/// <summary>
/// Asynchronous derived data: the result of a load that runs again when its tracked inputs change, with
/// tracked <see cref="Value"/>, <see cref="IsLoading"/> and <see cref="Error"/>. Created with
/// <see cref="Resource.Create{TSource, T}"/> or <see cref="Resource.Create{T}"/>.
/// </summary>
/// <remarks>
/// <para>
/// A resource belongs to the scope it is created in, like an effect. Its loads run in that scope on the
/// UI thread and receive a token that is cancelled when a newer load supersedes them, when the resource is
/// disposed and when the scope is disposed. Only the latest load can change the resource: a superseded
/// load's result or failure is ignored, even if it completes after the newer one.
/// </para>
/// <para>
/// While a load is pending (including a debounce wait), <see cref="IsLoading"/> is true and
/// <see cref="Value"/> keeps the last loaded value. A successful load sets <see cref="Value"/> and clears
/// <see cref="Error"/>; a failed one sets <see cref="Error"/> and keeps <see cref="Value"/>. A load
/// cancelled through its token changes nothing.
/// </para>
/// </remarks>
/// <typeparam name="T">The type of the data.</typeparam>
public sealed class Resource<T> : Observable, IDisposable
{
    private static readonly SendOrPostCallback s_completed = static l => ((Load)l!).Completed();
    private static readonly TimerCallback s_timerElapsed = static l => ((Load)l!).TimerElapsed();
    private static readonly SendOrPostCallback s_debounced = static l => ((Load)l!).Debounced();
    private static readonly Action<object?> s_scopeDisposed = static r => ((Resource<T>)r!).Stop();

    private readonly ResourceInput<T> _input;
    private readonly TimeSpan _debounce;
    private readonly TimeProvider _time;
    private readonly Scope? _scope;
    private readonly Watcher _watcher;
    private readonly CancellationTokenRegistration _scopeRegistration;
    private Load? _current;
    private bool _started;
    private bool _stopped;
    private int _generation;
    private bool _loading;

    internal Resource(ResourceInput<T> input, TimeSpan debounce, TimeProvider? timeProvider)
    {
        _input = input;
        _debounce = debounce;
        _time = timeProvider ?? TimeProvider.System;
        _scope = Scope.Current;
        _watcher = new Watcher(this);
        if (_scope is not null)
            _scopeRegistration = _scope.CancellationToken.UnsafeRegister(s_scopeDisposed, this);
        _watcher.Run();
    }

    /// <summary>The last loaded value; <see langword="default"/> until a load has succeeded. Tracked.</summary>
    public T? Value { get => Get(ref field); private set => Set(ref field, value); }

    /// <summary>Whether a load has succeeded. Tracked.</summary>
    public bool HasValue { get => Get(ref field); private set => Set(ref field, value); }

    /// <summary>Whether a load is pending. Tracked.</summary>
    public bool IsLoading { get => Get(ref _loading); private set => Set(ref _loading, value); }

    /// <summary>How the last completed load failed, or <see langword="null"/>. Tracked.</summary>
    public Exception? Error { get => Get(ref field); private set => Set(ref field, value); }

    /// <summary>Counts completed loads, so that a view can tell one result from the next. Tracked.</summary>
    internal int Generation => Get(ref _generation);

    /// <summary>Whether the resource has been disposed, directly or with its scope.</summary>
    public bool IsDisposed => _stopped;

    /// <summary>Loads again with the current inputs, at once, cancelling a pending load.</summary>
    public void Reload()
    {
        if (_stopped)
            return;
        if (_input.IsTracked)
            _watcher.Run(); // Runs the loader again, re-recording what it reads.
        else
            Begin(TimeSpan.Zero);
    }

    /// <summary>Stops the resource: cancels a pending load and stops following the inputs.</summary>
    public void Dispose()
    {
        if (_stopped)
            return;
        _scopeRegistration.Dispose();
        Stop();
    }

    private void Stop()
    {
        if (_stopped)
            return;
        _stopped = true;
        _watcher.Dispose();
        Supersede();
        if (_loading)
            IsLoading = false;
    }

    /// <summary>Called by the watcher, which is tracking reads, when the inputs may have changed.</summary>
    private void Evaluate()
    {
        if (_input.IsTracked)
        {
            // The loader itself is the tracked code: run it inside the watcher.
            Load load = Supersede(new Load(this));
            load.StartTracked();
            return;
        }

        bool first = !_started;
        if (!_input.Refresh(first))
            return;
        Begin(first ? TimeSpan.Zero : _debounce);
    }

    private void Begin(TimeSpan delay)
    {
        _started = true;
        Load load = Supersede(new Load(this));
        if (delay > TimeSpan.Zero)
            load.Delay(delay);
        else
            load.Start();
    }

    /// <summary>Cancels the current load and makes <paramref name="next"/> the current one.</summary>
    private Load Supersede(Load next)
    {
        Supersede();
        _current = next;
        _started = true;
        return next;
    }

    private void Supersede()
    {
        Load? previous = _current;
        _current = null;
        previous?.Cancel();
    }

    private void Apply(Load load)
    {
        Task<T> task = load.Task!;
        Exception? failure = AsyncErrors.FailureOf(task, load.Token);
        if (task.IsCompletedSuccessfully)
        {
            Value = task.Result;
            HasValue = true;
            Error = null;
        }
        else if (failure is not null)
        {
            Error = failure;
        }

        _current = null;
        IsLoading = false;
        Set(ref _generation, _generation + 1);
    }

    /// <summary>Tracks the inputs.</summary>
    private sealed class Watcher(Resource<T> resource) : Computation
    {
        private protected override void Execute() => resource.Evaluate();
    }

    /// <summary>One load: its token, its debounce timer and its task.</summary>
    private sealed class Load(Resource<T> resource)
    {
        // Stop detaches this load before cancelling it. A cancellation callback can finish the
        // task inline and must already see that its result is stale.
        private readonly CancellationTokenSource _source = new();

        private ITimer? _timer;

        public Task<T>? Task { get; private set; }

        public CancellationToken Token => _source.Token;

        private bool IsCurrent => resource._current == this && !resource._stopped;

        public void Delay(TimeSpan delay)
        {
            resource.IsLoading = true;
            _timer = resource._time.CreateTimer(s_timerElapsed, this, delay, Timeout.InfiniteTimeSpan);
        }

        /// <summary>On a timer thread.</summary>
        public void TimerElapsed()
        {
            if (UIDispatcher.Current is { } dispatcher)
                dispatcher.Post(s_debounced, this, resource._scope, requireLiveScope: true);
        }

        public void Debounced()
        {
            if (IsCurrent)
                Start();
        }

        public void Start()
        {
            resource.IsLoading = true;
            Await(resource._input.Start(resource._scope, _source.Token));
        }

        public void StartTracked()
        {
            resource.IsLoading = true;
            Await(resource._input.StartTracked(resource._scope, _source.Token));
        }

        public void Completed()
        {
            // A later registration on the scope token can complete this task inline, before Stop runs.
            if (resource._scope is { IsDisposed: true })
                resource.Stop();
            if (IsCurrent)
                resource.Apply(this);
            else
                _ = Task!.Exception; // Observe a late failure without publishing it.

            _source.Dispose();
        }

        public void Cancel()
        {
            _timer?.Dispose();
            _timer = null;

            // Callbacks registered on the token run now; what they read must not become a dependency
            // of the watcher, which may be the computation running this.
            Computation? tracking = Computation.Current;
            Computation.Current = null;
            try
            {
                _source.Cancel();
            }
            finally
            {
                Computation.Current = tracking;
            }

            if (Task is null or { IsCompleted: true })
                _source.Dispose();
        }

        private void Await(Task<T> task)
        {
            Task = task;
            if (task.IsCompleted)
                Completed();
            else
                UIDispatcher.WhenDone(task, resource._scope, s_completed, this);
        }
    }
}

/// <summary>Where a resource's loads come from.</summary>
internal abstract class ResourceInput<T>
{
    /// <summary>Whether the loader itself is tracked, rather than a separate source function.</summary>
    public abstract bool IsTracked { get; }

    /// <summary>Evaluates the tracked source. Returns whether a load is needed: the first time, or when the value changed.</summary>
    public virtual bool Refresh(bool first) => true;

    /// <summary>Starts a load with tracking suspended.</summary>
    public abstract Task<T> Start(Scope? scope, CancellationToken token);

    /// <summary>Starts a load inside the tracking computation.</summary>
    public virtual Task<T> StartTracked(Scope? scope, CancellationToken token) => Start(scope, token);
}

/// <summary>A tracked source value and a load function over it.</summary>
internal sealed class SourcedInput<TSource, T>(Func<TSource> source, Func<TSource, CancellationToken, Task<T>> load) : ResourceInput<T>
{
    private TSource _value = default!;

    public override bool IsTracked => false;

    public override bool Refresh(bool first)
    {
        TSource value = source();
        if (!first && EqualityComparer<TSource>.Default.Equals(value, _value))
            return false;
        _value = value;
        return true;
    }

    public override Task<T> Start(Scope? scope, CancellationToken token)
    {
        TSource value = _value;
        return AsyncInvoke.Start(scope, t => load(value, t), token);
    }
}

/// <summary>A loader whose synchronous part is tracked.</summary>
internal sealed class TrackedInput<T>(Func<CancellationToken, Task<T>> load) : ResourceInput<T>
{
    public override bool IsTracked => true;

    public override Task<T> Start(Scope? scope, CancellationToken token) => AsyncInvoke.Start(scope, load, token);

    public override Task<T> StartTracked(Scope? scope, CancellationToken token)
    {
        // Called by the watcher, so the scope is current and reads are tracked; only a synchronous
        // exception needs catching.
        try
        {
            return load(token) ?? throw new InvalidOperationException("An asynchronous function returned null instead of a task.");
        }
        catch (Exception e)
        {
            return Task.FromException<T>(e);
        }
    }
}
