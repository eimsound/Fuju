using Fuju.Linux.DBus;

namespace Fuju.Linux.Tray;

/// <summary>
/// A tray icon's menu on the bus: <c>com.canonical.dbusmenu</c> over the entries the application described with
/// <see cref="MenuEntry"/>, which the host draws.
/// </summary>
/// <remarks>
/// <para>
/// <b>Layout.</b> The root is item 0; the entries follow depth first from 1, so that every entry, at every level, has
/// an id of its own for as long as the description is set. Setting a new one numbers it again and raises the revision;
/// while the icon has a menu before and after, it emits <c>LayoutUpdated</c>, after which hosts fetch the layout
/// again (gaining or losing the menu registers the item again instead; see <see cref="StatusNotifierItem"/>). The menu
/// is served only while the icon has at least one entry, so no host is pointed at an empty layout. A separator has <c>type</c>
/// <c>separator</c>; every other entry its <c>label</c>, with <c>_</c> doubled because a single one marks the access
/// key, <c>enabled</c> and <c>visible</c>; a header, which the interface does not have, is such an item that is never
/// enabled and cannot be chosen; a check item <c>toggle-type</c> <c>checkmark</c>, a radio item <c>radio</c>,
/// both with <c>toggle-state</c> 1 or 0; the root and a submenu <c>children-display</c> <c>submenu</c>, because hosts
/// fetch one level at a time and expand only an item that says it has children. Accelerators and icons are not given.
/// </para>
/// <para>
/// <b>State.</b> Whether an entry is enabled, checked or selected is read whenever a host reads the item's properties
/// (<c>GetLayout</c>, <c>GetGroupProperties</c>, <c>GetProperty</c>). Nothing tells the menu when the application's
/// state changes, so it is read again when a host announces that a menu is about to open, which every host does before
/// it shows one (<c>AboutToShow</c>, or <c>AboutToShowGroup</c> from hosts that see <c>Version</c> 3 or later): the
/// children of that menu whose state differs from what was last given are sent in <c>ItemsPropertiesUpdated</c>, ahead
/// of the reply, and the reply says that an update is needed, after which some hosts fetch that level again.
/// </para>
/// <para>
/// <b>Choices.</b> A <c>clicked</c> event, through <c>Event</c> or <c>EventGroup</c>, for an entry that can be chosen
/// and is enabled reports it once, with the activation token the host handed over (see <see cref="StatusNotifierItem"/>).
/// Other events and unknown ids do nothing; <c>Event</c> for an unknown id and <c>EventGroup</c> in which no id is known
/// get <c>InvalidArgs</c>, and <c>EventGroup</c> and <c>AboutToShowGroup</c> return the ids they did not know, as the
/// interface says.
/// </para>
/// <para>
/// <b>Direction.</b> <c>TextDirection</c> is the application's interface direction; <c>PropertiesChanged</c> tells hosts
/// when it changes.
/// </para>
/// </remarks>
internal sealed class DBusMenu : DBusObject
{
    internal const string Interface = "com.canonical.dbusmenu";

    /// <summary>The protocol version given: 3 is where hosts start using the group calls.</summary>
    internal const uint Version = 3; // Source: libdbusmenu's own server reports 3.

    private const byte KnownEnabled = 1, Enabled = 2, KnownToggle = 4, Toggled = 8;

    private static readonly string[] s_propertyNames = ["Version", "TextDirection", "Status", "IconThemePath"];
    private static readonly string[] s_rootProperties = ["children-display"];
    private static readonly string[] s_separatorProperties = ["type", "visible"];
    private static readonly string[] s_itemProperties = ["label", "enabled", "visible"];
    private static readonly string[] s_toggleProperties = ["label", "enabled", "visible", "toggle-type", "toggle-state"];
    private static readonly string[] s_subMenuProperties = ["label", "enabled", "visible", "children-display"];

    private readonly StatusNotifierItem _item;
    private readonly List<Node> _nodes = [new Node(null)];
    private uint _revision;
    private bool _rightToLeft;

    public DBusMenu(StatusNotifierItem item) => _item = item;

    /// <summary>Whether the icon has a menu: at least one entry. An empty description is no menu, so that no host is pointed at an empty one.</summary>
    public bool HasEntries { get; private set; }

    /// <summary>The revision of the layout, for tests.</summary>
    internal uint Revision => _revision;

    /// <summary>
    /// Sets the entries and numbers them; with <paramref name="announce"/>, tells hosts that the layout changed (when the
    /// icon had a menu before and has one after: otherwise the item is registered again instead).
    /// </summary>
    public void SetEntries(MenuEntry[]? items, bool announce)
    {
        HasEntries = items is { Length: > 0 };
        _nodes.RemoveRange(1, _nodes.Count - 1);
        _nodes[0].Children = items is null ? [] : Add(items);
        _revision++;
        if (!announce || _item.Bus is not { } bus)
            return;
        try
        {
            DBusWriter body = bus.Body();
            body.UInt32(_revision);
            body.Int32(0);
            bus.Emit(StatusNotifierItem.MenuPath, Interface, "LayoutUpdated", "ui");
        }
        catch (IOException)
        {
        }
    }

    /// <summary>Sets the direction hosts lay the menu out in, and tells them when it changes while the menu is served.</summary>
    public void SetDirection(bool rightToLeft)
    {
        if (_rightToLeft == rightToLeft)
            return;
        _rightToLeft = rightToLeft;
        if (!HasEntries || _item.Bus is not { } bus)
            return;
        try
        {
            DBusWriter body = bus.Body();
            body.String(Interface);
            var changed = body.BeginArray(8);
            body.BeginStruct();
            body.String("TextDirection");
            WriteProperty(body, Interface, "TextDirection");
            body.EndArray(changed);
            body.EndArray(body.BeginArray(4)); // Nothing invalidated.
            bus.Emit(StatusNotifierItem.MenuPath, "org.freedesktop.DBus.Properties", "PropertiesChanged", "sa{sv}as");
        }
        catch (IOException)
        {
        }
    }

    private int[] Add(MenuEntry[] entries)
    {
        int[] ids = new int[entries.Length];
        for (int i = 0; i < entries.Length; i++)
        {
            var node = new Node(entries[i]);
            ids[i] = _nodes.Count;
            _nodes.Add(node);
            if (entries[i] is MenuFlyoutSubItemEntry sub)
                node.Children = Add(sub.Items);
        }
        return ids;
    }

    /// <summary>An item's label: <c>_</c> marks the access key, so the application's own underscores are doubled.</summary>
    internal static string Label(string text) => text.Replace("_", "__", StringComparison.Ordinal);

    // ---- The interface ----

    protected override string IntrospectionData =>
        """
         <interface name="com.canonical.dbusmenu">
          <property name="Version" type="u" access="read"/>
          <property name="TextDirection" type="s" access="read"/>
          <property name="Status" type="s" access="read"/>
          <property name="IconThemePath" type="as" access="read"/>
          <method name="GetLayout"><arg name="parentId" type="i" direction="in"/><arg name="recursionDepth" type="i" direction="in"/><arg name="propertyNames" type="as" direction="in"/><arg name="revision" type="u" direction="out"/><arg name="layout" type="(ia{sv}av)" direction="out"/></method>
          <method name="GetGroupProperties"><arg name="ids" type="ai" direction="in"/><arg name="propertyNames" type="as" direction="in"/><arg name="properties" type="a(ia{sv})" direction="out"/></method>
          <method name="GetProperty"><arg name="id" type="i" direction="in"/><arg name="name" type="s" direction="in"/><arg name="value" type="v" direction="out"/></method>
          <method name="Event"><arg name="id" type="i" direction="in"/><arg name="eventId" type="s" direction="in"/><arg name="data" type="v" direction="in"/><arg name="timestamp" type="u" direction="in"/></method>
          <method name="EventGroup"><arg name="events" type="a(isvu)" direction="in"/><arg name="idErrors" type="ai" direction="out"/></method>
          <method name="AboutToShow"><arg name="id" type="i" direction="in"/><arg name="needUpdate" type="b" direction="out"/></method>
          <method name="AboutToShowGroup"><arg name="ids" type="ai" direction="in"/><arg name="updatesNeeded" type="ai" direction="out"/><arg name="idErrors" type="ai" direction="out"/></method>
          <signal name="ItemsPropertiesUpdated"><arg name="updatedProps" type="a(ia{sv})"/><arg name="removedProps" type="a(ias)"/></signal>
          <signal name="LayoutUpdated"><arg name="revision" type="u"/><arg name="parent" type="i"/></signal>
          <signal name="ItemActivationRequested"><arg name="id" type="i"/><arg name="timestamp" type="u"/></signal>
         </interface>

        """;

    protected override bool HasInterface(string iface) => iface == Interface;

    protected override string[] PropertyNames(string iface) => s_propertyNames;

    protected override void WriteProperty(DBusWriter body, string iface, string name)
    {
        switch (name)
        {
            case "Version":
                body.Variant("u");
                body.UInt32(Version);
                break;
            case "TextDirection":
                body.Variant("s");
                body.String(_rightToLeft ? "rtl" : "ltr");
                break;
            case "Status":
                body.Variant("s");
                body.String("normal");
                break;
            default: // IconThemePath: the entries have no icons.
                body.Variant("as");
                body.EndArray(body.BeginArray(4));
                break;
        }
    }

    protected override bool Call(DBusConnection bus, DBusMessage call)
    {
        try
        {
            return Serve(bus, call);
        }
        catch (Exception e) when (e is not (InvalidDataException or IOException))
        {
            // The application's code threw while its state was read: the host gets an error, the application the exception.
            bus.ReplyError(call, Failed, e.Message);
            _item.Platform.ReportCallbackError(e);
            return true;
        }
    }

    private bool Serve(DBusConnection bus, DBusMessage call)
    {
        switch (call.Member)
        {
            case "GetLayout":
            {
                if (!Expect(bus, call, "iias"))
                    return true;
                DBusReader reader = call.Reader();
                int parent = reader.Int32();
                int depth = reader.Int32();
                string[]? names = Names(ref reader);
                if (!Known(parent))
                {
                    bus.ReplyError(call, InvalidArgs, "No menu item " + parent + ".");
                    return true;
                }
                DBusWriter body = bus.Body();
                body.UInt32(_revision);
                WriteLayout(body, parent, depth, names);
                bus.Reply(call, "u(ia{sv}av)");
                return true;
            }
            case "GetGroupProperties":
            {
                if (!Expect(bus, call, "aias"))
                    return true;
                DBusReader reader = call.Reader();
                List<int> ids = Ids(ref reader);
                string[]? names = Names(ref reader);
                if (ids.Count == 0)
                {
                    for (int id = 0; id < _nodes.Count; id++)
                        ids.Add(id);
                }
                DBusWriter body = bus.Body();
                var all = body.BeginArray(8);
                foreach (int id in ids)
                {
                    if (!Known(id))
                        continue;
                    body.BeginStruct();
                    body.Int32(id);
                    WriteProperties(body, id, names);
                }
                body.EndArray(all);
                bus.Reply(call, "a(ia{sv})");
                return true;
            }
            case "GetProperty":
            {
                if (!Expect(bus, call, "is"))
                    return true;
                DBusReader reader = call.Reader();
                int id = reader.Int32();
                string name = reader.String();
                if (!Known(id) || Array.IndexOf(PropertiesOf(id), name) < 0)
                {
                    bus.ReplyError(call, InvalidArgs, "Menu item " + id + " has no property " + name + ".");
                    return true;
                }
                DBusWriter body = bus.Body();
                WriteValue(body, id, name);
                bus.Reply(call, "v");
                return true;
            }
            case "Event":
            {
                if (!Expect(bus, call, "isvu"))
                    return true;
                DBusReader reader = call.Reader();
                int id = reader.Int32();
                string eventId = reader.String();
                if (!Known(id))
                {
                    bus.ReplyError(call, InvalidArgs, "No menu item " + id + ".");
                    return true;
                }
                bus.Body();
                bus.Reply(call, "");
                if (eventId == "clicked")
                    Choose(id);
                return true;
            }
            case "EventGroup":
            {
                if (!Expect(bus, call, "a(isvu)"))
                    return true;
                DBusReader reader = call.Reader();
                List<int> clicked = [];
                List<int> unknown = [];
                int count = 0;
                int end = reader.BeginArray(8);
                while (reader.Position < end)
                {
                    reader.BeginStruct();
                    int id = reader.Int32();
                    string eventId = reader.String();
                    reader.Skip("vu");
                    count++;
                    if (!Known(id))
                        unknown.Add(id);
                    else if (eventId == "clicked")
                        clicked.Add(id);
                }
                if (count > 0 && unknown.Count == count)
                {
                    bus.ReplyError(call, InvalidArgs, "None of the menu items is known.");
                    return true;
                }
                WriteIds(bus.Body(), unknown);
                bus.Reply(call, "ai");
                foreach (int id in clicked)
                    Choose(id);
                return true;
            }
            case "AboutToShow":
            {
                if (!Expect(bus, call, "i"))
                    return true;
                DBusReader reader = call.Reader();
                int id = reader.Int32();
                if (!Known(id))
                {
                    bus.ReplyError(call, InvalidArgs, "No menu item " + id + ".");
                    return true;
                }
                List<int> changed = [];
                Refresh(id, changed);
                SendChanges(bus, changed);
                bus.Body().Boolean(changed.Count > 0);
                bus.Reply(call, "b");
                return true;
            }
            case "AboutToShowGroup":
            {
                if (!Expect(bus, call, "ai"))
                    return true;
                DBusReader reader = call.Reader();
                List<int> ids = Ids(ref reader);
                List<int> changed = [];
                List<int> updates = [];
                List<int> unknown = [];
                foreach (int id in ids)
                {
                    if (!Known(id))
                    {
                        unknown.Add(id);
                        continue;
                    }
                    int before = changed.Count;
                    Refresh(id, changed);
                    if (changed.Count > before)
                        updates.Add(id);
                }
                SendChanges(bus, changed);
                DBusWriter body = bus.Body();
                WriteIds(body, updates);
                WriteIds(body, unknown);
                bus.Reply(call, "aiai");
                return true;
            }
            default:
                return false;
        }
    }

    /// <summary>Reports a chosen entry, if it can be chosen and is enabled now.</summary>
    private void Choose(int id)
    {
        if (_nodes[id].Entry is not { } entry || entry is MenuFlyoutSeparatorEntry or MenuFlyoutSubItemEntry or MenuFlyoutHeaderEntry ||
            entry.IsEnabled is { } enabled && !enabled())
            return;
        string? token = _item.TakeToken();
        _item.Platform.Guard(p => p.RunWithActivationToken(token, () => _item.Events.OnMenuEntryChosen(entry)));
    }

    /// <summary>Adds to <paramref name="changed"/> the children of <paramref name="id"/> whose state differs from what was last given.</summary>
    private void Refresh(int id, List<int> changed)
    {
        foreach (int child in _nodes[id].Children)
        {
            Node node = _nodes[child];
            if (node.Entry is not { } entry || entry is MenuFlyoutSeparatorEntry)
                continue;
            byte state = State(entry);
            if (((node.Sent & KnownEnabled) != 0 && (node.Sent & Enabled) != (state & Enabled))
                || ((node.Sent & KnownToggle) != 0 && (node.Sent & Toggled) != (state & Toggled)))
                changed.Add(child);
        }
    }

    /// <summary>Emits <c>ItemsPropertiesUpdated</c> with the state of <paramref name="changed"/>.</summary>
    private void SendChanges(DBusConnection bus, List<int> changed)
    {
        if (changed.Count == 0)
            return;
        DBusWriter body = bus.Body();
        var updated = body.BeginArray(8);
        foreach (int id in changed)
        {
            body.BeginStruct();
            body.Int32(id);
            WriteProperties(body, id, _nodes[id].Entry is ToggleMenuFlyoutItemEntry or RadioMenuFlyoutItemEntry ? ["enabled", "toggle-state"] : ["enabled"]);
        }
        body.EndArray(updated);
        body.EndArray(body.BeginArray(8)); // No property was removed.
        bus.Emit(StatusNotifierItem.MenuPath, Interface, "ItemsPropertiesUpdated", "a(ia{sv})a(ias)");
    }

    private void WriteLayout(DBusWriter body, int id, int depth, string[]? names)
    {
        body.BeginStruct();
        body.Int32(id);
        WriteProperties(body, id, names);
        var children = body.BeginArray(1);
        if (depth != 0)
        {
            foreach (int child in _nodes[id].Children)
            {
                body.Variant("(ia{sv}av)");
                WriteLayout(body, child, depth < 0 ? -1 : depth - 1, names);
            }
        }
        body.EndArray(children);
    }

    /// <summary>The item's properties, those in <paramref name="names"/> or all of them, as <c>a{sv}</c>.</summary>
    private void WriteProperties(DBusWriter body, int id, string[]? names)
    {
        var properties = body.BeginArray(8);
        foreach (string name in PropertiesOf(id))
        {
            if (names is not null && Array.IndexOf(names, name) < 0)
                continue;
            body.BeginStruct();
            body.String(name);
            WriteValue(body, id, name);
        }
        body.EndArray(properties);
    }

    private string[] PropertiesOf(int id) => _nodes[id].Entry switch
    {
        null => s_rootProperties,
        MenuFlyoutSeparatorEntry => s_separatorProperties,
        MenuFlyoutSubItemEntry => s_subMenuProperties,
        MenuFlyoutHeaderEntry => s_itemProperties, // An item that is never enabled: dbusmenu has no header.
        ToggleMenuFlyoutItemEntry or RadioMenuFlyoutItemEntry => s_toggleProperties,
        _ => s_itemProperties,
    };

    /// <summary>Writes one property of the item as a variant, and remembers the state it gives.</summary>
    private void WriteValue(DBusWriter body, int id, string name)
    {
        Node node = _nodes[id];
        MenuEntry? entry = node.Entry;
        switch (name)
        {
            case "children-display":
                body.Variant("s");
                body.String("submenu");
                break;
            case "type":
                body.Variant("s");
                body.String("separator");
                break;
            case "visible":
                body.Variant("b");
                body.Boolean(true);
                break;
            case "label":
                body.Variant("s");
                body.String(Label(entry!.Text));
                break;
            case "enabled":
            {
                bool enabled = (State(entry!) & Enabled) != 0;
                node.Sent = (byte)((node.Sent & ~Enabled) | KnownEnabled | (enabled ? Enabled : 0));
                body.Variant("b");
                body.Boolean(enabled);
                break;
            }
            case "toggle-type":
                body.Variant("s");
                body.String(entry is RadioMenuFlyoutItemEntry ? "radio" : "checkmark");
                break;
            case "toggle-state":
            {
                bool toggled = (State(entry!) & Toggled) != 0;
                node.Sent = (byte)((node.Sent & ~Toggled) | KnownToggle | (toggled ? Toggled : 0));
                body.Variant("i");
                body.Int32(toggled ? 1 : 0);
                break;
            }
        }
    }

    /// <summary>The entry's state now: <see cref="Enabled"/> and <see cref="Toggled"/>.</summary>
    private static byte State(MenuEntry entry)
    {
        int state = entry is MenuFlyoutHeaderEntry || (entry.IsEnabled is { } enabled && !enabled()) ? 0 : Enabled;
        if (entry is ToggleMenuFlyoutItemEntry toggle ? toggle.IsChecked() : entry is RadioMenuFlyoutItemEntry radio && radio.IsSelected())
            state |= Toggled;
        return (byte)state;
    }

    private bool Known(int id) => id >= 0 && id < _nodes.Count;

    /// <summary>An <c>as</c> of property names; null for an empty one, which asks for every property.</summary>
    private static string[]? Names(ref DBusReader reader)
    {
        List<string>? names = null;
        int end = reader.BeginArray(4);
        while (reader.Position < end)
            (names ??= []).Add(reader.String());
        return names is null ? null : [.. names];
    }

    private static List<int> Ids(ref DBusReader reader)
    {
        List<int> ids = [];
        int end = reader.BeginArray(4);
        while (reader.Position < end)
            ids.Add(reader.Int32());
        return ids;
    }

    private static void WriteIds(DBusWriter body, List<int> ids)
    {
        var array = body.BeginArray(4);
        foreach (int id in ids)
            body.Int32(id);
        body.EndArray(array);
    }

    /// <summary>An item of the layout: its entry (none for the root), its children's ids, and the state last given to hosts.</summary>
    private sealed class Node(MenuEntry? entry)
    {
        public MenuEntry? Entry { get; } = entry;

        public int[] Children { get; set; } = [];

        public byte Sent { get; set; }
    }
}
