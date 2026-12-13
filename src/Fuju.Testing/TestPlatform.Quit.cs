namespace Fuju.Testing;

public sealed partial class TestPlatform
{
    private Action? _quitObserver;

    /// <summary>Whether the core is routing the system's quit requests to the application (a window that asks before closing is open).</summary>
    public bool ObservesQuitRequests => _quitObserver is not null;

    /// <inheritdoc/>
    public void ObserveQuitRequests(Action? requested) => _quitObserver = requested;

    /// <summary>
    /// Whether the platform behaves as macOS: the application runs on after its last window closes, and has a Dock
    /// (<see cref="Platform.IPlatform.RunsWithoutWindows"/>, <see cref="Platform.IPlatform.HasDock"/>). <see langword="false"/> by default,
    /// as on Windows and Linux.
    /// </summary>
    public bool BehavesAsMacOS { get; set; }

    /// <inheritdoc/>
    public bool RunsWithoutWindows => BehavesAsMacOS;

    /// <inheritdoc/>
    public bool HasDock => BehavesAsMacOS;

    /// <summary>Whether the application is shown in the Dock, as the core last set it (<see langword="true"/> until then).</summary>
    public bool ShowsInDock { get; private set; } = true;

    /// <inheritdoc/>
    public void SetShowsInDock(bool shows) => ShowsInDock = shows;

    private Func<bool>? _reopenObserver;

    /// <summary>Whether the core is routing the system's requests to show the application to its hidden windows (a window has been hidden).</summary>
    public bool ObservesReopenRequests => _reopenObserver is not null;

    /// <inheritdoc/>
    public void ObserveReopenRequests(Func<bool>? requested) => _reopenObserver = requested;

    /// <summary>
    /// Asks for the application as the system does when none of its windows shows (a click on its Dock icon on macOS).
    /// Returns whether the application showed a window; <see langword="false"/> while the core does not observe these
    /// requests.
    /// </summary>
    public bool RequestReopenFromSystem() => _reopenObserver?.Invoke() ?? false;

    /// <summary>
    /// Asks the application to quit as the system would (Cmd+Q on macOS, a log-off on Windows): through the core while it
    /// observes quit requests, otherwise by ending the event loop as a platform does on its own.
    /// </summary>
    public void RequestQuitFromSystem()
    {
        if (_quitObserver is { } observer)
            observer();
        else
            Quit();
    }

    private Action? _terminationObserver;

    /// <summary>Whether the core listens for the system ending the application (while an application runs).</summary>
    public bool ObservesTermination => _terminationObserver is not null;

    /// <inheritdoc/>
    public void ObserveTermination(Action? terminating) => _terminationObserver = terminating;

    /// <summary>
    /// Ends the application as the system does without asking it (the session ending, a termination signal, the page
    /// unloading): the application has ended when this returns (<see cref="App.Ending"/> raised, its windows closed),
    /// and the event loop ends as after <see cref="Platform.IPlatform.Quit"/>. Does nothing while no application runs.
    /// </summary>
    public void TerminateFromSystem()
    {
        if (_terminationObserver is not { } observer)
            return;
        observer();
        Quit();
    }
}
