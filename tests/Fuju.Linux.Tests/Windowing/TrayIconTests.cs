using Fuju.Imaging;
using Fuju.Linux.DBus;
using Fuju.Linux.Tray;
using Fuju.Platform;
using static Fuju.UI;
using static Fuju.Linux.Tests.Windowing.DBusValues;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// Tray icons on Linux against <see cref="StatusNotifierStandIn"/> on a private dbus-daemon, which plays the watcher
/// and the host: the registration, the properties, introspection data and pixmaps a host reads, the menu as hosts
/// fetch and use it, activation, changes while shown, several icons, removal, and the shown state as the watcher and
/// the host come, go and restart.
/// </summary>
[TestClass]
public sealed class TrayIconTests
{
    private const string ItemInterface = "org.kde.StatusNotifierItem";
    private const string MenuInterface = "com.canonical.dbusmenu";
    private const string Properties = "org.freedesktop.DBus.Properties";

    private sealed class Events(LinuxPlatform platform) : ITrayIconEvents
    {
        public int Activations;
        public int ShownChanges;
        public List<MenuEntry> Chosen { get; } = [];
        public List<string?> Tokens { get; } = [];

        public void OnActivated()
        {
            Activations++;
            Tokens.Add(platform.ActivationToken);
        }

        public void OnMenuEntryChosen(MenuEntry entry)
        {
            Chosen.Add(entry);
            Tokens.Add(platform.ActivationToken);
        }

        public void OnIconSizeChanged()
        {
        }

        public void OnShownChanged() => ShownChanges++;
    }

    private static LinuxPlatform Open(Xvfb x, string busAddress) =>
        new(null, LinuxBackend.X11, x.ConnectionName) { SessionBusAddress = busAddress, TrayIconGraceMilliseconds = 300 };

    /// <summary>A 64 by 32 image: the left half red at half opacity, the right half opaque blue; premultiplied RGBA.</summary>
    private static DecodedImage Picture()
    {
        byte[] pixels = new byte[64 * 32 * 4];
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                int i = ((y * 64) + x) * 4;
                if (x < 32)
                {
                    pixels[i] = 128; // Red 255 at alpha 128, premultiplied.
                    pixels[i + 3] = 128;
                }
                else
                {
                    pixels[i + 2] = 255;
                    pixels[i + 3] = 255;
                }
            }
        }
        return new DecodedImage(64, 32, 64, 32, [new ImageFrame(pixels, 0)]);
    }

    private static DBusMessage Wait(LinuxPlatform platform, Task<DBusMessage> reply)
    {
        Assert.IsTrue(platform.Pump(() => reply.IsCompleted, 5000), "no reply");
        return reply.Result;
    }

    /// <summary>Shows an icon with an image and waits until the host would show it.</summary>
    private static (StatusNotifierItem Item, Events Events) Shown(LinuxPlatform platform, StatusNotifierStandIn tray)
    {
        var events = new Events(platform);
        var item = (StatusNotifierItem)platform.CreateTrayIcon(events);
        item.SetImage(Picture(), new Size(64, 32));
        Assert.IsTrue(platform.Pump(() => item.IsShown, 5000), "the icon was not shown");
        Assert.IsTrue(tray.Items.Contains(item.UniqueName + "/StatusNotifierItem"));
        return (item, events);
    }

    private static Dictionary<string, object> GetAll(LinuxPlatform platform, StatusNotifierStandIn tray, string name, string path, string iface)
    {
        DBusMessage reply = Wait(platform, tray.Call(name, path, Properties, "GetAll", "s", b => b.String(iface)));
        Assert.AreEqual(DBusMessageType.MethodReturn, reply.Type, reply.ErrorText());
        DBusReader reader = reply.Reader();
        return Dictionary(ref reader);
    }

    private static LayoutItem GetLayout(LinuxPlatform platform, StatusNotifierStandIn tray, string name, int parent, int depth, params string[] properties)
    {
        DBusMessage reply = Wait(platform, tray.Call(name, "/MenuBar", MenuInterface, "GetLayout", "iias", b =>
        {
            b.Int32(parent);
            b.Int32(depth);
            var list = b.BeginArray(4);
            foreach (string property in properties)
                b.String(property);
            b.EndArray(list);
        }));
        Assert.AreEqual(DBusMessageType.MethodReturn, reply.Type, reply.ErrorText());
        DBusReader reader = reply.Reader();
        reader.UInt32();
        return Layout(ref reader);
    }

    private static DBusMessage Event(LinuxPlatform platform, StatusNotifierStandIn tray, string name, int id, string eventId) =>
        Wait(platform, tray.Call(name, "/MenuBar", MenuInterface, "Event", "isvu", b =>
        {
            b.Int32(id);
            b.String(eventId);
            b.Variant("i");
            b.Int32(0);
            b.UInt32(0);
        }));

    private static void WriteIds(DBusWriter body, params int[] ids)
    {
        var list = body.BeginArray(4);
        foreach (int id in ids)
            body.Int32(id);
        body.EndArray(list);
    }

    [TestMethod]
    public void TheIconRegistersByPathUnderAConnectionOfItsOwnAndOwnsNoName()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using StatusNotifierStandIn tray = new(bus.Address, host: true);
        using LinuxPlatform platform = Open(x, bus.Address);

        Assert.IsTrue(platform.ShowsTrayIcons, "a watcher with a host");
        (StatusNotifierItem item, Events events) = Shown(platform, tray);
        (string sender, string service) = tray.Registrations.Single();
        Assert.AreEqual("/StatusNotifierItem", service, "by path");
        Assert.AreEqual(item.UniqueName, sender);
        Assert.AreNotEqual(platform.SessionBus!.UniqueName, sender, "a connection of the icon's own");
        Assert.AreEqual(1, events.ShownChanges, "shown once registered with a host");

        using DBusConnection probe = DBusConnection.Open(bus.Address, out string? error) ?? throw new InvalidOperationException(error);
        DBusMessage names = probe.CallAndWait("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "ListNames", "", 5000)!;
        DBusReader reader = names.Reader();
        string[] wellKnown = ((string[])Read(ref reader, "as")).Where(n => !n.StartsWith(':')).Order(StringComparer.Ordinal).ToArray();
        CollectionAssert.AreEqual(new[] { "org.freedesktop.DBus", "org.kde.StatusNotifierWatcher" }, wellKnown, "the item owns no well-known name");
    }

    [TestMethod]
    public void AHostReadsTheItemsPropertiesAndIntrospectionData()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using StatusNotifierStandIn tray = new(bus.Address, host: true);
        using LinuxPlatform platform = Open(x, bus.Address);

        (StatusNotifierItem item, _) = Shown(platform, tray);
        item.SetToolTip("Sync is idle");
        string name = item.UniqueName!;
        Dictionary<string, object> all = GetAll(platform, tray, name, "/StatusNotifierItem", ItemInterface);
        Assert.AreEqual("ApplicationStatus", all["Category"]);
        Assert.AreEqual(Platform.DesktopApplicationId.Value, all["Id"]);
        Assert.AreEqual("Fuju Linux Tests", all["Title"], "the name the application declared");
        Assert.AreEqual("Active", all["Status"]);
        Assert.AreEqual("", all["IconName"], "empty, so that hosts use the pixmaps");
        Assert.AreEqual(6, ((Pixmap[])all["IconPixmap"]).Length);
        Assert.AreEqual(0, ((Pixmap[])all["AttentionIconPixmap"]).Length);
        Assert.AreEqual(("", Array.Empty<Pixmap>().Length, "Sync is idle", ""), ToolTip(all["ToolTip"]));
        Assert.AreEqual("/NO_DBUSMENU", all["Menu"], "no menu, and none served");
        Assert.IsFalse((bool)all["ItemIsMenu"]);

        DBusMessage one = Wait(platform, tray.Call(name, "/StatusNotifierItem", Properties, "Get", "ss", b =>
        {
            b.String(ItemInterface);
            b.String("Status");
        }));
        Returned(one, out DBusReader r);
        Assert.AreEqual("Active", Read(ref r, "v"));
        DBusMessage unknown = Wait(platform, tray.Call(name, "/StatusNotifierItem", Properties, "Get", "ss", b =>
        {
            b.String(ItemInterface);
            b.String("Nonsense");
        }));
        Assert.AreEqual("org.freedesktop.DBus.Error.UnknownProperty", unknown.ErrorName);
        DBusMessage set = Wait(platform, tray.Call(name, "/StatusNotifierItem", Properties, "Set", "ssv", b =>
        {
            b.String(ItemInterface);
            b.String("Status");
            b.Variant("s");
            b.String("Passive");
        }));
        Assert.AreEqual("org.freedesktop.DBus.Error.PropertyReadOnly", set.ErrorName);
        Assert.AreEqual("org.freedesktop.DBus.Error.UnknownInterface",
            Wait(platform, tray.Call(name, "/StatusNotifierItem", "org.example.Nothing", "Do", "")).ErrorName);
        Assert.AreEqual("org.freedesktop.DBus.Error.UnknownObject",
            Wait(platform, tray.Call(name, "/Elsewhere", ItemInterface, "Activate", "ii", b => { b.Int32(0); b.Int32(0); })).ErrorName);
        Assert.AreEqual("org.freedesktop.DBus.Error.InvalidArgs",
            Wait(platform, tray.Call(name, "/StatusNotifierItem", ItemInterface, "Activate", "s", b => b.String("x"))).ErrorName);
        Assert.AreEqual(DBusMessageType.MethodReturn,
            Wait(platform, tray.Call(name, "/StatusNotifierItem", "org.freedesktop.DBus.Peer", "Ping", "")).Type);

        string xml = Introspect(platform, tray, name, "/StatusNotifierItem");
        foreach (string expected in (string[])
            ["<interface name=\"org.kde.StatusNotifierItem\">", "<method name=\"Activate\">", "<method name=\"SecondaryActivate\">",
             "<method name=\"Scroll\">", "<method name=\"ProvideXdgActivationToken\">", "<property name=\"IconPixmap\" type=\"a(iiay)\"",
             "<property name=\"ToolTip\" type=\"(sa(iiay)ss)\"", "<property name=\"Menu\" type=\"o\"", "<signal name=\"NewIcon\"/>",
             "<interface name=\"org.freedesktop.DBus.Properties\">", "<interface name=\"org.freedesktop.DBus.Introspectable\">"])
            StringAssert.Contains(xml, expected);
        Assert.IsFalse(xml.Contains("ContextMenu", StringComparison.Ordinal), "not served");
        string root = Introspect(platform, tray, name, "/");
        StringAssert.Contains(root, "<node name=\"StatusNotifierItem\"/>");
        Assert.IsFalse(root.Contains("MenuBar", StringComparison.Ordinal), "no menu served");

        // With a menu, registered again: the menu is served beside the item.
        item.SetActivates(true);
        item.SetMenu([MenuFlyoutItem("Open", () => { })]);
        string withMenu = item.UniqueName!;
        Assert.AreNotEqual(name, withMenu);
        Assert.AreEqual("/MenuBar", GetAll(platform, tray, withMenu, "/StatusNotifierItem", ItemInterface)["Menu"]);
        StringAssert.Contains(Introspect(platform, tray, withMenu, "/"), "<node name=\"MenuBar\"/>");
        StringAssert.Contains(Introspect(platform, tray, withMenu, "/MenuBar"), "<method name=\"AboutToShowGroup\">");
    }

    private static void Returned(DBusMessage message, out DBusReader reader)
    {
        Assert.AreEqual(DBusMessageType.MethodReturn, message.Type, message.ErrorText());
        reader = message.Reader();
    }

    private static (string, int, string, string) ToolTip(object value)
    {
        var (icon, pixmaps, title, description) = ((string, Pixmap[], string, string))value;
        return (icon, pixmaps.Length, title, description);
    }

    private static string Introspect(LinuxPlatform platform, StatusNotifierStandIn tray, string name, string path)
    {
        Returned(Wait(platform, tray.Call(name, path, "org.freedesktop.DBus.Introspectable", "Introspect", "")), out DBusReader r);
        return r.String();
    }

    [TestMethod]
    public void ThePixmapsComeInEachSizeAsStraightArgbInNetworkOrderFittedAndCentred()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using StatusNotifierStandIn tray = new(bus.Address, host: true);
        using LinuxPlatform platform = Open(x, bus.Address);

        Assert.AreEqual(new PixelSize(64, 64), platform.TrayIconPixelSize);
        (StatusNotifierItem item, _) = Shown(platform, tray);
        var pixmaps = (Pixmap[])GetAll(platform, tray, item.UniqueName!, "/StatusNotifierItem", ItemInterface)["IconPixmap"];
        CollectionAssert.AreEqual(new[] { 16, 22, 24, 32, 48, 64 }, pixmaps.Select(p => p.Width).ToArray());
        foreach (Pixmap pixmap in pixmaps)
        {
            int size = pixmap.Width;
            Assert.AreEqual(size, pixmap.Height, "square");
            Assert.HasCount(size * size * 4, pixmap.Data);
            int height = (int)MathF.Round(32f * size / 64);
            int top = (size - height) / 2;
            byte[] Pixel(int px, int py) => pixmap.Data.AsSpan(((py * size) + px) * 4, 4).ToArray();
            CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 0 }, Pixel(0, 0), size + ": transparent above the image");
            CollectionAssert.AreEqual(new byte[] { 128, 255, 0, 0 }, Pixel(0, top + (height / 2)), size + ": A, R, G, B, not premultiplied");
            CollectionAssert.AreEqual(new byte[] { 255, 0, 0, 255 }, Pixel(size - 1, top + (height / 2)), size + ": opaque blue");
        }

        // An image smaller than every size is given at its own size.
        byte[] small = new byte[8 * 8 * 4];
        small.AsSpan().Fill(255);
        item.SetImage(new DecodedImage(8, 8, 8, 8, [new ImageFrame(small, 0)]), new Size(8, 8));
        var one = (Pixmap[])GetAll(platform, tray, item.UniqueName!, "/StatusNotifierItem", ItemInterface)["IconPixmap"];
        Assert.AreEqual(8, one.Single().Width);
    }

    [TestMethod]
    public void WithoutAWatcherOrAHostNothingIsShownAndAHostThatComesLaterShowsTheIcon()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using LinuxPlatform platform = Open(x, bus.Address);

        Assert.IsFalse(platform.ShowsTrayIcons, "no watcher");
        var events = new Events(platform);
        var item = (StatusNotifierItem)platform.CreateTrayIcon(events);
        item.SetToolTip("Tip");
        item.SetMenu([MenuFlyoutItem("Open", () => { })]);
        item.SetImage(Picture(), new Size(64, 32));
        platform.Pump(() => false, 200);
        Assert.IsFalse(item.IsShown);
        Assert.AreEqual(0, events.ShownChanges);

        using (StatusNotifierStandIn tray = new(bus.Address, host: false))
        {
            Assert.IsTrue(platform.Pump(() => tray.Items.Length == 1, 5000), "registered with the watcher once it appeared");
            platform.Pump(() => false, 200);
            Assert.IsFalse(item.IsShown, "a watcher without a host shows nothing");
            Assert.IsFalse(platform.ShowsTrayIcons);

            tray.SetHost(true);
            Assert.IsTrue(platform.Pump(() => item.IsShown, 5000), "a host came");
            Assert.IsTrue(platform.ShowsTrayIcons);
            Assert.AreEqual(1, events.ShownChanges);

            tray.SetHost(false);
            Assert.IsTrue(platform.Pump(() => !platform.ShowsTrayIcons, 5000), "the watcher was asked again");
            Assert.IsTrue(item.IsShown, "still counted as shown within the grace");
            Assert.IsTrue(platform.Pump(() => !item.IsShown, 5000), "no host came back in time");
            Assert.AreEqual(2, events.ShownChanges);

            tray.SetHost(true);
            Assert.IsTrue(platform.Pump(() => item.IsShown, 5000), "the next host shows it again");
        }

        // The watcher went: the icon is gone once the grace has passed.
        Assert.IsTrue(platform.Pump(() => !platform.ShowsTrayIcons, 5000));
        Assert.IsTrue(platform.Pump(() => !item.IsShown, 5000));
        item.Dispose();
        Assert.AreEqual(4, events.ShownChanges);
    }

    [TestMethod]
    public void AWatcherThatRestartsGetsTheIconAgainAndItStaysShownThroughout()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using LinuxPlatform platform = Open(x, bus.Address);
        platform.TrayIconGraceMilliseconds = 3000;

        StatusNotifierStandIn first = new(bus.Address, host: true);
        (StatusNotifierItem item, Events events) = Shown(platform, first);
        string name = item.UniqueName!;
        first.Dispose();
        Assert.IsTrue(platform.Pump(() => !platform.ShowsTrayIcons, 5000), "the watcher went");
        using StatusNotifierStandIn second = new(bus.Address, host: true);
        Assert.IsTrue(platform.Pump(() => second.Items.Length == 1 && platform.ShowsTrayIcons, 5000), "registered again with the new watcher");
        Assert.AreEqual(name + "/StatusNotifierItem", second.Items[0], "the same connection");
        Assert.IsTrue(platform.Pump(() => item.IsShown, 5000));
        Assert.AreEqual(1, events.ShownChanges, "never reported as gone: the watcher came back within the grace");
    }

    [TestMethod]
    public void WithoutASessionBusNothingIsShownAndNothingFails()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using LinuxPlatform platform = Open(x, "unix:path=" + Path.Combine(bus.RuntimeDirectory, "missing"));
        Assert.IsFalse(platform.ShowsTrayIcons);
        var events = new Events(platform);
        IPlatformTrayIcon icon = platform.CreateTrayIcon(events);
        icon.SetImage(Picture(), new Size(64, 32));
        icon.SetToolTip("Tip");
        icon.SetMenu([MenuFlyoutItem("Open", () => { })]);
        icon.SetActivates(true);
        platform.Pump(() => false, 100);
        Assert.IsFalse(icon.IsShown);
        icon.SetImage(null, default);
        icon.Dispose();
        Assert.AreEqual(0, events.ShownChanges);
    }

    [TestMethod]
    public void TheMenuComesOneLevelAtATimeWithEveryKindOfEntry()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using StatusNotifierStandIn tray = new(bus.Address, host: true);
        using LinuxPlatform platform = Open(x, bus.Address);

        bool notify = true;
        string status = "Away";
        MenuEntry[] menu =
        [
            MenuFlyoutItem("Open_the_window", () => { }, accelerator: "Ctrl+O"),
            ToggleMenuFlyoutItem("Notifications", () => notify, v => notify = v),
            MenuFlyoutSubItem("Status",
                RadioMenuFlyoutItem("Online", () => status == "Online", () => status = "Online"),
                RadioMenuFlyoutItem("Away", () => status == "Away", () => status = "Away")),
            MenuFlyoutSeparator(),
            MenuFlyoutItem("Disabled", () => { }, isEnabled: () => false),
        ];
        (StatusNotifierItem item, _) = Shown(platform, tray);
        item.SetMenu(menu);
        string name = item.UniqueName!;
        Dictionary<string, object> properties = GetAll(platform, tray, name, "/StatusNotifierItem", ItemInterface);
        Assert.AreEqual("/MenuBar", properties["Menu"]);
        Assert.IsTrue((bool)properties["ItemIsMenu"], "a menu and no action: a click opens the menu");
        Assert.AreEqual(3u, GetAll(platform, tray, name, "/MenuBar", MenuInterface)["Version"]);

        LayoutItem root = GetLayout(platform, tray, name, 0, 1);
        Assert.AreEqual(0, root.Id);
        Assert.AreEqual("submenu", root.Properties["children-display"]);
        Assert.HasCount(5, root.Children);
        LayoutItem open = root.Children[0], toggle = root.Children[1], sub = root.Children[2], separator = root.Children[3], disabled = root.Children[4];
        Assert.AreEqual("Open__the__window", open.Properties["label"], "underscores doubled");
        Assert.IsTrue((bool)open.Properties["enabled"]);
        Assert.IsTrue((bool)open.Properties["visible"]);
        Assert.IsFalse(open.Properties.ContainsKey("toggle-type"));
        Assert.AreEqual("checkmark", toggle.Properties["toggle-type"]);
        Assert.AreEqual(1, toggle.Properties["toggle-state"]);
        Assert.AreEqual("submenu", sub.Properties["children-display"]);
        Assert.IsEmpty(sub.Children, "one level");
        Assert.AreEqual("separator", separator.Properties["type"]);
        Assert.IsFalse(separator.Properties.ContainsKey("label"));
        Assert.IsFalse((bool)disabled.Properties["enabled"]);

        LayoutItem level = GetLayout(platform, tray, name, sub.Id, 1);
        Assert.AreEqual(sub.Id, level.Id);
        Assert.AreEqual("radio", level.Children[0].Properties["toggle-type"]);
        Assert.AreEqual(0, level.Children[0].Properties["toggle-state"]);
        Assert.AreEqual(1, level.Children[1].Properties["toggle-state"]);

        LayoutItem whole = GetLayout(platform, tray, name, 0, -1, "label");
        Assert.HasCount(2, whole.Children[2].Children, "the whole tree");
        Assert.AreEqual("Online", whole.Children[2].Children[0].Properties["label"]);
        Assert.HasCount(1, whole.Children[0].Properties, "only the property asked for");
        Assert.IsEmpty(GetLayout(platform, tray, name, 0, 0).Children);

        DBusMessage group = Wait(platform, tray.Call(name, "/MenuBar", MenuInterface, "GetGroupProperties", "aias", b =>
        {
            WriteIds(b, toggle.Id, 999);
            var names = b.BeginArray(4);
            b.String("toggle-state");
            b.EndArray(names);
        }));
        Returned(group, out DBusReader g);
        int end = g.BeginArray(8);
        g.BeginStruct();
        Assert.AreEqual(toggle.Id, g.Int32());
        Dictionary<string, object> state = Dictionary(ref g);
        Assert.AreEqual(1, state["toggle-state"]);
        Assert.HasCount(1, state);
        Assert.AreEqual(end, g.Position, "the unknown id is left out");

        Returned(Wait(platform, tray.Call(name, "/MenuBar", MenuInterface, "GetProperty", "is", b =>
        {
            b.Int32(open.Id);
            b.String("label");
        })), out DBusReader p);
        Assert.AreEqual("Open__the__window", Read(ref p, "v"));
        Assert.AreEqual("org.freedesktop.DBus.Error.InvalidArgs", Wait(platform, tray.Call(name, "/MenuBar", MenuInterface, "GetLayout", "iias", b =>
        {
            b.Int32(999);
            b.Int32(1);
            b.EndArray(b.BeginArray(4));
        })).ErrorName);
    }

    [TestMethod]
    public void TheStateIsReadAgainWhenTheHostOpensTheMenu()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using StatusNotifierStandIn tray = new(bus.Address, host: true);
        using LinuxPlatform platform = Open(x, bus.Address);

        bool notify = true, enabled = true;
        string status = "Away";
        MenuEntry[] menu =
        [
            ToggleMenuFlyoutItem("Notifications", () => notify, v => notify = v),
            MenuFlyoutItem("Sometimes", () => { }, isEnabled: () => enabled),
            MenuFlyoutSubItem("Status", RadioMenuFlyoutItem("Online", () => status == "Online", () => status = "Online")),
        ];
        (StatusNotifierItem item, _) = Shown(platform, tray);
        item.SetMenu(menu);
        string name = item.UniqueName!;
        LayoutItem root = GetLayout(platform, tray, name, 0, -1);
        int toggle = root.Children[0].Id, sometimes = root.Children[1].Id, sub = root.Children[2].Id, online = root.Children[2].Children[0].Id;

        Returned(Wait(platform, tray.Call(name, "/MenuBar", MenuInterface, "AboutToShow", "i", b => b.Int32(0))), out DBusReader unchanged);
        Assert.IsFalse(unchanged.Boolean(), "nothing changed");

        notify = false;
        enabled = false;
        while (tray.Signals.TryDequeue(out _))
        {
        }
        Returned(Wait(platform, tray.Call(name, "/MenuBar", MenuInterface, "AboutToShow", "i", b => b.Int32(0))), out DBusReader changed);
        Assert.IsTrue(changed.Boolean(), "an update is needed");
        ItemSignal update = tray.Signals.Single(s => s.Member == "ItemsPropertiesUpdated");
        Assert.AreEqual("/MenuBar", update.Path);
        DBusReader u = update.Message.Reader();
        Dictionary<int, Dictionary<string, object>> updated = [];
        int end = u.BeginArray(8);
        while (u.Position < end)
        {
            u.BeginStruct();
            int id = u.Int32();
            updated[id] = Dictionary(ref u);
        }
        Assert.AreEqual(0, updated[toggle]["toggle-state"]);
        Assert.IsFalse((bool)updated[sometimes]["enabled"]);
        Assert.HasCount(2, updated, "only what changed");
        Assert.AreEqual(0, GetLayout(platform, tray, name, 0, 1).Children[0].Properties["toggle-state"]);

        status = "Online";
        DBusMessage groupReply = Wait(platform, tray.Call(name, "/MenuBar", MenuInterface, "AboutToShowGroup", "ai", b => WriteIds(b, 0, sub, 999)));
        Assert.AreEqual("aiai", groupReply.Signature);
        Returned(groupReply, out DBusReader r);
        CollectionAssert.AreEqual(new[] { sub }, (int[])Read(ref r, "ai"), "updates needed");
        CollectionAssert.AreEqual(new[] { 999 }, (int[])Read(ref r, "ai"), "ids not found");
        Assert.AreEqual(1, GetLayout(platform, tray, name, sub, 1).Children[0].Properties["toggle-state"]);
        Assert.AreEqual(online, GetLayout(platform, tray, name, sub, 1).Children[0].Id);
    }

    [TestMethod]
    public void AClickedEventChoosesTheEntryOnceAndOtherEventsDoNothing()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using StatusNotifierStandIn tray = new(bus.Address, host: true);
        using LinuxPlatform platform = Open(x, bus.Address);

        MenuEntry[] menu =
        [
            MenuFlyoutItem("Open", () => { }),
            MenuFlyoutItem("Quit", () => { }),
            MenuFlyoutItem("Disabled", () => { }, isEnabled: () => false),
            MenuFlyoutSeparator(),
            MenuFlyoutSubItem("More", MenuFlyoutItem("Inner", () => { })),
        ];
        (StatusNotifierItem item, Events events) = Shown(platform, tray);
        item.SetMenu(menu);
        string name = item.UniqueName!;
        LayoutItem root = GetLayout(platform, tray, name, 0, -1);
        int open = root.Children[0].Id, quit = root.Children[1].Id, disabled = root.Children[2].Id, separator = root.Children[3].Id,
            more = root.Children[4].Id, inner = root.Children[4].Children[0].Id;

        Assert.AreEqual(DBusMessageType.MethodReturn, Event(platform, tray, name, open, "hovered").Type);
        Assert.AreEqual(DBusMessageType.MethodReturn, Event(platform, tray, name, open, "opened").Type);
        Assert.AreEqual("org.freedesktop.DBus.Error.InvalidArgs", Event(platform, tray, name, 999, "clicked").ErrorName);
        foreach (int id in (int[])[disabled, separator, more])
            Event(platform, tray, name, id, "clicked");
        platform.Pump(() => false, 100);
        Assert.IsEmpty(events.Chosen, "nothing chosen");

        Event(platform, tray, name, open, "clicked");
        Assert.IsTrue(platform.Pump(() => events.Chosen.Count == 1, 5000));
        Assert.AreSame(menu[0], events.Chosen[0]);

        DBusMessage group = Wait(platform, tray.Call(name, "/MenuBar", MenuInterface, "EventGroup", "a(isvu)", b =>
        {
            var list = b.BeginArray(8);
            foreach ((int id, string eventId) in new[] { (inner, "clicked"), (999, "clicked"), (quit, "hovered") })
            {
                b.BeginStruct();
                b.Int32(id);
                b.String(eventId);
                b.Variant("s");
                b.String("");
                b.UInt32(0);
            }
            b.EndArray(list);
        }));
        Assert.AreEqual("ai", group.Signature);
        Returned(group, out DBusReader r);
        CollectionAssert.AreEqual(new[] { 999 }, (int[])Read(ref r, "ai"), "the id that was not found");
        Assert.IsTrue(platform.Pump(() => events.Chosen.Count == 2, 5000));
        Assert.AreSame(((MenuFlyoutSubItemEntry)menu[4]).Items[0], events.Chosen[1], "a submenu's entry, once");

        DBusMessage none = Wait(platform, tray.Call(name, "/MenuBar", MenuInterface, "EventGroup", "a(isvu)", b =>
        {
            var list = b.BeginArray(8);
            b.BeginStruct();
            b.Int32(999);
            b.String("clicked");
            b.Variant("s");
            b.String("");
            b.UInt32(0);
            b.EndArray(list);
        }));
        Assert.AreEqual("org.freedesktop.DBus.Error.InvalidArgs", none.ErrorName, "no id known");
        platform.Pump(() => false, 100);
        Assert.HasCount(2, events.Chosen);
    }

    [TestMethod]
    public void ActivateRunsTheActionWithTheHostsTokenAndTheOtherMethodsDoNothing()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using StatusNotifierStandIn tray = new(bus.Address, host: true);
        using LinuxPlatform platform = Open(x, bus.Address);

        (StatusNotifierItem item, Events events) = Shown(platform, tray);
        item.SetMenu([MenuFlyoutItem("Open", () => { })]);
        item.SetActivates(true);
        string name = item.UniqueName!;
        Assert.IsFalse((bool)GetAll(platform, tray, name, "/StatusNotifierItem", ItemInterface)["ItemIsMenu"], "an action: a click activates");

        Wait(platform, tray.Call(name, "/StatusNotifierItem", ItemInterface, "Activate", "ii", b => { b.Int32(10); b.Int32(20); }));
        Assert.IsTrue(platform.Pump(() => events.Activations == 1, 5000));
        Wait(platform, tray.Call(name, "/StatusNotifierItem", ItemInterface, "ProvideXdgActivationToken", "s", b => b.String("host-token")));
        Wait(platform, tray.Call(name, "/StatusNotifierItem", ItemInterface, "Activate", "ii", b => { b.Int32(10); b.Int32(20); }));
        Assert.IsTrue(platform.Pump(() => events.Activations == 2, 5000));
        Wait(platform, tray.Call(name, "/StatusNotifierItem", ItemInterface, "Activate", "ii", b => { b.Int32(10); b.Int32(20); }));
        Assert.IsTrue(platform.Pump(() => events.Activations == 3, 5000));
        CollectionAssert.AreEqual(new[] { null, "host-token", null }, events.Tokens, "the token for its activation only");

        Wait(platform, tray.Call(name, "/StatusNotifierItem", ItemInterface, "ProvideXdgActivationToken", "s", b => b.String("menu-token")));
        Event(platform, tray, name, 1, "clicked");
        Assert.IsTrue(platform.Pump(() => events.Chosen.Count == 1, 5000));
        Assert.AreEqual("menu-token", events.Tokens[^1], "a menu choice carries it too");

        Assert.AreEqual(DBusMessageType.MethodReturn,
            Wait(platform, tray.Call(name, "/StatusNotifierItem", ItemInterface, "SecondaryActivate", "ii", b => { b.Int32(1); b.Int32(2); })).Type);
        Assert.AreEqual(DBusMessageType.MethodReturn,
            Wait(platform, tray.Call(name, "/StatusNotifierItem", ItemInterface, "Scroll", "is", b => { b.Int32(120); b.String("vertical"); })).Type);
        DBusMessage contextMenu = Wait(platform, tray.Call(name, "/StatusNotifierItem", ItemInterface, "ContextMenu", "ii", b => { b.Int32(1); b.Int32(2); }));
        Assert.AreEqual(DBusMessageType.Error, contextMenu.Type);
        Assert.AreEqual("org.freedesktop.DBus.Error.UnknownMethod", contextMenu.ErrorName);

        // A call that asks for no reply gets none, and still runs.
        tray.CallWithoutReply(name, "/StatusNotifierItem", ItemInterface, "Activate", "ii", b => { b.Int32(0); b.Int32(0); });
        Assert.IsTrue(platform.Pump(() => events.Activations == 4, 5000));
        Assert.IsTrue(Wait(platform, tray.Call(name, "/StatusNotifierItem", "org.freedesktop.DBus.Peer", "Ping", "")).ReplySerial != 0);
        Assert.AreEqual(4, events.Activations);
        Assert.HasCount(1, events.Chosen);
    }

    [TestMethod]
    public void ChangesWhileShownReachTheHostAsTheSignalsItListensFor()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using StatusNotifierStandIn tray = new(bus.Address, host: true);
        using LinuxPlatform platform = Open(x, bus.Address);

        // A menu and an action before the image, as applications set them: every change below keeps the connection.
        var item = (StatusNotifierItem)platform.CreateTrayIcon(new Events(platform));
        item.SetActivates(true);
        item.SetMenu([MenuFlyoutItem("Show", () => { })]);
        item.SetImage(Picture(), new Size(64, 32));
        Assert.IsTrue(platform.Pump(() => item.IsShown, 5000));
        string name = item.UniqueName!;
        string[] Members() => tray.Signals.Where(s => s.Sender == name).Select(s => s.Interface + "." + s.Member).ToArray();
        int count = 0;
        void Expect(string member)
        {
            count++;
            Assert.IsTrue(platform.Pump(() => Members().Length >= count, 5000), "no " + member);
            Assert.AreEqual(member, Members()[count - 1]);
        }

        item.SetImage(Picture(), new Size(64, 32));
        Expect("org.kde.StatusNotifierItem.NewIcon");
        item.SetToolTip("Synced");
        Expect("org.kde.StatusNotifierItem.NewToolTip");
        Assert.AreEqual("Synced", ToolTip(GetAll(platform, tray, name, "/StatusNotifierItem", ItemInterface)["ToolTip"]).Item3);
        uint revision = item.Menu.Revision;
        item.SetMenu([MenuFlyoutItem("Open", () => { })]);
        Expect("com.canonical.dbusmenu.LayoutUpdated");
        DBusReader layout = tray.Signals.First(s => s.Member == "LayoutUpdated").Message.Reader();
        Assert.AreEqual(revision + 1, layout.UInt32());
        Assert.AreEqual(0, layout.Int32(), "the root");
        item.SetMenu([MenuFlyoutItem("Open", () => { }), MenuFlyoutItem("Quit", () => { })]);
        Expect("com.canonical.dbusmenu.LayoutUpdated");
        Assert.HasCount(2, GetLayout(platform, tray, name, 0, 1).Children);
        item.SetTemplate(true);
        item.SetToolTip(null);
        Expect("org.kde.StatusNotifierItem.NewToolTip");
        Assert.AreEqual("", ToolTip(GetAll(platform, tray, name, "/StatusNotifierItem", ItemInterface)["ToolTip"]).Item3);
        Assert.AreEqual(name, item.UniqueName, "none of it registered the item again");
        Assert.HasCount(1, tray.Registrations);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhetherAClickOpensTheMenuReachesHostsThatReadItOnlyWhenAnItemAppears(bool hostIgnoresNewMenu)
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using StatusNotifierStandIn tray = new(bus.Address, host: true, hostIgnoresNewMenu ? HostReads.MappedPropertiesOnly : HostReads.EverythingOnAnySignal);
        using LinuxPlatform platform = Open(x, bus.Address);

        var events = new Events(platform);
        var item = (StatusNotifierItem)platform.CreateTrayIcon(events);
        item.SetMenu([MenuFlyoutItem("Open", () => { })]); // A menu and no action, before the image: registered as a menu.
        item.SetImage(Picture(), new Size(64, 32));
        Assert.IsTrue(platform.Pump(() => item.IsShown, 5000));
        Dictionary<string, object> HostView()
        {
            Dictionary<string, object>? view = null;
            Assert.IsTrue(platform.Pump(() => (view = tray.View(item.UniqueName + "/StatusNotifierItem")) is not null, 5000), "the host did not read the item");
            return view!;
        }
        Assert.IsTrue((bool)HostView()["ItemIsMenu"]);
        Assert.AreEqual("/MenuBar", HostView()["Menu"]);
        Assert.HasCount(1, tray.Registrations, "set before the image: registered once");

        item.SetActivates(true);
        Assert.IsFalse((bool)HostView()["ItemIsMenu"], "an action now: the host's click activates");
        Assert.IsTrue(platform.Pump(() => tray.Items.Length == 1, 5000), "the item before it is gone");
        item.SetToolTip("Changed");
        Assert.IsTrue(platform.Pump(() => tray.View(item.UniqueName + "/StatusNotifierItem") is { } v && ToolTip(v["ToolTip"]).Item3 == "Changed", 5000),
            "the host still follows the item's signals");

        string? HostMenu(StatusNotifierItem icon)
        {
            string key = icon.UniqueName + "/StatusNotifierItem";
            Assert.IsTrue(platform.Pump(() => tray.View(key) is not null, 5000), "the host did not read the item");
            return tray.HostMenu(key);
        }
        int Entries(StatusNotifierItem icon) => GetLayout(platform, tray, icon.UniqueName!, 0, -1).Children.Count;

        string sameConnection = item.UniqueName!;
        item.SetMenu([MenuFlyoutItem("Open", () => { }), MenuFlyoutItem("Quit", () => { })]);
        Assert.AreEqual(sameConnection, item.UniqueName, "a menu that stays a menu changes in place");
        Assert.AreEqual(2, Entries(item));
        item.SetActivates(false);
        Assert.IsTrue((bool)HostView()["ItemIsMenu"], "the action removed: a click opens the menu");
        Assert.AreEqual("/MenuBar", HostMenu(item));

        item.SetMenu(null);
        Assert.IsFalse((bool)HostView()["ItemIsMenu"], "no menu: nothing to open");
        Assert.IsNull(HostMenu(item), "the menu removed: the host holds none");
        Assert.AreEqual("org.freedesktop.DBus.Error.UnknownObject",
            Wait(platform, tray.Call(item.UniqueName!, "/MenuBar", MenuInterface, "GetLayout", "iias", b => { b.Int32(0); b.Int32(-1); b.EndArray(b.BeginArray(4)); })).ErrorName,
            "no empty menu is served");

        item.SetMenu([MenuFlyoutItem("Open", () => { })]);
        Assert.AreEqual("/MenuBar", HostMenu(item), "a menu given later: the host holds it");
        Assert.IsTrue((bool)HostView()["ItemIsMenu"]);
        Assert.AreEqual(1, Entries(item));
        sameConnection = item.UniqueName!;
        item.SetMenu([MenuFlyoutItem("Open", () => { }), MenuFlyoutItem("Quit", () => { })]);
        Assert.AreEqual(sameConnection, item.UniqueName, "its entries change in place");
        Assert.AreEqual(2, Entries(item));
        Assert.HasCount(5, tray.Registrations, "registered again for each change of ItemIsMenu or of having a menu, and only for those");

        item.SetMenu([]);
        Assert.IsNull(HostMenu(item), "no entries is no menu");
        Assert.HasCount(6, tray.Registrations);
        Assert.IsTrue(item.IsShown);
        Assert.AreEqual(1, events.ShownChanges, "never reported as gone while it was registered again");

        // An icon created without a menu: the host holds none from the start.
        var plain = (StatusNotifierItem)platform.CreateTrayIcon(new Events(platform));
        plain.SetActivates(true);
        plain.SetImage(Picture(), new Size(64, 32));
        Assert.IsTrue(platform.Pump(() => plain.IsShown, 5000));
        Assert.IsNull(HostMenu(plain));
        Assert.AreEqual("/NO_DBUSMENU", tray.View(plain.UniqueName + "/StatusNotifierItem")!["Menu"]);
    }

    [TestMethod]
    public void TwoIconsAreTwoItemsAndRemovalTakesEachAway()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using StatusNotifierStandIn tray = new(bus.Address, host: true);
        LinuxPlatform platform = Open(x, bus.Address);
        try
        {
            (StatusNotifierItem first, Events firstEvents) = Shown(platform, tray);
            (StatusNotifierItem second, _) = Shown(platform, tray);
            (StatusNotifierItem third, _) = Shown(platform, tray);
            Assert.HasCount(3, tray.Items);
            Assert.AreNotEqual(first.UniqueName, second.UniqueName);
            string id = Platform.DesktopApplicationId.Value;
            Assert.AreEqual(id + "-2", GetAll(platform, tray, second.UniqueName!, "/StatusNotifierItem", ItemInterface)["Id"]);

            string firstName = first.UniqueName!;
            first.SetImage(null, default);
            Assert.IsTrue(platform.Pump(() => tray.Items.Length == 2, 5000), "no image: out of the tray");
            Assert.IsFalse(first.IsShown);
            Assert.AreEqual(1, firstEvents.ShownChanges, "removed by the application: not reported");
            first.SetImage(Picture(), new Size(64, 32));
            Assert.IsTrue(platform.Pump(() => first.IsShown && tray.Items.Length == 3, 5000), "back with the next image");
            Assert.AreNotEqual(firstName, first.UniqueName, "on a new connection");

            second.Dispose();
            Assert.IsTrue(platform.Pump(() => tray.Items.Length == 2, 5000), "disposed: out of the tray");
            second.SetImage(Picture(), new Size(64, 32));
            platform.Pump(() => false, 100);
            Assert.HasCount(2, tray.Items, "nothing after disposal");
            Assert.AreEqual(2, platform.TrayWatch.Count);
            Assert.AreEqual(2, platform.TrayIconsWithImage);
        }
        finally
        {
            platform.Dispose();
        }

        // The end of the application: every icon's connection closes, and the watcher drops them.
        long deadline = Environment.TickCount64 + 5000;
        while (tray.Items.Length > 0 && Environment.TickCount64 < deadline)
            Thread.Sleep(10);
        Assert.IsEmpty(tray.Items);
    }
}
