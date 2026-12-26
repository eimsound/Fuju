using System.Text;
using Fuju.Linux.Interop;
using Fuju.Linux.Platform;
using Fuju.Linux.X11.Interop;
using Fuju.Platform;

namespace Fuju.Linux.X11;

/// <summary>
/// The <c>CLIPBOARD</c> selection through a hidden window of the platform's own: text and other formats, in and out.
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
/// seconds. Another format is read by converting the selection to the atom its MIME type names, decoded by
/// <see cref="ClipboardFormats.Decode"/>; whether it is there, by converting it to <c>TARGETS</c> and looking for that
/// atom. One read runs at a time and the others wait their turn; a call for the text while a read of the text is
/// waiting or running gets the same result.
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
    private byte[]? _ownedImage; // PNG.
    private uint _ownedTime;
    private uint[]? _ownedTargets; // The other formats' atoms.
    private byte[][]? _ownedData; // Their data, as UTF-8 (or the PNG for an image).
    private ClipboardContent? _ownedContent;

    // The reads, the first in progress.
    private readonly List<Read> _reads = [];
    private uint _readTarget;
    private bool _incoming;
    private List<byte>? _incomingData;
    private bool _disposed;

    private enum ReadKind
    {
        Text, // UTF8_STRING, then STRING
        Format, // TARGETS, then the format if it is listed: some owners (xclip) answer every target with their data
        Targets,
        Image, // A target already chosen from TARGETS.
    }

    private sealed class Read(ReadKind kind, uint target)
    {
        public readonly ReadKind Kind = kind;
        public uint Target = target;
        public bool Listed; // A format or image read: TARGETS listed the target, which is being read.
        public uint[]? ImageAtoms; // An image read: the atoms searched, in preference order.
        public string[]? ImageTypes; // Their MIME types.
        public string? ImageMime;
        public readonly TaskCompletionSource<string?> Text = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource<byte[]?> Bytes = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource<uint[]?> Targets = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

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
    public bool OwnsSelection => _ownedText is not null || _ownedImage is not null;

    /// <summary>The hidden window that owns and receives selections, for tests.</summary>
    internal uint Window => _window;

    /// <inheritdoc/>
    public bool SupportsCustomFormats => true;

    /// <inheritdoc/>
    public bool SupportsImages => true;

    /// <inheritdoc/>
    public bool? HasText => _ownedText is not null ? _ownedText.Length != 0
        : _ownedImage is not null ? false
        : _display.SelectionOwner(_display.Atoms.Clipboard) == 0 ? false : null;

    /// <inheritdoc/>
    public bool? HasImage => _ownedImage is not null ? true
        : _ownedText is not null ? false
        : _display.SelectionOwner(_display.Atoms.Clipboard) == 0 ? false : null;

    /// <inheritdoc />
    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        _display.Platform.RequireUiThread();
        if (_ownedText is not null)
            return ValueTask.FromResult<string?>(_ownedText);
        if (_ownedImage is not null)
            return ValueTask.FromResult<string?>(null);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);
        Read? read = _reads.Find(static r => r.Kind == ReadKind.Text);
        if (read is null)
        {
            if (_display.SelectionOwner(_display.Atoms.Clipboard) == 0)
                return ValueTask.FromResult<string?>(null);
            read = Enqueue(ReadKind.Text, _display.Atoms.Utf8String);
        }

        return new ValueTask<string?>(Wait(read.Text.Task, cancellationToken));
    }

    /// <inheritdoc />
    public ValueTask<byte[]?> GetImageAsync(CancellationToken cancellationToken = default)
    {
        _display.Platform.RequireUiThread();
        if (_ownedImage is not null)
            return ValueTask.FromResult<byte[]?>([.. _ownedImage]);
        if (_ownedText is not null)
            return ValueTask.FromResult<byte[]?>(null);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<byte[]?>(cancellationToken);
        if (_display.SelectionOwner(_display.Atoms.Clipboard) == 0)
            return ValueTask.FromResult<byte[]?>(null);
        string[] types = [.. ClipboardFormats.ImageTypes, .. ClipboardFormats.FileListTypes];
        uint[] atoms = InternAll([.. types]);
        return new ValueTask<byte[]?>(Wait(EnqueueImage(atoms, types).Bytes.Task, cancellationToken));
    }

    /// <summary>Adds an image read: it asks for TARGETS, chooses the first offered image atom, then reads it.</summary>
    private Read EnqueueImage(uint[] atoms, string[] types)
    {
        var read = new Read(ReadKind.Image, 0) { ImageAtoms = atoms, ImageTypes = types };
        _reads.Add(read);
        if (_reads.Count == 1)
            Start();
        return read;
    }

    /// <inheritdoc />
    public ValueTask<string?> GetFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        if (ClipboardFormats.IsPlainText(mimeType))
            return GetTextAsync(cancellationToken);
        if (ClipboardFormats.IsImage(mimeType))
            return ValueTask.FromResult<string?>(null);
        _display.Platform.RequireUiThread();
        if (_ownedText is not null)
            return ValueTask.FromResult(_ownedContent?.Get(mimeType));
        if (_ownedImage is not null)
            return ValueTask.FromResult<string?>(null);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);
        if (_display.SelectionOwner(_display.Atoms.Clipboard) == 0)
            return ValueTask.FromResult<string?>(null);
        uint atom = InternAll([mimeType.ToLowerInvariant()])[0];
        if (atom == 0)
            return ValueTask.FromResult<string?>(null);
        return new ValueTask<string?>(ClipboardFormats.ReadText(Wait(Enqueue(ReadKind.Format, atom).Bytes.Task, cancellationToken), cancellationToken));
    }

    /// <inheritdoc />
    public ValueTask<bool> HasFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        _display.Platform.RequireUiThread();
        bool plain = ClipboardFormats.IsPlainText(mimeType);
        if (_ownedImage is not null)
            return ValueTask.FromResult(!plain && ClipboardFormats.IsPng(mimeType));
        if (_ownedText is not null)
            return ValueTask.FromResult(plain || _ownedContent?.Get(mimeType) is not null);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<bool>(cancellationToken);
        if (_display.SelectionOwner(_display.Atoms.Clipboard) == 0)
            return ValueTask.FromResult(false);
        uint[] wanted = plain ? [_display.Atoms.Utf8String, Xcb.AtomString, .. InternAll(["text/plain", "text/plain;charset=utf-8"])] : InternAll([mimeType.ToLowerInvariant()]);
        return new ValueTask<bool>(ClipboardFormats.ContainsAny(Wait(Enqueue(ReadKind.Targets, _display.Atoms.Targets).Targets.Task, cancellationToken), wanted));
    }

    private static Task<T> Wait<T>(Task<T> task, CancellationToken cancellationToken) =>
        cancellationToken.CanBeCanceled ? task.WaitAsync(cancellationToken) : task;

    /// <summary>Adds a read, starting it when no other runs.</summary>
    private Read Enqueue(ReadKind kind, uint target)
    {
        var read = new Read(kind, target);
        _reads.Add(read);
        if (_reads.Count == 1)
            Start();
        return read;
    }

    private void Start()
    {
        Read read = _reads[0];
        Request(read.Kind is ReadKind.Format or ReadKind.Image && !read.Listed ? _display.Atoms.Targets : read.Target);
        _timeout.Start(TimeoutMilliseconds, 0);
    }

    /// <inheritdoc />
    public ValueTask<bool> SetTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return ValueTask.FromResult(Own(text, null, null));
    }

    /// <inheritdoc />
    public ValueTask<bool> SetImageAsync(ReadOnlyMemory<byte> png)
    {
        if (!ClipboardImage.IsPng(png.Span))
            return ValueTask.FromResult(false);
        return ValueTask.FromResult(OwnImage(png.ToArray()));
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
            if (ClipboardFormats.IsPlainText(mimeType))
                continue; // The content's text is the plain text.
            names.Add(mimeType);
            data.Add(Encoding.UTF8.GetBytes(content.GetData(i)));
        }

        uint[] targets = InternAll(names);
        if (targets.AsSpan().Contains(0u))
            return ValueTask.FromResult(false);
        bool owned = Own(content.Text, targets, [.. data]);
        if (owned)
            _ownedContent = content;
        return ValueTask.FromResult(owned);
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
        _ownedImage = null;
        _ownedTime = time;
        _ownedTargets = targets;
        _ownedData = data;
        _ownedContent = null;
        return true;
    }

    /// <summary>Takes the selection for an image/png target.</summary>
    private bool OwnImage(byte[] png)
    {
        _display.Platform.RequireUiThread();
        uint atom = InternAll(["image/png"])[0];
        if (atom == 0)
            return false;
        uint time = _display.LastInputTime;
        Xcb.SetSelectionOwner(_display.Connection, _window, _display.Atoms.Clipboard, time);
        if (_display.SelectionOwner(_display.Atoms.Clipboard) != _window)
            return false;
        _ownedText = null;
        _ownedUtf8 = null;
        _ownedImage = png;
        _ownedTime = time;
        _ownedTargets = [atom];
        _ownedData = [png];
        _ownedContent = null;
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

    public void Dispose()
    {
        _disposed = true;
        _timeout.Dispose();
        while (_reads.Count > 0)
            Finish(null);
        Xcb.DestroyWindow(_display.Connection, _window);
    }

    private void Request(uint target)
    {
        _readTarget = target;
        Xcb.ConvertSelection(_display.Connection, _window, _display.Atoms.Clipboard, target, _display.Atoms.FujuSelection, _display.LastInputTime);
        _display.Flush();
    }

    /// <summary>Ends the read in progress with what was received (null for nothing), and starts the next.</summary>
    private void Finish(byte[]? data)
    {
        _timeout.Stop();
        _incoming = false;
        _incomingData = null;
        if (_reads.Count == 0)
            return;
        Read read = _reads[0];
        if ((read.Kind == ReadKind.Format || read.Kind == ReadKind.Image) && !read.Listed && data is not null && !_disposed)
        {
            ReadOnlySpan<uint> offered = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(data);
            if (read.Kind == ReadKind.Format)
            {
                if (offered.Contains(read.Target))
                {
                    read.Listed = true;
                    Start();
                    return;
                }
            }
            else if (read.ImageAtoms is { } atoms && read.ImageTypes is { } types)
            {
                for (int i = 0; i < atoms.Length; i++)
                {
                    if (atoms[i] != 0 && offered.Contains(atoms[i]))
                    {
                        read.Target = atoms[i];
                        read.ImageMime = types[i];
                        read.Listed = true;
                        Start();
                        return;
                    }
                }
            }
        }

        _reads.RemoveAt(0);
        switch (read.Kind)
        {
            case ReadKind.Targets:
                read.Targets.TrySetResult(data is null ? null : System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(data).ToArray());
                break;
            case ReadKind.Text:
                read.Text.TrySetResult(data is null ? null : _readTarget == Xcb.AtomString ? Encoding.Latin1.GetString(data) : Encoding.UTF8.GetString(data));
                break;
            case ReadKind.Format:
                read.Bytes.TrySetResult(data is null || !read.Listed ? null : data);
                break;
            case ReadKind.Image:
                read.Bytes.TrySetResult(data is null || !read.Listed || read.ImageMime is null
                    ? null : ClipboardFormats.ContentToPng(data, read.ImageMime, CancellationToken.None));
                break;
            default:
                read.Bytes.TrySetResult(data);
                break;
        }

        if (_reads.Count > 0 && !_disposed)
            Start();
    }

    // ---- Events ----

    public void OnSelectionNotify(XcbSelectionNotifyEvent* e)
    {
        if (e->Requestor != _window || e->Selection != _display.Atoms.Clipboard || _reads.Count == 0 || e->Target != _readTarget)
            return; // Not ours, or the late answer to a read that timed out.
        if (e->Property == Xcb.AtomNone)
        {
            if (_reads[0].Kind == ReadKind.Text && _readTarget == _display.Atoms.Utf8String)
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
        Finish(data);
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
                Finish(_incomingData?.ToArray() ?? []);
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
            _ownedImage = null;
            _ownedTargets = null;
            _ownedData = null;
            _ownedContent = null;
        }
    }

    public void OnSelectionRequest(XcbSelectionRequestEvent* e)
    {
        X11Atoms atoms = _display.Atoms;
        uint property = e->Property == Xcb.AtomNone ? e->Target : e->Property; // Obsolete clients name no property.
        bool served = false;
        if (e->Selection == atoms.Clipboard && (_ownedUtf8 is not null || _ownedImage is not null))
        {
            int others = _ownedTargets?.Length ?? 0;
            int other = _ownedTargets is { } owned && e->Target != Xcb.AtomNone ? Array.IndexOf(owned, e->Target) : -1;
            if (e->Target == atoms.Targets)
            {
                int textCount = _ownedUtf8 is not null ? 5 : 2;
                uint* targets = stackalloc uint[textCount + others];
                targets[0] = atoms.Targets;
                targets[1] = atoms.Timestamp;
                if (_ownedUtf8 is not null)
                {
                    targets[2] = atoms.Utf8String;
                    targets[3] = atoms.Text;
                    targets[4] = Xcb.AtomString;
                }
                _ownedTargets.AsSpan().CopyTo(new Span<uint>(targets + textCount, others));
                _display.SetProperty(e->Requestor, property, Xcb.AtomAtom, 32, (uint)(textCount + others), targets);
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
            else if (_ownedUtf8 is not null && (e->Target == atoms.Utf8String || e->Target == atoms.Text))
            {
                Send(e->Requestor, property, atoms.Utf8String, _ownedUtf8);
                served = true;
            }
            else if (_ownedUtf8 is not null && e->Target == Xcb.AtomString)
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
