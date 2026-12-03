using CounterFixture;
using Fuju.Linux.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// When windows create AccessKit's adapter: only once AT-SPI's <c>org.a11y.Status.IsEnabled</c> is true, read and
/// followed by the platform's own D-Bus client (<see cref="AccessibilityStatus"/>), against a stand-in launcher on a
/// private session bus and the shared test counter on headless sway. AccessKit itself stays off here
/// (<see cref="LinuxPlatform.CreatesAccessKitAdapters"/>): its thread belongs to the process and binds once to the
/// session bus of the environment.
/// </summary>
[TestClass]
public sealed class AccessibilityStatusTests
{
    private sealed class Desktop : IDisposable
    {
        public Desktop(string? busAddress = null, params (string Name, string Exec)[] services)
        {
            Sway = new Sway();
            Bus = new PrivateBus(services);
            Platform = new LinuxPlatform(null, LinuxBackend.Wayland, Sway.ConnectionName)
            {
                SessionBusAddress = busAddress ?? Bus.Address,
                CreatesAccessKitAdapters = false,
            };
        }

        public Sway Sway { get; }

        public PrivateBus Bus { get; }

        public LinuxPlatform Platform { get; }

        public AccessibilityStatus Status => Platform.AccessibilityStatus;

        public (WindowHost Host, LinuxAccessibility Accessibility) Open()
        {
            WindowHost host = WindowHost.Open(Platform, new Window("Counter", new Size(300, 160), () => new Counter()));
            Settle(40);
            var window = (LinuxWindow)Platform.Windows[^1];
            Assert.IsNotNull(window.Accessibility, "the window connects accessibility by default");
            return (host, window.Accessibility);
        }

        public void Settle(int milliseconds) => Platform.Pump(static () => false, milliseconds);

        public void Pump(Func<bool> condition, string what) => Assert.IsTrue(Platform.Pump(condition, 5000), what);

        public void Dispose()
        {
            Platform.Dispose();
            Bus.Dispose();
            Sway.Dispose();
        }
    }

    [TestMethod]
    public void TurningItOnAtRunTimeCreatesTheAdaptersAndTurningItOffKeepsThem()
    {
        using Desktop desktop = new();
        using AccessibilityStatusStandIn launcher = new(desktop.Bus.Address, enabled: false);
        (WindowHost host, LinuxAccessibility accessibility) = desktop.Open();
        desktop.Pump(() => launcher.Reads == 1, "the platform did not ask the launcher");

        launcher.Set(true);
        desktop.Pump(() => accessibility.HasAdapter, "PropertiesChanged did not create the adapter");

        launcher.Set(false);
        desktop.Pump(() => !desktop.Status.IsEnabled, "PropertiesChanged did not disable");
        Assert.IsTrue(accessibility.HasAdapter, "AccessKit follows the property itself; the adapter stays");

        (WindowHost second, LinuxAccessibility other) = desktop.Open();
        Assert.IsFalse(other.HasAdapter, "a window opened while disabled waits");
        launcher.Set(true);
        desktop.Pump(() => other.HasAdapter, "the second window did not get its adapter");
        Assert.AreEqual(1, launcher.Reads, "changes come with their values");
        second.Close();
        host.Close();
    }

    [TestMethod]
    public void ALauncherThatStartsLaterIsAskedAndOneThatLeavesDisables()
    {
        using Desktop desktop = new();
        (WindowHost host, LinuxAccessibility accessibility) = desktop.Open();
        desktop.Settle(60);
        Assert.IsFalse(desktop.Status.IsEnabled);
        Assert.IsNull(desktop.Status.Problem);

        AccessibilityStatusStandIn launcher = new(desktop.Bus.Address, enabled: true);
        desktop.Pump(() => accessibility.HasAdapter, "the new owner of org.a11y.Bus was not asked");
        launcher.Dispose();
        desktop.Pump(() => !desktop.Status.IsEnabled, "the launcher's departure did not disable");

        using AccessibilityStatusStandIn again = new(desktop.Bus.Address, enabled: false);
        desktop.Pump(() => again.Reads == 1, "the next launcher was not asked");
        desktop.Settle(40);
        Assert.IsFalse(desktop.Status.IsEnabled);
        host.Close();
    }

    [TestMethod]
    public void TheQuestionDoesNotStartTheLauncher()
    {
        string markerDir = Path.Combine(Path.GetTempPath(), "fuju-a11y-marker-" + Environment.ProcessId + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(markerDir);
        string marker = Path.Combine(markerDir, "started");
        string script = Path.Combine(markerDir, "launch.sh");
        File.WriteAllText(script, "#!/bin/sh\ntouch \"" + marker + "\"\n");
        if (OperatingSystem.IsLinux())
            File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        try
        {
            using Desktop desktop = new(services: [("org.a11y.Bus", script)]);
            (WindowHost host, LinuxAccessibility accessibility) = desktop.Open();
            desktop.Pump(() => desktop.Status.Answered, "the status check did not finish");
            Assert.IsFalse(File.Exists(marker), "the platform's question started the launcher");
            Assert.IsFalse(desktop.Bus.HasOwner("org.a11y.Bus"));
            Assert.IsFalse(desktop.Status.IsEnabled);
            Assert.IsFalse(accessibility.HasAdapter);
            host.Close();
        }
        finally
        {
            try
            {
                Directory.Delete(markerDir, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }
}
