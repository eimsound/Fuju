using System.Text;
using Fuju.Linux.Interop;
using Fuju.Linux.Platform;
using Fuju.Linux.Portal;
using Fuju.Linux.X11.Interop;
using Fuju.Platform;

namespace Fuju.Linux.X11;

/// <summary>
/// XDND (version 5) for every window of an X display: drags from any client over windows that take drops, and the
/// drag loop of the drags this process starts.
/// </summary>
/// <remarks>
/// <para>
/// <b>Dropping.</b> A window that takes drops carries <c>XdndAware</c> (version 5). A source's <c>XdndEnter</c> names up
/// to three types, or all of them in its <c>XdndTypeList</c>; each <c>XdndPosition</c> (root coordinates in device
/// pixels, converted to the window's logical pixels) is answered with an <c>XdndStatus</c> carrying the core's effect as
/// the action, and <c>XdndLeave</c> or <c>XdndDrop</c> end the drag. Data is read after the drop by converting
/// <c>XdndSelection</c> to the type's atom at the drop's time, one conversion at a time, with <c>INCR</c> transfers and a
/// time-out of three seconds; <c>XdndFinished</c> (with the effect, or refused) goes out when the core disposes the data,
/// or at once for a refused drop.
/// </para>
/// <para>
/// <b>Direct save.</b> A source whose file is not on the disk (a mail's attachment, a picture on a web page, a file inside
/// an archive) offers <c>XdndDirectSave0</c>, with the file's name in the property of that name on its window. A read of
/// files puts the address of a file in a temporary folder there and converts the selection to that type: the source writes
/// the file and answers <c>S</c>, or <c>F</c> when it cannot, after which <c>application/octet-stream</c> gives the
/// contents if it is offered.
/// </para>
/// <para>
/// <b>Effects.</b> An XDND source proposes one action with each position, already chosen from its modifier keys; the
/// core is offered that one (all of the source's <c>XdndActionList</c> when it proposes ask). A drag of this process is
/// offered its source's effects narrowed by the keys (<see cref="DragFormats.Narrow"/>). The keys come from the XKB
/// state, which follows the keyboard while another client has it grabbed.
/// </para>
/// <para>
/// <b>Dragging.</b> <see cref="StartDrag"/> owns <c>XdndSelection</c> on a hidden window of the platform's, which
/// carries the type and action lists, and runs the drag loop itself: the pointer is grabbed through XInput 2 on the
/// pressed window (replacing the press's own grab) and the keyboard through the core protocol, for Escape. The target
/// under the pointer is the top-level window in the stacking order of the root's children (read once when the drag
/// starts) whose subtree holds an <c>XdndAware</c> window; positions wait for the previous status, as the protocol
/// requires. Releasing over a target that accepted sends <c>XdndDrop</c> and the drag ends with the action of its
/// <c>XdndFinished</c> (or none after five seconds); releasing elsewhere, Escape, or a drag whose button was already
/// up end it as none. Conversions of the selection are answered from the source's <see cref="IPlatformDragSource.Provide"/>,
/// with <c>INCR</c> beyond a quarter of the maximum request.
/// </para>
/// <para>
/// <b>The drag image</b> is an override-redirect window of type <c>_NET_WM_WINDOW_TYPE_DND</c> whose background is the
/// image, moved with the pointer so that its hotspot stays under it. With a compositing manager (an owner of
/// <c>_NET_WM_CM_S&lt;n&gt;</c>) it has a 32-bit visual and its alpha blends; without one the image is laid over white
/// on the screen's own visual, since an ARGB window would show black where it is transparent.
/// </para>
/// <para>
/// <b>Within the process.</b> A drag whose source window is the platform's own hidden window is this process's drag,
/// and its data comes from the source object.
/// </para>
/// <para>
/// <b>The threshold</b> is XSETTINGS' <c>Net/DndDragThreshold</c> (what GNOME's, Xfce's and KDE's settings daemons
/// publish as GTK's <c>gtk-dnd-drag-threshold</c>), taken as logical pixels as GTK takes it, and followed when it
/// changes; without a settings daemon it is <see cref="LinuxDragThreshold.Default"/>.
/// </para>
/// </remarks>
internal sealed unsafe class X11DragDrop : X11DragHook
{
    private const int ConversionTimeout = 3000; // Ours: a protocol wait for the source's data.
    private const int DirectSaveTimeout = 60_000; // Ours: the source writes the whole file before it answers, perhaps after a download.
    private const int FinishTimeout = 5000; // Ours: a protocol wait for the target's XdndFinished.
    private const uint XkEscape = 0xff1b;

    private readonly X11Display _display;
    private readonly nint _connection;
    private readonly uint _window;
    private readonly Dictionary<uint, string> _names = [];
    private readonly Dictionary<string, uint> _atoms = [];
    private readonly TimerSource _conversionTimer;
    private readonly TimerSource _finishTimer;
    private float _threshold = -1;
    private bool _disposed;

    private readonly uint _xdndAware, _xdndEnter, _xdndPosition, _xdndStatus, _xdndLeave, _xdndDrop, _xdndFinished;
    private readonly uint _xdndSelection, _xdndTypeList, _xdndActionList, _property;
    private readonly uint _actionCopy, _actionMove, _actionLink, _actionAsk;
    private readonly uint _windowTypeDnd;

    // The drag over one of the platform's windows.
    private Incoming? _incoming;
    private X11DragData? _dropping;

    private sealed class Incoming
    {
        public uint Source;
        public uint Version;
        public X11Window? Window; // Null: refused (the window takes no drops).
        public X11DragData? Data;
        public bool Entered;
        public uint Action;
        public uint Time;
        public Point Position;
        public DragEffects ActionList = (DragEffects)0xFF; // Read once, when the source asks.
    }

    // Conversions of a dropped drag's selection, one at a time.
    private readonly Queue<Conversion> _conversions = new();
    private Conversion? _converting;

    private sealed class Conversion
    {
        public X11DragDrop Owner = null!;
        public X11DragData Data = null!;
        public uint Target;
        public int Timeout;
        public TaskCompletionSource<byte[]?> Completion = null!;
        public CancellationTokenRegistration Registration;
        public bool Incremental;
        public List<byte>? Incoming;
        public bool Cancelled;
    }

    // The drag this process started.
    private IPlatformDragSource? _outgoing;
    private X11Window? _grabWindow;
    private ushort _pointerDevice;
    private (string Type, DataFormat Format)[] _outgoingTypes = [];
    private uint[] _outgoingAtoms = [];
    private uint _target, _targetVersion;
    private bool _statusPending, _positionPending, _releasePending, _dropSent, _accepted;
    private uint _statusAction;
    private int _rootX, _rootY;
    private uint _time;
    private KeyModifiers _modifiers;
    private CursorShape _cursor;
    private uint[] _toplevels = [];
    private Rect[] _toplevelBounds = [];
    private readonly Dictionary<uint, (uint Window, uint Version)> _awareByToplevel = [];
    private uint _image, _imagePixmap, _imageColormap;
    private int _hotX, _hotY;
    private readonly List<Transfer> _transfers = [];

    private sealed class Transfer
    {
        public uint Requestor;
        public uint Property;
        public uint Type;
        public byte[] Data = [];
        public int Offset;
    }

    private X11DragDrop(X11Display display)
    {
        _display = display;
        _connection = display.Connection;
        ReadOnlySpan<string> names =
        [
            "XdndAware", "XdndEnter", "XdndPosition", "XdndStatus", "XdndLeave", "XdndDrop", "XdndFinished", "XdndSelection",
            "XdndTypeList", "XdndActionList", "FUJU_XDND", "XdndActionCopy", "XdndActionMove", "XdndActionLink", "XdndActionAsk",
            "_NET_WM_WINDOW_TYPE_DND",
        ];
        Span<uint> atoms = stackalloc uint[names.Length];
        InternAll(names, atoms);
        int n = 0;
        _xdndAware = atoms[n++];
        _xdndEnter = atoms[n++];
        _xdndPosition = atoms[n++];
        _xdndStatus = atoms[n++];
        _xdndLeave = atoms[n++];
        _xdndDrop = atoms[n++];
        _xdndFinished = atoms[n++];
        _xdndSelection = atoms[n++];
        _xdndTypeList = atoms[n++];
        _xdndActionList = atoms[n++];
        _property = atoms[n++];
        _actionCopy = atoms[n++];
        _actionMove = atoms[n++];
        _actionLink = atoms[n++];
        _actionAsk = atoms[n++];
        _windowTypeDnd = atoms[n++];

        _window = Xcb.GenerateId(_connection);
        uint mask = Xcb.EventMaskPropertyChange;
        Xcb.CreateWindow(_connection, 0, _window, display.Root, -1, -1, 1, 1, 0, Xcb.WindowClassInputOnly, 0, Xcb.CwEventMask, &mask);
        _conversionTimer = new TimerSource(display.Platform.Loop, _ => CompleteConversion(null));
        _finishTimer = new TimerSource(display.Platform.Loop, _ => EndOutgoing(DragEffects.None));
        display.Flush();
    }

    /// <summary>The display's drag and drop, created on first use; null when libxcb lacks a request it needs.</summary>
    public static X11DragDrop? For(X11Display display)
    {
        if (display.DragHook is X11DragDrop existing)
            return existing;
        if (!XcbDragDrop.Load())
            return null;
        var dragDrop = new X11DragDrop(display);
        display.DragHook = dragDrop;
        return dragDrop;
    }

    /// <summary>The platform.</summary>
    internal LinuxPlatform Platform => _display.Platform;

    /// <summary>The drag this process is running, for tests.</summary>
    internal IPlatformDragSource? Outgoing => _outgoing;

    /// <summary>The drag image's window while a drag runs, or 0, for tests.</summary>
    internal uint ImageWindow => _image;

    /// <inheritdoc cref="IPlatformDragDrop.DragThreshold"/>
    public float DragThreshold
    {
        get
        {
            if (_threshold < 0)
                _threshold = ReadThreshold();
            return _threshold;
        }
    }

    private float ReadThreshold()
    {
        uint owner = _display.SelectionOwner(_display.Atoms.XSettingsSelection);
        if (owner != 0 && _display.ReadProperty(owner, _display.Atoms.XSettingsSettings, _display.Atoms.XSettingsSettings, out _) is { } settings &&
            X11Display.XSettingsInteger(settings, "Net/DndDragThreshold"u8) is int pixels and > 0)
        {
            return pixels;
        }
        return LinuxDragThreshold.Default;
    }

    /// <summary>Marks a window as a drop target.</summary>
    public void MakeAware(uint window)
    {
        uint version = 5;
        _display.SetProperty(window, _xdndAware, Xcb.AtomAtom, 32, 1, &version);
        _display.Flush();
    }

    // ---- Events ----

    public override bool OnEvent(XcbGenericEvent* e, byte type)
    {
        if (_outgoing is not null && _grabWindow is { IsClosed: true })
            EndOutgoing(DragEffects.None); // The grab went with its window.
        switch (type)
        {
            case Xcb.ClientMessage:
                return OnClientMessage((XcbClientMessageEvent*)e);
            case Xcb.SelectionRequest:
                return OnSelectionRequest((XcbSelectionRequestEvent*)e);
            case Xcb.SelectionNotify:
                return OnSelectionNotify((XcbSelectionNotifyEvent*)e);
            case Xcb.PropertyNotify:
                OnPropertyNotify((XcbPropertyNotifyEvent*)e);
                return false; // The clipboard and the windows follow properties too.
            // Input belongs to the drag loop only while it holds the grabs: once the drop is sent, the application has
            // it back while the target takes the data.
            case Xcb.KeyPress:
            case Xcb.KeyRelease:
                return _outgoing is not null && !_dropSent && OnDragKey((XcbKeyPressEvent*)e, type == Xcb.KeyPress);
            case Xcb.GeGeneric:
                return _outgoing is not null && !_dropSent && ((XcbGeGenericEvent*)e)->Extension == _display.XiOpcode && OnDragPointer((XiDeviceEvent*)e);
        }
        return false;
    }

    private bool OnClientMessage(XcbClientMessageEvent* m)
    {
        if (m->Format != 32)
            return false;
        uint type = m->Type;
        if (type == _xdndEnter)
            OnEnter(m);
        else if (type == _xdndPosition)
            OnPosition(m);
        else if (type == _xdndLeave)
            OnLeave(m->Data32[0]);
        else if (type == _xdndDrop)
            OnDrop(m);
        else if (type == _xdndStatus && m->Window == _window)
            OnStatus(m);
        else if (type == _xdndFinished && m->Window == _window)
            OnFinished(m);
        else
            return false;
        return true;
    }

    private void OnPropertyNotify(XcbPropertyNotifyEvent* e)
    {
        if (e->Atom == _display.Atoms.XSettingsSettings)
            _threshold = -1; // Read again when next asked.

        if (e->Window == _window)
        {
            if (_converting is { Incremental: true } conversion && e->Atom == _property && e->State == Xcb.PropertyNewValue)
            {
                byte[]? chunk = _display.ReadProperty(_window, _property, Xcb.AtomAny, out _, delete: true);
                _display.Flush();
                if (chunk is null || chunk.Length == 0)
                {
                    CompleteConversion(conversion.Incoming?.ToArray() ?? []);
                    return;
                }
                conversion.Incoming?.AddRange(chunk);
                _conversionTimer.Start(ConversionTimeout, 0);
            }
            return;
        }

        if (e->State != Xcb.PropertyDelete)
            return;
        for (int i = 0; i < _transfers.Count; i++)
        {
            Transfer transfer = _transfers[i];
            if (transfer.Requestor != e->Window || transfer.Property != e->Atom)
                continue;
            int chunk = Math.Min(ChunkSize, transfer.Data.Length - transfer.Offset);
            fixed (byte* p = transfer.Data)
                _display.SetProperty(transfer.Requestor, transfer.Property, transfer.Type, 8, (uint)chunk, p + transfer.Offset);
            transfer.Offset += chunk;
            if (chunk == 0)
                _transfers.RemoveAt(i); // The empty property ends the transfer.
            _display.Flush();
            return;
        }
    }

    // ---- Dropping ----

    private void OnEnter(XcbClientMessageEvent* m)
    {
        uint source = m->Data32[0];
        if (_incoming is { } previous)
            EndIncoming(previous, leave: true); // A missed leave.

        X11Window? window = _display.WindowById(m->Window);
        var incoming = new Incoming { Source = source, Version = m->Data32[1] >> 24 };
        _incoming = incoming;
        if (window is null || window.DropEvents is null || window.IsClosed)
            return;

        uint[] atoms;
        if ((m->Data32[1] & 1) != 0)
        {
            byte[]? list = _display.ReadProperty(source, _xdndTypeList, Xcb.AtomAtom, out _);
            atoms = list is null ? [] : System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(list).ToArray();
        }
        else
        {
            int count = 0;
            for (int i = 2; i < 5; i++)
            {
                if (m->Data32[i] != 0)
                    count++;
            }
            atoms = new uint[count];
            count = 0;
            for (int i = 2; i < 5; i++)
            {
                if (m->Data32[i] != 0)
                    atoms[count++] = m->Data32[i];
            }
        }
        string[] types = Names(atoms);
        IPlatformDragSource? local = source == _window ? _outgoing : null;
        incoming.Window = window;
        incoming.Data = new X11DragData(this, types, local);
    }

    private void OnPosition(XcbClientMessageEvent* m)
    {
        uint source = m->Data32[0];
        Incoming? incoming = _incoming;
        if (incoming is null || incoming.Source != source || incoming.Window is not { DropEvents: { } events, IsClosed: false } window || incoming.Data is null)
        {
            SendStatus(source, m->Window, DragEffects.None);
            return;
        }

        incoming.Action = m->Data32[4];
        incoming.Time = m->Data32[3];
        short rootX = (short)(m->Data32[2] >> 16), rootY = (short)(m->Data32[2] & 0xFFFF);
        XcbGenericError* error = null;
        XcbTranslateCoordinatesReply* reply = XcbWindowing.TranslateCoordinatesReply(_connection,
            XcbWindowing.TranslateCoordinates(_connection, _display.Root, window.Id, rootX, rootY), &error);
        if (reply != null)
        {
            float scale = _display.Scale;
            incoming.Position = new Point(reply->DstX / scale, reply->DstY / scale);
            Libc.free(reply);
        }
        Libc.free(error);

        DragEffects effect = DragEffects.None;
        try
        {
            effect = incoming.Entered
                ? events.DragOver(incoming.Position, Allowed(incoming), Modifiers())
                : events.DragEnter(incoming.Data, incoming.Position, Allowed(incoming), Modifiers());
        }
        catch (Exception e)
        {
            _display.Platform.ReportCallbackError(e);
        }
        incoming.Entered = true;
        SendStatus(source, window.Id, effect);
    }

    private void OnLeave(uint source)
    {
        if (_incoming is { } incoming && incoming.Source == source)
            EndIncoming(incoming, leave: true);
    }

    private void OnDrop(XcbClientMessageEvent* m)
    {
        uint source = m->Data32[0];
        Incoming? incoming = _incoming;
        if (incoming is null || incoming.Source != source)
        {
            SendFinished(source, m->Window, 5, DragEffects.None);
            return;
        }
        _incoming = null;
        X11DragData? data = incoming.Data;
        if (data is null || !incoming.Entered || incoming.Window is not { DropEvents: { } events, IsClosed: false } window)
        {
            SendFinished(source, m->Window, incoming.Version, DragEffects.None);
            if (data is not null)
                EndIncoming(incoming, leave: incoming.Entered && incoming.Window is { IsClosed: false });
            return;
        }

        data.MarkDropped();
        data.Source = source;
        data.Target = window.Id;
        data.Version = incoming.Version;
        data.DropTime = m->Data32[2];
        _dropping = data;
        DragEffects effect = DragEffects.None;
        try
        {
            effect = events.Drop(incoming.Position, Allowed(incoming), Modifiers());
        }
        catch (Exception e)
        {
            _display.Platform.ReportCallbackError(e);
        }
        _dropping = null;
        data.Effect = effect;
        if (effect == DragEffects.None || data.IsDisposed)
            Finish(data);
    }

    /// <summary>Ends the drag over a window without a drop.</summary>
    private void EndIncoming(Incoming incoming, bool leave)
    {
        if (_incoming == incoming)
            _incoming = null;
        if (leave && incoming.Entered && incoming.Window is { DropEvents: { } events, IsClosed: false })
        {
            try
            {
                events.DragLeave();
            }
            catch (Exception e)
            {
                _display.Platform.ReportCallbackError(e);
            }
        }
        if (incoming.Data is { } data)
            CancelConversions(data);
    }

    private DragEffects Allowed(Incoming incoming)
    {
        if (incoming.Data?.LocalSource is { } local)
            return DragFormats.Narrow(local.AllowedEffects, Modifiers());
        if (incoming.Action == _actionAsk)
        {
            if (incoming.ActionList == (DragEffects)0xFF)
            {
                byte[]? list = _display.ReadProperty(incoming.Source, _xdndActionList, Xcb.AtomAtom, out _);
                DragEffects effects = DragEffects.None;
                if (list is not null)
                {
                    foreach (uint action in System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(list))
                        effects |= FromAction(action);
                }
                incoming.ActionList = effects;
            }
            return incoming.ActionList;
        }
        DragEffects proposed = FromAction(incoming.Action);
        return proposed == DragEffects.None ? DragEffects.Copy : proposed; // A private action: offered as a copy.
    }

    private KeyModifiers Modifiers() => _display.Keyboard?.Modifiers ?? KeyModifiers.None;

    private void SendStatus(uint source, uint target, DragEffects effect)
    {
        uint action = ToAction(effect);
        // Bit 1: send positions within the window too (no rectangle to stay quiet in).
        _display.SendClientMessage(source, source, _xdndStatus, 0, target, (action != 0 ? 1u : 0u) | 2u, 0, 0, action);
        _display.Flush();
    }

    private void SendFinished(uint source, uint target, uint version, DragEffects effect)
    {
        uint action = ToAction(effect);
        if (version >= 5)
            _display.SendClientMessage(source, source, _xdndFinished, 0, target, action != 0 ? 1u : 0u, action);
        else
            _display.SendClientMessage(source, source, _xdndFinished, 0, target);
        _display.Flush();
    }

    /// <summary>The core disposed the data: finish the drop unless it is still over a window or being dropped.</summary>
    internal void OnDataDisposed(X11DragData data)
    {
        CancelConversions(data);
        if (data == _dropping || data == _incoming?.Data)
            return;
        Finish(data);
    }

    private void Finish(X11DragData data)
    {
        if (!data.IsDropped || data.FinishSent)
            return;
        data.FinishSent = true;
        SendFinished(data.Source, data.Target, data.Version, data.Effect);
    }

    // ---- Conversions ----

    /// <summary>Converts the dropped drag's selection to one type; completes with its bytes, or null.</summary>
    internal Task<byte[]?> Convert(X11DragData data, string type, CancellationToken cancellationToken, int timeout = ConversionTimeout)
    {
        if (data.FinishSent)
            return Task.FromResult<byte[]?>(null);
        var conversion = new Conversion
        {
            Owner = this,
            Data = data,
            Target = Intern(type),
            Timeout = timeout,
            Completion = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously),
        };
        if (cancellationToken.CanBeCanceled)
        {
            conversion.Registration = cancellationToken.Register(static state =>
            {
                var c = (Conversion)state!;
                c.Owner._display.Platform.Post(() => c.Owner.CancelConversion(c)); // The connection belongs to the UI thread.
            }, conversion);
        }
        _conversions.Enqueue(conversion);
        if (_converting is null)
            StartConversion();
        return conversion.Completion.Task;
    }

    /// <summary>The name of the file a dropped drag's source would write itself (<see cref="DragFormats.DirectSave"/>); null when it gives none.</summary>
    internal string? DirectSaveName(X11DragData data) =>
        !data.FinishSent && _display.ReadProperty(data.Source, Intern(DragFormats.DirectSave), Xcb.AtomAny, out _) is { Length: > 0 } name
            ? Encoding.UTF8.GetString(name).TrimEnd('\0') : null;

    /// <summary>Tells the source where to write its file, then asks it to; its answer (<c>S</c>, <c>F</c> or <c>E</c>), or null.</summary>
    internal Task<byte[]?> SaveDirectly(X11DragData data, string path, CancellationToken cancellationToken)
    {
        SetText(data.Source, Intern(DragFormats.DirectSave), Intern(DragFormats.TextPlain), DragFormats.FileUri(path));
        return Convert(data, DragFormats.DirectSave, cancellationToken, DirectSaveTimeout);
    }

    private void SetText(uint window, uint property, uint type, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        fixed (byte* p = bytes)
            _display.SetProperty(window, property, type, 8, (uint)bytes.Length, p);
        _display.Flush();
    }

    private void StartConversion()
    {
        while (_converting is null && _conversions.TryDequeue(out Conversion? next))
        {
            if (next.Cancelled)
                continue;
            _converting = next;
            Xcb.ConvertSelection(_connection, _window, _xdndSelection, next.Target, _property, next.Data.DropTime);
            _display.Flush();
            _conversionTimer.Start(next.Timeout, 0);
        }
    }

    private bool OnSelectionNotify(XcbSelectionNotifyEvent* e)
    {
        if (e->Requestor != _window || e->Selection != _xdndSelection)
            return false;
        if (_converting is not { } conversion)
            return true;
        if (e->Property == Xcb.AtomNone)
        {
            CompleteConversion(null);
            return true;
        }
        byte[]? data = _display.ReadProperty(_window, e->Property, Xcb.AtomAny, out uint actualType, delete: true);
        _display.Flush();
        if (actualType == _display.Atoms.Incr)
        {
            conversion.Incremental = true; // Deleting the property above started the transfer.
            conversion.Incoming = [];
            _conversionTimer.Start(ConversionTimeout, 0);
            return true;
        }
        CompleteConversion(data ?? []);
        return true;
    }

    private void CompleteConversion(byte[]? bytes)
    {
        _conversionTimer.Stop();
        Conversion? conversion = _converting;
        _converting = null;
        if (conversion is not null)
        {
            conversion.Registration.Dispose();
            conversion.Completion.TrySetResult(bytes);
        }
        StartConversion();
    }

    private void CancelConversion(Conversion conversion)
    {
        conversion.Cancelled = true;
        conversion.Registration.Dispose();
        conversion.Completion.TrySetCanceled();
        if (_converting == conversion)
            CompleteConversion(null);
    }

    private void CancelConversions(X11DragData data)
    {
        if (_converting is { } current && current.Data == data)
            CancelConversion(current);
        foreach (Conversion queued in _conversions)
        {
            if (queued.Data == data && !queued.Cancelled)
            {
                queued.Cancelled = true;
                queued.Registration.Dispose();
                queued.Completion.TrySetCanceled();
            }
        }
    }

    // ---- Dragging ----

    /// <summary>Starts the drag loop from the press in progress on <paramref name="window"/>.</summary>
    public void StartDrag(X11Window window, IPlatformDragSource source, in DragImage image)
    {
        if (_outgoing is not null)
            EndOutgoing(DragEffects.None); // A drag that never ended.
        DragEffects allowed = source.AllowedEffects & (DragEffects.Copy | DragEffects.Move | DragEffects.Link);
        if (allowed == DragEffects.None || window.IsClosed)
        {
            source.Ended(DragEffects.None);
            return;
        }

        _outgoing = source;
        _grabWindow = window;
        _target = _targetVersion = 0;
        _statusPending = _positionPending = _releasePending = _dropSent = _accepted = false;
        _outgoingTypes = DragFormats.TypesOf(source, Array.IndexOf(source.Formats, DataFormat.Files) >= 0 && FileTransfer.IsAvailable(Platform));
        _outgoingAtoms = new uint[_outgoingTypes.Length];
        for (int i = 0; i < _outgoingTypes.Length; i++)
            _outgoingAtoms[i] = Intern(_outgoingTypes[i].Type);
        fixed (uint* atoms = _outgoingAtoms)
            _display.SetProperty(_window, _xdndTypeList, Xcb.AtomAtom, 32, (uint)_outgoingAtoms.Length, atoms);
        uint* actions = stackalloc uint[3];
        uint actionCount = 0;
        if ((allowed & DragEffects.Copy) != 0)
            actions[actionCount++] = _actionCopy;
        if ((allowed & DragEffects.Move) != 0)
            actions[actionCount++] = _actionMove;
        if ((allowed & DragEffects.Link) != 0)
            actions[actionCount++] = _actionLink;
        _display.SetProperty(_window, _xdndActionList, Xcb.AtomAtom, 32, actionCount, actions);

        uint time = _display.LastInputTime;
        Xcb.SetSelectionOwner(_connection, _window, _xdndSelection, time);

        // The pointer through XInput 2, which replaces the press's own (XInput 2) grab; the keyboard for Escape.
        _pointerDevice = _display.LastPressDevice != 0 ? _display.LastPressDevice : (ushort)2;
        _cursor = CursorShape.Grabbing;
        if (!Grab(window.Id, time, _cursor))
        {
            EndOutgoing(DragEffects.None);
            return;
        }
        XcbGenericError* error = null;
        Libc.free(XcbDragDrop.GrabKeyboardReply(_connection,
            XcbDragDrop.GrabKeyboard(_connection, 0, window.Id, time, XcbDragDrop.GrabModeAsync, XcbDragDrop.GrabModeAsync), &error));
        Libc.free(error);

        // A quick flick: the button is already up, so no release will come.
        error = null;
        XcbQueryPointerReply* pointer = XcbDragDrop.QueryPointerReply(_connection, XcbDragDrop.QueryPointer(_connection, _display.Root), &error);
        Libc.free(error);
        if (pointer == null || (pointer->Mask & XcbDragDrop.Button1Mask) == 0)
        {
            Libc.free(pointer);
            EndOutgoing(DragEffects.None);
            return;
        }
        int x = pointer->RootX, y = pointer->RootY;
        KeyModifiers modifiers = ModifiersOf(pointer->Mask);
        Libc.free(pointer);

        ReadToplevels();
        if (!image.IsEmpty)
            CreateImage(image, x, y);
        OnDragMotion(x, y, time, modifiers);
    }

    private bool Grab(uint window, uint time, CursorShape cursor)
    {
        uint mask = (1u << XcbExt.XiButtonPress) | (1u << XcbExt.XiButtonRelease) | (1u << XcbExt.XiMotion);
        XcbGenericError* error = null;
        XiGrabDeviceReply* reply = XcbDragDrop.InputXiGrabDeviceReply(_connection,
            XcbDragDrop.InputXiGrabDevice(_connection, window, time, _display.CursorFor(cursor), _pointerDevice,
                XcbDragDrop.GrabModeAsync, XcbDragDrop.GrabModeAsync, 0, 1, &mask), &error);
        bool grabbed = reply != null && reply->Status == 0;
        Libc.free(reply);
        Libc.free(error);
        return grabbed;
    }

    private bool OnDragPointer(XiDeviceEvent* e)
    {
        switch (e->EventType)
        {
            case XcbExt.XiMotion:
                OnDragMotion(e->RootX >> 16, e->RootY >> 16, e->Time, ModifiersOf((ushort)e->ModsEffective));
                return true;
            case XcbExt.XiButtonRelease:
                if (e->Detail == 1)
                    OnDragRelease(e->Time);
                return true;
            case XcbExt.XiButtonPress:
                return true;
        }
        return false;
    }

    private bool OnDragKey(XcbKeyPressEvent* e, bool pressed)
    {
        uint keysym = _display.Keyboard?.Keysym(e->Detail) ?? 0;
        if (pressed && keysym == XkEscape)
        {
            if (_target != 0)
                SendLeave();
            EndOutgoing(DragEffects.None);
            return true;
        }
        // The event's state is from before the key: apply the key itself to it.
        KeyModifiers modifiers = ModifiersOf(e->State);
        KeyModifiers key = keysym switch
        {
            0xffe1 or 0xffe2 => KeyModifiers.Shift,
            0xffe3 or 0xffe4 => KeyModifiers.Control,
            0xffe9 or 0xffea => KeyModifiers.Alt,
            _ => KeyModifiers.None,
        };
        if (key != KeyModifiers.None)
        {
            modifiers = pressed ? modifiers | key : modifiers & ~key;
            if (modifiers != _modifiers)
            {
                _modifiers = modifiers;
                if (_target != 0 && !_dropSent && !_releasePending)
                {
                    if (_statusPending)
                        _positionPending = true;
                    else
                        SendPosition();
                }
            }
        }
        return true;
    }

    private void OnDragMotion(int x, int y, uint time, KeyModifiers modifiers)
    {
        if (_dropSent || _releasePending)
            return;
        _rootX = x;
        _rootY = y;
        _time = time;
        _modifiers = modifiers;
        if (_image != 0)
        {
            uint* position = stackalloc uint[2] { (uint)(x - _hotX), (uint)(y - _hotY) };
            Xcb.ConfigureWindow(_connection, _image, XcbWindowing.ConfigWindowX | XcbWindowing.ConfigWindowY, position);
        }

        (uint target, uint version) = FindTarget(x, y);
        if (target != _target)
        {
            if (_target != 0)
                SendLeave();
            _target = target;
            _targetVersion = Math.Min(version, 5u);
            _statusPending = _positionPending = _accepted = false;
            _statusAction = 0;
            if (target != 0)
                SendEnter();
            else
                SetCursor(CursorShape.NotAllowed);
        }
        if (_target != 0)
        {
            if (_statusPending)
                _positionPending = true;
            else
                SendPosition();
        }
        _display.Flush();
    }

    private void OnDragRelease(uint time)
    {
        if (_dropSent || _releasePending)
            return;
        _time = time;
        if (_target == 0)
        {
            EndOutgoing(DragEffects.None);
            return;
        }
        if (_statusPending)
        {
            _releasePending = true; // Drop once the target has answered the last position.
            _finishTimer.Start(FinishTimeout, 0);
            return;
        }
        Release();
    }

    private void Release()
    {
        _releasePending = false;
        if (!_accepted)
        {
            SendLeave();
            EndOutgoing(DragEffects.None);
            return;
        }
        _dropSent = true;
        _display.SendClientMessage(_target, _target, _xdndDrop, 0, _window, 0, _time);
        Ungrab();
        DestroyImage();
        // Another client that never finishes ends the drag as none; a window of this process finishes when its drop
        // handler is done, however long that takes.
        if (_display.WindowById(_target) is null)
            _finishTimer.Start(FinishTimeout, 0);
        else
            _finishTimer.Stop();
        _display.Flush();
    }

    private void OnStatus(XcbClientMessageEvent* m)
    {
        if (_outgoing is null || m->Data32[0] != _target || _target == 0)
            return;
        _statusPending = false;
        _accepted = (m->Data32[1] & 1) != 0;
        _statusAction = _accepted ? m->Data32[4] : 0;
        if (!_dropSent)
        {
            DragEffects effect = FromAction(_statusAction);
            SetCursor(!_accepted ? CursorShape.NotAllowed
                : effect == DragEffects.Move ? CursorShape.Grabbing
                : effect == DragEffects.Link ? CursorShape.Link : CursorShape.Copy);
        }
        if (_releasePending)
        {
            Release();
        }
        else if (_positionPending && !_dropSent)
        {
            _positionPending = false;
            SendPosition();
        }
    }

    private void OnFinished(XcbClientMessageEvent* m)
    {
        if (_outgoing is null || !_dropSent || m->Data32[0] != _target)
            return;
        bool accepted = _targetVersion < 5 || (m->Data32[1] & 1) != 0;
        uint action = _targetVersion >= 5 ? m->Data32[2] : _statusAction;
        EndOutgoing(accepted ? FromAction(action) : DragEffects.None);
    }

    private void SendEnter()
    {
        uint more = _outgoingAtoms.Length > 3 ? 1u : 0u;
        _display.SendClientMessage(_target, _target, _xdndEnter, 0, _window, (_targetVersion << 24) | more,
            _outgoingAtoms.Length > 0 ? _outgoingAtoms[0] : 0, _outgoingAtoms.Length > 1 ? _outgoingAtoms[1] : 0,
            _outgoingAtoms.Length > 2 ? _outgoingAtoms[2] : 0);
    }

    private void SendPosition()
    {
        DragEffects allowed = _outgoing?.AllowedEffects ?? DragEffects.None;
        DragEffects proposed = DragFormats.Proposed(allowed, _modifiers);
        if (proposed == DragEffects.None)
            proposed = DragFormats.Proposed(allowed, KeyModifiers.None);
        _display.SendClientMessage(_target, _target, _xdndPosition, 0, _window, 0,
            ((uint)(ushort)_rootX << 16) | (ushort)_rootY, _time, ToAction(proposed));
        _statusPending = true;
        _display.Flush();
    }

    private void SendLeave()
    {
        _display.SendClientMessage(_target, _target, _xdndLeave, 0, _window);
        _display.Flush();
    }

    private void SetCursor(CursorShape cursor)
    {
        if (cursor == _cursor || _grabWindow is not { IsClosed: false } window || _dropSent)
            return;
        _cursor = cursor;
        Grab(window.Id, Xcb.TimeCurrentTime, cursor); // Grabbing again changes the cursor of the grab.
    }

    private void Ungrab()
    {
        XcbWindowing.InputXiUngrabDevice(_connection, Xcb.TimeCurrentTime, _pointerDevice);
        XcbDragDrop.UngrabKeyboard(_connection, Xcb.TimeCurrentTime);
    }

    /// <summary>Ends the drag this process started, once: releases the grabs and the image, and tells the core.</summary>
    private void EndOutgoing(DragEffects effect)
    {
        IPlatformDragSource? source = _outgoing;
        if (source is null)
            return;
        _outgoing = null;
        _finishTimer.Stop();
        if (!_dropSent)
            Ungrab();
        DestroyImage();
        _grabWindow = null;
        _target = 0;
        _dropSent = _releasePending = _statusPending = _positionPending = false;
        _awareByToplevel.Clear();
        _display.Flush();
        try
        {
            source.Ended(effect);
        }
        catch (Exception e)
        {
            _display.Platform.ReportCallbackError(e);
        }
    }

    // ---- The target under the pointer ----

    /// <summary>Reads the root's children, bottom to top, with their bounds; unmapped and input-only ones are left out.</summary>
    private void ReadToplevels()
    {
        _awareByToplevel.Clear();
        XcbGenericError* error = null;
        XcbQueryTreeReply* tree = XcbDragDrop.QueryTreeReply(_connection, XcbDragDrop.QueryTree(_connection, _display.Root), &error);
        Libc.free(error);
        if (tree == null)
        {
            _toplevels = [];
            return;
        }
        int count = tree->ChildrenLength;
        uint* children = (uint*)((byte*)tree + sizeof(XcbQueryTreeReply));
        uint[] attributes = new uint[count], geometries = new uint[count];
        for (int i = 0; i < count; i++)
        {
            attributes[i] = XcbDragDrop.GetWindowAttributes(_connection, children[i]);
            geometries[i] = XcbDragDrop.GetGeometry(_connection, children[i]);
        }
        var windows = new List<uint>(count);
        var bounds = new List<Rect>(count);
        for (int i = 0; i < count; i++)
        {
            error = null;
            XcbGetWindowAttributesReply* a = XcbDragDrop.GetWindowAttributesReply(_connection, attributes[i], &error);
            Libc.free(error);
            error = null;
            XcbGetGeometryReply* g = XcbDragDrop.GetGeometryReply(_connection, geometries[i], &error);
            Libc.free(error);
            if (a != null && g != null && a->MapState == XcbDragDrop.MapStateViewable && a->Class != XcbDragDrop.WindowClassInputOnly &&
                children[i] != _window && children[i] != _image)
            {
                int border = g->BorderWidth * 2;
                windows.Add(children[i]);
                bounds.Add(new Rect(g->X, g->Y, g->Width + border, g->Height + border));
            }
            Libc.free(a);
            Libc.free(g);
        }
        Libc.free(tree);
        _toplevels = [.. windows];
        _toplevelBounds = [.. bounds];
    }

    /// <summary>The XDND-aware window under a root point and its version; zero when there is none.</summary>
    private (uint Window, uint Version) FindTarget(int x, int y)
    {
        for (int i = _toplevels.Length - 1; i >= 0; i--)
        {
            Rect b = _toplevelBounds[i];
            if (x < b.X || y < b.Y || x >= b.X + b.Width || y >= b.Y + b.Height)
                continue;
            uint toplevel = _toplevels[i];
            if (!_awareByToplevel.TryGetValue(toplevel, out (uint, uint) found))
            {
                found = FindAware(toplevel, x, y);
                _awareByToplevel[toplevel] = found;
            }
            return found;
        }
        return (0, 0);
    }

    private (uint Window, uint Version) FindAware(uint window, int x, int y)
    {
        for (int depth = 0; window != 0 && depth < 8; depth++)
        {
            uint version = AwareVersion(window);
            if (version >= 3)
                return (window, version);
            XcbGenericError* error = null;
            XcbTranslateCoordinatesReply* reply = XcbWindowing.TranslateCoordinatesReply(_connection,
                XcbWindowing.TranslateCoordinates(_connection, _display.Root, window, (short)x, (short)y), &error);
            Libc.free(error);
            if (reply == null)
                return (0, 0);
            window = reply->Child; // The child of the window that holds the point (a window manager's frame holds the client).
            Libc.free(reply);
        }
        return (0, 0);
    }

    private uint AwareVersion(uint window)
    {
        XcbGenericError* error = null;
        XcbGetPropertyReply* reply = Xcb.GetPropertyReply(_connection, Xcb.GetProperty(_connection, 0, window, _xdndAware, Xcb.AtomAtom, 0, 1), &error);
        Libc.free(error);
        if (reply == null)
            return 0;
        uint version = reply->Type == Xcb.AtomAtom && Xcb.GetPropertyValueLength(reply) >= 4 ? *(uint*)Xcb.GetPropertyValue(reply) : 0;
        Libc.free(reply);
        return version;
    }

    // ---- The image ----

    private void CreateImage(in DragImage image, int x, int y)
    {
        int width = image.Size.Width, height = image.Size.Height;
        if (width > ushort.MaxValue || height > ushort.MaxValue)
            return;
        XcbScreen* screen = _display.Screen;
        uint visual = 0;
        byte depth = screen->RootDepth;
        string cm = "_NET_WM_CM_S" + _display.ScreenNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (XcbWindowing.FindArgbVisual(screen) is not 0 and var argb && _display.SelectionOwner(Intern(cm)) != 0)
        {
            visual = argb;
            depth = 32;
            _imageColormap = Xcb.GenerateId(_connection);
            XcbWindowing.CreateColormap(_connection, XcbWindowing.ColormapAllocNone, _imageColormap, _display.Root, visual);
        }

        byte[] pixels = new byte[width * height * 4];
        ToPixels(image.Pixels, pixels, overWhite: depth != 32);
        _imagePixmap = Xcb.GenerateId(_connection);
        Xcb.CreatePixmap(_connection, depth, _imagePixmap, _display.Root, (ushort)width, (ushort)height);
        uint gc = Xcb.GenerateId(_connection);
        XcbDragDrop.CreateGc(_connection, gc, _imagePixmap, 0, null);
        int maxBytes = (int)Math.Min(Xcb.GetMaximumRequestLength(_connection) * 4L, 4L * 1024 * 1024) - 64;
        int rowsPerRequest = Math.Max(1, maxBytes / (width * 4));
        fixed (byte* p = pixels)
        {
            for (int row = 0; row < height; row += rowsPerRequest)
            {
                int rows = Math.Min(rowsPerRequest, height - row);
                XcbDragDrop.PutImage(_connection, XcbDragDrop.ImageFormatZPixmap, _imagePixmap, gc, (ushort)width, (ushort)rows, 0, (short)row, 0, depth,
                    (uint)(rows * width * 4), p + row * width * 4);
            }
        }
        XcbDragDrop.FreeGc(_connection, gc);

        _hotX = (int)MathF.Round(image.Hotspot.X * image.Scale);
        _hotY = (int)MathF.Round(image.Hotspot.Y * image.Scale);
        _image = Xcb.GenerateId(_connection);
        uint* values = stackalloc uint[4];
        int n = 0;
        uint mask = Xcb.CwBackPixmap;
        values[n++] = _imagePixmap;
        if (_imageColormap != 0)
        {
            mask |= XcbWindowing.CwBorderPixel;
            values[n++] = 0;
        }
        mask |= XcbWindowing.CwOverrideRedirect;
        values[n++] = 1;
        if (_imageColormap != 0)
        {
            mask |= XcbWindowing.CwColormap;
            values[n++] = _imageColormap;
        }
        Xcb.CreateWindow(_connection, depth, _image, _display.Root, (short)(x - _hotX), (short)(y - _hotY), (ushort)width, (ushort)height, 0,
            Xcb.WindowClassInputOutput, visual, mask, values);
        uint type = _windowTypeDnd;
        _display.SetProperty(_image, _display.Atoms.NetWmWindowType, Xcb.AtomAtom, 32, 1, &type);
        Xcb.MapWindow(_connection, _image);
        _display.Flush();
    }

    /// <summary>Premultiplied RGBA to the bytes of a 32-bit pixel (B, G, R, A), laid over white for a visual without alpha.</summary>
    internal static void ToPixels(ReadOnlySpan<byte> rgba, Span<byte> bgra, bool overWhite)
    {
        int n = Math.Min(rgba.Length, bgra.Length) & ~3;
        for (int i = 0; i < n; i += 4)
        {
            int a = rgba[i + 3];
            int white = overWhite ? 255 - a : 0;
            bgra[i] = (byte)Math.Min(255, rgba[i + 2] + white);
            bgra[i + 1] = (byte)Math.Min(255, rgba[i + 1] + white);
            bgra[i + 2] = (byte)Math.Min(255, rgba[i] + white);
            bgra[i + 3] = overWhite ? (byte)255 : (byte)a;
        }
    }

    private void DestroyImage()
    {
        if (_image != 0)
            Xcb.DestroyWindow(_connection, _image);
        _image = 0;
        if (_imagePixmap != 0)
            Xcb.FreePixmap(_connection, _imagePixmap);
        _imagePixmap = 0;
        if (_imageColormap != 0)
            XcbWindowing.FreeColormap(_connection, _imageColormap);
        _imageColormap = 0;
    }

    // ---- Serving the selection ----

    private bool OnSelectionRequest(XcbSelectionRequestEvent* e)
    {
        if (e->Selection != _xdndSelection || e->Owner != _window)
            return false;
        uint property = e->Property == Xcb.AtomNone ? e->Target : e->Property;
        bool served = false;
        if (_outgoing is { } source)
        {
            if (e->Target == _display.Atoms.Targets)
            {
                uint[] targets = new uint[_outgoingAtoms.Length + 1];
                targets[0] = _display.Atoms.Targets;
                _outgoingAtoms.CopyTo(targets, 1);
                fixed (uint* p = targets)
                    _display.SetProperty(e->Requestor, property, Xcb.AtomAtom, 32, (uint)targets.Length, p);
                served = true;
            }
            else
            {
                for (int i = 0; i < _outgoingAtoms.Length; i++)
                {
                    (string type, DataFormat format) = _outgoingTypes[i];
                    if (_outgoingAtoms[i] != e->Target || type == DragFormats.LocalToken)
                        continue;
                    if (type == FileTransfer.Type)
                    {
                        if (source.Provide(format) is not string[] paths)
                            break;
                        // The key comes from the portal, so the requestor hears later.
                        XcbSelectionRequestEvent request = *e;
                        FileTransfer.Start(Platform, paths, key =>
                        {
                            if (_disposed)
                                return;
                            if (key is not null)
                                Send(request.Requestor, property, request.Target, key);
                            Notify(request, key is null ? Xcb.AtomNone : property);
                        });
                        return true;
                    }
                    if (DragFormats.Encode(format, type, source.Provide(format)) is { } bytes)
                    {
                        Send(e->Requestor, property, e->Target, bytes);
                        served = true;
                    }
                    break;
                }
            }
        }

        Notify(*e, served ? property : Xcb.AtomNone);
        return true;
    }

    /// <summary>Tells the requestor that its property holds the data, or with none that there is none.</summary>
    private void Notify(in XcbSelectionRequestEvent request, uint property)
    {
        XcbSelectionNotifyEvent notify = default;
        notify.ResponseType = Xcb.SelectionNotify;
        notify.Time = request.Time;
        notify.Requestor = request.Requestor;
        notify.Selection = request.Selection;
        notify.Target = request.Target;
        notify.Property = property;
        Xcb.SendEvent(_connection, 0, request.Requestor, 0, (byte*)&notify);
        _display.Flush();
    }

    /// <summary>The largest chunk sent in one request: a quarter of the maximum request, at most 256 KiB.</summary>
    private int ChunkSize => (int)Math.Min(256 * 1024, Xcb.GetMaximumRequestLength(_connection));

    private void Send(uint requestor, uint property, uint type, byte[] data)
    {
        if (data.Length <= ChunkSize)
        {
            fixed (byte* p = data)
                _display.SetProperty(requestor, property, type, 8, (uint)data.Length, p);
            return;
        }
        // INCR: announce the size, then send a chunk each time the requestor deletes the property.
        uint mask = Xcb.EventMaskPropertyChange;
        Xcb.ChangeWindowAttributes(_connection, requestor, Xcb.CwEventMask, &mask);
        uint size = (uint)data.Length;
        _display.SetProperty(requestor, property, _display.Atoms.Incr, 32, 1, &size);
        _transfers.Add(new Transfer { Requestor = requestor, Property = property, Type = type, Data = data });
    }

    // ---- Atoms ----

    private uint ToAction(DragEffects effect) =>
        (effect & DragEffects.Copy) != 0 ? _actionCopy
        : (effect & DragEffects.Move) != 0 ? _actionMove
        : (effect & DragEffects.Link) != 0 ? _actionLink : 0;

    private DragEffects FromAction(uint action) =>
        action == 0 ? DragEffects.None
        : action == _actionCopy ? DragEffects.Copy
        : action == _actionMove ? DragEffects.Move
        : action == _actionLink ? DragEffects.Link : DragEffects.None;

    private static KeyModifiers ModifiersOf(ushort state) =>
        ((state & XcbDragDrop.ShiftMask) != 0 ? KeyModifiers.Shift : KeyModifiers.None) |
        ((state & XcbDragDrop.ControlMask) != 0 ? KeyModifiers.Control : KeyModifiers.None) |
        ((state & XcbDragDrop.Mod1Mask) != 0 ? KeyModifiers.Alt : KeyModifiers.None) |
        ((state & XcbDragDrop.Mod4Mask) != 0 ? KeyModifiers.Meta : KeyModifiers.None);

    private void InternAll(ReadOnlySpan<string> names, Span<uint> atoms)
    {
        Span<uint> cookies = stackalloc uint[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            byte[] name = Encoding.UTF8.GetBytes(names[i]);
            fixed (byte* p = name)
                cookies[i] = Xcb.InternAtom(_connection, 0, (ushort)name.Length, p);
        }
        for (int i = 0; i < names.Length; i++)
        {
            XcbGenericError* error = null;
            XcbInternAtomReply* reply = Xcb.InternAtomReply(_connection, cookies[i], &error);
            atoms[i] = reply == null ? 0 : reply->Atom;
            Libc.free(reply);
            Libc.free(error);
            _atoms[names[i]] = atoms[i];
            _names[atoms[i]] = names[i];
        }
    }

    private uint Intern(string name)
    {
        if (_atoms.TryGetValue(name, out uint atom))
            return atom;
        Span<uint> one = stackalloc uint[1];
        InternAll([name], one);
        return one[0];
    }

    /// <summary>The names of atoms, asked for together and remembered.</summary>
    private string[] Names(uint[] atoms)
    {
        Span<uint> cookies = atoms.Length <= 64 ? stackalloc uint[atoms.Length] : new uint[atoms.Length];
        for (int i = 0; i < atoms.Length; i++)
            cookies[i] = _names.ContainsKey(atoms[i]) ? 0 : XcbDragDrop.GetAtomName(_connection, atoms[i]);
        string[] names = new string[atoms.Length];
        for (int i = 0; i < atoms.Length; i++)
        {
            if (cookies[i] != 0)
            {
                XcbGenericError* error = null;
                XcbGetAtomNameReply* reply = XcbDragDrop.GetAtomNameReply(_connection, cookies[i], &error);
                Libc.free(error);
                string name = reply == null ? "" : Encoding.UTF8.GetString((byte*)reply + sizeof(XcbGetAtomNameReply), reply->NameLength);
                Libc.free(reply);
                _names[atoms[i]] = name;
                _atoms[name] = atoms[i];
            }
            names[i] = _names[atoms[i]];
        }
        return names;
    }

    public override void Dispose()
    {
        _disposed = true;
        EndOutgoing(DragEffects.None);
        if (_incoming is { } incoming)
            EndIncoming(incoming, leave: false);
        while (_converting is not null || _conversions.Count > 0)
        {
            if (_converting is { } current)
                CancelConversion(current);
            else if (_conversions.TryDequeue(out Conversion? queued) && !queued.Cancelled)
                queued.Completion.TrySetCanceled();
        }
        _conversionTimer.Dispose();
        _finishTimer.Dispose();
        Xcb.DestroyWindow(_connection, _window);
    }
}

/// <summary>The data of a drag over an X11 window: its types, converted from <c>XdndSelection</c> after the drop.</summary>
internal sealed class X11DragData(X11DragDrop owner, string[] types, IPlatformDragSource? local) : LinuxDragData(types, local, directSave: true)
{
    /// <summary>The source's window, the target window and the protocol version, known at the drop.</summary>
    public uint Source { get; set; }

    protected override LinuxPlatform Platform => owner.Platform;

    /// <inheritdoc cref="Source"/>
    public uint Target { get; set; }

    /// <inheritdoc cref="Source"/>
    public uint Version { get; set; }

    /// <summary>The time of <c>XdndDrop</c>, at which the selection is converted.</summary>
    public uint DropTime { get; set; }

    /// <summary>What the drop did, reported in <c>XdndFinished</c>.</summary>
    public DragEffects Effect { get; set; }

    /// <summary>Whether <c>XdndFinished</c> went out.</summary>
    public bool FinishSent { get; set; }

    protected override Task<byte[]?> ReadBytesAsync(string type, CancellationToken cancellationToken) =>
        owner.Convert(this, type, cancellationToken);

    private const string OctetStream = "application/octet-stream";

    protected override async Task<StorageItem[]?> ReadUnsavedAsync(CancellationToken cancellationToken)
    {
        if (Array.IndexOf(Types, DragFormats.DirectSave) < 0 || owner.DirectSaveName(this) is not { } name)
            return null;
        try
        {
            // A name, not a path: a folder is not the source's to choose.
            string path = DroppedFiles.PathFor(DroppedFiles.NewFolder(), name[(name.LastIndexOf('/') + 1)..], out _);
            byte[]? answer = await owner.SaveDirectly(this, path, cancellationToken).ConfigureAwait(true);
            if (answer is [(byte)'F', ..] && Array.IndexOf(Types, OctetStream) >= 0)
            {
                if (await ReadBytesAsync(OctetStream, cancellationToken).ConfigureAwait(true) is not { } contents)
                    return null;
                await File.WriteAllBytesAsync(path, contents, cancellationToken).ConfigureAwait(true);
            }
            else if (answer is not [(byte)'S', ..])
            {
                return null;
            }

            if (!File.Exists(path))
                return null;
            DroppedFiles.Take(path);
            return [StorageItem.FromPath(path)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null; // The temporary folder cannot be written.
        }
    }

    protected override void OnDisposed() => owner.OnDataDisposed(this);
}
