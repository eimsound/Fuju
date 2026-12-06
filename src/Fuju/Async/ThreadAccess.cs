using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Fuju;

/// <summary>
/// The development-time check that state is read and written on the UI thread only.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="IsChecked"/> is a feature switch bound to the same runtime switch as Hot Reload,
/// <c>System.Reflection.Metadata.MetadataUpdater.IsSupported</c>. The SDK sets it to false, with
/// trimming, in every configuration other than Debug. In a published build the property is therefore
/// the constant false: the trimmer removes the check from <see cref="Observable"/>'s
/// <c>Get</c>/<c>Set</c> together with this class, and reading or writing state costs what it did
/// before. In a Debug build (development, <c>dotnet watch</c>, <c>dotnet test</c>) it is true.
/// </para>
/// <para>
/// The UI thread is claimed by <see cref="App.Start"/> (which <see cref="App.Run"/> calls) until the
/// session ends, and by a window opened without an application until the last such window closes. While
/// no thread has claimed it (before an application starts, after it ends), state may be used from any
/// thread.
/// </para>
/// </remarks>
internal static class ThreadAccess
{
    private const string SwitchName = "System.Reflection.Metadata.MetadataUpdater.IsSupported";

    private static int s_owner;

    /// <summary>Whether the check exists in this build. The constant false in trimmed builds.</summary>
    [FeatureSwitchDefinition(SwitchName)]
    internal static bool IsChecked => Switch.Enabled;

    /// <summary>The managed id of the thread state belongs to, or zero while no thread has claimed it.</summary>
    internal static int Owner => s_owner;

    /// <summary>Makes the calling thread the UI thread.</summary>
    /// <returns>The previous owner, to be restored with <see cref="Restore"/>.</returns>
    internal static int Claim()
    {
        int previous = s_owner;
        s_owner = Environment.CurrentManagedThreadId;
        return previous;
    }

    /// <summary>Gives the claim back to a previous owner (zero for none).</summary>
    internal static void Restore(int previous) => s_owner = previous;

    /// <summary>Throws if a thread has claimed state and the caller is a different thread.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Verify()
    {
        int owner = s_owner;
        if (owner != 0 && owner != Environment.CurrentManagedThreadId)
            ThrowOffThread();
    }

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowOffThread() => throw new InvalidOperationException(
        "State was read or written on a thread other than the UI thread. State belongs to the UI thread. "
        + "Code after an 'await' already resumes on the UI thread, so let it touch state there (and do not "
        + "use ConfigureAwait(false) in code that touches state). Run slow work with "
        + "'await Background.Run(...)' and use its result after the await, or send data produced on "
        + "another thread to the UI thread through an Inbox<T>.");

    // Read only through IsChecked, whose body the trimmer replaces with a constant in published
    // builds, so this class and its static constructor go with it. On the JIT runtime the value is
    // read once and folded into the compiled code.
    private static class Switch
    {
        public static readonly bool Enabled = !AppContext.TryGetSwitch(SwitchName, out bool enabled) || enabled;
    }
}
