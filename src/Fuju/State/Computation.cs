namespace Fuju;

/// <summary>
/// A piece of code whose reads of state are tracked: a property binding, the condition of a
/// <c>Show</c>, the source of a <c>For</c>, a <c>Dynamic</c> block, or an <see cref="Effect"/>.
/// </summary>
/// <remarks>
/// Each run re-records what the code read, so dependencies follow control flow. When something it
/// read changes, the computation is marked dirty and runs again at the next flush (see
/// <see cref="Reactive.Flush"/>). A computation belongs to the <see cref="Scope"/> that was current
/// when it was created and is disposed with it.
/// </remarks>
public abstract class Computation : IDisposable
{
    private const byte DirtyFlag = 1;
    private const byte DisposedFlag = 2;
    private const byte RunningFlag = 4;

    // Every state read checks this, and state is read on the UI thread only, so it stays a plain
    // static. The ambient scope and window, which other threads may query, are thread-static.
    internal static Computation? Current;

    internal virtual Node? TargetNode => null;

    private static ulong s_nextId;
    private static uint s_nextStamp;

    private byte _flags;

    internal readonly ulong Id;
    internal uint Stamp;
    internal int Cursor;
    internal int FirstDependency;
    internal int LastDependency;
    internal int FlushRuns;
    internal uint FlushEpoch;

    internal Scope? Owner;
    internal Computation? PrevInScope;
    internal Computation? NextInScope;

    private protected Computation()
    {
        Id = ++s_nextId;
        Scope? owner = Scope.Current;
        if (owner is null)
            return;
        if (owner.Adopt(this))
            Owner = owner;
        else
            _flags = DisposedFlag; // Created in a scope that is already gone: never runs.
    }

    /// <summary>Whether the computation has been disposed and will never run again.</summary>
    public bool IsDisposed => (_flags & DisposedFlag) != 0;

    internal bool IsDirty => (_flags & DirtyFlag) != 0;

    /// <summary>The number of properties the computation currently depends on.</summary>
    internal int DependencyCount => DependencyGraph.CountDependencies(this);

    /// <summary>Stops the computation and removes all its subscriptions.</summary>
    public void Dispose()
    {
        if (IsDisposed)
            return;
        _flags |= DisposedFlag;
        DependencyGraph.Clear(this);
        Owner?.Release(this);
        Owner = null;
    }

    /// <summary>The tracked body.</summary>
    private protected abstract void Execute();

    /// <summary>Runs the body now, re-recording its dependencies.</summary>
    internal void Run()
    {
        if ((_flags & (DisposedFlag | RunningFlag)) != 0)
            return;

        _flags = (byte)((_flags & ~DirtyFlag) | RunningFlag);
        Counters.ComputationRuns++;
        uint stamp = ++s_nextStamp;
        Stamp = stamp;
        Cursor = FirstDependency;

        // Anything the body creates belongs to the same scope as this computation.
        Computation? previous = Current;
        Scope? previousScope = Scope.Current;
        Current = this;
        Scope.Current = Owner;
        try
        {
            Execute();
        }
        finally
        {
            Current = previous;
            Scope.Current = previousScope;
            _flags &= unchecked((byte)~RunningFlag);
            if (!IsDisposed)
                DependencyGraph.Sweep(this, stamp);
            Cursor = 0;
        }
    }

    /// <summary>Called when something this computation read has changed.</summary>
    internal void MarkDirty()
    {
        if ((_flags & (DirtyFlag | DisposedFlag)) != 0)
            return;
        _flags |= DirtyFlag;
        Reactive.Schedule(this);
    }
}

/// <summary>A side effect that runs again whenever state it read changes.</summary>
/// <remarks>
/// An effect created while a component builds belongs to that component and stops when it unmounts.
/// </remarks>
public sealed class Effect : Computation
{
    private readonly Action _body;

    private Effect(Action body)
    {
        _body = body;
    }

    /// <summary>Creates an effect in the current scope and runs it once immediately.</summary>
    public static Effect Start(Action body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var effect = new Effect(body);
        effect.Run();
        return effect;
    }

    private protected override void Execute() => _body();
}

/// <summary>
/// Writes the value of a tracked function into a node, again whenever what it reads changes: what every <c>Func</c>
/// form of a modifier is made of, for a node of one's own. The value and the write are given separately so that the
/// write can be a static lambda and nothing is captured.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
public sealed class Binding<T> : Computation
{
    private readonly Func<T> _value;
    private readonly object _target;
    private readonly Action<object, T> _apply;

    private Binding(object target, Func<T> value, Action<object, T> apply)
    {
        _target = target;
        _value = value;
        _apply = apply;
    }

    /// <summary>Creates a binding in the current scope and applies it once immediately.</summary>
    /// <param name="target">The object written to.</param>
    /// <param name="value">The tracked function.</param>
    /// <param name="apply">Writes a value into the target; a static lambda, so that it is cached.</param>
    public static void Start(object target, Func<T> value, Action<object, T> apply)
    {
        ArgumentNullException.ThrowIfNull(value);
        new Binding<T>(target, value, apply).Run();
    }

    internal override Node? TargetNode => _target as Node;

    private protected override void Execute() => _apply(_target, _value());
}
