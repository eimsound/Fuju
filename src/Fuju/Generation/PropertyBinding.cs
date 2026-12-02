namespace Fuju;

/// <summary>
/// Binds a value that can change to an object, usually a node: what the modifier forms generated from a
/// <see cref="ModifierAttribute"/> method call. Hand-written modifiers outside this assembly can use it too.
/// </summary>
/// <remarks>
/// A binding is a computation that belongs to the scope current when it is started (the component,
/// <c>Show</c> branch or <c>For</c> item being built) and stops with it. It applies its value once
/// immediately and again, at the next flush, whenever state it read changes.
/// </remarks>
public static class PropertyBinding
{
    /// <summary>Applies the value of a tracked function now and whenever state it read changes.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="target">The object written to; passed back to <paramref name="apply"/>.</param>
    /// <param name="value">The tracked function.</param>
    /// <param name="apply">
    /// Writes a value into the target. A static lambda, so that the delegate is cached and the target is
    /// not captured.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> or <paramref name="apply"/> is <see langword="null"/>.</exception>
    public static void Start<T>(object target, Func<T> value, Action<object, T> apply)
    {
        ArgumentNullException.ThrowIfNull(apply);
        Binding<T>.Start(target, value, apply);
    }

    /// <summary>Applies the value of a signal now and whenever it changes.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="target">The object written to; passed back to <paramref name="apply"/>.</param>
    /// <param name="signal">The signal.</param>
    /// <param name="apply">
    /// Writes a value into the target. A static lambda, so that the delegate is cached and the target is
    /// not captured.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="signal"/> or <paramref name="apply"/> is <see langword="null"/>.</exception>
    public static void Start<T>(object target, Signal<T> signal, Action<object, T> apply)
    {
        ArgumentNullException.ThrowIfNull(signal);
        ArgumentNullException.ThrowIfNull(apply);
        SignalBinding<T>.Start(target, signal, apply);
    }
}

/// <summary>A computation that writes a signal's value into an object; no delegate reads the signal.</summary>
internal sealed class SignalBinding<T> : Computation
{
    private readonly Signal<T> _signal;
    private readonly object _target;
    private readonly Action<object, T> _apply;

    private SignalBinding(object target, Signal<T> signal, Action<object, T> apply)
    {
        _target = target;
        _signal = signal;
        _apply = apply;
    }

    /// <summary>Creates a binding in the current scope and applies it once immediately.</summary>
    public static void Start(object target, Signal<T> signal, Action<object, T> apply) =>
        new SignalBinding<T>(target, signal, apply).Run();

    private protected override void Execute() => _apply(_target, _signal.Value);
}
