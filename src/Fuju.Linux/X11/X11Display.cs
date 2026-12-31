using System.Runtime.InteropServices;
using System.Text;
using Fuju.Linux.Interop;
using Fuju.Linux.Platform;
using Fuju.Linux.X11.Interop;
using Fuju.Linux.Xkb;
using Fuju.Platform;
using Fuju.Wgpu;
using Fuju.Wgpu.Interop;

namespace Fuju.Linux.X11;

/// <summary>
/// The connection to an X server: Xlib opens it (wgpu's GL back end needs the Xlib display), XCB owns the event queue
/// and makes every request. Holds the atoms, the extensions (XInput 2, XKB, Present, XSync), the keyboard, the
/// scale, the clipboard and the windows.
/// </summary>
/// <remarks>
/// <para>
/// <b>Scale.</b> X11 has one scale for the whole screen, set by the desktop: <c>Xft/DPI</c> from the XSETTINGS
/// manager (GNOME's, Xfce's and KDE's settings daemons), else <c>Xft.dpi</c> from the RESOURCE_MANAGER resources (what
/// <c>xrdb</c> sets, and what every desktop also writes), else 96; the scale is the DPI divided by 96. Both are watched
/// and a change rescales every window (its size in device pixels stays, its logical size changes). RandR is not used:
/// the physical size it reports per monitor is often wrong (projectors, TVs, panels without EDID), and GTK, Qt and
/// Chromium all follow the desktop's DPI setting on X11 rather than computing one per monitor.
/// </para>
/// <para>
/// <b>Reading events.</b> Before blocking, the events XCB has already read (while waiting for a reply) are dispatched
/// and requests are flushed; after <c>poll</c>, everything readable is. wgpu's Vulkan and GL drivers use the same
/// connection for their own Present events through XCB's special event queues, which this loop does not see.
/// </para>
/// </remarks>
internal sealed unsafe partial class X11Display : DisplayBackend
{
    /// <summary>Logical pixels per wheel notch, as on Wayland.</summary>
    internal const float PixelsPerNotch = 48;

    private readonly nint _xlib;
    private readonly nint _connection;
    private readonly int _screenNumber;
    private readonly XcbScreen* _screen;
    private readonly Dictionary<uint, X11Window> _windows = [];
    private readonly List<ScrollValuator> _scrollValuators = [];
    private readonly List<ushort> _touchpads = []; // The devices whose scrolling is two fingers on a touchpad.
    private readonly List<(uint Id, X11Window Window, Point Position)> _touches = []; // The fingers down.
    private X11Window? _scrollGestureWindow; // The window a touchpad's fingers are scrolling, between the first step and the stop.
    private readonly uint[] _cursors = new uint[(int)CursorShape.Hidden + 1];
    private WgpuContext? _gpu;
    private XkbKeyboard? _keyboard;
    private int _keyboardDevice = -1;
    private X11Clipboard? _clipboard;
    private uint _cursorFont;
    private uint _xsettingsOwner;
    private bool _devicesDirty = true;
    private bool _disposed;
    private bool _errorReported;

    /// <summary>A scroll valuator of a device, from XIQueryDevice.</summary>
    private struct ScrollValuator
    {
        public ushort Device;
        public ushort Number;
        public bool Vertical;
        public double Increment;
        public double Last;
        public bool HasLast;
    }

    private X11Display(LinuxPlatform platform, nint xlib, nint connection, int screenNumber, XcbScreen* screen)
        : base(platform)
    {
        _xlib = xlib;
        _connection = connection;
        _screenNumber = screenNumber;
        _screen = screen;
        Atoms = new X11Atoms(connection, screenNumber);
    }

    /// <summary>Connects to the X server named <paramref name="name"/>, or by <c>DISPLAY</c> when it is null.</summary>
    public static DisplayBackend? Connect(LinuxPlatform platform, string? name, out string? error)
    {
        error = Xcb.Load();
        if (error is not null)
            return null;
        Xcb.XInitThreads();
        nint xlib;
        if (name is null)
        {
            xlib = Xcb.XOpenDisplay(null);
        }
        else
        {
            fixed (byte* utf8 = Utf8Z(name))
                xlib = Xcb.XOpenDisplay(utf8);
        }
        if (xlib == 0)
        {
            error = "XOpenDisplay failed (" + (name ?? "DISPLAY=" + (Environment.GetEnvironmentVariable("DISPLAY") ?? "unset")) + ")";
            return null;
        }
        nint connection = Xcb.XGetXCBConnection(xlib);
        Xcb.XSetEventQueueOwner(xlib, Xcb.XcbOwnsEventQueue);
        int screenNumber = Xcb.XDefaultScreen(xlib);
        XcbScreenIterator screens = Xcb.SetupRootsIterator(Xcb.GetSetup(connection));
        for (int i = 0; i < screenNumber && screens.Rem > 0; i++)
            Xcb.ScreenNext(&screens);

        X11Display display = new(platform, xlib, connection, screenNumber, screens.Data) { DisplayName = name ?? Environment.GetEnvironmentVariable("DISPLAY") };
        try
        {
            error = display.Initialize();
        }
        catch (Exception e)
        {
            error = e.Message;
        }
        if (error is not null)
        {
            display.Dispose();
            return null;
        }
        return display;
    }

    public override LinuxBackend Kind => LinuxBackend.X11;

    public override int Fd => Xcb.GetFileDescriptor(_connection);

    public override IClipboard? Clipboard => _clipboard;

    /// <summary>The XCB connection.</summary>
    public nint Connection => _connection;

    /// <summary>The Xlib display that opened it.</summary>
    public nint Xlib => _xlib;

    /// <summary>The root window of the default screen.</summary>
    public uint Root => _screen->Root;

    /// <summary>The atoms the platform uses.</summary>
    public X11Atoms Atoms { get; }

    /// <summary>The XInput 2 major opcode.</summary>
    public byte XiOpcode { get; private set; }

    /// <summary>The XKB extension's first event code.</summary>
    public byte XkbFirstEvent { get; private set; }

    /// <summary>The Present major opcode, or zero without Present.</summary>
    public byte PresentOpcode { get; private set; }

    /// <summary>Whether XSync is available for <c>_NET_WM_SYNC_REQUEST</c>.</summary>
    public bool HasSync { get; private set; }

    /// <summary>Whether a window manager runs (one that announces itself through _NET_SUPPORTING_WM_CHECK).</summary>
    public bool HasWindowManager { get; private set; }

    /// <summary>The screen's scale: the desktop's DPI over 96.</summary>
    public float Scale { get; private set; } = 1;

    /// <summary>The keyboard, when libxkbcommon(-x11) and the XKB extension are there.</summary>
    public XkbKeyboard? Keyboard => _keyboard;

    /// <summary>The time of the last input event, which selection requests carry.</summary>
    public uint LastInputTime { get; internal set; }

    /// <summary>The open windows.</summary>
    public IReadOnlyCollection<X11Window> Windows => _windows.Values;

    /// <summary>The wgpu context, created with the first window.</summary>
    public WgpuContext? Gpu => _gpu;

    /// <summary>The window with the keyboard focus, or null.</summary>
    public X11Window? FocusedWindow { get; internal set; }

    public override IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events)
    {
        X11Window window = new(this, options, events);
        _windows[window.Id] = window;
        return window;
    }

    internal void OnWindowDestroyed(X11Window window)
    {
        CancelTouches(window);
        _windows.Remove(window.Id);
        if (FocusedWindow == window)
            FocusedWindow = null;
        _popupGrab?.OnDestroyed(window);
    }

    /// <summary>Creates a wgpu surface for a window, and the context with the first one.</summary>
    internal WGPUSurface CreateSurface(uint window)
    {
        // The Xlib form works for both of wgpu's back ends (Vulkan: VK_KHR_xlib_surface; GL: EGL on the Xlib display).
        WGPUSurfaceSourceXlibWindow source = default;
        source.Chain.SType = WGPUSType.SurfaceSourceXlibWindow;
        source.Display = (void*)_xlib;
        source.Window = window;
        if (_gpu is null)
        {
            _gpu = WgpuContext.ForSurface(new WgpuDisplay(WGPUNativeDisplayHandleType.Xlib, (void*)_xlib, _screenNumber), &source.Chain, out WGPUSurface created);
            return created;
        }
        return _gpu.CreateSurface(&source.Chain);
    }

    /// <summary>Flushes requests now.</summary>
    internal void Flush() => Xcb.Flush(_connection);

    /// <summary>The cursor for a shape: from the theme through libXcursor, else the core cursor font. Kept once made.</summary>
    internal uint CursorFor(CursorShape shape)
    {
        int index = (int)shape;
        if ((uint)index >= (uint)_cursors.Length)
            index = 0;
        if (_cursors[index] != 0)
            return _cursors[index];
        uint cursor = 0;
        if (shape == CursorShape.Hidden)
        {
            uint pixmap = Xcb.GenerateId(_connection);
            Xcb.CreatePixmap(_connection, 1, pixmap, Root, 1, 1);
            cursor = Xcb.GenerateId(_connection);
            Xcb.CreateCursor(_connection, cursor, pixmap, pixmap, 0, 0, 0, 0, 0, 0, 0, 0);
            Xcb.FreePixmap(_connection, pixmap);
        }
        else
        {
            if (Xcb.XcursorLibraryLoadCursor != null)
            {
                (string css, string x11) = Wayland.WaylandCursor.ThemeNames(shape);
                fixed (byte* name = Utf8Z(css))
                    cursor = (uint)Xcb.XcursorLibraryLoadCursor(_xlib, name);
                if (cursor == 0)
                {
                    fixed (byte* name = Utf8Z(x11))
                        cursor = (uint)Xcb.XcursorLibraryLoadCursor(_xlib, name);
                }
                if (cursor != 0)
                    CursorsFromTheme++;
            }
            if (cursor == 0)
            {
                if (_cursorFont == 0)
                {
                    _cursorFont = Xcb.GenerateId(_connection);
                    fixed (byte* font = "cursor"u8)
                        Xcb.OpenFont(_connection, _cursorFont, 6, font);
                }
                ushort glyph = CoreCursorGlyph(shape);
                cursor = Xcb.GenerateId(_connection);
                Xcb.CreateGlyphCursor(_connection, cursor, _cursorFont, _cursorFont, glyph, (ushort)(glyph + 1), 0, 0, 0, 0xFFFF, 0xFFFF, 0xFFFF);
            }
        }
        _cursors[index] = cursor;
        return cursor;
    }

    /// <summary>How many cursors came from the theme (rather than the core font), for tests.</summary>
    internal int CursorsFromTheme { get; private set; }

    /// <summary>The glyph of the core cursor font (X11/cursorfont.h) for a shape.</summary>
    internal static ushort CoreCursorGlyph(CursorShape shape) => shape switch
    {
        CursorShape.Text or CursorShape.VerticalText => 152, // XC_xterm
        CursorShape.PointingHand or CursorShape.Link => 60, // XC_hand2
        CursorShape.Crosshair => 34, // XC_crosshair
        CursorShape.Move or CursorShape.Grab or CursorShape.Grabbing => 52, // XC_fleur
        CursorShape.Wait or CursorShape.Progress => 150, // XC_watch
        CursorShape.ResizeLeftRight or CursorShape.ResizeColumn => 108, // XC_sb_h_double_arrow
        CursorShape.ResizeUpDown or CursorShape.ResizeRow => 116, // XC_sb_v_double_arrow
        CursorShape.ResizeTopLeftBottomRight => 14, // XC_bottom_right_corner
        CursorShape.ResizeTopRightBottomLeft => 12, // XC_bottom_left_corner
        CursorShape.Help => 92, // XC_question_arrow
        CursorShape.NotAllowed => 0, // XC_X_cursor
        _ => 68, // XC_left_ptr
    };

    // ---- Setup ----

    private string? Initialize()
    {
        if (Xcb.ConnectionHasError(_connection) != 0)
            return "the connection failed at once";
        Atoms.Resolve();

        // XInput 2.2 (touch); every pointer event comes through it.
        XcbQueryExtensionReply* xi = Xcb.GetExtensionData(_connection, Xcb.InputId);
        if (xi == null || xi->Present == 0)
            return "the X server has no XInputExtension";
        XiOpcode = xi->MajorOpcode;
        XcbGenericError* error = null;
        void* version = Xcb.InputXiQueryVersionReply(_connection, Xcb.InputXiQueryVersion(_connection, 2, 2), &error);
        if (version == null)
        {
            Libc.free(error);
            return "the X server's XInput is older than 2.2";
        }
        Libc.free(version);

        // XKB through libxkbcommon-x11: keymap and state from the server, updated by its events.
        if (XkbCommon.Load() is null && XkbCommon.LoadX11() is null)
        {
            byte firstEvent = 0;
            ushort major = 0, minor = 0;
            byte baseError = 0;
            if (XkbCommon.X11SetupXkbExtension(_connection, XkbCommon.XKB_X11_MIN_MAJOR_XKB_VERSION, XkbCommon.XKB_X11_MIN_MINOR_XKB_VERSION, 0, &major, &minor, &firstEvent, &baseError) != 0)
            {
                XkbFirstEvent = firstEvent;
                _keyboard = XkbKeyboard.Create(out _);
                _keyboardDevice = XkbCommon.X11GetCoreKeyboardDeviceId(_connection);
                LoadKeymap();
                ushort events = XcbExt.XkbEventNewKeyboardNotify | XcbExt.XkbEventMapNotify | XcbExt.XkbEventStateNotify;
                Xcb.XkbSelectEvents(_connection, (ushort)_keyboardDevice, events, 0, events, 0xFFFF, 0xFFFF, null);
                // Detectable auto-repeat: a held key sends presses without the releases in between.
                Xcb.DiscardReply(_connection, Xcb.XkbPerClientFlags(_connection, XcbExt.XkbIdUseCoreKbd,
                    XcbExt.XkbPerClientDetectableAutoRepeat, XcbExt.XkbPerClientDetectableAutoRepeat, 0, 0, 0));
            }
        }

        if (Xcb.HasPresent)
        {
            XcbQueryExtensionReply* present = Xcb.GetExtensionData(_connection, Xcb.PresentId);
            if (present != null && present->Present != 0)
            {
                PresentOpcode = present->MajorOpcode;
                Xcb.DiscardReply(_connection, Xcb.PresentQueryVersion(_connection, 1, 2));
            }
        }
        if (Xcb.HasSync)
        {
            XcbQueryExtensionReply* sync = Xcb.GetExtensionData(_connection, Xcb.SyncId);
            if (sync != null && sync->Present != 0)
            {
                Xcb.DiscardReply(_connection, Xcb.SyncInitialize(_connection, 3, 1));
                HasSync = true;
            }
        }

        // The root's properties carry the resources (Xft.dpi); the XSETTINGS manager's window its settings.
        uint mask = Xcb.EventMaskPropertyChange | Xcb.EventMaskStructureNotify;
        Xcb.ChangeWindowAttributes(_connection, Root, Xcb.CwEventMask, &mask);
        HasWindowManager = ReadWindow(Root, Atoms.NetSupportingWmCheck) != 0;
        Scale = ReadScale();
        _clipboard = new X11Clipboard(this);
        Xcb.Flush(_connection);
        return Xcb.ConnectionHasError(_connection) != 0 ? "the connection failed during setup" : null;
    }

    private void LoadKeymap()
    {
        if (_keyboard is null || _keyboardDevice < 0)
            return;
        nint keymap = XkbCommon.X11KeymapNewFromDevice(_keyboard.Context, _connection, _keyboardDevice, 0);
        if (keymap == 0)
            return;
        nint state = XkbCommon.X11StateNewFromDevice(keymap, _connection, _keyboardDevice);
        if (state == 0)
        {
            XkbCommon.KeymapUnref(keymap);
            return;
        }
        _keyboard.SetKeymap(keymap, state);
    }

    // ---- Scale ----

    /// <summary>The scale from XSETTINGS' Xft/DPI, else the Xft.dpi resource, else 1.</summary>
    private float ReadScale()
    {
        float dpi = 0;
        uint owner = SelectionOwner(Atoms.XSettingsSelection);
        if (owner != _xsettingsOwner)
        {
            _xsettingsOwner = owner;
            if (owner != 0)
            {
                uint mask = Xcb.EventMaskPropertyChange | Xcb.EventMaskStructureNotify;
                Xcb.ChangeWindowAttributes(_connection, owner, Xcb.CwEventMask, &mask);
            }
        }
        if (owner != 0)
        {
            byte[]? settings = ReadProperty(owner, Atoms.XSettingsSettings, Atoms.XSettingsSettings, out _);
            if (settings is not null)
                dpi = XSettingsDpi(settings);
        }
        if (dpi <= 0)
        {
            byte[]? resources = ReadProperty(Root, Atoms.ResourceManager, Xcb.AtomString, out _);
            if (resources is not null)
                dpi = ResourceDpi(resources);
        }
        return dpi > 0 ? dpi / 96f : 1f;
    }

    /// <summary>The value of <c>Xft.dpi</c> in a resource database string, or 0.</summary>
    internal static float ResourceDpi(ReadOnlySpan<byte> resources)
    {
        ReadOnlySpan<byte> key = "Xft.dpi:"u8;
        while (resources.Length > 0)
        {
            int end = resources.IndexOf((byte)'\n');
            ReadOnlySpan<byte> line = end < 0 ? resources : resources[..end];
            resources = end < 0 ? default : resources[(end + 1)..];
            if (!line.StartsWith(key))
                continue;
            if (TryParseFloat(line[key.Length..], out float dpi) && dpi > 0)
                return dpi;
        }
        return 0;
    }

    /// <summary>
    /// Parses a finite ASCII floating-point number (optional whitespace, sign, decimal digits, optional exponent).
    /// Hand-written rather than <c>float.TryParse</c>, which brings about 33 KB of number parsing into Native AOT binaries.
    /// </summary>
    internal static bool TryParseFloat(ReadOnlySpan<byte> text, out float result)
    {
        result = 0;
        int start = 0;
        while (start < text.Length && IsAsciiWhiteSpace(text[start]))
            start++;
        int end = text.Length;
        while (end > start && IsAsciiWhiteSpace(text[end - 1]))
            end--;
        if (start == end)
            return false;
        text = text[start..end];

        int i = 0;
        bool negative = false;
        if (text[0] is (byte)'+' or (byte)'-')
        {
            negative = text[0] == (byte)'-';
            i++;
            if (i == text.Length)
                return false;
        }

        ulong mantissa = 0;
        int digits = 0, totalDigits = 0, scale = 0;
        bool fraction = false;
        for (; i < text.Length; i++)
        {
            byte c = text[i];
            if (c == (byte)'.')
            {
                if (fraction)
                    return false;
                fraction = true;
                continue;
            }
            if (c is (byte)'e' or (byte)'E')
                break;
            if ((uint)(c - (byte)'0') > 9)
                return false;
            totalDigits++;
            if (mantissa == 0 && c == (byte)'0')
            {
                if (fraction)
                    scale--;
                continue;
            }
            if (digits < 19)
            {
                mantissa = mantissa * 10 + (uint)(c - (byte)'0');
                digits++;
                if (fraction)
                    scale--;
            }
            else if (!fraction)
            {
                scale++;
            }
        }

        if (totalDigits == 0)
            return false;

        if (i < text.Length)
        {
            i++;
            if (i == text.Length)
                return false;
            bool negativeExponent = false;
            if (text[i] is (byte)'+' or (byte)'-')
            {
                negativeExponent = text[i] == (byte)'-';
                i++;
                if (i == text.Length)
                    return false;
            }
            int exponent = 0;
            for (; i < text.Length; i++)
            {
                byte c = text[i];
                if ((uint)(c - (byte)'0') > 9)
                    return false;
                exponent = Math.Min(exponent * 10 + (c - (byte)'0'), 100_000);
            }
            scale += negativeExponent ? -exponent : exponent;
        }

        double value = mantissa;
        if (mantissa != 0)
        {
            if (scale > 0)
                value *= Pow10(scale);
            else if (scale < 0)
                value /= Pow10(-scale);
        }

        float parsed = (float)(negative ? -value : value);
        if (!float.IsFinite(parsed))
            return false;
        result = parsed;
        return true;

        static bool IsAsciiWhiteSpace(byte b) => b == (byte)' ' || (uint)(b - (byte)'\t') <= (byte)'\r' - (byte)'\t';
    }

    private static double Pow10(int exponent)
    {
        double result = 1;
        double factor = 10;
        for (int e = Math.Min(exponent, 400); e > 0; e >>= 1)
        {
            if ((e & 1) != 0)
                result *= factor;
            factor *= factor;
        }
        return result;
    }

    /// <summary>The DPI from an XSETTINGS blob's <c>Xft/DPI</c> (stored as DPI × 1024), or 0.</summary>
    internal static float XSettingsDpi(ReadOnlySpan<byte> data)
    {
        if (data.Length < 12)
            return 0;
        bool bigEndian = data[0] != 0;
        uint count = U32(data, 8, bigEndian);
        int p = 12;
        for (uint i = 0; i < count && p + 4 <= data.Length; i++)
        {
            byte type = data[p];
            int nameLength = U16(data, p + 2, bigEndian);
            int nameStart = p + 4;
            p = nameStart + ((nameLength + 3) & ~3) + 4; // the name, then its last-change serial
            if (p > data.Length)
                return 0;
            ReadOnlySpan<byte> name = data.Slice(nameStart, nameLength);
            switch (type)
            {
                case 0: // integer
                    if (p + 4 > data.Length)
                        return 0;
                    if (name.SequenceEqual("Xft/DPI"u8))
                        return (int)U32(data, p, bigEndian) / 1024f;
                    p += 4;
                    break;
                case 1: // string
                    if (p + 4 > data.Length)
                        return 0;
                    int length = (int)U32(data, p, bigEndian);
                    p += 4 + ((length + 3) & ~3);
                    break;
                case 2: // colour
                    p += 8;
                    break;
                default:
                    return 0;
            }
        }
        return 0;
    }

    private static uint U32(ReadOnlySpan<byte> data, int at, bool bigEndian) => bigEndian
        ? System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data[at..])
        : System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(data[at..]);

    private static ushort U16(ReadOnlySpan<byte> data, int at, bool bigEndian) => bigEndian
        ? System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(data[at..])
        : System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(data[at..]);

    private void OnScaleSourceChanged()
    {
        _doubleClickTime = -1; // The settings changed: read again at the next press.
        float scale = ReadScale();
        if (scale == Scale)
            return;
        Scale = scale;
        foreach (X11Window window in _windows.Values)
            window.OnScaleChanged(scale);
    }

    // ---- Requests with replies ----

    /// <summary>Reads a whole property; null when it is absent. Allocates (setup, scale and clipboard paths only).</summary>
    internal byte[]? ReadProperty(uint window, uint property, uint type, out uint actualType, bool delete = false)
    {
        actualType = 0;
        XcbGenericError* error = null;
        XcbGetPropertyReply* reply = Xcb.GetPropertyReply(_connection, Xcb.GetProperty(_connection, (byte)(delete ? 1 : 0), window, property, type, 0, 0x1FFFFFFF), &error);
        if (reply == null)
        {
            Libc.free(error);
            return null;
        }
        actualType = reply->Type;
        if (reply->Type == Xcb.AtomNone)
        {
            Libc.free(reply);
            return null;
        }
        int length = Xcb.GetPropertyValueLength(reply); // In bytes.
        byte[] bytes = new ReadOnlySpan<byte>(Xcb.GetPropertyValue(reply), length).ToArray();
        Libc.free(reply);
        return bytes;
    }

    /// <summary>Reads a WINDOW property, or 0.</summary>
    internal uint ReadWindow(uint window, uint property)
    {
        byte[]? value = ReadProperty(window, property, Xcb.AtomWindow, out _);
        return value is { Length: >= 4 } ? MemoryMarshal.Read<uint>(value) : 0;
    }

    /// <summary>The owner of a selection, or 0.</summary>
    internal uint SelectionOwner(uint selection)
    {
        XcbGenericError* error = null;
        XcbGetSelectionOwnerReply* reply = Xcb.GetSelectionOwnerReply(_connection, Xcb.GetSelectionOwner(_connection, selection), &error);
        if (reply == null)
        {
            Libc.free(error);
            return 0;
        }
        uint owner = reply->Owner;
        Libc.free(reply);
        return owner;
    }

    /// <summary>Replaces a property.</summary>
    internal void SetProperty(uint window, uint property, uint type, byte format, uint count, void* data) =>
        Xcb.ChangeProperty(_connection, Xcb.PropModeReplace, window, property, type, format, count, data);

    /// <summary>Sends a 32-bit client message.</summary>
    internal void SendClientMessage(uint destination, uint window, uint type, uint mask, uint d0, uint d1 = 0, uint d2 = 0, uint d3 = 0, uint d4 = 0)
    {
        XcbClientMessageEvent message = default;
        message.ResponseType = Xcb.ClientMessage;
        message.Format = 32;
        message.Window = window;
        message.Type = type;
        message.Data32[0] = d0;
        message.Data32[1] = d1;
        message.Data32[2] = d2;
        message.Data32[3] = d3;
        message.Data32[4] = d4;
        Xcb.SendEvent(_connection, 0, destination, mask, (byte*)&message);
    }

    // ---- Event loop ----

    public override short BeforePoll()
    {
        if (_disposed)
            return 0;
        XcbGenericEvent* e;
        while (!_disposed && (e = Xcb.PollForQueuedEvent(_connection)) != null)
        {
            Dispatch(e);
            Libc.free(e);
        }
        if (_disposed)
            return 0;
        Xcb.Flush(_connection);
        CheckConnection();
        return Libc.POLLIN;
    }

    public override void AfterPoll(short revents)
    {
        if (_disposed)
            return;
        XcbGenericEvent* e;
        while (!_disposed && (e = Xcb.PollForEvent(_connection)) != null)
        {
            Dispatch(e);
            Libc.free(e);
        }
        if (!_disposed)
        {
            Xcb.Flush(_connection);
            CheckConnection();
        }
    }

    private void CheckConnection()
    {
        int error = Xcb.ConnectionHasError(_connection);
        if (error == 0 || _errorReported)
            return;
        _errorReported = true;
        Platform.ReportConnectionLost("XCB connection error " + error.ToString());
    }

    private void Dispatch(XcbGenericEvent* e)
    {
        if (Platform.HasPendingError)
            return;
        byte type = (byte)(e->ResponseType & 0x7F);
        try
        {
            if (_dragHook is { } dragHook && dragHook.OnEvent(e, type))
                return;
            switch (type)
            {
                case 0:
                    return; // The error of a request nobody waits for.
                case Xcb.KeyPress:
                case Xcb.KeyRelease:
                    OnKey((XcbKeyPressEvent*)e, type == Xcb.KeyPress);
                    return;
                case Xcb.FocusIn:
                case Xcb.FocusOut:
                {
                    XcbFocusInEvent* focus = (XcbFocusInEvent*)e;
                    // Pointer-root focus and the focus moves of keyboard grabs (menus, the WM's own shortcuts) are not
                    // changes of the window's focus.
                    if (focus->Detail == Xcb.NotifyDetailPointer || focus->Mode == 1 || focus->Mode == 2)
                        return;
                    if (_windows.TryGetValue(focus->Event, out X11Window? window))
                    {
                        bool focused = type == Xcb.FocusIn;
                        if (focused)
                            FocusedWindow = window;
                        else if (FocusedWindow == window)
                            FocusedWindow = null;
                        window.OnFocus(focused);
                    }
                    return;
                }
                case Xcb.ConfigureNotify:
                {
                    XcbConfigureNotifyEvent* configure = (XcbConfigureNotifyEvent*)e;
                    if (_windows.TryGetValue(configure->Window, out X11Window? window))
                    {
                        window.OnConfigurePosition(configure->X, configure->Y, configure->Width, configure->Height, (e->ResponseType & 0x80) != 0);
                        window.OnConfigure(configure->Width, configure->Height);
                    }
                    return;
                }
                case Xcb.MapNotify:
                {
                    if (_windows.TryGetValue(((XcbConfigureNotifyEvent*)e)->Window, out X11Window? window))
                        window.OnMapped();
                    return;
                }
                case Xcb.ClientMessage:
                {
                    XcbClientMessageEvent* message = (XcbClientMessageEvent*)e;
                    if (_windows.TryGetValue(message->Window, out X11Window? window))
                        window.OnClientMessage(message);
                    return;
                }
                case Xcb.PropertyNotify:
                {
                    XcbPropertyNotifyEvent* property = (XcbPropertyNotifyEvent*)e;
                    if ((property->Window == Root && property->Atom == Atoms.ResourceManager) ||
                        (property->Window == _xsettingsOwner && property->Atom == Atoms.XSettingsSettings))
                    {
                        OnScaleSourceChanged();
                    }
                    else
                    {
                        if (_windows.TryGetValue(property->Window, out X11Window? changed))
                            changed.OnPropertyChanged(property->Atom);
                        if (property->Window == Root)
                            OnRootPropertyForMaterials(property->Atom);
                        _clipboard?.OnPropertyNotify(property);
                    }
                    return;
                }
                case Xcb.DestroyNotify:
                    if (_xsettingsOwner != 0 && ((XcbConfigureNotifyEvent*)e)->Window == _xsettingsOwner)
                        OnScaleSourceChanged();
                    return;
                case Xcb.SelectionRequest:
                    _clipboard?.OnSelectionRequest((XcbSelectionRequestEvent*)e);
                    return;
                case Xcb.SelectionNotify:
                    _clipboard?.OnSelectionNotify((XcbSelectionNotifyEvent*)e);
                    return;
                case Xcb.SelectionClear:
                    _clipboard?.OnSelectionClear((XcbSelectionClearEvent*)e);
                    return;
                case Xcb.GeGeneric:
                {
                    XcbGeGenericEvent* ge = (XcbGeGenericEvent*)e;
                    if (ge->Extension == XiOpcode)
                        OnInput(ge);
                    else if (PresentOpcode != 0 && ge->Extension == PresentOpcode && ge->EventType == XcbExt.PresentCompleteNotify)
                        OnPresentComplete((PresentCompleteNotifyEvent*)e);
                    return;
                }
            }
            if (XkbFirstEvent != 0 && type == XkbFirstEvent)
                OnXkb((XkbStateNotifyEvent*)e);
        }
        catch (Exception exception)
        {
            Platform.ReportCallbackError(exception);
        }
    }

    private void OnXkb(XkbStateNotifyEvent* e)
    {
        if (_keyboard is null || e->DeviceId != _keyboardDevice)
            return;
        switch (e->XkbType)
        {
            case XcbExt.XkbStateNotify:
                _keyboard.UpdateMask(e->BaseMods, e->LatchedMods, e->LockedMods, (uint)e->BaseGroup, (uint)e->LatchedGroup, e->LockedGroup);
                return;
            case XcbExt.XkbNewKeyboardNotify:
            case XcbExt.XkbMapNotify:
                LoadKeymap();
                return;
        }
    }

    private void OnKey(XcbKeyPressEvent* e, bool pressed)
    {
        LastInputTime = e->Time;
        if (!_windows.TryGetValue(e->Event, out X11Window? window) || _keyboard is null || !_keyboard.HasKeymap)
            return;
        window.OnKey(e->Detail, pressed, _keyboard, e->State);
    }

    private void OnPresentComplete(PresentCompleteNotifyEvent* e)
    {
        if (e->Kind == XcbExt.PresentCompleteKindNotifyMsc && _windows.TryGetValue(e->Window, out X11Window? window))
            window.OnMscNotify(e->Serial);
    }

    // ---- XInput 2 ----

    private void OnInput(XcbGeGenericEvent* ge)
    {
        switch (ge->EventType)
        {
            case XcbExt.XiMotion:
            case XcbExt.XiButtonPress:
            case XcbExt.XiButtonRelease:
            case XcbExt.XiTouchBegin:
            case XcbExt.XiTouchUpdate:
            case XcbExt.XiTouchEnd:
            {
                XiDeviceEvent* e = (XiDeviceEvent*)ge;
                LastInputTime = e->Time;
                if (!_windows.TryGetValue(e->Event, out X11Window? window))
                    return;
                Point position = new(e->EventX / 65536f / Scale, e->EventY / 65536f / Scale);
                KeyModifiers modifiers = _keyboard?.Modifiers ?? KeyModifiers.None;
                Platform.BeginInput(e->Time); // The server's time for the event, which what is reported below carries.
                try
                {
                    OnDeviceEvent(ge->EventType, e, window, position, modifiers);
                }
                finally
                {
                    Platform.EndInput();
                }
                return;
            }
            case XcbExt.XiEnter:
            case XcbExt.XiLeave:
            {
                XiEnterEvent* e = (XiEnterEvent*)ge;
                if (!_windows.TryGetValue(e->Event, out X11Window? window))
                    return;
                Point position = new(e->EventX / 65536f / Scale, e->EventY / 65536f / Scale);
                if (ge->EventType == XcbExt.XiEnter)
                {
                    // Valuator values may have changed while the pointer was elsewhere; the next motion re-bases.
                    ResetScrollBaselines();
                    window.OnPointerMotion(position, _keyboard?.Modifiers ?? KeyModifiers.None);
                }
                else if (e->Mode != 1) // A leave caused by a grab is not the pointer leaving.
                {
                    // The fingers' scrolling goes on to whatever is under the pointer now: this window sees no stop.
                    EndScrollGesture(window, position, cancelled: true);
                    window.OnPointerLeave(position, _keyboard?.Modifiers ?? KeyModifiers.None);
                }
                return;
            }
            case XcbExt.XiDeviceChanged:
                _devicesDirty = true;
                return;
        }
    }

    private void OnDeviceEvent(ushort type, XiDeviceEvent* e, X11Window window, Point position, KeyModifiers modifiers)
    {
        switch (type)
        {
            case XcbExt.XiMotion:
                ScrollFromValuators(e, window, position, modifiers);
                window.OnPointerMotion(position, modifiers);
                return;
            case XcbExt.XiButtonPress:
            case XcbExt.XiButtonRelease:
                if (_popupGrab is { } grab && grab.TakesOutside(e, window))
                    return; // Outside every window of the application: it dismissed the grabbing popups.
                if (type == XcbExt.XiButtonPress)
                    RecordPress(e->DeviceId, e->RootX, e->RootY);
                window.OnButton(e->Detail, type == XcbExt.XiButtonPress, (e->Flags & XcbExt.XiPointerEmulated) != 0, e->Time, position, modifiers);
                return;
            default:
                OnTouch(type, e->Detail, window, position, modifiers);
                return;
        }
    }

    // ---- Touch ----

    /// <summary>
    /// A finger's event. The fingers down are kept, so that those a window loses without their end can be cancelled
    /// (<see cref="CancelTouches"/>): X11 itself never says a touch was cancelled (Source: XI2proto.txt, whose TouchEnd
    /// has no such flag; a client that has not selected XI_TouchOwnership is sent a touch only once it owns it, so
    /// another client's accepting it takes nothing back).
    /// </summary>
    private void OnTouch(ushort type, uint id, X11Window window, Point position, KeyModifiers modifiers)
    {
        int index = -1;
        for (int i = 0; i < _touches.Count; i++)
        {
            if (_touches[i].Id == id)
                index = i;
        }

        switch (type)
        {
            case XcbExt.XiTouchBegin:
                if (index >= 0)
                    _touches.RemoveAt(index);
                _touches.Add((id, window, position));
                window.OnTouch(PointerEventKind.Down, position, id, modifiers);
                return;
            case XcbExt.XiTouchUpdate:
                if (index < 0)
                    return; // Cancelled already, or begun before the window was listening.
                _touches[index] = (id, window, position);
                window.OnTouch(PointerEventKind.Move, position, id, modifiers);
                return;
            default:
                if (index < 0)
                    return;
                _touches.RemoveAt(index);
                window.OnTouch(PointerEventKind.Up, position, id, modifiers);
                return;
        }
    }

    /// <summary>
    /// The window is hidden or destroyed with fingers on it, whose remaining events it will not use: they are cancelled,
    /// as a system that takes touches away says so, and a touchpad's scrolling over it with them.
    /// </summary>
    internal void CancelTouches(X11Window window)
    {
        for (int i = _touches.Count - 1; i >= 0; i--)
        {
            (uint id, X11Window owner, Point position) = _touches[i];
            if (owner != window)
                continue;
            _touches.RemoveAt(i);
            window.OnTouch(PointerEventKind.Cancel, position, id, _keyboard?.Modifiers ?? KeyModifiers.None);
        }

        EndScrollGesture(window, default, cancelled: true);
    }

    /// <summary>Ends the scrolling of a touchpad's fingers over a window that will see no stop for it.</summary>
    private void EndScrollGesture(X11Window window, Point position, bool cancelled)
    {
        if (_scrollGestureWindow != window)
            return;
        _scrollGestureWindow = null;
        window.OnScroll(new ScrollEvent(position, 0, 0)
        {
            IsPrecise = true,
            Phase = cancelled ? ScrollPhase.Cancelled : ScrollPhase.Ended,
            Modifiers = _keyboard?.Modifiers ?? KeyModifiers.None,
        });
    }

    private void ResetScrollBaselines()
    {
        Span<ScrollValuator> valuators = CollectionsMarshal.AsSpan(_scrollValuators);
        for (int i = 0; i < valuators.Length; i++)
            valuators[i].HasLast = false;
    }

    /// <summary>Turns the changes of a device's scroll valuators into one scroll event.</summary>
    private void ScrollFromValuators(XiDeviceEvent* e, X11Window window, Point position, KeyModifiers modifiers)
    {
        if (e->ValuatorsLen == 0)
            return;
        if (_devicesDirty)
            QueryDevices();
        if (_scrollValuators.Count == 0)
            return;
        uint* mask = (uint*)((byte*)e + sizeof(XiDeviceEvent)) + e->ButtonsLen;
        XiFp3232* values = (XiFp3232*)(mask + e->ValuatorsLen);
        Span<ScrollValuator> valuators = CollectionsMarshal.AsSpan(_scrollValuators);
        double dx = 0, dy = 0;
        bool scrolled = false; // A scroll valuator with a known last value is in the event, changed or not.
        int valueIndex = 0;
        for (int bit = 0; bit < e->ValuatorsLen * 32; bit++)
        {
            if ((mask[bit >> 5] & (1u << (bit & 31))) == 0)
                continue;
            double value = values[valueIndex++].Value;
            for (int v = 0; v < valuators.Length; v++)
            {
                ref ScrollValuator valuator = ref valuators[v];
                if (valuator.Device != e->SourceId || valuator.Number != bit)
                    continue;
                if (valuator.HasLast)
                {
                    double delta = (value - valuator.Last) / valuator.Increment * PixelsPerNotch;
                    if (valuator.Vertical)
                        dy += delta;
                    else
                        dx += delta;
                    scrolled = true;
                }
                valuator.Last = value;
                valuator.HasLast = true;
            }
        }
        bool moved = dx != 0 || dy != 0;
        if (!_touchpads.Contains(e->SourceId))
        {
            if (moved)
                window.OnScroll(new ScrollEvent(position, (float)dx, (float)dy) { IsPrecise = true, Modifiers = modifiers });
            return;
        }

        // XInput 2 gives scrolling no phases (Source: XI2proto.txt, "Scrolling events do not have a specific event
        // type"). A touchpad's two fingers end theirs with an event whose scroll valuators have not changed (Source:
        // libinput.h, "libinput guarantees that a scroll sequence is terminated with a scroll value of 0", which
        // xf86-input-libinput posts as it is and XWayland makes of wl_pointer.axis_stop), as GDK reads it
        // (gdkdevicemanager-xi2.c, is_stop) and Firefox, which begins a gesture with the first step after one
        // (widget/gtk/nsWindow.cpp, OnScrollEvent). The server adds no momentum: a scroller flings by itself.
        if (!scrolled)
            return;
        ScrollPhase phase;
        if (!moved)
        {
            if (_scrollGestureWindow != window)
                return;
            _scrollGestureWindow = null;
            phase = ScrollPhase.Ended;
        }
        else if (_scrollGestureWindow == window)
        {
            phase = ScrollPhase.Changed;
        }
        else
        {
            if (_scrollGestureWindow is { } other)
                EndScrollGesture(other, position, cancelled: true);
            _scrollGestureWindow = window;
            phase = ScrollPhase.Began;
        }

        window.OnScroll(new ScrollEvent(position, (float)dx, (float)dy) { IsPrecise = true, Phase = phase, Modifiers = modifiers });
    }

    /// <summary>Reads every device's scroll valuators (XIQueryDevice), and which of the devices are touchpads.</summary>
    private void QueryDevices()
    {
        _devicesDirty = false;
        _scrollValuators.Clear();
        _touchpads.Clear();
        XcbGenericError* error = null;
        byte* reply = Xcb.InputXiQueryDeviceReply(_connection, Xcb.InputXiQueryDevice(_connection, XcbExt.XiAllDevices), &error);
        if (reply == null)
        {
            Libc.free(error);
            return;
        }
        int count = ((XiQueryDeviceReply*)reply)->NumInfos;
        byte* p = reply + sizeof(XiQueryDeviceReply);
        for (int i = 0; i < count; i++)
        {
            XiDeviceInfo* info = (XiDeviceInfo*)p;
            p += sizeof(XiDeviceInfo) + ((info->NameLen + 3) & ~3);
            bool scrolls = false, touchpad = false;
            for (int c = 0; c < info->NumClasses; c++)
            {
                XiDeviceClass* cls = (XiDeviceClass*)p;

                // Source: Qt's qxcbconnection_xi2.cpp and GDK's is_touch_device: a device with a gesture class (XInput
                // 2.4, which only touchpads have) or a dependent touch class is a touchpad.
                if (cls->Type == XcbExt.XiClassGesture ||
                    (cls->Type == XcbExt.XiClassTouch && ((XiTouchClass*)p)->Mode == XcbExt.XiTouchModeDependent))
                {
                    touchpad = true;
                }

                if (cls->Type == XcbExt.XiClassScroll)
                {
                    scrolls = true;
                    XiScrollClass* scroll = (XiScrollClass*)p;
                    double increment = scroll->Increment.Value;
                    _scrollValuators.Add(new ScrollValuator
                    {
                        Device = info->DeviceId,
                        Number = scroll->Number,
                        Vertical = scroll->ScrollType == XcbExt.XiScrollTypeVertical,
                        Increment = increment == 0 ? 1 : Math.Abs(increment),
                    });
                }
                p += cls->Len * 4;
            }

            if (scrolls && (touchpad || HasTouchpadProperty(info->DeviceId)) && !_touchpads.Contains(info->DeviceId))
                _touchpads.Add(info->DeviceId);
        }
        Libc.free(reply);
    }

    /// <summary>
    /// Whether a device has a property only a touchpad's driver gives it. Source: GTK 4's gdkdevicemanager-xi2.c,
    /// is_touchpad_device: "libinput Tapping Enabled" or "Synaptics Off", one 8-bit integer.
    /// </summary>
    private bool HasTouchpadProperty(ushort device) =>
        HasByteProperty(device, Atoms.LibinputTappingEnabled) || HasByteProperty(device, Atoms.SynapticsOff);

    private bool HasByteProperty(ushort device, uint property)
    {
        if (property == 0)
            return false;
        XcbGenericError* error = null;
        XiGetPropertyReply* reply = Xcb.InputXiGetPropertyReply(_connection,
            Xcb.InputXiGetProperty(_connection, device, 0, property, Xcb.AtomAny, 0, 1), &error);
        bool found = reply != null && reply->Type == Xcb.AtomInteger && reply->Format == 8 && reply->NumItems == 1;
        Libc.free(reply);
        Libc.free(error);
        return found;
    }

    public override void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        DisposeInputMethod();
        _dragHook?.Dispose();
        _dragHook = null;
        _clipboard?.Dispose();
        _clipboard = null;
        _gpu?.Dispose();
        _gpu = null;
        for (int i = 0; i < _cursors.Length; i++)
        {
            if (_cursors[i] != 0)
                Xcb.FreeCursor(_connection, _cursors[i]);
            _cursors[i] = 0;
        }
        if (_cursorFont != 0)
            Xcb.CloseFont(_connection, _cursorFont);
        _keyboard?.Dispose();
        _keyboard = null;
        Xcb.Flush(_connection);
        Xcb.XCloseDisplay(_xlib);
    }

    /// <summary>A NUL-terminated UTF-8 copy of a string.</summary>
    internal static byte[] Utf8Z(string text)
    {
        byte[] bytes = new byte[Encoding.UTF8.GetByteCount(text) + 1];
        Encoding.UTF8.GetBytes(text, bytes);
        return bytes;
    }
}
