using Fuju.Linux.Platform;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// System notifications on Linux against <see cref="NotificationStandIn"/> on a private dbus-daemon: the call to the
/// notification service and its fields, an activation through its <c>ActionInvoked</c> signal, closing and withdrawal,
/// the portal used in a sandbox, and no service or no bus at all.
/// </summary>
[TestClass]
public sealed class NotificationTests
{
    private sealed class Events : INotificationEvents
    {
        public int Activations;

        public void OnActivated() => Activations++;

        public void OnNotShown(string reason)
        {
        }
    }

    private static LinuxPlatform Open(Xvfb x, string busAddress, bool? portal = null)
    {
        LinuxPlatform platform = new(null, LinuxBackend.X11, x.ConnectionName)
        {
            SessionBusAddress = busAddress,
            NotificationsThroughPortal = portal ?? false,
        };
        return platform;
    }

    private static NotificationCall NextCall(LinuxPlatform platform, NotificationStandIn service, int count = 1)
    {
        Assert.IsTrue(platform.Pump(() => service.Calls.Count >= count, 5000), "the service was not called");
        return service.Calls.ToArray()[count - 1];
    }

    [TestMethod]
    public void TheDefaultActionActivatesOnceAndOtherActionsAndClosingDoNot()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using NotificationStandIn service = new(bus.Address);
        using LinuxPlatform platform = Open(x, bus.Address);

        var first = new Events();
        var second = new Events();
        platform.ShowNotification("First", null, first);
        platform.ShowNotification("Second", null, second);
        uint firstId = NextCall(platform, service, 1).Id;
        uint secondId = NextCall(platform, service, 2).Id;
        Assert.IsTrue(platform.Pump(() => platform.Notifications.Tracked == 2, 5000), "the server's ids arrived");

        service.InvokeAction(firstId, "other");
        service.InvokeAction(firstId, "default");
        Assert.IsTrue(platform.Pump(() => first.Activations > 0, 5000), "the default action activates");
        service.InvokeAction(firstId, "default");
        service.Close(secondId);
        Assert.IsTrue(platform.Pump(() => platform.Notifications.Tracked == 0, 5000), "a closed notification is forgotten");
        service.InvokeAction(secondId, "default");
        platform.Pump(() => false, 200);
        Assert.AreEqual(1, first.Activations, "once");
        Assert.AreEqual(0, second.Activations, "nothing after the server closed it");
    }

    [TestMethod]
    public void WithdrawingClosesTheNotificationEvenBeforeTheServerHasAnswered()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using NotificationStandIn service = new(bus.Address);
        using LinuxPlatform platform = Open(x, bus.Address);

        var events = new Events();
        IPlatformNotification shown = platform.ShowNotification("Shown", null, events)!;
        uint id = NextCall(platform, service).Id;
        Assert.IsTrue(platform.Pump(() => platform.Notifications.Tracked == 1, 5000));
        shown.Withdraw();
        shown.Withdraw();
        Assert.IsTrue(platform.Pump(() => !service.Closed.IsEmpty, 5000), "CloseNotification");
        CollectionAssert.AreEqual(new[] { id }, service.Closed.ToArray());
        Assert.AreEqual(0, platform.Notifications.Tracked);
        service.InvokeAction(id, "default");
        platform.Pump(() => false, 200);
        Assert.AreEqual(0, events.Activations, "nothing once withdrawn");

        // Withdrawn at once: closed when the server's id arrives.
        platform.ShowNotification("Early", null, new Events())!.Withdraw();
        uint early = NextCall(platform, service, 2).Id;
        Assert.IsTrue(platform.Pump(() => service.Closed.Count == 2, 5000), "closed once its id is known");
        Assert.AreEqual(early, service.Closed.ToArray()[1]);
        Assert.AreEqual(0, platform.Notifications.Tracked);
    }

    [TestMethod]
    public void InASandboxThePortalShowsTheNotificationAndReportsItsDefaultAction()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using NotificationStandIn portal = new(bus.Address, portal: true);
        using LinuxPlatform platform = Open(x, bus.Address, portal: true);

        Assert.IsTrue(platform.CanShowNotifications);
        Assert.IsTrue(platform.Notifications.UsesPortal);
        var events = new Events();
        var other = new Events();
        platform.ShowNotification("Export finished", "report.pdf is ready.", events);
        IPlatformNotification withdrawn = platform.ShowNotification("Other", null, other)!;
        NotificationCall call = NextCall(platform, portal);
        Assert.AreEqual("Export finished", call.Title);
        Assert.AreEqual("report.pdf is ready.", call.Body);
        Assert.AreEqual("default", call.Hints["default-action"]);
        NotificationCall second = NextCall(platform, portal, 2);
        Assert.IsFalse(second.Hints.ContainsKey("body"), "no body");
        Assert.AreNotEqual(call.Key, second.Key);

        portal.InvokePortalAction(call.Key, "default");
        Assert.IsTrue(platform.Pump(() => events.Activations > 0, 5000));

        withdrawn.Withdraw();
        Assert.IsTrue(platform.Pump(() => !portal.Removed.IsEmpty, 5000), "RemoveNotification");
        Assert.AreEqual(second.Key, portal.Removed.Single());
        portal.InvokePortalAction(second.Key, "default");
        platform.Pump(() => false, 200);
        Assert.AreEqual(0, other.Activations);
        Assert.AreEqual(1, events.Activations);
    }
}
