using System.Diagnostics;
using Fuju.Linux.DBus;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// File dialogs and the caret blink setting against the real xdg-desktop-portal with its GTK back end, both started inside the test on a private
/// session bus and shown on headless sway: the GTK file chooser opens as a window, the user's choice (typed through the
/// virtual keyboard) comes back as a path, and the application's cancellation closes the window. Inconclusive where
/// the portal is not installed (xdg-desktop-portal and xdg-desktop-portal-gtk).
/// </summary>
[TestClass]
[TestCategory("RealTime")]
public sealed class RealPortalTests
{
    private const string Portal = "/usr/libexec/xdg-desktop-portal";
    private const string GtkBackEnd = "/usr/libexec/xdg-desktop-portal-gtk";

    /// <summary>The portal and its back end, with a home and configuration of their own, on the test's bus and compositor.</summary>
    private sealed class Portals : DisplayServer
    {
        private readonly (string, string)[] _environment;

        /// <param name="sway">The compositor the back end's windows open on.</param>
        /// <param name="bus">The session bus.</param>
        /// <param name="keyfile">GSettings values for GLib's keyfile back end (its INI form), or null for defaults only.</param>
        public Portals(Sway sway, PortalBus bus, string? keyfile = null)
        {
            string home = System.IO.Path.Combine(RuntimeDirectory, "home");
            string config = System.IO.Path.Combine(home, ".config");
            Directory.CreateDirectory(System.IO.Path.Combine(config, "xdg-desktop-portal"));
            // Every interface from the GTK back end, whatever the desktop.
            File.WriteAllText(System.IO.Path.Combine(config, "xdg-desktop-portal", "portals.conf"), "[preferred]\ndefault=gtk\n");
            _environment =
            [
                ("WAYLAND_DISPLAY", sway.ConnectionName),
                ("GDK_BACKEND", "wayland"),
                ("DBUS_SESSION_BUS_ADDRESS", bus.Address),
                ("HOME", home),
                ("XDG_CONFIG_HOME", config),
                ("XDG_CACHE_HOME", System.IO.Path.Combine(home, ".cache")),
                ("XDG_DATA_HOME", System.IO.Path.Combine(home, ".local", "share")),
                ("XDG_CURRENT_DESKTOP", "sway"),
                ("GSETTINGS_BACKEND", keyfile is null ? "memory" : "keyfile"),
                ("GTK_A11Y", "none"),
                ("NO_AT_BRIDGE", "1"),
            ];
            if (keyfile is not null)
            {
                Directory.CreateDirectory(System.IO.Path.Combine(config, "glib-2.0", "settings"));
                File.WriteAllText(System.IO.Path.Combine(config, "glib-2.0", "settings", "keyfile"), keyfile);
            }

            Process backEnd = Start(GtkBackEnd, "-r", _environment);
            WaitForName(bus.Address, "org.freedesktop.impl.portal.desktop.gtk", backEnd);
            Process portal = Start(Portal, "-r", _environment);
            WaitForName(bus.Address, "org.freedesktop.portal.Desktop", portal);
        }

        public override string ConnectionName => RuntimeDirectory;

        public override (string Name, string Value)[] ClientEnvironment() => _environment;

        private void WaitForName(string address, string name, Process process)
        {
            using DBusConnection bus = DBusConnection.Open(address, out string? error) ?? throw new InvalidOperationException(error);
            WaitUntil(() =>
            {
                bus.Body().String(name);
                DBusMessage? reply = bus.CallAndWait("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "NameHasOwner", "s", 1000);
                if (reply is null || reply.Type != DBusMessageType.MethodReturn)
                    return false;
                DBusReader reader = reply.Reader();
                return reader.Boolean();
            }, process, name);
        }
    }

    private static void RequireInstalled()
    {
        if (!File.Exists(Portal) || !File.Exists(GtkBackEnd))
            Assert.Inconclusive("xdg-desktop-portal and xdg-desktop-portal-gtk are not installed here.");
    }

    // Linux evdev codes of the keys typed (US layout).
    private static uint Key(char c) => c switch
    {
        '/' => 53, '.' => 52, '-' => 12,
        'a' => 30, 'b' => 48, 'c' => 46, 'd' => 32, 'e' => 18, 'f' => 33, 'g' => 34, 'h' => 35, 'i' => 23, 'j' => 36,
        'k' => 37, 'l' => 38, 'm' => 50, 'n' => 49, 'o' => 24, 'p' => 25, 'q' => 16, 'r' => 19, 's' => 31, 't' => 20,
        'u' => 22, 'v' => 47, 'w' => 17, 'x' => 45, 'y' => 21, 'z' => 44,
        _ => throw new ArgumentOutOfRangeException(nameof(c)),
    };

    private const uint Enter = 28;
    private const uint Escape = 1;

    [TestMethod]
    public void TheInterfaceFontTextScaleAndDragThresholdComeFromGnomesSettingsThroughThePortal()
    {
        // The GTK back end serves the schemas it has installed: org.gnome.desktop.interface's font-name and
        // text-scaling-factor, and org.gnome.desktop.peripherals.mouse's drag-threshold.
        RequireInstalled();
        using Sway sway = new();
        using PortalBus bus = new();
        using Portals portals = new(sway, bus,
            "[org/gnome/desktop/interface]\nfont-name='DejaVu Sans 11'\ntext-scaling-factor=1.25\n\n[org/gnome/desktop/peripherals/mouse]\ndrag-threshold=12\n");
        (LinuxPlatform platform, IPlatformWindow window, _) = WaylandWindowTests.Open(sway, 120, 80);
        platform.SessionBusAddress = bus.Address;
        using (platform)
        {
            Assert.IsTrue(platform.Pump(() => platform.Appearance.InterfaceFontFamily is not null, 10_000), "no font was read from the portal: " + portals.Log);
            Assert.AreEqual("DejaVu Sans", platform.Appearance.InterfaceFontFamily, portals.Log);
            Assert.AreEqual(1.25f, platform.Appearance.TextScale, portals.Log);
            Assert.AreEqual(12f, ((IPlatformDragDrop)window).DragThreshold, "the mouse schema is served: " + portals.Log);
            window.Dispose();
        }
    }

    [TestMethod]
    public void TheCaretBlinkComesFromGnomesSettingsThroughThePortal()
    {
        // The GTK back end's Settings portal serves org.gnome.desktop.interface from GSettings: a cycle of 800 ms is a
        // caret shown for 400 ms; blinking turned off is 0.
        RequireInstalled();
        using Sway sway = new();
        using PortalBus bus = new();
        using Portals portals = new(sway, bus, "[org/gnome/desktop/interface]\ncursor-blink-time=800\noverlay-scrolling=false\n");
        (LinuxPlatform platform, IPlatformWindow window, _) = WaylandWindowTests.Open(sway, 120, 80);
        platform.SessionBusAddress = bus.Address;
        using (platform)
        {
            int? blink = null;
            Assert.IsTrue(platform.Pump(() => (blink = platform.Appearance.CaretBlinkMilliseconds) is not null, 10_000),
                "no caret blink was read from the portal: " + portals.Log);
            Assert.AreEqual(400, blink, portals.Log);
            // "Always show scroll bars" (overlay-scrolling off) in the same settings.
            Assert.AreEqual(ScrollBarMode.AlwaysBeside, platform.Appearance.ScrollBars);
            window.Dispose();
        }

        using PortalBus off = new();
        using Portals noBlink = new(sway, off, "[org/gnome/desktop/interface]\ncursor-blink=false\n");
        (LinuxPlatform second, IPlatformWindow secondWindow, _) = WaylandWindowTests.Open(sway, 120, 80);
        second.SessionBusAddress = off.Address;
        using (second)
        {
            int? blink = null;
            Assert.IsTrue(second.Pump(() => (blink = second.Appearance.CaretBlinkMilliseconds) is not null, 10_000), noBlink.Log);
            Assert.AreEqual(0, blink, "cursor-blink false: no blinking");
            Assert.AreEqual(ScrollBarMode.AutoHide, second.Appearance.ScrollBars, "overlay scrolling is GNOME's default");
            secondWindow.Dispose();
        }
    }

    [TestMethod]
    public void TheGtkFileChooserOpensReturnsTheChoiceAndClosesWhenCancelled()
    {
        RequireInstalled();
        using Sway sway = new();
        using Injector input = new(sway);
        using PortalBus bus = new();
        using BusMonitor monitor = new(bus.Address);
        using Portals portals = new(sway, bus);
        string file = "/tmp/fujurealportal.txt";
        File.WriteAllText(file, "x");
        (LinuxPlatform platform, IPlatformWindow window, _) = WaylandWindowTests.Open(sway, 200, 150);
        platform.PortalBusAddress = bus.Address;
        try
        {
            using (platform)
            {
                var dialogs = (IPlatformFileDialogs)window;
                Task<FileItem[]?> open = dialogs.ShowFileDialogAsync(FileDialogKind.Open, false,
                    new FileDialogOptions { Title = "Fuju real portal", Filters = [new FileFilter("Text", "txt")] }, default);
                Assert.IsTrue(platform.Pump(() => open.IsCompleted || sway.View("Fuju real portal") is not null, 20_000),
                    "the GTK file chooser did not open: " + portals.Log);
                Assert.IsFalse(open.IsCompleted, "the dialog ended at once: " + (open.Exception?.InnerException?.Message ?? "null"));
                platform.Pump(static () => false, 1000); // Until the chooser has the focus and takes keys.

                // Control+L opens the chooser's location entry; the path typed there and Enter choose the file.
                input.Modifiers(4, 0, 0, 0);
                input.Tap(Key('l'));
                input.Modifiers(0, 0, 0, 0);
                platform.Pump(static () => false, 500);
                foreach (char c in file)
                {
                    input.Tap(Key(c));
                    platform.Pump(static () => false, 20);
                }
                platform.Pump(static () => false, 500);
                input.Tap(Enter);
                Assert.IsTrue(platform.Pump(() => open.IsCompleted, 10_000), "no answer after Enter: " + portals.Log);
                Assert.AreEqual(file, open.Result?.Single().Path, portals.Log);

                // Escape: the user's cancel. The GTK back end reports it as response 2 ("ended some other way"),
                // which must give null like 1 does.
                Task<FileItem[]?> escaped = dialogs.ShowFileDialogAsync(FileDialogKind.Open, false, new FileDialogOptions { Title = "Fuju real portal escape" }, default);
                Assert.IsTrue(platform.Pump(() => sway.View("Fuju real portal escape") is not null, 20_000), "the chooser did not open again: " + portals.Log);
                platform.Pump(static () => false, 1000);
                input.Tap(Escape);
                Assert.IsTrue(platform.Pump(() => escaped.IsCompleted, 10_000), "no answer after Escape");
                Assert.IsNull(escaped.Result);
                Assert.IsTrue(platform.Pump(() => monitor.Signals.Count(s => s.Member == "Response") >= 2, 5000));
                uint[] codes = [.. monitor.Signals.Where(s => s.Member == "Response").Select(s => s.Code ?? 99)];
                CollectionAssert.AreEqual(new uint[] { 0, 2 }, codes, "the response codes of Enter and Escape");

                using CancellationTokenSource cancel = new();
                Task<FileItem[]?> save = dialogs.ShowFileDialogAsync(FileDialogKind.Save, false,
                    new FileDialogOptions { Title = "Fuju real portal save", DefaultName = "out.txt" }, cancel.Token);
                Assert.IsTrue(platform.Pump(() => sway.View("Fuju real portal save") is not null, 20_000), "the save chooser did not open: " + portals.Log);
                cancel.Cancel();
                Assert.IsTrue(platform.Pump(() => save.IsCompleted, 5000));
                Assert.IsTrue(save.IsCanceled);
                Assert.IsTrue(platform.Pump(() => sway.View("Fuju real portal save") is null, 10_000), "Request.Close did not close the chooser");
            }
        }
        finally
        {
            File.Delete(file);
        }
    }
}
