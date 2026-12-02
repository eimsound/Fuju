using System.Diagnostics;
using Fuju.Graphics;
using Fuju.Linux.InputMethods;
using Fuju.Linux.X11;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// The X11 input method against the real daemons, each started inside the test on a private session bus with its
/// configuration in a temporary directory: ibus-daemon with m17n's latn-post engine, and Fcitx 5 through its IBus
/// frontend with the US international keyboard (dead keys). The address is found through the file each daemon writes,
/// as <see cref="IBusAddress"/> finds it. Inconclusive where a daemon is not installed.
/// </summary>
[TestClass]
public sealed class RealInputMethodTests
{
    /// <summary>An input method daemon with a home, configuration and cache of its own, on a session bus of its own.</summary>
    private sealed class Daemon : DisplayServer
    {
        private readonly (string, string)[] _environment;

        public Daemon(Xvfb x, PrivateBus bus)
        {
            Home = System.IO.Path.Combine(RuntimeDirectory, "home");
            Config = System.IO.Path.Combine(Home, ".config");
            Directory.CreateDirectory(Config);
            _environment =
            [
                ("DISPLAY", x.ConnectionName),
                ("DBUS_SESSION_BUS_ADDRESS", bus.Address),
                ("HOME", Home),
                ("XDG_CONFIG_HOME", Config),
                ("XDG_CACHE_HOME", System.IO.Path.Combine(Home, ".cache")),
                ("XDG_DATA_HOME", System.IO.Path.Combine(Home, ".local", "share")),
                ("GSETTINGS_BACKEND", "memory"),
            ];
        }

        public string Home { get; }

        public string Config { get; }

        public override string ConnectionName => Config;

        public override (string Name, string Value)[] ClientEnvironment() => _environment;

        public Process Launch(string file, string arguments) => Start(file, arguments, _environment);

        /// <summary>Waits for the daemon's address file for the X display and reads it.</summary>
        public string Address(Process process, string xDisplay, string what)
        {
            string file = IBusAddress.SocketPath(Config, IBusAddress.MachineId(), xDisplay, isWayland: false);
            string? address = null;
            WaitUntil(() => (address = IBusAddress.FromFile(file, out _)) is not null, process, what + " (" + file + ")");
            return address!;
        }
    }

    private static void RequireInstalled(string path)
    {
        if (!File.Exists(path))
            Assert.Inconclusive(path + " is not installed here.");
    }

    private static X11Display Display(LinuxPlatform platform) => (X11Display)platform.Connection;

    private static (LinuxPlatform, X11Window, RecordingEvents) Open(Xvfb x, string address)
    {
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = X11WindowTests.Open(x);
        Display(platform).InputMethodAddress = address;
        X11WindowTests.DrawAndSettle(platform, window, events);
        Assert.IsTrue(platform.Pump(() => window.IsFocused, 3000));
        window.SetTextInput(new TextInputState(true, new Rect(10, 20, 2, 16), TextInputPurpose.Text));
        Assert.IsTrue(platform.Pump(() => Display(platform).InputMethod?.IsFocusedIn == true, 10_000),
            "the context was not focused in: " + Display(platform).InputMethod?.Problem);
        return (platform, window, events);
    }

    [TestMethod]
    public void IBusDaemonWithAnM17nEngineComposesAndCommits()
    {
        RequireInstalled("/usr/bin/ibus-daemon");
        RequireInstalled("/usr/libexec/ibus-engine-m17n");
        using Xvfb x = new();
        using PrivateBus bus = new();
        using Daemon ibus = new(x, bus);
        // ibus-daemon exits at once when its parent is PID 1 (it takes that for a dead parent), which the test process is
        // where there is no init process: a shell that waits for it stays its parent.
        Process daemon = ibus.Launch("sh", "-c \"ibus-daemon --panel=disable --emoji-extension=disable; exit $?\"");
        string address = ibus.Address(daemon, x.ConnectionName, "ibus-daemon's address file");
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, address);
        using (platform)
        {
            // The engine of the focused context, as the panel would set it (ibus-daemon may still be loading its registry).
            Stopwatch watch = Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    // ibus 1.5.35 exits with 1 here even when it has set the engine, so the engine is asked for after.
                    ibus.Run("ibus", "engine m17n:t:latn-post", null, ("IBUS_ADDRESS", address));
                }
                catch (InvalidOperationException)
                {
                }
                string engine = "";
                try
                {
                    engine = ibus.Run("ibus", "engine", null, ("IBUS_ADDRESS", address)).Trim();
                }
                catch (InvalidOperationException)
                {
                }
                if (engine == "m17n:t:latn-post")
                    break;
                Assert.IsLessThan(10_000L, watch.ElapsedMilliseconds, "the engine could not be set (" + engine + "): " + ibus.Log);
                platform.Pump(() => false, 200);
            }
            platform.Pump(() => false, 300);
            x.XDoTool("key a apostrophe b");
            Assert.IsTrue(platform.Pump(() => events.TextLog.Contains("end"), 10_000), string.Join(" ", events.TextLog));
            List<string> log = events.TextLog;
            Assert.AreEqual("start", log[0], string.Join(" ", log));
            Assert.AreEqual("update:a|1|0", log[1], string.Join(" ", log));
            CollectionAssert.Contains(log, "update:á|1|0", string.Join(" ", log));
            CollectionAssert.AreEqual(new[] { "text:áb", "end" }, log.GetRange(log.Count - 2, 2), string.Join(" ", log));
            List<KeyCode> downs = events.Keys.FindAll(k => k.Kind == KeyEventKind.Down).ConvertAll(k => k.Code);
            CollectionAssert.AreEqual(new[] { KeyCode.KeyA }, downs, "the keys typed while composing went to the engine alone");
            // m17n underlines its whole one-character preedit: one clause, not a target, in each update.
            CollectionAssert.AreEqual(new[] { "0+1", "0+1", "0+1", "0+1" }, events.Clauses, "the clauses of m17n's preedits");

            // A key the engine declines is typed.
            x.XDoTool("key Escape");
            platform.Pump(() => false, 300);
            window.Close();
        }
    }

    [TestMethod]
    public void Fcitx5ThroughItsIBusFrontendComposesDeadKeys()
    {
        RequireInstalled("/usr/bin/fcitx5");
        using Xvfb x = new();
        using PrivateBus bus = new();
        using Daemon fcitx = new(x, bus);
        Directory.CreateDirectory(System.IO.Path.Combine(fcitx.Config, "fcitx5"));
        File.WriteAllText(System.IO.Path.Combine(fcitx.Config, "fcitx5", "profile"),
            "[Groups/0]\nName=Default\nDefault Layout=us\nDefaultIM=keyboard-us-intl\n\n" +
            "[Groups/0/Items/0]\nName=keyboard-us-intl\nLayout=\n\n[GroupOrder]\n0=Default\n");
        Process daemon = fcitx.Launch("fcitx5", "--disable=xim,wayland,waylandim,kimpanel,notificationitem,classicui,virtualkeyboard");
        string address = fcitx.Address(daemon, x.ConnectionName, "Fcitx's IBus address file");
        StringAssert.Contains(address, bus.Address.Substring("unix:path=".Length), "Fcitx points IBus clients at the session bus");
        // The US international layout, whose apostrophe key is a dead acute, so that the dead key is a key of the keymap.
        x.Layout("us(intl)");
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = Open(x, address);
        using (platform)
        {
            x.XDoTool("key dead_acute e a");
            Assert.IsTrue(platform.Pump(() => events.Text.ToString() == "éa", 10_000), string.Join(" ", events.TextLog));
            // Fcitx highlights the dead key (a background attribute), which is the selection; its cursor is 0.
            CollectionAssert.AreEqual(new[] { "start", "update:´|0|1", "text:é", "end", "text:a" }, events.TextLog);
            CollectionAssert.AreEqual(new[] { "0+1*" }, events.Clauses, "Fcitx's highlighted dead key: one clause, the target");

            // A dead key's preedit is discarded with the focus, although Fcitx commits it on FocusOut.
            x.XDoTool("key dead_acute");
            Assert.IsTrue(platform.Pump(() => window.IsComposing, 5000));
            window.SetTextInput(TextInputState.Inactive);
            platform.Pump(() => false, 300);
            Assert.AreEqual("éa", events.Text.ToString());
            Assert.AreEqual("update:´|0|1", events.TextLog[^1], "the composition was discarded unreported (the core ends it on its side), and Fcitx's commit dropped");
            Assert.IsFalse(window.IsComposing);
            window.Close();
        }
    }
}
