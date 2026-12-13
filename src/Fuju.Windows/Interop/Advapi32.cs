using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary>The registry functions used by this assembly.</summary>
internal static unsafe partial class Advapi32
{
    /// <summary><c>HKEY_CURRENT_USER</c>: <c>(HKEY)(ULONG_PTR)(LONG)0x80000001</c>, sign-extended.</summary>
    internal const nint HKEY_CURRENT_USER = -2147483647;

    /// <summary><c>HKEY_LOCAL_MACHINE</c>: <c>(HKEY)(ULONG_PTR)(LONG)0x80000002</c>, sign-extended.</summary>
    internal const nint HKEY_LOCAL_MACHINE = -2147483646;

    internal const uint REG_BINARY = 3;
    internal const uint RRF_RT_REG_SZ = 0x00000002;
    internal const uint RRF_RT_REG_BINARY = 0x00000008;
    internal const uint RRF_RT_REG_DWORD = 0x00000010;
    internal const int ERROR_SUCCESS = 0;
    internal const uint KEY_NOTIFY = 0x0010;
    internal const uint REG_NOTIFY_CHANGE_LAST_SET = 0x00000004;
    internal const uint REG_NOTIFY_THREAD_AGNOSTIC = 0x10000000;

    [LibraryImport(Libraries.Advapi32)]
    internal static partial int RegOpenKeyExW(nint key, char* subKey, uint options, uint desired, nint* result);

    [LibraryImport(Libraries.Advapi32)]
    internal static partial int RegCloseKey(nint key);

    /// <summary>Asks for <paramref name="signal"/> to be set at the next change of the key; <paramref name="asynchronous"/> is a BOOL.</summary>
    [LibraryImport(Libraries.Advapi32)]
    internal static partial int RegNotifyChangeKeyValue(nint key, int watchSubtree, uint filter, nint signal, int asynchronous);

    /// <summary>Writes a registry value, creating its key if needed. Returns a Win32 error code.</summary>
    [LibraryImport(Libraries.Advapi32)]
    internal static partial int RegSetKeyValueW(nint key, char* subKey, char* value, uint type, void* data, uint size);

    /// <summary>Reads a registry value without opening its key first. Returns a Win32 error code.</summary>
    [LibraryImport(Libraries.Advapi32)]
    internal static partial int RegGetValueW(nint key, char* subKey, char* value, uint flags, uint* type, void* data, uint* size);

    /// <summary>Reads a <c>REG_DWORD</c> value; false if it is missing or of another type.</summary>
    internal static bool TryReadDword(nint key, ReadOnlySpan<char> subKey, ReadOnlySpan<char> value, out uint result)
    {
        uint data = 0;
        uint size = sizeof(uint);
        int status;
        fixed (char* sub = subKey)
        fixed (char* name = value)
            status = RegGetValueW(key, sub, name, RRF_RT_REG_DWORD, null, &data, &size);
        result = data;
        return status == ERROR_SUCCESS;
    }

    /// <summary>Reads a <c>REG_BINARY</c> value into <paramref name="buffer"/>: the number of bytes read, or -1 if it is missing, of another type or larger.</summary>
    internal static int TryReadBinary(nint key, ReadOnlySpan<char> subKey, ReadOnlySpan<char> value, Span<byte> buffer)
    {
        uint size = (uint)buffer.Length;
        int status;
        fixed (char* sub = subKey)
        fixed (char* name = value)
        fixed (byte* data = buffer)
            status = RegGetValueW(key, sub, name, RRF_RT_REG_BINARY, null, data, &size);
        return status == ERROR_SUCCESS ? (int)size : -1;
    }

    /// <summary>Reads a <c>REG_SZ</c> value into <paramref name="buffer"/>: its characters, or an empty span if it is missing, of another type or longer.</summary>
    internal static ReadOnlySpan<char> TryReadString(nint key, ReadOnlySpan<char> subKey, ReadOnlySpan<char> value, Span<char> buffer)
    {
        uint size = (uint)(buffer.Length * sizeof(char));
        int status;
        fixed (char* sub = subKey)
        fixed (char* name = value)
        fixed (char* data = buffer)
            status = RegGetValueW(key, sub, name, RRF_RT_REG_SZ, null, data, &size);
        if (status != ERROR_SUCCESS)
            return [];
        int length = (int)(size / sizeof(char));
        if (length > 0 && buffer[length - 1] == '\0')
            length--; // The size counts the terminating null.
        return buffer[..length];
    }
}
