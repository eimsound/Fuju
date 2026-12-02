using System.Runtime.ExceptionServices;

namespace Fuju.Apple.Interop;

/// <summary>
/// The single reporting point for exceptions caught where native code calls into managed code.
/// </summary>
/// <remarks>
/// A managed exception must never unwind into a native frame: the process would abort without the
/// exception's message. Every <c>[UnmanagedCallersOnly]</c> method in this assembly therefore
/// catches everything and hands it here. The first exception is kept; the running event loop is
/// asked to stop, and the loop's owner rethrows the exception, with its original stack trace, on the
/// managed side once native code has returned (see <c>ApplePlatform.Run</c>).
/// </remarks>
internal static class CallbackErrors
{
    private static ExceptionDispatchInfo? s_pending;
    private static Action? s_stop;

    /// <summary>Whether an exception has been reported and not yet rethrown.</summary>
    internal static bool HasPending => s_pending is not null;

    /// <summary>Records an exception caught at a callback boundary and asks the event loop to stop.</summary>
    internal static void Report(Exception exception)
    {
        try
        {
            s_pending ??= ExceptionDispatchInfo.Capture(exception);
            s_stop?.Invoke();
        }
        catch
        {
            // Reporting must not throw into the native caller either. The first exception is
            // already recorded, which is what will be rethrown.
        }
    }

    /// <summary>Sets what <see cref="Report"/> calls to stop the event loop; null when no loop runs.</summary>
    internal static void SetStopHandler(Action? stop) => s_stop = stop;

    /// <summary>Rethrows the recorded exception, if there is one, and clears it.</summary>
    internal static void ThrowPending()
    {
        ExceptionDispatchInfo? pending = s_pending;
        s_pending = null;
        pending?.Throw();
    }
}
