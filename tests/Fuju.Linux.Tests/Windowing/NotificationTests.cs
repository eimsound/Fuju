using Fuju.Imaging;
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

        public int Button = -1;

        public void OnActivated() => Activations++;

        public void OnButtonInvoked(int index) => Button = index;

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

    private static NotificationRequest Rich(LinuxPlatform platform) => new("Title")
    {
        Body = "a < b & c",
        // Half-transparent red beside opaque blue, premultiplied.
        Image = platform.PrepareNotificationImage(new DecodedImage(2, 1, 2, 1, [new ImageFrame([128, 0, 0, 128, 0, 0, 255, 255], 0)])),
        Buttons = [new NotificationButton("Open"), new NotificationButton("Mute")],
    };

    [TestMethod]
    public void TheServiceGetsThePictureAndTheButtonsAndAButtonIsReportedOnce()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using NotificationStandIn service = new(bus.Address) { Capabilities = ["actions", "body", "body-markup", "icon-static"] };
        using LinuxPlatform platform = Open(x, bus.Address);
        IPlatformNotifications notifications = platform;
        Assert.IsTrue(notifications.CanShowNotifications);
        Assert.IsTrue(notifications.ShowsNotificationImages);
        Assert.AreEqual(3, notifications.MaximumNotificationButtons);

        var events = new Events();
        notifications.ShowNotification(Rich(platform), events);
        NotificationCall call = NextCall(platform, service);
        Assert.AreEqual("a &lt; b &amp; c", call.Body, "the service reads markup");
        CollectionAssert.AreEqual(new[] { "default", "", "0", "Open", "1", "Mute" }, call.Actions);
        var image = call.Image!.Value;
        Assert.AreEqual((2, 1, 8, true, 8, 4), (image.Width, image.Height, image.Stride, image.Alpha, image.Bits, image.Channels));
        CollectionAssert.AreEqual(new byte[] { 255, 0, 0, 128, 0, 0, 255, 255 }, image.Data, "straight alpha");

        Assert.IsTrue(platform.Pump(() => platform.Notifications.Tracked == 1, 5000));
        service.InvokeAction(call.Id, "1");
        Assert.IsTrue(platform.Pump(() => events.Button == 1, 5000));
        service.InvokeAction(call.Id, "0");
        service.InvokeAction(call.Id, "default");
        platform.Pump(() => false, 200);
        Assert.AreEqual(1, events.Button, "answered once");
        Assert.AreEqual(0, events.Activations);
    }

    [TestMethod]
    public void AServiceWithoutPicturesOrButtonsSaysSo()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using NotificationStandIn service = new(bus.Address) { Capabilities = ["body"] };
        using LinuxPlatform platform = Open(x, bus.Address);
        IPlatformNotifications notifications = platform;
        Assert.IsTrue(notifications.CanShowNotifications);
        Assert.IsFalse(notifications.ShowsNotificationImages);
        Assert.AreEqual(0, notifications.MaximumNotificationButtons);
        notifications.ShowNotification("Title", "a < b", new Events());
        Assert.AreEqual("a < b", NextCall(platform, service).Body, "plain text");
    }

    [TestMethod]
    public void ThePortalGetsThePictureAsASquareIconAndTheButtons()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using NotificationStandIn portal = new(bus.Address, portal: true);
        using LinuxPlatform platform = Open(x, bus.Address, portal: true);
        IPlatformNotifications notifications = platform;
        Assert.IsTrue(notifications.ShowsNotificationImages);
        Assert.AreEqual(3, notifications.MaximumNotificationButtons);

        var events = new Events();
        notifications.ShowNotification(Rich(platform), events);
        NotificationCall call = NextCall(platform, portal);
        Assert.AreEqual("a < b & c", call.Body);
        CollectionAssert.AreEqual(new[] { "0", "Open", "1", "Mute" }, call.Actions);
        Assert.AreEqual("bytes ay", call.Hints["icon"]);
        byte[] png = call.Image!.Value.Data;
        CollectionAssert.AreEqual(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }, png[..4]);
        CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 2, 0, 0, 0, 2 }, png[16..24], "a square");

        portal.InvokePortalAction(call.Key, "0");
        Assert.IsTrue(platform.Pump(() => events.Button == 0, 5000));
    }
}
