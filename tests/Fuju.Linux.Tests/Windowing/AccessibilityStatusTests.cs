using CounterFixture;
using Fuju.Linux.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// When windows create AccessKit's adapter: only once AT-SPI's <c>org.a11y.Status.IsEnabled</c> is true, read and
/// followed by the platform's own D-Bus client (<see cref="AccessibilityStatus"/>), against a stand-in launcher on a
/// private session bus and the shared test counter on headless sway. AccessKit itself stays off here
/// (<see cref="LinuxPlatform.CreatesAccessKitAdapters"/>): its thread belongs to the process and binds once to the
/// session bus of the environment; <see cref="RealAccessibilityTests"/> runs it against the real registry.
/// </summary>
[TestClass]
public sealed class AccessibilityStatusTests
{
    private sealed class Desktop : IDisposable
    {
        public Desktop(string? busAddress = null)
        {
            Sway = new Sway();
            Bus = new SessionBus();
            Platform = new LinuxPlatform(null, LinuxBackend.Wayland, Sway.ConnectionName)
            {
                SessionBusAddress = busAddress ?? Bus.Address,
                CreatesAccessKitAdapters = false,
            };
        }

        public Sway Sway { get; }

        public SessionBus Bus { get; }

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
    public void WhileAssistiveTechnologiesAreDisabledNoAdapterIsCreated()
    {
        using Desktop desktop = new();
        using AccessibilityStatusStandIn launcher = new(desktop.Bus.Address, enabled: false);
        (WindowHost host, LinuxAccessibility accessibility) = desktop.Open();
        desktop.Pump(() => launcher.Reads == 1, "the platform did not ask the launcher");
        desktop.Settle(60);
        Assert.IsFalse(desktop.Status.IsEnabled);
        Assert.IsFalse(accessibility.HasAdapter);
        Assert.IsNull(host.ActiveSemantics, "nothing activated the tree");
        Assert.AreEqual(1, launcher.Reads, "read once, then followed");
        host.Close();
    }

    [TestMethod]
    public void WhenEnabledAtStartTheAdapterIsCreatedFromTheAnswer()
    {
        using Desktop desktop = new();
        using AccessibilityStatusStandIn launcher = new(desktop.Bus.Address, enabled: true);
        (WindowHost host, LinuxAccessibility accessibility) = desktop.Open();
        desktop.Pump(() => accessibility.HasAdapter, "the adapter was not created");
        Assert.IsTrue(desktop.Status.IsEnabled);

        // A window opened while enabled gets its adapter at once.
        (WindowHost second, LinuxAccessibility other) = desktop.Open();
        Assert.IsTrue(other.HasAdapter);
        Assert.AreEqual(1, launcher.Reads);
        second.Close();
        host.Close();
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
    public void AnInvalidatedPropertyIsReadAgain()
    {
        using Desktop desktop = new();
        using AccessibilityStatusStandIn launcher = new(desktop.Bus.Address, enabled: false);
        (WindowHost host, LinuxAccessibility accessibility) = desktop.Open();
        desktop.Pump(() => launcher.Reads == 1, "the platform did not ask the launcher");
        launcher.SetInvalidating(true);
        desktop.Pump(() => accessibility.HasAdapter, "the invalidated property was not read again");
        Assert.AreEqual(2, launcher.Reads);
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
        // at-spi2-core's org.a11y.Bus.service makes the launcher activatable on any
        // session bus with the standard configuration: an ordinary call to org.a11y.Bus would start it.
        if (!File.Exists("/usr/share/dbus-1/services/org.a11y.Bus.service"))
            Assert.Inconclusive("at-spi2-core is not installed here, so there is nothing to start.");
        using Desktop desktop = new();
        (WindowHost host, LinuxAccessibility accessibility) = desktop.Open();
        desktop.Settle(500);
        Assert.IsFalse(desktop.Bus.HasOwner("org.a11y.Bus"), "the platform's question started the launcher");
        Assert.IsFalse(desktop.Status.IsEnabled);
        Assert.IsFalse(accessibility.HasAdapter);
        host.Close();
    }

    [TestMethod]
    public void TheAppearanceAndTheStatusShareOneConnection()
    {
        using Desktop desktop = new();
        using AccessibilityStatusStandIn launcher = new(desktop.Bus.Address, enabled: false);
        int before = desktop.Bus.ConnectionsOf(Environment.ProcessId); // The stand-in's.
        _ = desktop.Platform.Appearance;
        (WindowHost host, _) = desktop.Open();
        desktop.Pump(() => launcher.Reads == 1, "the platform did not ask the launcher");
        Assert.AreEqual(before + 1, desktop.Bus.ConnectionsOf(Environment.ProcessId));
        host.Close();
    }

    [TestMethod]
    public void WithoutASessionBusNothingIsCreated()
    {
        using Desktop desktop = new("unix:path=/nonexistent/bus");
        (WindowHost host, LinuxAccessibility accessibility) = desktop.Open();
        desktop.Settle(100);
        Assert.IsFalse(desktop.Status.IsEnabled);
        Assert.IsFalse(accessibility.HasAdapter);
        StringAssert.Contains(desktop.Status.Problem, "could not be reached");
        host.Close();
    }

    [TestMethod]
    public void TheEnvironmentCanTurnItOff()
    {
        using Desktop desktop = new();
        string? previous = Environment.GetEnvironmentVariable("FUJU_LINUX_ACCESSIBILITY");
        Environment.SetEnvironmentVariable("FUJU_LINUX_ACCESSIBILITY", "0");
        try
        {
            WindowHost host = WindowHost.Open(desktop.Platform, new Window("Counter", new Size(300, 160), () => new Counter()));
            desktop.Settle(100);
            Assert.IsNull(((LinuxWindow)desktop.Platform.Windows[^1]).Accessibility);
            Assert.IsNull(host.ActiveSemantics);
            host.Close();
        }
        finally
        {
            Environment.SetEnvironmentVariable("FUJU_LINUX_ACCESSIBILITY", previous);
        }
    }

    [TestMethod]
    public void TheFeatureSwitchIsEnabledByDefault()
    {
        Assert.IsTrue(LinuxAccessibility.IsSupported);
    }
}
