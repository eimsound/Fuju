using System.Runtime.InteropServices;

namespace Fuju.Lifecycle;

/// <summary>
/// The signals that tell a process to terminate (<c>SIGTERM</c> from the system, a service manager or <c>kill</c>,
/// <c>SIGINT</c> from Ctrl+C in a terminal, <c>SIGHUP</c> when the terminal goes), turned into one call on the UI
/// thread, so that the application ends in order instead of being cut off (<c>IPlatform.ObserveTermination</c>).
/// </summary>
/// <remarks>
/// The first signal is taken and posted to the UI thread. A second one, or any signal once this is disposed, does what
/// the system does by default and ends the process at once, so an application whose UI thread is stuck can still be
/// stopped.
/// </remarks>
internal sealed class TerminationSignals : IDisposable
{
    private readonly Action<Action> _post;
    private readonly Action _terminate;
    private readonly PosixSignalRegistration[] _registrations;
    private int _signalled;

    /// <summary>Starts taking the signals.</summary>
    /// <param name="post">Runs an action on the UI thread, from any thread.</param>
    /// <param name="terminate">What ends the application, on the UI thread.</param>
    internal TerminationSignals(Action<Action> post, Action terminate)
    {
        _post = post;
        _terminate = terminate;
        _registrations =
        [
            PosixSignalRegistration.Create(PosixSignal.SIGTERM, OnSignal),
            PosixSignalRegistration.Create(PosixSignal.SIGINT, OnSignal),
            PosixSignalRegistration.Create(PosixSignal.SIGHUP, OnSignal),
        ];
    }

    private void OnSignal(PosixSignalContext context)
    {
        if (Interlocked.Exchange(ref _signalled, 1) != 0)
            return; // The second: the system's default, which ends the process.
        context.Cancel = true;
        _post(_terminate);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (PosixSignalRegistration registration in _registrations)
            registration.Dispose();
    }
}
