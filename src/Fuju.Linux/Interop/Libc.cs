using System.Runtime.InteropServices;

namespace Fuju.Linux.Interop;

/// <summary>struct pollfd.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PollFd
{
    public int Fd;
    public short Events;
    public short Revents;
}

/// <summary>struct timespec (64-bit time_t on both supported architectures).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Timespec
{
    public long Seconds;
    public long Nanoseconds;
}

/// <summary>struct itimerspec.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Itimerspec
{
    public Timespec Interval;
    public Timespec Value;
}

/// <summary>
/// The glibc functions used by this assembly, bound directly at link time (see <see cref="Libraries.Libc"/>).
/// Constants are the values of glibc's headers on aarch64 and x86-64, which agree for everything here; the ABI probe
/// of the tests checks them.
/// </summary>
internal static unsafe partial class Libc
{
    public const short POLLIN = 0x001;
    public const short POLLOUT = 0x004;
    public const short POLLERR = 0x008;
    public const short POLLHUP = 0x010;
    public const short POLLNVAL = 0x020;

    public const int EINTR = 4;
    public const int EAGAIN = 11;
    public const int EPIPE = 32;

    public const int O_NONBLOCK = 0x800;
    public const int O_CLOEXEC = 0x80000;

    public const int F_GETFL = 3;
    public const int F_SETFL = 4;

    public const int EFD_CLOEXEC = 0x80000;
    public const int EFD_NONBLOCK = 0x800;

    public const int CLOCK_MONOTONIC = 1;
    public const int TFD_CLOEXEC = 0x80000;
    public const int TFD_NONBLOCK = 0x800;
    public const int TFD_TIMER_ABSTIME = 1;

    public const int PROT_READ = 1;
    public const int PROT_WRITE = 2;
    public const int MAP_SHARED = 1;
    public const int MAP_PRIVATE = 2;
    public const uint MFD_CLOEXEC = 1;
    public const uint MFD_ALLOW_SEALING = 2;

    public const int AF_UNIX = 1;
    public const int SOCK_STREAM = 1;
    public const int SOCK_NONBLOCK = 0x800;
    public const int SOCK_CLOEXEC = 0x80000;

    public const int RTLD_LAZY = 0x001;
    public const int RTLD_NOW = 0x002;
    public const int RTLD_LOCAL = 0;

    public static readonly nint MAP_FAILED = -1;

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int poll(PollFd* fds, nuint count, int timeout);

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial nint read(int fd, void* buffer, nuint count);

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial nint write(int fd, void* buffer, nuint count);

    [LibraryImport(Libraries.Libc)]
    public static partial int close(int fd);

    /// <summary><c>open</c> with its two fixed arguments only (no creation mode), so the variadic tail is never used.</summary>
    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int open(byte* path, int flags);

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial long lseek(int fd, long offset, int whence);

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int pipe2(int* fds, int flags);

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int fcntl(int fd, int command, int argument);

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int eventfd(uint initial, int flags);

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int timerfd_create(int clock, int flags);

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int timerfd_settime(int fd, int flags, Itimerspec* value, Itimerspec* old);

    [LibraryImport(Libraries.Libc)]
    public static partial int clock_gettime(int clock, Timespec* time);

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial nint mmap(void* address, nuint length, int protection, int flags, int fd, nint offset);

    [LibraryImport(Libraries.Libc)]
    public static partial int munmap(void* address, nuint length);

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int memfd_create(byte* name, uint flags);

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int ftruncate(int fd, long length);

    [LibraryImport(Libraries.Libc)]
    public static partial nint dlopen(byte* file, int mode);

    [LibraryImport(Libraries.Libc)]
    public static partial void* dlsym(nint handle, byte* name);

    [LibraryImport(Libraries.Libc)]
    public static partial byte* dlerror();

    [LibraryImport(Libraries.Libc)]
    public static partial int dlclose(nint handle);

    [LibraryImport(Libraries.Libc)]
    public static partial void free(void* pointer);

    [LibraryImport(Libraries.Libc)]
    public static partial nuint strlen(byte* text);

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int socket(int domain, int type, int protocol);

    /// <summary><paramref name="address"/> is a <c>struct sockaddr_un</c> (family, then the path) of <paramref name="length"/> bytes.</summary>
    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int connect(int fd, byte* address, uint length);

    [LibraryImport(Libraries.Libc)]
    public static partial uint getuid();

    /// <summary>The monotonic clock, as the time of frames and events.</summary>
    public static TimeSpan MonotonicNow()
    {
        Timespec now;
        clock_gettime(CLOCK_MONOTONIC, &now);
        return new TimeSpan(now.Seconds * TimeSpan.TicksPerSecond + now.Nanoseconds / 100);
    }

    /// <summary>The monotonic clock in nanoseconds, the clock of <see cref="MonotonicNow"/> at full precision.</summary>
    public static long MonotonicNanoseconds()
    {
        Timespec now;
        clock_gettime(CLOCK_MONOTONIC, &now);
        return now.Seconds * 1_000_000_000L + now.Nanoseconds;
    }

    /// <summary>Writes all of <paramref name="length"/> bytes to a blocking descriptor, retrying after signals.</summary>
    public static bool WriteAll(int fd, byte* data, nuint length)
    {
        while (length > 0)
        {
            nint written = write(fd, data, length);
            if (written < 0)
            {
                if (Marshal.GetLastPInvokeError() == EINTR)
                    continue;
                return false;
            }
            data += written;
            length -= (nuint)written;
        }
        return true;
    }

    /// <summary>Sets <c>O_NONBLOCK</c> on a descriptor.</summary>
    public static void SetNonBlocking(int fd)
    {
        int flags = fcntl(fd, F_GETFL, 0);
        if (flags >= 0)
            fcntl(fd, F_SETFL, flags | O_NONBLOCK);
    }
}
