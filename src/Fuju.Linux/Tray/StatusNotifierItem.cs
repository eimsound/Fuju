using Fuju.Imaging;
using Fuju.Linux.DBus;
using Fuju.Linux.Platform;
using Fuju.Platform;

namespace Fuju.Linux.Tray;

/// <summary>
/// A tray icon (<see cref="IPlatformTrayIcon"/>): a StatusNotifierItem (<c>org.kde.StatusNotifierItem</c>) with its
/// menu (<see cref="DBusMenu"/>), served on a session-bus connection of its own.
/// </summary>
/// <remarks>
/// <para>
/// <b>A connection of its own.</b> While the icon has an image it has its own connection to the session bus, serving
/// the item at <c>/StatusNotifierItem</c> and the menu at <c>/MenuBar</c>, and registers with the watcher by that
/// path, which the watcher takes as being under the connection's unique name. It owns no well-known name: a Flatpak
/// sandbox refuses one by default, and names built from process ids collide between sandboxes. Watchers remove an
/// item when its connection's name goes, and the protocol has no other way to remove one, so the icon closes its
/// connection to leave the tray (an image of <see langword="null"/>, <see cref="Dispose"/>) and opens a new one when it
/// gets an image again. Several icons are several connections, which also keeps their paths the conventional ones.
/// </para>
/// <para>
/// <b>Properties.</b> <c>Id</c> is the application's identifier (<see cref="DesktopApplicationId"/>), followed by
/// <c>-2</c>, <c>-3</c>… for the second and later icons of the process, so that a panel remembers each one's placement;
/// <c>Title</c> is the application's name (<see cref="DesktopApplicationId.Name"/>: the declared <c>FujuAppName</c>,
/// else the executable's name); <c>Category</c> <c>ApplicationStatus</c>, <c>Status</c> <c>Active</c>. <c>IconName</c>
/// is empty, because several hosts prefer an icon name they can resolve in the icon theme over the pixmaps and would
/// show a generic icon. <c>IconPixmap</c> has the image at each of <see cref="PixmapSizes"/> up to its own size, fitted
/// and centred in a square, as 32-bit ARGB in network byte order with straight alpha, as the specification says; hosts
/// pick the size nearest to the one they draw. <c>ToolTip</c> has the text as its title. <c>ItemIsMenu</c> is true for
/// an icon with a menu and no action, which tells hosts that a click opens the menu. Changes of the image and the
/// tooltip are announced with <c>NewIcon</c> and <c>NewToolTip</c>, after which hosts read the item's properties again.
/// The icon's title (<see cref="TrayIcon.Title"/>) is <c>XAyatanaLabel</c>, the label of Ayatana's indicators, which
/// GNOME's AppIndicator extension shows beside the image, with an empty <c>XAyatanaLabelGuide</c> (no width to
/// reserve); a change is announced with <c>XAyatanaNewLabel</c>, which carries the label and the guide. <c>Title</c>
/// stays the application's name, which hosts list the item by.
/// </para>
/// <para>
/// <b>Menu and <c>ItemIsMenu</c>.</b> Some hosts read these two only when an item appears: waybar maps each signal to
/// the properties it re-reads, and no signal of the specification maps to them (<c>NewMenu</c> is not handled at all),
/// and it builds the menu once, from the first <c>Menu</c> path it reads, opening it (empty or not) on a secondary
/// click. So whether the icon has a menu is, like <c>ItemIsMenu</c>, fixed for as long as an item is registered.
/// <c>Menu</c> is <c>/MenuBar</c>, where the menu is served, while the icon has at least one entry, and
/// <c>/NO_DBUSMENU</c> otherwise, with nothing served at <c>/MenuBar</c>: the path Qt's tray icons give for no menu.
/// The entries of a menu that stays a menu change through <c>LayoutUpdated</c> on the same connection. A change of
/// whether there is a menu or of <c>ItemIsMenu</c> while the icon is on the bus (a menu given or taken, an action set
/// or removed) registers the item again on a new connection, the one thing every host reads in full; the icon still
/// counts as shown meanwhile. An application that sets its icon's action and menu before the image has loaded never
/// causes it.
/// </para>
/// <para>
/// <b>Methods.</b> <c>Activate</c> reports an activation; hosts that hand over an activation token call
/// <c>ProvideXdgActivationToken</c> first, and the token is kept for that activation or the next menu choice, so
/// that a window activated by the action comes forward on Wayland (<see cref="LinuxPlatform.ActivationToken"/>).
/// <c>SecondaryActivate</c> (a middle click) and <c>Scroll</c> are answered and do nothing. <c>ContextMenu</c>, which
/// hosts call to have the application draw its own menu, is not served and gets <c>UnknownMethod</c>: the menu is
/// <c>/MenuBar</c>, which hosts draw themselves.
/// </para>
/// <para>
/// <b>Shown.</b> The icon is shown while it has an image, the current watcher has accepted its registration and a
/// host is registered (<see cref="StatusNotifierWatch"/>). When that stops being so by the session's doing (the panel
/// or the watcher went), it still counts as shown for <see cref="LinuxPlatform.TrayIconGraceMilliseconds"/>, and
/// stops only if it is not shown again by then: a panel that restarts registers again within that time, and an
/// application kept running by its icon (<see cref="TrayIcon.KeepsApplicationRunning"/>) is not ended for it.
/// </para>
/// </remarks>
internal sealed class StatusNotifierItem : DBusObject, IPlatformTrayIcon
{
    internal const string ItemPath = "/StatusNotifierItem";
    internal const string MenuPath = "/MenuBar";
    internal const string NoMenuPath = "/NO_DBUSMENU"; // What Qt's tray icons give for no menu.
    internal const string ItemInterface = "org.kde.StatusNotifierItem";

    /// <summary>The sizes of the pixmaps, in pixels.</summary>
    /// <remarks>
    /// Source: the sizes the hosts draw at: 16 and 22 (KDE Plasma's and LXQt's panels, waybar's default), 24 (Xfce's and
    /// MATE's defaults, the GNOME extension), 32; 48 and 64 for the same at a scale of 2 to 3 on high-density panels.
    /// </remarks>
    internal static ReadOnlySpan<byte> PixmapSizes => [16, 22, 24, 32, 48, 64];

    private static readonly string[] s_propertyNames =
    [
        "Category", "Id", "Title", "Status", "WindowId", "IconThemePath", "IconName", "IconPixmap", "OverlayIconName",
        "OverlayIconPixmap", "AttentionIconName", "AttentionIconPixmap", "AttentionMovieName", "ToolTip", "ItemIsMenu", "Menu",
        "XAyatanaLabel", "XAyatanaLabelGuide",
    ];

    private readonly StatusNotifierWatch _watch;
    private readonly LinuxPlatform _platform;
    private readonly ITrayIconEvents _events;
    private readonly int _index;
    private readonly DBusMenu _menu;
    private readonly Action<DBusMessage> _onRegistered;
    private DBusConnection? _bus;
    private Pixmap[]? _pixmaps;
    private string? _toolTip;
    private string? _label;
    private string? _registeredWith; // The watcher that accepted the registration.
    private string? _token;
    private TimerSource? _grace;
    private bool _activates;
    private bool _shown;
    private bool _disposed;

    internal StatusNotifierItem(StatusNotifierWatch watch, ITrayIconEvents events, int index)
    {
        _watch = watch;
        _platform = watch.Platform;
        _events = events;
        _index = index;
        _menu = new DBusMenu(this);
        _onRegistered = OnRegistered;
    }

    /// <inheritdoc/>
    public bool IsShown => _shown;

    /// <summary>The unique name of the icon's connection while it has one; for tests.</summary>
    internal string? UniqueName => _bus is { IsOpen: true } bus ? bus.UniqueName : null;

    /// <summary>The menu, for tests.</summary>
    internal DBusMenu Menu => _menu;

    /// <summary>The icon's connection while it has an image, for its menu.</summary>
    internal DBusConnection? Bus => _bus is { IsOpen: true } bus ? bus : null;

    internal LinuxPlatform Platform => _platform;

    internal ITrayIconEvents Events => _events;

    /// <summary>The item's <c>Id</c>.</summary>
    internal string Id => _index == 1 ? DesktopApplicationId.Value : DesktopApplicationId.Value + "-" + _index.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private bool ItemIsMenu => _menu.HasEntries && !_activates;

    /// <inheritdoc/>
    public void SetImage(DecodedImage? image, Size size)
    {
        if (_disposed)
            return;
        if (image is null)
        {
            if (_pixmaps is not null)
                _platform.TrayIconsWithImage--;
            _pixmaps = null;
            Close();
            _grace?.Stop();
            _shown = false; // Removed by the application, which knows: not reported.
            return;
        }
        if (_pixmaps is null)
            _platform.TrayIconsWithImage++;
        _pixmaps = Pixmaps(image);
        if (Bus is null)
            Open();
        else
            Announce("NewIcon");
    }

    /// <inheritdoc/>
    public void SetToolTip(string? text)
    {
        if (_disposed)
            return;
        _toolTip = string.IsNullOrEmpty(text) ? null : text;
        Announce("NewToolTip");
    }

    /// <inheritdoc/>
    public void SetTitle(string? text)
    {
        if (_disposed)
            return;
        _label = string.IsNullOrEmpty(text) ? null : text;
        if (Bus is not { } bus)
            return;
        try
        {
            DBusWriter body = bus.Body();
            body.String(_label ?? "");
            body.String(""); // The guide.
            bus.Emit(ItemPath, ItemInterface, "XAyatanaNewLabel", "ss");
        }
        catch (IOException)
        {
        }
    }

    /// <inheritdoc/>
    public void SetMenu(MenuEntry[]? items)
    {
        if (_disposed)
            return;
        bool hadMenu = _menu.HasEntries, wasMenu = ItemIsMenu;
        bool hasMenu = items is { Length: > 0 };
        _menu.SetEntries(items, announce: hadMenu && hasMenu);
        if (hadMenu != hasMenu || wasMenu != ItemIsMenu)
            Renew();
    }

    /// <inheritdoc/>
    public void SetMenuDirection(LayoutDirection direction)
    {
        if (!_disposed)
            _menu.SetDirection(direction == LayoutDirection.RightToLeft);
    }

    /// <inheritdoc/>
    /// <remarks>StatusNotifierItems have no template images: the image is shown as it is.</remarks>
    public void SetTemplate(bool template)
    {
    }

    /// <inheritdoc/>
    public void SetActivates(bool activates)
    {
        if (_disposed || _activates == activates)
            return;
        bool wasMenu = ItemIsMenu;
        _activates = activates;
        if (wasMenu != ItemIsMenu)
            Renew();
    }

    /// <summary>Removes the icon from the session: its connection closes, and the watcher drops it.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_pixmaps is not null)
            _platform.TrayIconsWithImage--;
        _pixmaps = null;
        Close();
        _grace?.Dispose();
        _grace = null;
        _shown = false;
        _watch.Remove(this);
    }

    /// <summary>The watcher appeared, went or was replaced: register with the new one.</summary>
    internal void OnWatcherChanged()
    {
        _registeredWith = null;
        Register();
        Update();
    }

    /// <summary>Works out whether the icon is shown and reports a change, after the grace for a loss the session caused.</summary>
    internal void Update()
    {
        if (ShownNow)
        {
            _grace?.Stop();
            SetShown(true);
            return;
        }
        if (!_shown || _grace is { IsRunning: true })
            return;
        (_grace ??= new TimerSource(_platform.Loop, _ => OnGraceElapsed())).Start(_platform.TrayIconGraceMilliseconds, 0);
    }

    /// <summary>The activation token a host handed over for the activation it is about to ask for, taken once.</summary>
    internal string? TakeToken()
    {
        string? token = _token;
        _token = null;
        return token;
    }

    private bool ShownNow => !_disposed && _pixmaps is not null && Bus is not null && _registeredWith is not null
        && _registeredWith == _watch.Owner && _watch.HostRegistered;

    private void OnGraceElapsed()
    {
        if (!ShownNow)
            SetShown(false);
    }

    private void SetShown(bool shown)
    {
        if (_shown == shown)
            return;
        _shown = shown;
        _platform.Guard(_ => _events.OnShownChanged());
    }

    private void Open()
    {
        if (!_watch.HasBus)
            return;
        _bus = _platform.OpenSessionBusConnection();
        if (_bus is null)
            return;
        _bus.Export(ItemPath, this);
        if (_menu.HasEntries)
            _bus.Export(MenuPath, _menu); // Fixed for the connection: see the remarks.
        _bus.Disconnected = OnDisconnected;
        Register();
    }

    private void Close()
    {
        if (_bus is null)
            return;
        DBusConnection bus = _bus;
        _bus = null;
        _registeredWith = null;
        _token = null;
        _platform.CloseSessionBusConnection(bus);
    }

    /// <summary>
    /// Registers the item again on a new connection, so that every host reads all its properties: how a change of
    /// <c>ItemIsMenu</c> reaches the hosts that read it only when an item appears (see the remarks).
    /// </summary>
    private void Renew()
    {
        if (Bus is null)
            return;
        Close();
        Open();
    }

    /// <summary>The connection closed by itself (the bus went): the icon is no longer in any tray.</summary>
    private void OnDisconnected()
    {
        Close();
        Update();
    }

    private void Register()
    {
        if (Bus is not { } bus || _watch.Owner is not { } watcher)
            return;
        try
        {
            bus.Body().String(ItemPath);
            bus.Call(watcher, StatusNotifierWatch.WatcherPath, StatusNotifierWatch.WatcherInterface, "RegisterStatusNotifierItem", "s", _onRegistered);
        }
        catch (IOException)
        {
            // The connection has closed, and Disconnected has said so.
        }
    }

    private void OnRegistered(DBusMessage reply)
    {
        if (reply.Sender != _watch.Owner || Bus is null)
            return; // From a watcher that has since gone, or for a connection since closed.
        _registeredWith = reply.Type == DBusMessageType.MethodReturn ? reply.Sender : null;
        Update();
    }

    /// <summary>Emits a signal of the item that has no arguments, if it is on the bus.</summary>
    private void Announce(string member)
    {
        if (Bus is not { } bus)
            return;
        try
        {
            bus.Body();
            bus.Emit(ItemPath, ItemInterface, member, "");
        }
        catch (IOException)
        {
        }
    }

    // ---- The item on the bus ----

    protected override string IntrospectionData =>
        """
         <interface name="org.kde.StatusNotifierItem">
          <property name="Category" type="s" access="read"/>
          <property name="Id" type="s" access="read"/>
          <property name="Title" type="s" access="read"/>
          <property name="Status" type="s" access="read"/>
          <property name="WindowId" type="i" access="read"/>
          <property name="IconThemePath" type="s" access="read"/>
          <property name="IconName" type="s" access="read"/>
          <property name="IconPixmap" type="a(iiay)" access="read"/>
          <property name="OverlayIconName" type="s" access="read"/>
          <property name="OverlayIconPixmap" type="a(iiay)" access="read"/>
          <property name="AttentionIconName" type="s" access="read"/>
          <property name="AttentionIconPixmap" type="a(iiay)" access="read"/>
          <property name="AttentionMovieName" type="s" access="read"/>
          <property name="ToolTip" type="(sa(iiay)ss)" access="read"/>
          <property name="ItemIsMenu" type="b" access="read"/>
          <property name="Menu" type="o" access="read"/>
          <property name="XAyatanaLabel" type="s" access="read"/>
          <property name="XAyatanaLabelGuide" type="s" access="read"/>
          <method name="ProvideXdgActivationToken"><arg name="token" type="s" direction="in"/></method>
          <method name="Activate"><arg name="x" type="i" direction="in"/><arg name="y" type="i" direction="in"/></method>
          <method name="SecondaryActivate"><arg name="x" type="i" direction="in"/><arg name="y" type="i" direction="in"/></method>
          <method name="Scroll"><arg name="delta" type="i" direction="in"/><arg name="orientation" type="s" direction="in"/></method>
          <signal name="NewTitle"/>
          <signal name="NewIcon"/>
          <signal name="NewAttentionIcon"/>
          <signal name="NewOverlayIcon"/>
          <signal name="NewMenu"/>
          <signal name="NewToolTip"/>
          <signal name="NewStatus"><arg name="status" type="s"/></signal>
          <signal name="XAyatanaNewLabel"><arg name="label" type="s"/><arg name="guide" type="s"/></signal>
         </interface>

        """;

    protected override bool HasInterface(string iface) => iface == ItemInterface;

    protected override string[] PropertyNames(string iface) => s_propertyNames;

    protected override void WriteProperty(DBusWriter body, string iface, string name)
    {
        switch (name)
        {
            case "Category":
                StringValue(body, "ApplicationStatus");
                break;
            case "Id":
                StringValue(body, Id);
                break;
            case "Title":
                StringValue(body, DesktopApplicationId.Name);
                break;
            case "Status":
                StringValue(body, "Active");
                break;
            case "WindowId":
                body.Variant("i");
                body.Int32(0);
                break;
            case "IconPixmap":
                body.Variant("a(iiay)");
                WritePixmaps(body, _pixmaps);
                break;
            case "OverlayIconPixmap" or "AttentionIconPixmap":
                body.Variant("a(iiay)");
                WritePixmaps(body, null);
                break;
            case "ToolTip":
                body.Variant("(sa(iiay)ss)");
                body.BeginStruct();
                body.String(""); // No icon name: hosts show the item's icon.
                WritePixmaps(body, null);
                body.String(_toolTip ?? "");
                body.String("");
                break;
            case "ItemIsMenu":
                body.Variant("b");
                body.Boolean(ItemIsMenu);
                break;
            case "XAyatanaLabel":
                StringValue(body, _label ?? "");
                break;
            case "XAyatanaLabelGuide":
                StringValue(body, "");
                break;
            case "Menu":
                body.Variant("o");
                body.String(_menu.HasEntries ? MenuPath : NoMenuPath);
                break;
            default: // The icon names and theme path: empty, so that hosts use the pixmaps.
                StringValue(body, "");
                break;
        }
    }

    protected override bool Call(DBusConnection bus, DBusMessage call)
    {
        if (call.Interface is not (null or ItemInterface))
            return false;
        switch (call.Member)
        {
            case "Activate":
                if (Expect(bus, call, "ii"))
                {
                    bus.Body();
                    bus.Reply(call, "");
                    string? token = TakeToken();
                    if (!_disposed)
                        _platform.Guard(p => p.RunWithActivationToken(token, _events.OnActivated));
                }
                return true;
            case "SecondaryActivate":
                if (Expect(bus, call, "ii"))
                {
                    bus.Body();
                    bus.Reply(call, "");
                    _token = null; // A token handed over for it is not kept for a later activation.
                }
                return true;
            case "Scroll":
                if (Expect(bus, call, "is"))
                {
                    bus.Body();
                    bus.Reply(call, "");
                }
                return true;
            case "ProvideXdgActivationToken":
                if (Expect(bus, call, "s"))
                {
                    DBusReader reader = call.Reader();
                    _token = reader.String();
                    bus.Body();
                    bus.Reply(call, "");
                }
                return true;
            default:
                return false; // ContextMenu among them: see the remarks.
        }
    }

    private static void StringValue(DBusWriter body, string value)
    {
        body.Variant("s");
        body.String(value);
    }

    private static void WritePixmaps(DBusWriter body, Pixmap[]? pixmaps)
    {
        var array = body.BeginArray(8);
        if (pixmaps is not null)
        {
            foreach (Pixmap pixmap in pixmaps)
            {
                body.BeginStruct();
                body.Int32(pixmap.Size);
                body.Int32(pixmap.Size);
                var bytes = body.BeginArray(1);
                body.Raw(pixmap.Argb);
                body.EndArray(bytes);
            }
        }
        body.EndArray(array);
    }

    /// <summary>The image's first frame at each of <see cref="PixmapSizes"/> up to its own size (or at its own size if it is smaller than all).</summary>
    internal static Pixmap[] Pixmaps(DecodedImage image)
    {
        byte[] pixels = image.Frames[0].Pixels;
        int width = image.Width, height = image.Height, largest = Math.Max(width, height);
        List<Pixmap> pixmaps = [];
        foreach (byte size in PixmapSizes)
        {
            if (size <= largest)
                pixmaps.Add(Square(pixels, width, height, size));
        }
        if (pixmaps.Count == 0)
            pixmaps.Add(Square(pixels, width, height, largest));
        return [.. pixmaps];
    }

    /// <summary>
    /// The image fitted into a square of <paramref name="size"/> and centred, as straight-alpha ARGB in network byte
    /// order (A, R, G, B per pixel); <paramref name="size"/> is at most the image's larger side.
    /// </summary>
    private static Pixmap Square(byte[] premultiplied, int width, int height, int size)
    {
        float fit = Math.Min((float)size / width, (float)size / height);
        int fitWidth = Math.Clamp((int)MathF.Round(width * fit), 1, width), fitHeight = Math.Clamp((int)MathF.Round(height * fit), 1, height);
        byte[] pixels = fitWidth == width && fitHeight == height ? premultiplied : ImagePixels.Downsample(premultiplied, width, height, fitWidth, fitHeight);
        byte[] argb = new byte[size * size * 4];
        int left = (size - fitWidth) / 2, top = (size - fitHeight) / 2;
        for (int y = 0; y < fitHeight; y++)
        {
            for (int x = 0; x < fitWidth; x++)
            {
                int from = ((y * fitWidth) + x) * 4;
                int alpha = pixels[from + 3];
                if (alpha == 0)
                    continue;
                int to = (((top + y) * size) + left + x) * 4;
                argb[to] = (byte)alpha;
                argb[to + 1] = Straight(pixels[from], alpha);
                argb[to + 2] = Straight(pixels[from + 1], alpha);
                argb[to + 3] = Straight(pixels[from + 2], alpha);
            }
        }
        return new Pixmap(size, argb);
    }

    private static byte Straight(byte premultiplied, int alpha) =>
        alpha >= 255 ? premultiplied : (byte)Math.Min(255, ((premultiplied * 255) + (alpha / 2)) / alpha);

    /// <summary>One square pixmap: its side and its ARGB bytes.</summary>
    internal sealed class Pixmap(int size, byte[] argb)
    {
        public int Size { get; } = size;

        public byte[] Argb { get; } = argb;
    }
}
