using System.Runtime.InteropServices;
using Fuju.Linux.Interop;

namespace Fuju.Linux.Platform;

/// <summary>
/// Reads a non-blocking descriptor to its end from the event loop (the read end of a pipe another client writes a
/// drag's data into), then completes with the bytes; null if the read failed. Cancelling closes the descriptor.
/// </summary>
internal sealed unsafe class DragPipeReader : IEventSource
{
    private readonly LinuxPlatform _platform;
    private readonly TaskCompletionSource<byte[]?> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CancellationTokenRegistration _cancellation;
    private int _fd;
    private byte[] _buffer = new byte[4096];
    private int _length;

    public DragPipeReader(LinuxPlatform platform, int fd, CancellationToken cancellationToken)
    {
        _platform = platform;
        _fd = fd;
        Libc.SetNonBlocking(fd);
        platform.Loop.Add(this);
        if (cancellationToken.CanBeCanceled)
            _cancellation = cancellationToken.Register(static state => ((DragPipeReader)state!).Cancel(), this);
    }

    /// <summary>The bytes, once the writer has closed its end.</summary>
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
            int error = read < 0 ? Marshal.GetLastPInvokeError() : 0;
            if (read < 0 && error == Libc.EAGAIN && (revents & (Libc.POLLHUP | Libc.POLLERR)) == 0)
                return; // More later.
            Finish(read < 0 && error != Libc.EAGAIN ? null : _buffer.AsSpan(0, _length).ToArray(), canceled: false);
            return;
        }
    }

    private void Cancel() => _platform.Post(() => Finish(null, canceled: true)); // The descriptor belongs to the UI thread.

    private void Finish(byte[]? data, bool canceled)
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

/// <summary>Writes bytes into a requester's non-blocking descriptor from the event loop, then closes it.</summary>
internal sealed unsafe class DragPipeWriter : IEventSource
{
    private readonly LinuxPlatform _platform;
    private readonly byte[] _data;
    private int _fd;
    private int _written;

    public DragPipeWriter(LinuxPlatform platform, int fd, byte[] data)
    {
        _platform = platform;
        _fd = fd;
        _data = data;
        Libc.SetNonBlocking(fd);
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
