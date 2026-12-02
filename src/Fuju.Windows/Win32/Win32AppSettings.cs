using System.Runtime.InteropServices;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// The application's settings (<see cref="AppSettings"/>) as <c>REG_SZ</c> values under
/// <c>HKCU\Software\&lt;id&gt;\Settings</c>, in the application's own key (<see cref="ApplicationIdentity"/>) beside
/// the remembered placements (<c>HKCU\Software\&lt;id&gt;\Placements</c>), the place an unpackaged desktop application
/// keeps per-user settings. The registry is written at once and needs no flushing.
/// </summary>
internal static unsafe partial class Win32AppSettings
{
    private const uint REG_SZ = 1;
    private const uint RRF_RT_REG_SZ = 0x00000002;
    private const int ERROR_MORE_DATA = 234;

    private static string? s_subKey;

    private static string SubKey => s_subKey ??= CreateSubKey();

    internal static string? Read(string key)
    {
        string name = key + "\0";
        Span<char> small = stackalloc char[128];
        uint size = (uint)(small.Length * sizeof(char));
        int status;
        fixed (char* sub = SubKey)
        fixed (char* value = name)
        fixed (char* data = small)
            status = Advapi32.RegGetValueW(Advapi32.HKEY_CURRENT_USER, sub, value, RRF_RT_REG_SZ, null, data, &size);
        if (status == Advapi32.ERROR_SUCCESS)
            return Text(small, size);
        if (status != ERROR_MORE_DATA)
            return null;

        char[] large = new char[(size + 1) / sizeof(char)];
        fixed (char* sub = SubKey)
        fixed (char* value = name)
        fixed (char* data = large)
            status = Advapi32.RegGetValueW(Advapi32.HKEY_CURRENT_USER, sub, value, RRF_RT_REG_SZ, null, data, &size);
        return status == Advapi32.ERROR_SUCCESS ? Text(large, size) : null;
    }

    internal static void Write(string key, string? value)
    {
        fixed (char* sub = SubKey)
        fixed (char* name = key + "\0")
        {
            if (value is null)
            {
                RegDeleteKeyValueW(Advapi32.HKEY_CURRENT_USER, sub, name);
                return;
            }

            string text = value + "\0";
            fixed (char* data = text)
                Advapi32.RegSetKeyValueW(Advapi32.HKEY_CURRENT_USER, sub, name, REG_SZ, data, (uint)(text.Length * sizeof(char)));
        }
    }

    /// <summary>The characters read, without the terminating null that <c>RegGetValueW</c> guarantees and counts.</summary>
    private static string Text(ReadOnlySpan<char> buffer, uint bytes)
    {
        int length = (int)(bytes / sizeof(char));
        if (length > 0 && buffer[length - 1] == '\0')
            length--;
        return new string(buffer[..length]);
    }

    /// <summary>The key, under <c>HKEY_CURRENT_USER</c>, that holds the settings.</summary>
    internal static string KeyPath => ApplicationIdentity.RegistryKey + "\\Settings";

    private static string CreateSubKey() => KeyPath + "\0";

    [LibraryImport(Libraries.Advapi32)]
    private static partial int RegDeleteKeyValueW(nint key, char* subKey, char* value);
}
