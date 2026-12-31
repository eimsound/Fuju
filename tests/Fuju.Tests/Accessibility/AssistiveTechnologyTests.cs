using Fuju.Accessibility;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Accessibility;

/// <summary>Whether something reads the window, as the application sees it (<see cref="AppWindow.HasAssistiveTechnology"/>).</summary>
[TestClass]
public sealed class AssistiveTechnologyTests
{
    [TestMethod]
    public void TheApplicationFollowsAnAssistiveTechnologyThatComesAndGoes()
    {
        using var ui = UITest.Mount(() => Text(() => AppWindow.Current.HasAssistiveTechnology ? "Read" : "Seen").TestId("state"));
        ui.Expect("state").HasText("Seen");
        ui.HasAssistiveTechnology = true;
        ui.Expect("state").HasText("Read");
        ui.HasAssistiveTechnology = false;
        ui.Expect("state").HasText("Seen");

        ui.HasAssistiveTechnology = true;
        AppWindow window = ui.Host.AppWindow;
        ui.Host.Close();
        Assert.IsFalse(window.HasAssistiveTechnology);
    }

    [TestMethod]
    public void ATreeReadWithoutAnAssistiveTechnologyDoesNotCountAsOne()
    {
        using var ui = UITest.Mount(() => Text(() => AppWindow.Current.HasAssistiveTechnology ? "Read" : "Seen"));
        _ = ui.Accessibility; // A test.
        ui.Window.Accessibility!.Tree.RequestActivation(); // A platform that mirrors the tree at once, as in a browser.
        ui.RunUntilIdle();
        Assert.IsTrue(ui.Window.Accessibility!.Tree.IsActive);
        Assert.IsFalse(ui.HasAssistiveTechnology);
        Assert.IsFalse(ui.Host.AppWindow.HasAssistiveTechnology);
    }

    [TestMethod]
    public void AControlCreatedLaterStartsWithWhatIsKnown()
    {
        using var ui = UITest.Mount(() => Text("Page"));
        ui.HasAssistiveTechnology = true;
        Assert.IsTrue(ui.Host.AppWindow.HasAssistiveTechnology);
    }
}
