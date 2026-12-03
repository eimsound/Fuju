using Fuju.Platform;

namespace Fuju.Input;

/// <summary>The data of a drag over or dropped on a drop target.</summary>
/// <remarks>
/// <para>
/// <b>While the drag hovers only its formats are visible</b> (<see cref="Formats"/>, <see cref="Contains"/>), so a target
/// can show whether it accepts it; the data itself is read after the drop, with the asynchronous getters, because some
/// systems allow nothing else. A read must be started in the drop handler (before it returns, or before its first
/// <c>await</c> completes); it may complete later. Once the drop handler has finished the data is released and
/// reading throws <see cref="ObjectDisposedException"/>. Both misuses throw from the call itself.
/// </para>
/// <para>
/// <b>Drags within the application</b> (<see cref="IsLocal"/>) read straight from the drag source's providers: nothing
/// is serialised. <see cref="GetLocal"/> returns the application's own object for a custom format, and works during
/// hover too, so a target can look at what is dragged before it accepts it.
/// </para>
/// </remarks>
public sealed class DragData
{
    private readonly IPlatformDragData? _platform;
    private readonly DragSession? _local;
    private readonly DataFormat[] _formats;
    private bool _readable;
    private bool _released;

    internal DragData(IPlatformDragData platform)
    {
        _platform = platform;
        _local = platform.LocalSource as DragSession;
        _formats = _local?.Formats ?? platform.Formats ?? [];
    }

    /// <summary>The formats the drag offers, in the source's order.</summary>
    public ReadOnlySpan<DataFormat> Formats => _formats;

    /// <summary>Whether the drag was started by this application, in any of its windows.</summary>
    public bool IsLocal => _local is not null;

    /// <summary>Whether the drag offers a format.</summary>
    public bool Contains(DataFormat format)
    {
        foreach (DataFormat offered in _formats)
        {
            if (offered == format)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The application's own object for a custom format, when the drag was started by this application; otherwise
    /// <see langword="null"/>. The source's provider runs once per drag, on first use. Works while the drag hovers.
    /// </summary>
    public object? GetLocal(DataFormat format)
    {
        ThrowIfReleased();
        return _local?.Value(format);
    }

    /// <summary>Reads the text. Only after the drop.</summary>
    /// <returns>The text, or <see langword="null"/> if the drag has none.</returns>
    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default) =>
        As<string>(ReadAsync(DataFormat.Text, cancellationToken));

    /// <summary>Reads the URL. Only after the drop.</summary>
    /// <returns>The URL, or <see langword="null"/> if the drag has none.</returns>
    public ValueTask<string?> GetUrlAsync(CancellationToken cancellationToken = default) =>
        As<string>(ReadAsync(DataFormat.Url, cancellationToken));

    /// <summary>
    /// Reads the files and folders: <see cref="FileItem"/>s and <see cref="FolderItem"/>s, read and written through
    /// the items as those a <see cref="FilePicker"/> returns. Only after the drop.
    /// </summary>
    /// <returns>The files and folders, or <see langword="null"/> if the drag has none.</returns>
    public ValueTask<StorageItem[]?> GetFilesAsync(CancellationToken cancellationToken = default) =>
        As<StorageItem[]>(ReadAsync(DataFormat.Files, cancellationToken));

    /// <summary>
    /// Reads a custom format as bytes: what the source's serialiser produced. Only after the drop. For a drag within
    /// the application, prefer <see cref="GetLocal"/>, which does not serialise.
    /// </summary>
    /// <returns>The bytes, or <see langword="null"/> if the drag has none in that format.</returns>
    public ValueTask<byte[]?> GetBytesAsync(DataFormat format, CancellationToken cancellationToken = default) =>
        As<byte[]>(ReadAsync(format, cancellationToken));

    /// <summary>The read's result as a <typeparamref name="T"/>, without an asynchronous step when the read has completed.</summary>
    private static ValueTask<T?> As<T>(ValueTask<object?> read)
        where T : class =>
        read.IsCompletedSuccessfully ? new ValueTask<T?>(read.Result as T) : AsAsync<T>(read);

    private static async ValueTask<T?> AsAsync<T>(ValueTask<object?> read)
        where T : class =>
        await read.ConfigureAwait(true) as T;

    /// <summary>Checks synchronously that reading is allowed, so that a misuse throws from the call, then reads.</summary>
    private ValueTask<object?> ReadAsync(DataFormat format, CancellationToken cancellationToken)
    {
        ThrowIfReleased();
        if (!_readable)
            throw new InvalidOperationException("Drag data can only be read once it has been dropped; while it hovers, only its formats are visible.");
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<object?>(cancellationToken);
        if (!Contains(format))
            return new ValueTask<object?>((object?)null);
        if (_local is { } local)
            return new ValueTask<object?>(local.Read(format));
        return _platform!.ReadAsync(format, cancellationToken);
    }

    /// <summary>The drop happened: reading is allowed from now on.</summary>
    internal void AllowReading() => _readable = true;

    /// <summary>The drag left or the drop handler finished: gives the platform's data back.</summary>
    internal void Release()
    {
        if (_released)
            return;
        _released = true;
        _platform?.Dispose();
    }

    private void ThrowIfReleased() => ObjectDisposedException.ThrowIf(_released, this);
}

/// <summary>
/// What a drag source offers, created when the drag starts. Every provider is called lazily, when a target reads the
/// format, and may never be called.
/// </summary>
/// <remarks>
/// <para>
/// <c>new DragContent { Text = () =&gt; card.Title }.Add(CardFormat, () =&gt; card, Serialize)</c>
/// </para>
/// <para>
/// Providers run on the UI thread and must return promptly: a target in another process waits for them. A drop within
/// the application calls them directly and never serialises. A custom format without a serialiser is offered only
/// within the application.
/// </para>
/// <para>
/// On macOS the file provider is called when the drag starts, because each file is a separate item on the drag's
/// pasteboard; the others stay lazy.
/// </para>
/// </remarks>
public sealed class DragContent
{
    private DataFormat[] _custom = [];
    private Func<object>[] _values = [];
    private Func<object, byte[]>?[] _serializers = [];

    /// <summary>Provides plain text.</summary>
    public Func<string>? Text { get; init; }

    /// <summary>Provides a URL.</summary>
    public Func<string>? Url { get; init; }

    /// <summary>Provides the full paths of files and folders.</summary>
    public Func<string[]>? Files { get; init; }

    /// <summary>The effects the source allows; copy and move by default.</summary>
    public DragEffects AllowedEffects { get; init; } = DragEffects.Copy | DragEffects.Move;

    /// <summary>
    /// The node drawn under the pointer: by default the node the drag starts from. It must be mounted in the same
    /// window; it is rendered once, as it looks when the drag starts.
    /// </summary>
    public Node? Image { get; init; }

    /// <summary>Whether to draw no image at all.</summary>
    public bool NoImage { get; init; }

    /// <summary>Adds a custom format.</summary>
    /// <param name="format">A custom format (<see cref="DataFormat.Custom"/>).</param>
    /// <param name="value">Provides the application's object; a drop within the application receives it as is.</param>
    /// <param name="serialize">
    /// Turns the object into bytes for other processes; <see langword="null"/> to offer the format only within the
    /// application.
    /// </param>
    /// <returns>This object.</returns>
    public DragContent Add(DataFormat format, Func<object> value, Func<object, byte[]>? serialize = null)
    {
        if (format.Kind != DataFormatKind.Custom)
            throw new ArgumentException("Only custom formats are added this way; text, URLs and files have their own properties.", nameof(format));
        ArgumentNullException.ThrowIfNull(value);
        int n = _custom.Length;
        Array.Resize(ref _custom, n + 1);
        Array.Resize(ref _values, n + 1);
        Array.Resize(ref _serializers, n + 1);
        _custom[n] = format;
        _values[n] = value;
        _serializers[n] = serialize;
        return this;
    }

    internal ReadOnlySpan<DataFormat> CustomFormats => _custom;

    internal int IndexOf(DataFormat format)
    {
        for (int i = 0; i < _custom.Length; i++)
        {
            if (_custom[i] == format)
                return i;
        }

        return -1;
    }

    internal Func<object> ValueAt(int index) => _values[index];

    internal Func<object, byte[]>? SerializerAt(int index) => _serializers[index];
}

/// <summary>How a drag that started from a drag source ended.</summary>
public readonly struct DragResult : IEquatable<DragResult>
{
    /// <summary>Creates a result.</summary>
    /// <param name="Effect">What the drop did; <see cref="DragEffects.None"/> when cancelled.</param>
    public DragResult(DragEffects Effect)
    {
        this.Effect = Effect;
    }

    /// <summary>
    /// What the drop did: one effect, or <see cref="DragEffects.None"/> when the drag was cancelled or no target took
    /// it. After <see cref="DragEffects.Move"/> the source removes what it dragged.
    /// </summary>
    public DragEffects Effect { get; }

    /// <summary>Whether the drag was cancelled, or dropped where nothing took it.</summary>
    public bool IsCancelled => Effect == DragEffects.None;

    /// <inheritdoc/>
    public bool Equals(DragResult other) => Effect == other.Effect;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is DragResult other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => (int)Effect;

    /// <summary>Whether two results are equal.</summary>
    public static bool operator ==(DragResult left, DragResult right) => left.Equals(right);

    /// <summary>Whether two results differ.</summary>
    public static bool operator !=(DragResult left, DragResult right) => !left.Equals(right);
}

/// <summary>A drag entering, moving over or dropped on a drop target.</summary>
/// <remarks>
/// For enter and over, a window reuses one instance, valid only during the handler call. A drop handler gets an
/// instance of its own, which an asynchronous handler may keep across its <c>await</c>s.
/// </remarks>
public sealed class DropEventArgs
{
    internal DropEventArgs(WindowHost window)
    {
        Host = window;
    }

    /// <summary>The window the drag is over.</summary>
    public AppWindow Window => Host.AppWindow;

    /// <summary>The host of the window the event arrived in (a popup's own, for an event in a popup).</summary>
    internal WindowHost Host { get; }

    /// <summary>The drop target: the node whose handler runs.</summary>
    public Node Target { get; private set; } = null!;

    /// <summary>The drag's data: formats now, contents after the drop.</summary>
    public DragData Data { get; private set; } = null!;

    /// <summary>Where the pointer is, in logical window coordinates.</summary>
    public Point Position { get; private set; }

    /// <summary>Where the pointer is relative to the target's top-left corner, as of the last layout.</summary>
    public Point LocalPosition { get; private set; }

    /// <summary>The effects the source allows, narrowed by the modifier keys held and the target's own effects.</summary>
    public DragEffects AllowedEffects { get; private set; }

    /// <summary>The modifier keys held.</summary>
    public KeyModifiers Modifiers { get; private set; }

    /// <summary>
    /// The effect a drop would have. It starts as the framework's choice among <see cref="AllowedEffects"/> (move for
    /// a drag within the application, copy for one from elsewhere, where allowed); a handler may change it. Set it to
    /// <see cref="DragEffects.None"/> in an enter handler to refuse the drag, so that it goes on to an enclosing target;
    /// in an over handler, to refuse it at this position. A value outside <see cref="AllowedEffects"/> counts as
    /// <see cref="DragEffects.None"/>. In a drop handler, a change made before its first <c>await</c> is what the
    /// source is told.
    /// </summary>
    public DragEffects Effect { get; set; }

    internal void Reset(Node target, DragData data, Point position, DragEffects allowed, KeyModifiers modifiers, DragEffects effect)
    {
        Target = target;
        Data = data;
        Position = position;
        LocalPosition = PointerTracking.ToLocal(target, position);
        AllowedEffects = allowed;
        Modifiers = modifiers;
        Effect = effect;
    }
}
