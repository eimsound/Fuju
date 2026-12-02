using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>Quit requests from the system (<c>applicationShouldTerminate:</c>) while the core observes them.</summary>
/// <remarks>
/// <para>
/// Without an observer, a request ends the event loop at once, as it always has. With one (the core sets it while a
/// window that asks before closing is open; see <see cref="IPlatform.ObserveQuitRequests"/>), the request is refused
/// with <c>NSTerminateCancel</c> and the observer runs from the main queue right after, so that the application asks its
/// windows (a dialog may wait for the user) and calls <see cref="IPlatform.Quit"/> if they agree.
/// </para>
/// <para>
/// Refusing rather than answering <c>NSTerminateLater</c> keeps <see cref="IPlatform.Run"/> returning normally: a
/// later <c>replyToApplicationShouldTerminate:YES</c> would make AppKit end the process inside <c>terminate:</c>,
/// skipping the application's own shutdown. The cost is that a log-out or restart the application agrees to has been
/// cancelled by then, and the user starts it again; that is how the platform has always answered (the loop's end was a
/// cancel too).
/// </para>
/// </remarks>
internal sealed partial class MacApplication
{
    /// <summary>The core's callback for quit requests, or <see langword="null"/>.</summary>
    internal Action? QuitObserver { get; set; }

    /// <summary>The core's callback for the Dock's reopen request, or <see langword="null"/>; see <see cref="IPlatform.ObserveReopenRequests"/>.</summary>
    internal Func<bool>? ReopenObserver { get; set; }

    /// <summary>
    /// <c>applicationShouldHandleReopen:hasVisibleWindows:</c>: the user clicked the Dock icon (or opened the running
    /// application again from the Finder). With none of the application's windows on the screen, the core shows the window
    /// the application hid, as applications whose window closes to the menu bar or the Dock do; returns whether it did,
    /// in which case AppKit does nothing more. Otherwise AppKit does what it does by itself: it deminiaturises a
    /// minimised window.
    /// </summary>
    /// <remarks>
    /// AppKit's own <c>hasVisibleWindows</c> also counts windows that are not the application's content (a status item's),
    /// so the application's windows are looked at instead: a window counts unless it is hidden by the application.
    /// </remarks>
    internal bool OnReopenRequested()
    {
        if (ReopenObserver is not { } observer)
            return false;
        for (int i = 0; i < _windows.Count; i++)
        {
            MacWindow window = _windows[i];
            if (!window.IsPopup && !window.IsHiddenByApplication)
                return false;
        }

        return observer();
    }

    /// <summary><c>applicationShouldTerminate:</c>: Cmd+Q, the application menu's or the Dock's Quit, a log-out.</summary>
    internal void OnTerminateRequested()
    {
        if (QuitObserver is { } observer)
            Interop.MainThreadQueue.Post(observer); // After AppKit's terminate: has returned.
        else
            Quit();
    }
}
