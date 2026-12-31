using Fuju.Graphics;
using Fuju.Linux.DBus;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// What the platform tells the core's lifecycle from the buses: logind's <c>PrepareForSleep</c> on the system bus and
/// the portal's <c>LowMemoryWarning</c> on the session bus, each sent by a stand-in on a private dbus-daemon.
/// </summary>
[TestClass]
public sealed class LifecycleTests
{
    /// <summary>
    /// Sends <paramref name="send"/> until <paramref name="arrived"/> holds: the platform adds its match rule without
    /// waiting for the bus, so the first signals may come before the bus routes them.
    /// </summary>
    private static bool SendUntil(LinuxPlatform platform, Action send, Func<bool> arrived)
    {
        long next = 0;
        return platform.Pump(() =>
        {
            if (arrived())
                return true;
            if (Environment.TickCount64 >= next)
            {
                send();
                next = Environment.TickCount64 + 50;
            }
            return false;
        }, 5000);
    }

    /// <summary>A window draws through the platform's connection, so it cannot outlive it.</summary>
    [TestMethod]
    [DataRow(LinuxBackend.Wayland)]
    [DataRow(LinuxBackend.X11)]
    public void TheEndOfThePlatformClosesTheWindowsStillOpen(LinuxBackend backend)
    {
        using DisplayServer server = backend == LinuxBackend.X11 ? new Xvfb() : new Sway();
        LinuxPlatform platform = new(null, backend, server.ConnectionName);
        RecordingEvents[] events = [new(), new()];
        foreach (RecordingEvents recorded in events)
        {
            recorded.Window = platform.CreateWindow(new WindowOptions("Fuju test", new Size(200, 100)), recorded);
            recorded.Window.RequestFrame();
        }
        Assert.IsTrue(platform.Pump(() => events.All(e => e.Frames > 0), 5000), "no frame was delivered");

        platform.Dispose();
        Assert.IsTrue(events.All(e => e.Closed), "closed before the connection, and told so");
        foreach (RecordingEvents recorded in events)
            recorded.Window!.Dispose();
    }

    [TestMethod]
    public void TheComputersSleepSuspendsTheApplicationUntilItWakesAndThePortalsWarningsArriveWithTheirLevel()
    {
        using Sway sway = new();
        using PrivateBus system = new();
        using PrivateBus session = new();
        using DBusConnection logind = DBusConnection.Open(system.Address, out string? error) ?? throw new InvalidOperationException(error);
        Assert.IsTrue(logind.RequestName("org.freedesktop.login1"));
        using DBusConnection portal = DBusConnection.Open(session.Address, out error) ?? throw new InvalidOperationException(error);
        using LinuxPlatform platform = new(null, LinuxBackend.Wayland, sway.ConnectionName)
        {
            SessionBusAddress = session.Address,
            SystemBusAddress = system.Address,
        };

        List<bool> sleep = [];
        platform.ObserveSuspension(sleep.Add);
        void PrepareForSleep(bool start)
        {
            logind.Body().Boolean(start);
            logind.Emit("/org/freedesktop/login1", "org.freedesktop.login1.Manager", "PrepareForSleep", "b");
        }
        Assert.IsTrue(SendUntil(platform, () => PrepareForSleep(true), () => sleep.Count > 0), "the sleep was not reported");
        Assert.IsTrue(SendUntil(platform, () => PrepareForSleep(false), () => sleep[^1] == false), "the wake was not reported");
        int wake = sleep.IndexOf(false);
        Assert.IsTrue(wake > 0 && sleep.Take(wake).All(start => start) && sleep.Skip(wake).All(start => !start),
            "the sleep is reported, then the wake");

        List<bool> warnings = [];
        platform.ObserveMemoryPressure(warnings.Add);
        void LowMemoryWarning(byte level)
        {
            portal.Body().Byte(level);
            portal.Emit("/org/freedesktop/portal/desktop", "org.freedesktop.portal.MemoryMonitor", "LowMemoryWarning", "y");
        }
        Assert.IsTrue(SendUntil(platform, () => LowMemoryWarning(50), () => warnings.Count > 0), "the warning was not reported");
        Assert.IsFalse(warnings[0], "level 50 is a warning");
        Assert.IsTrue(SendUntil(platform, () => LowMemoryWarning(255), () => warnings[^1]), "the critical warning was not reported");

        platform.ObserveSuspension(null);
        platform.ObserveMemoryPressure(null);
        int sleepReports = sleep.Count, warningReports = warnings.Count;
        PrepareForSleep(true);
        LowMemoryWarning(255);
        platform.Pump(() => false, 200);
        Assert.AreEqual(sleepReports, sleep.Count, "no report once suspension is no longer observed");
        Assert.AreEqual(warningReports, warnings.Count, "no report once memory pressure is no longer observed");
    }

    [TestMethod]
    public void TheSessionsEndAsThePortalAnnouncesItEndsTheApplicationAfterItsQuestionIsAnswered()
    {
        using Sway sway = new();
        using PrivateBus session = new();
        using PortalStandIn portal = new(session.Address);
        using LinuxPlatform platform = new(null, LinuxBackend.Wayland, sway.ConnectionName) { SessionBusAddress = session.Address };

        int ended = 0;
        platform.ObserveTermination(() => ended++);
        Assert.IsTrue(platform.Pump(() => portal.HasMonitor, 5000), "no session monitor was created");

        Assert.IsTrue(SendUntil(platform, () => portal.ChangeSessionState(2), () => !portal.EndResponses.IsEmpty), "the portal's question was not answered");
        Assert.AreEqual(0, ended, "the session is only asking");
        Assert.IsTrue(SendUntil(platform, () => portal.ChangeSessionState(3), () => ended > 0), "the session's end was not reported");

        platform.ObserveTermination(null);
        Assert.IsTrue(platform.Pump(() => !portal.ClosedSessions.IsEmpty, 5000), "the monitor's session was not closed");
        int reports = ended;
        portal.ChangeSessionState(3);
        platform.PumpIdle(200);
        Assert.AreEqual(reports, ended, "no report once termination is no longer observed");
    }
}
