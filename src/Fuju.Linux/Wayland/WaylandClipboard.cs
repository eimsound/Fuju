using System.Runtime.InteropServices;
using System.Text;
using Fuju.Linux.Interop;
using Fuju.Linux.Platform;
using Fuju.Linux.Wayland.Interop;
using Fuju.Linux.Wayland.Protocols;
using Fuju.Platform;

namespace Fuju.Linux.Wayland;

/// <summary>
/// The clipboard of a Wayland seat, through its <c>wl_data_device</c>: plain text and other formats, in and out.
/// </summary>
/// <remarks>
/// <para>
/// <b>Reading.</b> The compositor announces the current selection as a <c>wl_data_offer</c> with its MIME types.
/// Reading asks the offer for UTF-8 text into a pipe and reads the pipe from the event loop as the owner writes it,
/// so a slow owner does not block the UI thread; the task completes when the owner closes its end. When the platform
/// owns the selection itself, the text is returned directly. Text types are tried in the order
/// <c>text/plain;charset=utf-8</c>, <c>UTF8_STRING</c>, <c>text/plain</c>, <c>TEXT</c>, <c>STRING</c>. Another format is
/// read the same way under the type the offer names it by (MIME types compared without regard to case), decoded by
/// <see cref="ClipboardFormats.Decode"/>; the offer's types, which the compositor sends before the selection, say
/// whether it is there without reading.
/// </para>
/// <para>
/// <b>Writing.</b> A <c>wl_data_source</c> offering those types becomes the selection, which needs the serial of a
/// recent input event (the platform keeps the last one). Each request for the text gets a descriptor that is written
/// from the event loop without blocking. The source stays until another client takes the selection. Content with other
/// formats offers each under its MIME type (<c>text/html</c>, <c>text/markdown</c>, …) beside the text types and serves
/// it as UTF-8 when that type is asked for. Files are offered in the types of <see cref="ClipboardFiles"/>, without the
/// text ones.
/// </para>
/// </remarks>
internal sealed unsafe class WaylandClipboard : WaylandListener, IClipboard, IDisposable
{
    private static readonly byte[][] TextTypes =
    [
        "text/plain;charset=utf-8\0"u8.ToArray(),
        "UTF8_STRING\0"u8.ToArray(),
        "text/plain\0"u8.ToArray(),
        "TEXT\0"u8.ToArray(),
        "STRING\0"u8.ToArray(),
    ];

    private readonly WaylandDisplay _display;
    private readonly WaylandSeat _seat;
    private nint _device;
    private nint _selection;
    private int _selectionTypes; // Bit i: the offer has TextTypes[i].
    private readonly Dictionary<nint, Offer> _offers = [];
    private nint _beforeWrite, _afterWrite;
    private bool _selectionChanged;
    private TaskCompletionSource<bool>? _write;
    private TimerSource? _writeTimeout;
    private nint _source;
    private byte[]? _sourceText;
    private string? _sourceString;
    private byte[]? _sourceImage; // PNG.
    private ClipboardFiles? _sourceFiles;
    private byte[][]? _sourceTypes; // The other formats' MIME types, null-terminated.
    private byte[][]? _sourceData; // Their data, as UTF-8.
    private ClipboardContent? _sourceContent;

    /// <summary>What an offer offers: the text types (bit i for <see cref="TextTypes"/>[i]) and every MIME type by name.</summary>
    private sealed class Offer
    {
        public int TextTypes;
        public List<string> Types = [];
    }

    public WaylandClipboard(WaylandDisplay display, WaylandSeat seat, nint device)
        : base(display.Platform)
    {
        _display = display;
        _seat = seat;
        _device = device;
        Listen(device);
    }

    /// <summary>Drag and drop on the same device, once a window takes drops or starts a drag; null before.</summary>
    internal WaylandDragHook? DragHook { get; set; }

    /// <summary>The <c>wl_data_device</c>.</summary>
    internal nint Device => _device;

    /// <summary>Whether the platform's own data source is the selection.</summary>
    public bool OwnsSelection => _source != 0 && _write is null;

    /// <inheritdoc/>
    public bool SupportsCustomFormats => true;

    /// <inheritdoc/>
    public bool SupportsImages => true;

    /// <inheritdoc/>
    public bool SupportsFiles => true;

    /// <inheritdoc/>
    public bool SupportsCutFiles => true;

    /// <inheritdoc/>
    public bool? HasText => _source != 0 ? !string.IsNullOrEmpty(_sourceString) : _selection != 0 && _selectionTypes != 0;

    /// <inheritdoc/>
    public bool? HasImage => _source != 0 ? _sourceImage is not null : Offered(ClipboardFormats.ImageTypes) is not null;

    /// <inheritdoc/>
    public bool? HasFiles => _source != 0 ? _sourceFiles is not null : Offered(ClipboardFiles.OfferedTypes) is not null;

    /// <inheritdoc />
    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        _display.Platform.RequireUiThread();
        if (_source != 0)
            return ValueTask.FromResult(_sourceString);
        if (_selection == 0 || _selectionTypes == 0)
            return ValueTask.FromResult<string?>(null);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);

        int type = System.Numerics.BitOperations.TrailingZeroCount(_selectionTypes);
        return new ValueTask<string?>(ClipboardFormats.ReadText(ReceiveBytes(TextTypes[type], cancellationToken)));
    }

    /// <inheritdoc />
    public ValueTask<byte[]?> GetImageAsync(CancellationToken cancellationToken = default)
    {
        _display.Platform.RequireUiThread();
        if (_source != 0)
            return ValueTask.FromResult<byte[]?>(_sourceImage is { } own ? [.. own] : null);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<byte[]?>(cancellationToken);
        if (Offered(ClipboardFormats.ImageTypes) is not { } source)
            return ValueTask.FromResult<byte[]?>(null);
        return new ValueTask<byte[]?>(ClipboardFormats.ReadImage(ReceiveBytes(source.Offered, cancellationToken), source.Mime, cancellationToken));
    }

    /// <inheritdoc />
    public ValueTask<StorageItem[]?> GetFilesAsync(CancellationToken cancellationToken = default)
    {
        _display.Platform.RequireUiThread();
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<StorageItem[]?>(cancellationToken);
        if (_source != 0)
            return ValueTask.FromResult(_sourceFiles?.Items);
        return HasFiles == true
            ? new ValueTask<StorageItem[]?>(ClipboardFiles.ReadAsync(_display.Platform, types => ReadOffered(types, cancellationToken), cancellationToken))
            : ValueTask.FromResult<StorageItem[]?>(null);
    }

    /// <summary>Reads the first of the types the selection offers; null when it offers none.</summary>
    private Task<ClipboardData?> ReadOffered(string[] types, CancellationToken cancellationToken) =>
        Offered(types) is { } type
            ? ClipboardFormats.OfType(type.Mime, ReceiveBytes(type.Offered, cancellationToken))
            : System.Threading.Tasks.Task.FromResult<ClipboardData?>(null);

    /// <inheritdoc />
    public ValueTask<bool> HasCutFilesAsync(CancellationToken cancellationToken = default)
    {
        _display.Platform.RequireUiThread();
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<bool>(cancellationToken);
        if (_source != 0)
            return ValueTask.FromResult(_sourceFiles is { IsCut: true });
        return Offered(ClipboardFiles.CutTypes) is { } type
            ? new ValueTask<bool>(ClipboardFiles.SaysCutAsync(ReceiveBytes(type.Offered, cancellationToken)))
            : ValueTask.FromResult(false);
    }

    /// <inheritdoc />
    public ValueTask<bool> SetFilesAsync(IReadOnlyList<StorageItem> files, bool cut = false)
    {
        _display.Platform.RequireUiThread();
        if (ClipboardFiles.From(files, cut, _display.Platform) is not { } copied || !CreateSource())
            return ValueTask.FromResult(false);
        byte[][] types = Array.ConvertAll(copied.Types, type => Encoding.UTF8.GetBytes(type + "\0"));
        foreach (byte[] mime in types)
        {
            fixed (byte* p = mime)
                WlDataSource.Offer(_source, p);
        }

        _sourceFiles = copied;
        _sourceTypes = types;
        _sourceData = copied.Data;
        return SetSelection();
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
        if (_source != 0)
            return ValueTask.FromResult(_sourceContent?.Get(mimeType) ?? _sourceFiles?.Get(mimeType));
        if (OfferedType(mimeType) is not { } offered)
            return ValueTask.FromResult<string?>(null);
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<string?>(cancellationToken);
        return new ValueTask<string?>(ClipboardFormats.ReadText(ReceiveBytes(offered, cancellationToken)));
    }

    /// <inheritdoc />
    public ValueTask<bool> HasFormatAsync(string mimeType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        _display.Platform.RequireUiThread();
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<bool>(cancellationToken);
        if (ClipboardFormats.IsPlainText(mimeType))
            return ValueTask.FromResult(_source != 0 ? _sourceString is not null : _selection != 0 && _selectionTypes != 0);
        if (_source != 0)
            return ValueTask.FromResult(_sourceContent?.Get(mimeType) is not null || _sourceFiles?.Get(mimeType) is not null || (_sourceImage is not null && ClipboardFormats.IsPng(mimeType)));
        return ValueTask.FromResult(OfferedType(mimeType) is not null);
    }

    /// <summary>The selection's type that names a MIME type, as the offer spells it; null if it offers none.</summary>
    private string? OfferedType(string mimeType)
    {
        if (_selection == 0 || !_offers.TryGetValue(_selection, out Offer? offer))
            return null;
        foreach (string type in offer.Types)
        {
            if (string.Equals(type, mimeType, StringComparison.OrdinalIgnoreCase))
                return type;
        }

        return null;
    }

    /// <summary>
    /// The first of the types, in preference order, that the selection has, as the offer spells it and the MIME type it
    /// matched; null if it offers none of them.
    /// </summary>
    private (string Offered, string Mime)? Offered(string[] types)
    {
        if (_selection == 0 || !_offers.TryGetValue(_selection, out Offer? offer))
            return null;
        foreach (string preferred in types)
        {
            foreach (string type in offer.Types)
            {
                if (string.Equals(type, preferred, StringComparison.OrdinalIgnoreCase))
                    return (type, preferred);
            }
        }

        return null;
    }

    private Task<byte[]?> ReceiveBytes(string type, CancellationToken cancellationToken) =>
        ReceiveBytes(Encoding.UTF8.GetBytes(type + "\0"), cancellationToken);

    /// <summary>Asks the selection for a type (null-terminated) into a pipe, read from the event loop.</summary>
    private Task<byte[]?> ReceiveBytes(byte[] mime, CancellationToken cancellationToken)
    {
        int* fds = stackalloc int[2];
        if (Libc.pipe2(fds, Libc.O_CLOEXEC) != 0)
            return System.Threading.Tasks.Task.FromResult<byte[]?>(null);
        fixed (byte* p = mime)
            WlDataOffer.Receive(_selection, p, fds[1]);
        _display.Flush();
        Libc.close(fds[1]);
        Libc.SetNonBlocking(fds[0]);
        return new PipeReader(_display.Platform, fds[0], cancellationToken).Task;
    }

    /// <inheritdoc />
    public ValueTask<bool> SetTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Own(text, null);
    }

    /// <inheritdoc />
    public ValueTask<bool> SetImageAsync(ReadOnlyMemory<byte> png)
    {
        if (!ClipboardImage.IsPng(png.Span))
            return ValueTask.FromResult(false);
        return OwnImage(png.ToArray());
    }

    /// <inheritdoc />
    public ValueTask<bool> SetContentAsync(ClipboardContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.FormatCount == 0)
            return SetTextAsync(content.Text);
        return Own(content.Text, content);
    }

    /// <summary>Makes a new data source of the text and the content's other formats the selection.</summary>
    private ValueTask<bool> Own(string text, ClipboardContent? content)
    {
        if (!CreateSource())
            return new(false);
        foreach (byte[] mime in TextTypes)
        {
            fixed (byte* p = mime)
                WlDataSource.Offer(_source, p);
        }
        if (content is not null)
        {
            List<byte[]> types = [], data = [];
            for (int i = 0; i < content.FormatCount; i++)
            {
                string mimeType = content.GetMimeType(i);
                if (ClipboardFormats.IsPlainText(mimeType))
                    continue; // The content's text is the plain text.
                byte[] mime = Encoding.UTF8.GetBytes(mimeType + "\0");
                fixed (byte* p = mime)
                    WlDataSource.Offer(_source, p);
                types.Add(mime);
                data.Add(Encoding.UTF8.GetBytes(content.GetData(i)));
            }
            _sourceTypes = [.. types];
            _sourceData = [.. data];
            _sourceContent = content;
        }
        _sourceString = text;
        _sourceText = Encoding.UTF8.GetBytes(text);
        return SetSelection();
    }

    /// <summary>Makes a new data source offering the PNG image the selection.</summary>
    private ValueTask<bool> OwnImage(byte[] png)
    {
        if (!CreateSource())
            return new(false);
        byte[] mime = "image/png\0"u8.ToArray();
        fixed (byte* p = mime)
            WlDataSource.Offer(_source, p);
        _sourceImage = png;
        return SetSelection();
    }

    private bool CreateSource()
    {
        _display.Platform.RequireUiThread();
        if (_display.DataDeviceManager == 0 || _device == 0 || _seat.LastInputSerial == 0 || !_seat.CanSetSelection)
            return false;
        nint source = WlDataDeviceManager.CreateDataSource(_display.DataDeviceManager);
        if (source == 0)
            return false;
        DestroySource();
        _source = source;
        Listen(source);
        return true;
    }

    private ValueTask<bool> SetSelection()
    {
        // A selection event carries no source id. Bracket the request in the same flush so that a queued
        // offer (including another client's copy that made our serial stale) cannot count as our answer.
        _beforeWrite = WlDisplay.Sync(_display.Display);
        WlDataDevice.SetSelection(_device, _source, _seat.LastInputSerial);
        _afterWrite = WlDisplay.Sync(_display.Display);
        if (_beforeWrite == 0 || _afterWrite == 0 || !_display.Flush())
        {
            DestroySource();
            return new(false);
        }
        Listen(_beforeWrite);
        Listen(_afterWrite);
        _write = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _writeTimeout ??= new TimerSource(Owner.Loop, _ => DestroySource());
        _writeTimeout.Start(3000, 0); // Ours: the same limit as a selection wait on X11.
        return new(_write.Task);
    }

    private bool SelectionMatchesSource()
    {
        if (_sourceImage is not null)
            return OfferedType("image/png") is not null;
        if (_sourceFiles is { } files)
            return Array.TrueForAll(files.Types, type => OfferedType(type) is not null);
        if (_selectionTypes != (1 << TextTypes.Length) - 1)
            return false;
        if (_sourceContent is { } content)
        {
            for (int i = 0; i < content.FormatCount; i++)
            {
                string type = content.GetMimeType(i);
                if (!ClipboardFormats.IsPlainText(type) && OfferedType(type) is null)
                    return false;
            }
        }
        return true;
    }

    private void FinishWrite(bool accepted)
    {
        if (_beforeWrite != 0)
            WaylandClient.ProxyDestroy(_beforeWrite);
        if (_afterWrite != 0)
            WaylandClient.ProxyDestroy(_afterWrite);
        _beforeWrite = _afterWrite = 0;
        _selectionChanged = false;
        _writeTimeout?.Stop();
        _write?.TrySetResult(accepted);
        _write = null;
    }

    /// <summary>What the source serves for a requested MIME type: a format, the image, or the text.</summary>
    private byte[]? SourceDataFor(byte* requested)
    {
        ReadOnlySpan<byte> mime = new(requested, (int)Libc.strlen(requested) + 1);
        if (_sourceTypes is { } types)
        {
            for (int i = 0; i < types.Length; i++)
            {
                if (mime.SequenceEqual(types[i]))
                    return _sourceData![i];
            }
        }

        if (_sourceImage is not null)
            return mime.SequenceEqual("image/png\0"u8) ? _sourceImage : null;
        return _sourceText;
    }

    public void Dispose()
    {
        DragHook?.Dispose();
        DragHook = null;
        ReleaseSource();
        foreach (nint offer in _offers.Keys)
            WlDataOffer.Destroy(offer);
        _offers.Clear();
        _selection = 0;
        if (_device != 0)
        {
            if (WaylandClient.ProxyGetVersion(_device) >= 2)
                WlDataDevice.Release(_device);
            else
                WaylandClient.ProxyDestroy(_device);
        }
        _device = 0;
        ReleaseHandle();
    }

    protected override void OnEvent(nint proxy, uint opcode, WlArgument* args)
    {
        if (proxy == _beforeWrite)
        {
            WaylandClient.ProxyDestroy(_beforeWrite);
            _beforeWrite = 0;
            return;
        }
        if (proxy == _afterWrite)
        {
            if (_selectionChanged && SelectionMatchesSource())
                FinishWrite(true);
            else
                DestroySource(); // A compositor can silently ignore a stale serial.
            return;
        }
        if (proxy == _device)
        {
            switch (opcode)
            {
                case WlDataDevice.Events.DataOffer:
                    _offers[args[0].O] = new Offer();
                    Listen(args[0].O);
                    DragHook?.OnDataOffer(args[0].O);
                    return;
                case WlDataDevice.Events.Selection:
                {
                    nint offer = args[0].O;
                    if (_selection != 0 && _selection != offer)
                        DestroyOffer(_selection);
                    if (_beforeWrite == 0 && _afterWrite != 0)
                        _selectionChanged = offer != 0;
                    _selection = offer;
                    _selectionTypes = offer != 0 && _offers.TryGetValue(offer, out Offer? selected) ? selected.TextTypes : 0;
                    return;
                }
                case WlDataDevice.Events.Enter:
                    if (DragHook is { } hook)
                    {
                        _offers.Remove(args[4].O); // The drag's offer is the hook's now.
                        hook.OnDeviceEvent(opcode, args);
                    }
                    else if (args[4].O != 0 && args[4].O != _selection)
                    {
                        DestroyOffer(args[4].O); // Without drag and drop the offer of a drag is not needed.
                    }
                    return;
                case WlDataDevice.Events.Leave:
                case WlDataDevice.Events.Motion:
                case WlDataDevice.Events.Drop:
                    DragHook?.OnDeviceEvent(opcode, args);
                    return;
            }
            return;
        }

        if (proxy == _source)
        {
            if (opcode == WlDataSource.Events.Send)
            {
                int fd = args[1].H;
                if (_sourceFiles is { StartTransfer: { } start } && new ReadOnlySpan<byte>(args[0].S, (int)Libc.strlen(args[0].S) + 1).SequenceEqual(_sourceTypes![0]))
                {
                    // The descriptor stays open until the portal has given the key.
                    start(key =>
                    {
                        if (key is null)
                        {
                            Libc.close(fd);
                            return;
                        }
                        Libc.SetNonBlocking(fd);
                        _ = new PipeWriter(_display.Platform, fd, key);
                    });
                    return;
                }
                byte[]? data = SourceDataFor(args[0].S);
                if (data is null)
                {
                    Libc.close(fd);
                    return;
                }
                Libc.SetNonBlocking(fd);
                _ = new PipeWriter(_display.Platform, fd, data);
            }
            else if (opcode == WlDataSource.Events.Cancelled)
            {
                DestroySource();
            }
            return;
        }

        DragHook?.OnOfferEvent(proxy, opcode, args);
        if (opcode == WlDataOffer.Events.Offer && _offers.TryGetValue(proxy, out Offer? offered))
        {
            ReadOnlySpan<byte> mime = new(args[0].S, (int)Libc.strlen(args[0].S) + 1);
            for (int i = 0; i < TextTypes.Length; i++)
            {
                if (mime.SequenceEqual(TextTypes[i]))
                    offered.TextTypes |= 1 << i;
            }
            offered.Types.Add(Encoding.UTF8.GetString(mime[..^1]));
            if (proxy == _selection)
                _selectionTypes = offered.TextTypes;
        }
    }

    private void DestroyOffer(nint offer)
    {
        if (_offers.Remove(offer))
            WlDataOffer.Destroy(offer);
    }

    /// <summary>Releases the write and its timer when the seat or its connection goes away.</summary>
    internal void ReleaseSource()
    {
        DestroySource();
        _writeTimeout?.Dispose();
        _writeTimeout = null;
    }

    private void DestroySource()
    {
        if (_source == 0)
            return;
        FinishWrite(false);
        WlDataSource.Destroy(_source);
        _source = 0;
        _sourceText = null;
        _sourceString = null;
        _sourceImage = null;
        _sourceFiles = null;
        _sourceTypes = null;
        _sourceData = null;
        _sourceContent = null;
    }

    /// <summary>Reads a pipe to its end from the event loop, then completes with the bytes.</summary>
    private sealed class PipeReader : IEventSource
    {
        private readonly LinuxPlatform _platform;
        private readonly TaskCompletionSource<byte[]?> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly CancellationTokenRegistration _cancellation;
        private int _fd;
        private byte[] _buffer = new byte[4096];
        private int _length;

        public PipeReader(LinuxPlatform platform, int fd, CancellationToken cancellationToken)
        {
            _platform = platform;
            _fd = fd;
            platform.Loop.Add(this);
            if (cancellationToken.CanBeCanceled)
                _cancellation = cancellationToken.Register(static state => ((PipeReader)state!).Cancel(), this);
        }

        public Task<byte[]?> Task => _completion.Task;

        public int Fd => _fd;

        public short Events => Libc.POLLIN;

        public void OnReady(short revents)
        {
            while (true)
            {
                if (_length == _buffer.Length)
                    Array.Resize(ref _buffer, _buffer.Length * 2);
                nint read;
                fixed (byte* p = _buffer)
                    read = Libc.read(_fd, p + _length, (nuint)(_buffer.Length - _length));
                if (read > 0)
                {
                    _length += (int)read;
                    continue;
                }
                if (read < 0 && Marshal.GetLastPInvokeError() == Libc.EAGAIN && (revents & (Libc.POLLHUP | Libc.POLLERR)) == 0)
                    return; // More later.
                Finish(read < 0 && Marshal.GetLastPInvokeError() != Libc.EAGAIN ? null : _buffer.AsSpan(0, _length).ToArray());
                return;
            }
        }

        private void Cancel()
        {
            // Cancellation may come from any thread; the descriptor belongs to the UI thread.
            _platform.Post(() => Finish(null, canceled: true));
        }

        private void Finish(byte[]? data, bool canceled = false)
        {
            if (_fd < 0)
                return;
            _platform.Loop.Remove(this);
            Libc.close(_fd);
            _fd = -1;
            _cancellation.Dispose();
            if (canceled)
                _completion.TrySetCanceled();
            else
                _completion.TrySetResult(data);
        }
    }

    /// <summary>Writes the selection's text into a requester's descriptor from the event loop, then closes it.</summary>
    private sealed class PipeWriter : IEventSource
    {
        private readonly LinuxPlatform _platform;
        private readonly byte[] _data;
        private int _fd;
        private int _written;

        public PipeWriter(LinuxPlatform platform, int fd, byte[] data)
        {
            _platform = platform;
            _fd = fd;
            _data = data;
            platform.Loop.Add(this);
        }

        public int Fd => _fd;

        public short Events => Libc.POLLOUT;

        public void OnReady(short revents)
        {
            if ((revents & (Libc.POLLERR | Libc.POLLHUP | Libc.POLLNVAL)) == 0)
            {
                while (_written < _data.Length)
                {
                    nint written;
                    fixed (byte* p = _data)
                        written = Libc.write(_fd, p + _written, (nuint)(_data.Length - _written));
                    if (written > 0)
                    {
                        _written += (int)written;
                        continue;
                    }
                    if (written < 0 && Marshal.GetLastPInvokeError() == Libc.EAGAIN)
                        return;
                    break;
                }
            }
            _platform.Loop.Remove(this);
            Libc.close(_fd);
            _fd = -1;
        }
    }
}
