namespace Fuju.Platform;

/// <summary>Which file picker to show.</summary>
public enum FilePickerKind : byte
{
    /// <summary>Choose one or several existing files to open.</summary>
    Open,

    /// <summary>Choose where to save a file, possibly over an existing one.</summary>
    Save,

    /// <summary>Choose an existing folder.</summary>
    Folder,
}

/// <summary>What the core asks a platform's file picker to show: the application's options, copied when it asked.</summary>
public sealed class FilePickerRequest
{
    internal FilePickerRequest(FilePickerKind kind, bool allowsMultiple, string? title, FileType[] types, StorageItem? startIn, string? suggestedName)
    {
        Kind = kind;
        AllowsMultiple = allowsMultiple;
        Title = title;
        Types = types;
        StartIn = startIn;
        SuggestedName = suggestedName;
    }

    /// <summary>Creates a request; for platforms' tests.</summary>
    public static FilePickerRequest Create(FilePickerKind kind, bool allowsMultiple = false, string? title = null, FileType[]? types = null,
        StorageItem? startIn = null, string? suggestedName = null) =>
        new(kind, allowsMultiple && kind == FilePickerKind.Open, title, kind == FilePickerKind.Folder ? [] : types ?? [], startIn, suggestedName);

    /// <summary>Open, save or folder.</summary>
    public FilePickerKind Kind { get; }

    /// <summary>Whether several files may be chosen; only ever true for <see cref="FilePickerKind.Open"/>.</summary>
    public bool AllowsMultiple { get; }

    /// <summary>The title or message; <see langword="null"/> for the system's own.</summary>
    public string? Title { get; }

    /// <summary>The kinds of file offered, the first one selected; empty for every file, and always for folders.</summary>
    public FileType[] Types { get; }

    /// <summary>
    /// Where the picker starts: a folder, or a file whose folder it starts in; <see langword="null"/> for the system's
    /// choice (usually the last folder used).
    /// </summary>
    public StorageItem? StartIn { get; }

    /// <summary>The name a save picker suggests; <see langword="null"/> for the other pickers.</summary>
    public string? SuggestedName { get; }

    /// <summary>
    /// The folder <see cref="StartIn"/> names in the local file system: the folder itself, or a file's folder;
    /// <see langword="null"/> when it has no local path.
    /// </summary>
    public string? StartFolderPath => StartIn switch
    {
        FolderItem { LocalPath: { } folder } => folder,
        FileItem { LocalPath: { } file } => System.IO.Path.GetDirectoryName(file),
        _ => null,
    };
}

/// <summary>
/// The system's file pickers, shown on behalf of one window. A platform window implements it alongside
/// <see cref="IPlatformWindow"/>; <see cref="FilePicker"/> finds it by a type test.
/// </summary>
/// <remarks>
/// <para>
/// The picker is the system's own, owned by the window: a sheet on macOS, a dialog that disables its owner on Windows,
/// the portal's dialog for the window's <c>parent_window</c> on Linux, the system's document picker presented over the
/// window on iOS and Android. The methods are called on the UI thread and return at once; the task completes on the
/// UI thread when the user has chosen or cancelled. While the picker is up, the window's frames, posted work and
/// timers keep running. Cancelling the token closes the picker as if the user had cancelled it and makes the task
/// cancelled; the core cancels it when the scope that asked is disposed and when the window closes.
/// </para>
/// <para>
/// What a picker returns are <see cref="StorageItem"/>s the application can read and write through
/// (<see cref="FileItem.OpenReadAsync"/>, <see cref="FileItem.OpenWriteAsync"/>, <see cref="FolderItem.GetItemsAsync"/>).
/// A platform with paths returns <see cref="StorageItem.FromPath"/> items; one without returns its own subclasses.
/// </para>
/// </remarks>
public interface IPlatformFilePicker
{
    /// <summary>
    /// Whether the window can show this picker now. A platform whose picker depends on a service (the desktop portal on
    /// Linux) asks it; the answer may change while the application runs.
    /// </summary>
    bool SupportsFilePicker(FilePickerKind kind);

    /// <summary>Shows a picker owned by this window.</summary>
    /// <param name="request">What the picker shows.</param>
    /// <param name="cancellationToken">Closes the picker.</param>
    /// <returns>
    /// What was chosen, at least one item, <see langword="null"/> when the user cancelled: <see cref="FileItem"/>s for
    /// open, one <see cref="FileItem"/> to write for save (it may not exist yet), one <see cref="FolderItem"/> for folder.
    /// </returns>
    Task<StorageItem[]?> PickAsync(FilePickerRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Saves a file: asks where and has <paramref name="write"/> write it. The default asks first
    /// (<see cref="PickAsync"/>) and then writes into the chosen file; a system that can only export a file that exists
    /// (iOS) overrides it to write first and then ask.
    /// </summary>
    /// <remarks>
    /// An override writes a file as the default does, through the public members of the file it writes: it opens a
    /// stream (<see cref="FileItem.OpenWriteAsync"/>, or one of its own for a file it stages), awaits
    /// <paramref name="write"/> with it, awaits <see cref="Stream.FlushAsync(CancellationToken)"/> and disposes it. An
    /// exception from <paramref name="write"/> or the stream fails the returned task, and what was written before stays.
    /// </remarks>
    /// <param name="request">What the picker shows; <see cref="FilePickerRequest.Kind"/> is <see cref="FilePickerKind.Save"/>.</param>
    /// <param name="write">Writes the content into the stream it is given; runs on the UI thread.</param>
    /// <param name="cancellationToken">Closes the picker, and is passed to <paramref name="write"/>.</param>
    /// <returns>The saved file, or <see langword="null"/> when the user cancelled.</returns>
    async Task<FileItem?> SaveAsync(FilePickerRequest request, Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken)
    {
        StorageItem[]? chosen = await PickAsync(request, cancellationToken).ConfigureAwait(true);
        if (chosen is not [FileItem file, ..])
            return null;
        await FileItem.WriteAsync(file, write, cancellationToken).ConfigureAwait(true);
        return file;
    }
}

/// <summary>
/// Keeps access to files and folders across runs where the system ties access to a grant rather than a path (a
/// security-scoped bookmark, a persisted URI permission, a stored handle). A platform implements it alongside
/// <see cref="IPlatform"/>; <see cref="StorageItem.RestoreAsync"/> asks it for every token it does not understand itself.
/// </summary>
/// <remarks>
/// A token that starts with <c>file:</c> is the core's (a path's <c>file:</c> URI) and never reaches the platform: a
/// platform's own tokens start with a prefix of its own, which its <see cref="RestoreAsync"/> recognises.
/// </remarks>
public interface IPlatformStorageAccess
{
    /// <summary>
    /// A token for a path-backed item (<see cref="StorageItem.FromPath"/>) where a path alone would not give access in a
    /// later run (a sandboxed macOS application's security-scoped bookmark); <see langword="null"/> to let the core
    /// use the path. The default is <see langword="null"/>.
    /// </summary>
    string? RememberPath(string path) => null;

    /// <summary>The item a token from one of this platform's items' <see cref="StorageItem.Remember"/> names.</summary>
    /// <returns>The item, or <see langword="null"/> when the token is not this platform's or access is gone.</returns>
    Task<StorageItem?> RestoreAsync(string token, CancellationToken cancellationToken);
}
