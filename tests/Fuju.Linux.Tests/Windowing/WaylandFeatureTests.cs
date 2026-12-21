using Fuju.Linux.Platform;
using Fuju.Linux.Wayland;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// Window features on Wayland: a custom title bar (moves through sway, window buttons, client-side
/// decoration mode), states on sway, size limits, content size and title through sway's layout tree,
/// and remembered placements.
/// </summary>
[TestClass]
public sealed class WaylandFeatureTests
{
    private static (LinuxPlatform Platform, IPlatformWindow Window, RecordingEvents Events) Open(DisplayServer server, WindowOptions options, LinuxPlatform? platform = null)
    {
        platform ??= new LinuxPlatform(null, LinuxBackend.Wayland, server.ConnectionName);
        RecordingEvents events = new();
        IPlatformWindow window = platform.CreateWindow(options, events);
        events.Window = window;
        return (platform, window, events);
    }

    private static void Pump(LinuxPlatform platform, Func<bool> condition, string what) => Assert.IsTrue(platform.Pump(condition, 5000), what);

    private static Func<Point, FrameHit> TitleBar(float width) => p =>
        p.Y >= 32 ? FrameHit.Client
        : p.X >= width - 46 ? FrameHit.CloseButton
        : p.X >= width - 92 ? FrameHit.MaximizeButton
        : p.X >= width - 138 ? FrameHit.MinimizeButton
        : FrameHit.Caption;

    [TestMethod]
    public void ACustomTitleBarMovesTheWindowAndItsButtonsActOnRelease()
    {
        using Sway sway = new();
        using Injector input = new(sway);
        input.Extent(Sway.Width, Sway.Height);
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(sway, new WindowOptions("Custom", new Size(400, 300)) { TitleBar = TitleBarStyle.Custom });
        using (platform)
        {
            events.HitTest = TitleBar(400);
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            // sway answers server-side for a window it has not yet made floating (and draws no border, as configured).
            Assert.AreEqual(new Size(400, 300), window.Size);

            // An open popup is dismissed by the press, which the core does not see.
            RecordingEvents popupEvents = WaylandPopupTests.PopupEvents(0);
            WaylandPopupTests.Open(platform, window, new PopupRequest(new Rect(10, 40, 50, 20), new Size(100, 60)), popupEvents);
            (int X, int Y, int Width, int Height, string Border) before = sway.View("Custom")!.Value;
            input.Move(100, 10);
            input.Button(Injector.BtnLeft, true);
            Pump(platform, () => popupEvents.CloseRequests > 0, "the press on the drag area did not dismiss the popup");
            // Let sway take the move request before the pointer moves: on sway 1.9 the first motion was otherwise
            // handled before the interactive move began, and the window ended 20 pixels short.
            platform.Pump(static () => false, 60);
            sway.Tree();
            for (int i = 1; i <= 10; i++)
                input.Move(100 + 20 * i, 10 + 15 * i);
            input.Button(Injector.BtnLeft, false);
            Pump(platform, () => sway.View("Custom") is { } view && view.X != before.X, "sway did not move the window");
            (int X, int Y, int Width, int Height, string Border) after = sway.View("Custom")!.Value;
            Assert.AreEqual(before.X + 200, after.X, "moved with the pointer");
            Assert.AreEqual(before.Y + 150, after.Y);
            Assert.IsFalse(events.Pointer.Exists(p => p.Kind == PointerEventKind.Down), "the drag area's press is the compositor's");
            popupEvents.Window!.Close();

            // The close button: the press and release reach the core, the release asks to close.
            input.Click(after.X + 380, after.Y + 10);
            Pump(platform, () => events.CloseRequests == 1, "the close button did not ask to close");
            Assert.AreEqual(1, events.Pointer.FindAll(p => p.Kind == PointerEventKind.Down).Count);
            Assert.AreEqual(1, events.Pointer.FindAll(p => p.Kind == PointerEventKind.Up).Count);

            // A press on the button released elsewhere does nothing.
            input.Move(after.X + 380, after.Y + 10);
            input.Button(Injector.BtnLeft, true);
            input.Move(after.X + 200, after.Y + 100);
            input.Button(Injector.BtnLeft, false);
            platform.Pump(() => false, 50);
            Assert.AreEqual(1, events.CloseRequests);
            window.Close();
        }
    }

    [TestMethod]
    public void ARequestedMoveUsesThePressAndMovesTheWindow()
    {
        using Sway sway = new();
        using Injector input = new(sway);
        input.Extent(Sway.Width, Sway.Height);
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(sway,
            new WindowOptions("Body", new Size(400, 300)) { TitleBar = TitleBarStyle.Custom });
        using (platform)
        {
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            Assert.IsFalse(window.BeginMove(), "there is no press to move with");

            (int X, int Y, int Width, int Height, string Border) before = sway.View("Body")!.Value;
            bool pressed = false, requested = false;
            events.PointerHandler = e =>
            {
                if (e.Kind == PointerEventKind.Down)
                    pressed = true;
                else if (e.Kind == PointerEventKind.Up)
                    pressed = false;
                else if (e.Kind == PointerEventKind.Move && pressed && !requested)
                    requested = window.BeginMove();
            };
            input.Move(100, 100);
            input.Button(Injector.BtnLeft, true);
            Pump(platform, () => events.Pointer.Exists(p => p.Kind == PointerEventKind.Down), "the press did not arrive");
            input.Move(105, 100);
            Pump(platform, () => requested, "the move was not taken");
            // Let sway take the move request before the pointer moves on: on sway 1.9 the first motion was otherwise
            // handled before the interactive move began.
            platform.Pump(static () => false, 60);
            sway.Tree();
            for (int i = 1; i <= 10; i++)
                input.Move(105 + 20 * i, 100 + 15 * i);
            input.Button(Injector.BtnLeft, false);
            Pump(platform, () => sway.View("Body") is { } view && view.X != before.X, "sway did not move the window");
            (int X, int Y, int Width, int Height, string Border) after = sway.View("Body")!.Value;
            Assert.AreEqual(before.X + 200, after.X, "moved with the pointer");
            Assert.AreEqual(before.Y + 150, after.Y);
            window.Close();
        }
    }

    [TestMethod]
    public void OnWestonACustomTitleBarHasOnlyThePlatformsResizeMargin()
    {
        using Weston weston = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(weston, new WindowOptions("Custom", new Size(300, 200)) { TitleBar = TitleBarStyle.Custom });
        using (platform)
        {
            ClientDecorations? frame = ((WaylandWindow)window).Decorations;
            Assert.IsNotNull(frame, "weston draws nothing: the platform's frame gives the resize margin");
            Assert.AreEqual(0, frame.TitleBarHeight, "without a title bar");
            Assert.AreEqual(ClientDecorations.Margin, frame.CurrentMargin);
            Assert.AreEqual(ClientDecorations.Part.Left, frame.HitTest(new Point(2, 100)));
            Assert.AreEqual(ClientDecorations.Part.None, frame.HitTest(new Point(100, 20)), "the content's top is the application's");
            Assert.AreEqual(new Size(300, 200), window.Size);
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            window.Close();
        }
    }

    [TestMethod]
    public void AWindowOpensFullScreenWhenAskedAndSwayAppliesFullScreen()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(sway, new WindowOptions("Full", new Size(300, 200)) { State = WindowState.FullScreen });
        using (platform)
        {
            window.RequestFrame(); // sway applies the state once the window is mapped, with its first frame.
            Pump(platform, () => window.State == WindowState.FullScreen && window.Size == new Size(1024, 768), "the window did not open full screen");
            window.SetState(WindowState.Normal);
            Pump(platform, () => window.State == WindowState.Normal, "not normal");
            Pump(platform, () => window.Size == new Size(300, 200), "the size asked for at creation: " + window.Size.Width + "x" + window.Size.Height);
            window.SetState(WindowState.FullScreen);
            Pump(platform, () => window.State == WindowState.FullScreen && window.Size == new Size(1024, 768), "full screen again");
            CollectionAssert.AreEqual(new[] { WindowState.FullScreen, WindowState.Normal, WindowState.FullScreen }, events.States, "each change reported once");
            window.Close();
        }
    }

    [TestMethod]
    public void SizeLimitsContentSizeAndTitleReachTheCompositor()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(sway,
            new WindowOptions("Limits", new Size(200, 100)) { MinSize = new Size(300, 250), MaxSize = new Size(500, 400) });
        using (platform)
        {
            Assert.AreEqual(new Size(300, 250), window.Size, "the size asked for is kept within the limits");
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            Pump(platform, () => sway.View("Limits") is { Width: 300, Height: 250 }, "sway shows the window at its minimum");

            sway.Message("[title=\"Limits\"] resize set width 100 px height 100 px");
            platform.Pump(() => false, 80);
            Assert.IsTrue(window.Size.Width >= 300 && window.Size.Height >= 250, "not below the minimum: " + window.Size.Width + "x" + window.Size.Height);
            sway.Message("[title=\"Limits\"] resize set width 900 px height 700 px");
            platform.Pump(() => false, 80);
            Assert.IsTrue(window.Size.Width <= 500 && window.Size.Height <= 400, "not above the maximum: " + window.Size.Width + "x" + window.Size.Height);

            window.SetContentSize(new Size(420, 330));
            Assert.AreEqual(new Size(420, 330), window.Size);
            Assert.AreEqual((new Size(420, 330), 1f), events.Resizes[^1]);
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            Pump(platform, () => sway.View("Limits") is { Width: 420, Height: 330 }, "sway follows the window's own size");

            window.SetSizeLimits(new Size(450, 350), default);
            Assert.AreEqual(new Size(450, 350), window.Size, "a window below new limits grows into them");
            WaylandWindowTests.DrawAndSettle(platform, window, events);

            window.SetTitle("Renamed");
            Pump(platform, () => sway.View("Renamed") is not null, "the title did not change");
            window.SetPosition(new Point(100, 100)); // Not possible on Wayland: nothing happens.
            window.SetAlwaysOnTop(true);
            Assert.AreEqual(default, window.Position);
            window.Close();
        }
    }

    [TestMethod]
    public void APlacementIsRememberedAcrossRuns()
    {
        using Sway sway = new();
        string directory = System.IO.Path.Combine(sway.RuntimeDirectory, "placements");
        WindowOptions options = new("Remembered", new Size(400, 300)) { PlacementKey = "main window/1" };

        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(sway, options, new LinuxPlatform(null, LinuxBackend.Wayland, sway.ConnectionName) { PlacementDirectory = directory });
        using (platform)
        {
            Assert.AreEqual(new Size(400, 300), window.Size, "nothing remembered yet");
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            sway.Message("[title=\"Remembered\"] resize set width 520 px height 330 px");
            Pump(platform, () => window.Size == new Size(520, 330), "sway's resize");
            window.Close();
        }
        string file = System.IO.Path.Combine(directory, "main%20window%2F1");
        Assert.AreEqual("fuju-placement 1 - - 520 330 normal\n", File.ReadAllText(file), "the size, and no position on Wayland");

        (platform, window, events) = Open(sway, options, new LinuxPlatform(null, LinuxBackend.Wayland, sway.ConnectionName) { PlacementDirectory = directory });
        using (platform)
        {
            Assert.AreEqual(new Size(520, 330), window.Size, "the remembered size wins over the options'");
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            window.SetState(WindowState.FullScreen);
            Pump(platform, () => window.State == WindowState.FullScreen, "full screen");
            window.Close();
        }
        Assert.AreEqual("fuju-placement 1 - - 520 330 fullscreen\n", File.ReadAllText(file), "the normal size and the state");

        (platform, window, events) = Open(sway, options with { State = WindowState.Normal }, new LinuxPlatform(null, LinuxBackend.Wayland, sway.ConnectionName) { PlacementDirectory = directory });
        using (platform)
        {
            window.RequestFrame();
            Pump(platform, () => window.State == WindowState.FullScreen, "the remembered state");
            window.SetState(WindowState.Normal);
            Pump(platform, () => window.State == WindowState.Normal && window.Size == new Size(520, 330), "back to the remembered normal size");
            window.Close();
        }
    }
}
