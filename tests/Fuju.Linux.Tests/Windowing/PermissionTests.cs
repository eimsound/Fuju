using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// The camera and the location as the desktop portal asks for them, against <see cref="PortalStandIn"/> on a private
/// dbus-daemon.
/// </summary>
[TestClass]
public sealed class PermissionTests
{
    private static PermissionStatus Ask(LinuxPlatform platform, PermissionSource source)
    {
        Task<PermissionStatus> asked = source.RequestAsync();
        Assert.IsTrue(platform.Pump(() => asked.IsCompleted, 10000), "the request did not complete");
        return asked.GetAwaiter().GetResult();
    }

    [TestMethod]
    public void ThePortalAsksForTheCameraAndTheLocationInASandboxAndTheLocationsSessionIsClosed()
    {
        using Sway sway = new();
        using PrivateBus bus = new();
        using PortalStandIn portal = new(bus.Address);
        using LinuxPlatform outside = new(null, LinuxBackend.Wayland, sway.ConnectionName) { PermissionsThroughPortal = false };
        Assert.IsNull(((IPlatformPermissionSources)outside).Camera, "outside a sandbox Linux asks nothing");

        using LinuxPlatform platform = new(null, LinuxBackend.Wayland, sway.ConnectionName)
        {
            PortalBusAddress = bus.Address,
            PermissionsThroughPortal = true,
        };
        PermissionSource camera = ((IPlatformPermissionSources)platform).Camera!;
        PermissionSource location = ((IPlatformPermissionSources)platform).Location!;
        Assert.AreEqual(PermissionStatus.NotDetermined, camera.Query(), "the portal cannot be read without asking");

        portal.Response = 0;
        Assert.AreEqual(PermissionStatus.Granted, Ask(platform, camera));
        Assert.AreEqual(PermissionStatus.Granted, camera.Query());
        portal.Response = 1;
        Assert.AreEqual(PermissionStatus.Denied, Ask(platform, camera));

        portal.Response = 0;
        Assert.AreEqual(PermissionStatus.Granted, Ask(platform, location));
        string[] calls = [.. portal.AccessCalls];
        Assert.AreEqual("CreateSession", calls[^2]);
        StringAssert.StartsWith(calls[^1], "Start /org/freedesktop/portal/desktop/session/");
        Assert.IsTrue(platform.Pump(() => !portal.ClosedSessions.IsEmpty, 5000), "the location session was left open");
        Assert.AreEqual(calls[^1]["Start ".Length..], portal.ClosedSessions.Single());

        portal.Answer = ChooserAnswer.Error;
        Assert.AreEqual(PermissionStatus.Denied, Ask(platform, location), "the portal refused the call");
        Assert.AreEqual(0, platform.FilePickerPortal!.PendingRequests);
    }
}
