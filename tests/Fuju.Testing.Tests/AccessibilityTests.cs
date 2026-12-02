using Fuju.Accessibility;
using static Fuju.UI;

namespace Fuju.Testing.Tests;

/// <summary>Testing an application's accessibility through UITest, without an assistive technology.</summary>
[TestClass]
public sealed class AccessibilityTests
{
    [TestMethod]
    public void TheCounterReadsAsAScreenReaderSeesItAndAButtonPressesThroughIt()
    {
        using var ui = UITest.Mount(() => new Counter());
        AccessibleElement window = ui.Accessibility;
        Assert.AreEqual(SemanticRole.Window, window.Role);
        AccessibleElement plus = ui.FindAccessible(SemanticRole.Button, "+");
        Assert.AreEqual("plus", plus.TestId, "The test identifier is what UI Automation and macOS expose as the element's identifier.");
        Assert.IsTrue(plus.Bounds.Width > 0 && plus.Bounds.Height > 0);
        Assert.IsTrue(ui.PerformAccessibilityAction(plus, SemanticAction.Click));
        Assert.AreEqual("Clicked 1 times", ui.FindAccessible(SemanticRole.Label).Value);
        Assert.IsGreaterThan(0, ui.Window.Accessibility!.Changes, "The change was sent to the platform.");
    }

    [TestMethod]
    public void StatesFollowTheApplicationsState()
    {
        var agree = new Signal<bool>(false);
        using var ui = UITest.Mount(() => Column(Checkbox("Agree", () => agree.Value, v => agree.Value = v), Button("Send", () => { }).Enabled(() => agree.Value)));
        Assert.AreEqual(false, ui.FindAccessible(SemanticRole.CheckBox, "Agree").Toggled);
        Assert.IsTrue(ui.FindAccessible(SemanticRole.Button, "Send").IsDisabled);
        ui.Click(ui.FindByText("Agree"));
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.CheckBox, "Agree").Toggled);
        Assert.IsFalse(ui.FindAccessible(SemanticRole.Button, "Send").IsDisabled);
    }
}
