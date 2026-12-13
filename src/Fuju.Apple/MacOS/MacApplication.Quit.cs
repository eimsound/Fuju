using Fuju.Apple.Interop;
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

    private static class QuitSel // Its own selectors, so that they are made when the system first asks the application to quit.
    {
        internal static readonly nint SharedAppleEventManager = ObjC.Sel("sharedAppleEventManager"u8);
        internal static readonly nint CurrentAppleEvent = ObjC.Sel("currentAppleEvent"u8);
        internal static readonly nint AttributeDescriptorForKeyword = ObjC.Sel("attributeDescriptorForKeyword:"u8);
        internal static readonly nint EnumCodeValue = ObjC.Sel("enumCodeValue"u8);
    }

    private const uint QuitReasonKeyword = 0x7768793F; // kAEQuitReason, 'why?'

    private Action? _terminationObserver;
    private Fuju.Lifecycle.TerminationSignals? _signals;

    /// <summary>The core's callback that ends the application when the system does; see <see cref="IPlatform.ObserveTermination"/>.</summary>
    internal void ObserveTermination(Action? terminating)
    {
        _terminationObserver = terminating;
        _signals?.Dispose();
        _signals = terminating is null ? null : new Fuju.Lifecycle.TerminationSignals(Interop.MainThreadQueue.Post, OnTerminationSignal);
    }

    /// <summary>A termination signal, on the main thread: the application ends, then the event loop, so that <see cref="IPlatform.Run"/> returns.</summary>
    private void OnTerminationSignal()
    {
        _terminationObserver?.Invoke();
        RequestStop();
    }

    /// <summary>
    /// Whether the quit request being handled comes from the end of the user's session: the quit event the login
    /// window sends carries a reason (<c>kAEQuitReason</c>: log out, restart, shut down), one from the user's Cmd+Q or
    /// the Dock none.
    /// </summary>
    private static bool SessionIsEnding()
    {
        nint manager = Msg.Id(ObjC.Class("NSAppleEventManager"u8), QuitSel.SharedAppleEventManager);
        nint current = manager == 0 ? 0 : Msg.Id(manager, QuitSel.CurrentAppleEvent);
        nint reason = current == 0 ? 0 : Msg.IdForCode(current, QuitSel.AttributeDescriptorForKeyword, QuitReasonKeyword);
        return reason != 0 && Msg.Code(reason, QuitSel.EnumCodeValue) != 0;
    }

    /// <summary>
    /// <c>applicationShouldTerminate:</c>: Cmd+Q, the application menu's or the Dock's Quit, a log-out. Returns whether
    /// AppKit is to end the process now (<c>NSTerminateNow</c>): at the end of the user's session, once the application
    /// has ended inside this call.
    /// </summary>
    internal bool OnTerminateRequested()
    {
        if (QuitObserver is { } observer)
        {
            Interop.MainThreadQueue.Post(observer); // After AppKit's terminate: has returned.
            return false;
        }

        if (_terminationObserver is { } terminating && SessionIsEnding())
        {
            // Refusing would stop the user's log-out, and the event loop's end would come too late: the application
            // ends here, and AppKit exits the process, which lets the session end.
            terminating();
            return true;
        }

        Quit();
        return false;
    }
}
