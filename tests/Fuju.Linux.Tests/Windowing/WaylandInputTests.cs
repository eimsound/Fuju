using Fuju.Graphics;
using Fuju.Linux.Wayland;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// Input on Wayland windows, on headless sway through virtual devices (wl_inject): pointer, clicks, scrolling,
/// keyboard focus, keys through xkb layouts, key repeat, compose sequences, an input method through text-input-v3,
/// the clipboard and cursor shapes.
/// </summary>
[TestClass]
public sealed class WaylandInputTests
{
    private const uint KeyA = 30;
    private const uint KeyE = 18;
    private const uint KeyY = 21;
    private const uint KeyEqual = 13;
    private const uint KeyBackspace = 14;

    public TestContext TestContext { get; set; } = null!;

    private sealed class Session : IDisposable
    {
        public Sway Sway { get; }
        public Injector Input { get; }
        public LinuxPlatform Platform { get; }
        public IPlatformWindow Window { get; }
        public RecordingEvents Events { get; }

        public Session(bool inputMethod = false, float scale = 1)
        {
            Sway = new Sway(scale);
            Input = new Injector(Sway, inputMethod);
            (Platform, Window, Events) = WaylandWindowTests.Open(Sway);
            WaylandWindowTests.DrawAndSettle(Platform, Window, Events);
            // The output's scale arrives once the surface is mapped.
            Platform.Pump(() => Window.IsFocused && Window.Scale == scale, 3000);
            Input.Extent((int)(Sway.Width / scale), (int)(Sway.Height / scale));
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

        s.Input.Move(900, 700);
        s.Pump(() => s.Events.Pointer[^1].Kind == PointerEventKind.Leave, "a leave when the pointer leaves the window");
    }

    [TestMethod]
    public void PointerPositionsAreLogicalOnAFractionalOutput()
    {
        using Session s = new(scale: 1.5f);
        Assert.AreEqual(1.5f, s.Window.Scale);
        s.Input.Move(200, 100);
        s.Pump(() => s.Events.Pointer.Exists(p => p.Kind == PointerEventKind.Move && p.Position == new Point(200, 100)),
            "the position is in logical pixels; last " + (s.Events.Pointer.Count > 0 ? s.Events.Pointer[^1].Position.X + "," + s.Events.Pointer[^1].Position.Y : "none"));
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
    public void DeadKeysComposeThroughTheCompositionCallbacks()
    {
        using Session s = new();
        s.Input.Keymap("de");
        s.Window.SetTextInput(new TextInputState(true, new Rect(10, 10, 1, 16), TextInputPurpose.Text));
        s.Input.Tap(KeyEqual); // dead_acute
        s.Pump(() => s.Events.TextLog.Count >= 2, "a composition starts at the dead key");
        Assert.AreEqual("start", s.Events.TextLog[0]);
        StringAssert.StartsWith(s.Events.TextLog[1], "update:");
        s.Input.Tap(KeyE);
        s.Pump(() => s.Events.TextLog.Count >= 4, "the composition ends with é");
        CollectionAssert.AreEqual(new[] { "text:é", "end" }, s.Events.TextLog.GetRange(2, 2), string.Join(" ", s.Events.TextLog));
    }

    [TestMethod]
    [TestCategory("RealTime")]
    public void HeldKeysRepeatAtTheCompositorsRate()
    {
        using Session s = new();
        s.Window.SetTextInput(new TextInputState(true, new Rect(10, 10, 1, 16), TextInputPurpose.Text));
        (int rate, int delay) = ((WaylandDisplay)s.Platform.Connection).Seat!.RepeatInfo;
        TestContext.WriteLine("repeat rate " + rate + "/s, delay " + delay + " ms");
        s.Input.Key(KeyBackspace, true);
        s.Platform.Pump(() => false, delay + 400);
        s.Input.Key(KeyBackspace, false);
        s.Pump(() => s.Events.Keys.Exists(k => k.Kind == KeyEventKind.Up), "the release");
        int repeats = s.Events.Keys.FindAll(k => k.Kind == KeyEventKind.Down && k.IsRepeat).Count;
        TestContext.WriteLine("repeats in " + (delay + 400) + " ms: " + repeats);
        Assert.IsTrue(repeats >= rate * 400 / 1000 / 2 && repeats <= rate * 400 / 1000 + 3, "repeats " + repeats);
        int afterRelease = s.Events.Keys.Count;
        s.Platform.Pump(() => false, 300);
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
    public void TheClipboardRoundTripsTextWithOtherClients()
    {
        using Session s = new();
        IClipboard clipboard = s.Platform.Clipboard ?? throw new AssertFailedException("no clipboard");
        s.Input.Tap(KeyA); // A recent input serial for the selection request.
        s.Pump(() => s.Events.Keys.Count >= 2, "keys");

        ValueTask<bool> set = clipboard.SetTextAsync("héllo from Fuju");
        s.Pump(() => set.IsCompleted, "SetTextAsync completes");
        Assert.IsTrue(set.Result);
        Task<string> paste = Task.Run(() => s.Sway.Run("wl-paste", "--no-newline"));
        _ = paste.ContinueWith(_ => s.Platform.Loop.Wake(), TaskContinuationOptions.ExecuteSynchronously);
        s.Pump(() => paste.IsCompleted, "wl-paste finished");
        Assert.AreEqual("héllo from Fuju", paste.Result);

        s.Sway.Run("wl-copy", "--", "from another client");
        // The compositor cancels our source when another client takes the selection.
        s.Pump(() => !((WaylandClipboard)clipboard).OwnsSelection, "the selection moved to wl-copy");
        ValueTask<string?> get = clipboard.GetTextAsync();
        s.Pump(() => get.IsCompleted, "GetTextAsync completes");
        Assert.AreEqual("from another client", get.Result);
    }

    [TestMethod]
    public void TheClipboardOffersContentsOtherFormatsToOtherClients()
    {
        using Session s = new();
        IClipboard clipboard = s.Platform.Clipboard ?? throw new AssertFailedException("no clipboard");
        s.Input.Tap(KeyA); // A recent input serial for the selection request.
        s.Pump(() => s.Events.Keys.Count >= 2, "keys");

        var content = new ClipboardContent("héllo 世界");
        content.Set("text/html", "<b>héllo</b> 世界");
        content.Set("text/markdown", "**héllo** 世界");
        content.Set("application/x-fuju-test", "custom ✓");
        Assert.IsTrue(clipboard.SetContentAsync(content).Result);
        string[] types = Paste(s, "--list-types").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        CollectionAssert.IsSubsetOf(new[] { "text/plain;charset=utf-8", "text/plain", "UTF8_STRING", "text/html", "text/markdown", "application/x-fuju-test" }, types, string.Join(" ", types));
        Assert.AreEqual("héllo 世界", Paste(s, "--no-newline --type text/plain"));
        Assert.AreEqual("<b>héllo</b> 世界", Paste(s, "--no-newline --type text/html"));
        Assert.AreEqual("**héllo** 世界", Paste(s, "--no-newline --type text/markdown"));
        Assert.AreEqual("custom ✓", Paste(s, "--no-newline --type application/x-fuju-test"));

        Assert.IsTrue(clipboard.SetContentAsync(new ClipboardContent("plain")).Result);
        CollectionAssert.DoesNotContain(Paste(s, "--list-types").Split('\n'), "text/html", "plain-text content offers the text alone");
        Assert.IsTrue(clipboard.SetContentAsync(content).Result);
        Assert.IsTrue(clipboard.SetTextAsync("text").Result);
        CollectionAssert.DoesNotContain(Paste(s, "--list-types").Split('\n'), "text/html", "text written afterwards replaces every format");
        Assert.AreEqual("text", Paste(s, "--no-newline"));
    }

    /// <summary>Runs wl-paste while the platform serves the selection from its event loop.</summary>
    private static string Paste(Session s, string arguments)
    {
        Task<string> paste = Task.Run(() => s.Sway.Run("wl-paste", arguments));
        _ = paste.ContinueWith(_ => s.Platform.Loop.Wake(), TaskContinuationOptions.ExecuteSynchronously);
        s.Pump(() => paste.IsCompleted, "wl-paste " + arguments);
        return paste.Result;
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

    [TestMethod]
    public void FocusMovesToAnotherWindowAndBack()
    {
        using Session s = new();
        RecordingEvents second = new();
        IPlatformWindow other = s.Platform.CreateWindow(new WindowOptions("Second", new Size(200, 150)), second);
        second.Window = other;
        WaylandWindowTests.DrawAndSettle(s.Platform, other, second);
        s.Pump(() => other.IsFocused && !s.Window.IsFocused, "the new window takes the focus");
        Assert.AreEqual(false, s.Events.Focus[^1]);
        other.Close();
        s.Pump(() => s.Window.IsFocused, "the focus comes back");
        Assert.AreEqual(true, s.Events.Focus[^1]);
    }
}
