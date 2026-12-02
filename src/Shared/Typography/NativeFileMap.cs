using System.Runtime.InteropServices;
using System.Text;

namespace Fuju.HarfRust;

/// <summary>Maps font files read-only into process address space on POSIX systems (Linux glibc and Android Bionic).</summary>
internal static unsafe partial class NativeFileMap
{
    private const string Libc = "libc";
    private const int ReadOnly = 0;
    private const int SeekEnd = 2;
    private const int OCloexec = 0x80000;
    private const int ProtRead = 1;
    private const int MapPrivate = 2;
    private static readonly nint MapFailed = -1;

    /// <summary>Opens <paramref name="path"/> and maps its bytes read-only; returns false if opening or mapping fails.</summary>
    public static bool MapReadOnly(string path, out nint mapping, out nuint size)
    {
        mapping = 0;
        size = 0;
        int length = Encoding.UTF8.GetByteCount(path);
        Span<byte> name = length < 1024 ? stackalloc byte[length + 1] : new byte[length + 1];
        Encoding.UTF8.GetBytes(path, name);
        name[length] = 0;

        int fd;
        fixed (byte* p = name)
            fd = open(p, ReadOnly | OCloexec);
        if (fd < 0)
            return false;

        long fileSize = lseek(fd, 0, SeekEnd);
        nint mapped = fileSize is > 0 and <= uint.MaxValue
            ? mmap(null, (nuint)fileSize, ProtRead, MapPrivate, fd, 0)
            : MapFailed;
        close(fd);
        if (mapped == MapFailed)
            return false;

        mapping = mapped;
        size = (nuint)fileSize;
        return true;
    }

    /// <summary>Unmaps a mapping returned by <see cref="MapReadOnly"/>.</summary>
    public static void Unmap(nint mapping, nuint size)
    {
        if (mapping != 0)
            munmap((void*)mapping, size);
    }

    [LibraryImport(Libc)]
    private static partial int open(byte* path, int flags);

    [LibraryImport(Libc)]
    private static partial long lseek(int fd, long offset, int whence);

    [LibraryImport(Libc)]
    private static partial int close(int fd);

    [LibraryImport(Libc)]
    private static partial nint mmap(void* address, nuint length, int protection, int flags, int fd, nint offset);

    [LibraryImport(Libc)]
    private static partial int munmap(void* address, nuint length);
}
