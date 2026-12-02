using System.Runtime.Versioning;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;
using Microsoft.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// The application's settings as registry strings under <c>HKCU\Software\&lt;id&gt;\Settings</c>; the test removes the
/// keys its writes created.
/// </summary>
[TestClass]
[SupportedOSPlatform("windows")]
public sealed class AppSettingsTests
{
    [TestMethod]
    public void AValueIsStoredReadBackAndRemoved()
    {
        string key = "fuju.test." + Guid.NewGuid().ToString("N");
        string value = "one\ntwo é 🙂 " + new string('x', 300); // Longer than the first read's buffer.
        try
        {
            Assert.IsNull(Win32AppSettings.Read(key));
            Win32AppSettings.Write(key, value);
            Assert.AreEqual(value, Win32AppSettings.Read(key));
            using (RegistryKey? settings = Registry.CurrentUser.OpenSubKey(Win32AppSettings.KeyPath))
                Assert.AreEqual(value, settings?.GetValue(key), "in the application's own key");
            Win32AppSettings.Write(key, "short");
            Assert.AreEqual("short", Win32AppSettings.Read(key));
        }
        finally
        {
            Win32AppSettings.Write(key, null);
            RegistryCleanup.DeleteEmpty(Win32AppSettings.KeyPath, ApplicationIdentity.RegistryKey);
        }

        Assert.IsNull(Win32AppSettings.Read(key));
        using RegistryKey? left = Registry.CurrentUser.OpenSubKey(Win32AppSettings.KeyPath);
        Assert.IsNull(left, "no empty key left behind");
    }
}
