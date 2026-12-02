using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// The end of the user's session (log-off, restart, shutdown) while the core observes quit requests
/// (<see cref="IPlatform.ObserveQuitRequests"/>).
/// </summary>
/// <remarks>
/// <para>
/// <c>WM_QUERYENDSESSION</c> must be answered at once, so the window answers <c>FALSE</c> with a shutdown-block reason
/// (shown by the system's "these apps are preventing shutdown" screen), and the core asks the application's windows
/// from a posted callback; every top-level window receives the message, and only the first asks. If the windows
/// agree, the core quits and the windows are destroyed, which removes the reason, and the user's shutdown goes on
/// (the system's screen proceeds once nothing blocks it, or the user chooses to shut down anyway). If one refuses, the
/// reason stays until the system reports with <c>WM_ENDSESSION</c> that the session is not ending. A critical end
/// (<c>ENDSESSION_CRITICAL</c>) cannot be refused and is let through.
/// </para>
/// <para>
/// Without an observer the window lets the session end, as before: <c>DefWindowProc</c> answers <c>TRUE</c>, and none of
/// this is in the application.
/// </para>
/// </remarks>
internal sealed unsafe partial class Win32Window
{
    internal static SessionEndHandler CreateSessionEnd(WindowsPlatform platform, Action observer) => new SessionEnd(platform, observer);

    /// <summary>Answers <c>WM_QUERYENDSESSION</c> and <c>WM_ENDSESSION</c>.</summary>
    internal abstract class SessionEndHandler
    {
        public abstract nint Handle(nint window, uint message, nint wParam, nint lParam);
    }

    private sealed class SessionEnd(WindowsPlatform platform, Action observer) : SessionEndHandler
    {
        private bool _asked; // One question per WM_QUERYENDSESSION broadcast, whichever window gets it first.

        public override nint Handle(nint window, uint message, nint wParam, nint lParam)
        {
            if (message == User32.WM_ENDSESSION)
            {
                if (wParam == 0)
                {
                    _asked = false; // The session goes on.
                    User32.ShutdownBlockReasonDestroy(window);
                }

                return 0;
            }

            if (((nuint)lParam & User32.ENDSESSION_CRITICAL) != 0)
                return 1;
            User32.ShutdownBlockReasonCreate(window, "Asking whether to save changes");
            if (!_asked)
            {
                _asked = true;
                platform.Post(() =>
                {
                    _asked = false;
                    observer();
                });
            }

            return 0;
        }
    }
}
