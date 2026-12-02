using System.Diagnostics;
using CounterFixture;
using Fuju.Linux.DBus;
using Fuju.Linux.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// The shared test counter read through AT-SPI's real registry: at-spi2-core's bus launcher (which starts the
/// accessibility bus and, through it, at-spi2-registryd) on a private session bus, and the application in a process of
/// its own on Xvfb, so that AccessKit's thread, which reads the session bus from the process's environment once, binds
/// to that bus. The test is an out-of-process AT-SPI client over the platform's D-Bus client: it turns
/// <c>org.a11y.Status.IsEnabled</c> on and off as a screen reader's session would, reads the tree from the registry's
/// root down, presses a button through <c>org.a11y.atspi.Action</c>, and checks what the application pays while
/// nothing is enabled. Inconclusive where at-spi2-core is not installed.
/// </summary>
[TestClass]
public sealed class RealAccessibilityTests
{
    private const string LauncherPath = "/usr/libexec/at-spi-bus-launcher";
    private const string RegistryPath = "/usr/libexec/at-spi2-registryd";
    private const string ChildVariable = "FUJU_TEST_ACCESSIBILITY_CHILD";
    private const string Registry = "org.a11y.atspi.Registry";
    private const string RootPath = "/org/a11y/atspi/accessible/root";
    private const string AccessibleInterface = "org.a11y.atspi.Accessible";

    public TestContext TestContext { get; set; } = null!;

    /// <summary>at-spi-bus-launcher on a session bus, with its accessibility bus started at once.</summary>
    private sealed class Launcher : DisplayServer
    {
        public Launcher(SessionBus bus)
        {
            Process launcher = Start(LauncherPath, "--launch-immediately",
                ("DBUS_SESSION_BUS_ADDRESS", bus.Address), ("GSETTINGS_BACKEND", "memory"), ("HOME", RuntimeDirectory));
            WaitUntil(() => bus.HasOwner("org.a11y.Bus"), launcher, "at-spi-bus-launcher");
            using DBusConnection session = DBusConnection.Open(bus.Address, out string? error) ?? throw new InvalidOperationException(error);
            DBusMessage reply = session.CallAndWait("org.a11y.Bus", "/org/a11y/bus", "org.a11y.Bus", "GetAddress", "", 10_000)
                ?? throw new TimeoutException("GetAddress");
            if (reply.Type != DBusMessageType.MethodReturn)
                throw new InvalidOperationException("GetAddress: " + reply.ErrorText() + "\n" + Log);
            DBusReader reader = reply.Reader();
            Address = reader.String();
        }

        /// <summary>The accessibility bus.</summary>
        public string Address { get; }

        public override string ConnectionName => Address;

        public override (string Name, string Value)[] ClientEnvironment() => [];
    }

    /// <summary>The application: the counter on the display, reporting its accessibility to files in a directory.</summary>
    private sealed class Child : IDisposable
    {
        private readonly Process _process;
        private readonly string _directory;
        private readonly string _log;

        public Child(Xvfb display, SessionBus bus, string directory)
        {
            _directory = directory;
            _log = Path.Combine(directory, "child.log");
            string self = Environment.ProcessPath ?? throw new InvalidOperationException("no process path");
            ProcessStartInfo info = new(self) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            if (Path.GetFileNameWithoutExtension(self) == "dotnet")
                info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Fuju.Linux.Tests.dll"));
            info.ArgumentList.Add("--filter");
            info.ArgumentList.Add("FullyQualifiedName~RealAccessibilityTests.ChildApplication");
            info.Environment.Remove("WAYLAND_DISPLAY");
            info.Environment.Remove("AT_SPI_BUS_ADDRESS");
            info.Environment.Remove("FUJU_LINUX_ACCESSIBILITY");
            info.Environment["DISPLAY"] = display.ConnectionName;
            info.Environment["FUJU_LINUX_BACKEND"] = "x11";
            info.Environment["XDG_RUNTIME_DIR"] = display.RuntimeDirectory;
            info.Environment["DBUS_SESSION_BUS_ADDRESS"] = bus.Address;
            info.Environment[ChildVariable] = directory;
            _process = Process.Start(info) ?? throw new InvalidOperationException("could not start the application");
            StreamWriter log = new(_log, append: true) { AutoFlush = true };
            _process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (log) log.WriteLine(e.Data); };
            _process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (log) log.WriteLine(e.Data); };
            _process.BeginOutputReadLine();
            _process.BeginErrorReadLine();
        }

        public int Id => _process.Id;

        public string Log => File.Exists(_log) ? File.ReadAllText(_log) : "";

        /// <summary>What the application last reported: "adapter=0|1 active=0|1".</summary>
        public string State
        {
            get
            {
                string path = Path.Combine(_directory, "state");
                return File.Exists(path) ? File.ReadAllText(path) : "";
            }
        }

        public void WaitFor(string state, string what)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (State != state)
            {
                if (_process.HasExited)
                    Assert.Fail(what + ": the application exited with " + _process.ExitCode + ":\n" + Log);
                if (watch.ElapsedMilliseconds > 20_000)
                    Assert.Fail(what + ": the state is '" + State + "' after 20 s:\n" + Log);
                Thread.Sleep(20);
            }
        }

        /// <summary>The process's threads: their identifiers and names (<c>comm</c>).</summary>
        public Dictionary<string, string> Threads()
        {
            Dictionary<string, string> threads = [];
            foreach (string task in Directory.GetDirectories("/proc/" + Id + "/task"))
            {
                try
                {
                    threads[Path.GetFileName(task)] = File.ReadAllText(Path.Combine(task, "comm")).TrimEnd('\n');
                }
                catch (IOException)
                {
                }
            }
            return threads;
        }

        /// <summary>Asks the application to close its window and end; returns its exit code (-1 if it had to be killed).</summary>
        public int Stop()
        {
            File.WriteAllText(Path.Combine(_directory, "stop"), "");
            if (!_process.WaitForExit(15_000))
            {
                _process.Kill(entireProcessTree: true);
                _process.WaitForExit();
                return -1;
            }
            _process.WaitForExit();
            return _process.ExitCode;
        }

        public void Dispose()
        {
            if (!_process.HasExited)
                Stop();
            _process.Dispose();
        }
    }

    /// <summary>A client of the accessibility bus that reads the tree as a screen reader would.</summary>
    private sealed class Reader(string address) : IDisposable
    {
        private readonly DBusConnection _bus = DBusConnection.Open(address, out string? error) ?? throw new InvalidOperationException(error);

        public readonly record struct Element(string Bus, string Path, string Role, string Name, int Depth);

        private DBusMessage Call(string destination, string path, string iface, string member, string signature)
        {
            DBusMessage reply = _bus.CallAndWait(destination, path, iface, member, signature, 5000)
                ?? throw new TimeoutException(member + " on " + destination + path);
            if (reply.Type != DBusMessageType.MethodReturn)
                throw new InvalidOperationException(member + " on " + destination + path + ": " + reply.ErrorText());
            return reply;
        }

        public List<(string Bus, string Path)> Children(string destination, string path)
        {
            _bus.Body();
            DBusMessage reply = Call(destination, path, AccessibleInterface, "GetChildren", "");
            List<(string, string)> children = [];
            DBusReader reader = reply.Reader();
            int end = reader.BeginArray(8);
            while (reader.Position < end)
            {
                reader.BeginStruct();
                string bus = reader.String();
                string child = reader.String();
                children.Add((bus, child));
            }
            return children;
        }

        public string Name(string destination, string path)
        {
            DBusWriter body = _bus.Body();
            body.String(AccessibleInterface);
            body.String("Name");
            DBusMessage reply = Call(destination, path, "org.freedesktop.DBus.Properties", "Get", "ss");
            DBusReader reader = reply.Reader();
            return reader.Signature() == "s" ? reader.String() : "";
        }

        /// <summary>The element's role (<c>GetRole</c>, which AccessKit serves on every element, unlike <c>GetRoleName</c>), by AT-SPI's name for it.</summary>
        public string Role(string destination, string path)
        {
            _bus.Body();
            DBusMessage reply = Call(destination, path, AccessibleInterface, "GetRole", "");
            DBusReader reader = reply.Reader();
            uint role = reader.UInt32();
            return role switch // AtspiRole
            {
                20 => "filler",
                23 => "frame",
                29 => "label",
                39 => "panel",
                43 => "push button",
                61 => "text",
                69 => "window",
                75 => "application",
                116 => "static",
                _ => role.ToString(System.Globalization.CultureInfo.InvariantCulture),
            };
        }

        /// <summary>Presses the first action of an element (a button's click).</summary>
        public bool DoAction(Element element)
        {
            _bus.Body().Int32(0);
            DBusMessage reply = Call(element.Bus, element.Path, "org.a11y.atspi.Action", "DoAction", "i");
            DBusReader reader = reply.Reader();
            return reader.Boolean();
        }

        /// <summary>Every element below the registry's root, depth first, the applications at depth 1.</summary>
        public List<Element> Tree()
        {
            List<Element> elements = [];
            foreach ((string bus, string path) in Children(Registry, RootPath))
                Walk(bus, path, 1, elements);
            return elements;
        }

        private void Walk(string bus, string path, int depth, List<Element> elements)
        {
            elements.Add(new Element(bus, path, Role(bus, path), Name(bus, path), depth));
            if (depth > 12)
                return;
            foreach ((string childBus, string child) in Children(bus, path))
                Walk(childBus, child, depth + 1, elements);
        }

        public void Dispose() => _bus.Dispose();
    }

    private static void SetEnabled(SessionBus bus, bool enabled)
    {
        using DBusConnection session = DBusConnection.Open(bus.Address, out string? error) ?? throw new InvalidOperationException(error);
        DBusWriter body = session.Body();
        body.String("org.a11y.Status");
        body.String("IsEnabled");
        body.Variant("b");
        body.Boolean(enabled);
        DBusMessage? reply = session.CallAndWait("org.a11y.Bus", "/org/a11y/bus", "org.freedesktop.DBus.Properties", "Set", "ssv", 5000);
        Assert.AreEqual(DBusMessageType.MethodReturn, reply?.Type, reply?.ErrorText());
    }

    private static string Describe(List<Reader.Element> tree) =>
        string.Join("\n", tree.Select(e => new string(' ', 2 * e.Depth) + e.Role + " '" + e.Name + "'"));

    private static List<Reader.Element> WaitForTree(Reader reader, Func<List<Reader.Element>, bool> condition, string what)
    {
        Stopwatch watch = Stopwatch.StartNew();
        List<Reader.Element> tree = [];
        string? failure = null;
        while (watch.ElapsedMilliseconds < 10_000)
        {
            try
            {
                tree = reader.Tree();
                if (condition(tree))
                    return tree;
            }
            catch (InvalidOperationException e)
            {
                // An element went away while the tree was walked; walk again.
                failure = e.Message;
            }
            Thread.Sleep(50);
        }
        Assert.Fail(what + "; the registry shows:\n" + Describe(tree) + (failure is null ? "" : "\nlast failure: " + failure));
        return tree;
    }

    [TestMethod]
    public void TheRegistrySeesTheWindowOnlyOnceEnabled()
    {
        if (!File.Exists(LauncherPath) || !File.Exists(RegistryPath))
            Assert.Inconclusive("at-spi2-core is not installed here (dnf install at-spi2-core).");
        using Xvfb display = new();
        using SessionBus bus = new();
        using Launcher launcher = new(bus);
        string directory = Path.Combine(display.RuntimeDirectory, "child");
        Directory.CreateDirectory(directory);
        using Child child = new(display, bus, directory);
        using Reader reader = new(launcher.Address);

        // Disabled: the application asked, and has no adapter, no thread of AccessKit's, one connection to the bus.
        child.WaitFor("adapter=0 active=0", "the window did not open");
        Assert.AreEqual("adapter=0 active=0", child.State);
        Dictionary<string, string> before = child.Threads();
        Assert.AreEqual(1, bus.ConnectionsOf(child.Id), "the appearance and the status share one connection");
        Assert.IsFalse(reader.Tree().Any(e => e.Name == "Counter"), "the window is in the registry before anything was enabled");

        // Enabled: the adapter, AccessKit's thread and its connection, the activation, and the tree in the registry.
        SetEnabled(bus, true);
        child.WaitFor("adapter=1 active=1", "turning IsEnabled on did not create and activate the adapter");
        // Threads the runtime starts (".NET TP Worker" and the like) come and go; the others are AccessKit's: its own,
        // which takes the name of the thread that created it, and async-io's and blocking's.
        Dictionary<string, string> now = child.Threads();
        List<string> added = [.. now.Where(t => !before.ContainsKey(t.Key)).Select(t => t.Value).Where(n => !n.StartsWith(".NET", StringComparison.Ordinal))];
        TestContext.WriteLine("threads while disabled: " + before.Count + " (" + string.Join(", ", before.Values.Distinct()) + "); new since, all: "
            + string.Join(", ", now.Where(t => !before.ContainsKey(t.Key)).Select(t => t.Key + " " + t.Value))
            + "; gone since: " + before.Keys.Count(id => !now.ContainsKey(id)));
        Assert.IsNotEmpty(added, "AccessKit's thread");
        Assert.IsFalse(before.Values.Any(n => n is "async-io" || n.StartsWith("blocking-", StringComparison.Ordinal)), "AccessKit ran while disabled");
        Assert.AreEqual(2, bus.ConnectionsOf(child.Id), "AccessKit's own connection to the session bus");

        bool IsCounter(List<Reader.Element> tree) =>
            tree.Any(e => e.Role == "frame" && e.Name == "Counter")
            && tree.Any(e => e.Role == "push button" && e.Name == "+")
            && tree.Any(e => e.Role == "push button" && e.Name == "-")
            && tree.Any(e => e.Name == "Clicked 0 times");
        List<Reader.Element> elements = WaitForTree(reader, IsCounter, "the window, its buttons and its text are not in the registry");
        TestContext.WriteLine(Describe(elements));
        Reader.Element frame = elements.First(e => e.Role == "frame" && e.Name == "Counter");
        Reader.Element application = elements.Last(e => e.Depth == 1 && elements.IndexOf(e) < elements.IndexOf(frame));
        Assert.AreEqual("application", application.Role);
        Assert.AreEqual(2, frame.Depth, "the window is a child of the application, under the registry's root");

        // An action from the assistive technology goes through the click path.
        Assert.IsTrue(reader.DoAction(elements.First(e => e.Role == "push button" && e.Name == "+")));
        WaitForTree(reader, tree => tree.Any(e => e.Name == "Clicked 1 times"), "the press did not reach the button");

        // Disabled again: AccessKit leaves the accessibility bus and deactivates the tree; the adapter stays.
        SetEnabled(bus, false);
        child.WaitFor("adapter=1 active=0", "turning IsEnabled off did not deactivate the tree");
        WaitForTree(reader, tree => !tree.Any(e => e.Name == "Counter"), "the window stayed in the registry");

        // And on again.
        SetEnabled(bus, true);
        child.WaitFor("adapter=1 active=1", "turning IsEnabled on again did not activate the tree");
        WaitForTree(reader, tree => tree.Any(e => e.Name == "Clicked 1 times"), "the window did not come back");

        // Closing the window frees the adapter while it is active; the application ends normally and leaves the registry.
        Assert.AreEqual(0, child.Stop(), child.Log);
        WaitForTree(reader, tree => !tree.Any(e => e.Name == "Counter"), "the closed window stayed in the registry");
    }

    [TestMethod]
    public void AnApplicationStartedWhileEnabledIsReadAtOnce()
    {
        if (!File.Exists(LauncherPath) || !File.Exists(RegistryPath))
            Assert.Inconclusive("at-spi2-core is not installed here (dnf install at-spi2-core).");
        using Xvfb display = new();
        using SessionBus bus = new();
        using Launcher launcher = new(bus);
        SetEnabled(bus, true); // As in a session with a screen reader running before the application starts.
        string directory = Path.Combine(display.RuntimeDirectory, "child");
        Directory.CreateDirectory(directory);
        using Child child = new(display, bus, directory);
        using Reader reader = new(launcher.Address);
        child.WaitFor("adapter=1 active=1", "the adapter was not created and activated from the first answer");
        List<Reader.Element> elements = WaitForTree(reader, tree =>
            tree.Any(e => e.Role == "frame" && e.Name == "Counter" && e.Depth == 2)
            && tree.Any(e => e.Role == "push button" && e.Name == "+")
            && tree.Any(e => e.Name == "Clicked 0 times"), "the window, its buttons and its text are not in the registry");
        TestContext.WriteLine(Describe(elements));
        Assert.AreEqual(0, child.Stop(), child.Log);
    }

    /// <summary>The application of <see cref="TheRegistrySeesTheWindowOnlyOnceEnabled"/>; inconclusive when run on its own.</summary>
    [TestMethod]
    public void ChildApplication()
    {
        string? directory = Environment.GetEnvironmentVariable(ChildVariable);
        if (directory is null)
            Assert.Inconclusive("The application of TheRegistrySeesTheWindowOnlyOnceEnabled, which runs it in a process of its own.");
        using LinuxPlatform platform = new();
        WindowHost host = WindowHost.Open(platform, new Window("Counter", new Size(300, 160), () => new Counter()));
        var window = (LinuxWindow)platform.Windows[0];
        string reported = "";
        string stop = Path.Combine(directory, "stop");
        Stopwatch watch = Stopwatch.StartNew();
        while (!File.Exists(stop) && watch.ElapsedMilliseconds < 120_000)
        {
            platform.Pump(static () => false, 50);
            if (!platform.AccessibilityStatus.Answered)
                continue;
            string state = "adapter=" + (window.Accessibility?.HasAdapter == true ? 1 : 0) + " active=" + (host.ActiveSemantics is null ? 0 : 1);
            if (state != reported)
            {
                reported = state;
                string temporary = Path.Combine(directory, "state.tmp");
                File.WriteAllText(temporary, state);
                File.Move(temporary, Path.Combine(directory, "state"), overwrite: true);
            }
        }
        host.Close();
        platform.Pump(static () => false, 50);
    }
}
