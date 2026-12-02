using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Fuju.Windows.Tests.Support;

/// <summary>Removes keys a test's writes created under <c>HKEY_CURRENT_USER</c>, so that no empty key is left behind.</summary>
[SupportedOSPlatform("windows")]
internal static class RegistryCleanup
{
    /// <summary>Deletes each key, innermost first, if it holds no values and no subkeys.</summary>
    public static void DeleteEmpty(params string[] paths)
    {
        foreach (string path in paths)
        {
            using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(path))
            {
                if (key is null || key.ValueCount != 0 || key.SubKeyCount != 0)
                    continue;
            }

            Registry.CurrentUser.DeleteSubKey(path, throwOnMissingSubKey: false);
        }
    }
}
