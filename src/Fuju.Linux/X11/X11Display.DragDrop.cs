using Fuju.Linux.Platform;
using Fuju.Linux.X11.Interop;

namespace Fuju.Linux.X11;

/// <summary>
/// What the display passes on to drag and drop: every event first, while a drag runs or windows take drops. The
/// hook's only implementation, <see cref="X11DragDrop"/>, is created by the first drop target, drag or threshold
/// query, so an application without drag and drop carries none of it.
/// </summary>
internal abstract unsafe class X11DragHook : IDisposable
{
    /// <summary>An event before the display handles it; true if drag and drop took it (the display then ignores it).</summary>
    public abstract bool OnEvent(XcbGenericEvent* e, byte type);

    /// <summary>Ends what is running (the display is closing).</summary>
    public abstract void Dispose();
}

internal sealed unsafe partial class X11Display
{
    private X11DragHook? _dragHook;

    /// <summary>Drag and drop, once used; null before.</summary>
    internal X11DragHook? DragHook
    {
        get => _dragHook;
        set => _dragHook = value;
    }

    /// <summary>The platform's window with this id, or null.</summary>
    internal X11Window? WindowById(uint id) => _windows.TryGetValue(id, out X11Window? window) ? window : null;

    /// <summary>The number of the default screen (for <c>_NET_WM_CM_S&lt;n&gt;</c>).</summary>
    internal int ScreenNumber => _screenNumber;

    private int _doubleClickTime = -1;     // Net/DoubleClickTime: -1 to be read, 0 for none.
    private int _doubleClickDistance = -1; // Net/DoubleClickDistance

    /// <summary>XSETTINGS' <c>Net/DoubleClickTime</c>, in milliseconds, or null when no settings manager publishes one.</summary>
    internal int? DoubleClickTime
    {
        get
        {
            ReadDoubleClick();
            return _doubleClickTime > 0 ? _doubleClickTime : null;
        }
    }

    /// <summary>XSETTINGS' <c>Net/DoubleClickDistance</c>, taken as logical pixels as GTK takes it, else GTK's default.</summary>
    internal int DoubleClickDistance
    {
        get
        {
            ReadDoubleClick();
            return _doubleClickDistance > 0 ? _doubleClickDistance : LinuxDoubleClick.DefaultDistance;
        }
    }

    private void ReadDoubleClick()
    {
        if (_doubleClickTime >= 0)
            return;
        _doubleClickTime = _doubleClickDistance = 0;
        uint owner = SelectionOwner(Atoms.XSettingsSelection);
        if (owner == 0 || ReadProperty(owner, Atoms.XSettingsSettings, Atoms.XSettingsSettings, out _) is not { } settings)
            return;
        _doubleClickTime = Math.Max(0, XSettingsInteger(settings, "Net/DoubleClickTime"u8) ?? 0);
        _doubleClickDistance = Math.Max(0, XSettingsInteger(settings, "Net/DoubleClickDistance"u8) ?? 0);
    }

    /// <summary>An integer setting of an XSETTINGS blob (<c>Net/DndDragThreshold</c>, ...), or null when it has none.</summary>
    internal static int? XSettingsInteger(ReadOnlySpan<byte> data, ReadOnlySpan<byte> key)
    {
        if (data.Length < 12)
            return null;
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
                return null;
            ReadOnlySpan<byte> name = data.Slice(nameStart, nameLength);
            switch (type)
            {
                case 0: // integer
                    if (p + 4 > data.Length)
                        return null;
                    if (name.SequenceEqual(key))
                        return (int)U32(data, p, bigEndian);
                    p += 4;
                    break;
                case 1: // string
                    if (p + 4 > data.Length)
                        return null;
                    p += 4 + (((int)U32(data, p, bigEndian) + 3) & ~3);
                    break;
                case 2: // colour
                    p += 8;
                    break;
                default:
                    return null;
            }
        }
        return null;
    }
}
