using System.Globalization;
using Fuju.Imaging;
using Fuju.Linux.DBus;
using Fuju.Platform;

namespace Fuju.Linux.Platform;

/// <summary>
/// System notifications on the session bus, for <see cref="IPlatformNotifications"/>: the desktop notification
/// service (<c>org.freedesktop.Notifications</c>, the Desktop Notifications Specification) outside a sandbox, and the
/// desktop portal's <c>org.freedesktop.portal.Notification</c> inside a Flatpak sandbox, where the portal is the way
/// an application is meant to notify and its identity comes from the sandbox.
/// </summary>
/// <remarks>
/// <para>
/// <b>Availability.</b> The first time it is asked, it calls the service's <c>GetCapabilities</c> (outside a sandbox)
/// or reads the portal interface's <c>version</c> (inside one), waiting at most <see cref="ProbeTimeout"/>
/// milliseconds; the bus starts a service that is installed but not running. An answer makes notifications available,
/// an error (no such service) makes them unavailable for the life of the process, and no answer in time leaves the
/// question for the next time. Without a session bus they are unavailable.
/// </para>
/// <para>
/// <b>The service.</b> <c>Notify</c> gets the application's name as the application name
/// (<see cref="DesktopApplicationId.Name"/>: the declared <c>FujuAppName</c>, else the executable's name), the title as
/// the summary, the body, a <c>default</c> action, which servers invoke when the user clicks the notification, the
/// <c>desktop-entry</c> hint with the application's identifier (<see cref="DesktopApplicationId"/>), from which servers
/// take the application's name and icon, and the server's default timeout. Its reply carries the server's id for the
/// notification; <c>ActionInvoked</c> with that id and <c>default</c> is an activation, <c>NotificationClosed</c>
/// forgets it, and <c>CloseNotification</c> withdraws it. A service that follows version 1.2 of the specification sends
/// <c>ActivationToken</c> for the notification just before <c>ActionInvoked</c>: the token is kept for that activation,
/// so that a window the application activates in it comes to the front (<see cref="LinuxPlatform.ActivationToken"/>).
/// </para>
/// <para>
/// <b>The portal.</b> <c>AddNotification</c> gets an id of the application's (<c>fuju&lt;n&gt;</c>), the title, the
/// body and <c>default</c> as the default action, which the portal reports through its <c>ActionInvoked</c> signal
/// because the name is not one of the application's exported actions; <c>RemoveNotification</c> withdraws it.
/// </para>
/// <para>
/// <b>Picture and buttons.</b> The service gets the picture as the <c>image-data</c> hint (straight-alpha RGBA) and a button
/// as an action whose key is its index (<c>0</c>, <c>1</c>, …) and whose label is its text; what it can show it says in its
/// capabilities. The portal gets the picture as the notification's <c>icon</c>, PNG bytes of a square image because it
/// refuses any other shape, and the buttons as <c>buttons</c> with the same keys.
/// </para>
/// <para>
/// <b>Text.</b> The title and the body are plain text. A service with the <c>body-markup</c> capability reads the body as
/// markup, so the characters markup uses are escaped for it.
/// </para>
/// <para>
/// <b>Refusal.</b> An error in reply to <c>Notify</c> or <c>AddNotification</c> means that nothing is shown: the
/// notification reports <see cref="INotificationEvents.OnNotShown"/> with the error's name and message.
/// </para>
/// </remarks>
internal sealed class DesktopNotifications
{
    /// <summary>How long the first notification waits for the service or the portal to answer.</summary>
    internal const int ProbeTimeout = 3000; // Ours: a protocol wait, long enough for a service the bus starts on demand.

    internal const string ServiceName = "org.freedesktop.Notifications";
    internal const string ServicePath = "/org/freedesktop/Notifications";
    internal const string ServiceInterface = "org.freedesktop.Notifications";
    internal const string PortalName = "org.freedesktop.portal.Desktop";
    internal const string PortalPath = "/org/freedesktop/portal/desktop";
    internal const string PortalInterface = "org.freedesktop.portal.Notification";

    /// <summary>The key of the action servers invoke when the notification itself is clicked.</summary>
    internal const string DefaultAction = "default";

    /// <summary>
    /// How many buttons a notification gets. Ours: neither the specification nor the portal has a limit, and three is what
    /// every desktop with buttons shows (GNOME Shell leaves out the rest).
    /// </summary>
    internal const int MaximumButtons = 3;

    /// <summary>
    /// The size a picture is fitted into. Ours: desktops show it at 48 to 96 pixels, twice that on displays with a high
    /// scale; the portal refuses more than 512.
    /// </summary>
    internal const int ImagePixels = 256;

    private readonly LinuxPlatform _platform;
    private readonly bool _sandboxed;
    private readonly Dictionary<uint, Notification> _byId = [];
    private readonly Dictionary<string, Notification> _byKey = new(StringComparer.Ordinal);
    private DBusConnection? _bus;
    private int _state; // 0 not settled, 1 available, 2 unavailable.
    private uint _next;

    public DesktopNotifications(LinuxPlatform platform, bool sandboxed)
    {
        _platform = platform;
        _sandboxed = sandboxed;
    }

    /// <summary>Whether the process runs in a Flatpak sandbox, which has <c>/.flatpak-info</c> at its root.</summary>
    internal static bool InFlatpak => File.Exists("/.flatpak-info");

    /// <summary>Whether notifications go through the portal.</summary>
    internal bool UsesPortal => _sandboxed;

    /// <summary>The notifications the service or the portal may still report, for tests.</summary>
    internal int Tracked => _byId.Count + _byKey.Count;

    /// <summary>Whether a notification can be shown: asks the service or the portal until one answers.</summary>
    public bool IsAvailable
    {
        get
        {
            if (_state == 0)
                Probe();
            return _state == 1 && _bus is { IsOpen: true };
        }
    }

    /// <summary>Whether the service or the portal shows pictures; known once <see cref="IsAvailable"/>.</summary>
    public bool ShowsImages { get; private set; }

    /// <summary>Whether the service or the portal shows buttons; known once <see cref="IsAvailable"/>.</summary>
    public bool HasButtons { get; private set; }

    /// <summary>Whether the service reads the body as markup.</summary>
    private bool ReadsMarkup { get; set; }

    /// <summary>Sends a notification; null where none can be shown.</summary>
    public IPlatformNotification? Show(NotificationRequest request, INotificationEvents events)
    {
        if (!IsAvailable)
            return null;
        var notification = new Notification(this, events);
        try
        {
            if (_sandboxed)
                notification.AddToPortal(request);
            else
                notification.Notify(request);
        }
        catch (IOException e)
        {
            events.OnNotShown("The session bus closed: " + e.Message);
            return null; // Nothing was shown.
        }

        return notification;
    }

    private void Probe()
    {
        DBusConnection? bus = _platform.SessionBus;
        if (bus is null)
        {
            _state = 2;
            return;
        }

        DBusMessage? reply;
        try
        {
            if (_sandboxed)
            {
                DBusWriter body = bus.Body();
                body.String(PortalInterface);
                body.String("version");
                reply = bus.CallAndWait(PortalName, PortalPath, "org.freedesktop.DBus.Properties", "Get", "ss", ProbeTimeout);
            }
            else
            {
                bus.Body();
                reply = bus.CallAndWait(ServiceName, ServicePath, ServiceInterface, "GetCapabilities", "", ProbeTimeout);
            }
        }
        catch (IOException)
        {
            _state = 2;
            return;
        }

        if (reply is null)
            return; // Not settled: the next notification asks again.
        if (reply.Type == DBusMessageType.Error)
        {
            _state = 2;
            return;
        }

        if (_sandboxed)
        {
            ShowsImages = true;
            HasButtons = true;
        }
        else
        {
            ReadCapabilities(reply);
        }

        _state = 1;
        _bus = bus;
        bus.OnSignal(OnSignal);
        bus.AddMatch(_sandboxed
            ? "type='signal',sender='" + PortalName + "',interface='" + PortalInterface + "',member='ActionInvoked'"
            : "type='signal',sender='" + ServiceName + "',interface='" + ServiceInterface + "',path='" + ServicePath + "'");
    }

    private void ReadCapabilities(DBusMessage reply)
    {
        if (reply.Signature != "as")
            return;
        DBusReader reader = reply.Reader();
        int end = reader.BeginArray(4);
        while (reader.Position < end)
        {
            switch (reader.String())
            {
                case "actions":
                    HasButtons = true;
                    break;
                case "icon-static" or "icon-multi" or "body-images":
                    ShowsImages = true;
                    break;
                case "body-markup":
                    ReadsMarkup = true;
                    break;
            }
        }
    }

    /// <summary>What the user chose, by an action's key: -1 the notification itself, a button's index, or null for neither.</summary>
    private static int? Answer(string action)
    {
        if (action == DefaultAction)
            return -1;
        return int.TryParse(action, NumberStyles.None, CultureInfo.InvariantCulture, out int button) ? button : null;
    }

    private uint _tokenFor; // The notification the last ActivationToken was for.
    private string? _token;

    private void OnSignal(DBusMessage signal)
    {
        if (_sandboxed)
        {
            if (signal.Interface != PortalInterface || signal.Member != "ActionInvoked" || !signal.Signature.StartsWith("ss", StringComparison.Ordinal))
                return;
            DBusReader reader = signal.Reader();
            string key = reader.String();
            string action = reader.String();
            if (Answer(action) is { } chosen && _byKey.Remove(key, out Notification? activated))
                _platform.Guard(_ => activated.Activate(chosen));
            return;
        }

        if (signal.Interface != ServiceInterface || signal.Path != ServicePath)
            return;
        if (signal.Member == "ActivationToken" && signal.Signature == "us")
        {
            DBusReader reader = signal.Reader();
            uint id = reader.UInt32();
            string token = reader.String();
            if (_byId.ContainsKey(id))
            {
                _tokenFor = id;
                _token = token;
            }
        }
        else if (signal.Member == "ActionInvoked" && signal.Signature == "us")
        {
            DBusReader reader = signal.Reader();
            uint id = reader.UInt32();
            string action = reader.String();
            string? token = _tokenFor == id ? _token : null;
            _token = null;
            if (Answer(action) is { } chosen && _byId.Remove(id, out Notification? activated))
                _platform.Guard(_ => _platform.RunWithActivationToken(token, () => activated.Activate(chosen)));
        }
        else if (signal.Member == "NotificationClosed" && signal.Signature == "uu")
        {
            DBusReader reader = signal.Reader();
            _byId.Remove(reader.UInt32());
        }
    }

    /// <summary>The body of <c>Notify</c>.</summary>
    internal static void WriteNotify(DBusWriter body, string applicationName, NotificationRequest request, bool markup, string desktopEntry)
    {
        body.String(applicationName);
        body.UInt32(0); // replaces_id: a new notification.
        body.String(""); // app_icon: the desktop entry's icon.
        body.String(request.Title);
        body.String(request.Body is not { } text ? "" : markup ? Escape(text) : text);
        var actions = body.BeginArray(4);
        body.String(DefaultAction);
        body.String(""); // The default action has no button, so no label.
        for (int i = 0; i < request.Buttons.Length; i++)
        {
            body.String(i.ToString(CultureInfo.InvariantCulture));
            body.String(request.Buttons[i].Text);
        }

        body.EndArray(actions);
        var hints = body.BeginArray(8);
        body.BeginStruct();
        body.String("desktop-entry");
        body.Variant("s");
        body.String(desktopEntry);
        if (request.Image is NotificationPicture { Pixels: { } pixels } picture)
        {
            body.BeginStruct();
            body.String("image-data");
            body.Variant("(iiibiiay)");
            body.BeginStruct();
            body.Int32(picture.Width);
            body.Int32(picture.Height);
            body.Int32(picture.Width * 4); // The row stride.
            body.Boolean(true); // Has alpha.
            body.Int32(8); // Bits per sample.
            body.Int32(4); // Channels.
            var data = body.BeginArray(1);
            body.Raw(pixels);
            body.EndArray(data);
        }

        body.EndArray(hints);
        body.Int32(-1); // expire_timeout: the server's default.
    }

    /// <summary>Plain text as the markup of a notification's body.</summary>
    internal static string Escape(string text) =>
        text.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal);

    /// <summary>The body of the portal's <c>AddNotification</c>.</summary>
    internal static void WriteAddNotification(DBusWriter body, string key, NotificationRequest request)
    {
        body.String(key);
        var entries = body.BeginArray(8);
        body.BeginStruct();
        body.String("title");
        body.Variant("s");
        body.String(request.Title);
        if (request.Body is { } text)
        {
            body.BeginStruct();
            body.String("body");
            body.Variant("s");
            body.String(text);
        }

        body.BeginStruct();
        body.String("default-action");
        body.Variant("s");
        body.String(DefaultAction);
        if (request.Image is NotificationPicture { Png: { } png })
        {
            body.BeginStruct();
            body.String("icon");
            body.Variant("(sv)");
            body.BeginStruct();
            body.String("bytes");
            body.Variant("ay");
            var data = body.BeginArray(1);
            body.Raw(png);
            body.EndArray(data);
        }

        if (request.Buttons.Length > 0)
        {
            body.BeginStruct();
            body.String("buttons");
            body.Variant("aa{sv}");
            var buttons = body.BeginArray(4);
            for (int i = 0; i < request.Buttons.Length; i++)
            {
                var button = body.BeginArray(8);
                body.BeginStruct();
                body.String("label");
                body.Variant("s");
                body.String(request.Buttons[i].Text);
                body.BeginStruct();
                body.String("action");
                body.Variant("s");
                body.String(i.ToString(CultureInfo.InvariantCulture));
                body.EndArray(button);
            }

            body.EndArray(buttons);
        }

        body.EndArray(entries);
    }

    private static string ApplicationName => DesktopApplicationId.Name;

    /// <summary>One notification, from the call that shows it until it is activated, closed or withdrawn.</summary>
    private sealed class Notification(DesktopNotifications owner, INotificationEvents events) : IPlatformNotification
    {
        private uint _id;
        private string? _key;
        private bool _done;

        public void Notify(NotificationRequest request)
        {
            DBusConnection bus = owner._bus!;
            WriteNotify(bus.Body(), ApplicationName, request, owner.ReadsMarkup, DesktopApplicationId.Value);
            bus.Call(ServiceName, ServicePath, ServiceInterface, "Notify", "susssasa{sv}i", OnNotified);
        }

        public void AddToPortal(NotificationRequest request)
        {
            DBusConnection bus = owner._bus!;
            _key = "fuju" + (++owner._next).ToString(CultureInfo.InvariantCulture);
            owner._byKey[_key] = this;
            WriteAddNotification(bus.Body(), _key, request);
            bus.Call(PortalName, PortalPath, PortalInterface, "AddNotification", "sa{sv}", OnAdded);
        }

        /// <summary>The portal's answer: an error means that nothing was shown.</summary>
        private void OnAdded(DBusMessage reply)
        {
            if (reply.Type != DBusMessageType.Error)
                return;
            owner._byKey.Remove(_key!);
            owner._platform.Guard(_ => Refuse(reply.ErrorText()));
        }

        /// <summary>The server's id for the notification, or an error, in which case nothing was shown.</summary>
        private void OnNotified(DBusMessage reply)
        {
            if (reply.Type == DBusMessageType.Error)
            {
                owner._platform.Guard(_ => Refuse(reply.ErrorText()));
                return;
            }

            if (reply.Type != DBusMessageType.MethodReturn || reply.Signature != "u")
                return;
            DBusReader reader = reply.Reader();
            _id = reader.UInt32();
            if (_done)
                Close(); // Withdrawn before the server answered.
            else
                owner._byId[_id] = this;
        }

        /// <summary>The user answered it: with a button, or with the notification itself (-1).</summary>
        public void Activate(int button)
        {
            if (_done)
                return;
            _done = true;
            if (button >= 0)
                events.OnButtonInvoked(button);
            else
                events.OnActivated();
        }

        /// <summary>The service refused it: reported once, unless it was withdrawn first. Also for tests.</summary>
        public void Refuse(string reason)
        {
            if (_done)
                return;
            _done = true;
            events.OnNotShown(reason);
        }

        public void Withdraw()
        {
            if (_done)
                return;
            _done = true;
            if (_key is not null)
            {
                owner._byKey.Remove(_key);
                if (owner._bus is { IsOpen: true } bus)
                {
                    bus.Body().String(_key);
                    bus.Call(PortalName, PortalPath, PortalInterface, "RemoveNotification", "s", null);
                }
            }
            else if (_id != 0)
            {
                owner._byId.Remove(_id);
                Close();
            }
        }

        private void Close()
        {
            if (owner._bus is not { IsOpen: true } bus)
                return;
            bus.Body().UInt32(_id);
            bus.Call(ServiceName, ServicePath, ServiceInterface, "CloseNotification", "u", null);
        }
    }
}

/// <summary>
/// A notification's picture as the service or the portal takes it: straight-alpha RGBA pixels, or, as an icon, a PNG of the
/// picture centred in a square.
/// </summary>
internal sealed class NotificationPicture
{
    public NotificationPicture(DecodedImage image, bool asIcon)
    {
        byte[] straight = ClipboardImage.Unpremultiply(image.Frames[0].Pixels);
        Width = image.Width;
        Height = image.Height;
        if (!asIcon)
        {
            Pixels = straight;
            return;
        }

        int side = Math.Max(Width, Height), left = (side - Width) / 2, top = (side - Height) / 2;
        byte[] square = new byte[side * side * 4];
        for (int y = 0; y < Height; y++)
            straight.AsSpan(y * Width * 4, Width * 4).CopyTo(square.AsSpan((((top + y) * side) + left) * 4));
        Width = Height = side;
        Png = ClipboardImage.EncodePng(side, side, square);
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>The pixels, for the service; null for an icon.</summary>
    public byte[]? Pixels { get; }

    /// <summary>The PNG, for the portal; null unless an icon.</summary>
    public byte[]? Png { get; }
}
