using Fuju.Graphics;
using Fuju.Linux.Platform;
using Fuju.Linux.Wayland;
using Fuju.Linux.X11;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// Hiding, showing and activating windows on headless display servers: X11 withdrawal and mapping on Xvfb with
/// and without openbox, and activation through <c>_NET_ACTIVE_WINDOW</c> or the input focus; Wayland unmapping and
/// mapping again, and <c>xdg_activation_v1</c> on sway and Mutter, which offer it, and weston, which does not. These
/// windows may take the focus: the servers run only for the test.
/// </summary>
[TestClass]
public sealed class WindowVisibilityTests
{
    private static readonly WindowOptions Options = new("Visibility", new Size(320, 200));

    private static (LinuxPlatform Platform, IPlatformWindow Window, RecordingEvents Events) Open(LinuxBackend backend, string connection, WindowOptions options)
    {
        LinuxPlatform platform = new(null, backend, connection);
        RecordingEvents events = new();
        IPlatformWindow window = platform.CreateWindow(options, events);
        events.Window = window;
        return (platform, window, events);
    }

    private static void Draw(LinuxPlatform platform, IPlatformWindow window, RecordingEvents events)
    {
        int frames = events.Frames;
        window.RequestFrame();
        Assert.IsTrue(platform.Pump(() => events.Frames > frames, 5000), "no frame was delivered");
        Assert.IsTrue(platform.Pump(() => !((LinuxWindow)window).IsThrottled, 5000), "the frame was never released");
    }

    private static (byte R, byte G, byte B) PixelAt((int Width, int Height, byte[] Rgb) shot, int x, int y)
    {
        int i = (y * shot.Width + x) * 3;
        return (shot.Rgb[i], shot.Rgb[i + 1], shot.Rgb[i + 2]);
    }

    /// <summary>The window's <c>WM_STATE</c> as xprop prints it: the window manager's record of a window it manages.</summary>
    private static string WmState(Xvfb x, IPlatformWindow window)
    {
        try
        {
            return x.Run("xprop", "-id " + ((uint)window.NativeHandle).ToString(System.Globalization.CultureInfo.InvariantCulture) + " WM_STATE");
        }
        catch (InvalidOperationException e)
        {
            return e.Message;
        }
    }

    // ---- X11 ----

    [TestMethod]
    public void OnX11AHiddenWindowIsWithdrawnAndComesBackWhereItWasWithItsContent()
    {
        using Xvfb x = new(windowManager: true);
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(LinuxBackend.X11, x.ConnectionName, Options with { Position = new Point(40, 30) });
        using (platform)
        {
            Draw(platform, window, events);
            uint id = (uint)window.NativeHandle;
            Assert.IsTrue(platform.Pump(() => WmState(x, window).Contains("Normal", StringComparison.Ordinal), 5000), "managed by openbox: " + WmState(x, window));
            (int X, int Y, int Width, int Height) before = x.Geometry(id);

            window.SetVisible(false);
            Assert.IsTrue(platform.Pump(() => x.Info(id, "Map State:") == "IsUnMapped", 5000), "unmapped: " + x.Info(id, "Map State:"));
            Assert.IsTrue(platform.Pump(() => !WmState(x, window).Contains("Normal", StringComparison.Ordinal), 5000), "withdrawn, so in no window list: " + WmState(x, window));
            int frames = events.Frames;
            window.RequestFrame();
            platform.Pump(() => false, 200);
            Assert.AreEqual(frames, events.Frames, "frames wait while hidden");

            window.SetVisible(true);
            Assert.IsTrue(platform.Pump(() => x.Info(id, "Map State:") == "IsViewable", 5000), "mapped again");
            Assert.IsTrue(platform.Pump(() => events.Frames > frames, 5000), "the waiting frame is delivered once it shows");
            Draw(platform, window, events);
            Assert.AreEqual(before, x.Geometry(id), "where it was, at its size");
            var shot = x.Screenshot();
            Assert.AreEqual((51, 102, 204), PixelAt(shot, before.X + 10, before.Y + 10), "its content");
            window.Close();
        }
    }

    [TestMethod]
    public void OnX11ActivationAsksTheWindowManagerWithTheTimeAndTakesTheFocusWithoutOne()
    {
        Assert.AreEqual(1234u, X11Window.TimeOfStartupId("host-42-Fuju_TIME1234"));
        Assert.IsNull(X11Window.TimeOfStartupId("no-time-here"));

        using (Xvfb managed = new(windowManager: true))
        {
            (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(LinuxBackend.X11, managed.ConnectionName, Options);
            using (platform)
            {
                Draw(platform, window, events);
                var x11 = (X11Window)window;
                window.SetVisible(false);
                platform.RunWithActivationToken("host-42-Fuju_TIME5678", window.Activate);
                Assert.AreEqual(5678u, x11.LastActivationTime, "a notification's startup id gives the time");
                Assert.IsTrue(platform.Pump(() => managed.Info((uint)window.NativeHandle, "Map State:") == "IsViewable", 5000), "a hidden window is mapped");
                window.Activate();
                Assert.AreEqual(2, x11.ActivationRequests);
                window.Close();
            }
        }

        using Xvfb bare = new();
        (LinuxPlatform plain, IPlatformWindow first, RecordingEvents firstEvents) = Open(LinuxBackend.X11, bare.ConnectionName, Options);
        using (plain)
        {
            IPlatformWindow second = plain.CreateWindow(Options, new RecordingEvents());
            Draw(plain, first, firstEvents);
            Assert.IsTrue(plain.Pump(() => second.IsFocused, 5000), "the second window took the focus as it opened");
            first.Activate();
            Assert.IsTrue(plain.Pump(() => first.IsFocused, 5000), "without a window manager the window takes the focus itself");
            second.Close();
            first.Close();
        }
    }

    // ---- Wayland ----

    [TestMethod]
    public void OnSwayAHiddenWindowIsUnmappedAndMapsAgainWithItsContentAndSize()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(LinuxBackend.Wayland, sway.ConnectionName, Options);
        using (platform)
        {
            Draw(platform, window, events);
            Assert.IsNotNull(sway.View("Visibility"));
            Size size = window.Size;

            window.SetVisible(false);
            Assert.IsTrue(platform.Pump(() => sway.View("Visibility") is null, 5000), "unmapped: not in sway's tree");
            Assert.IsTrue(((LinuxWindow)window).FramesHeld);

            window.SetVisible(true);
            Draw(platform, window, events);
            Assert.IsTrue(platform.Pump(() => sway.View("Visibility") is not null, 5000), "mapped again");
            Assert.AreEqual(size, window.Size);
            Assert.AreEqual((51, 102, 204), PixelAt(sway.Screenshot(), 100, 100), "its content, drawn on the new swap chain");

            window.SetVisible(false); // Twice, so that the second remap is not a first.
            window.SetVisible(true);
            Draw(platform, window, events);
            Assert.IsTrue(platform.Pump(() => sway.View("Visibility") is not null, 5000));
            window.Close();
        }
    }

    [TestMethod]
    public void OnSwayActivationWithTheUsersSerialFocusesTheWindowAndANotificationsTokenIsUsedAsItIs()
    {
        using Sway sway = new();
        using Injector input = new(sway);
        (LinuxPlatform platform, IPlatformWindow first, RecordingEvents firstEvents) = Open(LinuxBackend.Wayland, sway.ConnectionName, Options with { Title = "First" });
        using (platform)
        {
            Draw(platform, first, firstEvents);
            var secondEvents = new RecordingEvents();
            IPlatformWindow second = platform.CreateWindow(Options with { Title = "Second" }, secondEvents);
            secondEvents.Window = second;
            Draw(platform, second, secondEvents);
            Assert.IsTrue(platform.Pump(() => second.IsFocused, 5000), "the second window has the focus");
            input.Extent(Sway.Width, Sway.Height);
            input.Click(50, 50); // The user's input: the serial the token carries.
            Assert.IsTrue(platform.Pump(() => secondEvents.Pointer.Count > 0, 5000), "the click arrived");

            var wayland = (WaylandWindow)first;
            first.SetVisible(false);
            Assert.IsTrue(platform.Pump(() => sway.View("First") is null, 5000));
            first.Activate();
            Draw(platform, first, firstEvents);
            Assert.IsTrue(platform.Pump(() => wayland.ActivationRequests == 1, 5000), "the token came, and the window activated with it");
            Assert.AreEqual(1, wayland.TokenRequests);
            Assert.IsTrue(platform.Pump(() => first.IsFocused, 5000), "it has the keyboard focus");
            Assert.IsFalse(platform.HasPendingError);

            platform.RunWithActivationToken("token-from-the-service", second.Activate);
            Assert.AreEqual("token-from-the-service", ((WaylandWindow)second).LastActivationToken, "the service's token, unchanged");
            Assert.AreEqual(0, ((WaylandWindow)second).TokenRequests);
            platform.Pump(() => false, 200); // sway ignores a token it does not know: no protocol error.
            Assert.IsFalse(platform.HasPendingError);
            second.Close();
            first.Close();
        }
    }

    [TestMethod]
    public void OnMutterAHiddenWindowMapsAgainAndActivationIsAskedFor()
    {
        using Mutter mutter = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(LinuxBackend.Wayland, mutter.ConnectionName, Options);
        using (platform)
        {
            Draw(platform, window, events);
            window.SetVisible(false);
            platform.Pump(() => false, 100);
            window.Activate();
            Draw(platform, window, events);
            var wayland = (WaylandWindow)window;
            Assert.IsTrue(platform.Pump(() => wayland.ActivationRequests == 1, 5000), "Mutter offers xdg_activation_v1 and gave a token");
            Assert.IsFalse(platform.HasPendingError);
            window.Close();
        }
    }

    [TestMethod]
    public void OnWestonWhichOffersNoActivationAHiddenWindowStillShowsAndActivationDoesNothingMore()
    {
        using Weston weston = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(LinuxBackend.Wayland, weston.ConnectionName, Options with { Hidden = true });
        using (platform)
        {
            var wayland = (WaylandWindow)window;
            Assert.IsTrue(wayland.IsHidden);
            Assert.IsTrue(((LinuxWindow)window).FramesHeld, "opened hidden: no frame maps it");
            window.Activate();
            Draw(platform, window, events);
            Assert.IsFalse(wayland.IsHidden);
            Assert.IsFalse(((WaylandDisplay)platform.Connection).OffersActivation);
            Assert.AreEqual(0, wayland.TokenRequests);
            Assert.AreEqual(0, wayland.ActivationRequests);

            window.SetVisible(false);
            window.SetVisible(true);
            Draw(platform, window, events);
            Assert.IsFalse(platform.HasPendingError, "unmapped and mapped again without a protocol error");
            window.Close();
        }
    }
}
