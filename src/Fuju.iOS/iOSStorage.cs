extern alias ios;

using Fuju.Platform;
using ios::Foundation;

namespace Fuju.iOS;

/// <summary>
/// Files and folders the system handed out as security-scoped URLs (from the document picker or a drop in place), and
/// the bookmarks that keep them across runs.
/// </summary>
/// <remarks>
/// <para>
/// Every access is bracketed with <c>startAccessingSecurityScopedResource</c> and
/// <c>stopAccessingSecurityScopedResource</c> on the URL the system granted (for an item inside a granted folder, on
/// the folder's), and coordinated with other processes through <see cref="NSFileCoordinator"/>, as
/// <c>UIDocument</c> does: a stream keeps access until it is disposed. Reading opens the file inside a coordinated read;
/// writing goes into a temporary file that a coordinated write puts in place when the stream is disposed, so that a
/// file provider (iCloud Drive, another application's storage) sees one change.
/// </para>
/// <para>
/// <see cref="StorageItem.LocalPath"/> is set only for a file in the application's own container, which
/// <see cref="System.IO"/> can open without a grant.
/// </para>
/// </remarks>
internal static class iOSStorage
{
    /// <summary>The prefix of the tokens <see cref="StorageItem.Remember"/> gives on iOS: a bookmark, in base 64.</summary>
    internal const string TokenPrefix = "ios-bookmark:";

    /// <summary>An item for a URL the system granted: a folder when one is there, otherwise a file.</summary>
    /// <param name="url">The URL.</param>
    /// <param name="scope">The URL whose security scope covers it: itself, or the folder it was found in.</param>
    internal static StorageItem ItemFor(NSUrl url, NSUrl scope)
    {
        bool folder = Access(scope, () =>
        {
            bool isDirectory = false;
            return NSFileManager.DefaultManager.FileExists(url.Path ?? "", ref isDirectory) && isDirectory;
        });
        return folder ? new iOSFolderItem(url, scope) : new iOSFileItem(url, scope);
    }

    /// <summary>Runs <paramref name="action"/> with access to the security scope of <paramref name="scope"/>.</summary>
    internal static T Access<T>(NSUrl scope, Func<T> action)
    {
        bool started = scope.StartAccessingSecurityScopedResource();
        try
        {
            return action();
        }
        finally
        {
            if (started)
                scope.StopAccessingSecurityScopedResource();
        }
    }

    /// <summary>The path of a URL when it lies in the application's own container, otherwise null.</summary>
    internal static string? LocalPathOf(NSUrl url)
    {
        if (!url.IsFileUrl || url.Path is not { Length: > 0 } path)
            return null;
        string home = NSFileManager.HomeDirectory?.TrimEnd('/') ?? "";
        return home.Length > 0 && path.StartsWith(home + "/", StringComparison.Ordinal) ? path : null;
    }

    /// <summary>The name of the file or folder a URL names.</summary>
    internal static string NameOf(NSUrl url) =>
        url.LastPathComponent is { Length: > 0 } name && name != "/" ? name : url.AbsoluteString ?? "?";

    /// <summary>A bookmark of the URL as a token, or null when the system makes none.</summary>
    internal static string? Remember(NSUrl url, NSUrl scope) =>
        Access(scope, () =>
        {
            NSData? data = url.CreateBookmarkData(NSUrlBookmarkCreationOptions.MinimalBookmark, null!, null!, out NSError? error);
            return error is null && data is { Length: > 0 } ? TokenPrefix + data.GetBase64EncodedString(NSDataBase64EncodingOptions.None) : null;
        });

    /// <summary>The item a token names, or null when it is not a bookmark, the bookmark no longer resolves, or what it names has gone.</summary>
    internal static StorageItem? Restore(string token)
    {
        if (!token.StartsWith(TokenPrefix, StringComparison.Ordinal))
            return null;
        using var data = new NSData(token[TokenPrefix.Length..], NSDataBase64DecodingOptions.None);
        if (data is not { Length: > 0 })
            return null;
        // Resolution would otherwise start access on the URL implicitly, which every access here balances itself.
        NSUrl? url = NSUrl.FromBookmarkData(data, NSUrlBookmarkResolutionOptions.WithoutUI | NSUrlBookmarkResolutionOptions.WithoutImplicitStartAccessing,
            null!, out _, out NSError? error);
        if (error is not null || url is null)
            return null;
        // A stale bookmark still resolved; the restored item's Remember makes a fresh one.
        bool exists = Access(url, () => NSFileManager.DefaultManager.FileExists(url.Path ?? ""));
        return exists ? ItemFor(url, url) : null;
    }

    /// <summary>Whether the file can be opened for writing now, tried without changing it.</summary>
    internal static bool ProbeWritable(NSUrl url, NSUrl scope) =>
        Access(scope, () =>
        {
            try
            {
                if (url.Path is not { Length: > 0 } path || !File.Exists(path))
                    return false;
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        });

    /// <summary>Throws the error a coordinator reported, as an <see cref="IOException"/>.</summary>
    internal static void ThrowIf(NSError? error, string action, NSUrl url)
    {
        if (error is not null)
            throw new IOException($"Could not {action} '{NameOf(url)}': {error.LocalizedDescription}");
    }
}

/// <summary>A file behind a security-scoped URL; see <see cref="iOSStorage"/>.</summary>
internal sealed class iOSFileItem : FileItem
{
    private readonly NSUrl _url;
    private readonly NSUrl _scope;
    private bool? _canWrite;

    public iOSFileItem(NSUrl url, NSUrl scope, bool? canWrite = null)
        : base(iOSStorage.NameOf(url), iOSStorage.LocalPathOf(url))
    {
        _url = url;
        _scope = scope;
        _canWrite = canWrite;
    }

    internal NSUrl Url => _url;

    internal NSUrl Scope => _scope;

    /// <summary>Whether the file can be opened for writing, tried once.</summary>
    public override bool CanWrite => _canWrite ??= iOSStorage.ProbeWritable(_url, _scope);

    public override string? Remember() => iOSStorage.Remember(_url, _scope);

    public override Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<Stream>(cancellationToken);
        // A coordinated read waits while a file provider downloads the file, so it does not run on the UI thread.
        return Task.Run(OpenRead, cancellationToken);
    }

    private Stream OpenRead()
    {
        bool started = _scope.StartAccessingSecurityScopedResource();
        try
        {
            FileStream? stream = null;
            Exception? failure = null;
            using var coordinator = new NSFileCoordinator();
            coordinator.CoordinateRead(_url, NSFileCoordinatorReadingOptions.WithoutChanges, out NSError? error, at =>
            {
                try
                {
                    stream = new FileStream(at.Path!, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous);
                }
                catch (Exception e)
                {
                    failure = e;
                }
            });
            iOSStorage.ThrowIf(error, "read", _url);
            if (failure is not null)
                throw failure;
            var scoped = new ScopedStream(stream!, started ? _scope : null, null);
            started = false;
            return scoped;
        }
        finally
        {
            if (started)
                _scope.StopAccessingSecurityScopedResource();
        }
    }

    public override Task<Stream> OpenWriteAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<Stream>(cancellationToken);
        if (!CanWrite)
            return Task.FromException<Stream>(new UnauthorizedAccessException($"'{Name}' was given for reading only."));
        try
        {
            string folder = Path.Join(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string staged = Path.Join(folder, Name);
            var stream = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous);
            return Task.FromResult<Stream>(new ScopedStream(stream, null, () => Replace(staged)));
        }
        catch (Exception e)
        {
            return Task.FromException<Stream>(e);
        }
    }

    /// <summary>Puts the staged content in place with a coordinated write, then deletes the staging folder.</summary>
    private void Replace(string staged)
    {
        try
        {
            iOSStorage.Access(_scope, () =>
            {
                Exception? failure = null;
                using var coordinator = new NSFileCoordinator();
                coordinator.CoordinateWrite(_url, NSFileCoordinatorWritingOptions.ForReplacing, out NSError? error, at =>
                {
                    try
                    {
                        // Writing into the file keeps its identity, which bookmarks and file providers follow.
                        using var source = new FileStream(staged, FileMode.Open, FileAccess.Read);
                        using var target = new FileStream(at.Path!, FileMode.Create, FileAccess.Write, FileShare.None);
                        source.CopyTo(target);
                    }
                    catch (Exception e)
                    {
                        failure = e;
                    }
                });
                iOSStorage.ThrowIf(error, "write", _url);
                if (failure is not null)
                    throw failure;
                return true;
            });
        }
        finally
        {
            try
            {
                Directory.Delete(Path.GetDirectoryName(staged)!, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }
}

/// <summary>A folder behind a security-scoped URL; see <see cref="iOSStorage"/>.</summary>
internal sealed class iOSFolderItem : FolderItem
{
    private readonly NSUrl _url;
    private readonly NSUrl _scope;

    public iOSFolderItem(NSUrl url, NSUrl scope)
        : base(iOSStorage.NameOf(url), iOSStorage.LocalPathOf(url))
    {
        _url = url;
        _scope = scope;
    }

    internal NSUrl Url => _url;

    internal NSUrl Scope => _scope;

    public override string? Remember() => iOSStorage.Remember(_url, _scope);

    public override async IAsyncEnumerable<StorageItem> GetItemsAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        NSUrl[] children = await Task.Run(List, cancellationToken).ConfigureAwait(true);
        foreach (NSUrl child in children)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return iOSStorage.ItemFor(child, _scope);
        }
    }

    private NSUrl[] List() =>
        iOSStorage.Access(_scope, () =>
        {
            NSUrl[]? children = null;
            Exception? failure = null;
            using var coordinator = new NSFileCoordinator();
            coordinator.CoordinateRead(_url, NSFileCoordinatorReadingOptions.WithoutChanges, out NSError? error, at =>
            {
                children = NSFileManager.DefaultManager.GetDirectoryContent(at, null!, NSDirectoryEnumerationOptions.SkipsHiddenFiles, out NSError? listError);
                if (listError is not null)
                    failure = new IOException($"Could not list '{Name}': {listError.LocalizedDescription}");
            });
            iOSStorage.ThrowIf(error, "list", _url);
            if (failure is not null)
                throw failure;
            return children ?? [];
        });

    public override Task<FileItem> CreateFileAsync(string name, CancellationToken cancellationToken = default)
    {
        ValidateName(name);
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<FileItem>(cancellationToken);
        return Task.Run(() => Create(name), cancellationToken);
    }

    private FileItem Create(string name)
    {
        NSUrl url = _url.Append(name, false);
        iOSStorage.Access(_scope, () =>
        {
            Exception? failure = null;
            using var coordinator = new NSFileCoordinator();
            coordinator.CoordinateWrite(url, NSFileCoordinatorWritingOptions.ForReplacing, out NSError? error, at =>
            {
                try
                {
                    new FileStream(at.Path!, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite).Dispose();
                }
                catch (Exception e)
                {
                    failure = e;
                }
            });
            iOSStorage.ThrowIf(error, "create", url);
            if (failure is not null)
                throw failure;
            return true;
        });
        return new iOSFileItem(url, _scope);
    }
}

/// <summary>
/// A file stream that gives up a security scope when it is disposed, and then runs what finishes the write.
/// </summary>
internal sealed class ScopedStream(FileStream inner, NSUrl? scope, Action? closed) : Stream
{
    private bool _disposed;

    public override bool CanRead => inner.CanRead;

    public override bool CanSeek => inner.CanSeek;

    public override bool CanWrite => inner.CanWrite;

    public override long Length => inner.Length;

    public override long Position
    {
        get => inner.Position;
        set => inner.Position = value;
    }

    public override void Flush() => inner.Flush();

    public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

    public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

    public override int Read(Span<byte> buffer) => inner.Read(buffer);

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => inner.ReadAsync(buffer, cancellationToken);

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => inner.ReadAsync(buffer, offset, count, cancellationToken);

    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

    public override void SetLength(long value) => inner.SetLength(value);

    public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);

    public override void Write(ReadOnlySpan<byte> buffer) => inner.Write(buffer);

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => inner.WriteAsync(buffer, cancellationToken);

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => inner.WriteAsync(buffer, offset, count, cancellationToken);

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            try
            {
                inner.Dispose();
            }
            finally
            {
                scope?.StopAccessingSecurityScopedResource();
                closed?.Invoke();
            }
        }

        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;
        _disposed = true;
        try
        {
            await inner.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            scope?.StopAccessingSecurityScopedResource();
            if (closed is not null)
                await Task.Run(closed).ConfigureAwait(false);
        }

        GC.SuppressFinalize(this);
    }
}
