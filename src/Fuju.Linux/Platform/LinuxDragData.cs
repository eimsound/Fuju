using Fuju.Linux.Portal;
using Fuju.Platform;

namespace Fuju.Linux.Platform;

/// <summary>
/// The data of a drag over a window, on either backend: the offered types (MIME names), the formats they carry, and a
/// read that asks the backend for one type's bytes and decodes them (<see cref="DragFormats"/>).
/// </summary>
/// <remarks>
/// A drag this process started carries its source (<see cref="LocalSource"/>) and the source's own formats; the core
/// reads from the source directly, and a read here asks the source too, so nothing goes through the window system.
/// Reading before the drop throws, as the contract allows nothing else on the web; disposing cancels the reads still
/// running and lets the backend end the transfer (<see cref="OnDisposed"/>).
/// </remarks>
internal abstract class LinuxDragData : IPlatformDragData
{
    private CancellationTokenSource? _disposal;

    protected LinuxDragData(string[] types, IPlatformDragSource? local, bool directSave = false)
    {
        Types = types;
        LocalSource = local;
        Formats = local?.Formats ?? DragFormats.FormatsOf(types, directSave);
    }

    /// <summary>The offered types.</summary>
    public string[] Types { get; }

    /// <inheritdoc />
    public DataFormat[] Formats { get; }

    /// <inheritdoc />
    public IPlatformDragSource? LocalSource { get; }

    /// <summary>The platform the drag is on.</summary>
    protected abstract LinuxPlatform Platform { get; }

    /// <summary>Whether the drag was dropped on the window (reads are allowed from then on).</summary>
    public bool IsDropped { get; private set; }

    /// <summary>Whether the core has disposed the data.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Marks the drag dropped; reads are allowed from now on.</summary>
    public void MarkDropped() => IsDropped = true;

    /// <inheritdoc />
    public async ValueTask<object?> ReadAsync(DataFormat format, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (!IsDropped)
            throw new InvalidOperationException("Drag data can be read only after the drop.");
        if (LocalSource is { } local)
        {
            object? provided = local.Provide(format);
            if (format.Kind == DataFormatKind.Files && provided is string[] paths)
            {
                var items = new StorageItem[paths.Length];
                for (int i = 0; i < paths.Length; i++)
                    items[i] = StorageItem.FromPath(paths[i]);
                return items;
            }
            return provided;
        }

        string? type = DragFormats.TypeToRead(format, Types);
        _disposal ??= new CancellationTokenSource();
        using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(_disposal.Token, cancellationToken);
        object? read = null;
        if (format.Kind == DataFormatKind.Files && FileTransfer.TypeIn(Types) is { } transfer)
        {
            // Before the URIs, whose paths may be out of this process's reach.
            byte[]? key = await ReadBytesAsync(transfer, linked.Token).ConfigureAwait(true);
            if (key is not null)
                read = await FileTransfer.RetrieveAsync(Platform, key, linked.Token).ConfigureAwait(true);
            cancellationToken.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(IsDisposed, this);
        }

        if (read is null && type is not null)
        {
            byte[]? bytes = await ReadBytesAsync(type, linked.Token).ConfigureAwait(true);
            cancellationToken.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            read = bytes is null ? null : DragFormats.Decode(format, type, bytes);
        }

        if (read is null && format.Kind == DataFormatKind.Files)
        {
            read = await ReadUnsavedAsync(linked.Token).ConfigureAwait(true);
            cancellationToken.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(IsDisposed, this);
        }

        return read;
    }

    /// <summary>
    /// A file the source has not on the disk, written to a temporary folder for this drop; null where the window system or
    /// the source has no way to.
    /// </summary>
    protected virtual Task<StorageItem[]?> ReadUnsavedAsync(CancellationToken cancellationToken) => Task.FromResult<StorageItem[]?>(null);

    /// <summary>Reads one offered type's bytes; null if the source gave none. Completes on the UI thread's loop.</summary>
    protected abstract Task<byte[]?> ReadBytesAsync(string type, CancellationToken cancellationToken);

    /// <summary>The core is done with the data: the backend ends the transfer (Wayland's <c>finish</c>, XDND's <c>XdndFinished</c>).</summary>
    protected abstract void OnDisposed();

    /// <inheritdoc />
    public void Dispose()
    {
        if (IsDisposed)
            return;
        IsDisposed = true;
        _disposal?.Cancel();
        _disposal?.Dispose();
        OnDisposed();
    }
}
