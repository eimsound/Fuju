using System.Text;

namespace Fuju.Linux.DBus;

/// <summary>
/// The objects a connection serves, by path (<see cref="DBusConnection.Export"/>). Abstract, so that a program that
/// never exports an object keeps none of the serving code: only <see cref="DBusConnection.Export"/> creates the one
/// implementation.
/// </summary>
internal abstract class DBusObjectTable
{
    public abstract void Add(string path, DBusObject target);

    public abstract void Remove(string path);

    /// <summary>Answers a method call addressed to an exported object, a path above one, or <c>Peer</c>; false if it is none of these.</summary>
    public abstract bool Serve(DBusConnection bus, DBusMessage call);
}

/// <summary>The one <see cref="DBusObjectTable"/>.</summary>
internal sealed class DBusObjectPaths : DBusObjectTable
{
    private readonly Dictionary<string, DBusObject> _objects = new(StringComparer.Ordinal);

    public override void Add(string path, DBusObject target) => _objects[path] = target;

    public override void Remove(string path) => _objects.Remove(path);

    public override bool Serve(DBusConnection bus, DBusMessage call)
    {
        if (call.Interface == DBusObject.PeerInterface || (call.Interface is null && call.Member is "Ping" or "GetMachineId"))
        {
            DBusObject.ServePeer(bus, call);
            return true;
        }
        if (call.Path is not { } path)
            return false;
        if (_objects.TryGetValue(path, out DBusObject? target))
        {
            target.Dispatch(bus, call, ChildNodes(path));
            return true;
        }
        if (call.Member == "Introspect" && call.Interface is null or DBusObject.IntrospectableInterface && ChildNodes(path) is { } children)
        {
            // A path above exported objects: a node with no interfaces of its own that lists the next level.
            bus.Body().String(DBusObject.Introspection(null, children));
            bus.Reply(call, "s");
            return true;
        }
        return false;
    }

    /// <summary>The names of the nodes one level below <paramref name="path"/> that lead to exported objects; null if none.</summary>
    private List<string>? ChildNodes(string path)
    {
        List<string>? children = null;
        string prefix = path == "/" ? "/" : path + "/";
        foreach (string exported in _objects.Keys)
        {
            if (exported.Length <= prefix.Length || !exported.StartsWith(prefix, StringComparison.Ordinal))
                continue;
            int end = exported.IndexOf('/', prefix.Length);
            string name = end < 0 ? exported.Substring(prefix.Length) : exported.Substring(prefix.Length, end - prefix.Length);
            if (!(children ??= []).Contains(name))
                children.Add(name);
        }
        return children;
    }
}

/// <summary>
/// An object served at a path of a <see cref="DBusConnection"/>. The base class answers the standard interfaces for
/// it: <c>org.freedesktop.DBus.Properties</c> (<c>Get</c> and <c>GetAll</c> from <see cref="PropertyNames"/> and
/// <see cref="WriteProperty"/>; every property is read-only), <c>org.freedesktop.DBus.Introspectable</c> (the standard
/// interfaces, <see cref="IntrospectionData"/> and the nodes below) and <c>org.freedesktop.DBus.Peer</c>; the object
/// answers the methods of its own interfaces in <see cref="Call"/>. Every call that is not answered gets the standard
/// error (<c>UnknownInterface</c>, <c>UnknownMethod</c>, <c>UnknownProperty</c>, <c>PropertyReadOnly</c>, or
/// <c>InvalidArgs</c> for arguments of the wrong type), and nothing is sent to a caller that asked for no reply.
/// </summary>
internal abstract class DBusObject
{
    internal const string PropertiesInterface = "org.freedesktop.DBus.Properties";
    internal const string IntrospectableInterface = "org.freedesktop.DBus.Introspectable";
    internal const string PeerInterface = "org.freedesktop.DBus.Peer";
    internal const string UnknownInterface = "org.freedesktop.DBus.Error.UnknownInterface";
    internal const string UnknownMethod = "org.freedesktop.DBus.Error.UnknownMethod";
    internal const string UnknownProperty = "org.freedesktop.DBus.Error.UnknownProperty";
    internal const string PropertyReadOnly = "org.freedesktop.DBus.Error.PropertyReadOnly";
    internal const string InvalidArgs = "org.freedesktop.DBus.Error.InvalidArgs";
    internal const string Failed = "org.freedesktop.DBus.Error.Failed";

    /// <summary>The <c>&lt;interface&gt;</c> elements of the object's own interfaces, as <c>Introspect</c> returns them.</summary>
    protected abstract string IntrospectionData { get; }

    /// <summary>Whether the object has the interface (one of its own, not a standard one).</summary>
    protected abstract bool HasInterface(string iface);

    /// <summary>The names of the properties of one of the object's interfaces, in the order <c>GetAll</c> returns them.</summary>
    protected abstract string[] PropertyNames(string iface);

    /// <summary>Writes the value of a property named by <see cref="PropertyNames"/> as a variant: its signature, then the value.</summary>
    protected abstract void WriteProperty(DBusWriter body, string iface, string name);

    /// <summary>
    /// Answers a call of one of the object's interfaces, or of no interface; false if it has no such method, which
    /// gets <c>UnknownMethod</c>. An <see cref="InvalidDataException"/> from reading the arguments gets
    /// <c>InvalidArgs</c>.
    /// </summary>
    protected abstract bool Call(DBusConnection bus, DBusMessage call);

    /// <summary>Whether the call's arguments have <paramref name="signature"/>; if not, replies <c>InvalidArgs</c>.</summary>
    protected static bool Expect(DBusConnection bus, DBusMessage call, string signature)
    {
        if (call.Signature == signature)
            return true;
        bus.ReplyError(call, InvalidArgs, "Expected arguments of type '" + signature + "', not '" + call.Signature + "'.");
        return false;
    }

    internal void Dispatch(DBusConnection bus, DBusMessage call, List<string>? children)
    {
        try
        {
            switch (call.Interface)
            {
                case PropertiesInterface:
                    ServeProperties(bus, call);
                    return;
                case IntrospectableInterface:
                case null when call.Member == "Introspect":
                    if (call.Member != "Introspect")
                        bus.ReplyError(call, UnknownMethod, "No method " + call.Member + " in " + IntrospectableInterface + ".");
                    else if (Expect(bus, call, ""))
                    {
                        bus.Body().String(Introspection(IntrospectionData, children));
                        bus.Reply(call, "s");
                    }
                    return;
                case { } iface when !HasInterface(iface):
                    bus.ReplyError(call, UnknownInterface, "No interface " + iface + " at " + call.Path + ".");
                    return;
            }
            if (!Call(bus, call))
                bus.ReplyError(call, UnknownMethod, "No method " + call.Member + " in " + (call.Interface ?? "any interface") + " at " + call.Path + ".");
        }
        catch (InvalidDataException e)
        {
            bus.ReplyError(call, InvalidArgs, e.Message);
        }
    }

    private void ServeProperties(DBusConnection bus, DBusMessage call)
    {
        switch (call.Member)
        {
            case "Get":
            {
                if (!Expect(bus, call, "ss"))
                    return;
                DBusReader reader = call.Reader();
                string iface = reader.String();
                string name = reader.String();
                if (!Known(bus, call, iface, name))
                    return;
                WriteProperty(bus.Body(), iface, name);
                bus.Reply(call, "v");
                return;
            }
            case "GetAll":
            {
                if (!Expect(bus, call, "s"))
                    return;
                DBusReader reader = call.Reader();
                string iface = reader.String();
                if (!HasInterface(iface))
                {
                    bus.ReplyError(call, UnknownInterface, "No interface " + iface + " at " + call.Path + ".");
                    return;
                }
                DBusWriter body = bus.Body();
                var all = body.BeginArray(8);
                foreach (string name in PropertyNames(iface))
                {
                    body.BeginStruct();
                    body.String(name);
                    WriteProperty(body, iface, name);
                }
                body.EndArray(all);
                bus.Reply(call, "a{sv}");
                return;
            }
            case "Set":
            {
                if (!Expect(bus, call, "ssv"))
                    return;
                DBusReader reader = call.Reader();
                string iface = reader.String();
                string name = reader.String();
                if (Known(bus, call, iface, name))
                    bus.ReplyError(call, PropertyReadOnly, "Property " + name + " of " + iface + " is read-only.");
                return;
            }
            default:
                bus.ReplyError(call, UnknownMethod, "No method " + call.Member + " in " + PropertiesInterface + ".");
                return;
        }
    }

    /// <summary>Whether the object has the property; if not, replies with the error that says why.</summary>
    private bool Known(DBusConnection bus, DBusMessage call, string iface, string name)
    {
        if (!HasInterface(iface))
        {
            bus.ReplyError(call, UnknownInterface, "No interface " + iface + " at " + call.Path + ".");
            return false;
        }
        if (Array.IndexOf(PropertyNames(iface), name) < 0)
        {
            bus.ReplyError(call, UnknownProperty, "No property " + name + " in " + iface + ".");
            return false;
        }
        return true;
    }

    /// <summary><c>org.freedesktop.DBus.Peer</c>, which every object of a connection has.</summary>
    internal static void ServePeer(DBusConnection bus, DBusMessage call)
    {
        if (call.Member == "Ping" && call.Signature.Length == 0)
        {
            bus.Body();
            bus.Reply(call, "");
            return;
        }
        if (call.Member == "GetMachineId" && call.Signature.Length == 0)
        {
            string? id = MachineId();
            if (id is null)
            {
                bus.ReplyError(call, Failed, "The machine has no D-Bus machine id.");
                return;
            }
            bus.Body().String(id);
            bus.Reply(call, "s");
            return;
        }
        bus.ReplyError(call, UnknownMethod, "No method " + call.Member + " in " + PeerInterface + ".");
    }

    private static string? MachineId()
    {
        foreach (string file in (ReadOnlySpan<string>)["/etc/machine-id", "/var/lib/dbus/machine-id"])
        {
            try
            {
                string id = File.ReadAllText(file).Trim();
                if (id.Length > 0)
                    return id;
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
        return null;
    }

    /// <summary>An introspection document: the standard interfaces and <paramref name="interfaces"/> if the node is an object, and its child nodes.</summary>
    internal static string Introspection(string? interfaces, List<string>? children)
    {
        StringBuilder xml = new();
        xml.Append("<!DOCTYPE node PUBLIC \"-//freedesktop//DTD D-BUS Object Introspection 1.0//EN\"\n")
            .Append("\"http://www.freedesktop.org/standards/dbus/1.0/introspect.dtd\">\n<node>\n");
        xml.Append(StandardInterfaces);
        if (interfaces is not null)
            xml.Append(interfaces);
        if (children is not null)
        {
            foreach (string child in children)
                xml.Append(" <node name=\"").Append(child).Append("\"/>\n");
        }
        xml.Append("</node>\n");
        return xml.ToString();
    }

    private const string StandardInterfaces =
        """
         <interface name="org.freedesktop.DBus.Properties">
          <method name="Get"><arg name="interface_name" type="s" direction="in"/><arg name="property_name" type="s" direction="in"/><arg name="value" type="v" direction="out"/></method>
          <method name="GetAll"><arg name="interface_name" type="s" direction="in"/><arg name="properties" type="a{sv}" direction="out"/></method>
          <method name="Set"><arg name="interface_name" type="s" direction="in"/><arg name="property_name" type="s" direction="in"/><arg name="value" type="v" direction="in"/></method>
          <signal name="PropertiesChanged"><arg name="interface_name" type="s"/><arg name="changed_properties" type="a{sv}"/><arg name="invalidated_properties" type="as"/></signal>
         </interface>
         <interface name="org.freedesktop.DBus.Introspectable">
          <method name="Introspect"><arg name="xml_data" type="s" direction="out"/></method>
         </interface>
         <interface name="org.freedesktop.DBus.Peer">
          <method name="Ping"/>
          <method name="GetMachineId"><arg name="machine_uuid" type="s" direction="out"/></method>
         </interface>

        """;
}
