using Fuju.Linux.Platform;
using Fuju.Linux.Wayland;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// Input on Wayland windows, on headless sway through virtual devices (wl_inject): pointer, clicks, scrolling,
/// keyboard focus, keys through xkb layouts, key repeat, an input method through text-input-v3,
/// the clipboard and cursor shapes.
/// </summary>
[TestClass]
public sealed class WaylandInputTests
{
    private const uint KeyA = 30;
    private const uint KeyY = 21;
    private const uint KeyBackspace = 14;

    private sealed class Session : IDisposable
    {
        public Sway Sway { get; }
        public Injector Input { get; }
        public LinuxPlatform Platform { get; }
        public IPlatformWindow Window { get; }
        public RecordingEvents Events { get; }

        public Session(bool inputMethod = false, string extraConfig = "")
        {
            Sway = new Sway(1, extraConfig);
            Input = new Injector(Sway, inputMethod);
            (Platform, Window, Events) = WaylandWindowTests.Open(Sway);
            WaylandWindowTests.DrawAndSettle(Platform, Window, Events);
            Platform.Pump(() => Window.IsFocused && Window.Scale == 1, 3000);
            Input.Extent(Sway.Width, Sway.Height);
        }

        public void Pump(Func<bool> condition, string what) => Assert.IsTrue(Platform.Pump(condition, 5000), what);

        public void Dispose()
        {
            Window.Dispose();
            Platform.Dispose();
            Input.Dispose();
            Sway.Dispose();
        }
    }

    [TestMethod]
    public void PointerMotionAndClicksArriveInLogicalCoordinatesWithClickCounts()
    {
        using Session s = new();
        s.Input.Move(120, 80);
        s.Pump(() => s.Events.Pointer.Exists(p => p.Kind == PointerEventKind.Move && p.Position == new Point(120, 80)), "no move to (120, 80)");

        s.Input.Click(120, 80);
        s.Input.Click(120, 80);
        s.Pump(() => s.Events.Pointer.FindAll(p => p.Kind == PointerEventKind.Up).Count == 2, "two clicks");
        List<PointerEvent> downs = s.Events.Pointer.FindAll(p => p.Kind == PointerEventKind.Down);
        Assert.AreEqual(2, downs.Count);
        Assert.AreEqual(PointerButton.Primary, downs[0].Button);
        Assert.AreEqual(1, downs[0].ClickCount);
        Assert.AreEqual(2, downs[1].ClickCount, "the second press of a double click");
        Assert.AreEqual(2, s.Events.Pointer.FindLast(p => p.Kind == PointerEventKind.Up).ClickCount, "the release carries the press's count");

        s.Input.Button(Injector.BtnRight, true);
        s.Input.Button(Injector.BtnRight, false);
        s.Pump(() => s.Events.Pointer.Exists(p => p.Kind == PointerEventKind.Up && p.Button == PointerButton.Secondary), "a secondary click");
    }

    [TestMethod]
    public void WheelNotchesAndTouchpadScrollsBecomeScrollEvents()
    {
        using Session s = new();
        s.Input.Move(100, 100);
        s.Input.Send("axis v 15 wheel 120");
        s.Pump(() => s.Events.Scrolls.Count == 1, "a wheel notch");
        ScrollEvent wheel = s.Events.Scrolls[0];
        Assert.AreEqual(WaylandSeat.PixelsPerNotch, wheel.DeltaY, "one notch down");
        Assert.AreEqual(0f, wheel.DeltaX);
        Assert.IsFalse(wheel.IsPrecise);
        Assert.AreEqual(new Point(100, 100), wheel.Position);

        s.Input.Send("axis h -2.5 finger");
        s.Input.Send("axis h -4 finger");
        s.Input.Send("axisstop h");
        s.Pump(() => s.Events.Scrolls.Count == 4, "three touchpad frames, got " + s.Events.Scrolls.Count);
        // wlroots before 0.18 sends a virtual pointer's axis source one frame late, so the first touchpad frame may
        // arrive as a wheel's: what must hold is a precise gesture that begins and ends, and the whole distance.
        List<ScrollEvent> touchpad = s.Events.Scrolls.GetRange(1, 3);
        Assert.AreEqual(-6.5f, touchpad[0].DeltaX + touchpad[1].DeltaX + touchpad[2].DeltaX);
        Assert.IsTrue(touchpad.Exists(e => e.IsPrecise && e.Phase == ScrollPhase.Began), "a gesture began");
        Assert.IsTrue(touchpad[2].IsPrecise);
        Assert.AreEqual(ScrollPhase.Ended, touchpad[2].Phase, "axis_stop ends it");
        if (touchpad[0].IsPrecise)
        {
            Assert.AreEqual(ScrollPhase.Began, touchpad[0].Phase);
            Assert.AreEqual(ScrollPhase.Changed, touchpad[1].Phase);
        }
    }

    [TestMethod]
    public void KeysFollowTheKeymapAndBecomeTextOnlyWhileTextInputIsActive()
    {
        using Session s = new();
        Assert.IsTrue(s.Window.IsFocused, "a new window has the keyboard focus");
        Assert.AreEqual(true, s.Events.Focus[^1]);

        s.Input.Tap(KeyA);
        s.Pump(() => s.Events.Keys.Count == 2, "a press and a release");
        Assert.AreEqual(KeyEventKind.Down, s.Events.Keys[0].Kind);
        Assert.AreEqual(Key.FromCodePoint('a'), s.Events.Keys[0].Key);
        Assert.AreEqual(KeyEventKind.Up, s.Events.Keys[1].Kind);
        Assert.AreEqual(0, s.Events.Text.Length, "no text while text input is inactive");

        s.Window.SetTextInput(new TextInputState(true, new Rect(10, 10, 1, 16), TextInputPurpose.Text));
        s.Input.Tap(KeyA);
        s.Input.Modifiers(1, 0, 0, 0); // Shift
        s.Input.Tap(KeyA);
        s.Input.Modifiers(0, 0, 0, 0);
        s.Pump(() => s.Events.Text.ToString() == "aA", "text 'aA', got '" + s.Events.Text + "'");
        Assert.AreEqual(KeyModifiers.Shift, s.Events.Keys.FindLast(k => k.Kind == KeyEventKind.Down).Modifiers);

        // A German layout: the Y key types z.
        s.Input.Keymap("de");
        s.Input.Tap(KeyY);
        s.Pump(() => s.Events.Text.ToString() == "aAz", "the de layout's z, got '" + s.Events.Text + "'");

        // A key the core handles is not text.
        s.Events.HandleKeys = true;
        s.Input.Tap(KeyA);
        s.Pump(() => s.Events.Keys.Count >= 10, "keys");
        Assert.AreEqual("aAz", s.Events.Text.ToString());
    }

    [TestMethod]
    public void HeldKeysRepeatAtTheCompositorsRate()
    {
        using Session s = new(extraConfig: "input * repeat_delay 40\ninput * repeat_rate 50");
        s.Window.SetTextInput(new TextInputState(true, new Rect(10, 10, 1, 16), TextInputPurpose.Text));
        Assert.AreEqual((50, 40), ((WaylandDisplay)s.Platform.Connection).Seat!.RepeatInfo);
        s.Input.Key(KeyBackspace, true);
        s.Pump(() => s.Events.Keys.FindAll(k => k.Kind == KeyEventKind.Down && k.IsRepeat).Count >= 2, "key repeats");
        s.Input.Key(KeyBackspace, false);
        s.Pump(() => s.Events.Keys.Exists(k => k.Kind == KeyEventKind.Up), "the release");
        int afterRelease = s.Events.Keys.Count;
        s.Platform.Pump(() => false, 80);
        Assert.AreEqual(afterRelease, s.Events.Keys.Count, "no repeat after the release");
    }

    [TestMethod]
    public void AnInputMethodComposesAndCommitsThroughTextInputV3()
    {
        using Session s = new(inputMethod: true);
        s.Window.SetTextInput(new TextInputState(true, new Rect(30, 40, 1, 18), TextInputPurpose.Email));
        s.Platform.Pump(() => false, 60);
        s.Input.Send("sync");
        Assert.IsTrue(s.Input.Events.Contains("activate"), "the input method was activated: " + string.Join(", ", s.Input.Events));
        Assert.IsTrue(s.Input.Events.Exists(e => e.StartsWith("content_type 0 ", StringComparison.Ordinal)), "the content type was sent");

        s.Input.Send("preedit 0 3 ni");
        s.Input.Send("done");
        s.Pump(() => s.Events.TextLog.Count >= 2, "a composition");
        CollectionAssert.AreEqual(new[] { "start", "update:ni|0|2" }, s.Events.TextLog, string.Join(" ", s.Events.TextLog));

        s.Input.Send("commit 你");
        s.Input.Send("done");
        s.Pump(() => s.Events.TextLog.Count >= 4, "the commit");
        CollectionAssert.AreEqual(new[] { "start", "update:ni|0|2", "text:你", "end" }, s.Events.TextLog, string.Join(" ", s.Events.TextLog));

        s.Window.SetTextInput(default);
        s.Platform.Pump(() => false, 60);
        s.Input.Send("sync");
        Assert.AreEqual("deactivate", s.Input.Events.FindLast(e => e is "activate" or "deactivate"));
    }

    [TestMethod]
    public void TheInputMethodIsToldTheTextAroundTheCaretAndDeletesThroughIt()
    {
        using Session s = new(inputMethod: true);
        Rect caret = new(30, 40, 1, 18);
        int version = 1;
        TextInputState At(int position) =>
            new(true, caret, TextInputPurpose.Text) { Content = new TextInputContent(s.Events.Document.Length, position, position, -1, 0, version++) };
        // The core applies a replacement and reports the new state before it returns.
        s.Events.Replaced = (start, length, text) =>
        {
            s.Events.Document = s.Events.Document.Remove(start, length).Insert(start, text);
            s.Window.SetTextInput(At(start + text.Length));
        };
        // The compositor passes a commit on to the input method once it has read it, which may take more than one sync.
        void Await(params string[] entries)
        {
            for (int i = 0; i < 100 && !entries.All(s.Input.Events.Contains); i++)
            {
                s.Platform.Pump(() => false, 20);
                s.Input.Send("sync");
            }
            CollectionAssert.IsSubsetOf(entries, s.Input.Events, string.Join(", ", s.Input.Events));
            s.Input.Events.Clear();
        }

        s.Events.Document = "añ漢😀b";
        s.Window.SetTextInput(At(5));
        // Byte offsets: a 1, ñ 2, 漢 3, 😀 4; a change the input method did not make has the cause "other".
        Await("surrounding 10 10 añ漢😀b", "cause 1");

        // 漢😀 before the caret and b after it, in bytes; the change it causes is the input method's.
        s.Input.Send("delete 7 1");
        s.Input.Send("done");
        s.Pump(() => s.Events.TextLog.Count >= 1, "the deletion");
        CollectionAssert.AreEqual(new[] { "replace:2|4|" }, s.Events.TextLog);
        Await("surrounding 3 3 añ", "cause 0");

        // During a composition the surrounding text leaves the preedit out; a deletion ends it, and the preedit sent
        // with the deletion starts the next.
        s.Input.Send("preedit 2 2 ka");
        s.Input.Send("done");
        s.Pump(() => s.Events.TextLog.Count >= 3, "a composition");
        s.Input.Send("delete 2 0");
        s.Input.Send("preedit 2 2 ka");
        s.Input.Send("done");
        s.Pump(() => s.Events.TextLog.Count >= 7, "the deletion during the composition");
        CollectionAssert.AreEqual(new[] { "replace:2|4|", "start", "update:ka|2|0", "end", "replace:1|1|", "start", "update:ka|2|0" },
            s.Events.TextLog, string.Join(" ", s.Events.TextLog));
        Await("surrounding 1 1 a");

        // A password box shows nothing: what the input method is told with its content type holds no text.
        s.Window.SetTextInput(new TextInputState(true, caret, TextInputPurpose.Password));
        List<string> told = [];
        for (int i = 0; i < 100 && !told.Exists(e => e.StartsWith("content_type ", StringComparison.Ordinal)); i++)
        {
            s.Platform.Pump(() => false, 20);
            s.Input.Send("sync");
            told.AddRange(s.Input.Events);
            s.Input.Events.Clear();
        }
        Assert.IsTrue(told.Exists(e => e.StartsWith("content_type ", StringComparison.Ordinal)), string.Join(", ", told));
        Assert.IsFalse(told.Exists(e => e.StartsWith("surrounding ", StringComparison.Ordinal) && e != "surrounding 0 0 "),
            "surrounding text for a password box: " + string.Join(", ", told));
    }

    [TestMethod]
    public void TheClipboardRoundTripsTextWithOtherClients()
    {
        using Session s = new();
        IClipboard clipboard = s.Platform.Clipboard ?? throw new AssertFailedException("no clipboard");
        s.Input.Tap(KeyA); // A recent input serial for the selection request.
        s.Pump(() => s.Events.Keys.Count >= 2, "keys");

        ValueTask<bool> replaced = clipboard.SetTextAsync("first");
        ValueTask<bool> set = clipboard.SetTextAsync("héllo from Fuju");
        s.Pump(() => set.IsCompleted, "SetTextAsync completes");
        Assert.IsTrue(replaced.IsCompletedSuccessfully);
        Assert.IsFalse(replaced.Result);
        Assert.IsTrue(set.Result);
        Assert.AreEqual("héllo from Fuju", Paste());

        string Paste()
        {
            Task<string> paste = Task.Run(() => s.Sway.Run("wl-paste", "--no-newline"));
            _ = paste.ContinueWith(_ => s.Platform.Loop.Wake(), TaskContinuationOptions.ExecuteSynchronously);
            s.Pump(() => paste.IsCompleted, "wl-paste finished");
            return paste.Result;
        }

        s.Sway.Run("wl-copy", "--", "from another client");
        // The compositor cancels our source when another client takes the selection.
        s.Pump(() => !((WaylandClipboard)clipboard).OwnsSelection, "the selection moved to wl-copy");
        ValueTask<string?> get = clipboard.GetTextAsync();
        s.Pump(() => get.IsCompleted, "GetTextAsync completes");
        Assert.AreEqual("from another client", get.Result);

        // Leave another client's offer queued. Our serial predates that copy, and the offer alone must
        // not turn a refused write into success even when both clients advertise the same text types.
        s.Sway.Run("wl-copy", "--", "another offer");
        ValueTask<bool> stale = clipboard.SetTextAsync("older input");
        s.Pump(() => stale.IsCompleted, "the write with the old serial finished");
        Assert.AreEqual(Paste() == "older input", stale.Result);

        // Another client's HTML: offered by type, read through a pipe like the text.
        s.Sway.Run("wl-copy", "--type text/html --", "<b>héllo</b> 世界");
        s.Pump(() => clipboard.HasFormatAsync("text/html").Result, "the HTML offer arrived");
        Assert.IsFalse(clipboard.HasFormatAsync("text/markdown").Result);
        ValueTask<string?> html = clipboard.GetFormatAsync("TEXT/HTML");
        s.Pump(() => html.IsCompleted, "GetFormatAsync completes");
        Assert.AreEqual("<b>héllo</b> 世界", html.Result);
        Assert.IsNull(clipboard.GetFormatAsync("text/markdown").Result);
    }

    [TestMethod]
    public void TheClipboardRoundTripsFilesWithOtherClientsAndSaysWhichWereCut()
    {
        using Session s = new();
        IClipboard clipboard = s.Platform.Clipboard ?? throw new AssertFailedException("no clipboard");
        s.Input.Tap(KeyA);
        s.Pump(() => s.Events.Keys.Count >= 2, "keys");
        string file = Path.Combine(s.Sway.RuntimeDirectory, "a b é.txt");
        File.WriteAllText(file, "a");

        ValueTask<bool> set = clipboard.SetFilesAsync([StorageItem.FromPath(file)], cut: true);
        s.Pump(() => set.IsCompleted, "SetFilesAsync completes");
        Assert.IsTrue(set.Result);
        Assert.AreEqual(true, clipboard.HasFiles);
        Assert.AreEqual(false, clipboard.HasText);
        Assert.IsTrue(clipboard.HasCutFilesAsync().Result);
        Assert.AreEqual(file, clipboard.GetFilesAsync().Result!.Single().LocalPath);
        Task<string> paste = Task.Run(() => s.Sway.Run("wl-paste", "--no-newline --type x-special/gnome-copied-files"));
        _ = paste.ContinueWith(_ => s.Platform.Loop.Wake(), TaskContinuationOptions.ExecuteSynchronously);
        s.Pump(() => paste.IsCompleted, "wl-paste finished");
        Assert.AreEqual("cut\n" + DragFormats.FileUri(file), paste.Result);

        s.Sway.Run("wl-copy", "--type text/uri-list -- " + DragFormats.FileUri(file));
        s.Pump(() => !((WaylandClipboard)clipboard).OwnsSelection, "the selection moved to wl-copy");
        s.Pump(() => clipboard.HasFiles == true, "the file offer arrived");
        ValueTask<StorageItem[]?> get = clipboard.GetFilesAsync();
        s.Pump(() => get.IsCompleted, "GetFilesAsync completes");
        Assert.AreEqual(file, get.Result!.Single().LocalPath);
        Assert.IsFalse(clipboard.HasCutFilesAsync().Result, "no type says so");
    }

    [TestMethod]
    public void FilesOnTheClipboardGoThroughTheDocumentPortalForASandbox()
    {
        using PrivateBus bus = new();
        using DocumentsStandIn documents = new(bus.Address);
        documents.Files["theirs"] = ["/run/user/1000/doc/1/a b.txt"];
        using Session s = new();
        s.Platform.PortalBusAddress = bus.Address;
        using IDisposable context = PlatformContext.Install(s.Platform);
        IClipboard clipboard = s.Platform.Clipboard ?? throw new AssertFailedException("no clipboard");
        s.Input.Tap(KeyA);
        s.Pump(() => s.Events.Keys.Count >= 2, "keys");

        ValueTask<bool> set = clipboard.SetFilesAsync([StorageItem.FromPath(bus.RuntimeDirectory)]);
        s.Pump(() => set.IsCompleted, "SetFilesAsync completes");
        Assert.IsTrue(set.Result);
        Assert.IsEmpty(documents.Calls, "a copy alone registers nothing");
        Task<string> paste = Task.Run(() => s.Sway.Run("wl-paste", "--no-newline --type application/vnd.portal.filetransfer"));
        _ = paste.ContinueWith(_ => s.Platform.Loop.Wake(), TaskContinuationOptions.ExecuteSynchronously);
        s.Pump(() => paste.IsCompleted, "wl-paste finished");
        Assert.AreEqual("key-1", paste.Result);

        s.Sway.Run("wl-copy", "--type application/vnd.portal.filetransfer -- theirs");
        s.Pump(() => !((WaylandClipboard)clipboard).OwnsSelection, "the selection moved to wl-copy");
        s.Pump(() => clipboard.HasFiles == true, "the file offer arrived");
        ValueTask<StorageItem[]?> get = clipboard.GetFilesAsync();
        s.Pump(() => get.IsCompleted, "GetFilesAsync completes");
        Assert.AreEqual("/run/user/1000/doc/1/a b.txt", get.Result!.Single().LocalPath);
    }

    [TestMethod]
    public void TheClipboardRoundTripsPngImagesWithOtherClients()
    {
        using Session s = new();
        IClipboard clipboard = s.Platform.Clipboard ?? throw new AssertFailedException("no clipboard");
        s.Input.Tap(KeyA);
        s.Pump(() => s.Events.Keys.Count >= 2, "keys");
        byte[] png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==");

        ValueTask<bool> set = clipboard.SetImageAsync(png);
        s.Pump(() => set.IsCompleted, "SetImageAsync completes");
        Assert.IsTrue(set.Result);
        Assert.AreEqual(true, clipboard.HasImage);
        Assert.AreEqual(false, clipboard.HasText);
        Assert.IsTrue(clipboard.HasFormatAsync("image/png").Result);

        string pasted = Path.Combine(s.Sway.RuntimeDirectory, "pasted.png");
        Task paste = Task.Run(() => s.Sway.Run("sh", "-c \"wl-paste --no-newline --type image/png > '" + pasted + "'\""));
        _ = paste.ContinueWith(_ => s.Platform.Loop.Wake(), TaskContinuationOptions.ExecuteSynchronously);
        s.Pump(() => paste.IsCompleted, "wl-paste finished");
        paste.GetAwaiter().GetResult();
        CollectionAssert.AreEqual(png, File.ReadAllBytes(pasted));

        string imageFile = Path.Combine(s.Sway.RuntimeDirectory, "copy me.png");
        File.WriteAllBytes(imageFile, png);
        s.Sway.Run("sh", "-c \"wl-copy --type image/png < '" + imageFile + "'\"");
        s.Pump(() => !((WaylandClipboard)clipboard).OwnsSelection, "the selection moved to wl-copy");
        s.Pump(() => clipboard.HasImage == true, "the image offer arrived");
        ValueTask<byte[]?> get = clipboard.GetImageAsync();
        s.Pump(() => get.IsCompleted, "GetImageAsync completes");
        CollectionAssert.AreEqual(png, get.Result);
    }

    [TestMethod]
    public void CursorShapesAreSetByNameWhenThePointerIsOverTheContent()
    {
        using Session s = new();
        s.Input.Move(100, 100);
        s.Pump(() => s.Events.Pointer.Count > 0, "the pointer entered");
        WaylandCursor cursor = ((WaylandDisplay)s.Platform.Connection).Seat!.CursorDevice!;
        Assert.IsTrue(cursor.UsesShapes, "sway offers cursor-shape-v1");
        s.Window.SetCursor(CursorShape.Text);
        Assert.AreEqual(CursorShape.Text, cursor.Current);
        s.Input.Move(900, 700);
        s.Pump(() => s.Events.Pointer[^1].Kind == PointerEventKind.Leave, "left");
        s.Window.SetCursor(CursorShape.PointingHand);
        Assert.AreEqual(CursorShape.Text, cursor.Current, "not applied while the pointer is elsewhere");
        s.Input.Move(100, 100);
        s.Pump(() => s.Events.Pointer[^1].Kind == PointerEventKind.Move, "back");
        Assert.AreEqual(CursorShape.PointingHand, cursor.Current, "the kept shape comes back with the pointer");
    }
}
