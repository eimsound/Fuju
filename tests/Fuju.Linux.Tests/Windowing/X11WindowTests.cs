using Fuju.Graphics;
using Fuju.Linux.Platform;
using Fuju.Linux.X11;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// X11 windows on Xvfb without a window manager: geometry, scale from Xft.dpi, frames and their pacing, idle
/// behaviour, resizing with _NET_WM_SYNC_REQUEST, close requests, pointer and keyboard input through XTEST (xdotool),
/// layouts and compose, the clipboard with xclip, cursors and the exception boundary. Pixels are read back from the
/// server with xwd.
/// </summary>
[TestClass]
public sealed class X11WindowTests
{
    public TestContext TestContext { get; set; } = null!;

    internal static (LinuxPlatform Platform, X11Window Window, RecordingEvents Events) Open(Xvfb server, int width = 400, int height = 300, bool showInactive = false)
    {
        LinuxPlatform platform = new(null, LinuxBackend.X11, server.ConnectionName);
        RecordingEvents events = new();
        IPlatformWindow window = platform.CreateWindow(new WindowOptions("Fuju test", new Size(width, height)) { ShowInactive = showInactive }, events);
        events.Window = window;
        return (platform, (X11Window)window, events);
    }

    internal static void DrawAndSettle(LinuxPlatform platform, X11Window window, RecordingEvents events)
    {
        int frames = events.Frames;
        window.RequestFrame();
        Assert.IsTrue(platform.Pump(() => events.Frames > frames, 5000), "no frame was delivered");
        Assert.IsTrue(platform.Pump(() => !window.IsThrottled, 5000), "the next vertical blank never came");
    }

    private static (byte R, byte G, byte B) PixelAt((int Width, int Height, byte[] Rgb) shot, int x, int y)
    {
        int i = (y * shot.Width + x) * 3;
        return (shot.Rgb[i], shot.Rgb[i + 1], shot.Rgb[i + 2]);
    }

    private static X11Display Display(LinuxPlatform platform) => (X11Display)platform.Connection;

    [TestMethod]
    public void AWindowStartsWithItsSizeAndShowsItsFirstFrame()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            Assert.AreEqual(LinuxBackend.X11, platform.Backend);
            Assert.AreEqual(new Size(400, 300), window.Size);
            Assert.AreEqual(1f, window.Scale);
            Assert.AreEqual(new PixelSize(400, 300), window.PixelSize);
            Assert.IsTrue(window.PacedByPresent, "Xvfb has the Present extension");
            DrawAndSettle(platform, window, events);
            DrawAndSettle(platform, window, events);
            var shot = x.Screenshot();
            Assert.AreEqual((51, 102, 204), PixelAt(shot, 200, 150));
            Assert.AreEqual((51, 102, 204), PixelAt(shot, 399, 299));
            Assert.AreNotEqual((51, 102, 204), PixelAt(shot, 401, 301));
            string name = x.Run("xprop", "-id " + window.Id + " _NET_WM_NAME WM_CLASS WM_PROTOCOLS _NET_WM_PID");
            StringAssert.Contains(name, "\"Fuju test\"");
            StringAssert.Contains(name, "WM_CLASS(STRING) = \"" + DesktopApplicationId.Value + "\", \"" + DesktopApplicationId.Value + "\"");
            StringAssert.Contains(name, "WM_DELETE_WINDOW");
            StringAssert.Contains(name, "_NET_WM_SYNC_REQUEST");
            StringAssert.Contains(name, Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            window.Close();
            Assert.IsTrue(events.Closed);
            Assert.AreEqual(0, platform.Windows.Count);
        }
    }

    [TestMethod]
    public void TheScaleFollowsXftDpiAndItsChanges()
    {
        using Xvfb x = new(dpi: 144);
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            Assert.AreEqual(1.5f, window.Scale);
            Assert.AreEqual(new PixelSize(600, 450), window.PixelSize);
            Assert.AreEqual(new Size(400, 300), window.Size);
            DrawAndSettle(platform, window, events);
            var shot = x.Screenshot();
            Assert.AreEqual((51, 102, 204), PixelAt(shot, 599, 449));

            x.Resources("Xft.dpi: 192");
            Assert.IsTrue(platform.Pump(() => window.Scale == 2f, 5000), "the new Xft.dpi was not applied");
            Assert.AreEqual((new Size(300, 225), 2f), events.Resizes[^1], "the window keeps its pixels; its logical size follows");
            Assert.AreEqual(new PixelSize(600, 450), window.PixelSize);
            window.Close();
        }
    }

    [TestMethod]
    public void XSettingsDpiIsParsed()
    {
        // An XSETTINGS blob: LSB first, serial 1, two settings (a string, then Xft/DPI = 120 × 1024).
        List<byte> blob = [0, 0, 0, 0, 1, 0, 0, 0, 2, 0, 0, 0];
        void Name(string name)
        {
            blob.AddRange(BitConverter.GetBytes((ushort)name.Length));
            blob.AddRange(System.Text.Encoding.ASCII.GetBytes(name));
            while (blob.Count % 4 != 0)
                blob.Add(0);
            blob.AddRange(BitConverter.GetBytes(0u));
        }
        blob.Add(1); blob.Add(0);
        Name("Net/ThemeName");
        blob.AddRange(BitConverter.GetBytes(7u));
        blob.AddRange(System.Text.Encoding.ASCII.GetBytes("Adwaita\0"));
        blob.Add(0); blob.Add(0);
        Name("Xft/DPI");
        blob.AddRange(BitConverter.GetBytes(120 * 1024));
        Assert.AreEqual(120f, X11Display.XSettingsDpi(blob.ToArray()));
        Assert.AreEqual(144f, X11Display.ResourceDpi("Xft.antialias:\t1\nXft.dpi:\t144\n"u8));
        Assert.AreEqual(0f, X11Display.ResourceDpi("Xft.antialias:\t1\n"u8));
    }

    [TestMethod]
    public void AResizeIsReportedAndAnswersTheSyncRequestAfterDrawing()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            X11Display display = Display(platform);
            Assert.AreNotEqual(0u, window.SyncCounter);
            // What a window manager does before it resizes: a sync request with the next counter value.
            display.SendClientMessage(window.Id, window.Id, display.Atoms.WmProtocols, 0, display.Atoms.NetWmSyncRequest, 0, 42, 0);
            display.Flush();
            platform.Pump(() => false, 40);
            int frames = events.Frames;
            x.XDoTool("windowsize " + window.Id + " 520 330");
            Assert.IsTrue(platform.Pump(() => window.Size == new Size(520, 330), 5000), "the resize was not reported");
            Assert.AreEqual(new PixelSize(520, 330), window.PixelSize);
            Assert.AreEqual(new PixelSize(520, 330), ((Fuju.Wgpu.WgpuRenderer)window.Renderer).Size);
            Assert.AreEqual(42L, window.SyncValue, "the counter was set");
            Assert.IsTrue(events.Frames > frames, "a frame was drawn at the new size before the counter was set");
            DrawAndSettle(platform, window, events);
            var shot = x.Screenshot();
            Assert.AreEqual((51, 102, 204), PixelAt(shot, 519, 329));
            window.Close();
        }
    }

    [TestMethod]
    public void ACloseRequestIsReportedAndTheWindowClosesWhenTheCoreCloses()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            X11Display display = Display(platform);
            uint id = window.Id;
            display.SendClientMessage(id, id, display.Atoms.WmProtocols, 0, display.Atoms.WmDeleteWindow, 0);
            display.Flush();
            Assert.IsTrue(platform.Pump(() => events.CloseRequests == 1, 5000));
            Assert.IsFalse(events.Closed);
            events.CloseOnRequest = true;
            display.SendClientMessage(id, id, display.Atoms.WmProtocols, 0, display.Atoms.WmDeleteWindow, 0);
            display.Flush();
            Assert.IsTrue(platform.Pump(() => events.Closed, 5000));
            platform.Pump(() => false, 40);
            Assert.AreEqual("", x.Run("sh", "-c \"xdotool search --name 'Fuju test' || true\"").Trim(), "the window is gone from the server");
        }
    }

    [TestMethod]
    [TestCategory("RealTime")]
    public void ContinuousFramesFollowTheVerticalBlankAndAnIdleWindowSleeps()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            events.Continuous = true;
            window.RequestFrame();
            int start = events.Frames;
            TimeSpan cpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
            platform.PumpIdle(1000);
            int frames = events.Frames - start;
            cpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime - cpu;
            TestContext.WriteLine("Frames in one second of continuous drawing: " + frames + " (" + (window.PacedByPresent ? "Present" : "swap chain") +
                " pacing, " + ((Fuju.Wgpu.WgpuRenderer)window.Renderer).PresentMode + "), process CPU " + cpu.TotalMilliseconds.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + " ms");
            Assert.IsTrue(frames is >= 40 and <= 75, "frames should follow Xvfb's 60 Hz vertical blank, got " + frames);

            events.Continuous = false;
            platform.Pump(() => false, 300);
            long wakeups = platform.Loop.Wakeups;
            int delivered = events.Frames;
            platform.PumpIdle(1000);
            TestContext.WriteLine("Wake-ups in one idle second: " + (platform.Loop.Wakeups - wakeups));
            Assert.AreEqual(delivered, events.Frames);
            Assert.AreEqual(1L, platform.Loop.Wakeups - wakeups, "only the pump's own deadline wakes the loop");
            window.Close();
        }
    }

    [TestMethod]
    public void AnExceptionInAFrameIsRethrownAndThePlatformGoesOn()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            events.ThrowInFrame = new InvalidOperationException("boom");
            window.RequestFrame();
            InvalidOperationException e = Assert.ThrowsExactly<InvalidOperationException>(() => platform.Pump(() => false, 2000));
            Assert.AreEqual("boom", e.Message);
            DrawAndSettle(platform, window, events);
            window.Close();
        }
    }

    [TestMethod]
    public void PostedActionsRunInOrderFromOtherThreads()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            const int perThread = 25_000;
            int ran = 0;
            bool ordered = true;
            int[] last = new int[4];
            Thread[] posters = new Thread[4];
            for (int t = 0; t < posters.Length; t++)
            {
                int thread = t;
                posters[t] = new Thread(() =>
                {
                    for (int i = 1; i <= perThread; i++)
                    {
                        int value = i;
                        platform.Post(() =>
                        {
                            ordered &= last[thread] == value - 1;
                            last[thread] = value;
                            ran++;
                        });
                    }
                });
                posters[t].Start();
            }
            events.Continuous = true;
            window.RequestFrame();
            Assert.IsTrue(platform.Pump(() => ran == posters.Length * perThread, 20_000), "ran " + ran);
            foreach (Thread poster in posters)
                poster.Join();
            Assert.IsTrue(ordered);
            events.Continuous = false;
            window.Close();
        }
    }

    [TestMethod]
    public void PointerMotionClicksAndWheelsArriveThroughXInput2()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            x.XDoTool("mousemove 120 80");
            Assert.IsTrue(platform.Pump(() => events.Pointer.Exists(p => p.Kind == PointerEventKind.Move && p.Position == new Point(120, 80)), 5000), "no move to (120, 80)");
            x.XDoTool("click 1");
            x.XDoTool("click 1");
            Assert.IsTrue(platform.Pump(() => events.Pointer.FindAll(p => p.Kind == PointerEventKind.Up).Count == 2, 5000), "two clicks");
            List<PointerEvent> downs = events.Pointer.FindAll(p => p.Kind == PointerEventKind.Down);
            Assert.AreEqual(PointerButton.Primary, downs[0].Button);
            Assert.AreEqual(1, downs[0].ClickCount);
            Assert.AreEqual(2, downs[1].ClickCount);
            x.XDoTool("click 3");
            Assert.IsTrue(platform.Pump(() => events.Pointer.Exists(p => p.Kind == PointerEventKind.Up && p.Button == PointerButton.Secondary), 5000));

            x.XDoTool("click 5");
            x.XDoTool("click 6");
            Assert.IsTrue(platform.Pump(() => events.Scrolls.Count == 2, 5000), "two wheel notches, got " + events.Scrolls.Count);
            Assert.AreEqual(X11Display.PixelsPerNotch, events.Scrolls[0].DeltaY, "button 5 scrolls down");
            Assert.AreEqual(-X11Display.PixelsPerNotch, events.Scrolls[1].DeltaX, "button 6 scrolls left");
            Assert.IsFalse(events.Scrolls[0].IsPrecise);

            x.XDoTool("mousemove 900 700");
            Assert.IsTrue(platform.Pump(() => events.Pointer[^1].Kind == PointerEventKind.Leave, 5000), "a leave");
            window.Close();
        }
    }

    [TestMethod]
    public void PointerPositionsAreLogicalAtAScale()
    {
        using Xvfb x = new(dpi: 192);
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            x.XDoTool("mousemove 300 200");
            Assert.IsTrue(platform.Pump(() => events.Pointer.Exists(p => p.Position == new Point(150, 100)), 5000), "device pixels over the scale");
            window.Close();
        }
    }

    [TestMethod]
    public void KeysFollowTheServersKeymapAndBecomeTextWhileTextInputIsActive()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            Assert.IsTrue(platform.Pump(() => window.IsFocused, 3000), "without a window manager the window takes the focus itself");
            x.XDoTool("key a");
            Assert.IsTrue(platform.Pump(() => events.Keys.Count == 2, 5000), "a press and a release, got " + events.Keys.Count);
            Assert.AreEqual(Key.FromCodePoint('a'), events.Keys[0].Key);
            Assert.AreEqual(KeyCode.KeyA, events.Keys[0].Code);
            Assert.AreEqual(0, events.Text.Length);

            window.SetTextInput(new TextInputState(true, new Rect(10, 10, 1, 16), TextInputPurpose.Text));
            x.XDoTool("key a shift+a");
            Assert.IsTrue(platform.Pump(() => events.Text.ToString() == "aA", 5000), "text 'aA', got '" + events.Text + "'");

            // A German layout loaded into the server: the keymap is reloaded, and the key at Y's place types z.
            x.Layout("de");
            platform.Pump(() => false, 100);
            int keys = events.Keys.Count;
            x.XDoTool("key z");
            Assert.IsTrue(platform.Pump(() => events.Text.ToString() == "aAz", 5000), "got '" + events.Text + "'");
            Assert.AreEqual(KeyCode.KeyY, events.Keys[keys].Code, "z is on the physical Y key in the de layout");

            // Dead keys compose through the composition callbacks.
            x.XDoTool("key dead_acute e");
            Assert.IsTrue(platform.Pump(() => events.TextLog.Contains("end"), 5000), string.Join(" ", events.TextLog));
            int start = events.TextLog.IndexOf("start");
            Assert.IsTrue(start >= 0);
            CollectionAssert.AreEqual(new[] { "text:é", "end" }, events.TextLog.GetRange(events.TextLog.Count - 2, 2), string.Join(" ", events.TextLog));
            window.Close();
        }
    }

    [TestMethod]
    [TestCategory("RealTime")]
    public void HeldKeysRepeatAsTheServerRepeatsThem()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            platform.Pump(() => window.IsFocused, 3000);
            Task hold = Task.Run(() => x.Run("sh", "-c \"xdotool keydown BackSpace; sleep 1; xdotool keyup BackSpace\""));
            _ = hold.ContinueWith(_ => platform.Loop.Wake(), TaskContinuationOptions.ExecuteSynchronously);
            Assert.IsTrue(platform.Pump(() => hold.IsCompleted && events.Keys.Exists(k => k.Kind == KeyEventKind.Up), 8000));
            int repeats = events.Keys.FindAll(k => k.Kind == KeyEventKind.Down && k.IsRepeat).Count;
            int releases = events.Keys.FindAll(k => k.Kind == KeyEventKind.Up).Count;
            TestContext.WriteLine("repeats in one second: " + repeats);
            Assert.IsTrue(repeats >= 5, "the server repeated the key, got " + repeats);
            Assert.AreEqual(1, releases, "detectable auto-repeat: no releases between the repeats");
            window.Close();
        }
    }

    [TestMethod]
    public void TheClipboardRoundTripsTextWithXclipIncludingIncrementalTransfers()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            X11Clipboard clipboard = (X11Clipboard)platform.Clipboard!;
            foreach (int length in new[] { 20, 1_000_000 })
            {
                string text = length < 100 ? "héllo from Fuju" : new string('x', length - 1) + "é";
                ValueTask<bool> set = clipboard.SetTextAsync(text);
                Assert.IsTrue(set.IsCompleted && set.Result, "took the selection");
                Task<string> paste = Task.Run(() => x.Run("xclip", "-o -selection clipboard"));
                _ = paste.ContinueWith(_ => platform.Loop.Wake(), TaskContinuationOptions.ExecuteSynchronously);
                Assert.IsTrue(platform.Pump(() => paste.IsCompleted, 15_000), "xclip -o finished");
                Assert.AreEqual(text, paste.Result, "xclip read " + paste.Result.Length + " characters");

                string theirs = length < 100 ? "from another client" : new string('y', length);
                // xclip stays behind to serve the selection: its output must not hold the helper's pipes open.
                x.Run("sh", "-c \"xclip -i -selection clipboard < " + WriteFile(x, theirs) + " > /dev/null 2>&1\"");
                Assert.IsTrue(platform.Pump(() => !clipboard.OwnsSelection, 5000), "xclip took the selection");
                ValueTask<string?> get = clipboard.GetTextAsync();
                Assert.IsTrue(platform.Pump(() => get.IsCompleted, 15_000), "GetTextAsync completed");
                Assert.AreEqual(theirs.Length, get.Result?.Length ?? -1);
                Assert.AreEqual(theirs, get.Result);
            }
            window.Close();
        }
    }

    [TestMethod]
    public void TheClipboardOffersContentsOtherFormatsAsTargets()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            X11Clipboard clipboard = (X11Clipboard)platform.Clipboard!;
            var content = new ClipboardContent("héllo 世界");
            content.Set("text/html", "<b>héllo</b> 世界");
            content.Set("text/markdown", "**héllo** 世界");
            content.Set("application/x-fuju-test", "custom ✓");
            Assert.IsTrue(clipboard.SetContentAsync(content).Result);
            string[] targets = Paste(platform, x, "TARGETS").Split('\n', StringSplitOptions.RemoveEmptyEntries);
            CollectionAssert.IsSubsetOf(new[] { "TARGETS", "UTF8_STRING", "STRING", "text/html", "text/markdown", "application/x-fuju-test" }, targets, string.Join(" ", targets));
            Assert.AreEqual("héllo 世界", Paste(platform, x, "UTF8_STRING"));
            Assert.AreEqual("<b>héllo</b> 世界", Paste(platform, x, "text/html"));
            Assert.AreEqual("**héllo** 世界", Paste(platform, x, "text/markdown"));
            Assert.AreEqual("custom ✓", Paste(platform, x, "application/x-fuju-test"));
            string large = new string('h', 1_000_000) + "é";
            content.Set("text/html", large);
            Assert.IsTrue(clipboard.SetContentAsync(content).Result);
            Assert.AreEqual(large, Paste(platform, x, "text/html"), "a large format goes out incrementally");

            Assert.IsTrue(clipboard.SetContentAsync(new ClipboardContent("plain")).Result);
            CollectionAssert.DoesNotContain(Paste(platform, x, "TARGETS").Split('\n'), "text/html", "plain-text content offers the text alone");
            Assert.IsTrue(clipboard.SetContentAsync(content).Result);
            Assert.IsTrue(clipboard.SetTextAsync("text").Result);
            CollectionAssert.DoesNotContain(Paste(platform, x, "TARGETS").Split('\n'), "text/html", "text written afterwards replaces every format");
            Assert.AreEqual("text", Paste(platform, x, "UTF8_STRING"));
            window.Close();
        }
    }

    /// <summary>Runs xclip for a target while the platform serves the selection from its event loop.</summary>
    private static string Paste(LinuxPlatform platform, Xvfb x, string target)
    {
        Task<string> paste = Task.Run(() => x.Run("xclip", "-o -selection clipboard -t " + target));
        _ = paste.ContinueWith(_ => platform.Loop.Wake(), TaskContinuationOptions.ExecuteSynchronously);
        Assert.IsTrue(platform.Pump(() => paste.IsCompleted, 15_000), "xclip -t " + target + " finished");
        return paste.Result;
    }

    private static string WriteFile(DisplayServer server, string text)
    {
        string file = Path.Combine(server.RuntimeDirectory, "clip.txt");
        File.WriteAllText(file, text);
        return file;
    }

    [TestMethod]
    public void CursorsComeFromTheThemeAndAreSetOnTheWindow()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            window.SetCursor(CursorShape.Text);
            window.SetCursor(CursorShape.PointingHand);
            window.SetCursor(CursorShape.Hidden);
            window.SetCursor(CursorShape.Arrow);
            platform.Pump(() => false, 40);
            X11Display display = Display(platform);
            TestContext.WriteLine("cursors from the theme: " + display.CursorsFromTheme);
            Assert.IsTrue(display.CursorsFromTheme >= 3, "libXcursor found the theme's cursors");
            Assert.AreNotEqual(display.CursorFor(CursorShape.Text), display.CursorFor(CursorShape.PointingHand));
            Assert.AreEqual(display.CursorFor(CursorShape.Text), display.CursorFor(CursorShape.Text), "cursors are kept");
            window.Close();
        }
    }

    [TestMethod]
    public void AWindowShownInactiveDoesNotTakeTheFocus()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, showInactive: true);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            platform.Pump(() => false, 80);
            Assert.IsFalse(window.IsFocused);
            StringAssert.Contains(x.Run("xprop", "-id " + window.Id + " _NET_WM_USER_TIME"), "= 0");
            window.Close();
        }
    }
}
