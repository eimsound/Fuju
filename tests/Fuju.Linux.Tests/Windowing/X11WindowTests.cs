using System.Text;
using Fuju.Graphics;
using Fuju.Linux.Platform;
using Fuju.Linux.X11;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// X11 windows on Xvfb without a window manager: scale from Xft.dpi, frames and their pacing, idle
/// behaviour, resizing with _NET_WM_SYNC_REQUEST, close requests, pointer and keyboard input through XTEST (xdotool),
/// layouts and compose, the clipboard with xclip, and cursors.
/// </summary>
[TestClass]
public sealed class X11WindowTests
{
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

    private static X11Display Display(LinuxPlatform platform) => (X11Display)platform.Connection;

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

            x.Resources("Xft.dpi: 192");
            Assert.IsTrue(platform.Pump(() => window.Scale == 2f, 5000), "the new Xft.dpi was not applied");
            Assert.AreEqual((new Size(300, 225), 2f), events.Resizes[^1], "the window keeps its pixels; its logical size follows");
            Assert.AreEqual(new PixelSize(600, 450), window.PixelSize);
            window.Close();
        }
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
            platform.PumpIdle(250);
            int frames = events.Frames - start;
            Assert.IsTrue(frames is >= 2 and <= 25, "frames should be paced by Xvfb rather than spin or stall, got " + frames);

            events.Continuous = false;
            Assert.IsTrue(platform.Pump(() => !window.IsThrottled, 5000), "the last frame never released");
            long wakeups = platform.Loop.Wakeups;
            int delivered = events.Frames;
            platform.PumpIdle(200);
            Assert.AreEqual(delivered, events.Frames);
            Assert.AreEqual(1L, platform.Loop.Wakeups - wakeups, "only the pump's own deadline wakes the loop");
            window.Close();
        }
    }

    [TestMethod]
    public void PointerMotionClicksAndWheelsArriveThroughXInput2()
    {
        using Xvfb x = new(dpi: 192);
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            x.XDoTool("mousemove 300 200");
            Assert.IsTrue(platform.Pump(() => events.Pointer.Exists(p => p.Kind == PointerEventKind.Move && p.Position == new Point(150, 100)), 5000), "device pixels over the scale");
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
    public void HeldKeysRepeatAsTheServerRepeatsThem()
    {
        using Xvfb x = new(extraArgs: "-ardelay 30 -arinterval 20");
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            Assert.IsTrue(platform.Pump(() => window.IsFocused, 3000), "the window did not take focus");
            x.XDoTool("keydown BackSpace");
            Assert.IsTrue(platform.Pump(() => events.Keys.FindAll(k => k.Kind == KeyEventKind.Down && k.IsRepeat).Count >= 3, 5000),
                "the server did not repeat the held key");
            x.XDoTool("keyup BackSpace");
            Assert.IsTrue(platform.Pump(() => events.Keys.Exists(k => k.Kind == KeyEventKind.Up), 5000), "the release did not arrive");
            int releases = events.Keys.FindAll(k => k.Kind == KeyEventKind.Up).Count;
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
                Assert.AreEqual(theirs, get.Result);
            }
            window.Close();
        }
    }

    [TestMethod]
    public void AnotherClientsHtmlIsReadByItsTargetAndItsTargetsSayWhatIsThere()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            X11Clipboard clipboard = (X11Clipboard)platform.Clipboard!;
            T Await<T>(ValueTask<T> task, string what)
            {
                Assert.IsTrue(platform.Pump(() => task.IsCompleted, 15_000), what);
                return task.Result;
            }

            // UTF-8, then UTF-16 with a byte order mark as Firefox writes text/html.
            foreach ((string html, bool utf16) in new[] { ("<meta charset=\"utf-8\"><b>héllo</b> 世界", false), ("<i>wörld</i> 你好", true) })
            {
                byte[] bytes = utf16 ? [0xFF, 0xFE, .. Encoding.Unicode.GetBytes(html)] : Encoding.UTF8.GetBytes(html);
                string file = Path.Combine(x.RuntimeDirectory, "clip.html");
                File.WriteAllBytes(file, bytes);
                x.Run("sh", "-c \"xclip -i -selection clipboard -t text/html < " + file + " > /dev/null 2>&1\"");
                for (int tries = 0; tries < 50 && Await(clipboard.GetFormatAsync("text/html"), "GetFormatAsync completed") != html; tries++)
                    Thread.Sleep(100); // Until this xclip owns the selection.
                ValueTask<string?> read = clipboard.GetFormatAsync("text/html");
                ValueTask<bool> has = clipboard.HasFormatAsync("Text/HTML");
                ValueTask<bool> hasMarkdown = clipboard.HasFormatAsync("text/markdown");
                Assert.AreEqual(html, Await(read, "GetFormatAsync completed"));
                Assert.IsTrue(Await(has, "HasFormatAsync completed"));
                Assert.IsFalse(Await(hasMarkdown, "HasFormatAsync for another type completed"));
                Assert.IsNull(Await(clipboard.GetFormatAsync("text/markdown"), "a type the owner does not list, which xclip would answer with its data"));
            }

            // Its own content it answers itself.
            var content = new ClipboardContent("plain");
            content.Set("text/html", "<i>ours</i>");
            Assert.IsTrue(clipboard.SetContentAsync(content).Result);
            Assert.AreEqual("<i>ours</i>", Await(clipboard.GetFormatAsync("text/html"), "own"));
            Assert.IsTrue(Await(clipboard.HasFormatAsync("text/plain"), "own"));
            Assert.IsFalse(Await(clipboard.HasFormatAsync("text/markdown"), "own"));
            window.Close();
        }
    }

    [TestMethod]
    public void TheClipboardRoundTripsPngImagesWithXclip()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            X11Clipboard clipboard = (X11Clipboard)platform.Clipboard!;
            byte[] png = Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==");
            Assert.IsTrue(clipboard.SetImageAsync(png).Result, "took the selection for the image");
            Assert.AreEqual(true, clipboard.HasImage);
            Assert.AreEqual(false, clipboard.HasText);
            Assert.IsTrue(clipboard.HasFormatAsync("image/png").Result);

            string pasted = Path.Combine(x.RuntimeDirectory, "pasted.png");
            Task read = Task.Run(() => x.Run("sh", "-c \"xclip -selection clipboard -t image/png -o > '" + pasted + "'\""));
            _ = read.ContinueWith(_ => platform.Loop.Wake(), TaskContinuationOptions.ExecuteSynchronously);
            Assert.IsTrue(platform.Pump(() => read.IsCompleted, 15_000), "xclip -o finished");
            read.GetAwaiter().GetResult();
            CollectionAssert.AreEqual(png, File.ReadAllBytes(pasted));

            string imageFile = Path.Combine(x.RuntimeDirectory, "copy me.png");
            File.WriteAllBytes(imageFile, png);
            Assert.IsTrue(clipboard.SetTextAsync("ours").IsCompleted);
            x.Run("sh", "-c \"xclip -i -selection clipboard -t image/png < '" + imageFile + "' > /dev/null 2>&1\"");
            Assert.IsTrue(platform.Pump(() => !clipboard.OwnsSelection, 5000), "xclip took the selection for the image");
            CollectionAssert.AreEqual(png, ReadImage(clipboard, platform, "image/png"));

            window.Close();
        }
    }

    [TestMethod]
    public void TheClipboardRoundTripsFilesWithXclipAndSaysWhichWereCut()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            X11Clipboard clipboard = (X11Clipboard)platform.Clipboard!;
            string first = Path.Combine(x.RuntimeDirectory, "a b é.txt"), second = Path.Combine(x.RuntimeDirectory, "100% #1.png");
            File.WriteAllText(first, "a");
            File.WriteAllText(second, "b");

            Assert.IsTrue(clipboard.SetFilesAsync([StorageItem.FromPath(first), StorageItem.FromPath(second)], cut: true).Result);
            Assert.AreEqual(true, clipboard.HasFiles);
            Assert.AreEqual(false, clipboard.HasText);
            Assert.AreEqual(false, clipboard.HasImage);
            Assert.IsTrue(clipboard.HasCutFilesAsync().Result);
            CollectionAssert.AreEqual(new[] { first, second }, Array.ConvertAll(clipboard.GetFilesAsync().Result!, f => f.LocalPath));
            Task<string> paste = Task.Run(() => x.Run("xclip", "-o -selection clipboard -t x-special/gnome-copied-files"));
            _ = paste.ContinueWith(_ => platform.Loop.Wake(), TaskContinuationOptions.ExecuteSynchronously);
            Assert.IsTrue(platform.Pump(() => paste.IsCompleted, 15_000), "xclip -o finished");
            Assert.AreEqual("cut\n" + DragFormats.FileUri(first) + "\n" + DragFormats.FileUri(second), paste.Result);

            string theirs = WriteFile(x, "copy\n" + DragFormats.FileUri(second));
            x.Run("sh", "-c \"xclip -i -selection clipboard -t x-special/gnome-copied-files < " + theirs + " > /dev/null 2>&1\"");
            Assert.IsTrue(platform.Pump(() => !clipboard.OwnsSelection, 5000), "xclip took the selection");
            ValueTask<StorageItem[]?> files = clipboard.GetFilesAsync();
            ValueTask<bool> cut = clipboard.HasCutFilesAsync();
            Assert.IsTrue(platform.Pump(() => files.IsCompleted && cut.IsCompleted, 15_000), "the reads completed");
            CollectionAssert.AreEqual(new[] { second }, Array.ConvertAll(files.Result!, f => f.LocalPath));
            Assert.IsFalse(cut.Result);
            window.Close();
        }
    }

    [TestMethod]
    public void FilesOnTheClipboardGoThroughTheDocumentPortalForASandbox()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using DocumentsStandIn documents = new(bus.Address);
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x);
        platform.PortalBusAddress = bus.Address;
        using IDisposable context = PlatformContext.Install(platform);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            X11Clipboard clipboard = (X11Clipboard)platform.Clipboard!;
            StorageItem[] many = [.. Enumerable.Range(0, 20).Select(i =>
            {
                string path = Path.Combine(x.RuntimeDirectory, "file " + i);
                File.WriteAllText(path, "a");
                return StorageItem.FromPath(path);
            })];
            string Paste(string type)
            {
                Task<string> paste = Task.Run(() => x.Run("xclip", "-o -selection clipboard -t " + type));
                _ = paste.ContinueWith(_ => platform.Loop.Wake(), TaskContinuationOptions.ExecuteSynchronously);
                Assert.IsTrue(platform.Pump(() => paste.IsCompleted, 15_000), "xclip -o finished");
                return paste.Result;
            }

            documents.ReadOnlyFiles = true;
            Assert.IsTrue(clipboard.SetFilesAsync(many).Result);
            Assert.IsEmpty(documents.Calls, "a copy alone registers nothing");
            StringAssert.StartsWith(Paste("TARGETS"), "TARGETS\nTIMESTAMP\napplication/vnd.portal.filetransfer\ntext/uri-list\n");
            Assert.AreEqual("key-2", Paste("application/vnd.portal.filetransfer"));
            CollectionAssert.AreEqual(new[]
            {
                "StartTransfer writable=1 autostop=1", "AddFiles key-1 16", "StopTransfer key-1",
                "StartTransfer writable=0 autostop=1", "AddFiles key-2 16", "AddFiles key-2 4",
            }, documents.Calls.ToArray());
            StringAssert.StartsWith(Paste("text/uri-list"), "file:///");

            documents.Files["theirs"] = ["/run/user/1000/doc/1/a b.txt"];
            foreach (string key in new[] { "theirs", "unknown" })
            {
                Assert.IsTrue(clipboard.SetTextAsync("ours").Result);
                x.Run("sh", "-c \"xclip -i -selection clipboard -t application/vnd.portal.filetransfer < " + WriteFile(x, key) + " > /dev/null 2>&1\"");
                Assert.IsTrue(platform.Pump(() => !clipboard.OwnsSelection, 5000), "xclip took the selection");
                ValueTask<StorageItem[]?> files = clipboard.GetFilesAsync();
                Assert.IsTrue(platform.Pump(() => files.IsCompleted, 15_000), "GetFilesAsync completed");
                Assert.AreEqual(key == "theirs" ? "/run/user/1000/doc/1/a b.txt" : null, files.Result?.Single().LocalPath);
            }

            window.Close();
        }
    }

    private static byte[] ReadImage(X11Clipboard clipboard, LinuxPlatform platform, string what)
    {
        byte[]? data = null;
        for (int tries = 0; tries < 50 && data is null; tries++)
        {
            ValueTask<byte[]?> read = clipboard.GetImageAsync();
            Assert.IsTrue(platform.Pump(() => read.IsCompleted, 15_000), "GetImageAsync completed (" + what + ")");
            data = read.Result;
            if (data is null)
                Thread.Sleep(100);
        }

        Assert.IsNotNull(data, "read the image (" + what + ")");
        return data;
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
            Assert.IsTrue(display.CursorsFromTheme > 0, "libXcursor found the theme's cursors");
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
