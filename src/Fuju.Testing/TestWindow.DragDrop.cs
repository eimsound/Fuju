using Fuju.Platform;

namespace Fuju.Testing;

/// <summary>
/// The window's drag and drop and file pickers: it records what the core asks (a drop registration, a drag, a picker)
/// and lets a test play the system's part. <see cref="UITest"/> has the same by intent: <see cref="UITest.DragAndDrop(Node, Node, KeyModifiers)"/>,
/// <see cref="UITest.DropFiles(Node, string[])"/>, <see cref="UITest.AnswerFilePicker(string[])"/>.
/// </summary>
public partial class TestWindow : IPlatformDragDrop, IPlatformFilePicker
{
    private readonly List<TestFilePicker> _filePickers = [];
    private Action<Point>? _dragGesture;

    // ---- Drag and drop ----

    /// <inheritdoc/>
    /// <remarks>Four logical pixels by default, Windows' default; a test may change it.</remarks>
    public float DragThreshold { get; set; } = 4;

    /// <summary>The core's drop events, once a drop target has mounted in the window; <see langword="null"/> before.</summary>
    public IDropEvents? DropEvents { get; private set; }

    /// <summary>The number of <see cref="EnableDrop"/> calls; the core makes at most one per window.</summary>
    public int EnableDropCalls { get; private set; }

    /// <summary>The drag the core started last, until <see cref="EndDrag"/> ends it.</summary>
    public IPlatformDragSource? ActiveDrag { get; private set; }

    /// <summary>The picture of the last drag the core started.</summary>
    public DragImage LastDragImage { get; private set; }

    /// <summary>The number of drags the core started.</summary>
    public int BeginDragCalls { get; private set; }

    /// <inheritdoc/>
    public void EnableDrop(IDropEvents events)
    {
        DropEvents = events;
        EnableDropCalls++;
    }

    /// <inheritdoc/>
    /// <remarks>Readies the gesture when the platform was created with <see cref="TestOptions.DragGesture"/>.</remarks>
    public bool EnableDragGesture(Action<Point> start)
    {
        ArgumentNullException.ThrowIfNull(start);
        if (Platform is not { DragGesture: true })
            return false;
        _dragGesture = start;
        return true;
    }

    /// <summary>
    /// The system recognises its drag gesture during the press at a point, as iOS's long press does, on a platform created
    /// with <see cref="TestOptions.DragGesture"/>: the drag source pressed starts its drag.
    /// </summary>
    /// <exception cref="InvalidOperationException">The window starts no drags by a gesture, or no drag source has mounted in it.</exception>
    public void RecogniseDragGesture(Point point) =>
        (_dragGesture ?? throw new InvalidOperationException("The window has no drag gesture: create the platform with TestOptions.DragGesture and mount a drag source.")).Invoke(point);

    /// <inheritdoc/>
    public void BeginDrag(IPlatformDragSource source, in DragImage image)
    {
        ActiveDrag = source;
        LastDragImage = image;
        BeginDragCalls++;
    }

    /// <summary>A drag enters the window at a point, as from another application (or, with <see cref="TestDragData(IPlatformDragSource)"/>, from this one).</summary>
    /// <returns>The effect the window's drop target chose; none if no target took it.</returns>
    /// <exception cref="InvalidOperationException">No drop target has mounted in the window.</exception>
    public DragEffects DragEnter(IPlatformDragData data, Point point, DragEffects allowed = AllEffects, KeyModifiers modifiers = KeyModifiers.None) =>
        Drop().DragEnter(data, point, allowed, modifiers);

    /// <summary>The drag that entered moves to a point.</summary>
    /// <returns>The effect a drop there would have.</returns>
    public DragEffects DragOver(Point point, DragEffects allowed = AllEffects, KeyModifiers modifiers = KeyModifiers.None) =>
        Drop().DragOver(point, allowed, modifiers);

    /// <summary>The drag leaves the window without a drop.</summary>
    public void DragLeave() => Drop().DragLeave();

    /// <summary>The drag is dropped at a point.</summary>
    /// <returns>The effect the drop had, which the system tells the source.</returns>
    public DragEffects DropAt(Point point, DragEffects allowed = AllEffects, KeyModifiers modifiers = KeyModifiers.None) =>
        Drop().Drop(point, allowed, modifiers);

    /// <summary>Ends the drag the core started, as the system does when the user drops it or cancels, and forgets it.</summary>
    /// <param name="effect">What the drop did; none for a cancelled drag.</param>
    /// <exception cref="InvalidOperationException">No drag was started.</exception>
    public void EndDrag(DragEffects effect)
    {
        IPlatformDragSource source = ActiveDrag ?? throw new InvalidOperationException("No drag was started.");
        ActiveDrag = null;
        source.Ended(effect);
    }

    private const DragEffects AllEffects = DragEffects.Copy | DragEffects.Move | DragEffects.Link;

    private IDropEvents Drop() => DropEvents ?? throw new InvalidOperationException("No drop target has registered the window.");

    // ---- File pickers ----

    /// <summary>The file pickers the window was asked to show, oldest first, open or not.</summary>
    public IReadOnlyList<TestFilePicker> FilePickers => _filePickers;

    /// <summary>Whether the window shows file pickers; a test sets it false to play a system without them.</summary>
    public bool FilePickersSupported { get; set; } = true;

    /// <inheritdoc/>
    public bool SupportsFilePicker(FilePickerKind kind) => FilePickersSupported;

    /// <inheritdoc/>
    public Task<StorageItem[]?> PickAsync(FilePickerRequest request, CancellationToken cancellationToken)
    {
        var picker = new TestFilePicker(request, cancellationToken);
        _filePickers.Add(picker);
        return picker.Task;
    }
}

/// <summary>A file picker of a <see cref="TestWindow"/>: "up" until the test chooses for the user, or its token closes it.</summary>
public sealed class TestFilePicker
{
    private readonly TaskCompletionSource<StorageItem[]?> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal TestFilePicker(FilePickerRequest request, CancellationToken cancellationToken)
    {
        Request = request;
        Token = cancellationToken;
        // As a platform does: a cancelled token closes the picker and cancels the task.
        cancellationToken.Register(() =>
        {
            ClosedByToken = true;
            _result.TrySetCanceled(cancellationToken);
        });
    }

    /// <summary>What the application asked for: the kind, title, file types, starting place and suggested name.</summary>
    public FilePickerRequest Request { get; }

    /// <summary>Open, save or folder.</summary>
    public FilePickerKind Kind => Request.Kind;

    /// <summary>The token that closes the picker: the calling scope's, linked with the caller's own.</summary>
    public CancellationToken Token { get; }

    /// <summary>Whether the token closed the picker.</summary>
    public bool ClosedByToken { get; private set; }

    /// <summary>Whether the picker is still up.</summary>
    public bool IsOpen => !_result.Task.IsCompleted;

    /// <summary>The task the core awaits: the chosen items, <see langword="null"/> if cancelled by the user, or cancelled by the token.</summary>
    public Task<StorageItem[]?> Task => _result.Task;

    /// <summary>
    /// The user chooses these paths: files for the open and save pickers, folders for the folder picker. May be
    /// called from any thread, as a platform completes pickers.
    /// </summary>
    public void Choose(params string[] paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var items = new StorageItem[paths.Length];
        for (int i = 0; i < paths.Length; i++)
            items[i] = Kind == FilePickerKind.Folder ? FolderItem.FromPath(paths[i]) : FileItem.FromPath(paths[i]);
        Choose(items);
    }

    /// <summary>The user chooses these items, such as <see cref="TestFile"/>s and <see cref="TestFolder"/>s.</summary>
    public void Choose(params StorageItem[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        _result.TrySetResult(items.Length == 0 ? null : items);
    }

    /// <summary>The user cancels.</summary>
    public void Cancel() => _result.TrySetResult(null);
}

/// <summary>
/// A file held in memory, for tests: what a picker or a drop gives without touching the disk. Its content is what was
/// last written to it.
/// </summary>
public sealed class TestFile : FileItem
{
    private byte[] _content;

    /// <summary>Creates a file with a name and, optionally, text content (as UTF-8).</summary>
    public TestFile(string name, string text = "")
        : this(name, System.Text.Encoding.UTF8.GetBytes(text))
    {
    }

    /// <summary>Creates a file with a name and content.</summary>
    public TestFile(string name, byte[] content)
        : base(name, null)
    {
        ArgumentNullException.ThrowIfNull(content);
        _content = content;
    }

    /// <summary>The content.</summary>
    public byte[] Content => _content;

    /// <summary>The content as UTF-8 text.</summary>
    public string Text => System.Text.Encoding.UTF8.GetString(_content);

    /// <summary>How many times the file was written (each completed write stream counts once).</summary>
    public int Writes { get; private set; }

    /// <summary>Whether the file may be written; a test sets it false to play a file given for reading only.</summary>
    public bool Writable { get; set; } = true;

    /// <inheritdoc/>
    public override bool CanWrite => Writable;

    /// <inheritdoc/>
    public override Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default) =>
        System.Threading.Tasks.Task.FromResult<Stream>(new MemoryStream(_content, writable: false));

    /// <inheritdoc/>
    public override Task<Stream> OpenWriteAsync(CancellationToken cancellationToken = default)
    {
        if (!Writable)
            return System.Threading.Tasks.Task.FromException<Stream>(new UnauthorizedAccessException("The file was given for reading only."));
        return System.Threading.Tasks.Task.FromResult<Stream>(new WriteStream(this));
    }

    /// <inheritdoc/>
    public override string? Remember() => null;

    private sealed class WriteStream(TestFile file) : MemoryStream
    {
        private bool _closed;

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_closed)
            {
                _closed = true;
                file._content = ToArray();
                file.Writes++;
            }

            base.Dispose(disposing);
        }
    }
}

/// <summary>A folder held in memory, for tests, with the items a test puts in it and the files the application creates.</summary>
public sealed class TestFolder : FolderItem
{
    private readonly List<StorageItem> _items = [];

    /// <summary>Creates a folder with a name and, optionally, items.</summary>
    public TestFolder(string name, params StorageItem[] items)
        : base(name, null)
    {
        ArgumentNullException.ThrowIfNull(items);
        _items.AddRange(items);
    }

    /// <summary>What the folder holds.</summary>
    public IReadOnlyList<StorageItem> Items => _items;

    /// <inheritdoc/>
    public override async IAsyncEnumerable<StorageItem> GetItemsAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (StorageItem item in _items.ToArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            await System.Threading.Tasks.Task.Yield();
            yield return item;
        }
    }

    /// <inheritdoc/>
    public override Task<FileItem> CreateFileAsync(string name, CancellationToken cancellationToken = default)
    {
        ValidateName(name);
        foreach (StorageItem item in _items)
        {
            if (item is FileItem existing && existing.Name == name)
                return System.Threading.Tasks.Task.FromResult(existing);
        }

        var file = new TestFile(name);
        _items.Add(file);
        return System.Threading.Tasks.Task.FromResult<FileItem>(file);
    }
}

/// <summary>
/// Drag data for <see cref="TestWindow.DragEnter"/>: formats and values a test sets, as another application offers
/// them, or a drag this process started (<see cref="LocalSource"/>), which the core reads directly.
/// </summary>
public sealed class TestDragData : IPlatformDragData
{
    private readonly Dictionary<DataFormat, object?> _values = [];
    private readonly List<DataFormat> _formats = [];

    /// <summary>Data from another application, without formats until <see cref="With"/> adds them.</summary>
    public TestDragData()
    {
    }

    /// <summary>A drag this process started: the core's source object (<see cref="TestWindow.ActiveDrag"/>) and its formats.</summary>
    public TestDragData(IPlatformDragSource local)
    {
        ArgumentNullException.ThrowIfNull(local);
        LocalSource = local;
        _formats.AddRange(local.Formats);
    }

    /// <summary>Data from another application with text.</summary>
    public static TestDragData FromText(string text) => new TestDragData().With(DataFormat.Text, text);

    /// <summary>Data from another application with files and folders at paths, as the system's file manager offers them.</summary>
    public static TestDragData FromFiles(params string[] paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var items = new StorageItem[paths.Length];
        for (int i = 0; i < paths.Length; i++)
            items[i] = StorageItem.FromPath(paths[i]);
        return FromFiles(items);
    }

    /// <summary>Data from another application with files and folders, such as <see cref="TestFile"/>s.</summary>
    public static TestDragData FromFiles(params StorageItem[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new TestDragData().With(DataFormat.Files, items);
    }

    /// <summary>
    /// Adds a format and the value a read of it gives: a <see cref="string"/> for text and URLs, a
    /// <see cref="StorageItem"/> array for files, a <see cref="byte"/> array for a custom format.
    /// </summary>
    public TestDragData With(DataFormat format, object? value)
    {
        _formats.Add(format);
        _values[format] = value;
        return this;
    }

    /// <inheritdoc/>
    public DataFormat[] Formats => [.. _formats];

    /// <inheritdoc/>
    public IPlatformDragSource? LocalSource { get; }

    /// <summary>How many reads the core made.</summary>
    public int Reads { get; private set; }

    /// <summary>Whether the core has disposed the data.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>When set, reads wait for it: data that arrives later, as from a pipe or a promise.</summary>
    public TaskCompletionSource? Gate { get; set; }

    /// <inheritdoc/>
    public async ValueTask<object?> ReadAsync(DataFormat format, CancellationToken cancellationToken)
    {
        Reads++;
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (Gate is { } gate)
            await gate.Task.WaitAsync(cancellationToken).ConfigureAwait(true);
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return _values.TryGetValue(format, out object? value) ? value : null;
    }

    /// <inheritdoc/>
    public void Dispose() => IsDisposed = true;
}
