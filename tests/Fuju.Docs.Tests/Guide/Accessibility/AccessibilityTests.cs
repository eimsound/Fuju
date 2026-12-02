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
    public void BuiltInControlsDescribeThemselves()
    {
        using var ui = UITest.Mount(() => new Settings());
        Assert.AreEqual(1, ui.FindAccessible(SemanticRole.Heading, "Settings").Level);
        AccessibleElement save = ui.FindAccessible(SemanticRole.Button, "Save");

        // The button's text is its name, not a separate label.
        Assert.IsEmpty(save.Children);
        Assert.IsTrue(ui.PerformAccessibilityAction(save, SemanticAction.Click));
        Assert.AreEqual(1, ui.Find<Settings>().Saves);
    }

    [TestMethod]
    public void AnOwnControlIsAButtonWithTheNameItIsGiven()
    {
        using var ui = UITest.Mount(() => new Player());
        AccessibleElement play = ui.FindAccessible(SemanticRole.Button, "Play");
        Assert.IsTrue(ui.PerformAccessibilityAction(play, SemanticAction.Click));

        // The name follows the state; the icon inside is decoration and not exposed.
        AccessibleElement pause = ui.FindAccessible(SemanticRole.Button, "Pause");
        Assert.IsEmpty(pause.Children);
    }

    [TestMethod]
    public void TheRatingIsASliderWithItsOwnValueText()
    {
        using var ui = UITest.Mount(() => new Rating());
        AccessibleElement rating = ui.FindAccessible(SemanticRole.Slider, "Rating");
        Assert.AreEqual(3, rating.Number);
        Assert.AreEqual(5, rating.Maximum);
        Assert.AreEqual("3 of 5 stars", rating.Value);
        Assert.IsTrue(rating.Actions.HasFlag(SemanticActions.Increment));

        ui.PerformAccessibilityAction(rating, SemanticAction.Increment);
        Assert.AreEqual(4, ui.Find<Rating>().Stars);
        Assert.AreEqual("4 of 5 stars", ui.FindAccessible(SemanticRole.Slider, "Rating").Value);
    }

    [TestMethod]
    public void ACustomActionIsOffered()
    {
        using var ui = UITest.Mount(() => new Message());
        AccessibleElement row = ui.FindAccessible(SemanticRole.Button);
        Assert.IsTrue(row.Actions.HasFlag(SemanticActions.CustomAction));

        ui.PerformAccessibilityAction(row, new SemanticActionRequest(SemanticAction.CustomAction) { CustomAction = 0, Number = double.NaN });
        Assert.IsTrue(ui.Find<Message>().Deleted);
    }

    [TestMethod]
    public void OnlyNamedImagesAreExposed()
    {
        using var ui = UITest.Mount(Describing.Header);
        List<ImageNode> images = ui.FindAll<ImageNode>();
        AccessibleElement logo = ui.AccessibleElementOf(images[0])!;
        Assert.AreEqual("Contoso", logo.Name);
        Assert.IsFalse(logo.IsHidden);

        // The divider is decoration: not in the tree at all, like a node under .AccessibilityHidden().
        Assert.IsNull(ui.AccessibleElementOf(images[1]));
    }

    [TestMethod]
    public void AnAttachedBehaviourMakesADrawnDialASlider()
    {
        var dial = new Dial();
        using var ui = UITest.Mount(() => Column(dial));
        AccessibleElement slider = ui.FindAccessible(SemanticRole.Slider, "Volume");
        Assert.AreEqual(5, slider.Number);
        Assert.IsTrue(ui.PerformAccessibilityAction(slider, SemanticAction.Increment));
        Assert.AreEqual(6, dial.Level);
        Assert.AreEqual(6, ui.FindAccessible(SemanticRole.Slider, "Volume").Number);
    }

    [TestMethod]
    public void AFieldIsNamedByItsLabel()
    {
        using var ui = UITest.Mount(Describing.EmailField);
        // The snapshot resolves the labelled-by relation as the systems do: the field is called by the label's text.
        AccessibleElement field = ui.FindAccessible(SemanticRole.TextInput, "Email");
        Assert.AreEqual(SemanticRole.Label, field.LabelledBy!.Role);
        Assert.AreEqual("Email", field.LabelledBy.Value);
    }

    [TestMethod]
    public void ARoleOverridesWhatTheNodeWouldBe()
    {
        using var ui = UITest.Mount(Describing.Toolbar);
        AccessibleElement toolbar = ui.FindAccessible(SemanticRole.Toolbar, "Formatting");
        Assert.HasCount(2, toolbar.Children);
    }

    [TestMethod]
    public void DecorationIsHidden()
    {
        using var ui = UITest.Mount(Describing.SavedNotice);
        List<AccessibleElement> elements = ui.Accessibility.DescendantsAndSelf().ToList();
        Assert.IsFalse(elements.Any(e => e.Value == "\u2713"), "Left out of the tree altogether.");
        Assert.IsFalse(elements.Single(e => e.Value == "Saved").IsHidden);
    }

    [TestMethod]
    public void WithoutTheModifierTheTickIsRead()
    {
        using var ui = UITest.Mount(() => Row(Text("\u2713"), Text("Saved")));
        Assert.IsFalse(ui.Accessibility.DescendantsAndSelf().Single(e => e.Value == "\u2713").IsHidden);
    }

    [TestMethod]
    public void AStatusLineIsALiveRegion()
    {
        using var ui = UITest.Mount(() => Describing.Status(() => "Saved"));
        Assert.AreEqual(LiveRegion.Polite, ui.FindAccessible(SemanticRole.Label).Live);
    }

    [TestMethod]
    public void TheTestIdIsTheAutomationIdentifier()
    {
        using var ui = UITest.Mount(Describing.Send);
        Assert.AreEqual("send", ui.FindAccessible(SemanticRole.Button, "Send").TestId);
    }

    [TestMethod]
    public void TheKeyboardReachesAndUsesTheControls()
    {
        using var ui = UITest.Mount(() => new Settings());
        var settings = ui.Find<Settings>();
        ui.Tab();
        Assert.AreEqual("Notifications", ui.AccessibleElementOf(ui.FocusedNode!)!.Name);
        ui.Press(Fuju.Key.Space);
        Assert.IsTrue(settings.Notifications);

        ui.Tab();
        ui.Press(Fuju.Key.Enter);
        Assert.AreEqual(1, settings.Saves);
    }

    [TestMethod]
    public void ArrowKeysStepASlider()
    {
        using var ui = UITest.Mount(() => new Rating());
        ui.Tab();
        ui.Press(Fuju.Key.FromNamed(Fuju.NamedKey.ArrowRight));
        Assert.AreEqual(4, ui.Find<Rating>().Stars);
    }

    [TestMethod]
    public void FocusOrderDecidesTheTabOrder()
    {
        using var ui = UITest.Mount(Keyboard.Buttons);
        ui.Tab();
        Assert.AreEqual("Save", ui.AccessibleElementOf(ui.FocusedNode!)!.Name);
        ui.Tab();
        Assert.AreEqual("Cancel", ui.AccessibleElementOf(ui.FocusedNode!)!.Name);
    }

    [TestMethod]
    public void AContainingScopeKeepsTabInside()
    {
        using var ui = UITest.Mount(() => Column(Button("Outside", () => { }), Keyboard.Dialog()));
        Node name = ui.FindByTestId("name");
        ui.Focus(name);
        ui.Tab();
        ui.Tab();
        Assert.AreSame(name, ui.FocusedNode);
    }

    [TestMethod]
    public void TheFocusVisualShowsForKeyboardFocusOnly()
    {
        using var ui = UITest.Mount(() => Column(Keyboard.Tile("Photos")));
        Node tile = ui.FindByText("Photos").Parent!;
        ui.Click(tile);
        Assert.IsTrue(tile.IsFocused);
        Assert.IsFalse(tile.IsFocusVisible);

        ui.Tab(backward: true);
        ui.Tab();
        Assert.IsTrue(tile.IsFocusVisible);
    }
}
