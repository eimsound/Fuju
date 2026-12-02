using Fuju.Platform;

namespace Fuju.Testing;

/// <summary>
/// The window's drag and drop and file dialogs: it records what the core asks (a drop registration, a drag, a dialog)
/// and lets a test play the system's part. <see cref="UITest"/> has the same by intent: <see cref="UITest.DragAndDrop"/>,
/// <see cref="UITest.DropFiles"/>, <see cref="UITest.AnswerFileDialog"/>.
/// </summary>
public partial class TestWindow : IPlatformDragDrop, IPlatformFileDialogs
{
    private readonly List<TestFileDialog> _fileDialogs = [];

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

    // ---- File dialogs ----

    /// <summary>The file dialogs the window was asked to show, oldest first, open or not.</summary>
    public IReadOnlyList<TestFileDialog> FileDialogs => _fileDialogs;

    /// <inheritdoc/>
    public Task<FileItem[]?> ShowFileDialogAsync(FileDialogKind kind, bool allowsMultiple, FileDialogOptions options, CancellationToken cancellationToken)
    {
        var dialog = new TestFileDialog(kind, allowsMultiple, options, cancellationToken);
        _fileDialogs.Add(dialog);
        return dialog.Task;
    }
}

/// <summary>A file dialog of a <see cref="TestWindow"/>: "up" until the test chooses for the user, or its token closes it.</summary>
public sealed class TestFileDialog
{
    private readonly TaskCompletionSource<FileItem[]?> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal TestFileDialog(FileDialogKind kind, bool allowsMultiple, FileDialogOptions options, CancellationToken cancellationToken)
    {
        Kind = kind;
        AllowsMultiple = allowsMultiple;
        Options = options;
        Token = cancellationToken;
        // As a platform does: a cancelled token closes the dialog and cancels the task.
        cancellationToken.Register(() =>
        {
            ClosedByToken = true;
            _result.TrySetCanceled(cancellationToken);
        });
    }

    /// <summary>Open, save or folder.</summary>
    public FileDialogKind Kind { get; }

    /// <summary>Whether the user may choose several items.</summary>
    public bool AllowsMultiple { get; }

    /// <summary>The title, filters, folder and name the application asked for.</summary>
    public FileDialogOptions Options { get; }

    /// <summary>The token that closes the dialog: the calling scope's, linked with the caller's own.</summary>
    public CancellationToken Token { get; }

    /// <summary>Whether the token closed the dialog.</summary>
    public bool ClosedByToken { get; private set; }

    /// <summary>Whether the dialog is still up.</summary>
    public bool IsOpen => !_result.Task.IsCompleted;

    /// <summary>The task the core awaits: the chosen items, <see langword="null"/> if cancelled by the user, or cancelled by the token.</summary>
    public Task<FileItem[]?> Task => _result.Task;

    /// <summary>The user chooses these paths. May be called from any thread, as a platform completes dialogs.</summary>
    public void Choose(params string[] paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var items = new FileItem[paths.Length];
        for (int i = 0; i < paths.Length; i++)
            items[i] = new FileItem(paths[i]);
        _result.TrySetResult(items);
    }

    /// <summary>The user cancels.</summary>
    public void Cancel() => _result.TrySetResult(null);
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

    /// <summary>Data from another application with files, as the system's file manager offers them.</summary>
    public static TestDragData FromFiles(params string[] paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var items = new FileItem[paths.Length];
        for (int i = 0; i < paths.Length; i++)
            items[i] = new FileItem(paths[i]);
        return new TestDragData().With(DataFormat.Files, items);
    }

    /// <summary>
    /// Adds a format and the value a read of it gives: a <see cref="string"/> for text and URLs, a
    /// <see cref="FileItem"/> array for files, a <see cref="byte"/> array for a custom format.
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
