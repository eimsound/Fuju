using System.Text;
using Fuju.Linux.Portal;
using Fuju.Linux.X11;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// File pickers through the XDG desktop portal's FileChooser, against <see cref="PortalStandIn"/> on a private
/// dbus-daemon, from real windows on Xvfb, headless sway and weston: the options and parent window sent, the request
/// followed from before the call, the results, the user's and the application's cancellation, and a missing portal.
/// </summary>
[TestClass]
public sealed class FilePickerTests
{
    private static readonly FileType Images = new("Images", "png", ".JPG");
    private static readonly FileType Everything = new("Everything");

    private static (LinuxPlatform Platform, X11Window Window) OpenX11(Xvfb x, PrivateBus bus)
    {
        (LinuxPlatform platform, X11Window window, _) = X11WindowTests.Open(x, 200, 150);
        platform.PortalBusAddress = bus.Address;
        return (platform, window);
    }

    private static T Await<T>(LinuxPlatform platform, Task<T> task)
    {
        Assert.IsTrue(platform.Pump(() => task.IsCompleted, 5000), "the dialog's task did not complete");
        return task.GetAwaiter().GetResult();
    }

    private static ChooserCall NextCall(LinuxPlatform platform, PortalStandIn portal, int count = 1)
    {
        Assert.IsTrue(platform.Pump(() => portal.Calls.Count >= count, 5000), "the portal was not called");
        return portal.Calls.ToArray()[count - 1];
    }

    private static string Bytes(object value) => Encoding.UTF8.GetString((byte[])value);

    private static string Hex(X11Window window) => "x11:" + window.Id.ToString("x", System.Globalization.CultureInfo.InvariantCulture);

    [TestMethod]
    public void AnOpenDialogSendsItsOptionsAndTheX11WindowAsParent()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using BusMonitor monitor = new(bus.Address);
        using PortalStandIn portal = new(bus.Address);
        portal.Response = 0;
        portal.Uris = ["file:///tmp/a%20b/x.png", "file://localhost/tmp/%C3%A9t%C3%A9.jpg", "https://example.com/y.png", "file:///tmp/z.txt"];
        (LinuxPlatform platform, X11Window window) = OpenX11(x, bus);
        using (platform)
        {
            Task<StorageItem[]?> task = window.PickAsync(FilePickerRequest.Create(FilePickerKind.Open, true, "Pick", [Images, Everything], FolderItem.FromPath("/tmp/a b")), default);
            StorageItem[]? items = Await(platform, task);
            ChooserCall call = NextCall(platform, portal);

            Assert.AreEqual("OpenFile", call.Member);
            Assert.AreEqual(Hex(window), call.ParentWindow);
            Assert.AreEqual("Pick", call.Title);
            string token = (string)call.Options["handle_token"];
            Assert.IsTrue(token.Length > 0 && token.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'), token);
            Assert.AreEqual(PortalStandIn.Predicted(platform.FilePickerPortal!.Bus.UniqueName, token), call.Handle);
            // The bus handled the match rule for the Response before the call.
            string sender = platform.FilePickerPortal!.Bus.UniqueName;
            // The monitor reads on a thread of its own and may still be behind the bus (seen once under load).
            platform.Pump(() => monitor.Calls.Any(c => c.Sender == sender && c.Member == "OpenFile"), 5000);
            var seen = monitor.Calls.Where(c => c.Sender == sender).ToList();
            int subscribed = seen.FindIndex(c => c.Member == "AddMatch" && c.Argument!.Contains("path='" + call.Handle + "'") && c.Argument.Contains("member='Response'"));
            int called = seen.FindIndex(c => c.Member == "OpenFile");
            Assert.IsTrue(subscribed >= 0 && called > subscribed,
                "subscribed at " + subscribed + ", called at " + called + ": " + string.Join("; ", seen.Select(c => c.Member)));
            Assert.IsTrue((bool)call.Options["modal"]);
            Assert.IsTrue((bool)call.Options["multiple"]);
            Assert.IsFalse(call.Options.ContainsKey("directory"));
            Assert.IsFalse(call.Options.ContainsKey("current_name"));
            Assert.AreEqual("/tmp/a b\0", Bytes(call.Options["current_folder"]));

            var filters = (List<object>)call.Options["filters"];
            Assert.HasCount(2, filters);
            AssertFilter(filters[0], "Images", "*.[pP][nN][gG]", "*.[jJ][pP][gG]");
            AssertFilter(filters[1], "Everything", "*");
            AssertFilter(call.Options["current_filter"], "Images", "*.[pP][nN][gG]", "*.[jJ][pP][gG]");

            // The Response came before the call's reply: only a subscription made before the call sees it.
            Assert.IsNotNull(items);
            CollectionAssert.AreEqual(new[] { "/tmp/a b/x.png", "/tmp/été.jpg", "/tmp/z.txt" }, items.Select(i => i.LocalPath).ToArray(),
                "file URIs become paths; others are left out");
            Assert.AreEqual("été.jpg", items[1].Name);
            Assert.AreEqual(0, platform.FilePickerPortal!.PendingRequests);
            Assert.IsEmpty(portal.Closed);
        }
    }

    private static void AssertFilter(object filter, string name, params string[] patterns)
    {
        var fields = (object[])filter;
        Assert.AreEqual(name, fields[0]);
        var list = (List<object>)fields[1];
        Assert.HasCount(patterns.Length, list);
        for (int i = 0; i < patterns.Length; i++)
        {
            var pattern = (object[])list[i];
            Assert.AreEqual(0u, pattern[0], "a glob");
            Assert.AreEqual(patterns[i], pattern[1]);
        }
    }

    [TestMethod]
    public void AnotherHandleThanThePredictedOneIsFollowed()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using PortalStandIn portal = new(bus.Address) { Answer = ChooserAnswer.ReplyWithOtherHandle };
        (LinuxPlatform platform, X11Window window) = OpenX11(x, bus);
        using (platform)
        {
            Task<StorageItem[]?> task = window.PickAsync(FilePickerRequest.Create(FilePickerKind.Open), default);
            ChooserCall call = NextCall(platform, portal);
            DesktopPortal dialogs = platform.FilePickerPortal!;
            Assert.IsTrue(platform.Pump(() => dialogs.IsSubscribed(call.Handle), 5000), "the returned handle was not followed");
            Assert.AreEqual(1, dialogs.PendingRequests, "the predicted one was dropped");
            // A call answered after the match rule was sent: the bus has added the rule by then.
            Assert.IsNotNull(dialogs.Bus.CallAndWait("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "GetId", "", 5000));

            portal.Respond(call.Handle, 0, "file:///tmp/other");
            Assert.AreEqual("/tmp/other", Await(platform, task)!.Single().LocalPath);
        }
    }

    [TestMethod]
    public void ABusThatGoesAwayFailsTheDialogAndTheNextOneReconnects()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using PortalStandIn portal = new(bus.Address) { Answer = ChooserAnswer.ReplyOnly };
        (LinuxPlatform platform, X11Window window) = OpenX11(x, bus);
        using (platform)
        {
            Task<StorageItem[]?> task = window.PickAsync(FilePickerRequest.Create(FilePickerKind.Open), default);
            NextCall(platform, portal);
            DesktopPortal first = platform.FilePickerPortal!;
            bus.Kill();
            Assert.IsTrue(platform.Pump(() => task.IsCompleted, 5000));
            Assert.IsInstanceOfType<IOException>(task.Exception!.InnerException);
            Assert.IsFalse(first.IsOpen);
            Assert.IsFalse(window.SupportsFilePicker(FilePickerKind.Open), "a new connection is tried, and there is no bus now");
            Task<StorageItem[]?> next = window.PickAsync(FilePickerRequest.Create(FilePickerKind.Open), default);
            Assert.IsTrue(next.IsCompletedSuccessfully);
            Assert.IsNull(next.Result, "without a portal the picker shows nothing and returns as cancelled");
        }
    }

    [TestMethod]
    public void OnSwayTheParentIsAnXdgForeignHandle()
    {
        using Sway sway = new();
        using PrivateBus bus = new();
        using PortalStandIn portal = new(bus.Address);
        portal.Uris = ["file:///tmp/w"];
        (LinuxPlatform platform, IPlatformWindow window, _) = WaylandWindowTests.Open(sway, 200, 150);
        platform.PortalBusAddress = bus.Address;
        using (platform)
        {
            var dialogs = (IPlatformFilePicker)window;
            Assert.AreEqual("/tmp/w", Await(platform, dialogs.PickAsync(FilePickerRequest.Create(FilePickerKind.Open), default))!.Single().LocalPath);
            string parent = NextCall(platform, portal).ParentWindow;
            Assert.StartsWith("wayland:", parent);
            Assert.IsGreaterThan("wayland:".Length, parent.Length, "the compositor's handle: " + parent);

            // Each dialog has an export of its own, destroyed when it ends.
            Await(platform, dialogs.PickAsync(FilePickerRequest.Create(FilePickerKind.Save), default));
            string second = NextCall(platform, portal, 2).ParentWindow;
            Assert.StartsWith("wayland:", second);
            Assert.AreNotEqual(parent, second);
        }
    }

    [TestMethod]
    public void TheCoresFilePickerGoesThroughThePortalAndClosesWithItsWindow()
    {
        using Sway sway = new();
        using PrivateBus bus = new();
        using PortalStandIn portal = new(bus.Address);
        portal.Uris = ["file:///tmp/core.txt"];
        using LinuxPlatform platform = new(null, LinuxBackend.Wayland, sway.ConnectionName) { PortalBusAddress = bus.Address };
        WindowHost host = WindowHost.Open(platform, new Window("Dialogs", new Size(160, 120), () => Stack().Width(20).Height(20)));
        try
        {
            Task<FileItem?> open = FilePicker.PickFile(new FilePickerOptions { Owner = host.AppWindow, Title = "Core" });
            Assert.AreEqual("/tmp/core.txt", Await(platform, open)!.LocalPath);
            Assert.AreEqual("Core", NextCall(platform, portal).Title);

            portal.Answer = ChooserAnswer.ReplyOnly;
            Task<FileItem?> save = FilePicker.Save(new SaveFileOptions { Owner = host.AppWindow, SuggestedName = "x.txt" }, "x");
            ChooserCall call = NextCall(platform, portal, 2);
            host.Close();
            Assert.IsTrue(platform.Pump(() => save.IsCompleted, 5000));
            Assert.IsTrue(save.IsCanceled, "closing the window cancels its dialog");
            Assert.IsTrue(platform.Pump(() => portal.Closed.Contains(call.Handle), 5000), "and closes the request");
        }
        finally
        {
            if (!host.IsClosed)
                host.Close();
        }
    }
}
