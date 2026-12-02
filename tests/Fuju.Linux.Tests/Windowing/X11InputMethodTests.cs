using System.Diagnostics;
using Fuju.Graphics;
using Fuju.Linux.DBus;
using Fuju.Linux.InputMethods;
using Fuju.Linux.X11;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// The X11 input method (IBus over D-Bus) against a stand-in IBus on a private dbus-daemon, driven by real key events
/// on Xvfb (xdotool): the context's set-up, focus, cursor location, content type, reset, commits, preedits, keys taken
/// and declined, forwarded keys, the order of keys, time-outs and a daemon that leaves. The address resolution and the
/// IBusText reader are tested on their own.
/// </summary>
[TestClass]
public sealed class X11InputMethodTests
{
    private const uint Apostrophe = 0x27, Space = 0x20;

    private static readonly Rect Caret = new(10, 20, 2, 16);

    private static TextInputState Active(TextInputPurpose purpose = TextInputPurpose.Text) => new(true, Caret, purpose);

    private static X11Display Display(LinuxPlatform platform) => (X11Display)platform.Connection;

    /// <summary>Opens a focused window whose input method is the stand-in on <paramref name="bus"/>, with text input active and the context focused in.</summary>
    private static (LinuxPlatform Platform, X11Window Window, RecordingEvents Events) Open(Xvfb x, string address, bool activate = true)
    {
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = X11WindowTests.Open(x);
        Display(platform).InputMethodAddress = address;
        X11WindowTests.DrawAndSettle(platform, window, events);
        Assert.IsTrue(platform.Pump(() => window.IsFocused, 3000), "the window takes the focus");
        if (activate)
        {
            window.SetTextInput(Active());
            Assert.IsTrue(platform.Pump(() => Display(platform).InputMethod?.IsFocusedIn == true, 5000),
                "the context was not focused in: " + Display(platform).InputMethod?.Problem);
        }
        return (platform, window, events);
    }

    private static void Pump(LinuxPlatform platform, Func<bool> condition, string what, int timeout = 5000) =>
        Assert.IsTrue(platform.Pump(condition, timeout), what);

    [TestMethod]
    public void TheContextIsCreatedFocusedAndToldWhereTheCaretIs()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using IBusStandIn ibus = new(bus.Address);
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, bus.Address, activate: false);
        using (platform)
        {
            Assert.IsNull(Display(platform).InputMethod, "nothing is created before a window takes text");
            x.XDoTool("windowmove " + window.Id + " 100 50");
            platform.Pump(() => false, 60);
            window.SetTextInput(Active());
            Pump(platform, () => ibus.Has("SetCursorLocation:110,70,2,16"), "cursor location in screen pixels; log: " + string.Join(" ", ibus.Log));
            CollectionAssert.AreEqual(new[]
            {
                "CreateInputContext:Fuju:org.freedesktop.IBus",
                "SetCapabilities:9",
                "Set:ClientCommitPreedit:True",
                "FocusIn",
                "Set:ContentType:0,0",
                "SetCursorLocation:110,70,2,16",
            }, ibus.Log);

            // The caret moves, the purpose changes: only what changed is sent.
            window.SetTextInput(new TextInputState(true, new Rect(30, 20, 2, 16), TextInputPurpose.Email));
            window.SetTextInput(new TextInputState(true, new Rect(30, 20, 2, 16), TextInputPurpose.Email));
            Pump(platform, () => ibus.Has("SetCursorLocation:130,70,2,16"), "the moved caret");
            CollectionAssert.AreEqual(new[] { "Set:ContentType:6,0", "SetCursorLocation:130,70,2,16" }, ibus.Log[6..]);

            // A move of the window is read again before the next key.
            x.XDoTool("windowmove " + window.Id + " 200 60");
            platform.Pump(() => false, 60);
            x.XDoTool("key a");
            Pump(platform, () => ibus.Has("SetCursorLocation:230,80,2,16"), "the caret after the window moved: " + string.Join(" ", ibus.Log));

            // Text input stops: the context is reset and focused out; a password field keeps it out.
            window.SetTextInput(TextInputState.Inactive);
            Pump(platform, () => ibus.Has("FocusOut"), "focus out");
            int count = ibus.Log.Length;
            CollectionAssert.AreEqual(new[] { "Reset", "FocusOut" }, ibus.Log[(count - 2)..]);
            window.SetTextInput(Active(TextInputPurpose.Password));
            x.XDoTool("key b");
            Pump(platform, () => events.Text.ToString().EndsWith('b'), "a password field takes keys directly");
            platform.Pump(() => false, 40);
            Assert.AreEqual(count, ibus.Log.Length, "nothing goes to the input method for a password: " + string.Join(" ", ibus.Log[count..]));

            window.SetTextInput(Active());
            Pump(platform, () => ibus.Log.Length > count && ibus.Log[^1].StartsWith("SetCursorLocation", StringComparison.Ordinal), "back in");
            Assert.AreEqual("FocusIn Set:ContentType:0,0 SetCursorLocation:210,80,2,16", string.Join(" ", ibus.Log[count..]), string.Join(" ", ibus.Log));
            window.Close();
            Pump(platform, () => ibus.Log[^1] == "FocusOut", "a closed window focuses the context out");
        }
    }

    [TestMethod]
    public void FocusFollowsTheWindowThatHasIt()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using IBusStandIn ibus = new(bus.Address);
        (LinuxPlatform platform, X11Window first, RecordingEvents events) = Open(x, bus.Address);
        using (platform)
        {
            RecordingEvents secondEvents = new();
            X11Window second = (X11Window)platform.CreateWindow(new WindowOptions("second", new Size(200, 100)), secondEvents);
            secondEvents.Window = second;
            second.SetTextInput(Active());
            Pump(platform, () => second.IsFocused && !first.IsFocused, "the new window takes the focus");
            Pump(platform, () => Display(platform).InputMethod!.Window == second, "the context follows");
            const string expected = "FocusIn Set:ContentType:0,0 SetCursorLocation:10,20,2,16 Reset FocusOut FocusIn";
            Pump(platform, () => string.Join(" ", ibus.Log).Contains(expected, StringComparison.Ordinal), "focus moved: " + string.Join(" ", ibus.Log));

            x.XDoTool("key a");
            Pump(platform, () => secondEvents.Text.ToString() == "a", "the key went to the focused window");
            Assert.AreEqual(0, events.Text.Length);
            second.Close();
            first.Close();
        }
    }

    [TestMethod]
    public void PreeditsBecomeACompositionAndCommitsEndIt()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using IBusStandIn ibus = new(bus.Address);
        // A postfix engine like m17n's latn-post, as ibus-daemon drives it: a letter starts a preedit, an apostrophe
        // accents it, a space commits it (then the preedit is hidden).
        ibus.Engine = (engine, keyval, _, state) =>
        {
            if ((state & IBusStandIn.ReleaseMask) != 0)
                return false;
            if (keyval == 'a')
            {
                engine.UpdatePreedit("a", 1, true);
                return true;
            }
            if (keyval == Apostrophe && engine.Preedit == "a")
            {
                engine.UpdatePreedit("á", 1, true);
                return true;
            }
            if (keyval == Space && engine.Preedit.Length > 0)
            {
                engine.Commit(engine.Preedit);
                engine.HidePreedit();
                return true;
            }
            return false;
        };
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, bus.Address);
        using (platform)
        {
            x.XDoTool("key a apostrophe space b");
            Pump(platform, () => events.Text.ToString() == "áb", "text 'áb', got " + string.Join(" ", events.TextLog));
            CollectionAssert.AreEqual(new[] { "start", "update:a|1|0", "update:á|1|0", "text:á", "end", "text:b" }, events.TextLog);
            List<KeyCode> downs = events.Keys.FindAll(k => k.Kind == KeyEventKind.Down).ConvertAll(k => k.Code);
            CollectionAssert.AreEqual(new[] { KeyCode.KeyA, KeyCode.KeyB }, downs, "keys pressed while composing go to the input method alone");
            Assert.IsFalse(window.IsComposing);

            // Presses and releases both reach the input method, with keycode - 8 and the X state.
            string log = string.Join(" ", ibus.Log);
            StringAssert.Contains(log, "ProcessKeyEvent:97,30,0 ProcessKeyEvent:97,30," + IBusStandIn.ReleaseMask, log);
            x.XDoTool("key shift+b");
            Pump(platform, () => events.Text.ToString() == "ábB", "shift");
            Assert.IsTrue(ibus.Has("ProcessKeyEvent:66,48,1"), string.Join(" ", ibus.Log));
            window.Close();
        }
    }

    [TestMethod]
    public void PreeditOffsetsAreCharactersAndAHighlightIsTheSelection()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using IBusStandIn ibus = new(bus.Address);
        ibus.Engine = (engine, keyval, _, state) =>
        {
            if ((state & IBusStandIn.ReleaseMask) != 0)
                return false;
            switch (keyval)
            {
                case 'q':
                    engine.UpdatePreedit("😀xy", 1, true); // the caret after the first character, two UTF-16 units
                    return true;
                case 'w':
                    engine.UpdatePreedit("😀xy", 3, true, 1, 3); // "xy" is the active segment
                    return true;
                case 'e':
                    engine.UpdatePreedit("😀xy", 0, false); // hidden: the composition ends without text
                    return true;
            }
            return false;
        };
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, bus.Address);
        using (platform)
        {
            x.XDoTool("key q w e");
            Pump(platform, () => events.TextLog.Contains("end"), string.Join(" ", events.TextLog));
            CollectionAssert.AreEqual(new[] { "start", "update:😀xy|2|0", "update:😀xy|2|2", "end" }, events.TextLog);
            Assert.AreEqual(0, events.Text.Length, "a hidden preedit is a cancelled composition");
            window.Close();
        }
    }

    [TestMethod]
    public void HiddenPreeditsEndTheCompositionAndShownOnesStartItAgain()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using IBusStandIn ibus = new(bus.Address);
        ibus.Engine = (engine, keyval, _, state) =>
        {
            if ((state & IBusStandIn.ReleaseMask) != 0)
                return false;
            switch (keyval)
            {
                case 'g':
                    engine.UpdatePreeditPlain("gh", 2, true);
                    return true;
                case 'h':
                    engine.HidePreedit();
                    return true;
                case 'j':
                    engine.ShowPreedit(); // the preedit last sent, again
                    return true;
            }
            return false;
        };
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, bus.Address);
        using (platform)
        {
            x.XDoTool("key g h");
            Pump(platform, () => events.TextLog.Contains("end"), string.Join(" ", events.TextLog));
            // A hidden composition is a cancelled one: the next key is not taken for part of it, and is reported.
            x.XDoTool("key j");
            Pump(platform, () => events.TextLog.Count == 5, string.Join(" ", events.TextLog));
            CollectionAssert.AreEqual(new[] { "start", "update:gh|2|0", "end", "start", "update:gh|2|0" }, events.TextLog);
            Assert.IsTrue(events.Keys.Exists(k => k.Code == KeyCode.KeyJ && k.Kind == KeyEventKind.Down));
            window.Close();
        }
    }

    [TestMethod]
    public void SwitchingToAPasswordWhileComposingEndsTheComposition()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using IBusStandIn ibus = new(bus.Address);
        ibus.Engine = (engine, keyval, _, state) =>
        {
            if ((state & IBusStandIn.ReleaseMask) != 0 || keyval != 'd')
                return false;
            engine.UpdatePreedit("d", 1, true);
            return true;
        };
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, bus.Address);
        using (platform)
        {
            x.XDoTool("key d");
            Pump(platform, () => window.IsComposing, "composing");
            window.SetTextInput(Active(TextInputPurpose.Password));
            Assert.IsFalse(window.IsComposing, "the input method's composition ended with its focus");
            CollectionAssert.AreEqual(new[] { "start", "update:d|1|0", "end" }, events.TextLog);
            x.XDoTool("key BackSpace");
            Pump(platform, () => events.Keys.Exists(k => k.Code == KeyCode.Backspace && k.Kind == KeyEventKind.Down), "keys reach the core again");
            window.Close();
        }
    }

    [TestMethod]
    public void DeclinedKeysAreTypedInOrderWithTheCoresOwnKeys()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using IBusStandIn ibus = new(bus.Address) { AnswerDelay = 30 };
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, bus.Address);
        using (platform)
        {
            events.KeyHandler = key => key.Code == KeyCode.Backspace;
            x.XDoTool("key a BackSpace b shift+c");
            Pump(platform, () => events.Text.ToString() == "abC", "got " + events.Text);
            List<string> sequence = events.Sequence.FindAll(e => !e.StartsWith("up:", StringComparison.Ordinal) && e != "down:" + (int)KeyCode.ShiftLeft);
            CollectionAssert.AreEqual(new[]
            {
                "down:" + (int)KeyCode.KeyA, "text:a",
                "down:" + (int)KeyCode.Backspace,
                "down:" + (int)KeyCode.KeyB, "text:b",
                "down:" + (int)KeyCode.KeyC, "text:C",
            }, sequence, "a key the core handles does not overtake an earlier one waiting for the input method");
            Assert.IsFalse(ibus.Has("ProcessKeyEvent:65288,14,0"), "a key the core handled never reaches the input method");
            window.Close();
        }
    }

    [TestMethod]
    public void ForwardedKeysAreReportedOnceAndTyped()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using IBusStandIn ibus = new(bus.Address);
        ibus.Engine = (engine, keyval, keycode, state) =>
        {
            if ((state & IBusStandIn.ReleaseMask) != 0)
                return false;
            if (keyval == 'x')
            {
                engine.Forward('y', 21, 0); // another key
                return true;
            }
            if (keyval == 'z')
            {
                engine.Forward(keyval, keycode, state); // the key itself, given back (an engine's way of declining)
                return true;
            }
            return false;
        };
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, bus.Address);
        using (platform)
        {
            x.XDoTool("key x z");
            Pump(platform, () => events.Text.ToString() == "yz", "got " + events.Text);
            List<KeyCode> downs = events.Keys.FindAll(k => k.Kind == KeyEventKind.Down).ConvertAll(k => k.Code);
            CollectionAssert.AreEqual(new[] { KeyCode.KeyX, KeyCode.KeyY, KeyCode.KeyZ }, downs, "the forwarded y is reported; z, which the core saw, is not reported twice");
            KeyEvent y = events.Keys.Find(k => k.Code == KeyCode.KeyY);
            Assert.AreEqual(Key.FromCodePoint('y'), y.Key);
            window.Close();
        }
    }

    [TestMethod]
    public void WhatArrivesAfterFocusOutIsDropped()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using IBusStandIn ibus = new(bus.Address) { CommitOnFocusOut = "d" };
        ibus.Engine = (engine, keyval, _, state) =>
        {
            if ((state & IBusStandIn.ReleaseMask) != 0 || keyval != 'd')
                return false;
            engine.UpdatePreedit("d", 1, true);
            return true;
        };
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, bus.Address);
        using (platform)
        {
            x.XDoTool("key d");
            Pump(platform, () => window.IsComposing, "composing");
            window.SetTextInput(TextInputState.Inactive);
            Pump(platform, () => ibus.Has("FocusOut"), "focus out");
            platform.Pump(() => false, 60);
            CollectionAssert.AreEqual(new[] { "start", "update:d|1|0" }, events.TextLog, "the discarded composition is not committed afterwards");
            Assert.IsFalse(window.IsComposing);
            window.Close();
        }
    }

    [TestMethod]
    public void ADaemonThatLeavesEndsTheCompositionAndKeysTypeAgain()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        IBusStandIn ibus = new(bus.Address);
        ibus.Engine = (engine, keyval, _, state) =>
        {
            if ((state & IBusStandIn.ReleaseMask) != 0)
                return false;
            engine.UpdatePreedit("k", 1, true);
            return true;
        };
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, bus.Address);
        using (platform)
        {
            x.XDoTool("key k");
            Pump(platform, () => window.IsComposing, "composing");
            ibus.Dispose();
            Pump(platform, () => !Display(platform).InputMethod!.IsReady, "the input method is dropped when its name goes away");
            StringAssert.Contains(Display(platform).InputMethod!.Problem, "left the bus");
            CollectionAssert.AreEqual(new[] { "start", "update:k|1|0", "end" }, events.TextLog);
            x.XDoTool("key a");
            Pump(platform, () => events.Text.ToString() == "a", "keys type without the input method");
            window.Close();
        }
    }

    [TestMethod]
    public void KeysAreNotHeldUpByADaemonThatDoesNotAnswer()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using IBusStandIn ibus = new(bus.Address) { AnswerDelay = X11InputMethod.KeyTimeout + 400 };
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, bus.Address);
        using (platform)
        {
            Stopwatch watch = Stopwatch.StartNew();
            x.XDoTool("key a");
            Pump(platform, () => events.Text.ToString() == "a", "a declined key is typed after the time-out");
            Assert.IsLessThan(X11InputMethod.KeyTimeout + 1000L, watch.ElapsedMilliseconds);
            x.XDoTool("key b c");
            Pump(platform, () => events.Text.ToString() == "abc", "got " + events.Text, 10_000);
            Assert.IsFalse(Display(platform).InputMethod!.IsReady, "dropped after " + X11InputMethod.TimeoutsBeforeGivingUp + " time-outs in a row");
            StringAssert.Contains(Display(platform).InputMethod!.Problem, "did not answer");
            window.Close();
        }
    }

    [TestMethod]
    public void WithoutAnInputMethodKeysWorkAsBefore()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, "unix:path=/nonexistent/ibus", activate: false);
        using (platform)
        {
            window.SetTextInput(Active());
            Assert.IsFalse(Display(platform).InputMethod!.IsReady);
            StringAssert.Contains(Display(platform).InputMethod!.Problem, "could not be reached");
            x.XDoTool("key a shift+b");
            Pump(platform, () => events.Text.ToString() == "aB", "got " + events.Text);
            window.Close();
        }
    }

    [TestMethod]
    public void ThePortalIsUsedInsideASandbox()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using IBusStandIn portal = new(bus.Address, portal: true);
        portal.Engine = (engine, keyval, _, state) =>
        {
            if ((state & IBusStandIn.ReleaseMask) != 0)
                return false;
            engine.Commit("ж");
            return true;
        };
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = X11WindowTests.Open(x);
        using (platform)
        {
            Display(platform).InputMethodAddress = bus.Address;
            Display(platform).InputMethodUsesPortal = true;
            X11WindowTests.DrawAndSettle(platform, window, events);
            Pump(platform, () => window.IsFocused, "focused");
            window.SetTextInput(Active());
            Pump(platform, () => Display(platform).InputMethod!.IsFocusedIn, "focused in: " + Display(platform).InputMethod!.Problem);
            Assert.AreEqual("CreateInputContext:Fuju:portal:org.freedesktop.IBus.Portal", portal.Log[0]);
            x.XDoTool("key a");
            Pump(platform, () => events.Text.ToString() == "ж", "got " + events.Text);
            window.Close();
        }
    }

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void AKeyCostsOneRoundTripAndTheAnswersParse()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using IBusStandIn ibus = new(bus.Address);
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, bus.Address);
        using (platform)
        {
            X11InputMethod inputMethod = Display(platform).InputMethod!;
            for (int i = 0; i < 50; i++)
                Assert.IsFalse(inputMethod.ProcessKey(window, 38, 'a', 0, pressed: true, reported: true));
            const int Keys = 500;
            long before = GC.GetAllocatedBytesForCurrentThread();
            Stopwatch watch = Stopwatch.StartNew();
            for (int i = 0; i < Keys; i++)
                inputMethod.ProcessKey(window, 38, 'a', 0, pressed: true, reported: true);
            watch.Stop();
            long bytes = (GC.GetAllocatedBytesForCurrentThread() - before) / Keys;
            TestContext.WriteLine("per key: " + (watch.Elapsed.TotalMicroseconds / Keys).ToString("F0", System.Globalization.CultureInfo.InvariantCulture) +
                " µs round trip through dbus-daemon, " + bytes + " bytes allocated (the answer's message)");
            Assert.IsTrue(inputMethod.IsReady, "no time-outs");
            Assert.IsLessThan(1024L, bytes, "only the received answer allocates");
            window.Close();
        }
    }

    // ---- Pure parts ----

    [TestMethod]
    public void TheAddressFileIsNamedAsLibibusNamesIt()
    {
        Assert.AreEqual("/c/ibus/bus/id-unix-0", IBusAddress.SocketPath("/c", "id", ":0", isWayland: false));
        Assert.AreEqual("/c/ibus/bus/id-unix-12", IBusAddress.SocketPath("/c", "id", ":12.1", isWayland: false));
        Assert.AreEqual("/c/ibus/bus/id-host-3", IBusAddress.SocketPath("/c", "id", "host:3.0", isWayland: false));
        Assert.AreEqual("/c/ibus/bus/id-unix-0", IBusAddress.SocketPath("/c", "id", null, isWayland: false));
        Assert.AreEqual("/c/ibus/bus/id-unix-wayland-1", IBusAddress.SocketPath("/c", "id", "wayland-1", isWayland: true));
        string id = IBusAddress.MachineId();
        Assert.IsTrue(id == "machine-id" || id.Length == 32, id);
    }

    [TestMethod]
    public void TheAddressFileCountsOnlyWhileItsDaemonRuns()
    {
        string directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "fuju-ibus-" + Environment.ProcessId);
        Directory.CreateDirectory(directory);
        try
        {
            string file = System.IO.Path.Combine(directory, "bus");
            File.WriteAllText(file, "# comment\nIBUS_ADDRESS=unix:path=/tmp/x,guid=1\nIBUS_DAEMON_PID=" + Environment.ProcessId + "\n");
            Assert.AreEqual("unix:path=/tmp/x,guid=1", IBusAddress.FromFile(file, out _));
            File.WriteAllText(file, "IBUS_ADDRESS=unix:path=/tmp/run/bus,fcitx_random_string=ab\nIBUS_DAEMON_PID=0\n");
            Assert.AreEqual("unix:path=/tmp/run/bus,fcitx_random_string=ab", IBusAddress.FromFile(file, out _), "Fcitx in a sandbox writes 0");
            File.WriteAllText(file, "IBUS_ADDRESS=unix:path=/tmp/x\nIBUS_DAEMON_PID=999999999\n");
            Assert.IsNull(IBusAddress.FromFile(file, out string source));
            StringAssert.Contains(source, "not running");
            File.WriteAllText(file, "IBUS_ADDRESS=unix:path=/tmp/x\n");
            Assert.IsNull(IBusAddress.FromFile(file, out _), "no pid: libibus does not trust the file");
            File.WriteAllText(file, "IBUS_ADDRESS=\nIBUS_DAEMON_PID=0\n");
            Assert.IsNull(IBusAddress.FromFile(file, out _), "Fcitx empties the address when it exits");
            Assert.IsNull(IBusAddress.FromFile(System.IO.Path.Combine(directory, "none"), out _));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void PreeditAttributesBecomeClausesWithTheTargetAtTheSelection()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using IBusStandIn ibus = new(bus.Address);
        ibus.Engine = (engine, keyval, _, state) =>
        {
            if ((state & IBusStandIn.ReleaseMask) != 0)
                return false;
            switch (keyval)
            {
                case 'q':
                    // Fcitx 5 and Mozc: an underline per segment, the active one highlighted as well.
                    engine.UpdatePreedit("今日は晴れ", 5, (1, 1, 0, 2), (1, 1, 2, 3), (1, 1, 3, 5), (3, 0xFF3399FF, 3, 5), (2, 0xFFFFFFFF, 3, 5));
                    return true;
                case 'w':
                    // Anthy and newer engines: hints, WHOLE over the text and SELECTION over the segment converted.
                    engine.UpdatePreedit("😀今日は", 4, (4, 1, 0, 4), (4, 2, 1, 3));
                    return true;
                case 'e':
                    // An underline over everything, as m17n sends it: one clause, not a target.
                    engine.UpdatePreedit("ab", 2, (1, 1, 0, 2));
                    return true;
                case 'r':
                    engine.UpdatePreedit("ab", 2); // No attributes: the overload without clauses.
                    return true;
            }
            return false;
        };
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, bus.Address);
        using (platform)
        {
            x.XDoTool("key q w e r");
            Pump(platform, () => events.TextLog.Count >= 5, string.Join(" ", events.TextLog));
            CollectionAssert.AreEqual(new[] { "start", "update:今日は晴れ|3|2", "update:😀今日は|2|2", "update:ab|2|0", "update:ab|2|0" }, events.TextLog);
            CollectionAssert.AreEqual(new[] { "0+2 2+1 3+2*", "0+2 2+2* 4+1", "0+2" }, events.Clauses,
                "clauses in UTF-16 units (the emoji is two), and none for a preedit without attributes");
            window.Close();
        }
    }

    [TestMethod]
    public void ClausesAreReadWithoutAllocatingOnceWarm()
    {
        DBusWriter body = new();
        IBusStandIn.WriteText(body, "今日は晴れ", [(1, 1, 0, 2), (1, 1, 2, 3), (1, 1, 3, 5), (3, 0, 3, 5), (4, 256, 0, 1)]);
        IBusText text = new();
        DBusReader reader = new(body.Written);
        Assert.IsTrue(text.Read(ref reader));
        Assert.AreEqual(3, text.Clauses().Length, "a NONE hint makes no clause of its own");
        IBusText copy = new();
        copy.CopyFrom(text);
        Assert.AreEqual(3, copy.Clauses().Length, "the shown preedit keeps its clauses");
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10; i++)
        {
            reader = new DBusReader(body.Written);
            text.Read(ref reader);
            text.Clauses();
        }
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "reading a preedit and its clauses allocates nothing but its first buffers");
    }

    [TestMethod]
    public void IBusTextIsReadWithItsSelection()
    {
        DBusWriter body = new();
        IBusStandIn.WriteText(body, "a😀bc", 2, 4);
        body.UInt32(5);
        IBusText text = new();
        DBusReader reader = new(body.Written);
        Assert.IsTrue(text.Read(ref reader));
        Assert.AreEqual("a😀bc", text.Text.ToString());
        Assert.AreEqual(2, text.SelectionStart);
        Assert.AreEqual(4, text.SelectionEnd);
        Assert.AreEqual(5u, reader.UInt32(), "the reader is left after the variant");
        Assert.AreEqual(3, IBusText.Utf16Offset(text.Text, 2));
        Assert.AreEqual(5, IBusText.Utf16Offset(text.Text, 9), "clamped");

        // Another type in the variant is skipped.
        DBusWriter other = new();
        other.Variant("u");
        other.UInt32(1);
        other.UInt32(7);
        reader = new DBusReader(other.Written);
        Assert.IsFalse(text.Read(ref reader));
        Assert.AreEqual(0, text.Length);
        Assert.AreEqual(7u, reader.UInt32());
    }
}
