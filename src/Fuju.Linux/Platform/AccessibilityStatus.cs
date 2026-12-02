using Fuju.Linux.DBus;

namespace Fuju.Linux.Platform;

/// <summary>
/// Whether assistive technologies are enabled in the session, from AT-SPI's <c>org.a11y.Status.IsEnabled</c> on the
/// session bus, watched through the platform's own D-Bus client; it creates the windows' AccessKit adapters when it is.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why.</b> AccessKit's Unix adapter starts a thread of its own and opens its own connection to the session bus as
/// soon as the first one is created, and keeps both for the life of the process. An ordinary session, with no screen
/// reader, should pay neither, so the platform asks first and creates adapters only once AT-SPI says assistive
/// technologies are enabled.
/// </para>
/// <para>
/// <b>Which property.</b> <c>IsEnabled</c>, because it is the one AccessKit itself follows: its adapters register on
/// the accessibility bus only while it is true, so an adapter created on any other signal would only start the thread.
/// Since at-spi2-core 2.61 the bus launcher sets it while any assistive technology listens for AT-SPI events (a screen
/// reader, a magnifier, Accerciser), and the older <c>ScreenReaderEnabled</c> property no longer exists; before that, it
/// followed GNOME's <c>toolkit-accessibility</c> setting, which the desktops turn on with a screen reader.
/// </para>
/// <para>
/// <b>How.</b> Started by the first window that connects accessibility. It subscribes to the
/// <c>PropertiesChanged</c> signal of <c>/org/a11y/bus</c> and to changes of the owner of <c>org.a11y.Bus</c> (the
/// launcher), then asks the launcher for the property. Nothing waits: the answers come through the event loop. The
/// question is sent without auto-start, so a session whose launcher is not running does not get one started (desktops
/// start it with the session; assistive technologies start it themselves, and the platform then reads the property
/// when the name gets an owner). Without a session bus, or without a launcher, assistive technologies are not enabled.
/// </para>
/// <para>
/// <b>Turned off again.</b> Adapters are kept: AccessKit follows <c>IsEnabled</c> itself once it runs, leaves the
/// accessibility bus and deactivates the windows' trees (which then drop their elements), and comes back when it is
/// set again. Freeing them would not stop its thread or close its connection.
/// </para>
/// </remarks>
internal sealed class AccessibilityStatus
{
    private const string LauncherName = "org.a11y.Bus";
    private const string LauncherPath = "/org/a11y/bus";
    private const string StatusInterface = "org.a11y.Status";
    private const string EnabledProperty = "IsEnabled";
    private const string PropertiesInterface = "org.freedesktop.DBus.Properties";
    private const string BusName = "org.freedesktop.DBus";
    private const string BusPath = "/org/freedesktop/DBus";

    private readonly LinuxPlatform _platform;
    private LinuxAccessibility? _waiting; // The windows without an adapter, linked through NextWaiting: no list type for them.
    private readonly Action<DBusMessage> _onOwner;
    private readonly Action<DBusMessage> _onEnabled;
    private DBusConnection? _bus;
    private bool _started;
    private string? _owner;

    /// <param name="platform">The platform whose session bus is watched.</param>
    public AccessibilityStatus(LinuxPlatform platform)
    {
        _platform = platform;
        _onOwner = OnOwner;
        _onEnabled = OnEnabled;
    }

    /// <summary>Whether assistive technologies are enabled, as far as the launcher has said so far.</summary>
    public bool IsEnabled { get; private set; }

    /// <summary>Why the status cannot be watched, if it cannot; for tests and diagnostics.</summary>
    public string? Problem { get; private set; }

    /// <summary>How many times the launcher was asked for the property, for tests.</summary>
    public int Reads { get; private set; }

    /// <summary>Whether the initial session-bus check has finished (no launcher, or an answer arrived), for tests.</summary>
    public bool Answered { get; private set; }

    /// <summary>Adds a window, which gets its adapter now if assistive technologies are enabled, or when they are; starts watching.</summary>
    public void Add(LinuxAccessibility window)
    {
        Start();
        if (IsEnabled)
        {
            window.CreateAdapter();
            return;
        }
        window.NextWaiting = _waiting;
        _waiting = window;
    }

    /// <summary>Removes a closed window that is still waiting for its adapter.</summary>
    public void Remove(LinuxAccessibility window)
    {
        ref LinuxAccessibility? link = ref _waiting;
        while (link is not null)
        {
            if (link == window)
            {
                link = window.NextWaiting;
                window.NextWaiting = null;
                return;
            }
            link = ref link.NextWaiting;
        }
    }

    private void Start()
    {
        if (_started)
            return;
        _started = true;
        _bus = _platform.SessionBus;
        if (_bus is null)
        {
            Problem = _platform.SessionBusProblem;
            return;
        }
        _bus.OnSignal(OnSignal);
        try
        {
            // Subscribed before asking, so that no change between the answer and the subscription is missed.
            _bus.AddMatch("type='signal',sender='" + LauncherName + "',interface='" + PropertiesInterface
                + "',member='PropertiesChanged',path='" + LauncherPath + "',arg0='" + StatusInterface + "'");
            _bus.AddMatch("type='signal',sender='" + BusName + "',interface='" + BusName
                + "',member='NameOwnerChanged',arg0='" + LauncherName + "'");
            _bus.Body().String(LauncherName);
            _bus.Call(BusName, BusPath, BusName, "GetNameOwner", "s", _onOwner);
        }
        catch (IOException e)
        {
            Problem = e.Message;
        }
    }

    private void OnOwner(DBusMessage reply)
    {
        if (reply.Type != DBusMessageType.MethodReturn || reply.Signature != "s")
        {
            Answered = true;
            return; // NameHasOwner: no launcher yet; NameOwnerChanged reports one when it comes.
        }
        DBusReader reader = reply.Reader();
        SetOwner(reader.String());
    }

    private void SetOwner(string owner)
    {
        _owner = owner.Length == 0 ? null : owner;
        if (_owner is null)
        {
            Answered = true;
            Apply(false);
        }
        else
        {
            Read();
        }
    }

    private void Read()
    {
        if (_bus is not { IsOpen: true } bus || _owner is null)
            return;
        Reads++;
        DBusWriter body = bus.Body();
        body.String(StatusInterface);
        body.String(EnabledProperty);
        try
        {
            bus.Call(LauncherName, LauncherPath, PropertiesInterface, "Get", "ss", _onEnabled, autoStart: false);
        }
        catch (IOException e)
        {
            Problem = e.Message;
        }
    }

    private void OnEnabled(DBusMessage reply)
    {
        // An answer from a launcher that has since gone (or an error from the bus) says nothing about the current one.
        if (reply.Sender != _owner)
            return;
        Answered = true;
        if (reply.Type != DBusMessageType.MethodReturn || reply.Signature != "v")
        {
            Problem = reply.Type == DBusMessageType.Error ? reply.ErrorText() : "unexpected reply " + reply.Signature;
            Apply(false);
            return;
        }
        DBusReader reader = reply.Reader();
        if (reader.Signature() == "b")
            Apply(reader.Boolean());
    }

    private void OnSignal(DBusMessage signal)
    {
        if (signal.Member == "NameOwnerChanged" && signal.Interface == BusName && signal.Signature == "sss")
        {
            DBusReader reader = signal.Reader();
            if (reader.String() != LauncherName)
                return;
            reader.String();
            SetOwner(reader.String());
            return;
        }
        if (signal.Member != "PropertiesChanged" || signal.Interface != PropertiesInterface || signal.Path != LauncherPath
            || signal.Signature != "sa{sv}as" || (_owner is not null && signal.Sender != _owner))
            return;
        DBusReader body = signal.Reader();
        if (body.String() != StatusInterface)
            return;
        int changed = body.BeginArray(8);
        while (body.Position < changed)
        {
            body.BeginStruct();
            string name = body.String();
            string type = body.Signature();
            if (name == EnabledProperty && type == "b")
                Apply(body.Boolean());
            else
                body.Skip(type);
        }
        int invalidated = body.BeginArray(4);
        while (body.Position < invalidated)
        {
            if (body.String() == EnabledProperty)
                Read();
        }
    }

    private void Apply(bool enabled)
    {
        if (enabled == IsEnabled)
            return;
        IsEnabled = enabled;
        if (!enabled)
            return; // AccessKit follows the property itself once it runs; see the remarks.
        // Every waiting window gets its adapter; the list is taken first, so nothing it does can change the walk.
        LinuxAccessibility? window = _waiting;
        _waiting = null;
        while (window is not null)
        {
            LinuxAccessibility? next = window.NextWaiting;
            window.NextWaiting = null;
            window.CreateAdapter();
            window = next;
        }
    }
}
