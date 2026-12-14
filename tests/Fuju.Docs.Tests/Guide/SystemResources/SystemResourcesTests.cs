using Fuju;
using Fuju.Testing;

namespace SystemResources.Tests;

[TestClass]
public sealed class SystemResourcesTests
{
    [TestMethod]
    public void EveryExampleRuns()
    {
        using var ui = UITest.Mount(() => new Scanner());
        Assert.AreEqual("Stopped", ui.FindByTestId<TextNode>("state").Content);

        ui.Platform.AnswerPermissionRequests("camera", PermissionStatus.Granted);
        ui.Click(ui.FindByText("Use the camera"));
        ui.RunUntilIdle();
        Assert.AreEqual("Scanning", ui.FindByTestId<TextNode>("state").Content);

        ui.WindowOccluded = true;
        Assert.AreEqual("Stopped", ui.FindByTestId<TextNode>("state").Content);
        ui.WindowOccluded = false;
        Assert.AreEqual("Scanning", ui.FindByTestId<TextNode>("state").Content);

        ui.Platform.SetPermission("camera", PermissionStatus.Denied); // Turned off in the system's settings.
        ui.RunUntilIdle();
        Assert.AreEqual("Stopped", ui.FindByTestId<TextNode>("state").Content);
        ui.Click(ui.FindByText("Open settings"));
        CollectionAssert.AreEqual(new[] { "camera" }, ui.Platform.OpenedPermissionSettings);
    }

    [TestMethod]
    public void TheDraftIsSavedWhenTheApplicationLeavesTheScreen()
    {
        Draft? draft = null;
        using var ui = UITest.Mount(() => draft = new Draft());
        int before = draft!.Saves;
        ui.WindowOccluded = true;
        Assert.AreEqual(before + 1, draft.Saves);
    }
}
