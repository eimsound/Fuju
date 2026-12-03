using System.Collections.Concurrent;
using Fuju.Linux.DBus;
using Fuju.Linux.Interop;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// <see cref="LinuxPlatform.Appearance"/> and <see cref="LinuxPlatform.ObserveAppearance"/> against a private
/// dbus-daemon and a stand-in for the XDG desktop portal's Settings interface, served by the platform's own D-Bus
/// client on a thread of its own. This also exercises the client: handshake, Hello, calls and replies, errors,
/// match rules, signals, requested names and served method calls.
/// </summary>
[TestClass]
public sealed class AppearanceTests
{
    /// <summary>The portal's Settings interface with a table of values, on a thread of its own.</summary>
    internal sealed unsafe class FakePortal : IDisposable
    {
        private readonly Thread _thread;
        private readonly ConcurrentQueue<(string Ns, string Key, object Value)> _changes = new();
        private readonly Dictionary<(string, string), object> _values;
        private volatile bool _stop;

        public FakePortal(string address, Dictionary<(string, string), object> values)
        {
            _values = values;
            using ManualResetEventSlim ready = new();
            string? failure = null;
            _thread = new Thread(() =>
            {
                DBusConnection? bus = DBusConnection.Open(address, out failure);
                if (bus is null || !bus.RequestName("org.freedesktop.portal.Desktop"))
                {
                    failure ??= "could not own org.freedesktop.portal.Desktop";
                    ready.Set();
                    return;
                }
                bus.MethodCallHandler = call => Serve(bus, call);
                ready.Set();
                while (!_stop && bus.IsOpen)
                {
                    PollFd poll = new() { Fd = bus.Fd, Events = Libc.POLLIN };
                    if (Libc.poll(&poll, 1, 20) > 0)
                        bus.OnReady(poll.Revents);
                    while (_changes.TryDequeue(out var change))
                    {
                        DBusWriter body = bus.Body();
                        body.String(change.Ns);
                        body.String(change.Key);
                        Value(body, change.Value);
                        bus.Emit("/org/freedesktop/portal/desktop", "org.freedesktop.portal.Settings", "SettingChanged", "ssv");
                    }
                }
                bus.Dispose();
            });
            _thread.Start();
            ready.Wait();
            if (failure is not null)
                throw new InvalidOperationException("The stand-in portal could not start: " + failure);
        }

        public int ReadAllCalls;

        public void Change(string ns, string key, object value) => _changes.Enqueue((ns, key, value));

        private void Serve(DBusConnection bus, DBusMessage call)
        {
            if (call.Interface != "org.freedesktop.portal.Settings" || call.Member != "ReadAll" || call.Signature != "as")
            {
                bus.ReplyError(call, "org.freedesktop.DBus.Error.UnknownMethod", "only ReadAll");
                return;
            }
            Interlocked.Increment(ref ReadAllCalls);
            List<string> namespaces = [];
            DBusReader reader = call.Reader();
            int end = reader.BeginArray(4);
            while (reader.Position < end)
                namespaces.Add(reader.String());

            DBusWriter body = bus.Body();
            var outer = body.BeginArray(8);
            foreach (string ns in namespaces)
            {
                body.BeginStruct();
                body.String(ns);
                var inner = body.BeginArray(8);
                foreach (((string n, string key), object value) in _values)
                {
                    if (n != ns)
                        continue;
                    body.BeginStruct();
                    body.String(key);
                    Value(body, value);
                }
                body.EndArray(inner);
            }
            body.EndArray(outer);
            bus.Reply(call, "a{sa{sv}}");
        }

        private static void Value(DBusWriter body, object value)
        {
            switch (value)
            {
                case uint u:
                    body.Variant("u");
                    body.UInt32(u);
                    break;
                case int i:
                    body.Variant("i");
                    body.Int32(i);
                    break;
                case bool b:
                    body.Variant("b");
                    body.Boolean(b);
                    break;
                case double d:
                    body.Variant("d");
                    body.Double(d);
                    break;
                case (double r, double g, double b):
                    body.Variant("(ddd)");
                    body.BeginStruct();
                    body.Double(r);
                    body.Double(g);
                    body.Double(b);
                    break;
                case string s:
                    body.Variant("s");
                    body.String(s);
                    break;
            }
        }

        public void Dispose()
        {
            _stop = true;
            _thread.Join();
        }
    }

    private static LinuxPlatform Platform(Sway sway, PrivateBus bus) =>
        new(null, LinuxBackend.Wayland, sway.ConnectionName) { SessionBusAddress = bus.Address };

    [TestMethod]
    public void ThePortalsSettingsAreReadOnce()
    {
        using Sway sway = new();
        using PrivateBus bus = new();
        using FakePortal portal = new(bus.Address, new()
        {
            [("org.freedesktop.appearance", "color-scheme")] = 1u,
            [("org.freedesktop.appearance", "contrast")] = 1u,
            [("org.freedesktop.appearance", "accent-color")] = (0.25, 0.5, 0.75),
            [("org.gnome.desktop.interface", "enable-animations")] = false,
            [("org.gnome.desktop.interface", "font-name")] = "Cantarell 11",
        });
        using LinuxPlatform platform = Platform(sway, bus);
        SystemAppearance appearance = platform.Appearance;
        Assert.IsTrue(appearance.IsDark);
        Assert.IsTrue(appearance.IsHighContrast);
        Assert.IsTrue(appearance.ReducesMotion);
        Assert.AreEqual(new Color(0.25f, 0.5f, 0.75f, 1), appearance.AccentColor);
        Assert.IsNull(appearance.HighContrastColors);
        Assert.AreEqual(appearance, platform.Appearance);
        Assert.AreEqual(1, portal.ReadAllCalls, "read once, then followed through signals");
    }

    [TestMethod]
    public void ChangesAreFollowedThroughSettingChanged()
    {
        using Sway sway = new();
        using PrivateBus bus = new();
        using FakePortal portal = new(bus.Address, new()
        {
            [("org.freedesktop.appearance", "color-scheme")] = 2u,
            [("org.freedesktop.appearance", "accent-color")] = (-1.0, -1.0, -1.0),
        });
        using LinuxPlatform platform = Platform(sway, bus);
        Assert.IsFalse(platform.Appearance.IsDark);
        Assert.IsNull(platform.Appearance.AccentColor, "out-of-range components mean no accent colour");

        int calls = 0;
        platform.ObserveAppearance(() => calls++);
        portal.Change("org.freedesktop.appearance", "color-scheme", 1u);
        Assert.IsTrue(platform.Pump(() => calls > 0, 5000), "the change was not reported");
        Assert.IsTrue(platform.Appearance.IsDark);

        portal.Change("org.kde.kdeglobals.KDE", "AnimationDurationFactor", 0.0);
        Assert.IsTrue(platform.Pump(() => calls > 1, 5000));
        Assert.IsTrue(platform.Appearance.ReducesMotion);

        portal.Change("org.example", "unrelated", "x");
        portal.Change("org.freedesktop.appearance", "contrast", 1u);
        Assert.IsTrue(platform.Pump(() => calls > 2, 5000));
        Assert.AreEqual(3, calls, "settings the platform does not follow are not reported");
        Assert.IsTrue(platform.Appearance.IsHighContrast);

        platform.ObserveAppearance(null);
        portal.Change("org.freedesktop.appearance", "color-scheme", 0u);
        platform.Pump(() => !platform.Appearance.IsDark, 5000);
        Assert.AreEqual(3, calls, "no callback after ObserveAppearance(null)");
    }

    [TestMethod]
    public void OverlayScrollingAndCursorBlinkAreReadAndFollowedThroughSettingChanged()
    {
        using Sway sway = new();
        using PrivateBus bus = new();
        using FakePortal portal = new(bus.Address, new()
        {
            [("org.gnome.desktop.interface", "overlay-scrolling")] = false,
            [("org.gnome.desktop.interface", "cursor-blink")] = true,
            [("org.gnome.desktop.interface", "cursor-blink-time")] = 1200,
        });
        using LinuxPlatform platform = Platform(sway, bus);

        SystemAppearance initial = platform.Appearance;
        Assert.AreEqual(ScrollBarMode.AlwaysBeside, initial.ScrollBars);
        Assert.AreEqual(600, initial.CaretBlinkMilliseconds);

        int calls = 0;
        platform.ObserveAppearance(() => calls++);

        portal.Change("org.gnome.desktop.interface", "overlay-scrolling", true);
        Assert.IsTrue(platform.Pump(() => platform.Appearance.ScrollBars == ScrollBarMode.AutoHide, 5000));

        portal.Change("org.gnome.desktop.interface", "cursor-blink", false);
        Assert.IsTrue(platform.Pump(() => platform.Appearance.CaretBlinkMilliseconds == 0, 5000));

        portal.Change("org.gnome.desktop.interface", "cursor-blink", true);
        portal.Change("org.gnome.desktop.interface", "cursor-blink-time", 800);
        Assert.IsTrue(platform.Pump(() => platform.Appearance.CaretBlinkMilliseconds == 400, 5000));
        Assert.IsGreaterThanOrEqualTo(3, calls);

        portal.Change("org.gnome.desktop.interface", "overlay-scrolling", false);
        Assert.IsTrue(platform.Pump(() => platform.Appearance.ScrollBars == ScrollBarMode.AlwaysBeside, 5000));
        platform.ObserveAppearance(null);
    }

    [TestMethod]
    public void OverlayScrollingDefaultsToAutoHideWhenAbsentFromPortal()
    {
        using Sway sway = new();
        using PrivateBus bus = new();
        using FakePortal portal = new(bus.Address, new()
        {
            [("org.freedesktop.appearance", "color-scheme")] = 2u,
        });
        using LinuxPlatform platform = Platform(sway, bus);

        SystemAppearance appearance = platform.Appearance;
        Assert.AreEqual(ScrollBarMode.AutoHide, appearance.ScrollBars);
        Assert.IsNull(appearance.CaretBlinkMilliseconds);
    }

    [TestMethod]
    public void WithoutAPortalTheAppearanceIsTheDefaultAtOnce()
    {
        using Sway sway = new();
        using PrivateBus bus = new();
        using LinuxPlatform platform = Platform(sway, bus);
        Assert.AreEqual(default, platform.Appearance);
        StringAssert.Contains(platform.AppearanceProblem, "ServiceUnknown");
    }

    [TestMethod]
    public void WithoutABusTheAppearanceIsTheDefault()
    {
        using Sway sway = new();
        LinuxPlatform platform = new(null, LinuxBackend.Wayland, sway.ConnectionName) { SessionBusAddress = "unix:path=/nonexistent/bus" };
        using (platform)
        {
            Assert.AreEqual(default, platform.Appearance);
            platform.ObserveAppearance(() => { });
        }
    }
}
