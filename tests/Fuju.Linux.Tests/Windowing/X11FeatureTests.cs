using Fuju.Graphics;
using Fuju.Linux.Platform;
using Fuju.Linux.X11;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// Popups and window features on X11: on Xvfb alone (positions, popups, ARGB visuals, several windows) and under openbox
/// (states, size limits, always on top, a custom title bar's move through _NET_WM_MOVERESIZE, remembered placements).
/// Geometry is read back with xwininfo and xprop, pixels with xwd.
/// </summary>
[TestClass]
public sealed class X11FeatureTests
{
    private static (LinuxPlatform Platform, X11Window Window, RecordingEvents Events) Open(Xvfb server, WindowOptions options, LinuxPlatform? platform = null)
    {
        platform ??= new LinuxPlatform(null, LinuxBackend.X11, server.ConnectionName);
        RecordingEvents events = new();
        IPlatformWindow window = platform.CreateWindow(options with { ShowInactive = true }, events);
        events.Window = window;
        return (platform, (X11Window)window, events);
    }

    private static void Pump(LinuxPlatform platform, Func<bool> condition, string what) => Assert.IsTrue(platform.Pump(condition, 5000), what);

    private static void Settle(LinuxPlatform platform, LinuxWindow window, RecordingEvents events)
    {
        int frames = events.Frames;
        window.RequestFrame();
        Pump(platform, () => events.Frames > frames, "no frame was delivered");
        Pump(platform, () => !window.IsThrottled, "the next vertical blank never came");
    }

    private static string Id(X11Window window) => window.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);

    [TestMethod]
    public void WithoutAWindowManagerAPopupIsAnOverrideRedirectWindowPlacedByThePlatform()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, new WindowOptions("Owner", new Size(400, 300)) { Position = new Point(100, 100) });
        using (platform)
        {
            Settle(platform, window, events);
            Assert.AreEqual((100, 100, 400, 300), x.Geometry(window.Id), "the position asked for, without a window manager");
            Assert.AreEqual(new Point(100, 100), window.Position);

            RecordingEvents popupEvents = WaylandPopupTests.PopupEvents(8);
            IPlatformPopup popup = window.CreatePopup(new PopupRequest(new Rect(40, 50, 100, 20), new Size(120, 80)) { Gap = 4, Margin = 8 }, popupEvents)!;
            popupEvents.Window = popup;
            X11Window popupWindow = (X11Window)popup;
            WaylandPopupTests.AssertPlacement(new PopupPlacement(new Rect(40, 74, 120, 80), PopupSide.Below), popup.Placement);
            Assert.AreEqual(new Size(136, 96), popup.Size);
            Assert.AreEqual("IsUnMapped", x.Info(popupWindow.Id, "Map State:"), "not shown before its first frame");
            Assert.AreEqual("yes", x.Info(popupWindow.Id, "Override Redirect State:"));
            Assert.AreEqual("32", x.Info(popupWindow.Id, "Depth:"), "an ARGB visual");
            Assert.IsTrue(((Fuju.Wgpu.WgpuRenderer)popup.Renderer).IsTransparent);

            Settle(platform, popupWindow, popupEvents);
            Pump(platform, () => x.Info(popupWindow.Id, "Map State:") == "IsViewable", "the popup was not mapped after its first frame");
            Settle(platform, popupWindow, popupEvents);
            Assert.AreEqual((132, 166, 136, 96), x.Geometry(popupWindow.Id), "the content at the anchor's bottom-left plus the gap, less the margin");
            StringAssert.Contains(x.Run("xprop", "-id " + Id(popupWindow) + " _NET_WM_WINDOW_TYPE WM_TRANSIENT_FOR"), "_NET_WM_WINDOW_TYPE_POPUP_MENU");

            (int width, _, uint[] pixels) = x.WindowPixels(popupWindow.Id);
            Assert.AreEqual(0u, pixels[2 * width + 2] >> 24, "the margin is transparent");
            Assert.AreEqual(0xFFFF0000u, pixels[48 * width + 68], "the content is opaque red");

            // Moving the owner dismisses it.
            window.SetPosition(new Point(150, 120));
            Pump(platform, () => popupEvents.CloseRequests > 0, "no close request when the owner moved");
            Pump(platform, () => events.Moves > 0, "the move was not reported");
            Assert.AreEqual(new Point(150, 120), window.Position);
            Assert.AreEqual((150, 120, 400, 300), x.Geometry(window.Id));
            window.Close();
            Assert.IsTrue(popupEvents.Closed, "the popup closes with its owner");

            // Without a window manager states change nothing, and the window does not pretend they did; a position off
            // the screen is moved onto it.
            (_, X11Window off, RecordingEvents offEvents) = Open(x, new WindowOptions("Off", new Size(200, 100)) { Position = new Point(5000, -300) }, platform);
            Settle(platform, off, offEvents);
            Assert.AreEqual((824, 0, 200, 100), x.Geometry(off.Id));
            off.SetState(WindowState.Maximized);
            platform.Pump(() => false, 80);
            Assert.AreEqual(WindowState.Normal, off.State);
            Assert.AreEqual(0, offEvents.States.Count);
            off.SetPosition(new Point(-50, 2000));
            Pump(platform, () => x.Geometry(off.Id) == (0, 668, 200, 100), "SetPosition off the screen: " + x.Geometry(off.Id));
            off.Close();
        }
    }

    [TestMethod]
    public void APopupFlipsAtTheScreensEdgeAndFollowsPlace()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, new WindowOptions("Owner", new Size(400, 300)) { Position = new Point(0, 420) });
        using (platform)
        {
            Settle(platform, window, events);
            RecordingEvents popupEvents = WaylandPopupTests.PopupEvents(0);
            IPlatformPopup popup = window.CreatePopup(new PopupRequest(new Rect(40, 250, 100, 20), new Size(120, 200)) { Gap = 4, Opaque = true }, popupEvents)!;
            popupEvents.Window = popup;
            Assert.AreEqual("24", x.Info(((X11Window)popup).Id, "Depth:"), "an opaque popup has the screen's visual");
            WaylandPopupTests.AssertPlacement(new PopupPlacement(new Rect(40, 46, 120, 200), PopupSide.Above), popup.Placement, "flipped: 200 pixels do not fit below 690");
            Settle(platform, (LinuxWindow)popup, popupEvents);

            popup.Place(new PopupRequest(new Rect(40, 250, 100, 20), new Size(150, 50)) { Gap = 4, Opaque = true });
            WaylandPopupTests.AssertPlacement(new PopupPlacement(new Rect(40, 274, 150, 50), PopupSide.Below), popup.Placement);
            Assert.AreEqual((new Size(150, 50), 1f), popupEvents.Resizes[^1]);
            Settle(platform, (LinuxWindow)popup, popupEvents);
            Pump(platform, () => x.Geometry(((X11Window)popup).Id) == (40, 694, 150, 50), "the popup was not moved");

            // Wider than the screen and at its right edge: shrunk and slid in.
            popup.Place(new PopupRequest(new Rect(390, 0, 10, 20), new Size(1500, 50), PopupSide.Right) { Opaque = true });
            WaylandPopupTests.AssertPlacement(new PopupPlacement(new Rect(0, 0, 1024, 50), PopupSide.Right), popup.Placement);
            window.Close();
        }
    }

    [TestMethod]
    public void TwoWindowsDrawAndTakeInputIndependently()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window first, RecordingEvents a) = Open(x, new WindowOptions("First", new Size(300, 200)) { Position = new Point(0, 0) });
        using (platform)
        {
            (_, X11Window second, RecordingEvents b) = Open(x, new WindowOptions("Second", new Size(300, 200)) { Position = new Point(500, 0) }, platform);
            b.Clear = new Color(0, 0.6f, 0, 1);
            Settle(platform, first, a);
            Settle(platform, second, b);
            Settle(platform, second, b);
            var shot = x.Screenshot();
            Assert.AreEqual((51, 102, 204), X11PixelAt(shot, 150, 100));
            Assert.AreEqual((0, 153, 0), X11PixelAt(shot, 650, 100));
            x.XDoTool("mousemove 100 100 click 1 mousemove 600 50 click 1");
            Pump(platform, () => a.Pointer.Exists(p => p.Kind == PointerEventKind.Down) && b.Pointer.Exists(p => p.Kind == PointerEventKind.Down), "each window got its click");
            Assert.AreEqual(new Point(100, 100), a.Pointer.Find(p => p.Kind == PointerEventKind.Down).Position);
            Assert.AreEqual(new Point(100, 50), b.Pointer.Find(p => p.Kind == PointerEventKind.Down).Position);
            first.Close();
            Settle(platform, second, b);
            second.Close();
        }
    }

    private static (byte R, byte G, byte B) X11PixelAt((int Width, int Height, byte[] Rgb) shot, int x, int y)
    {
        int i = (y * shot.Width + x) * 3;
        return (shot.Rgb[i], shot.Rgb[i + 1], shot.Rgb[i + 2]);
    }

    [TestMethod]
    public void UnderOpenboxStatesAreAskedForAndReported()
    {
        using Xvfb x = new(windowManager: true);
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, new WindowOptions("States", new Size(300, 200)));
        using (platform)
        {
            Settle(platform, window, events);
            Assert.AreEqual(WindowState.Normal, window.State);
            window.SetState(WindowState.Maximized);
            Pump(platform, () => window.State == WindowState.Maximized, "not maximised");
            Pump(platform, () => window.Size.Width > 900, "not maximised in size: " + window.Size.Width);
            window.SetState(WindowState.FullScreen);
            Pump(platform, () => window.State == WindowState.FullScreen && window.Size == new Size(1024, 768), "not full screen: " + window.Size.Width + "x" + window.Size.Height);
            window.SetState(WindowState.Normal);
            Pump(platform, () => window.State == WindowState.Normal && window.Size == new Size(300, 200), "not normal: " + window.State + " " + window.Size.Width + "x" + window.Size.Height);
            window.SetState(WindowState.Minimized);
            Pump(platform, () => window.State == WindowState.Minimized, "not minimised");
            StringAssert.Contains(x.Run("xprop", "-id " + Id(window) + " _NET_WM_STATE"), "_NET_WM_STATE_HIDDEN");
            window.SetState(WindowState.Normal);
            Pump(platform, () => window.State == WindowState.Normal, "not restored from minimised");
            // openbox drops full screen before the maximisation, so Maximized may be reported on the way back.
            CollectionAssert.IsSubsetOf(new[] { WindowState.Maximized, WindowState.FullScreen, WindowState.Normal, WindowState.Minimized }, events.States);
            for (int i = 1; i < events.States.Count; i++)
                Assert.AreNotEqual(events.States[i - 1], events.States[i], "each change reported once");

            window.SetAlwaysOnTop(true);
            Pump(platform, () => x.Run("xprop", "-id " + Id(window) + " _NET_WM_STATE").Contains("_NET_WM_STATE_ABOVE", StringComparison.Ordinal), "not above");
            window.SetTitle("Renamed");
            StringAssert.Contains(x.Run("xprop", "-id " + Id(window) + " _NET_WM_NAME"), "\"Renamed\"");
            window.Close();
        }
    }

    [TestMethod]
    public void UnderOpenboxAWindowOpensWhereAndAsItIsAsked()
    {
        using Xvfb x = new(windowManager: true);
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, new WindowOptions("Opening", new Size(300, 200))
        {
            Position = new Point(120, 90),
            MinSize = new Size(250, 150),
            MaxSize = new Size(500, 400),
            AlwaysOnTop = true,
        });
        using (platform)
        {
            Settle(platform, window, events);
            Pump(platform, () => x.Geometry(window.Id) == (120, 90, 300, 200), "the content is not where it was asked to be: " + x.Geometry(window.Id));
            Assert.AreEqual(new Point(120, 90), window.Position);
            string hints = x.Run("xprop", "-id " + Id(window) + " WM_NORMAL_HINTS _NET_WM_STATE");
            StringAssert.Contains(hints, "minimum size: 250 by 150");
            StringAssert.Contains(hints, "maximum size: 500 by 400");
            StringAssert.Contains(hints, "window gravity: Static");
            StringAssert.Contains(hints, "_NET_WM_STATE_ABOVE");

            // openbox keeps the window within its limits.
            x.XDoTool("windowsize " + Id(window) + " 100 100");
            platform.Pump(() => false, 80);
            Assert.IsTrue(window.Size.Width >= 250 && window.Size.Height >= 150, "below the minimum: " + window.Size.Width + "x" + window.Size.Height);
            window.SetContentSize(new Size(450, 350));
            Pump(platform, () => window.Size == new Size(450, 350), "SetContentSize: " + window.Size.Width + "x" + window.Size.Height);
            window.SetSizeLimits(new Size(460, 360), default);
            Pump(platform, () => window.Size == new Size(460, 360), "a window below new limits grows into them");

            window.SetPosition(new Point(300, 250));
            Pump(platform, () => window.Position == new Point(300, 250), "SetPosition: " + window.Position.X + "," + window.Position.Y);
            Pump(platform, () => events.Moves > 0, "the move was not reported");
            window.Close();
        }

        (platform, window, events) = Open(x, new WindowOptions("Maximised", new Size(300, 200)) { State = WindowState.Maximized });
        using (platform)
        {
            Settle(platform, window, events);
            Pump(platform, () => window.State == WindowState.Maximized && window.Size.Width > 900, "the window did not open maximised: " + window.State + " " + window.Size.Width);
            window.Close();
        }
    }

    [TestMethod]
    public void UnderOpenboxACustomTitleBarMovesTheWindowAndItsButtonsAct()
    {
        using Xvfb x = new(windowManager: true);
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, new WindowOptions("Custom", new Size(400, 300)) { TitleBar = TitleBarStyle.Custom, Position = new Point(50, 50) });
        using (platform)
        {
            events.HitTest = p => p.Y >= 32 ? FrameHit.Client : p.X >= 354 ? FrameHit.CloseButton : p.X >= 308 ? FrameHit.MaximizeButton : FrameHit.Caption;
            Settle(platform, window, events);
            Assert.AreEqual(5, x.Run("xprop", "-id " + Id(window) + " _MOTIF_WM_HINTS").Split(',').Length, "no decorations asked for");
            Pump(platform, () => x.Geometry(window.Id) is (50, 50, 400, 300), "not at its position: " + x.Geometry(window.Id));

            RecordingEvents popupEvents = WaylandPopupTests.PopupEvents(0);
            IPlatformPopup popup = window.CreatePopup(new PopupRequest(new Rect(10, 40, 50, 20), new Size(100, 60)), popupEvents)!;
            popupEvents.Window = popup;
            Settle(platform, (LinuxWindow)popup, popupEvents);

            x.XDoTool("mousemove 150 60 mousedown 1");
            Pump(platform, () => popupEvents.CloseRequests > 0, "the press on the drag area did not dismiss the popup");
            platform.Pump(() => false, 80); // The platform hands the press to openbox.
            for (int i = 1; i <= 10; i++)
                x.XDoTool("mousemove " + (150 + 20 * i) + " " + (60 + 15 * i));
            x.XDoTool("mouseup 1");
            Pump(platform, () => x.Geometry(window.Id).X == 250, "openbox did not move the window: " + x.Geometry(window.Id));
            Assert.AreEqual(200, x.Geometry(window.Id).Y);
            Pump(platform, () => window.Position == new Point(250, 200), "Position: " + window.Position.X + "," + window.Position.Y);
            Pump(platform, () => events.Moves > 0, "the move was not reported");
            Assert.IsFalse(events.Pointer.Exists(p => p.Kind == PointerEventKind.Down), "the drag area's press is the window manager's");
            popup.Close();

            // The maximise button maximises on release, the close button asks to close.
            x.XDoTool("mousemove 580 210 click 1");
            Pump(platform, () => window.State == WindowState.Maximized, "the maximise button did not maximise");
            x.XDoTool("mousemove 1000 10 click 1");
            Pump(platform, () => events.CloseRequests == 1, "the close button did not ask to close");

            // A press in the resize band at the bottom-right corner resizes (once restored).
            window.SetState(WindowState.Normal);
            Pump(platform, () => window.State == WindowState.Normal && window.Size == new Size(400, 300), "not normal");
            (int wx, int wy, int ww, int wh) = x.Geometry(window.Id);
            x.XDoTool("mousemove " + (wx + ww - 2) + " " + (wy + wh - 2) + " mousedown 1");
            platform.Pump(() => false, 80); // The platform hands the press to openbox.
            for (int i = 1; i <= 5; i++)
                x.XDoTool("mousemove " + (wx + ww - 2 + 10 * i) + " " + (wy + wh - 2 + 8 * i));
            x.XDoTool("mouseup 1");
            Pump(platform, () => window.Size == new Size(450, 340), "the corner did not resize: " + window.Size.Width + "x" + window.Size.Height);
            window.Close();
        }
    }

    [TestMethod]
    public void UnderOpenboxAPlacementIsRememberedAcrossRuns()
    {
        using Xvfb x = new(windowManager: true);
        string directory = System.IO.Path.Combine(x.RuntimeDirectory, "placements");
        WindowOptions options = new("Remembered", new Size(300, 200)) { PlacementKey = "main", Position = new Point(10, 10) };
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, options, new LinuxPlatform(null, LinuxBackend.X11, x.ConnectionName) { PlacementDirectory = directory });
        using (platform)
        {
            Settle(platform, window, events);
            window.SetPosition(new Point(150, 120));
            window.SetContentSize(new Size(420, 330));
            Pump(platform, () => window.Size == new Size(420, 330) && window.Position == new Point(150, 120), "not moved and resized");
            platform.Pump(() => false, 200);
            window.SetState(WindowState.Maximized);
            Pump(platform, () => window.State == WindowState.Maximized, "not maximised");
            platform.Pump(() => false, 100);
            window.Close();
        }
        string file = System.IO.Path.Combine(directory, "main");
        Assert.AreEqual("fuju-placement 1 150 120 420 330 maximized\n", File.ReadAllText(file), "the normal geometry and the state");

        (platform, window, events) = Open(x, options, new LinuxPlatform(null, LinuxBackend.X11, x.ConnectionName) { PlacementDirectory = directory });
        using (platform)
        {
            Settle(platform, window, events);
            platform.Pump(() => window.State == WindowState.Maximized && window.Size.Width > 900, 5000);
            Assert.IsTrue(window.State == WindowState.Maximized && window.Size.Width > 900, "the remembered state; " + window.Size.Width + " wide; reported " + string.Join(",", events.States) + "; " + x.Run("xprop", "-id " + Id(window) + " _NET_WM_STATE WM_STATE"));
            window.SetState(WindowState.Normal);
            Pump(platform, () => window.State == WindowState.Normal && window.Size == new Size(420, 330), "the remembered normal size: " + window.Size.Width + "x" + window.Size.Height);
            Pump(platform, () => window.Position == new Point(150, 120), "the remembered position: " + window.Position.X + "," + window.Position.Y);
            window.Close();
        }
    }

    [TestMethod]
    public void ATransparentWindowHasAnArgbVisualAndAlpha()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, new WindowOptions("Glass", new Size(200, 100)) { Backdrop = Backdrop.Transparent });
        using (platform)
        {
            Assert.AreEqual("32", x.Info(window.Id, "Depth:"));
            Assert.IsTrue(((Fuju.Wgpu.WgpuRenderer)window.Renderer).IsTransparent, "the 32-bit window's surface offers premultiplied alpha");
            events.Clear = new Color(0, 0, 0, 0);
            events.Paint = (scene, scale) => scene.Add(new Quad { Bounds = new Rect(0, 0, 50, 50), Background = new Color(0, 0, 1, 0.5f) });
            Settle(platform, window, events);
            Settle(platform, window, events);
            (int width, _, uint[] pixels) = x.WindowPixels(window.Id);
            Assert.AreEqual(0u, pixels[80 * width + 150], "transparent where nothing is drawn");
            uint half = pixels[10 * width + 10];
            Assert.IsTrue(Math.Abs((int)(half >> 24) - 128) <= 1 && Math.Abs((int)(half & 0xFF) - 128) <= 1 && (half & 0x00FFFF00) == 0,
                "half-transparent blue, premultiplied: " + half.ToString("X8", System.Globalization.CultureInfo.InvariantCulture));

            window.SetBackdrop(Backdrop.Solid);
            Assert.IsFalse(((Fuju.Wgpu.WgpuRenderer)window.Renderer).IsTransparent);
            window.Close();

            (_, X11Window mica, _) = Open(x, new WindowOptions("Mica", new Size(100, 100)) { Backdrop = new Backdrop { Windows = WindowsBackdrop.MicaAlt } }, platform);
            Assert.AreEqual(MaterialSupport.None, mica.GetMaterialSupport(new Backdrop { Windows = WindowsBackdrop.MicaAlt }), "another system's material");
            Assert.AreEqual("24", x.Info(mica.Id, "Depth:"));
            mica.Close();
        }
    }
}
