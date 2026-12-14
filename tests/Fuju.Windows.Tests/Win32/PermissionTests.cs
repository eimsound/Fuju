using System.Runtime.Versioning;
using Fuju.Windows.Tests.Support;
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

    private sealed class Known(PermissionStatus status) : PermissionSource
    {
        public override PermissionStatus Query() => status;
    }

    [TestMethod]
    public void WindowsAnswersForTheLocationThroughTheInterfacesAsTheirHeadersLayThemOut()
    {
        PermissionStatus? before = null, answer = null;
        bool asking = false;
        Timer? giveUp = null;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Loop.Run(platform, () =>
            {
                before = Fuju.Windows.Win32.Win32LocationAccess.Check();
                Task<PermissionStatus>? asked = Fuju.Windows.Win32.Win32LocationAccess.Request(platform, new Known(before ?? PermissionStatus.Denied));
                if (asked is null)
                {
                    platform.Quit();
                    return;
                }

                asking = true;
                asked.ContinueWith(task => platform.Post(() =>
                {
                    answer = task.Result;
                    platform.Quit();
                }), TaskScheduler.Default);
                giveUp = Loop.After(platform, 5000, platform.Quit);
            });
        });

        giveUp?.Dispose();
        Assert.IsTrue(asking, "Geolocator.RequestAccessAsync could not be called; the status was " + before);
        Assert.IsNotNull(before, "AppCapability says where the application's access to the location stands");
        Assert.IsNotNull(answer, "Geolocator.RequestAccessAsync did not answer through the completed handler; the status was " + before);
    }
}
