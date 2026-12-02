using System.Runtime.InteropServices;

namespace Fuju.Linux.Interop;

/// <summary>
/// A system library opened at run time with <c>dlopen</c>, whose functions are looked up once with <c>dlsym</c> and
/// then called through function pointers.
/// </summary>
/// <remarks>
/// A lookup that fails records the first missing name instead of throwing, so that a binding class can look up all
/// of its functions and report one readable reason (<see cref="Error"/>) when the library is too old or absent.
/// Libraries are never closed: their functions stay referenced for the life of the process.
/// </remarks>
internal unsafe struct SharedLibrary
{
    private nint _handle;
    private string? _error;

    /// <summary>The <c>dlopen</c> handle; zero when the library could not be opened.</summary>
    public readonly nint Handle => _handle;

    /// <summary>Whether the library is open and every lookup so far succeeded.</summary>
    public readonly bool IsComplete => _handle != 0 && _error is null;

    /// <summary>Why the library or one of its symbols is missing, or <see langword="null"/>.</summary>
    public readonly string? Error => _error;

    /// <summary>Opens a library by its soname (<c>libxcb.so.1</c>), with local symbol visibility.</summary>
    public static SharedLibrary Open(string soname)
    {
        SharedLibrary library = default;
        Span<byte> name = stackalloc byte[128];
        int length = System.Text.Encoding.UTF8.GetBytes(soname, name);
        name[length] = 0;
        fixed (byte* p = name)
            library._handle = Libc.dlopen(p, Libc.RTLD_NOW | Libc.RTLD_LOCAL);
        if (library._handle == 0)
            library._error = soname + " could not be loaded: " + LastError();
        return library;
    }

    /// <summary>Looks up a function or data symbol; records the name and returns null when it is missing.</summary>
    /// <param name="name">The symbol, as a NUL-terminated UTF-8 literal.</param>
    public void* Symbol(ReadOnlySpan<byte> name)
    {
        if (_handle == 0)
            return null;
        void* symbol;
        fixed (byte* p = name)
            symbol = Libc.dlsym(_handle, p);
        if (symbol == null)
            _error ??= "symbol " + System.Text.Encoding.UTF8.GetString(name.TrimEnd((byte)0)) + " is missing";
        return symbol;
    }

    /// <summary>Looks up a symbol that may be absent (a newer function); records nothing when it is.</summary>
    public readonly void* OptionalSymbol(ReadOnlySpan<byte> name)
    {
        if (_handle == 0)
            return null;
        fixed (byte* p = name)
            return Libc.dlsym(_handle, p);
    }

    private static string LastError()
    {
        byte* message = Libc.dlerror();
        return message == null ? "unknown error" : Marshal.PtrToStringUTF8((nint)message) ?? "unknown error";
    }
}
