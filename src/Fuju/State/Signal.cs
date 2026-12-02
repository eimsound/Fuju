namespace Fuju;

/// <summary>
/// A single tracked value as an object of its own, for the cases where one piece of state has to be
/// passed around. State normally lives in properties of an <see cref="Observable"/>.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
public sealed class Signal<T> : Observable
{
    private T _value;

    /// <summary>Creates a signal holding an initial value.</summary>
    public Signal(T initial)
    {
        _value = initial;
    }

    /// <summary>The value. Reading it is tracked; writing a different value schedules its readers.</summary>
    public T Value
    {
        get => Get(ref _value);
        set => Set(ref _value, value);
    }

    /// <summary>Reads the value without recording a dependency.</summary>
    public T Peek()
    {
        VerifyAccess();
        return _value;
    }
}
