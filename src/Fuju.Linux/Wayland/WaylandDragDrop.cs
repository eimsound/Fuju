using System.Text;
using Fuju.Linux.Interop;
using Fuju.Linux.Platform;
using Fuju.Linux.Portal;
using Fuju.Linux.Wayland.Interop;
using Fuju.Linux.Wayland.Protocols;
using Fuju.Platform;

namespace Fuju.Linux.Wayland;

/// <summary>
/// What the clipboard passes on from the data device it shares with drag and drop. Its only implementation,
/// <see cref="WaylandDragDrop"/>, is created by the first drop target or drag, so an application without drag and drop
/// carries none of it.
/// </summary>
internal abstract unsafe class WaylandDragHook(LinuxPlatform platform) : WaylandListener(platform), IDisposable
{
    /// <summary>Ends what is running (the clipboard and its device are going away).</summary>
    public abstract void Dispose();

    /// <summary>The device introduced an offer (<c>wl_data_device.data_offer</c>); its types follow, then an enter or a selection.</summary>
    public abstract void OnDataOffer(nint offer);

    /// <summary>An event of any offer (<c>offer</c>, <c>source_actions</c>, <c>action</c>).</summary>
    public abstract void OnOfferEvent(nint offer, uint opcode, WlArgument* args);

    /// <summary>A drag event of the device: <c>enter</c> (the hook takes the offer), <c>leave</c>, <c>motion</c>, <c>drop</c>.</summary>
    public abstract void OnDeviceEvent(uint opcode, WlArgument* args);

    /// <summary>A pointer button was released over one of the platform's surfaces, or a touch ended.</summary>
    public abstract void OnButtonReleased();
}

/// <summary>
/// Drag and drop on a Wayland seat's <c>wl_data_device</c>, for every window of the display: drags from anywhere over
/// windows that take drops, and the drags this process starts.
/// </summary>
/// <remarks>
/// <para>
/// <b>Dropping.</b> The compositor introduces a drag's <c>wl_data_offer</c> with its MIME types and the source's
/// actions, then enters a surface. Over the content surface of a window whose drop is enabled, the core is asked at
/// enter and every motion; its answer is sent as <c>accept</c> (the first offered type, or none) and
/// <c>set_actions</c> with that one action as both the accepted and the preferred one, and the compositor chooses the
/// final action from those and the source's (it may narrow it further by the modifiers it sees). Positions are surface
/// coordinates, the content's logical pixels. Over any other surface the drag is refused. At the drop the core is
/// asked once more; the data stays readable (<c>receive</c> into a pipe, read from the event loop) until the core
/// disposes it, which sends <c>finish</c> if the drop was taken and the compositor chose an action, then destroys
/// the offer.
/// </para>
/// <para>
/// <b>Effects.</b> Wayland has copy, move and ask, but no link: a source's link is not offered, and a target's link
/// is answered as none. Ask is never chosen. The modifier keys of a drag from another client are not known (the
/// keyboard focus stays with the source), so they are reported as none and the source's actions are passed on as they
/// are; for a drag of this process, which keeps the keyboard focus, the keys narrow them by GTK's convention
/// (<see cref="DragFormats.Narrow"/>).
/// </para>
/// <para>
/// <b>Dragging.</b> <see cref="StartDrag"/> creates a <c>wl_data_source</c> offering the source's types and its
/// actions, and starts the drag from the primary press (its serial) on the window's surface, with the image as an
/// shm icon surface whose hotspot is placed under the pointer (<c>wl_surface.offset</c> from version 5, the attach
/// offset before; a fractional scale through the viewporter). Data is written when a target asks (<c>send</c>), from
/// the event loop. The drag ends with the action the compositor reports at <c>dnd_finished</c>, or none at
/// <c>cancelled</c>; a release of the press that reaches the window before the compositor has said anything means the
/// compositor refused the drag (the press had already ended), which ends it as none too.
/// </para>
/// <para>
/// <b>Within the process.</b> A drag of this process offers <see cref="DragFormats.LocalToken"/>; an offer that
/// carries it while this process has a drag running is that drag, and its data comes from the source object.
/// </para>
/// </remarks>
internal sealed unsafe class WaylandDragDrop : WaylandDragHook
{
    private readonly WaylandDisplay _display;
    private readonly WaylandSeat _seat;
    private readonly WaylandClipboard _clipboard;

    // The offer introduced last, until its enter or selection.
    private nint _introduced;
    private readonly List<string> _introducedTypes = [];
    private uint _introducedActions;

    // The drag over one of the platform's surfaces.
    private nint _offer;
    private uint _enterSerial;
    private uint _sourceActions;
    private WaylandWindow? _window;
    private WaylandDragData? _data;
    private DragEffects _answer;
    private bool _answered;
    private string? _acceptType;
    private WaylandDragData? _dropping;
    private readonly List<WaylandDragData> _open = []; // Dropped, not yet finished: their offers' action events matter.

    // The drag this process started.
    private nint _source;
    private IPlatformDragSource? _outgoing;
    private (string Type, DataFormat Format)[] _outgoingTypes = [];
    private bool _outgoingHeard;
    private uint _outgoingAction;
    private nint _icon;
    private nint _iconBuffer;
    private nint _iconViewport;

    private WaylandDragDrop(WaylandDisplay display, WaylandSeat seat, WaylandClipboard clipboard)
        : base(display.Platform)
    {
        _display = display;
        _seat = seat;
        _clipboard = clipboard;
    }

    /// <summary>The display's drag and drop, created on first use; null without a seat or data device.</summary>
    public static WaylandDragDrop? For(WaylandDisplay display)
    {
        if (display.Seat is not { Clipboard: { } clipboard } seat)
            return null;
        if (clipboard.DragHook is WaylandDragDrop existing)
            return existing;
        var dragDrop = new WaylandDragDrop(display, seat, clipboard);
        clipboard.DragHook = dragDrop;
        return dragDrop;
    }

    /// <summary>The platform.</summary>
    internal LinuxPlatform Platform => Owner;

    /// <summary>The drag this process is running, for tests.</summary>
    internal IPlatformDragSource? Outgoing => _outgoing;

    // ---- Dropping ----

    public override void OnDataOffer(nint offer)
    {
        _introduced = offer;
        _introducedTypes.Clear();
        _introducedActions = 0;
    }

    public override void OnOfferEvent(nint offer, uint opcode, WlArgument* args)
    {
        if (offer == _introduced)
        {
            if (opcode == WlDataOffer.Events.Offer)
                _introducedTypes.Add(Encoding.UTF8.GetString(args[0].S, (int)Libc.strlen(args[0].S)));
            else if (opcode == WlDataOffer.Events.SourceActions)
                _introducedActions = args[0].U;
        }
        if (offer == _offer && offer != 0)
        {
            if (opcode == WlDataOffer.Events.SourceActions)
                _sourceActions = args[0].U;
        }
        if (opcode != WlDataOffer.Events.Action || offer == 0)
            return;
        if (_data is not null && offer == _data.Offer)
            _data.CompositorAction = args[0].U;
        foreach (WaylandDragData open in _open)
        {
            if (open.Offer == offer)
                open.CompositorAction = args[0].U;
        }
    }

    public override void OnDeviceEvent(uint opcode, WlArgument* args)
    {
        switch (opcode)
        {
            case WlDataDevice.Events.Enter:
                OnEnter(args[0].U, args[1].O, Position(args[2], args[3]), args[4].O);
                return;
            case WlDataDevice.Events.Motion:
                OnMotion(Position(args[1], args[2]));
                return;
            case WlDataDevice.Events.Leave:
                OnLeave();
                return;
            case WlDataDevice.Events.Drop:
                OnDrop();
                return;
        }
    }

    private Point _position;

    private static Point Position(WlArgument x, WlArgument y) =>
        new((float)WaylandClient.FromFixed(x.I), (float)WaylandClient.FromFixed(y.I));

    private void OnEnter(uint serial, nint surface, Point position, nint offer)
    {
        LeaveCurrent(); // A missed leave.
        _position = position;
        if (offer == 0)
            return; // A drag without data: nothing to take.
        _offer = offer;
        _enterSerial = serial;
        string[] types = offer == _introduced ? [.. _introducedTypes] : [];
        _sourceActions = offer == _introduced ? _introducedActions : 0;
        if (offer == _introduced)
            _introduced = 0;
        // Accept the first type with data; a drag of this process whose formats stay in it offers only its token.
        _acceptType = types.Length > 0 ? types[0] : null;
        foreach (string type in types)
        {
            if (type != DragFormats.LocalToken)
            {
                _acceptType = type;
                break;
            }
        }
        _answered = false;

        WaylandWindow? window = _display.WindowOf(surface);
        if (window is null || !window.IsContentSurface(surface) || window.DropEvents is null || window.IsClosed)
        {
            Answer(DragEffects.None);
            return;
        }

        IPlatformDragSource? local = _outgoing is { } outgoing && Array.IndexOf(types, DragFormats.LocalToken) >= 0 ? outgoing : null;
        _window = window;
        _data = new WaylandDragData(this, offer, types, local);
        DragEffects effect = DragEffects.None;
        try
        {
            effect = window.DropEvents.DragEnter(_data, position, Allowed(_data), Modifiers(_data));
        }
        catch (Exception e)
        {
            Owner.ReportCallbackError(e);
        }
        Answer(effect);
    }

    private void OnMotion(Point position)
    {
        _position = position;
        if (_offer == 0)
            return;
        if (_window is not { DropEvents: { } events, IsClosed: false } || _data is null)
            return;
        DragEffects effect = DragEffects.None;
        try
        {
            effect = events.DragOver(position, Allowed(_data), Modifiers(_data));
        }
        catch (Exception e)
        {
            Owner.ReportCallbackError(e);
        }
        Answer(effect);
    }

    private void OnLeave() => LeaveCurrent();

    private void OnDrop()
    {
        if (_offer == 0)
            return;
        WaylandDragData? data = _data;
        WaylandWindow? window = _window;
        nint offer = _offer;
        // The leave that follows the drop must not end anything: the offer belongs to the data now.
        _offer = 0;
        _data = null;
        _window = null;
        if (data is null || window is not { DropEvents: { } events, IsClosed: false })
        {
            WlDataOffer.Destroy(offer);
            _display.Flush();
            return;
        }

        data.MarkDropped();
        _open.Add(data);
        _dropping = data;
        DragEffects effect = DragEffects.None;
        try
        {
            effect = events.Drop(_position, Allowed(data), Modifiers(data));
        }
        catch (Exception e)
        {
            Owner.ReportCallbackError(e);
        }
        _dropping = null;
        if (effect != DragEffects.None && (!_answered || effect != _answer))
        {
            _offer = offer; // Answer sends on the current offer.
            Answer(effect);
            _offer = 0;
        }
        data.Taken = effect != DragEffects.None && ToWayland(effect) != 0;
        if (data.IsDisposed)
            Release(data);
    }

    /// <summary>Ends the drag over the current surface without a drop, if there is one.</summary>
    private void LeaveCurrent()
    {
        nint offer = _offer;
        WaylandDragData? data = _data;
        WaylandWindow? window = _window;
        _offer = 0;
        _data = null;
        _window = null;
        if (offer == 0)
            return;
        if (data is null)
        {
            WlDataOffer.Destroy(offer); // Refused all along: nothing else holds it.
            _display.Flush();
            return;
        }
        if (window is { DropEvents: { } events, IsClosed: false })
        {
            try
            {
                events.DragLeave();
            }
            catch (Exception e)
            {
                Owner.ReportCallbackError(e);
            }
        }
        if (data.IsDisposed)
            Release(data);
    }

    /// <summary>Sends the target's answer for the current offer if it changed.</summary>
    private void Answer(DragEffects effect)
    {
        uint action = ToWayland(effect);
        if (effect != DragEffects.None && action == 0)
            effect = DragEffects.None; // Link: no Wayland action.
        if (_answered && effect == _answer)
            return;
        _answered = true;
        _answer = effect;
        if (_offer == 0)
            return;
        if (effect == DragEffects.None || _acceptType is null)
        {
            WlDataOffer.Accept(_offer, _enterSerial, null);
        }
        else
        {
            byte[] type = Utf8Z(_acceptType);
            fixed (byte* p = type)
                WlDataOffer.Accept(_offer, _enterSerial, p);
        }
        if (WaylandClient.ProxyGetVersion(_offer) >= 3)
            WlDataOffer.SetActions(_offer, action, action);
        _display.Flush();
    }

    /// <summary>The effects to pass to the core: the local source's narrowed by the keys, or the source's actions.</summary>
    private DragEffects Allowed(WaylandDragData data)
    {
        if (data.LocalSource is { } local)
            return DragFormats.Narrow(local.AllowedEffects & (DragEffects.Copy | DragEffects.Move), _seat.Modifiers);
        if (data.Offer != 0 && WaylandClient.ProxyGetVersion(data.Offer) < 3)
            return DragEffects.Copy; // No actions before version 3: a copy.
        return FromWayland(_sourceActions);
    }

    private KeyModifiers Modifiers(WaylandDragData data) => data.LocalSource is not null ? _seat.Modifiers : KeyModifiers.None;

    /// <summary>The data was disposed: end the offer if the drag no longer needs it.</summary>
    internal void OnDataDisposed(WaylandDragData data)
    {
        if (data == _data || data == _dropping)
            return; // Still over the window, or being dropped: the leave or the drop releases it.
        Release(data);
    }

    private void Release(WaylandDragData data)
    {
        _open.Remove(data);
        if (data.Offer == 0)
            return;
        nint offer = data.Offer;
        data.Offer = 0;
        // finish is a protocol error unless the drop was taken and the compositor chose copy or move.
        if (data.IsDropped && data.Taken && data.CompositorAction is WlDataDeviceManager.DndAction.Copy or WlDataDeviceManager.DndAction.Move &&
            WaylandClient.ProxyGetVersion(offer) >= 3)
        {
            WlDataOffer.Finish(offer);
        }
        WlDataOffer.Destroy(offer);
        _display.Flush();
    }

    /// <summary>Asks for one type of an offer through a pipe.</summary>
    internal Task<byte[]?> Receive(nint offer, string type, CancellationToken cancellationToken)
    {
        if (offer == 0)
            return Task.FromResult<byte[]?>(null);
        int* fds = stackalloc int[2];
        if (Libc.pipe2(fds, Libc.O_CLOEXEC) != 0)
            return Task.FromResult<byte[]?>(null);
        byte[] mime = Utf8Z(type);
        fixed (byte* p = mime)
            WlDataOffer.Receive(offer, p, fds[1]);
        _display.Flush();
        Libc.close(fds[1]);
        return new DragPipeReader(Owner, fds[0], cancellationToken).Task;
    }

    // ---- Dragging ----

    /// <summary>Starts a drag from the press in progress on <paramref name="window"/>.</summary>
    public void StartDrag(WaylandWindow window, IPlatformDragSource source, in DragImage image)
    {
        if (_outgoing is not null)
            EndOutgoing(DragEffects.None); // A drag that never ended.
        uint actions = ToWayland(source.AllowedEffects & DragEffects.Copy) | ToWayland(source.AllowedEffects & DragEffects.Move);
        nint device = _clipboard.Device;
        // Before version 3 a drag reports no end (dnd_finished), so it is not started.
        if (_display.DataDeviceManager == 0 || device == 0 || window.IsClosed || window.ContentSurface == 0 || actions == 0 ||
            WaylandClient.ProxyGetVersion(_display.DataDeviceManager) < 3)
        {
            source.Ended(DragEffects.None);
            return;
        }

        _outgoing = source;
        _outgoingHeard = false;
        _outgoingAction = 0;
        _source = WlDataDeviceManager.CreateDataSource(_display.DataDeviceManager);
        Listen(_source);
        _outgoingTypes = DragFormats.TypesOf(source, Array.IndexOf(source.Formats, DataFormat.Files) >= 0 && FileTransfer.IsAvailable(Owner));
        foreach ((string type, _) in _outgoingTypes)
        {
            byte[] mime = Utf8Z(type);
            fixed (byte* p = mime)
                WlDataSource.Offer(_source, p);
        }
        if (WaylandClient.ProxyGetVersion(_source) >= 3)
            WlDataSource.SetActions(_source, actions);

        if (!image.IsEmpty && _display.Compositor != 0 && _display.Shm != 0)
            _icon = WlCompositor.CreateSurface(_display.Compositor);
        WlDataDevice.StartDrag(device, _source, window.ContentSurface, _icon, _seat.PressSerial);
        if (_icon != 0)
            ShowIcon(image);
        _display.Flush();
    }

    /// <summary>Fills the icon surface with the image (premultiplied RGBA to <c>ARGB8888</c>) and places its hotspot under the pointer.</summary>
    private void ShowIcon(in DragImage image)
    {
        int width = image.Size.Width, height = image.Size.Height;
        int stride = width * 4;
        int size = stride * height;
        byte* name = stackalloc byte[] { (byte)'f', (byte)'u', (byte)'j', (byte)'u', (byte)'-', (byte)'d', (byte)'r', (byte)'a', (byte)'g', 0 };
        int fd = Libc.memfd_create(name, Libc.MFD_CLOEXEC);
        if (fd < 0 || Libc.ftruncate(fd, size) != 0)
        {
            if (fd >= 0)
                Libc.close(fd);
            return;
        }
        nint map = Libc.mmap(null, (nuint)size, Libc.PROT_READ | Libc.PROT_WRITE, Libc.MAP_SHARED, fd, 0);
        if (map == Libc.MAP_FAILED)
        {
            Libc.close(fd);
            return;
        }
        ToArgb(image.Pixels, new Span<byte>((void*)map, size));
        Libc.munmap((void*)map, (nuint)size);
        nint pool = WlShm.CreatePool(_display.Shm, fd, size);
        _iconBuffer = WlShmPool.CreateBuffer(pool, 0, width, height, stride, WlShm.Format.Argb8888);
        WlShmPool.Destroy(pool);
        Libc.close(fd);

        // The surface's size in logical pixels: an integer scale as the buffer scale, a fractional one through the viewporter.
        float scale = image.Scale > 0 ? image.Scale : 1;
        int whole = (int)MathF.Round(scale);
        if (MathF.Abs(scale - whole) < 0.01f && whole >= 1)
        {
            if (whole > 1)
                WlSurface.SetBufferScale(_icon, whole);
        }
        else if (_display.Viewporter != 0)
        {
            _iconViewport = WpViewporter.GetViewport(_display.Viewporter, _icon);
            WpViewport.SetDestination(_iconViewport, Math.Max(1, (int)MathF.Round(width / scale)), Math.Max(1, (int)MathF.Round(height / scale)));
        }
        int dx = -(int)MathF.Round(image.Hotspot.X), dy = -(int)MathF.Round(image.Hotspot.Y);
        if (WaylandClient.ProxyGetVersion(_icon) >= 5)
        {
            WlSurface.Offset(_icon, dx, dy);
            WlSurface.Attach(_icon, _iconBuffer, 0, 0);
        }
        else
        {
            WlSurface.Attach(_icon, _iconBuffer, dx, dy);
        }
        WlSurface.DamageBuffer(_icon, 0, 0, width, height);
        WlSurface.Commit(_icon);
    }

    /// <summary>Premultiplied RGBA rows to little-endian <c>ARGB8888</c> (bytes B, G, R, A).</summary>
    internal static void ToArgb(ReadOnlySpan<byte> rgba, Span<byte> argb)
    {
        int n = Math.Min(rgba.Length, argb.Length) & ~3;
        for (int i = 0; i < n; i += 4)
        {
            argb[i] = rgba[i + 2];
            argb[i + 1] = rgba[i + 1];
            argb[i + 2] = rgba[i];
            argb[i + 3] = rgba[i + 3];
        }
    }

    public override void OnButtonReleased()
    {
        // The compositor delivers no release (or touch up) to a window once it runs the drag: this press never became one.
        if (_outgoing is not null && !_outgoingHeard)
            EndOutgoing(DragEffects.None);
    }

    protected override void OnEvent(nint proxy, uint opcode, WlArgument* args)
    {
        if (proxy != _source || _source == 0)
            return;
        _outgoingHeard = true;
        switch (opcode)
        {
            case WlDataSource.Events.Send:
            {
                int fd = args[1].H;
                string type = Encoding.UTF8.GetString(args[0].S, (int)Libc.strlen(args[0].S));
                byte[]? bytes = null;
                foreach ((string offered, DataFormat format) in _outgoingTypes)
                {
                    if (offered != type || type == DragFormats.LocalToken || _outgoing is not { } source)
                        continue;
                    if (type == FileTransfer.Type && source.Provide(format) is string[] paths)
                    {
                        // The descriptor stays open until the portal has given the key.
                        FileTransfer.Start(Owner, paths, key =>
                        {
                            if (key is null)
                                Libc.close(fd);
                            else
                                _ = new DragPipeWriter(Owner, fd, key);
                        });
                        return;
                    }
                    bytes = DragFormats.Encode(format, type, source.Provide(format));
                    break;
                }
                if (bytes is null)
                    Libc.close(fd);
                else
                    _ = new DragPipeWriter(Owner, fd, bytes);
                return;
            }
            case WlDataSource.Events.Action:
                _outgoingAction = args[0].U;
                return;
            case WlDataSource.Events.Cancelled:
                EndOutgoing(DragEffects.None);
                return;
            case WlDataSource.Events.DndFinished:
                EndOutgoing(FromWayland(_outgoingAction));
                return;
        }
    }

    /// <summary>Ends the drag this process started, once: destroys its source and icon and tells the core.</summary>
    private void EndOutgoing(DragEffects effect)
    {
        IPlatformDragSource? source = _outgoing;
        _outgoing = null;
        if (_source != 0)
            WlDataSource.Destroy(_source);
        _source = 0;
        if (_iconViewport != 0)
            WpViewport.Destroy(_iconViewport);
        _iconViewport = 0;
        if (_icon != 0)
            WlSurface.Destroy(_icon);
        _icon = 0;
        if (_iconBuffer != 0)
            WlBuffer.Destroy(_iconBuffer);
        _iconBuffer = 0;
        _outgoingTypes = [];
        _display.Flush();
        if (source is null)
            return;
        try
        {
            source.Ended(effect);
        }
        catch (Exception e)
        {
            Owner.ReportCallbackError(e);
        }
    }

    public override void Dispose()
    {
        EndOutgoing(DragEffects.None);
        nint offer = _offer;
        _offer = 0;
        _window = null;
        if (_data is { } data)
        {
            _data = null;
            Release(data); // The data's offer is the current one.
        }
        else if (offer != 0)
        {
            WlDataOffer.Destroy(offer);
        }
        while (_open.Count > 0)
            Release(_open[^1]);
        ReleaseHandle();
    }

    // ---- Effects ----

    internal static uint ToWayland(DragEffects effect) =>
        (effect & DragEffects.Copy) != 0 ? WlDataDeviceManager.DndAction.Copy
        : (effect & DragEffects.Move) != 0 ? WlDataDeviceManager.DndAction.Move
        : WlDataDeviceManager.DndAction.None;

    internal static DragEffects FromWayland(uint actions) =>
        ((actions & WlDataDeviceManager.DndAction.Copy) != 0 ? DragEffects.Copy : DragEffects.None) |
        ((actions & WlDataDeviceManager.DndAction.Move) != 0 ? DragEffects.Move : DragEffects.None);

    private static byte[] Utf8Z(string text)
    {
        byte[] bytes = new byte[Encoding.UTF8.GetByteCount(text) + 1];
        Encoding.UTF8.GetBytes(text, bytes);
        return bytes;
    }
}

/// <summary>The data of a drag over a Wayland window: its <c>wl_data_offer</c>, read through pipes.</summary>
internal sealed class WaylandDragData(WaylandDragDrop owner, nint offer, string[] types, IPlatformDragSource? local) : LinuxDragData(types, local)
{
    /// <summary>The offer; zero once finished or destroyed.</summary>
    public nint Offer { get; set; } = offer;

    /// <summary>The action the compositor chose last (<c>wl_data_offer.action</c>).</summary>
    public uint CompositorAction { get; set; }

    /// <summary>Whether the drop was taken with an action, so that the transfer ends with <c>finish</c>.</summary>
    public bool Taken { get; set; }

    protected override LinuxPlatform Platform => owner.Platform;

    protected override Task<byte[]?> ReadBytesAsync(string type, CancellationToken cancellationToken) =>
        owner.Receive(Offer, type, cancellationToken);

    protected override void OnDisposed() => owner.OnDataDisposed(this);
}
