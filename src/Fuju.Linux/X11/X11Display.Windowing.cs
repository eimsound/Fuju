using System.Runtime.InteropServices;
using Fuju.Linux.Interop;
using Fuju.Linux.X11.Interop;

namespace Fuju.Linux.X11;

/// <summary>What window features and popups need of the connection: their atoms, the work area, root coordinates.</summary>
internal sealed unsafe partial class X11Display
{
    private X11WindowAtoms? _windowAtoms;

    /// <summary>The atoms of window states, hints and popups, interned on first use.</summary>
    internal X11WindowAtoms WindowAtoms => _windowAtoms ??= X11WindowAtoms.Resolve(_connection);

    /// <summary>Adds a window created by another (a popup) to the windows events are routed to.</summary>
    internal void AddWindow(X11Window window) => _windows[window.Id] = window;

    /// <summary>The default screen.</summary>
    internal XcbScreen* Screen => _screen;

    /// <summary>The XInput device of the last button press, for ungrabbing it before a window-manager move.</summary>
    internal ushort LastPressDevice { get; private set; }

    /// <summary>Where the last button press was, in root coordinates (device pixels).</summary>
    internal int LastPressRootX { get; private set; }

    /// <inheritdoc cref="LastPressRootX"/>
    internal int LastPressRootY { get; private set; }

    private void RecordPress(ushort device, int rootX, int rootY)
    {
        LastPressDevice = device;
        LastPressRootX = rootX >> 16; // FP16.16
        LastPressRootY = rootY >> 16;
    }

    /// <summary>
    /// The work area of the current desktop (<c>_NET_WORKAREA</c>, which window managers set to the screen without
    /// panels), in device pixels; the whole screen where no window manager sets it.
    /// </summary>
    internal Fuju.Rect WorkArea()
    {
        byte[]? value = ReadProperty(Root, WindowAtoms.NetWorkArea, Xcb.AtomCardinal, out _);
        if (value is { Length: >= 16 })
        {
            ReadOnlySpan<uint> area = MemoryMarshal.Cast<byte, uint>(value);
            if (area[2] > 0 && area[3] > 0)
                return new Fuju.Rect((int)area[0], (int)area[1], area[2], area[3]);
        }
        return new Fuju.Rect(0, 0, _screen->WidthInPixels, _screen->HeightInPixels);
    }

    /// <summary>
    /// The screen's 32-bit ARGB visual (the Composite extension's), its depth and a new colormap for it, which the
    /// window that uses it frees; false where the screen has none.
    /// </summary>
    internal bool TryArgbVisual(out uint visual, out byte depth, out uint colormap)
    {
        depth = 0;
        colormap = 0;
        visual = XcbWindowing.FindArgbVisual(_screen);
        if (visual == 0 || !XcbWindowing.Load())
        {
            visual = 0;
            return false;
        }
        depth = 32;
        colormap = Xcb.GenerateId(_connection);
        XcbWindowing.CreateColormap(_connection, XcbWindowing.ColormapAllocNone, colormap, Root, visual);
        return true;
    }

    /// <summary>Where a window's top-left corner is in root coordinates (a round trip); false if the request failed.</summary>
    internal bool RootPosition(uint window, out int x, out int y)
    {
        x = y = 0;
        if (!XcbWindowing.Load())
            return false;
        XcbGenericError* error = null;
        XcbTranslateCoordinatesReply* reply = XcbWindowing.TranslateCoordinatesReply(_connection,
            XcbWindowing.TranslateCoordinates(_connection, window, Root, 0, 0), &error);
        if (reply == null)
        {
            Libc.free(error);
            return false;
        }
        x = reply->DstX;
        y = reply->DstY;
        Libc.free(reply);
        return true;
    }
}
