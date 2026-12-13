using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// A permission's Windows capability, read from the privacy settings Windows keeps for it
/// (<see cref="WindowsPlatform.QueryConsent"/>), for a capability no application uses, so that the user's real
/// settings are untouched.
/// </summary>
[TestClass]
[SupportedOSPlatform("windows")]
public sealed class PermissionTests
{
    private const string Capability = "fujuTestCapability";
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\" + Capability;

    [TestMethod]
    public void TheUsersSwitchForAllApplicationsAndTheirsForDesktopApplicationsEachDenyACapability()
    {
        try
        {
            Assert.AreEqual(PermissionStatus.Granted, WindowsPlatform.QueryConsent(Capability), "no setting: Windows asks nothing");

            using (RegistryKey all = Registry.CurrentUser.CreateSubKey(Key))
                all.SetValue("Value", "Allow");
            using (RegistryKey desktop = Registry.CurrentUser.CreateSubKey(Key + @"\NonPackaged"))
                desktop.SetValue("Value", "Allow");
            Assert.AreEqual(PermissionStatus.Granted, WindowsPlatform.QueryConsent(Capability));

            using (RegistryKey desktop = Registry.CurrentUser.CreateSubKey(Key + @"\NonPackaged"))
                desktop.SetValue("Value", "Deny");
            Assert.AreEqual(PermissionStatus.Denied, WindowsPlatform.QueryConsent(Capability), "desktop applications' switch");

            using (RegistryKey desktop = Registry.CurrentUser.CreateSubKey(Key + @"\NonPackaged"))
                desktop.SetValue("Value", "Allow");
            using (RegistryKey all = Registry.CurrentUser.CreateSubKey(Key))
                all.SetValue("Value", "Deny");
            Assert.AreEqual(PermissionStatus.Denied, WindowsPlatform.QueryConsent(Capability), "all applications' switch");

            Assert.AreEqual("webcam", WindowsPlatform.SettingsPage("webcam"));
            Assert.AreEqual("calendar", WindowsPlatform.SettingsPage("appointments"));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(Key, throwOnMissingSubKey: false);
        }
    }
}
