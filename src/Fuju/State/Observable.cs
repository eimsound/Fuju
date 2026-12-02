using System.Runtime.CompilerServices;

namespace Fuju;

/// <summary>
/// The base class of every object with tracked state. A state property is written as
/// <c>public int Count { get => Get(ref field); set => Set(ref field, value); }</c>.
/// </summary>
/// <remarks>
/// <para>
/// A property's identity is the byte offset of its backing field inside the object. It is the same
/// for every instance of a type, survives garbage collection, and needs no strings or generated code.
/// The field passed to <see cref="Get{T}(ref T)"/> and <see cref="Set{T}(ref T, T)"/> must belong to
/// <see langword="this"/>; passing anything else gives a meaningless identity.
/// </para>
/// <para>
/// An object nobody has observed costs one null reference. The first tracked read of a property
/// allocates a small per-object table with one entry per distinct observed property; subscribers
/// themselves live in a shared pool (see <see cref="DependencyGraph"/>).
/// </para>
/// <para>
/// Under Hot Reload, fields added by an edit live outside the object, so a state property added
/// while the application runs does not track reliably until it is restarted.
/// </para>
/// <para>
/// State belongs to the UI thread. In development builds, reading or writing it on another thread
/// while an application runs throws, and the message says what to do instead (code after an
/// <c>await</c> is already on the UI thread; slow work goes through <see cref="Background.Run{T}(Func{T})"/>;
/// data from other threads comes in through an <see cref="Inbox{T}"/>). Published builds contain no
/// check: it is a feature switch the trimmer removes, so reading and writing cost the same as without it.
/// </para>
/// </remarks>
public abstract class Observable
{
    // This must stay the only field declared by Observable. Being the first field of every
    // derived object, it sits at offset zero, so no state field ever has offset zero, and zero
    // can mark an unused entry in the table.
    private DependencyGraph.Slot[]? _slots;

    /// <summary>
    /// Reads a state field. If a computation is evaluating, it is recorded as depending on the property.
    /// </summary>
    /// <param name="field">The property's backing field, which must belong to this object.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected T Get<T>(ref T field)
    {
        if (ThreadAccess.IsChecked)
            ThreadAccess.Verify();
        if (Computation.Current is { } current)
            DependencyGraph.Track(this, OffsetOf(ref Unsafe.As<T, byte>(ref field)), current);
        return field;
    }

    /// <summary>
    /// Writes a state field. If the value changed, every computation that read the property is
    /// scheduled to run again at the next flush.
    /// </summary>
    /// <param name="field">The property's backing field, which must belong to this object.</param>
    /// <param name="value">The new value.</param>
    /// <returns>Whether the value changed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected bool Set<T>(ref T field, T value)
    {
        if (ThreadAccess.IsChecked)
            ThreadAccess.Verify();
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        if (_slots is not null)
            DependencyGraph.Notify(this, OffsetOf(ref Unsafe.As<T, byte>(ref field)));
        return true;
    }

    /// <summary>
    /// Records a read of a property without returning a value. For state that is not a single field,
    /// such as a collection guarded by a version counter.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected void Track<T>(ref T field)
    {
        if (ThreadAccess.IsChecked)
            ThreadAccess.Verify();
        if (Computation.Current is { } current)
            DependencyGraph.Track(this, OffsetOf(ref Unsafe.As<T, byte>(ref field)), current);
    }

    /// <summary>
    /// Schedules every computation that read a property, whether or not its value changed.
    /// For state that is mutated in place.
    /// </summary>
    protected void Changed<T>(ref T field)
    {
        if (ThreadAccess.IsChecked)
            ThreadAccess.Verify();
        if (_slots is not null)
            DependencyGraph.Notify(this, OffsetOf(ref Unsafe.As<T, byte>(ref field)));
    }

    /// <summary>
    /// In development builds, throws if the caller is not on the UI thread; for state that is changed
    /// before it is reported, such as a collection. Removed entirely from published builds.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected static void VerifyAccess()
    {
        if (ThreadAccess.IsChecked)
            ThreadAccess.Verify();
    }

    internal ref DependencyGraph.Slot[]? Slots => ref _slots;

    /// <summary>The identity of a property; for tests.</summary>
    internal nint IdentityOf<T>(ref T field) => OffsetOf(ref Unsafe.As<T, byte>(ref field));

    /// <summary>The number of live subscriptions on this object; for tests and diagnostics.</summary>
    internal int SubscriptionCount => DependencyGraph.CountSubscriptions(this);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private nint OffsetOf(ref byte field) =>
        Unsafe.ByteOffset(ref Unsafe.As<RawData>(this).Data, ref field);

    // Never instantiated: reinterpreting any object as this type yields a reference to the start
    // of its field data, which is what offsets are measured from.
    private sealed class RawData
    {
#pragma warning disable CS0649 // Never assigned; only its address is taken.
        public byte Data;
#pragma warning restore CS0649
    }
}
