using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace Fuju.Windows.Tests.Support;

/// <summary>
/// Whether the tests run in the logged-on user's interactive desktop session.
/// </summary>
/// <remarks>
/// A process started over SSH runs in session 0, on a non-interactive window station: a Direct3D device
/// works there, but no swap chain can be created and nothing is visible. Tests that need a real window
/// call <see cref="Require"/> and fail unless run in the logged-on user's desktop session.
/// </remarks>
internal static unsafe partial class InteractiveSession
{
    [LibraryImport("kernel32")]
    private static partial uint GetCurrentProcessId();

    [LibraryImport("kernel32")]
    private static partial int ProcessIdToSessionId(uint processId, uint* sessionId);

    [LibraryImport("user32")]
    private static partial nint GetProcessWindowStation();

    [LibraryImport("user32")]
    private static partial int GetUserObjectInformationW(nint handle, int index, void* info, uint length, uint* needed);

    private const int UoiName = 2;

    /// <summary>The session the process runs in.</summary>
    public static uint SessionId { get; } = ReadSessionId();

    /// <summary>The name of the process's window station; <c>WinSta0</c> is the interactive one.</summary>
    public static string WindowStation { get; } = ReadWindowStation();

    /// <summary>Whether windows can be shown and presented to.</summary>
    public static bool IsInteractive => SessionId != 0 && string.Equals(WindowStation, "WinSta0", StringComparison.OrdinalIgnoreCase);

    /// <summary>Fails loudly unless the test runs in the interactive session.</summary>
    public static void Require()
    {
        if (!IsInteractive)
        {
            Assert.Fail("Needs the interactive desktop session (this process runs in session " + SessionId +
                ", window station " + WindowStation + ", where no swap chain can be created); run the tests in the logged-on user's desktop session.");
        }
    }

    private static uint ReadSessionId()
    {
        uint session;
        return ProcessIdToSessionId(GetCurrentProcessId(), &session) != 0 ? session : 0;
    }

    private static string ReadWindowStation()
    {
        char* name = stackalloc char[256];
        uint needed;
        return GetUserObjectInformationW(GetProcessWindowStation(), UoiName, name, 512, &needed) != 0 ? new string(name) : "";
    }
}

/// <summary>Runs test code on a thread of its own, which becomes the UI thread of the platforms created there. Nothing opened there is seen (<see cref="Unseen"/>).</summary>
internal static class UiThread
{
    /// <summary>Runs <paramref name="body"/> on a new thread, waits for it and rethrows what it throws.</summary>
    public static void Run(Action body, int timeoutSeconds = 60)
    {
        ExceptionDispatchInfo? failure = null;
        Thread thread = new(() =>
        {
            try
            {
                Unseen.Install();
                body();
            }
            catch (Exception e)
            {
                failure = ExceptionDispatchInfo.Capture(e);
            }
        })
        {
            IsBackground = true,
            Name = "Test UI thread",
        };
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(timeoutSeconds)))
            Assert.Fail("The UI thread did not finish within " + timeoutSeconds + " s.");
        failure?.Throw();
    }
}
