using System.Runtime.InteropServices;

namespace Fuju.Apple.Interop;

/// <summary>The libSystem functions used by this assembly: symbol lookup, threads and dispatch.</summary>
internal static unsafe partial class LibSystem
{
    /// <summary><c>RTLD_DEFAULT</c>: search every image loaded into the process.</summary>
    private static readonly void* RtldDefault = (void*)-2;

    [LibraryImport(Libraries.System)]
    private static partial void* dlsym(void* handle, byte* symbol);

    [LibraryImport(Libraries.System, StringMarshalling = StringMarshalling.Utf8)]
    private static partial void* dlopen(string path, int mode);

    private const int RtldNow = 0x2;

    /// <summary>
    /// Makes sure a system framework is loaded into the process. Needed for frameworks whose classes
    /// are only looked up by name: no imported function pulls them in on the JIT runtime, and the
    /// linker may drop a load command no symbol refers to. Loading an image that is already loaded
    /// only increments its reference count.
    /// </summary>
    /// <param name="path">One of the <see cref="Libraries"/> constants.</param>
    internal static void LoadFramework(string path)
    {
        if (dlopen(path, RtldNow) == null)
            throw new DllNotFoundException("Could not load " + path);
    }

    /// <summary>Whether the calling thread is the process's main thread; non-zero if so.</summary>
    [LibraryImport(Libraries.System)]
    internal static partial int pthread_main_np();

    /// <summary>Creates a dispatch data object. A null destructor copies the bytes.</summary>
    [LibraryImport(Libraries.System)]
    internal static partial nint dispatch_data_create(void* buffer, nuint size, nint queue, nint destructor);

    /// <summary>Submits a function to a dispatch queue and returns immediately.</summary>
    [LibraryImport(Libraries.System)]
    internal static partial void dispatch_async_f(nint queue, void* context, delegate* unmanaged<void*, void> work);

    /// <summary>
    /// Returns the address of an exported symbol of an image already loaded into the process, or
    /// throws if there is none. Used for the <c>objc_msgSend</c> family, which every call site needs
    /// with a different signature, and for data symbols, which C# cannot import through the linker.
    /// </summary>
    internal static void* Symbol(ReadOnlySpan<byte> nullTerminatedName)
    {
        void* address;
        fixed (byte* name = nullTerminatedName)
            address = dlsym(RtldDefault, name);
        if (address == null)
            throw new EntryPointNotFoundException("Symbol not found: " + Utf8.ToString(nullTerminatedName));
        return address;
    }

    /// <summary>Reads a pointer-sized data symbol, such as an exported <c>NSString *const</c>.</summary>
    internal static nint PointerSymbol(ReadOnlySpan<byte> nullTerminatedName) =>
        *(nint*)Symbol(nullTerminatedName);

    /// <summary>The main dispatch queue (<c>dispatch_get_main_queue()</c> is a macro for its address).</summary>
    internal static nint MainQueue => (nint)Symbol("_dispatch_main_q"u8);

    /// <summary>Whether the caller runs on the main thread.</summary>
    internal static bool IsMainThread => pthread_main_np() != 0;
}

/// <summary>Conversions between C strings and managed strings.</summary>
internal static unsafe class Utf8
{
    /// <summary>Decodes a NUL-terminated UTF-8 literal, dropping the terminator.</summary>
    internal static string ToString(ReadOnlySpan<byte> nullTerminated)
    {
        int length = nullTerminated.IndexOf((byte)0);
        return System.Text.Encoding.UTF8.GetString(length < 0 ? nullTerminated : nullTerminated[..length]);
    }

    /// <summary>Decodes a NUL-terminated UTF-8 C string; null for a null pointer.</summary>
    internal static string? ToString(byte* cString) =>
        cString == null ? null : System.Text.Encoding.UTF8.GetString(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(cString));
}
