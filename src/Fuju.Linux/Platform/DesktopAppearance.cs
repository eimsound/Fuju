using Fuju.Linux.DBus;
using Fuju.Platform;

namespace Fuju.Linux.Platform;

/// <summary>
/// The user's appearance settings from the XDG desktop portal's <c>org.freedesktop.portal.Settings</c> interface,
/// which GNOME, KDE and the other desktops implement, inside a sandbox or not.
/// </summary>
/// <remarks>
/// <para>
/// Read once, with <c>ReadAll</c>, when first asked for, then followed through the <c>SettingChanged</c> signal:
/// <c>org.freedesktop.appearance</c> <c>color-scheme</c> (1 is dark), <c>contrast</c> (1 is high) and
/// <c>accent-color</c> (sRGB components in [0, 1]; outside that range, none); reduced motion from GNOME's
/// <c>org.gnome.desktop.interface</c> <c>enable-animations</c> (false) or KDE's <c>org.kde.kdeglobals.KDE</c>
/// <c>AnimationDurationFactor</c> (0), as their portal back ends expose them; the caret blink from GNOME's
/// <c>cursor-blink</c> and <c>cursor-blink-time</c> (<see cref="SystemAppearance.CaretBlinkMilliseconds"/>); the interface
/// font and text scale from GNOME's <c>font-name</c> and <c>text-scaling-factor</c> or KDE's general font (see the text
/// part).
/// </para>
/// <para>
/// Without a session bus or a portal the appearance is the default (light, no accent colour). The first read waits
/// at most <see cref="FirstReadTimeout"/> milliseconds for the portal, which D-Bus may still be starting; a later answer
/// is applied and reported as a change. High-contrast colours are not reported: the portal has none.
/// </para>
/// </remarks>
internal sealed partial class DesktopAppearance
{
    internal const int FirstReadTimeout = 500; // Ours: a start-up wait for the portal's first answer, not a design value.

    private const string PortalName = "org.freedesktop.portal.Desktop";
    private const string PortalPath = "/org/freedesktop/portal/desktop";
    private const string SettingsInterface = "org.freedesktop.portal.Settings";
    private const string AppearanceNamespace = "org.freedesktop.appearance";
    private const string GnomeNamespace = "org.gnome.desktop.interface";
    private const string KdeNamespace = "org.kde.kdeglobals.KDE";

    private readonly LinuxPlatform _platform;
    private bool _started;
    private Action? _changed;

    private bool _dark;
    private bool _highContrast;
    private Color? _accent;
    internal bool? Use24HourClock { get; private set; }

    private bool _gnomeNoAnimations;
    private bool _kdeNoAnimations;
    private bool _gnomeCursorBlink = true;  // org.gnome.desktop.interface cursor-blink, default true
    private int _gnomeCursorBlinkTime;      // cursor-blink-time: the whole cycle in ms (default 1200); 0 until read

    /// <param name="platform">The platform whose session bus is read and whose boundary guards the callback.</param>
    public DesktopAppearance(LinuxPlatform platform)
    {
        _platform = platform;
    }

    /// <summary>Why the portal could not be read, if it could not; for tests and diagnostics.</summary>
    public string? Problem { get; private set; }

    /// <summary>The settings now.</summary>
    public SystemAppearance Current
    {
        get
        {
            Start();
            return new SystemAppearance(_dark, _highContrast, _gnomeNoAnimations || _kdeNoAnimations, _accent)
            {
                CaretBlinkMilliseconds = !_gnomeCursorBlink ? 0 : _gnomeCursorBlinkTime > 0 ? _gnomeCursorBlinkTime / 2 : null,
                ScrollBars = ScrollBars,
                TouchSlop = DragThreshold ?? 0, // GTK and Qt Quick pan by touch after it too.
                TextScale = TextScale,
                InterfaceFontFamily = InterfaceFontFamily,
            };
        }
    }

    /// <summary>Sets (or, with null, clears) the callback for changes.</summary>
    public void Observe(Action? changed)
    {
        _changed = changed;
        Start();
    }

    private void Start()
    {
        if (_started)
            return;
        _started = true;
        DBusConnection? bus = _platform.SessionBus;
        if (bus is null)
        {
            Problem = _platform.SessionBusProblem;
            return;
        }
        bus.OnSignal(OnSignal);
        try
        {
            bus.AddMatch("type='signal',interface='" + SettingsInterface + "',member='SettingChanged',path='" + PortalPath + "'");
            DBusWriter body = bus.Body();
            var namespaces = body.BeginArray(4);
            body.String(AppearanceNamespace);
            body.String(GnomeNamespace);
            body.String(KdeNamespace);
            body.String(KdeGeneralNamespace);
            body.String(GnomeMouseNamespace);
            body.EndArray(namespaces);
            DBusMessage? reply = bus.CallAndWait(PortalName, PortalPath, SettingsInterface, "ReadAll", "as", LateReply, FirstReadTimeout);
            if (reply is null)
                Problem = "the portal did not answer within " + FirstReadTimeout + " ms";
            else
                ApplyReadAll(reply);
        }
        catch (Exception e) when (e is IOException or InvalidDataException)
        {
            Problem = e.Message;
        }
    }

    private void LateReply(DBusMessage reply)
    {
        if (ApplyReadAll(reply))
            Notify();
    }

    /// <summary>Applies a <c>ReadAll</c> reply, <c>a{sa{sv}}</c>; returns whether it was one.</summary>
    private bool ApplyReadAll(DBusMessage reply)
    {
        if (reply.Type != DBusMessageType.MethodReturn || reply.Signature != "a{sa{sv}}")
        {
            Problem = reply.Type == DBusMessageType.Error ? reply.ErrorText() : "unexpected reply " + reply.Signature;
            return false;
        }
        Problem = null;
        DBusReader reader = reply.Reader();
        int end = reader.BeginArray(8);
        while (reader.Position < end)
        {
            reader.BeginStruct();
            string ns = reader.String();
            int entries = reader.BeginArray(8);
            while (reader.Position < entries)
            {
                reader.BeginStruct();
                string key = reader.String();
                Apply(ns, key, ref reader);
            }
        }
        return true;
    }

    private void OnSignal(DBusMessage signal)
    {
        if (signal.Member != "SettingChanged" || signal.Interface != SettingsInterface || signal.Signature != "ssv")
            return;
        DBusReader reader = signal.Reader();
        string ns = reader.String();
        string key = reader.String();
        if (Apply(ns, key, ref reader))
            Notify();
    }

    /// <summary>Applies one setting whose variant the reader is at; returns whether it is one the platform follows.</summary>
    private bool Apply(string ns, string key, ref DBusReader reader)
    {
        string type = reader.Signature();
        // The portal's Read (version 1) wrapped values in a second variant; ReadAll and SettingChanged do not, but be lenient.
        if (type == "v")
            type = reader.Signature();
        switch (ns, key, type)
        {
            case (AppearanceNamespace, "color-scheme", "u"):
                _dark = reader.UInt32() == 1;
                return true;
            case (AppearanceNamespace, "contrast", "u"):
                _highContrast = reader.UInt32() == 1;
                return true;
            case (AppearanceNamespace, "accent-color", "(ddd)"):
            {
                reader.BeginStruct();
                double r = reader.Double(), g = reader.Double(), b = reader.Double();
                _accent = r is >= 0 and <= 1 && g is >= 0 and <= 1 && b is >= 0 and <= 1 ? new Color((float)r, (float)g, (float)b, 1) : null;
                return true;
            }
            case (GnomeNamespace, "clock-format", "s"):
                Use24HourClock = reader.String() switch { "24h" => true, "12h" => false, _ => null };
                return true;
            case (GnomeNamespace, "enable-animations", "b"):
                _gnomeNoAnimations = !reader.Boolean();
                return true;
            case (GnomeNamespace, OverlayScrollingKey, "b"):
                _gnomeOverlayScrolling = reader.Boolean();
                return true;
            case (GnomeNamespace, "cursor-blink", "b"):
                _gnomeCursorBlink = reader.Boolean();
                return true;
            case (GnomeNamespace, "cursor-blink-time", "i"):
                _gnomeCursorBlinkTime = reader.Int32();
                return true;
            case (KdeNamespace, "AnimationDurationFactor", "d"):
                _kdeNoAnimations = reader.Double() == 0;
                return true;
            default:
                if (ApplyText(ns, key, type, ref reader, out bool followed))
                    return followed;
                reader.Skip(type);
                return false;
        }
    }

    private void Notify()
    {
        Action? changed = _changed;
        if (changed is not null)
            _platform.Guard(_ => changed());
    }
}
