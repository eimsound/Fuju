using System.Diagnostics;
using Fuju.Linux.InputMethods;
using Fuju.Linux.X11;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// The X11 input method (IBus over D-Bus) against a stand-in IBus on a private dbus-daemon, driven by real key events
/// on Xvfb (xdotool): the context's set-up, cursor location, content type, reset, commits, preedits, keys taken
/// and declined, forwarded keys, the order of keys, time-outs and a daemon that leaves.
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
                "SetCapabilities:41",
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
    public void TheEngineIsToldTheTextAroundTheCaretAndDeletesThroughIt()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using IBusStandIn ibus = new(bus.Address);
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, bus.Address, activate: false);
        using (platform)
        {
            events.Document = "añ漢😀b";
            window.SetTextInput(Active() with { Content = new TextInputContent(events.Document.Length, 1, 5, -1, 0, 1) });
            // Characters: the caret after 😀 is the fourth, the anchor after a the first.
            Pump(platform, () => ibus.Has("SetSurroundingText:añ漢😀b,4,1"), "the surrounding text; log: " + string.Join(" ", ibus.Log));
            int Sent() => Array.FindAll(ibus.Log, e => e.StartsWith("SetSurroundingText", StringComparison.Ordinal)).Length;
            // The caret's bounds move, the text does not: only the cursor location is sent.
            window.SetTextInput(Active() with { Content = new TextInputContent(events.Document.Length, 1, 5, -1, 0, 1), CaretBounds = new Rect(12, 20, 2, 16) });
            Pump(platform, () => ibus.Log[^1].StartsWith("SetCursorLocation", StringComparison.Ordinal) && Sent() == 1, "the moved caret alone; log: " + string.Join(" ", ibus.Log));
            ibus.Post(() => ibus.RequireSurrounding());
            Pump(platform, () => Sent() == 2, "sent again when the engine asks; log: " + string.Join(" ", ibus.Log));

            // 漢😀, the two characters before the caret.
            ibus.Post(() => ibus.DeleteSurrounding(-2, 2));
            Pump(platform, () => events.TextLog.Count >= 1, "the deletion");
            // With a preedit shown, the composition goes while the range is replaced, and comes back.
            ibus.Post(() =>
            {
                ibus.UpdatePreedit("ka", 2, true);
                ibus.DeleteSurrounding(0, 1);
            });
            Pump(platform, () => events.TextLog.Count >= 7, "the deletion during a composition: " + string.Join(" ", events.TextLog));
            CollectionAssert.AreEqual(new[] { "replace:2|3|", "start", "update:ka|2|0", "end", "replace:5|1|", "start", "update:ka|2|0" },
                events.TextLog, string.Join(" ", events.TextLog));

            // An element that stops showing its text is sent an empty one.
            window.SetTextInput(Active());
            Pump(platform, () => ibus.Has("SetSurroundingText:,0,0"), "the text withdrawn; log: " + string.Join(" ", ibus.Log));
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
}
