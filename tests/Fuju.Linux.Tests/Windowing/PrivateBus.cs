using System.Diagnostics;
using System.Text;
using Fuju.Linux.DBus;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// A private D-Bus session bus (dbus-daemon) in a runtime directory of its own. By default no service directory is
/// configured so system services cannot auto-activate; callers may pass synthetic service definitions explicitly.
/// </summary>
internal sealed class PrivateBus : DisplayServer
{
    private readonly Process _daemon;

    public PrivateBus(params (string Name, string Exec)[] services)
    {
        Address = "unix:path=" + Path.Combine(RuntimeDirectory, "bus");
        var xml = new StringBuilder($$"""
            <!DOCTYPE busconfig PUBLIC "-//freedesktop//DTD D-Bus Bus Configuration 1.0//EN"
             "http://www.freedesktop.org/standards/dbus/1.0/busconfig.dtd">
            <busconfig>
              <type>session</type>
              <listen>{{Address}}</listen>
              <policy context="default">
                <allow send_destination="*" eavesdrop="true"/>
                <allow eavesdrop="true"/>
                <allow own="*"/>
              </policy>

            """);
        if (services.Length > 0)
        {
            string servicesDir = Path.Combine(RuntimeDirectory, "services");
            Directory.CreateDirectory(servicesDir);
            foreach ((string name, string exec) in services)
            {
                File.WriteAllText(Path.Combine(servicesDir, name + ".service"),
                    $"[D-BUS Service]\nName={name}\nExec={exec}\n");
            }
            xml.Append("  <servicedir>").Append(servicesDir).Append("</servicedir>\n");
        }
        xml.Append("</busconfig>\n");

        string config = Path.Combine(RuntimeDirectory, "bus.conf");
        File.WriteAllText(config, xml.ToString());
        _daemon = Start("dbus-daemon", "--config-file=" + config + " --nofork --nopidfile");
        WaitUntil(() => File.Exists(Path.Combine(RuntimeDirectory, "bus")), _daemon, "dbus-daemon");
    }

    public string Address { get; }

    public override string ConnectionName => Address;

    public override (string Name, string Value)[] ClientEnvironment() => [("DBUS_SESSION_BUS_ADDRESS", Address)];

    /// <summary>Ends the daemon, which closes every connection to it.</summary>
    public void Kill()
    {
        _daemon.Kill();
        _daemon.WaitForExit();
    }

    /// <summary>Calls a method of the bus itself with one string argument and waits for the reply.</summary>
    public static DBusMessage Ask(DBusConnection bus, string member, string argument)
    {
        bus.Body().String(argument);
        return bus.CallAndWait("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", member, "s", 5000)
            ?? throw new TimeoutException("the bus did not answer " + member);
    }

    /// <summary>Whether <paramref name="name"/> has an owner on the bus.</summary>
    public bool HasOwner(string name)
    {
        using DBusConnection bus = DBusConnection.Open(Address, out string? error) ?? throw new InvalidOperationException(error);
        DBusMessage reply = Ask(bus, "NameHasOwner", name);
        DBusReader reader = reply.Reader();
        return reply.Type == DBusMessageType.MethodReturn && reader.Boolean();
    }

    /// <summary>The unique names on the bus whose connection belongs to the process <paramref name="pid"/>.</summary>
    public int ConnectionsOf(int pid)
    {
        using DBusConnection bus = DBusConnection.Open(Address, out string? error) ?? throw new InvalidOperationException(error);
        DBusMessage? names = bus.CallAndWait("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "ListNames", "", 5000)
            ?? throw new TimeoutException("ListNames");
        List<string> unique = [];
        DBusReader reader = names.Reader();
        int end = reader.BeginArray(4);
        while (reader.Position < end)
        {
            string name = reader.String();
            if (name.StartsWith(':') && name != bus.UniqueName)
                unique.Add(name);
        }
        int count = 0;
        foreach (string name in unique)
        {
            DBusMessage reply = Ask(bus, "GetConnectionUnixProcessID", name);
            if (reply.Type != DBusMessageType.MethodReturn)
                continue;
            DBusReader r = reply.Reader();
            if (r.UInt32() == (uint)pid)
                count++;
        }
        return count;
    }
}
