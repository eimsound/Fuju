using Fuju;
using Fuju.Accessibility;
using Fuju.Testing;
using static Fuju.UI;

namespace Accessibility.Tests;

// snippet: test
[TestClass]
public sealed class SettingsAccessibilityTests
{
    [TestMethod]
    public void AScreenReaderCanFindAndUseTheControls()
    {
        using var ui = UITest.Mount(() => new Settings());

        AccessibleElement notifications = ui.FindAccessible(SemanticRole.CheckBox, "Notifications");
        Assert.AreEqual(false, notifications.Toggled);

        ui.PerformAccessibilityAction(notifications, SemanticAction.Click);
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.CheckBox, "Notifications").Toggled);
        Assert.IsTrue(ui.Find<Settings>().Notifications);
    }
}
// endsnippet: test

[TestClass]
public sealed class AccessibilityTests
{
    [TestMethod]
    public void EveryExampleRuns()
    {
        using (var ui = UITest.Mount(() => new Player()))
            Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Button, "Play"), SemanticAction.Click));

        using (var ui = UITest.Mount(() => new Rating()))
            ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Slider, "Rating"), SemanticAction.Increment);

        using (var ui = UITest.Mount(() => new Message()))
        {
            AccessibleElement row = ui.FindAccessible(SemanticRole.Button);
            ui.PerformAccessibilityAction(row, new SemanticActionRequest(SemanticAction.CustomAction) { CustomAction = 0, Number = double.NaN });
            Assert.IsTrue(ui.Find<Message>().Deleted);
        }

        using (var ui = UITest.Mount(Describing.Header))
            Assert.HasCount(2, ui.FindAll<ImageNode>());

        var dial = new Dial();
        using (var ui = UITest.Mount(() => Column(dial)))
        {
            AccessibleElement slider = ui.FindAccessible(SemanticRole.Slider, "Volume");
            Assert.IsTrue(ui.PerformAccessibilityAction(slider, SemanticAction.Increment));
            Assert.AreEqual(6, dial.Level);
        }

        using (var ui = UITest.Mount(Describing.EmailField))
            Assert.IsNotNull(ui.FindAccessible(SemanticRole.TextInput, "Email").LabelledBy);

        using (var ui = UITest.Mount(Describing.Toolbar))
            Assert.HasCount(2, ui.FindAccessible(SemanticRole.Toolbar, "Formatting").Children);

        using (var ui = UITest.Mount(Describing.SavedNotice))
            Assert.IsFalse(ui.Accessibility.DescendantsAndSelf().Any(e => e.Value == "\u2713"));

        using (var ui = UITest.Mount(() => Describing.Status(() => "Saved")))
            Assert.AreEqual(LiveRegion.Polite, ui.FindAccessible(SemanticRole.Label).Live);

        using (var ui = UITest.Mount(Describing.Send))
            Assert.AreEqual("send", ui.FindAccessible(SemanticRole.Button, "Send").TestId);

        using (var ui = UITest.Mount(Keyboard.Buttons))
            ui.Tab();

        using (var ui = UITest.Mount(() => Column(Button("Outside", () => { }), Keyboard.Dialog())))
        {
            ui.Focus(ui.FindByTestId("name"));
            ui.Tab();
        }

        using (var ui = UITest.Mount(() => Column(Keyboard.Tile("Photos"))))
        {
            ui.Click(ui.FindByText("Photos").Parent!);
            ui.Tab();
            Assert.IsTrue(ui.FindByText("Photos").Parent!.IsFocusVisible);
        }
    }
}
