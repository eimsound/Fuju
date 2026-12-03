extern alias ios;

using ios::Foundation;

namespace Fuju.iOS;

/// <summary>
/// A document the system opened in the application (<c>UIOpenURLContext</c>): opened in place, through a security-scoped
/// URL whose access is held while a stream is open; or a copy the system made in the application's Inbox, which is the
/// application's own and is not written back.
/// </summary>
internal sealed class iOSOpenedFile : FileItem
{
    private readonly NSUrl _url;
    private readonly bool _inPlace;

    private iOSOpenedFile(NSUrl url, bool inPlace, string name)
        : base(name, inPlace ? null : url.Path)
    {
        _url = url;
        _inPlace = inPlace;
    }

    /// <summary>The item for a URL UIKit handed the scene, or null when it is not a file.</summary>
    public static iOSOpenedFile? From(NSUrl? url, bool openInPlace) =>
        url is { IsFileUrl: true, Path: { Length: > 0 } } && (url.LastPathComponent ?? System.IO.Path.GetFileName(url.Path)) is { Length: > 0 } name
            ? new iOSOpenedFile(url, openInPlace, name)
            : null;

    /// <summary>A document opened in place can be written; a copy is the application's to keep.</summary>
    public override bool CanWrite => _inPlace;

    public override Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default) =>
        Open(FileMode.Open, FileAccess.Read, FileShare.Read, cancellationToken);

    public override Task<Stream> OpenWriteAsync(CancellationToken cancellationToken = default)
    {
        if (!_inPlace)
            return Task.FromException<Stream>(new UnauthorizedAccessException("The system gave the application a copy of " + Name + " to read."));
        return Open(FileMode.Create, FileAccess.Write, FileShare.None, cancellationToken);
    }

    private Task<Stream> Open(FileMode mode, FileAccess access, FileShare share, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<Stream>(cancellationToken);
        bool scoped = _inPlace && _url.StartAccessingSecurityScopedResource();
        try
        {
            var stream = new FileStream(_url.Path!, mode, access, share, 4096, FileOptions.Asynchronous);
            return Task.FromResult<Stream>(scoped ? new ScopedStream(stream, _url) : stream);
        }
        catch (Exception e)
        {
            if (scoped)
                _url.StopAccessingSecurityScopedResource();
            return Task.FromException<Stream>(e);
        }
    }

    /// <summary>A file stream that gives up the URL's security-scoped access when it is disposed.</summary>
    private sealed class ScopedStream(FileStream inner, NSUrl url) : Stream
    {
        private bool _disposed;

        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }
        public override void Flush() => inner.Flush();
        public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override int Read(Span<byte> buffer) => inner.Read(buffer);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => inner.ReadAsync(buffer, cancellationToken);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => inner.ReadAsync(buffer, offset, count, cancellationToken);
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
        public override void Write(ReadOnlySpan<byte> buffer) => inner.Write(buffer);
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => inner.WriteAsync(buffer, cancellationToken);
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => inner.WriteAsync(buffer, offset, count, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => inner.SetLength(value);

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                _disposed = true;
                inner.Dispose();
                url.StopAccessingSecurityScopedResource();
            }

            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            if (!_disposed)
            {
                _disposed = true;
                await inner.DisposeAsync().ConfigureAwait(false);
                url.StopAccessingSecurityScopedResource();
            }

            await base.DisposeAsync().ConfigureAwait(false);
        }
    }
}
