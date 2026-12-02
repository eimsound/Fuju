using Fuju;
using Fuju.Testing;

namespace DesktopIntegration.Tests;

[TestClass]
public sealed class NotificationTests
{
    [TestMethod]
    public void WithoutNotificationsShowingAndWithdrawingDoNothing()
    {
        using var ui = UITest.Mount(() => new ExportPanel());
        Assert.IsFalse(SystemNotification.IsSupported, "the test platform has no notifications");
        ui.Click(ui.FindByText("Export"));
        ui.Click(ui.FindByText("Withdraw"));
        Assert.AreEqual(0, ui.Find<ExportPanel>().Opened);
        Assert.IsNotNull(ui.FindByText("No system notifications here"));
    }

    [TestMethod]
    public void ANotificationThatIsNotShownSaysWhy()
    {
        using var ui = UITest.Mount(() => new ReminderPanel());
        ui.Click(ui.FindByText("Remind me"));
        StringAssert.StartsWith(ui.Find<ReminderPanel>().Status, "Not shown: ", "the test platform has no notifications");
    }

    [TestMethod]
    public void ANotificationThatBringsTheWindowForwardDoesNothingWithoutNotifications()
    {
        using var ui = UITest.Mount(() => new DownloadPanel());
        ui.Click(ui.FindByText("Download"));
        Assert.IsTrue(ui.Window.IsVisible);
        Assert.AreEqual(0, ui.Window.Activations, "nothing was clicked");
    }
}
