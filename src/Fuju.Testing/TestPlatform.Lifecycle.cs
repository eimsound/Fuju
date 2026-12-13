namespace Fuju.Testing;

public sealed partial class TestPlatform
{
    private Action<bool>? _suspensionObserver;
    private Action<bool>? _memoryObserver;

    /// <summary>Whether the system has suspended the application, as <see cref="SetSuspended"/> last said.</summary>
    public bool IsSuspended { get; private set; }

    /// <summary>Whether the core follows the system's suspension (code has read <see cref="AppLifecycle.State"/>).</summary>
    public bool ObservesSuspension => _suspensionObserver is not null;

    /// <summary>Whether the core follows the system's memory warnings (it keeps decoded images, or code subscribed to <see cref="AppLifecycle.MemoryWarning"/>).</summary>
    public bool ObservesMemoryPressure => _memoryObserver is not null;

    /// <inheritdoc/>
    public void ObserveSuspension(Action<bool>? changed) => _suspensionObserver = changed;

    /// <inheritdoc/>
    public void ObserveMemoryPressure(Action<bool>? warned) => _memoryObserver = warned;

    /// <summary>
    /// The system suspends the application (the computer goes to sleep, the browser freezes the page) or resumes it, as
    /// its notice would: the core has done what the change asks before this returns. Raw: nothing else runs; see
    /// <see cref="UITest.Suspended"/>.
    /// </summary>
    /// <param name="suspended">Whether the application is suspended from now on.</param>
    public void SetSuspended(bool suspended)
    {
        if (IsSuspended == suspended)
            return;
        IsSuspended = suspended;
        _suspensionObserver?.Invoke(suspended);
    }

    /// <summary>The system warns that memory is short, as its notice would. Raw: nothing else runs; see <see cref="UITest.WarnMemory"/>.</summary>
    /// <param name="critical">Whether the system is about to end applications to free memory.</param>
    public void WarnMemory(bool critical) => _memoryObserver?.Invoke(critical);
}
