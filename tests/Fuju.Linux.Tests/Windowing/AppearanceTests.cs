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

        public void Change(string ns, string key, object value) => _changes.Enqueue((ns, key, value));

        private void Serve(DBusConnection bus, DBusMessage call)
        {
            if (call.Interface != "org.freedesktop.portal.Settings" || call.Member != "ReadAll" || call.Signature != "as")
            {
                bus.ReplyError(call, "org.freedesktop.DBus.Error.UnknownMethod", "only ReadAll");
                return;
            }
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

        portal.Change("org.gnome.desktop.interface", "clock-format", "12h");
        Assert.IsTrue(platform.Pump(() => calls > 3, 5000));
        Assert.IsFalse(platform.Locale.Use24HourClock);
        portal.Change("org.gnome.desktop.interface", "clock-format", "24h");
        Assert.IsTrue(platform.Pump(() => calls > 4, 5000));
        Assert.IsTrue(platform.Locale.Use24HourClock);

        portal.Change("org.gnome.desktop.peripherals.mouse", "double-click", 650);
        Assert.IsTrue(platform.Pump(() => platform.DesktopDoubleClickTime == 650, 5000));
        portal.Change("org.kde.kdeglobals.KDE", "DoubleClickInterval", "300");
        Assert.IsTrue(platform.Pump(() => platform.DesktopDoubleClickTime == 300, 5000), "a KDE session can have GNOME's defaults too");

        platform.ObserveAppearance(null);
        portal.Change("org.freedesktop.appearance", "color-scheme", 0u);
        platform.Pump(() => !platform.Appearance.IsDark, 5000);
        Assert.AreEqual(5, calls, "no callback after ObserveAppearance(null)");
    }
}
