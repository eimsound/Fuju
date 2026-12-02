using System.Text;
using Fuju.Linux.Interop;
using Fuju.Linux.Platform;
using Fuju.Linux.X11.Interop;
using Fuju.Platform;

namespace Fuju.Linux.X11;

/// <summary>
/// The <c>CLIPBOARD</c> selection through a hidden window of the platform's own: text in and out, other formats out.
/// </summary>
/// <remarks>
/// <para>
/// <b>Owning.</b> <see cref="SetTextAsync"/> takes ownership with the time of the last input event and answers
/// requests for <c>TARGETS</c>, <c>TIMESTAMP</c>, <c>UTF8_STRING</c>, <c>TEXT</c> (as UTF-8) and <c>STRING</c> (Latin-1,
/// with '?' for what Latin-1 lacks). <see cref="SetContentAsync"/> adds a target for each of the content's other
/// formats, the atom named by its MIME type (<c>text/html</c>, <c>text/markdown</c>, …), served as UTF-8 with that
/// atom as its type. Data larger than a quarter of the server's maximum request goes out incrementally (<c>INCR</c>),
/// one chunk per deletion of the requestor's property.
/// </para>
/// <para>
/// <b>Reading.</b> <see cref="GetTextAsync"/> converts the selection to <c>UTF8_STRING</c> (falling back to
/// <c>STRING</c>), receives <c>INCR</c> transfers, and gives up with null when the owner does not answer within three
/// seconds. One read runs at a time; a second call while one runs gets the same result.
/// </para>
/// <para>
/// The selection does not outlive the application: X11 has no clipboard manager protocol that every desktop runs
/// (<c>CLIPBOARD_MANAGER</c>/<c>SAVE_TARGETS</c> is not implemented), so text copied last is gone when it exits.
/// </para>
/// </remarks>
internal sealed unsafe class X11Clipboard : IClipboard, IDisposable
{
    private const int TimeoutMilliseconds = 3000; // Ours: a protocol wait for the selection's owner.

    private readonly X11Display _display;
    private readonly uint _window;
    private readonly TimerSource _timeout;
    private string? _ownedText;
    private byte[]? _ownedUtf8;
    private uint _ownedTime;
    private uint[]? _ownedTargets; // The other formats' atoms.
    private byte[][]? _ownedData; // Their data, as UTF-8.

    // The read in progress.
    private TaskCompletionSource<string?>? _read;
    private uint _readTarget;
    private bool _incoming;
    private List<byte>? _incomingData;

    // Incremental sends in progress.
    private readonly List<Transfer> _transfers = [];

    private sealed class Transfer
    {
        public uint Requestor;
        public uint Property;
        public uint Type;
        public byte[] Data = [];
        public int Offset;
    }

    public X11Clipboard(X11Display display)
    {
        _display = display;
        _window = Xcb.GenerateId(display.Connection);
        uint mask = Xcb.EventMaskPropertyChange;
        Xcb.CreateWindow(display.Connection, 0, _window, display.Root, -1, -1, 1, 1, 0, Xcb.WindowClassInputOnly, 0, Xcb.CwEventMask, &mask);
        _timeout = new TimerSource(display.Platform.Loop, _ => Finish(null));
    }

    /// <summary>Whether the platform owns the selection.</summary>
    public bool OwnsSelection => _ownedText is not null;

    /// <summary>The hidden window that owns and receives selections, for tests.</summary>
    internal uint Window => _window;

    /// <inheritdoc />
    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        _display.Platform.RequireUiThread();
        if (_ownedText is not null)
            return ValueTask.FromResult<string?>(_ownedText);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);
        if (_read is null)
        {
            if (_display.SelectionOwner(_display.Atoms.Clipboard) == 0)
                return ValueTask.FromResult<string?>(null);
            _read = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            Request(_display.Atoms.Utf8String);
            _timeout.Start(TimeoutMilliseconds, 0);
        }
        Task<string?> task = _read.Task;
        if (cancellationToken.CanBeCanceled)
            task = task.WaitAsync(cancellationToken);
        return new ValueTask<string?>(task);
    }

    /// <inheritdoc />
    public ValueTask<bool> SetTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return ValueTask.FromResult(Own(text, null, null));
    }

    /// <inheritdoc />
    public ValueTask<bool> SetContentAsync(ClipboardContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.FormatCount == 0)
            return SetTextAsync(content.Text);
        _display.Platform.RequireUiThread();
        List<string> names = [];
        List<byte[]> data = [];
        for (int i = 0; i < content.FormatCount; i++)
        {
            string mimeType = content.GetMimeType(i);
            if (IsPlainText(mimeType))
                continue; // The content's text is the plain text.
            names.Add(mimeType);
            data.Add(Encoding.UTF8.GetBytes(content.GetData(i)));
        }

        return ValueTask.FromResult(Own(content.Text, InternAll(names), [.. data]));
    }

    /// <summary>Takes the selection for the text and the other formats' targets.</summary>
    private bool Own(string text, uint[]? targets, byte[][]? data)
    {
        _display.Platform.RequireUiThread();
        uint time = _display.LastInputTime;
        Xcb.SetSelectionOwner(_display.Connection, _window, _display.Atoms.Clipboard, time);
        if (_display.SelectionOwner(_display.Atoms.Clipboard) != _window)
            return false;
        _ownedText = text;
        _ownedUtf8 = Encoding.UTF8.GetBytes(text);
        _ownedTime = time;
        _ownedTargets = targets;
        _ownedData = data;
        return true;
    }

    /// <summary>Interns atoms: all requests first, then all replies.</summary>
    private uint[] InternAll(List<string> names)
    {
        var cookies = new uint[names.Count];
        for (int i = 0; i < cookies.Length; i++)
        {
            byte[] name = Encoding.UTF8.GetBytes(names[i]);
            fixed (byte* p = name)
                cookies[i] = Xcb.InternAtom(_display.Connection, 0, (ushort)name.Length, p);
        }

        var atoms = new uint[cookies.Length];
        for (int i = 0; i < atoms.Length; i++)
        {
            XcbGenericError* error = null;
            XcbInternAtomReply* reply = Xcb.InternAtomReply(_display.Connection, cookies[i], &error);
            atoms[i] = reply == null ? 0 : reply->Atom;
            Libc.free(reply);
            Libc.free(error);
        }

        return atoms;
    }

    /// <summary>Whether a MIME type is <c>text/plain</c>, with or without parameters.</summary>
    private static bool IsPlainText(string mimeType) =>
        mimeType.StartsWith("text/plain", StringComparison.OrdinalIgnoreCase)
        && (mimeType.Length == 10 || mimeType[10] is ';' or ' ');

    public void Dispose()
    {
        _timeout.Dispose();
        Finish(null);
        Xcb.DestroyWindow(_display.Connection, _window);
    }

    private void Request(uint target)
    {
        _readTarget = target;
        Xcb.ConvertSelection(_display.Connection, _window, _display.Atoms.Clipboard, target, _display.Atoms.FujuSelection, _display.LastInputTime);
        _display.Flush();
    }

    private void Finish(string? text)
    {
        _timeout.Stop();
        TaskCompletionSource<string?>? read = _read;
        _read = null;
        _incoming = false;
        _incomingData = null;
        read?.TrySetResult(text);
    }

    private string Decode(ReadOnlySpan<byte> bytes) =>
        _readTarget == Xcb.AtomString ? Encoding.Latin1.GetString(bytes) : Encoding.UTF8.GetString(bytes);

    // ---- Events ----

    public void OnSelectionNotify(XcbSelectionNotifyEvent* e)
    {
        if (e->Requestor != _window || e->Selection != _display.Atoms.Clipboard || _read is null)
            return;
        if (e->Property == Xcb.AtomNone)
        {
            if (_readTarget == _display.Atoms.Utf8String)
                Request(Xcb.AtomString);
            else
                Finish(null);
            return;
        }
        byte[]? data = _display.ReadProperty(_window, e->Property, Xcb.AtomAny, out uint type, delete: true);
        if (type == _display.Atoms.Incr)
        {
            // The owner sends chunks as we delete the property; the read above deleted it, which starts the transfer.
            _incoming = true;
            _incomingData = [];
            _timeout.Start(TimeoutMilliseconds, 0);
            _display.Flush();
            return;
        }
        Finish(data is null ? null : Decode(data));
    }

    public void OnPropertyNotify(XcbPropertyNotifyEvent* e)
    {
        if (e->Window == _window)
        {
            if (!_incoming || e->Atom != _display.Atoms.FujuSelection || e->State != Xcb.PropertyNewValue)
                return;
            byte[]? chunk = _display.ReadProperty(_window, e->Atom, Xcb.AtomAny, out _, delete: true);
            _display.Flush();
            if (chunk is null || chunk.Length == 0)
            {
                byte[] all = _incomingData?.ToArray() ?? [];
                Finish(Decode(all));
                return;
            }
            _incomingData?.AddRange(chunk);
            _timeout.Start(TimeoutMilliseconds, 0);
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

    public void OnSelectionClear(XcbSelectionClearEvent* e)
    {
        if (e->Selection == _display.Atoms.Clipboard && e->Owner == _window)
        {
            _ownedText = null;
            _ownedUtf8 = null;
            _ownedTargets = null;
            _ownedData = null;
        }
    }

    public void OnSelectionRequest(XcbSelectionRequestEvent* e)
    {
        X11Atoms atoms = _display.Atoms;
        uint property = e->Property == Xcb.AtomNone ? e->Target : e->Property; // Obsolete clients name no property.
        bool served = false;
        if (e->Selection == atoms.Clipboard && _ownedUtf8 is not null)
        {
            int others = _ownedTargets?.Length ?? 0;
            int other = _ownedTargets is { } owned && e->Target != Xcb.AtomNone ? Array.IndexOf(owned, e->Target) : -1;
            if (e->Target == atoms.Targets)
            {
                uint* targets = stackalloc uint[5 + others];
                targets[0] = atoms.Targets;
                targets[1] = atoms.Timestamp;
                targets[2] = atoms.Utf8String;
                targets[3] = atoms.Text;
                targets[4] = Xcb.AtomString;
                _ownedTargets.AsSpan().CopyTo(new Span<uint>(targets + 5, others));
                _display.SetProperty(e->Requestor, property, Xcb.AtomAtom, 32, (uint)(5 + others), targets);
                served = true;
            }
            else if (other >= 0)
            {
                Send(e->Requestor, property, e->Target, _ownedData![other]);
                served = true;
            }
            else if (e->Target == atoms.Timestamp)
            {
                uint time = _ownedTime;
                _display.SetProperty(e->Requestor, property, Xcb.AtomCardinal, 32, 1, &time);
                served = true;
            }
            else if (e->Target == atoms.Utf8String || e->Target == atoms.Text)
            {
                Send(e->Requestor, property, atoms.Utf8String, _ownedUtf8);
                served = true;
            }
            else if (e->Target == Xcb.AtomString)
            {
                Send(e->Requestor, property, Xcb.AtomString, Encoding.Latin1.GetBytes(_ownedText!));
                served = true;
            }
        }

        XcbSelectionNotifyEvent notify = default;
        notify.ResponseType = Xcb.SelectionNotify;
        notify.Time = e->Time;
        notify.Requestor = e->Requestor;
        notify.Selection = e->Selection;
        notify.Target = e->Target;
        notify.Property = served ? property : Xcb.AtomNone;
        Xcb.SendEvent(_display.Connection, 0, e->Requestor, 0, (byte*)&notify);
        _display.Flush();
    }

    /// <summary>The largest chunk sent in one request: a quarter of the maximum request, at most 256 KiB.</summary>
    private int ChunkSize => (int)Math.Min(256 * 1024, Xcb.GetMaximumRequestLength(_display.Connection));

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
        Xcb.ChangeWindowAttributes(_display.Connection, requestor, Xcb.CwEventMask, &mask);
        uint size = (uint)data.Length;
        _display.SetProperty(requestor, property, _display.Atoms.Incr, 32, 1, &size);
        _transfers.Add(new Transfer { Requestor = requestor, Property = property, Type = type, Data = data });
    }
}
