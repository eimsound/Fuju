using Fuju.Platform;

namespace Fuju;

/// <summary>
/// A file or folder the user gave the application: chosen in a <see cref="FilePicker"/>, dropped on it, or kept from an
/// earlier run (<see cref="Remember"/>). The application reads and writes it through the item, not through a path.
/// </summary>
/// <remarks>
/// <para>
/// On macOS, Windows and Linux an item is a path in the local file system (<see cref="LocalPath"/>), and its methods use
/// <see cref="System.IO"/>. On iOS, Android and the web the system hands out a grant instead (a security-scoped URL, a
/// <c>content://</c> URI, a file handle): <see cref="LocalPath"/> is <see langword="null"/> there, or names a copy, and
/// only the item's own methods reach the file. Code that uses the methods runs everywhere.
/// </para>
/// <para>
/// The methods are asynchronous because some systems read and write only asynchronously; their streams are best used
/// with the asynchronous <see cref="Stream"/> methods, which every platform supports.
/// </para>
/// </remarks>
public abstract class StorageItem
{
    /// <summary>Creates an item.</summary>
    /// <param name="name">The file or folder name, which the user sees.</param>
    /// <param name="localPath">Its path in the local file system, or <see langword="null"/> when it has none.</param>
    protected StorageItem(string name, string? localPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        Name = name;
        LocalPath = localPath;
    }

    /// <summary>The file or folder name, which the user sees: the last part of its path where it has one.</summary>
    public string Name { get; }

    /// <summary>
    /// The item's path in the local file system, which <see cref="System.IO"/> can open; <see langword="null"/> where the
    /// system gives none (Android, the web). Always set on macOS, Windows and Linux.
    /// </summary>
    public string? LocalPath { get; }

    /// <summary>
    /// A token that <see cref="RestoreAsync"/> turns back into this item in a later run, for lists of recent files and
    /// the like; <see langword="null"/> where access cannot be kept. Store it as the application stores any text.
    /// </summary>
    public virtual string? Remember() => null;

    /// <summary>The item a token from <see cref="Remember"/> names.</summary>
    /// <remarks>
    /// The platform that issued the token restores it. In a window on another platform than the application's
    /// (<see cref="App.OpenMainWindow(Platform.IPlatform)"/>) that platform is asked first, then the application's.
    /// </remarks>
    /// <param name="token">The token.</param>
    /// <param name="cancellationToken">Stops the restoration.</param>
    /// <returns>The item, or <see langword="null"/> when it no longer exists or access to it is gone.</returns>
    public static async Task<StorageItem?> RestoreAsync(string token, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(token);
        if (PathStorage.TryRestore(token, out StorageItem? restored))
            return restored;

        // The platform that issued the token restores it: the window's, where it offers storage access (a window on
        // another platform than the application's), else the application's, which is also asked when the window's does
        // not know the token.
        IPlatformStorageAccess? window = App.WindowService<IPlatformStorageAccess>();
        if (window is not null && await window.RestoreAsync(token, cancellationToken).ConfigureAwait(true) is { } item)
            return item;
        if (PathAccess is { } application && !ReferenceEquals(application, window))
            return await application.RestoreAsync(token, cancellationToken).ConfigureAwait(true);
        return null;
    }

    /// <summary>
    /// The storage access of the platform whose file system paths are in: the running application's (or, with none, the
    /// window's whose code runs), whichever window asks, since a path names a file on the application's own machine.
    /// </summary>
    internal static IPlatformStorageAccess? PathAccess =>
        (App.RunningPlatform ?? WindowHost.Ambient?.Platform ?? UIDispatcher.Current?.Platform) as IPlatformStorageAccess;

    /// <summary>
    /// An item for a path in the local file system: a <see cref="FolderItem"/> when a folder exists there, otherwise a
    /// <see cref="FileItem"/>.
    /// </summary>
    /// <param name="path">The full path.</param>
    public static StorageItem FromPath(string path) =>
        Directory.Exists(path) ? FolderItem.FromPath(path) : FileItem.FromPath(path);

    /// <summary>The path where there is one, else the name.</summary>
    public override string ToString() => LocalPath ?? Name;

    /// <summary>The last part of a path, ignoring a trailing separator (either one, as Windows accepts both).</summary>
    internal static string NameOfPath(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ReadOnlySpan<char> separators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];
        ReadOnlySpan<char> trimmed = path.AsSpan().TrimEnd(separators);
        string name = Path.GetFileName(trimmed).ToString();
        return name.Length > 0 ? name : path; // A root ("/", "C:\") is its own name.
    }
}

/// <summary>A file the user gave the application; see <see cref="StorageItem"/>.</summary>
public abstract class FileItem : StorageItem
{
    /// <inheritdoc/>
    protected FileItem(string name, string? localPath)
        : base(name, localPath)
    {
    }

    /// <summary>
    /// Whether the application may write the file: false for a file the system gave for reading only (a copy on iOS, a
    /// read grant on Android, a file the web gave without a handle).
    /// </summary>
    public abstract bool CanWrite { get; }

    /// <summary>Opens the file for reading.</summary>
    /// <param name="cancellationToken">Stops the opening.</param>
    /// <returns>A readable stream, which the caller disposes.</returns>
    public abstract Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens the file for writing, replacing its content (it is created if it does not exist). Throws
    /// <see cref="UnauthorizedAccessException"/> where <see cref="CanWrite"/> is false.
    /// </summary>
    /// <param name="cancellationToken">Stops the opening.</param>
    /// <returns>A writable stream, which the caller disposes; what is written is saved when it is disposed.</returns>
    public abstract Task<Stream> OpenWriteAsync(CancellationToken cancellationToken = default);

    /// <summary>A file at a path in the local file system, which need not exist yet.</summary>
    /// <param name="path">The full path.</param>
    public static new FileItem FromPath(string path) => new PathStorage.File(path);

    /// <summary>Reads the whole file as bytes.</summary>
    public async Task<byte[]> ReadAllBytesAsync(CancellationToken cancellationToken = default)
    {
        Stream stream = await OpenReadAsync(cancellationToken).ConfigureAwait(true);
        await using (stream.ConfigureAwait(true))
        {
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(true);
            return buffer.ToArray();
        }
    }

    /// <summary>Reads the whole file as text, detecting a byte order mark and otherwise reading UTF-8.</summary>
    public async Task<string> ReadAllTextAsync(CancellationToken cancellationToken = default)
    {
        Stream stream = await OpenReadAsync(cancellationToken).ConfigureAwait(true);
        await using (stream.ConfigureAwait(true))
        {
            using var reader = new StreamReader(stream);
            return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Replaces the file's content with bytes.</summary>
    public Task WriteAllBytesAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default) =>
        WriteAsync(this, (stream, token) => stream.WriteAsync(bytes, token).AsTask(), cancellationToken);

    /// <summary>Replaces the file's content with text, as UTF-8 without a byte order mark.</summary>
    public Task WriteAllTextAsync(string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        return WriteAllBytesAsync(System.Text.Encoding.UTF8.GetBytes(text), cancellationToken);
    }

    /// <summary>Opens <paramref name="file"/> for writing, has <paramref name="write"/> write it, and closes it.</summary>
    internal static async Task WriteAsync(FileItem file, Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken)
    {
        Stream stream = await file.OpenWriteAsync(cancellationToken).ConfigureAwait(true);
        await using (stream.ConfigureAwait(true))
        {
            await write(stream, cancellationToken).ConfigureAwait(true);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(true);
        }
    }
}

/// <summary>A folder the user gave the application; see <see cref="StorageItem"/>.</summary>
public abstract class FolderItem : StorageItem
{
    /// <inheritdoc/>
    protected FolderItem(string name, string? localPath)
        : base(name, localPath)
    {
    }

    /// <summary>The files and folders directly in the folder, in the system's order.</summary>
    /// <param name="cancellationToken">Stops the enumeration.</param>
    public abstract IAsyncEnumerable<StorageItem> GetItemsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The file of this name in the folder, created empty if it does not exist; write it with
    /// <see cref="FileItem.OpenWriteAsync"/>.
    /// </summary>
    /// <param name="name">A file name, without a folder.</param>
    /// <param name="cancellationToken">Stops the creation.</param>
    /// <exception cref="ArgumentException">The name is empty, has a separator, or is <c>.</c> or <c>..</c>.</exception>
    public abstract Task<FileItem> CreateFileAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>A folder at a path in the local file system.</summary>
    /// <param name="path">The full path.</param>
    public static new FolderItem FromPath(string path) => new PathStorage.Folder(path);

    /// <summary>Throws unless <paramref name="name"/> is a plain file name.</summary>
    protected static void ValidateName(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (name is "." or ".." || name.AsSpan().IndexOfAny(['/', '\\', '\0']) >= 0 || name.AsSpan().IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException($"'{name}' is not a file name.", nameof(name));
    }
}

/// <summary>Items for paths in the local file system, through <see cref="System.IO"/>.</summary>
internal static class PathStorage
{
    private const string TokenScheme = "file:";

    /// <summary>
    /// Whether the token is a <c>file:</c> one; if so, <paramref name="item"/> is what it names, or null when that no
    /// longer exists.
    /// </summary>
    public static bool TryRestore(string token, out StorageItem? item)
    {
        item = null;
        if (!token.StartsWith(TokenScheme, StringComparison.Ordinal))
            return false;
        if (Uri.TryCreate(token, UriKind.Absolute, out Uri? uri) && uri.IsFile)
        {
            string path = uri.LocalPath;
            if (Directory.Exists(path))
                item = new Folder(path);
            else if (System.IO.File.Exists(path))
                item = new File(path);
        }

        return true;
    }

    /// <summary>The platform's token for a path where it has one (a sandboxed macOS bookmark), else a <c>file:</c> URI.</summary>
    private static string Token(string path)
    {
        string full = Path.GetFullPath(path);
        return StorageItem.PathAccess?.RememberPath(full) ?? new Uri(full).AbsoluteUri;
    }

    public sealed class File(string path) : FileItem(NameOfPath(path), path)
    {
        public override bool CanWrite => !System.IO.File.Exists(LocalPath) || !new FileInfo(LocalPath!).IsReadOnly;

        public override Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default) =>
            Open(FileMode.Open, FileAccess.Read, FileShare.Read, cancellationToken);

        public override Task<Stream> OpenWriteAsync(CancellationToken cancellationToken = default) =>
            Open(FileMode.Create, FileAccess.Write, FileShare.None, cancellationToken);

        public override string? Remember() => Token(LocalPath!);

        private Task<Stream> Open(FileMode mode, FileAccess access, FileShare share, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<Stream>(cancellationToken);
            try
            {
                return Task.FromResult<Stream>(new FileStream(LocalPath!, mode, access, share, 4096, FileOptions.Asynchronous));
            }
            catch (Exception e)
            {
                return Task.FromException<Stream>(e);
            }
        }
    }

    public sealed class Folder(string path) : FolderItem(NameOfPath(path), path)
    {
        public override async IAsyncEnumerable<StorageItem> GetItemsAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            foreach (FileSystemInfo entry in new DirectoryInfo(LocalPath!).EnumerateFileSystemInfos())
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return entry is DirectoryInfo ? new Folder(entry.FullName) : new File(entry.FullName);
            }
        }

        public override Task<FileItem> CreateFileAsync(string name, CancellationToken cancellationToken = default)
        {
            ValidateName(name);
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<FileItem>(cancellationToken);
            try
            {
                string path = Path.Join(LocalPath, name);
                new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite).Dispose();
                return Task.FromResult<FileItem>(new File(path));
            }
            catch (Exception e)
            {
                return Task.FromException<FileItem>(e);
            }
        }

        public override string? Remember() => Token(LocalPath!);
    }
}
