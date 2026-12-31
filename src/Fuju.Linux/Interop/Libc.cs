using System.Runtime.InteropServices;

namespace Fuju.Linux.Interop;

/// <summary><c>struct iovec</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct IoVec
{
    public void* Base;
    public nuint Length;
}

/// <summary><c>struct msghdr</c>, on 64-bit systems.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct MsgHdr
{
    public void* Name;
    public uint NameLength;
    public IoVec* Vectors;
    public nuint VectorCount;
    public void* Control;
    public nuint ControlLength;
    public int Flags;
}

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
/// Constants are the values of glibc's headers on aarch64 and x86-64, which agree for everything here.
/// </summary>
internal static unsafe partial class Libc
{
    public const short POLLIN = 0x001;
    public const short POLLOUT = 0x004;
    public const short POLLERR = 0x008;
    public const short POLLHUP = 0x010;
    public const short POLLNVAL = 0x020;

    public const int EINTR = 4;
    public const int ECHILD = 10;
    public const int EAGAIN = 11;
    public const int EPIPE = 32;

    public const int O_RDONLY = 0;
    public const int O_WRONLY = 1;
    public const int O_NONBLOCK = 0x800;
    public const int O_CLOEXEC = 0x80000;
    public const int O_PATH = 0x200000;

    public const int F_GETFL = 3;
    public const int F_SETFL = 4;
    public const int F_DUPFD_CLOEXEC = 1030;

    public const int SEEK_SET = 0;
    public const int SEEK_END = 2;

    // linux/dma-buf.h
    public const nuint DMA_BUF_IOCTL_IMPORT_SYNC_FILE = 0x40086203;
    public const uint DMA_BUF_SYNC_READ = 1;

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

    public const int X_OK = 1;

    public const int SIGPIPE = 13;

    public const short POSIX_SPAWN_SETSIGDEF = 0x04;
    public const short POSIX_SPAWN_SETSIGMASK = 0x08;
    public const short POSIX_SPAWN_SETSID = 0x80;

    /// <summary>Room for glibc's <c>posix_spawn_file_actions_t</c> (80 bytes), <c>posix_spawnattr_t</c> (336) or <c>sigset_t</c> (128).</summary>
    public const int SpawnStructSize = 512;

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

    /// <summary>
    /// Opens files and folders to name them only (<c>O_PATH</c>), which needs no permission to read them; null, with none
    /// left open, when one cannot be.
    /// </summary>
    public static int[]? OpenPaths(ReadOnlySpan<string> paths)
    {
        var descriptors = new int[paths.Length];
        for (int i = 0; i < paths.Length; i++)
        {
            fixed (byte* path = System.Text.Encoding.UTF8.GetBytes(paths[i] + "\0"))
                descriptors[i] = open(path, O_PATH | O_CLOEXEC);
            if (descriptors[i] >= 0)
                continue;
            for (int opened = 0; opened < i; opened++)
                close(descriptors[opened]);
            return null;
        }
        return descriptors;
    }

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    private static partial nint sendmsg(int fd, MsgHdr* message, int flags);

    /// <summary>Sends one byte with file descriptors (<c>SCM_RIGHTS</c>) on a Unix socket; 1, or -1 with the error set.</summary>
    public static nint SendDescriptors(int fd, byte* data, int[] descriptors)
    {
        // A cmsghdr is a size_t length, the level and the type; its data follows and is padded to a size_t.
        int length = sizeof(nuint) + 2 * sizeof(int) + descriptors.Length * sizeof(int);
        int size = (length + sizeof(nuint) - 1) & ~(sizeof(nuint) - 1);
        nuint* control = stackalloc nuint[size / sizeof(nuint)];
        new Span<byte>(control, size).Clear();
        control[0] = (nuint)length;
        int* header = (int*)(control + 1);
        header[0] = 1; // SOL_SOCKET
        header[1] = 1; // SCM_RIGHTS
        descriptors.CopyTo(new Span<int>(header + 2, descriptors.Length));
        IoVec vector = new() { Base = data, Length = 1 };
        MsgHdr message = new() { Vectors = &vector, VectorCount = 1, Control = control, ControlLength = (nuint)size };
        return sendmsg(fd, &message, 0);
    }

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial long lseek(int fd, long offset, int whence);

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int pipe2(int* fds, int flags);

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int fcntl(int fd, int command, int argument);

    /// <summary><c>ioctl</c> with one pointer argument.</summary>
    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int ioctl(int fd, nuint request, void* argument);

    /// <summary>
    /// <c>fstat</c>, into at least <see cref="StatSize"/> bytes: the device (<c>st_dev</c>) is the first 8 of them and the
    /// inode (<c>st_ino</c>) the next 8 on both architectures.
    /// </summary>
    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int fstat(int fd, ulong* status);

    /// <summary>Room for glibc's <c>struct stat</c> (144 bytes on x86-64, 128 on aarch64).</summary>
    public const int StatSize = 256;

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

    [LibraryImport(Libraries.Libc)]
    public static partial int access(byte* path, int mode);

    /// <summary>Returns 0 or an error number (not through <c>errno</c>).</summary>
    [LibraryImport(Libraries.Libc)]
    public static partial int posix_spawn(int* pid, byte* path, void* fileActions, void* attributes, byte** argv, byte** envp);

    [LibraryImport(Libraries.Libc)]
    public static partial int posix_spawn_file_actions_init(void* fileActions);

    [LibraryImport(Libraries.Libc)]
    public static partial int posix_spawn_file_actions_destroy(void* fileActions);

    [LibraryImport(Libraries.Libc)]
    public static partial int posix_spawn_file_actions_addopen(void* fileActions, int fd, byte* path, int flags, uint mode);

    [LibraryImport(Libraries.Libc)]
    public static partial int posix_spawnattr_init(void* attributes);

    [LibraryImport(Libraries.Libc)]
    public static partial int posix_spawnattr_destroy(void* attributes);

    [LibraryImport(Libraries.Libc)]
    public static partial int posix_spawnattr_setflags(void* attributes, short flags);

    [LibraryImport(Libraries.Libc)]
    public static partial int posix_spawnattr_setsigmask(void* attributes, void* mask);

    [LibraryImport(Libraries.Libc)]
    public static partial int posix_spawnattr_setsigdefault(void* attributes, void* signals);

    [LibraryImport(Libraries.Libc)]
    public static partial int sigemptyset(void* set);

    [LibraryImport(Libraries.Libc)]
    public static partial int sigaddset(void* set, int signal);

    [LibraryImport(Libraries.Libc, SetLastError = true)]
    public static partial int waitpid(int pid, int* status, int options);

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
