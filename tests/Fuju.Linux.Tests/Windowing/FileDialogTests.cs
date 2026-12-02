using System.Diagnostics;
using System.Text;
using Fuju.Linux.Portal;
using Fuju.Linux.X11;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// File dialogs through the XDG desktop portal's FileChooser, against <see cref="FileChooserStandIn"/> on a private
/// dbus-daemon, from real windows on Xvfb, headless sway and weston: the options and parent window sent, the request
/// followed from before the call, the results, the user's and the application's cancellation, and a missing portal.
/// </summary>
[TestClass]
public sealed class FileDialogTests
{
    private static readonly FileFilter Images = new("Images", "png", ".JPG");
    private static readonly FileFilter Everything = new("Everything", "*");

    private static (LinuxPlatform Platform, X11Window Window) OpenX11(Xvfb x, PortalBus bus)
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

    private static ChooserCall NextCall(LinuxPlatform platform, FileChooserStandIn portal, int count = 1)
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
        using PortalBus bus = new();
        using BusMonitor monitor = new(bus.Address);
        using FileChooserStandIn portal = new(bus.Address);
        portal.Response = 0;
        portal.Uris = ["file:///tmp/a%20b/x.png", "file://localhost/tmp/%C3%A9t%C3%A9.jpg", "https://example.com/y.png", "file:///tmp/z.txt"];
        (LinuxPlatform platform, X11Window window) = OpenX11(x, bus);
        using (platform)
        {
            Task<FileItem[]?> task = window.ShowFileDialogAsync(FileDialogKind.Open, true,
                new FileDialogOptions { Title = "Pick", Filters = [Images, Everything], Folder = "/tmp/a b" }, default);
            FileItem[]? items = Await(platform, task);
            ChooserCall call = NextCall(platform, portal);

            Assert.AreEqual("OpenFile", call.Member);
            Assert.AreEqual(Hex(window), call.ParentWindow);
            Assert.AreEqual("Pick", call.Title);
            string token = (string)call.Options["handle_token"];
            Assert.IsTrue(token.Length > 0 && token.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'), token);
            Assert.AreEqual(FileChooserStandIn.Predicted(platform.FileDialogPortal.Bus.UniqueName, token), call.Handle);
            // The bus handled the match rule for the Response before the call.
            string sender = platform.FileDialogPortal.Bus.UniqueName;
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
            CollectionAssert.AreEqual(new[] { "/tmp/a b/x.png", "/tmp/été.jpg", "/tmp/z.txt" }, items.Select(i => i.Path).ToArray(),
                "file URIs become paths; others are left out");
            Assert.AreEqual("été.jpg", items[1].Name);
            Assert.AreEqual(0, platform.FileDialogPortal.PendingRequests);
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
    public void ASaveDialogSuggestsANameAndAFolder()
    {
        using Xvfb x = new();
        using PortalBus bus = new();
        using FileChooserStandIn portal = new(bus.Address);
        portal.Uris = ["file:///home/u/report%231.txt"];
        (LinuxPlatform platform, X11Window window) = OpenX11(x, bus);
        using (platform)
        {
            FileItem[]? items = Await(platform, window.ShowFileDialogAsync(FileDialogKind.Save, true,
                new FileDialogOptions { DefaultName = "report.txt", Folder = "/home/u", Filters = [new FileFilter("Text", "txt")] }, default));
            ChooserCall call = NextCall(platform, portal);
            Assert.AreEqual("SaveFile", call.Member);
            Assert.AreEqual("", call.Title, "the back end's own title");
            Assert.AreEqual("report.txt", call.Options["current_name"]);
            Assert.AreEqual("/home/u\0", Bytes(call.Options["current_folder"]));
            Assert.IsFalse(call.Options.ContainsKey("multiple"), "a save dialog chooses one file");
            Assert.IsFalse(call.Options.ContainsKey("directory"));
            AssertFilter(((List<object>)call.Options["filters"])[0], "Text", "*.[tT][xX][tT]");
            Assert.AreEqual("/home/u/report#1.txt", items!.Single().Path);
        }
    }

    [TestMethod]
    public void AFolderDialogAsksForDirectoriesWithoutFilters()
    {
        using Xvfb x = new();
        using PortalBus bus = new();
        using FileChooserStandIn portal = new(bus.Address);
        portal.Uris = ["file:///srv/one", "file:///srv/two/"];
        (LinuxPlatform platform, X11Window window) = OpenX11(x, bus);
        using (platform)
        {
            FileItem[]? items = Await(platform, window.ShowFileDialogAsync(FileDialogKind.Folder, false,
                new FileDialogOptions { Filters = [Images], DefaultName = "ignored" }, default));
            ChooserCall call = NextCall(platform, portal);
            Assert.AreEqual("OpenFile", call.Member);
            Assert.IsTrue((bool)call.Options["directory"]);
            Assert.IsFalse((bool)call.Options["multiple"]);
            Assert.IsFalse(call.Options.ContainsKey("filters"), "folder dialogs ignore filters");
            Assert.IsFalse(call.Options.ContainsKey("current_filter"));
            Assert.IsFalse(call.Options.ContainsKey("current_name"));
            CollectionAssert.AreEqual(new[] { "one", "two" }, items!.Select(i => i.Name).ToArray());
        }
    }

    [TestMethod]
    public void TheUsersCancelAndAnInteractionEndedOtherwiseGiveNull()
    {
        using Xvfb x = new();
        using PortalBus bus = new();
        using FileChooserStandIn portal = new(bus.Address);
        (LinuxPlatform platform, X11Window window) = OpenX11(x, bus);
        using (platform)
        {
            portal.Uris = ["file:///tmp/x"];
            portal.Response = 1;
            Assert.IsNull(Await(platform, window.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), default)), "response 1");
            portal.Response = 2;
            Assert.IsNull(Await(platform, window.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), default)), "response 2");
            portal.Response = 0;
            portal.Uris = ["sftp://host/x", "file://elsewhere/x"];
            Assert.IsNull(Await(platform, window.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), default)),
                "no local file among the URIs");
            Assert.AreEqual(1, portal.VersionReads, "the portal is asked for its version once");
            Assert.AreEqual(0, platform.FileDialogPortal.PendingRequests);
        }
    }

    [TestMethod]
    public void CancellingTheTokenClosesTheRequest()
    {
        using Xvfb x = new();
        using PortalBus bus = new();
        using FileChooserStandIn portal = new(bus.Address) { Answer = ChooserAnswer.ReplyOnly };
        (LinuxPlatform platform, X11Window window) = OpenX11(x, bus);
        using (platform)
        {
            using CancellationTokenSource cancel = new();
            Task<FileItem[]?> task = window.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), cancel.Token);
            ChooserCall call = NextCall(platform, portal);
            Assert.IsFalse(platform.Pump(() => task.IsCompleted, 60), "the dialog is up");

            // From another thread, as a token may be cancelled.
            Task.Run(cancel.Cancel).Wait();
            Assert.IsTrue(platform.Pump(() => task.IsCompleted, 5000));
            Assert.IsTrue(task.IsCanceled);
            Assert.IsTrue(platform.Pump(() => portal.Closed.Count > 0, 5000), "Request.Close was not sent");
            Assert.AreEqual(call.Handle, portal.Closed.Single());
            Assert.AreEqual(0, platform.FileDialogPortal.PendingRequests);

            // A Response after Close (which a portal does not send) changes nothing.
            portal.Respond(call.Handle, 0, "file:///tmp/late");
            platform.Pump(static () => false, 60);
            Assert.IsTrue(task.IsCanceled);
        }
    }

    [TestMethod]
    public void AnotherHandleThanThePredictedOneIsFollowed()
    {
        using Xvfb x = new();
        using PortalBus bus = new();
        using FileChooserStandIn portal = new(bus.Address) { Answer = ChooserAnswer.ReplyWithOtherHandle };
        (LinuxPlatform platform, X11Window window) = OpenX11(x, bus);
        using (platform)
        {
            Task<FileItem[]?> task = window.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), default);
            ChooserCall call = NextCall(platform, portal);
            DesktopPortal dialogs = platform.FileDialogPortal;
            Assert.IsTrue(platform.Pump(() => dialogs.IsSubscribed(call.Handle), 5000), "the returned handle was not followed");
            Assert.AreEqual(1, dialogs.PendingRequests, "the predicted one was dropped");
            // A call answered after the match rule was sent: the bus has added the rule by then.
            Assert.IsNotNull(dialogs.Bus.CallAndWait("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "GetId", "", 5000));

            portal.Respond(call.Handle, 0, "file:///tmp/other");
            Assert.AreEqual("/tmp/other", Await(platform, task)!.Single().Path);
        }
    }

    [TestMethod]
    public void AnErrorFromThePortalFailsTheTask()
    {
        using Xvfb x = new();
        using PortalBus bus = new();
        using FileChooserStandIn portal = new(bus.Address) { Answer = ChooserAnswer.Error };
        (LinuxPlatform platform, X11Window window) = OpenX11(x, bus);
        using (platform)
        {
            Task<FileItem[]?> task = window.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), default);
            Assert.IsTrue(platform.Pump(() => task.IsCompleted, 5000));
            Assert.IsTrue(task.IsFaulted);
            Assert.IsInstanceOfType<IOException>(task.Exception!.InnerException);
            StringAssert.Contains(task.Exception.InnerException!.Message, "InvalidArgument");
            Assert.AreEqual(0, platform.FileDialogPortal.PendingRequests);
        }
    }

    [TestMethod]
    public void WithoutAPortalTheCallThrowsNotSupported()
    {
        using Xvfb x = new();
        using PortalBus bus = new();
        (LinuxPlatform platform, X11Window window) = OpenX11(x, bus);
        using (platform)
        {
            Stopwatch watch = Stopwatch.StartNew();
            Assert.ThrowsExactly<NotSupportedException>(() => window.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), default));
            Assert.IsLessThan(DesktopPortal.ProbeTimeout, watch.ElapsedMilliseconds, "the bus answers ServiceUnknown at once");
            Assert.ThrowsExactly<NotSupportedException>(() => window.ShowFileDialogAsync(FileDialogKind.Save, false, new FileDialogOptions(), default));
        }

        (platform, window) = OpenX11(x, bus);
        using (platform)
        {
            platform.PortalBusAddress = "unix:path=/nonexistent/bus";
            Assert.ThrowsExactly<NotSupportedException>(() => window.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), default));
        }
    }

    [TestMethod]
    public void APortalWithoutAFileChooserOrWithoutFoldersThrowsNotSupported()
    {
        using Xvfb x = new();
        using (PortalBus bus = new())
        using (FileChooserStandIn portal = new(bus.Address, version: 0))
        {
            (LinuxPlatform platform, X11Window window) = OpenX11(x, bus);
            using (platform)
            {
                NotSupportedException e = Assert.ThrowsExactly<NotSupportedException>(() => window.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), default));
                StringAssert.Contains(e.Message, "UnknownInterface");
                Assert.IsEmpty(portal.Calls);
            }
        }

        using (PortalBus bus = new())
        using (FileChooserStandIn portal = new(bus.Address, version: 2))
        {
            portal.Uris = ["file:///tmp/f"];
            (LinuxPlatform platform, X11Window window) = OpenX11(x, bus);
            using (platform)
            {
                Assert.ThrowsExactly<NotSupportedException>(() => window.ShowFileDialogAsync(FileDialogKind.Folder, false, new FileDialogOptions(), default),
                    "version 2 has no directory option");
                Assert.AreEqual("/tmp/f", Await(platform, window.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), default))!.Single().Path);
            }
        }
    }

    [TestMethod]
    public void AClosedWindowGivesACancelledTaskAndAPopupsDialogGoesToItsOwner()
    {
        using Xvfb x = new();
        using PortalBus bus = new();
        using FileChooserStandIn portal = new(bus.Address);
        portal.Uris = ["file:///tmp/p"];
        (LinuxPlatform platform, X11Window window) = OpenX11(x, bus);
        using (platform)
        {
            RecordingEvents popupEvents = new();
            IPlatformPopup popup = window.CreatePopup(new PopupRequest(new Rect(10, 10, 50, 20), new Size(80, 60)), popupEvents)!;
            popupEvents.Window = popup;
            Await(platform, ((X11Window)popup).ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), default));
            Assert.AreEqual(Hex(window), NextCall(platform, portal).ParentWindow, "the dialog of a popup belongs to its owner");

            window.Close();
            Task<FileItem[]?> closed = window.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), default);
            Assert.IsTrue(closed.IsCanceled);
            Assert.HasCount(1, portal.Calls);
        }
    }

    [TestMethod]
    public void ABusThatGoesAwayFailsTheDialogAndTheNextOneReconnects()
    {
        using Xvfb x = new();
        using PortalBus bus = new();
        using FileChooserStandIn portal = new(bus.Address) { Answer = ChooserAnswer.ReplyOnly };
        (LinuxPlatform platform, X11Window window) = OpenX11(x, bus);
        using (platform)
        {
            Task<FileItem[]?> task = window.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), default);
            NextCall(platform, portal);
            DesktopPortal first = platform.FileDialogPortal;
            bus.Kill();
            Assert.IsTrue(platform.Pump(() => task.IsCompleted, 5000));
            Assert.IsInstanceOfType<IOException>(task.Exception!.InnerException);
            Assert.IsFalse(first.IsOpen);
            Assert.ThrowsExactly<NotSupportedException>(() => window.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), default),
                "a new connection is tried, and there is no bus now");
        }
    }

    [TestMethod]
    public void OnSwayTheParentIsAnXdgForeignHandle()
    {
        using Sway sway = new();
        using PortalBus bus = new();
        using FileChooserStandIn portal = new(bus.Address);
        portal.Uris = ["file:///tmp/w"];
        (LinuxPlatform platform, IPlatformWindow window, _) = WaylandWindowTests.Open(sway, 200, 150);
        platform.PortalBusAddress = bus.Address;
        using (platform)
        {
            var dialogs = (IPlatformFileDialogs)window;
            Assert.AreEqual("/tmp/w", Await(platform, dialogs.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), default))!.Single().Path);
            string parent = NextCall(platform, portal).ParentWindow;
            Assert.StartsWith("wayland:", parent);
            Assert.IsGreaterThan("wayland:".Length, parent.Length, "the compositor's handle: " + parent);

            // Each dialog has an export of its own, destroyed when it ends.
            Await(platform, dialogs.ShowFileDialogAsync(FileDialogKind.Save, false, new FileDialogOptions(), default));
            string second = NextCall(platform, portal, 2).ParentWindow;
            Assert.StartsWith("wayland:", second);
            Assert.AreNotEqual(parent, second);
        }
    }

    [TestMethod]
    public void OnWestonWithoutAnExporterTheParentIsEmpty()
    {
        using Weston weston = new();
        using PortalBus bus = new();
        using FileChooserStandIn portal = new(bus.Address);
        portal.Uris = ["file:///tmp/w"];
        (LinuxPlatform platform, IPlatformWindow window, _) = WaylandWindowTests.Open(weston, 200, 150);
        platform.PortalBusAddress = bus.Address;
        using (platform)
        {
            Await(platform, ((IPlatformFileDialogs)window).ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions(), default));
            Assert.AreEqual("", NextCall(platform, portal).ParentWindow);
        }
    }

    [TestMethod]
    public void TheCoresFileDialogGoesThroughThePortalAndClosesWithItsWindow()
    {
        using Sway sway = new();
        using PortalBus bus = new();
        using FileChooserStandIn portal = new(bus.Address);
        portal.Uris = ["file:///tmp/core.txt"];
        using LinuxPlatform platform = new(null, LinuxBackend.Wayland, sway.ConnectionName) { PortalBusAddress = bus.Address };
        WindowHost host = WindowHost.Open(platform, new Window("Dialogs", new Size(160, 120), () => Stack().Width(20).Height(20)));
        try
        {
            Task<FileItem?> open = FileDialog.Open(new FileDialogOptions { Owner = host.AppWindow, Title = "Core" });
            Assert.AreEqual("/tmp/core.txt", Await(platform, open)!.Path);
            Assert.AreEqual("Core", NextCall(platform, portal).Title);

            portal.Answer = ChooserAnswer.ReplyOnly;
            Task<FileItem?> save = FileDialog.Save(new FileDialogOptions { Owner = host.AppWindow, DefaultName = "x.txt" });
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

    [TestMethod]
    public void FileUrisBecomePaths()
    {
        Assert.AreEqual("/a b/c", PortalFileDialog.PathOfUri("file:///a%20b/c"));
        Assert.AreEqual("/é", PortalFileDialog.PathOfUri("FILE://LOCALHOST/%c3%a9"));
        Assert.AreEqual("/é", PortalFileDialog.PathOfUri("file:///é"));
        Assert.AreEqual("/100%", PortalFileDialog.PathOfUri("file:///100%"), "a stray percent stays");
        Assert.AreEqual("/x", PortalFileDialog.PathOfUri("file:///x?query#fragment"));
        Assert.AreEqual("/", PortalFileDialog.PathOfUri("file:///"));
        Assert.IsNull(PortalFileDialog.PathOfUri("file://host/x"));
        Assert.IsNull(PortalFileDialog.PathOfUri("file:relative"));
        Assert.IsNull(PortalFileDialog.PathOfUri("https://example.com/x"));
        Assert.IsNull(PortalFileDialog.PathOfUri("file:///a%00b"));
        Assert.AreEqual("*", PortalFileDialog.Pattern(".*"));
        Assert.AreEqual("*.[tT][aA][rR].[gG][zZ]", PortalFileDialog.Pattern("tar.gz"));
        Assert.AreEqual("*.[mM]4[aA]", PortalFileDialog.Pattern("M4A"));
        Assert.AreEqual("*.[[][xX][]]", PortalFileDialog.Pattern("[x]"));
    }
}
