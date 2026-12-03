using Fuju.Linux.X11;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// Opening a URI on Linux: through the portal's OpenURI against <see cref="PortalStandIn"/> on a private dbus-daemon,
/// and through <c>xdg-open</c>, a script first on <c>PATH</c> that records its arguments, where the portal has no
/// OpenURI or there is no bus. No real program is started.
/// </summary>
[TestClass]
public sealed class UriLauncherTests
{
    // Characters a shell would act on stay as they are in AbsoluteUri: they reach the program as one argument or not at all.
    private static readonly Uri Address = new("https://example.com/a b/ü?x=1&y=$(id);z#top");

    private static bool Await(LinuxPlatform platform, Task<bool> task)
    {
        Assert.IsTrue(platform.Pump(() => task.IsCompleted, 10000), "the task did not complete");
        return task.GetAwaiter().GetResult();
    }

    /// <summary>Runs <paramref name="body"/> with <paramref name="directory"/> alone on <c>PATH</c>.</summary>
    private static void WithPath(string directory, Action body)
    {
        string? previous = Environment.GetEnvironmentVariable("PATH");
        Environment.SetEnvironmentVariable("PATH", directory);
        try
        {
            body();
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", previous);
        }
    }

    /// <summary>An <c>xdg-open</c> in <paramref name="directory"/> that writes its argument count and arguments to <c>xdg-open.out</c> and exits with <paramref name="status"/>.</summary>
    private static string FakeXdgOpen(string directory, int status)
    {
        string script = Path.Combine(directory, "xdg-open");
        File.WriteAllText(script, "#!/bin/sh\nprintf '%s\\n' \"$#\" \"$@\" > \"$0.out\"\nexit " + status + "\n");
        if (OperatingSystem.IsLinux())
            File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        File.Delete(script + ".out");
        return script + ".out";
    }

    [TestMethod]
    public void ThePortalOpensTheUriForTheWindowAndAnswersWithItsResponse()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using PortalStandIn portal = new(bus.Address);
        string empty = Directory.CreateDirectory(Path.Combine(bus.RuntimeDirectory, "empty")).FullName;
        WithPath(empty, () =>
        {
            (LinuxPlatform platform, X11Window window, _) = X11WindowTests.Open(x, 200, 150);
            platform.PortalBusAddress = bus.Address;
            using (platform)
            {
                Assert.IsTrue(platform.CanOpenUris, "the portal has OpenURI, though xdg-open is not on PATH");

                portal.Response = 0;
                Assert.IsTrue(Await(platform, platform.OpenUriAsync(Address, window)));
                UriCall call = portal.UriCalls.Single();
                Assert.AreEqual(Address.AbsoluteUri, call.Uri);
                Assert.AreEqual("x11:" + window.Id.ToString("x", System.Globalization.CultureInfo.InvariantCulture), call.ParentWindow);
                CollectionAssert.AreEqual(new[] { "handle_token" }, call.Options.Keys.ToArray(), "no other option");

                portal.Response = 1;
                Assert.IsFalse(Await(platform, platform.OpenUriAsync(Address, null)), "the user dismissed the chooser");
                Assert.AreEqual("", portal.UriCalls.Last().ParentWindow);
                portal.Response = 2;
                Assert.IsFalse(Await(platform, platform.OpenUriAsync(Address, window)), "no program");
                portal.Answer = ChooserAnswer.Error;
                Assert.IsFalse(Await(platform, platform.OpenUriAsync(Address, window)), "the portal refused the call");
                Assert.HasCount(4, portal.UriCalls);
                Assert.AreEqual(0, platform.FilePickerPortal!.PendingRequests);
            }
        });
    }

    [TestMethod]
    public void XdgOpenTakesTheUriWhereThePortalHasNoOpenUriOrThereIsNoBus()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using PortalStandIn portal = new(bus.Address, openUri: false);
        string empty = Directory.CreateDirectory(Path.Combine(bus.RuntimeDirectory, "empty")).FullName;
        string tools = Directory.CreateDirectory(Path.Combine(bus.RuntimeDirectory, "tools")).FullName;

        WithPath(empty, () =>
        {
            using LinuxPlatform platform = new(null, LinuxBackend.X11, x.ConnectionName) { PortalBusAddress = bus.Address };
            Assert.IsFalse(platform.CanOpenUris, "neither OpenURI nor xdg-open");
            Assert.IsFalse(Await(platform, platform.OpenUriAsync(Address, null)));
        });

        WithPath(tools, () =>
        {
            using LinuxPlatform platform = new(null, LinuxBackend.X11, x.ConnectionName) { PortalBusAddress = bus.Address };
            string output = FakeXdgOpen(tools, 0);
            Assert.IsTrue(platform.CanOpenUris);
            Assert.IsTrue(Await(platform, platform.OpenUriAsync(Address, null)));
            CollectionAssert.AreEqual(new[] { "1", Address.AbsoluteUri }, File.ReadAllLines(output), "one argument, the URI as it is");
            Assert.IsTrue(platform.FilePickerPortal!.LacksOpenUri, "the portal answered OpenURI with UnknownMethod");
            Assert.IsEmpty(portal.UriCalls);

            // The portal is not asked again; xdg-open's failure (no program for the URI) is the answer.
            output = FakeXdgOpen(tools, 3);
            Assert.IsFalse(Await(platform, platform.OpenUriAsync(Address, null)));
            Assert.IsTrue(File.Exists(output));
        });

        WithPath(tools, () =>
        {
            using LinuxPlatform platform = new(null, LinuxBackend.X11, x.ConnectionName) { PortalBusAddress = "unix:path=/nonexistent/bus" };
            string output = FakeXdgOpen(tools, 0);
            Assert.IsTrue(Await(platform, platform.OpenUriAsync(Address, null)), "no bus");
            Assert.AreEqual(Address.AbsoluteUri, File.ReadAllLines(output)[1]);
        });
    }
}
